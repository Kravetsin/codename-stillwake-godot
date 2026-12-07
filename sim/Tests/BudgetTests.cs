using System.Diagnostics;
using System.Globalization;
using Stillwake.Sim.Grid;
using Xunit;
using Xunit.Abstractions;
using Structure = Stillwake.Content.Structure;

namespace Stillwake.Sim.Tests;

/// <summary>
/// A sim tick on the reference world (CLAUDE.md's budgets: 512×256, the 256×128 drawing doubled to the 8 px cells, 0104, every
/// layer in use), timed with a
/// Stopwatch here, never in the sim. The bounds asserted are a desk's, times <see cref="Slack"/> on CI's slower
/// machines; the output says how far under a tick stays. Timed alone, after the other tests: a CI runner's few
/// cores shared with them made a 2 ms tick read as 10.
/// </summary>
[Collection(nameof(BudgetTests))]
public class BudgetTests(ITestOutputHelper output)
{
    /// <summary>
    /// How many times slower than a desk the machine may be: <c>STILLWAKE_BUDGET_SLACK</c>, which CI sets for its
    /// shared runners, or 1 on a desk, where the bounds are strict.
    /// </summary>
    internal static readonly double Slack =
      double.TryParse(Environment.GetEnvironmentVariable("STILLWAKE_BUDGET_SLACK"), CultureInfo.InvariantCulture, out double s) && s >= 1 ? s : 1;

    /// <summary>A bound of <paramref name="ms"/> on a desk, as this machine allows it.</summary>
    private static double Within(double ms) => ms * Slack;

    /// <summary>
    /// apps/game/src/dev/perf-map.ts: an 8×8 tile repeated, every chunk holding every kind of cell; here each tile's
    /// tank also starts with a canister, piped to a vaporizer powered by a panel in a row of space under the room, its air
    /// on to a vent (liquid-oxygen), so every room fills and leaks.
    /// </summary>
    internal static Layout Reference() => Reference(256, 128);

    /// <summary>The reference world as a sim runs it (0104): the drawing doubled, 512×256.</summary>
    internal static Layout ReferenceWorld() => Reference().Doubled();

    /// <summary>
    /// The reference tile over <paramref name="shipWidth"/>×<paramref name="shipHeight"/>, <paramref name="margin"/>
    /// cells of space in from the top-left of a <paramref name="width"/>×<paramref name="height"/> world.
    /// </summary>
    internal static Layout Reference(int width, int height, int shipWidth = 256, int shipHeight = 128, int margin = 0)
    {
        // The tank's liquid runs along row 2 to the vaporizer's input; its air leaves the output, the right cell of the
        // vaporizer's top right character, to the vent and on down through the open valve. A panel needs the stars, so the
        // tile's last row is space, a channel through the ship to its edge.
        string[] tile =
        [
            "########",
            "#TT.GGV#",
            "#TT.GGv#",
            "#=.DH.-#",
            "#--x-H.#",
            "#.V.dH.#",
            "########",
            "PPP     ",
        ];
        string[] under = ["", " o   --", " ----", "", "", "", "", ""];
        string Row(int y, string[] of) =>
            (y >= margin && y < margin + shipHeight
                ? new string(' ', margin) + string.Concat(Enumerable.Repeat(of[(y - margin) % 8].PadRight(8), shipWidth / 8))
                : "").PadRight(width);
        var rows = Enumerable.Range(0, height).Select(y => Row(y, tile)).ToArray();
        var below = Enumerable.Range(0, height).Select(y => Row(y, under)).ToArray();
        // Each tile's panel cabled to its vaporizer.
        var cables =
            from ty in Enumerable.Range(0, shipHeight / 8)
            from tx in Enumerable.Range(0, shipWidth / 8)
            let x = margin + 8 * tx
            let y = margin + 8 * ty
            select ((x, y + 7), (x + 4, y + 1));
        return Layout.Parse(rows, below, [.. cables]);
    }

    [Fact]
    public void SavesASmallShipInALargeWorldNoBiggerThanTheShipAlone()
    {
        // Bytes rather than time, so it never flakes: what a save holds is what a hash, a welcome and a load cost.
        string ship = World.Create(1, ReferenceWorld(), new Registry().All).Save();
        string large = World.Create(1, Reference(1024, 512).Doubled(), new Registry().All).Save();
        output.WriteLine($"the ship alone {ship.Length / 1024} KB, in a 2048×1024 world {large.Length / 1024} KB");
        Assert.True(large.Length < ship.Length * 3 / 2, $"{large.Length} bytes for the large world, {ship.Length} for the ship");
    }

    /// <summary>
    /// A new world's grid is its build zone and rim (open-space): each grid-sized <c>int</c> array 2.9 MB, not the 8.4 of the
    /// 2048×1024 grid every world had before, which older saves keep. The world held after a load, and the load, cost less.
    /// </summary>
    [Fact]
    public void ANewWorldsSmallGridIsHeldAndLoadedForLessThanAnOldSavesBigOne()
    {
        var (small, smallGrid) = Loaded(Registry.Wreck);
        var (big, bigGrid) = Loaded(Registry.WreckMap.InWorld(2048, 1024) with { Meteors = true });
        static double Mb(long bytes) => bytes / 1e6;
        output.WriteLine($"a grid-sized int array: {Mb(4L * bigGrid):F1} MB → {Mb(4L * smallGrid):F1} MB");
        output.WriteLine($"held after a load: {Mb(big.Held):F1} MB → {Mb(small.Held):F1} MB; a load {big.Ms:F0} ms → {small.Ms:F0} ms");
        Assert.Equal((8_388_608L, 2_949_120L), (4L * bigGrid, 4L * smallGrid));
        Assert.True(small.Held < big.Held / 2, $"a new world holds {small.Held} bytes, an old save's {big.Held}");
        Assert.True(small.Ms < big.Ms, $"a new world loads in {small.Ms:F1} ms, an old save's in {big.Ms:F1}");
    }

