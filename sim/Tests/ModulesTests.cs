using Stillwake.Sim.Grid;
using Xunit;
using Structure = Stillwake.Content.Structure;

namespace Stillwake.Sim.Tests;

/// <summary>
/// The generic suites (packages/sim/src/modules/modules.test.ts): they hold for every registered
/// module without a test of its own.
/// </summary>
public class ModulesTests
{
    /// <summary>
    /// Up to three random commands drawn from the fuzz generators of the modules of each sender's surface, and now and
    /// then the world's own (0076): surfaces opened, heroes moved between them.
    /// </summary>
    internal static List<Command> RandomCommands(World world, Rng rng)
    {
        var commands = new List<Command>();
        for (uint n = rng.Below(4); n > 0; n--)
        {
            // Senders with gaps, so what a module keeps per sender is made out of order too.
            int from = (int)rng.Below(5);
            var fuzzable = world.ModulesOn(world.SurfaceOf(from)).Where(m => m.Fuzzes).ToList();
            var c = rng.Below(40) == 0 || fuzzable.Count == 0 ? world.Fuzz(rng, from) : fuzzable[(int)rng.Below((uint)fuzzable.Count)].Fuzz(rng, from);
            if (c != null) commands.Add(c);
        }
        return commands;
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(7u)]
    [InlineData(2026u)]
    // Saved with loot seen far off (Debris' StacksSeen) as the fuzz stands today; OpenSpaceDebrisTests holds that case for sure.
    [InlineData(22u)]
    public void SavesLoadsAndPlaysOnTheSame(uint seed)
    {
        var rng = new Rng(new RngState { S = seed });
        var played = new Registry();
        var world = World.Create(seed, Registry.Wreck, played.All);
        for (int i = 0; i < 100; i++) world.Step(RandomCommands(world, rng));

        var loaded = World.Load(world.Save(), new Registry().All);
        Assert.Equal(world.Hash(), loaded.Hash());
        for (int i = 0; i < 100; i++)
        {
            var commands = RandomCommands(world, rng);
            world.Step(commands);
            loaded.Step(commands);
        }
        Assert.Equal(world.Hash(), loaded.Hash());
    }

    [Theory]
    [InlineData(3u)]
    [InlineData(42u)]
    public void KeepsTwoWorldsFedTheSameCommandsAlike(uint seed)
    {
        var rng = new Rng(new RngState { S = seed });
        var a = new Registry();
        var b = new Registry();
        var first = World.Create(seed, Registry.Wreck, a.All);
        var second = World.Create(seed, Registry.Wreck, b.All);
        for (int i = 0; i < 300; i++)
        {
            var commands = RandomCommands(first, rng);
            first.Step(commands);
            second.Step(commands);
            Assert.Equal(first.Hash(), second.Hash());
        }
    }

    /// <summary>A wall, door or back wall built, toggled or taken apart somewhere in the ship's area, hull included.</summary>
    private static Command ShipEdit(GridModule grid, Rng rng, int x0, int y0, int width, int height)
    {
        int cell = (y0 + (int)rng.Below((uint)height)) * grid.Width + x0 + (int)rng.Below((uint)width);
        if (rng.Below(4) == 0)
            return grid.BackLayer[cell] == Back.Wall ? new ClearAt(cell, "back") : new Place(cell, Placement.BackWall());
        int structure = grid.StructureAt(cell);
        if (structure == Structure.Empty) return new Place(cell, rng.Below(2) == 0 ? Placement.Wall() : new Placement("structure", "door"));
        if (structure is Structure.DoorClosed or Structure.DoorOpen && rng.Below(2) == 0) return new SetDoor(cell, structure == Structure.DoorClosed);
        return new ClearAt(cell, "structure");
    }

    /// <summary>A cell in the box given emptied if anything is built there, otherwise walled or backed.</summary>
    private static Command[] SpaceEdit(GridModule grid, Rng rng, int x0, int y0, int width, int height)
    {
        int cell = (y0 + (int)rng.Below((uint)height)) * grid.Width + x0 + (int)rng.Below((uint)width);
        if (grid.StructureAt(cell) != Structure.Empty || grid.BackLayer[cell] != Back.None)
            return [new ClearAt(cell, "structure"), new ClearAt(cell, "back")];
        return [new Place(cell, rng.Below(2) == 0 ? Placement.Wall() : Placement.BackWall())];
    }