    /// <summary>A world of <paramref name="layout"/> saved, then loaded: the memory it holds, the fastest of three loads, its grid's cells.</summary>
    private static ((long Held, double Ms) Cost, long Cells) Loaded(Layout layout)
    {
        string save = World.Create(1, layout, new Registry().All).Save();
        double fastest = double.MaxValue;
        for (int i = 0; i < 3; i++) fastest = Math.Min(fastest, LoadMs(save));
        var modules = new Registry().All;
        long before = GC.GetTotalMemory(forceFullCollection: true);
        var world = World.Load(save, modules);
        long held = GC.GetTotalMemory(forceFullCollection: true) - before;
        GC.KeepAlive(world);
        return ((held, fastest), (long)layout.Width * layout.Height);
    }

    /// <summary>How long <paramref name="save"/> takes to load, the world let go after.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static double LoadMs(string save)
    {
        var modules = new Registry().All;
        long start = Stopwatch.GetTimestamp();
        World.Load(save, modules);
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private (double Mean, double Max) Time(World world, int ticks, Func<int, IReadOnlyList<Command>> commands)
    {
        var watch = new Stopwatch();
        double max = 0;
        for (int i = 0; i < ticks; i++)
        {
            var these = commands(i);
            long start = Stopwatch.GetTimestamp();
            watch.Start();
            world.Step(these);
            watch.Stop();
            max = Math.Max(max, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        return (watch.Elapsed.TotalMilliseconds / ticks, max);
    }

    /// <summary>
    /// The first planet (0077): grown from its seed within 15 ms as the surface opens, a tick of it idle with a hero on it,
    /// and what it adds to a save, every cell of it saved whole. A hero digs a shaft down meanwhile, to time a dig too.
    /// </summary>
    [Fact]
    public void GrowsAPlanetQuicklyTicksItIdleCheaplyAndSavesItSmall()
    {
        var type = Content.PlanetTypes.First;
        var ground = type.Ground;
        Terrain.Generate(type, 1);
        var growing = new Stopwatch();
        for (uint seed = 2; seed < 12; seed++)
        {
            growing.Start();
            Terrain.Generate(type, seed);
            growing.Stop();
        }
        double grow = growing.Elapsed.TotalMilliseconds / 10;
        // The first flood of the rooms over the whole ground, caves outside: what the tick it opens on spends on them.
        var floodRooms = new Registry();
        foreach (var mod in floodRooms.All) mod.Create(Terrain.Generate(type, 2));
        floodRooms.Grid.Rebuild();
        var flooding = Stopwatch.StartNew();
        floodRooms.Rooms.Rebuild();
        double flood = flooding.Elapsed.TotalMilliseconds;
        var w = new Scenario(Layout.Parse(["......", ".S....", "######"]));
        int ship = w.World.Save().Length;
        w.Do(new EnterCell(w.M.Crew.Spawn)).Run();
        long before = GC.GetTotalMemory(forceFullCollection: true);
        var opening = Time(w.World, 1, _ => [new OpenSurface(Content.PlanetTypes.First.Id)]);
        long memory = GC.GetTotalMemory(forceFullCollection: true) - before;
        w.Do(new Transfer(1)).Run(20);
        int planet = w.World.Save().Length - ship;
        var loading = Stopwatch.StartNew();
        w.Reload();
        double load = loading.Elapsed.TotalMilliseconds;
        Time(w.World, 50, _ => []);
        var idle = Time(w.World, 300, _ => []);
        var m = w.On(1);
        int spawn = m.Crew.Spawn, width = m.Grid.Width;
        // A shaft dug straight down under the spawn with the axe, a hit a tick, every wall broken along with the next one cracked.
        var digging = Time(w.World, 600, t => [HewAt(spawn + (1 + t / 6) * width, width)]);
        int dugSave = w.World.Save().Length - ship;
        output.WriteLine($"planet {ground.Width}×{ground.Height}: grown in {grow:F1} ms mean; opened on a tick of {opening.Mean:F0} ms, the rooms' first flood {flood:F0} ms of it; {memory / (1024 * 1024)} MB held");
        output.WriteLine($"a save {planet} bytes more than the ship's alone, {dugSave} after a shaft of a hundred cells; loaded, ground grown again, in {load:F0} ms");
        output.WriteLine($"idle tick with a hero on it: {idle.Mean:F3} ms mean, {idle.Max:F3} ms max; digging: {digging.Mean:F3} ms mean, {digging.Max:F3} ms max");
        // A desk grows one in about 700 ms.
        Assert.True(grow < Within(1500), $"growing a planet took {grow:F1} ms");
        Assert.True(planet < 512 * 1024, $"a planet saves {planet} bytes");
        Assert.True(idle.Mean < Within(2) && digging.Mean < Within(2), "a planet's tick is over its budget");
    }

    /// <summary>
    /// The first planet with its cap of forty lopers round a hero (0102), let out over its ground and spawned, walking, idling,
    /// struck now and then and fleeing: the tick against the planet's idle one.
    /// </summary>
    [Fact]
    public void KeepsAPlanetsTickWithFortyCreaturesUnderBudget()
    {
        var w = new Scenario(Layout.Parse(["......", ".S....", "######"]));
        w.Do(new EnterCell(w.M.Crew.Spawn)).Do(new OpenSurface(Content.PlanetTypes.First.Id)).Run();
        w.Do(new Transfer(1)).Run();
        var m = w.On(1);
        w.Do(new Items.SetCreative(true)).Run();
        var idle = Time(w.World, 300, _ => []);
        int width = m.Grid.Width, spawn = m.Crew.Spawn, row = spawn / width;
        // Over the ground either side of the hero, a body's width apart, a cell over the first wall down any of its columns; let
        // out again till all forty stay a few beats, for on the open plains one wanders out of the hero's reach and goes.
        int body = Content.Creatures.Loper.Body.Width;
        for (int round = 0; round < 4 && m.Creatures.Creatures.Count < Content.Creatures.Max; round++)
        {
            for (int x = spawn % width - 100; m.Creatures.Creatures.Count < Content.Creatures.Max && x < spawn % width + 100; x += body)
            {
                int y = row - 40;
                while (y < row + 40 && Enumerable.Range(x, body).All(c => m.Grid.StructureAt((y + 1) * width + c) != Stillwake.Content.Structure.Wall)) y++;
                w.Do(new Creatures.Release(Content.Creatures.Loper.Id, y * width + x)).Run();
            }
            w.Run(Content.Creatures.Beat * 4);
        }
        Assert.Equal(Content.Creatures.Max, m.Creatures.Creatures.Count);
        var living = Time(w.World, 600, t => t % 10 == 0 && m.Creatures.Creatures.Count > 0
            ? [new Creatures.Strike(m.Creatures.Creatures[t / 10 % m.Creatures.Creatures.Count].Id, Content.Weapons.Axe.Item)]
            : []);
        output.WriteLine($"the first planet idle {idle.Mean:F3} ms a tick; with {Content.Creatures.Max} creatures {living.Mean:F3} ms mean, {living.Max:F3} ms max");
        Assert.True(living.Mean < Within(2), $"a planet's tick with its creatures took {living.Mean:F3} ms");
        // The creatures' own share: some 0.12 ms for forty on a desk (2026-10-26, Release); a rule gone slow shows here first.
        Assert.True(living.Mean - idle.Mean < Within(0.4), $"forty creatures took {living.Mean - idle.Mean:F3} ms of the tick");
    }

    /// <summary>
    /// Four catchers on the first planet after a hero forty rows down in rock (catcher-paths): their searches cut short at their cap of
    /// places, one a tick, while they cut down toward it; the tick against the planet's idle one.
    /// </summary>
    [Fact]
    public void KeepsAPlanetsTickWithFourCatchersSearchingThroughRockUnderBudget()
    {
        var w = new Scenario(Layout.Parse(["......", ".S....", "######"]));
        w.Do(new EnterCell(w.M.Crew.Spawn)).Do(new OpenSurface(Content.PlanetTypes.First.Id)).Run();
        w.Do(new Transfer(1)).Run();
        var m = w.On(1);
        w.Do(new Items.SetCreative(true)).Run();
        var idle = Time(w.World, 300, _ => []);
        int width = m.Grid.Width, spawn = m.Crew.Spawn, row = spawn / width, deep = spawn + 40 * width;
        w.Do(new EnterCell(deep)).Run();
        var catcher = Content.Creatures.Catcher;
        foreach (int dx in (int[])[-80, -60, 60, 80])
        {
            int x = spawn % width + dx, y = row - 40;
            while (y < row + 40 && Enumerable.Range(x - 1, 3).All(c => !m.Grid.Solid((y + 1) * width + c))) y++;
            w.Do(new Creatures.Release(catcher.Id, y * width + x)).Run();
        }
        Assert.Equal(4, m.Creatures.Creatures.Count(c => c.Species == catcher.Id));
        var hunting = Time(w.World, 400, t => t % 10 == 0 ? [new EnterCell(deep).On(m.Grid)] : []);
        output.WriteLine($"the first planet idle {idle.Mean:F3} ms a tick; with four catchers searching {hunting.Mean:F3} ms mean, {hunting.Max:F3} ms max");
        Assert.True(hunting.Mean < Within(2), $"a planet's tick with four catchers took {hunting.Mean:F3} ms");
    }


    /// <summary>
    /// The first planet's deepest lake opened from under its floor into a shaft dug down to a cave or 60 cells deep (liquids): the
    /// tick while it pours out, its body levelling and its stream falling, against the planet's idle one.
    /// </summary>
    [Fact]
    public void KeepsAPlanetsTickWithALakePouringOutUnderBudget()
    {
        var w = new Scenario(Layout.Parse(["......", ".S....", "######"]));
        w.Do(new EnterCell(w.M.Crew.Spawn)).Do(new OpenSurface(Content.PlanetTypes.First.Id)).Run();
        w.Do(new Transfer(1)).Run();
        w.Do(new Items.SetCreative(true)).Run();
        var m = w.On(1);
        var idle = Time(w.World, 300, _ => []);
        int width = m.Grid.Width, height = m.Grid.Height;
        var layer = m.Liquids.Layer.ToArray();
        int bottom = Enumerable.Range(0, layer.Length).Where(c => layer[c] != 0).Max();
        var shaft = new List<int>();
        for (int y = bottom / width + 1; y < Math.Min(height - 1, bottom / width + 60) && m.Grid.Blocks(y * width + bottom % width); y++)
            shaft.Add(y * width + bottom % width);
        int before = Enumerable.Range(0, layer.Length).Sum(c => Content.Liquids.AmountOf(layer[c]));
        for (int t = 0; t < 200 && shaft.Exists(m.Grid.Blocks); t++)
            w.Do(new Building.HewCells(Content.Weapons.Pickaxe.Item, [.. shaft.Where(m.Grid.Blocks)])).Run();
        Assert.False(shaft.Exists(m.Grid.Blocks), "the shaft is not dug");
        var pouring = Time(w.World, 600, _ => []);
        output.WriteLine($"the first planet idle {idle.Mean:F3} ms a tick; its deepest lake pouring down {shaft.Count} cells {pouring.Mean:F3} ms mean, {pouring.Max:F3} ms max; {m.Liquids.AwakeChunks} chunks awake at the end");
        Assert.True(m.Liquids.AwakeChunks > 0 || m.Liquids.Layer.ToArray().Sum(b => Content.Liquids.AmountOf(b)) != before, "the lake never poured");
        Assert.True(pouring.Mean < Within(2), $"a planet's tick with a lake pouring out took {pouring.Mean:F3} ms");
    }
    /// <summary>
    /// Ten thousand cracks at once, the worst case (0077): hit in descending cell order, so every one is inserted at the
    /// list's head; what they hold, their save and hash, and the tick that sweeps them. Healing keeps real counts tiny.
    /// </summary>
    [Fact]
    public void KeepsTenThousandCracksCheap()
    {
        const int width = 128, height = 80, count = width * height;
        var rows = Enumerable.Repeat(new string('#', width), height).ToArray();
        var w = new Scenario(Layout.Parse(rows).WithMaterials(string.Join("\n", Enumerable.Repeat(new string('t', width), height))).OnPlanet());
        int bare = w.World.Save().Length;
        long before = GC.GetTotalMemory(forceFullCollection: true);
        var hitting = Stopwatch.StartNew();
        w.World.Step([.. Enumerable.Range(0, count).Reverse().Select(c => (Command)HewAt(c, width))]);
        double hit = hitting.Elapsed.TotalMilliseconds;
        long held = GC.GetTotalMemory(forceFullCollection: true) - before;
        Assert.Equal(count, w.M.Building.Cracks.Count);
        int saved = w.World.Save().Length - bare;
        var hashing = Stopwatch.StartNew();
        w.World.Hash();
        double hash = hashing.Elapsed.TotalMilliseconds;
        var sweep = Time(w.World, 20, _ => []);
        output.WriteLine($"{count} cracks: hit in one tick {hit:F1} ms (every insert at the head); {held / 1024} KB held; {saved / 1024} KB more in a save; a hash {hash:F1} ms; a tick sweeping them {sweep.Mean:F2} ms");
        Assert.True(sweep.Mean < Within(2), $"a sweep of {count} cracks took {sweep.Mean:F2} ms");
    }

    /// <summary>
    /// Three blasting charges thrown down into soil in one tick by three heroes (unified-damage), each opening the whole circle of its
    /// reach and dropping what it broke: the tick they burst in, the dearest of their flight.
    /// </summary>
    [Fact]
    public void KeepsThreeChargesBurstingInSoilInOneTickUnderBudget()
    {
        const int width = 128, height = 60;
        var rows = Enumerable.Range(0, height).Select(y => y < 20 ? new string('.', width) : new string('#', width)).ToArray();
        var looks = Enumerable.Range(0, height).Select(y => y < 20 ? new string('.', width) : new string('s', width));
        var w = new Scenario(Layout.Parse(rows).WithMaterials(string.Join("\n", looks)).OnPlanet());
        string charge = Content.Shots.Thrown.Item;
        int unit = Creatures.CreaturesModule.Unit;
        for (int peer = 0; peer < 3; peer++) w.Do(new EnterCell(19 * width + 10 + peer) { From = peer }).GiveItems(peer, (charge, 2)).Wields(charge, peer);
        // One thrown first, untimed, so the timed tick is not the first to run a burst.
        w.Run().Do(new Creatures.Fire(charge, 120 * unit + unit / 2, 17 * unit + unit / 2, 64)).Run(10);
        int before = Enumerable.Range(20 * width, (height - 20) * width).Count(c => w.M.Grid.WallAt(c) == null);
        var bursting = Time(w.World, 10, t => t > 0 ? [] : [.. Enumerable.Range(0, 3).Select(peer =>
            (Command)new Creatures.Fire(charge, (30 + 34 * peer) * unit + unit / 2, 17 * unit + unit / 2, 64) { From = peer })]);
        int opened = Enumerable.Range(20 * width, (height - 20) * width).Count(c => w.M.Grid.WallAt(c) == null) - before;
        output.WriteLine($"three charges in soil: {opened} cells opened; the dearest tick {bursting.Max:F3} ms");
        Assert.True(opened > 3 * 80, $"only {opened} cells opened");
        Assert.True(bursting.Max < Within(2), $"three charges bursting took {bursting.Max:F3} ms");
    }

    /// <summary>The reference ship alone, and in the corner of a world of space: rooms are found again only around a door, so the space costs nothing.</summary>
    [Theory]
    [InlineData(512, 256)]
    [InlineData(2048, 1024)]
    public void KeepsASimTickWithTheReferenceShipUnderBudget(int width, int height)
    {
        var m = new Registry();
        var world = World.Create(1, Reference(width / 2, height / 2).Doubled(), m.All);
        Assert.True(m.Rooms.All.Count > 500);
        // Filling first, so the timed ticks fill, leak and survey hundreds of rooms.
        Time(world, 100, _ => []);
        var still = Time(world, 300, _ => []);
        Assert.True(m.Atmosphere.AiredCells.Count > 20000);
        // A door opened and shut every tick: rooms found again, orders and leaks with them.
        var door = Enumerable.Range(0, width * height).First(c => m.Grid.StructureAt(c) == Structure.DoorClosed);
        var toggling = Time(world, 300, t => [new SetDoor(door, t % 2 == 0)]);
        // The same without atmosphere, for its share of the tick.
        var bare = new Registry();
        var without = World.Create(1, Reference(width / 2, height / 2).Doubled(), bare.All.Where(x => x != bare.Atmosphere).ToList());
        Time(without, 100, _ => []);
        var others = Time(without, 300, _ => []);
        var othersToggling = Time(without, 300, t => [new SetDoor(door, t % 2 == 0)]);
        output.WriteLine($"{width}×{height}: rooms {m.Rooms.All.Count}, aired cells {m.Atmosphere.AiredCells.Count}");
        output.WriteLine($"without atmosphere: {others.Mean:F3} ms mean, {othersToggling.Mean:F3} ms toggling a door");
        output.WriteLine($"tick: {still.Mean:F3} ms mean, {still.Max:F3} ms max");
        output.WriteLine($"tick toggling a door: {toggling.Mean:F3} ms mean, {toggling.Max:F3} ms max");
        Assert.True(still.Mean < Within(2) && toggling.Mean < Within(2), "a tick is over its budget");
    }

    /// <summary>
    /// The reference ship in a world of space, or the whole of one built, a hull wall beside space taken
    /// apart and built again every tick, and a wall built against the hull out in space and taken apart
    /// again: rooms are found again only round the change, so neither the world nor the ship costs anything.
    /// </summary>
    [Theory]
    [InlineData(2048, 1024, 512, 256, 16)]
    [InlineData(2048, 1024, 512, 256, 400)]
    [InlineData(2048, 1024, 2048, 1024, 0)]
    public void KeepsABreachBesideSpaceAndAWallBuiltOutsideAsCheapInALargeWorldAsInASmallShip(int width, int height, int shipWidth, int shipHeight, int margin)
    {
        // Drawn at half each way and doubled (0104): margins and cells in the drawing's characters.
        var w = new Scenario(Reference(width / 2, height / 2, shipWidth / 2, shipHeight / 2, margin / 2), doubled: true);
        // The hull's top wall is two cells thick: a breach is both, a column through it.
        int wall = w.At(margin / 2 + 9, margin / 2), under = wall + w.M.Grid.Width;
        Assert.Equal((Structure.Wall, Structure.Wall), (w.M.Grid.StructureAt(wall), w.M.Grid.StructureAt(under)));
        Time(w.World, 100, _ => []);
        // What a tick costs anyway, the air of every room in it: a change may add a little, not the ship or the world.
        var still = Time(w.World, 100, _ => []);
        double bound = 4 * still.Mean + 1;
        IReadOnlyList<Command> Breach(int i) =>
            i % 2 == 0 ? [new ClearAt(wall, "structure"), new ClearAt(under, "structure")] : [new Place(wall, Placement.Wall()), new Place(under, Placement.Wall())];
        Time(w.World, 10, Breach);
        var breaching = Time(w.World, 100, Breach);
        Assert.Equal(Structure.Wall, w.M.Grid.StructureAt(wall));
        output.WriteLine($"{width}×{height}, the reference ship {shipWidth}×{shipHeight} {margin} cells in: rooms {w.M.Rooms.All.Count}");
        output.WriteLine($"tick: {still.Mean:F3} ms mean; breaching and mending a hull wall: {breaching.Mean:F3} ms mean, {breaching.Max:F3} ms max");
        // Against the tick on the same machine, for CI's shared runners: the whole-world flood took 105 ms
        // locally, the ship's 11 ms on a fully built 1024×512.
        Assert.True(breaching.Mean < bound, "a breach costs the ship or the world");
        if (margin == 0) return;
        // A cell of space it closes, whose space must be walked to know it still reaches the outside.
        int outside = wall - w.M.Grid.Width;
        IReadOnlyList<Command> Build(int i) => [i % 2 == 0 ? new Place(outside, Placement.Wall()) : new ClearAt(outside, "structure")];
        var building = Time(w.World, 100, Build);
        output.WriteLine($"tick building and taking apart a wall outside the hull: {building.Mean:F3} ms mean, {building.Max:F3} ms max");
        Assert.True(building.Mean < bound, "a wall built beside space costs the ship or the world");
    }

    /// <summary>Four spots just past the build zone's corners, far apart: where the budget tests put heroes out, on a grid of any size.</summary>
    private static (int X, int Y)[] RoundTheZone(Box zone) =>
        [(zone.Left - 12, zone.Top - 6), (zone.Right + 15, zone.Top - 6), (zone.Left - 12, zone.Bottom + 33), (zone.Right + 15, zone.Bottom + 33)];

    /// <summary>
    /// The wreck's world with 600 pieces of the far field out round four heroes far apart (0052), under
    /// its cap so its beat runs every tick: every tick drifts them all and tests each against every hero's
    /// boxes, and counts each hero's share, so the tick grows with pieces times heroes.
    /// </summary>
    [Fact]
    public void KeepsATickWithSixHundredPiecesRoundFourHeroesUnderBudget()
    {
        const int Out = 600;
        var around = (Content.AroundHeroes)Content.Debris.Far.Anchor;
        Assert.True(Out < Content.Debris.Far.Max);
        var heroes = RoundTheZone(Registry.Wreck.Zone!.Value);
        Scenario HeroesOut()
        {
            var w = new Scenario(Registry.Wreck);
            for (int i = 0; i < heroes.Length; i++) w.Do(new Sim.Crew.Enter(heroes[i].X, heroes[i].Y) { From = i });
            return w.Run();
        }
        var bare = new Scenario(Registry.Wreck).Run();
        var w = HeroesOut();
        var debris = (Sim.Debris.DebrisState)w.M.Debris.Slice;
        var rng = new Rng(new RngState { S = 51 });
        for (int i = 0; i < Out; i++)
        {
            var (hx, hy) = heroes[i % heroes.Length];
            int x = (hx - around.Keep.X + (int)rng.Below((uint)(2 * around.Keep.X + 1))) * 1000 + 500, y = (hy - around.Keep.Y + (int)rng.Below((uint)(2 * around.Keep.Y + 1))) * 1000 + 500;
            int speed = Content.Debris.DriftMin + (int)rng.Below(Content.Debris.DriftMax - Content.Debris.DriftMin + 1);
            debris.Pieces.Add(new Sim.Debris.Piece
            {
                Id = debris.NextId++,
                Zone = Content.Debris.Far.Id,
                Item = "scrapChunk",
                X = x,
                Y = y,
                Speed = speed,
                Vx = -speed,
                Start = x,
                End = 0,
                SeenAt = debris.Clock,
            });
        }
        Time(bare.World, 50, _ => []);
        Time(w.World, 50, _ => []);
        var without = Time(bare.World, 300, _ => []);
        var with = Time(w.World, 300, _ => []);
        output.WriteLine($"the wreck's world, no hero out: {without.Mean:F3} ms mean, {without.Max:F3} ms max");
        output.WriteLine($"with {Out} pieces round them ({w.M.Debris.Pieces.Count} out after): {with.Mean:F3} ms mean, {with.Max:F3} ms max");
        Assert.True(w.M.Debris.Pieces.Count >= Out, "the pieces were let go");
        Assert.True(with.Mean < Within(2), "a tick is over its budget");
    }

    /// <summary>
    /// Forty breakers, the surface's cap, round four heroes far apart and sixty nests asleep past them (companion-fights): each
    /// breaker tests the heroes and the pack's gate, each nest the heroes, every tick.
    /// </summary>
    [Fact]
    public void KeepsATickWithFortyBreakersAndSixtyNestsRoundFourHeroesUnderBudget()
    {
        var w = new Scenario(Registry.Wreck).Breathing();
        var heroes = RoundTheZone(Registry.Wreck.Zone!.Value);
        for (int i = 0; i < heroes.Length; i++) w.Do(new Sim.Crew.Enter(heroes[i].X, heroes[i].Y) { From = i });
        w.Run();
        var creatures = (Sim.Creatures.CreaturesState)w.M.Creatures.Slice;
        var debris = (Sim.Debris.DebrisState)w.M.Debris.Slice;
        creatures.Watermark = int.MaxValue;
        for (int i = 0; i < Content.Creatures.Max; i++)
        {
            var (x, y) = heroes[i % heroes.Length];
            creatures.Creatures.Add(new Sim.Creatures.Creature { Id = creatures.NextId++, Species = Content.Creatures.Breaker.Id, X = (x + 20 + i % 5 * 4) * 1000, Y = (y + i / 5 * 3) * 1000, SeenAt = creatures.Clock });
        }
        for (int i = 0; i < 60; i++)
        {
            var (x, y) = heroes[i % heroes.Length];
            var piece = new Sim.Debris.Piece { Id = debris.NextId++, Zone = Content.Debris.Far.Id, Item = "hullSection", X = (x + 80 + i / 4 * 2) * 1000, Y = (y + 40) * 1000, Start = (x + 80 + i / 4 * 2) * 1000, SeenAt = debris.Clock };
            debris.Pieces.Add(piece);
            creatures.Nests.Add(new Sim.Creatures.Nest { Piece = piece.Id, Size = 6 });
        }
        Time(w.World, 50, _ => []);
        var with = Time(w.World, 300, _ => []);
        output.WriteLine($"with {w.M.Creatures.Creatures.Count} breakers and {w.M.Creatures.Nests.Count} nests: {with.Mean:F3} ms mean, {with.Max:F3} ms max");
        Assert.Equal(Content.Creatures.Max, w.M.Creatures.Creatures.Count);
        Assert.NotEmpty(w.M.Creatures.Nests);
        Assert.True(with.Mean < Within(2), "a tick is over its budget");
    }

    /// <summary>
    /// A thousand furnaces at work, in aired rooms of their own: each finds its
    /// machine, slots and records at once, so the tick grows with the machines, not with their square.
    /// </summary>
    [Fact]
    public void KeepsAThousandFurnacesAtWorkUnderBudget()
    {
        // Each room's tank feeds a vaporizer, powered by a panel in the row of space under the room, and it a vent (liquid-oxygen).
        string[] tile = ["########", "#FF....#", "#FF....#", "#......#", "#TTGGV.#", "#TTGG..#", "########", "PPP     "];
        string[] under = ["", "", "", "", " o  --", " ---", "", ""];
        string[] Rows(string[] of) => [.. Enumerable.Range(0, 256).Select(y => string.Concat(Enumerable.Repeat(of[y % 8].PadRight(8), 32)))];
        var cables = from ty in Enumerable.Range(0, 32) from tx in Enumerable.Range(0, 32) select ((8 * tx, 8 * ty + 7), (8 * tx + 3, 8 * ty + 4));
        // Knowing little, so the rule's walk is timed too: the furnaces move what it follows every tick.
        var w = new Scenario(Layout.Parse(Rows(tile), Rows(under), [.. cables]) with { Known = Content.Research.StartKnown }, doubled: true);
        foreach (var m in w.M.Grid.Machines)
            if (m.Kind == "furnace") w.FillCrate(m.Id, ("scrapChunk", 10), ("planks", 50));
        // Aired first, so the timed ticks burn, smelt and breathe.
        Time(w.World, 100, _ => []);
        var ticks = Time(w.World, 300, _ => []);
        var furnaces = w.M.Grid.Machines.Where(m => m.Kind == "furnace").ToList();
        int burning = furnaces.Count(m => w.M.Furnace.At(m.Id).Burning);
        output.WriteLine($"{w.M.Grid.Machines.Count} machines, {burning} of {furnaces.Count} furnaces burning");
        output.WriteLine($"tick: {ticks.Mean:F3} ms mean, {ticks.Max:F3} ms max");
        Assert.True(burning > 1000, "the machines stand idle");
        // Thousands of machines, more than a world will hold: twice the budget. A desk took about 2.6 ms before liquid oxygen,
        // 3.2–3.7 ms with a vaporizer and a panel to each room, 4 by 2026-11-16; 3.1 once the panels' stars were kept.
        Assert.True(ticks.Mean < Within(4), "a tick is far over its budget");
    }

    /// <summary>
    /// The rule's walk (docs/decisions/2026-11-05-the-board.md) at its dearest: nothing known yet, every part looked up, and something counted before
    /// every pass, as a world of busy furnaces has. Timed by itself: its share is too small to tell from a whole tick's noise.
    /// </summary>
    [Fact]
    public void TheRulesWalkTakesAFractionOfATick()
    {
        var w = new Scenario(Layout.Parse(["##########", "#II......#", "#II......#", "#II......#", "##########"], null) with { Known = [] }, doubled: true).Run();
        const int Passes = 2000;
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < Passes; i++)
        {
            w.M.Knowledge.Obtain("scrapChunk", 1);
            w.M.Research.Walk();
        }
        clock.Stop();
        double mean = clock.Elapsed.TotalMilliseconds / Passes;
        output.WriteLine($"a walk: {mean:F4} ms mean");
        Assert.True(mean < Within(0.2), $"a walk takes {mean:F4} ms");
    }

    /// <summary>
    /// Drones (0062): four bays of four drones in one aired hall with 43 machines, furnaces along it burning and smelting
    /// chunks from crates of chunks and planks, so their inputs want refilling and their scrap carrying off the whole time:
    /// every bay floods its zone each look, every drone looks again from where it is after each job and finds its path
    /// from each cell it enters.
    /// </summary>
    [Fact]
    public void KeepsFourBaysOfFourDronesAmongFortyMachinesUnderBudget()
    {
        // The hall, rows 0–15, and under its hull in space its air plant (liquid-oxygen). Behind glass the hall leaks less
        // than the 16 units a tick its sixteen vaporizers make; on one gas line up to the vents they fill it as fast as a room
        // fills, four cells a tick; four filled tanks on one liquid line under them, thirteen panels powering them.
        const int W = 72, H = 16, Below = 8, Vaporizers = 16, Panels = 13;
        var rows = Enumerable.Range(0, H + Below).Select(y => (y >= H ? new string(' ', W) : y == 0 || y == H - 1 ? new string('#', W) : "#" + new string('.', W - 2) + "#").ToCharArray()).ToArray();
        var under = Enumerable.Range(0, H + Below).Select(_ => new string(' ', W).ToCharArray()).ToArray();
        void Stamp(char c, int x, int y, int w, int h)
        {
            for (int dy = 0; dy < h; dy++)
                for (int dx = 0; dx < w; dx++) rows[y + dy][x + dx] = c;
        }
        void Pipe(int x0, int x1, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) under[y][x] = '-';
        }
        foreach (int x in new[] { 6, 24, 42, 60 })
        {
            Stamp('R', x, 12, 2, 2);
            Stamp('V', x + 7, 13, 1, 1);
            // From the vent down through the hull to the gas line.
            Pipe(x + 7, x + 7, 13, H);
        }
        for (int k = 0; k < 17; k++) Stamp('K', 3 + 4 * k, 3, 2, 1);
        for (int k = 0; k < 11; k++) Stamp('F', 4 + 6 * k, 7, 2, 2);
        foreach (int x in new[] { 10, 30, 50 }) Stamp('K', x, 10, 2, 1);
        // The gas line on row 16, each vaporizer's output (its top right character's right cell) up to it; the liquid line
        // on row 19, each vaporizer's input down to it and each tank's output, on its right, round and up to it.
        Pipe(4, 67, H, H);
        Pipe(2, 62, H + 3, H + 3);
        var cables = new List<((int, int), (int, int))>();
        for (int k = 0; k < Vaporizers; k++)
        {
            int c = 2 + 4 * k;
            Stamp('G', c, H + 1, 2, 2);
            Pipe(c + 1, c + 2, H + 1, H + 1);
            Pipe(c, c, H + 2, H + 2);
            if (k > 0) cables.Add(((c - 4, H + 1), (c, H + 1)));
        }
        foreach (int t in new[] { 4, 20, 36, 52 })
        {
            Stamp('T', t, H + 4, 2, 2);
            Pipe(t + 1, t + 2, H + 5, H + 5);
            Pipe(t + 2, t + 2, H + 3, H + 5);
            under[H + 4][t + 1] = 'o';
        }
        for (int j = 0; j < Panels; j++)
        {
            Stamp('P', 2 + 4 * j, H + 7, 3, 1);
            cables.Add(((2 + 4 * j, H + 7), (2 + 4 * j, H + 1)));
        }
        var w = new Scenario(Layout.Parse([.. rows.Select(r => new string(r))], [.. under.Select(r => new string(r))], cables), doubled: true);
        // Glass behind the hall, laid in creative: with leaks tripled (playtest 2026-11-06) scrap would leak more than sixteen make.
        int hall = w.M.Rooms.RoomAt(w.At(1, 1))!.Value;
        var cells = Enumerable.Range(0, w.M.Rooms.RoomOfCells.Length).Where(c => w.M.Rooms.RoomAt(c) == hall).ToList();
        w.Do(new Items.SetCreative(true));
        foreach (int cell in cells) w.Do(new ClearAt(cell, "back"));
        w.Run();
        foreach (int cell in cells) w.Do(new Place(cell, Placement.BackWall("glass")));
        w.Do(new Items.SetCreative(false)).Run();
        Assert.True(w.M.Grid.Machines.Count >= 40);
        foreach (var bay in w.M.Grid.MachinesOf(Content.Logistics.Bay)) LogisticsTests.Dock(w, bay.Id, 4);
        var crates = w.M.Grid.MachinesOf("crate").Where(c => c.Cell == w.At(c.Cell % w.M.Grid.Width / 2, 3)).ToList();
        for (int k = 0; k < crates.Count; k += 2)
            w.FillCrate(crates[k].Id, [.. Enumerable.Repeat(("scrapChunk", 10), 12), .. Enumerable.Repeat(("planks", 50), 4)]);
        foreach (var f in w.M.Grid.MachinesOf("furnace")) w.Put(0, new Items.Stack("scrapChunk", 1), crate: f.Id).Put(1, new Items.Stack("planks", 10), crate: f.Id);
        // Aired, and the drones under way, before the timed ticks.
        w.Run(600);
        int flying = 0;
        var ticks = Time(w.World, 600, i =>
        {
            flying += w.M.Logistics.Drones.Count;
            return [];
        });
        output.WriteLine($"{w.M.Grid.Machines.Count} machines, {w.M.Logistics.Drones.Count} drones flying, {flying / 600.0:F1} on average");
        output.WriteLine($"tick: {ticks.Mean:F3} ms mean, {ticks.Max:F3} ms max");
        Assert.True(flying > 600 * 8, "the drones stand docked");
        // A desk takes about 1.3 ms.
        Assert.True(ticks.Mean < Within(4), "a tick is far over its budget");
    }

    /// <summary>
    /// Salvage drones (salvage-drones): four bays of a drone and two salvage drones each in an aired hall, a door in its right
    /// wall to space, the stream as it comes and forty stacks floating out there: every look floods the bay's zone through
    /// vacuum too, and every salvage drone searches its way from each cell it enters, out and back.
    /// </summary>
    [Fact]
    public void KeepsFourBaysOfTwelveDronesSalvagingAmongFloatingStacksUnderBudget()
    {
        string[] rows =
        [
            "######################                        ",
            "#..TTV.......TTV.....#                        ",
            "#..TTV.......TTV.....#                        ",
            "#....................#                        ",
            "#KK.KK.KK............D                        ",
            "#........RR.RR.RR.RR.D                        ",
            "#KK.KK.KKRR.RR.RR.RR.D                        ",
            "######################                        ",
        ];
        string[] under = ["", "   o         o", "   ---       ---"];
        var w = LogisticsTests.Aired(rows, under, drones: 1);
        int width = w.M.Grid.Width;
        var bays = w.M.Grid.MachinesOf(Content.Logistics.Bay);
        Assert.Equal(4, bays.Count);
        foreach (var bay in bays)
        {
            w.Put(1, SalvageTests.Salvager(), crate: bay.Id).Put(2, SalvageTests.Salvager(), crate: bay.Id);
            w.Put(SalvageTests.FuelSlot, new Items.Stack(Content.Crew.Canister, Content.Items.Get(Content.Crew.Canister).Stack), crate: bay.Id);
        }
        // Forty stacks out in space, thrown forward as fast as the ship leaves them, so they wait there.
        for (int k = 0; k < 40; k++)
        {
            w.M.Items.LayDown(new Items.Stack("plate", 5), w.SpotOf((k % 8 * 2) * width + 46 + k / 8 * 6));
            w.M.Items.Floor[^1].Vx = Content.Floor.SpaceDrift;
        }
        w.Run(100);
        int flying = 0;
        var ticks = Time(w.World, 600, i =>
        {
            flying += w.M.Logistics.Drones.Count(d => d.Stack.Item == Content.Logistics.SalvageDrone);
            return [];
        });
        output.WriteLine($"{w.M.Items.Floor.Count} stacks left, {flying / 600.0:F1} salvage drones flying on average");
        output.WriteLine($"tick: {ticks.Mean:F3} ms mean, {ticks.Max:F3} ms max");
        Assert.True(flying > 600 * 4, "the salvage drones stand docked");
        Assert.True(ticks.Mean < Within(4), "a tick is far over its budget");
    }

    /// <summary>The axe hit from inside <paramref name="cell"/>, aimed up: it strikes that cell's wall alone.</summary>
    private static Building.Hew HewAt(int cell, int width) =>
        new(Content.Weapons.Axe.Item, cell % width * 1000 + 500, cell / width * 1000 + 500, HewTesting.Up);
}

/// <summary>The budget tests run with no other test beside them, so their timings are the sim's alone.</summary>
[CollectionDefinition(nameof(BudgetTests), DisableParallelization = true)]
public class BudgetTestsAlone;