    /// <summary>
    /// What modules keep between ticks — rooms found again around a change, the air's survey, leaks and
    /// orders — is what a load finds from scratch: a world loaded from the live one's save before every
    /// tick, fed the same commands, hashes the same after it. Closed rooms, each two cells above its tile's channel of space where the panels feeding its
    /// vaporizer stand (liquid-oxygen), the drawing doubled (0104), so
    /// changes are followed around them; builds out in space above, so breaches flood a ship's box that
    /// grows and shrinks; with the air read every tick, as an open panel does, and without; and a few ticks
    /// that write more than the grid's log holds, so every reader finds what it follows again from scratch.
    /// </summary>
    [Theory]
    [InlineData(5u, false, false)]
    [InlineData(5u, true, false)]
    [InlineData(10u, true, false)]
    [InlineData(5u, false, true)]
    public void KeepsWhatItFollowsBetweenTicksAsAWorldLoadedEveryTickFindsIt(uint seed, bool readAir, bool walks)
    {
        var layout = BudgetTests.Reference(38, 30, shipWidth: 32, shipHeight: 24, margin: 3).Doubled();
        // With little known and one short of the furnace's parts, the rule has something to grant mid-run (docs/decisions/2026-11-05-the-board.md).
        if (walks) layout = layout with { Known = Content.Research.StartKnown };
        var rng = new Rng(new RngState { S = seed });
        // The edits that grow and shrink what is built draw their own numbers: a module's fuzz drawing more never starves them.
        var edits = new Rng(new RngState { S = seed });
        var live = new Registry();
        var world = World.Create(seed, layout, [.. live.All, new Builder(live)]);
        int around = 0, grown = 0, shrunk = 0, behind = 0;
        if (walks) live.Knowledge.Find(0, "scrapChunk");
        for (int i = 0; i < 400; i++)
        {
            if (walks && i == 200)
            {
                Assert.False(live.Knowledge.Knows(0, "furnace"));
                live.Knowledge.Find(0, "hullPlate");
            }
            if (readAir && live.Rooms.All.Count > 0)
            {
                live.Atmosphere.RoomsAir();
                live.Atmosphere.StatusOf(live.Rooms.All[0].Id);
            }
            var loaded = new Registry();
            var copy = World.Load(world.Save(), [.. loaded.All, new Builder(loaded)]);
            var commands = RandomCommands(world, rng);
            if (edits.Below(2) == 0) commands.Add(ShipEdit(live.Grid, edits, 6, 6, 64, 48));
            // Out in the space above the ship, so what is built grows and shrinks.
            if (edits.Below(3) == 0) commands.AddRange(SpaceEdit(live.Grid, edits, 38, 0, 2, 6));
            // Now and then a wall in space built and cleared more times in a tick than the grid's log holds: every reader falls
            // behind it. A door would take one toggle a swing (2026-11-04-door-swing).
            int blank = 36;
            if (i % 100 == 60 && live.Grid.StructureAt(blank) == Structure.Empty && live.Grid.BackLayer[blank] == Back.None)
            {
                commands.AddRange(Enumerable.Range(0, ChangeLog.DefaultCapacity + 2)
                    .Select(k => k % 2 == 0 ? (Command)new Place(blank, Placement.Wall()) : new ClearAt(blank, "structure")));
                // With a vent or a tank taken apart, which only the log would tell the air of.
                var gone = live.Grid.MachinesOf(i % 200 == 60 ? "vent" : "tank");
                if (gone.Count > 0) commands.Add(new ClearAt(gone[(int)rng.Below((uint)gone.Count)].Cell, "machine"));
            }
            int version = live.Rooms.Version;
            var built = live.Grid.Built;
            int gridWas = live.Grid.Version;
            world.Step(commands);
            copy.Step(commands);
            if (live.Rooms.ChangedSince(version) is { Count: > 0 }) around++;
            if (live.Grid.Built.Height > built.Height) grown++;
            if (live.Grid.Built.Height < built.Height) shrunk++;
            if (live.Grid.ChangedSince(gridWas) == null) behind++;
            Assert.True(world.Hash() == copy.Hash(), $"tick {i}: the world differs from one loaded before it");
        }
        if (walks) Assert.True(live.Knowledge.Knows(0, "furnace"), "the rule granted nothing");
        Assert.True(around > 30, $"rooms found around a change {around} times");
        Assert.True(grown > 3 && shrunk > 3, $"the built box grew {grown} times and shrank {shrunk}");
        Assert.True(behind >= 2, $"the log was outrun {behind} times");
    }

    /// <summary>
    /// A hull a wall down its bow, ten debris nets hung on it, the stream already out and catching (docs/decisions/2026-11-03-debris-net.md): what
    /// Debris' fuzz draws <c>Collect</c> on, most of its draws refused elsewhere. The stream runs its whole way off the grid too
    /// (space-layers), some 260 columns and its margin's rows past the hull's, so the hull is tall and the run long for it to reach the nets.
    /// </summary>
    private static readonly Layout Nets = Layout.Parse(
        [.. Enumerable.Range(0, 68).Select(y => y is >= 4 and < 64 ? "    #nn".PadRight(40) : new string(' ', 40))]) with
    { DebrisAtStart = Content.Debris.Max };

    [Theory]
    [InlineData(4u)]
    [InlineData(11u)]
    public void SavesLoadsAndKeepsTwoWorldsAlikeWhileDebrisNetsCatchAndAreCollected(uint seed)
    {
        var rng = new Rng(new RngState { S = seed });
        var (a, b) = (new Registry(), new Registry());
        var first = World.Create(seed, Nets, a.All);
        var second = World.Create(seed, Nets, b.All);
        int collected = 0, held = 0;
        for (int i = 0; i < 1200; i++)
        {
            var commands = RandomCommands(first, rng);
            var refused = first.Step(commands);
            second.Step(commands);
            collected += commands.Count(c => c is Debris.Collect && !refused.Any(r => r.Command == c));
            held = Math.Max(held, a.Debris.Held.Count);
            Assert.Equal(first.Hash(), second.Hash());
            if (i % 50 != 25) continue;
            var loaded = World.Load(first.Save(), new Registry().All);
            Assert.Equal(first.Hash(), loaded.Hash());
            second = loaded;
        }
        Assert.True(held > 0 && collected > 0, $"nets held {held} at most and {collected} collects applied");
    }

    /// <summary>
    /// The suites aboard a vessel world with its guards at their docks (derelict-guards): two worlds fed the same commands kept alike while
    /// the fuzz runs on the vessel's modules too and the hero steps into one dock's room after another, waking its guard, then stands in
    /// the first escort's hall (a liner's) to be shot at; then the one saved, loaded and played on beside the live one. Aboard a wreck too,
    /// its guards awake from birth.
    /// </summary>
    [Theory]
    [InlineData("freighter", 6u, false)]
    [InlineData("freighter", 13u, false)]
    [InlineData("liner", 6u, false)]
    [InlineData("freighter", 6u, true)]
    [InlineData("liner", 6u, true)]
    public void KeepsTwoWorldsAlikeAndSavesLoadsAndPlaysOnAboardAVesselWithItsGuardsAwake(string cls, uint seed, bool wrecked)
    {
        var rng = new Rng(new RngState { S = seed });
        var (a, b) = (new Registry(), new Registry());
        var first = World.Create(seed, Registry.Wreck, a.All);
        var second = World.Create(seed, Registry.Wreck, b.All);
        void Both(Command c)
        {
            first.Step([c]);
            second.Step([c]);
        }
        Both(new EnterCell(a.Crew.Spawn).On(a.Grid));
        Both(new Places.Find(cls, Wrecked: wrecked));
        var contact = a.Places.Contacts[^1];
        Both(new Places.Jump(contact.Id));
        var aboard = Registry.On(first, first.SurfaceOf(0));
        Assert.NotEmpty(aboard.Creatures.Docks);
        Assert.Equal(aboard.Creatures.Docks.Count, aboard.Creatures.Creatures.Count);
        Assert.Equal(first.Hash(), second.Hash());
        // A cell on each dock's room's floor, a hero's body's middle there: its guard's cabin; the first escort's hall's left end last.
        var vessel = Shipyard.Build(Content.Vessels.Class(cls)!, contact.Seed, contact.Wreck).Vessel;
        int m = Content.Vessels.Margin, width = aboard.Grid.Width;
        var rooms = aboard.Creatures.Docks.Select(d => vessel.Compartments[d.Room]).ToList();
        var cabins = rooms.Select(r => (m + r.Floor - 3) * width + m + r.Left + r.Width / 2).ToList();
        int? hall = aboard.Creatures.Docks.Select((d, i) => (d, i)).Where(t => t.d.Species == Content.Creatures.Escort.Id)
            .Select(t => (int?)((m + rooms[t.i].Floor - 3) * width + m + rooms[t.i].Left + 1)).FirstOrDefault();
        string gauss = Content.Creatures.Escort.Moves.OfType<Content.Creatures.Shoot>().Single().Projectile;
        bool fired = false;
        for (int i = 0; i < 200; i++)
        {
            var commands = RandomCommands(first, rng);
            if (i % 8 == 0) commands.Add(new EnterCell(i < 120 || hall == null ? cabins[i / 8 % cabins.Count] : hall.Value).On(aboard.Grid));
            first.Step(commands);
            second.Step(commands);
            Assert.Equal(first.Hash(), second.Hash());
            fired |= aboard.Creatures.Ended.Any(e => e.Projectile == gauss) || aboard.Creatures.Shots.Any(s => s.Projectile == gauss);
        }
        int woke = aboard.Creatures.Creatures.Count(c => c.Recall(Creatures.DockDrive.Woke) == 1 || c.Posture == Creatures.Posture.Waking);
        Assert.True(woke + aboard.Creatures.Docks.Count - aboard.Creatures.Creatures.Count > 0, "no guard woke");
        Assert.True(fired || hall == null, "no gauss fired");
        var loaded = World.Load(first.Save(), new Registry().All);
        Assert.Equal(first.Hash(), loaded.Hash());
        for (int i = 0; i < 100; i++)
        {
            var commands = RandomCommands(first, rng);
            first.Step(commands);
            loaded.Step(commands);
        }
        Assert.Equal(first.Hash(), loaded.Hash());
    }

    [Fact]
    public void DrawsTheCommandsOfEveryModuleThatHasAny()
    {
        foreach (var m in new Registry().All.Where(m => m.HasCommands))
            Assert.True(m.Fuzzes, $"{m.Id} has commands and no fuzz generator");
    }
}
