using System.Text.Json.Nodes;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Sim.Creatures;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Debris;
using Stillwake.Sim.Items;
using Xunit;
using DebrisSpec = Stillwake.Content.Debris;
using Inventory = Stillwake.Content.Inventory;
using Tune = Stillwake.Content.Creatures;

namespace Stillwake.Sim.Tests;

/// <summary>
/// Creatures in open space (space-layers, A-4): past the ship's grid is open space for them too, within <c>Space.Reach</c>. A catcher
/// hunts a hero far out round the hull, a sentry rides its wreck past the grid, and every hero keeps the creatures round it.
/// </summary>
public class OpenSpaceCreaturesTests
{
    private const int Unit = CreaturesModule.Unit;
    private static readonly Tune.Species Catcher = Tune.Catcher;

    /// <summary>200×60 cells of space, a wall of hull down column 150 from top to bottom: round it is only past the grid.</summary>
    private static Scenario Walled() =>
        new(Layout.Parse([.. Enumerable.Range(0, 60).Select(_ => new string(' ', 150) + '#' + new string(' ', 49))]));

    /// <summary>Hero <paramref name="peer"/> at <paramref name="at"/>, in creative mode or out of it.</summary>
    private static Scenario Out(Scenario w, Spot at, bool creative = true, int peer = 0) =>
        w.Do(new SetCreative(creative) { From = peer }).Do(new Enter(at.X, at.Y) { From = peer }).Run();

    private static Spot SpotOf(Creature c) => new(Spot.Down(c.X, Unit), Spot.Down(c.Y - 1, Unit));

    private static bool Near(Spot a, Spot b, int cells) => Math.Abs((long)a.X - b.X) <= cells && Math.Abs((long)a.Y - b.Y) <= cells;

    [Fact]
    public void ACatcherHuntsAHeroFiveHundredCellsOutRoundTheHullAndShootsIt()
    {
        var hero = new Spot(700, 30);
        var w = Out(Walled(), hero, creative: false);
        var who = w.M.Crew.HeroOf(0)!;
        (who.Need, who.Wanted) = (Content.Wanted.NeedLeast, Content.Wanted.NeedLeast);
        Creature? c = null;
        for (int t = 0; t < 4 * Tune.Beat && c == null; t++)
        {
            w.Run();
            c = w.M.Creatures.Creatures.SingleOrDefault(k => k.Species == Catcher.Id);
        }
        Assert.NotNull(c);
        // Come out past the ship's grid, in no wall.
        Assert.Null(w.M.Grid.CellOf(SpotOf(c)));
        // Put the far side of the hull, its way to its quarry round it.
        (c.X, c.Y, c.VX, c.VY, c.Path) = (w.M.Creatures.Middle(100), 31 * Unit, 0, 0, null);
        int hurts = who.Hurts, passed = -1, highest = int.MaxValue, lowest = int.MinValue;
        for (int t = 0; t < 1500 && (who.Hurts == hurts || passed < 0); t++)
        {
            w.Do(new Enter(hero.X, hero.Y)).Run();
            Assert.False(w.M.Creatures.Overlaps(Catcher.Body, c.X, c.Y), $"in the hull at {SpotOf(c)}");
            if (passed < 0) (highest, lowest) = (Math.Min(highest, SpotOf(c).Y), Math.Max(lowest, SpotOf(c).Y));
            if (passed < 0 && c.X > w.M.Creatures.Middle(151)) passed = t;
            Assert.False(c.Dead);
        }
        Assert.True(passed >= 0, $"stuck at {SpotOf(c)}");
        // Round the hull it went past the grid's top or bottom.
        Assert.True(highest < 0 || lowest >= 60, $"rows {highest} to {lowest}");
        Assert.True(who.Hurts > hurts, $"unhurt, it at {SpotOf(c)}");
    }

    [Fact]
    public void WithTheOnlyHeroFarOutTheCreaturesRoundItAreKept()
    {
        var hero = new Spot(700, 30);
        var w = Out(Walled(), hero);
        var debris = (DebrisState)w.M.Debris.Slice;
        for (int i = 0; i < 12; i++)
            debris.Pieces.Add(new Piece { Id = debris.NextId++, Zone = DebrisSpec.Far.Id, Item = "engineBlock", X = (hero.X + 30) * Unit, Y = (hero.Y - 30 + 5 * i) * Unit, Start = (hero.X + 30) * Unit, SeenAt = debris.Clock });
        w.Run();
        var guards = w.M.Creatures.Creatures.ToList();
        Assert.NotEmpty(guards);
        w.Run(2 * Tune.Linger);
        Assert.All(guards, g => Assert.False(g.Dead));
        Assert.Equal(guards.Select(g => g.Id), w.M.Creatures.Creatures.Where(g => guards.Contains(g)).Select(g => g.Id));
    }

    [Fact]
    public void TwoHeroesFiveThousandCellsApartEachKeepTheirOwnPiecesLootAndCreatures()
    {
        Spot[] heroes = [new(-2400, 30), new(2600, 30)];
        var w = Out(Out(Walled(), heroes[0]), heroes[1], peer: 1).GiveItems(0, ("scrap", 5)).GiveItems(1, ("scrap", 5));
        var debris = (DebrisState)w.M.Debris.Slice;
        for (int h = 0; h < 2; h++)
        {
            for (int i = 0; i < 12; i++)
                debris.Pieces.Add(new Piece
                {
                    Id = debris.NextId++,
                    Zone = DebrisSpec.Far.Id,
                    Item = "engineBlock",
                    X = (heroes[h].X + 30) * Unit,
                    Y = (heroes[h].Y - 30 + 5 * i) * Unit,
                    Start = (heroes[h].X + 30) * Unit,
                    SeenAt = debris.Clock,
                });
            var slot = new Items.Place(w.M.Items.Inventory(h).Select((s, i) => (s, i)).First(t => t.s?.Item == "scrap").i);
            w.Do(new Drop(slot, 3, heroes[h] with { X = heroes[h].X - 5 }, 0) { From = h });
        }
        w.Run(2 * Tune.Linger);
        for (int h = 0; h < 2; h++)
        {
            var at = heroes[h];
            Assert.Contains(w.M.Debris.Pieces, p => Near(Spot.Under(p.X, p.Y), at, 160));
            Assert.Contains(w.M.Items.Floor, s => s.Item == "scrap" && Near(s.Spot, at, 160));
            Assert.Contains(w.M.Creatures.Creatures, c => !c.Dead && Near(SpotOf(c), at, 160));
        }
        Assert.Empty(w.Refusals);
    }

    [Fact]
    public void AFormatEightyCreaturesPathAndPlacesHeldAsCellsAreForgottenAndItHuntsOn()
    {
        var w = Out(Walled(), new Spot(100, 30), creative: false);
        var who = w.M.Crew.HeroOf(0)!;
        (who.Need, who.Wanted) = (Content.Wanted.NeedLeast, Content.Wanted.NeedLeast);
        for (int t = 0; t < 4 * Tune.Beat && !w.M.Creatures.Creatures.Any(); t++) w.Run();
        int id = Assert.Single(w.M.Creatures.Creatures).Id;
        var save = JsonNode.Parse(w.World.Save())!.AsObject();
        save["format"] = 80;
        var saved = save["slices"]!["creatures"]!["creatures"]!.AsArray().Single(c => c!["id"]!.GetValue<int>() == id)!.AsObject();
        // As format 80 held them: a path of cells, each times four plus its kind; places as a cell plus one.
        saved["path"] = new JsonArray(4 * (30 * 200 + 120), 4 * (30 * 200 + 121));
        string[] cells = ["aim", "blinkAt", "blinkTo", "driftX", "driftY", "held", "sampleX", "sampleY", "sought", "spot"];
        var kept = saved["mem"]!.AsArray().Select(n => n!["key"]!.GetValue<string>()).Where(k => !cells.Contains(k)).ToList();
        var notes = saved["mem"]!.AsArray().Where(n => kept.Contains(n!["key"]!.GetValue<string>())).Select(n => (n!["key"]!.GetValue<string>(), n["value"]!.GetValue<int>()))
            .Concat(cells.Select((k, i) => (k, 6001 + i))).OrderBy(n => n.Item1, StringComparer.Ordinal);
        saved["mem"] = new JsonArray([.. notes.Select(n => new JsonObject { ["key"] = n.Item1, ["value"] = n.Item2 })]);
        w.Reload(Migrations.Upgrade(save.ToJsonString()));
        var c = w.M.Creatures.Creatures.Single();
        Assert.Null(c.Path);
        Assert.Equal(kept, c.Mem!.Select(n => n.Key));
        Assert.Equal(0, CreaturesModule.Hunting(c));
        w.Run(200);
        Assert.False(c.Dead);
        Assert.Equal(0, CreaturesModule.Hunting(c));
    }

    /// <summary>A point in thousandths: on the grid, by it, or far out, up to <paramref name="far"/> cells.</summary>
    private static Gen<(int X, int Y)> Point(int far) =>
        from kind in Gen.Choose(0, 2)
        from x in kind switch { 0 => Gen.Choose(0, 200 * Unit), 1 => Gen.Choose(-40 * Unit, 240 * Unit), _ => Gen.Choose(-far * Unit, far * Unit) }
        from y in kind switch { 0 => Gen.Choose(0, 60 * Unit), 1 => Gen.Choose(-40 * Unit, 100 * Unit), _ => Gen.Choose(-far * Unit, far * Unit) }
        select (x, y);

    /// <summary>
    /// Lines, half of them from a cell's middle to another's, as a creature looks at a hero, so some pass a wall's corner exactly;
    /// some from a cell's corner.
    /// </summary>
    private static Gen<((int X, int Y) From, (int X, int Y) To)> Lines(int far) =>
        from a in Point(far)
        from b in Point(far)
        from kind in Gen.Choose(0, 3)
        select kind switch
        {
            0 => ((Spot.Down(a.X, Unit) * Unit, Spot.Down(a.Y, Unit) * Unit), b),
            1 or 2 => ((Spot.Down(a.X, Unit) * Unit + Unit / 2, Spot.Down(a.Y, Unit) * Unit + Unit / 2), (Spot.Down(b.X, Unit) * Unit + Unit / 2, Spot.Down(b.Y, Unit) * Unit + Unit / 2)),
            _ => (a, b),
        };

    /// <summary>
    /// Where past the grid is open, a line of sight (<c>FirstSolid</c>) and a body's way (<c>Clear</c>) walk only their part over
    /// the grid: each answers as the whole walk does, on lines from and to far off the grid, walls drawn at random.
    /// </summary>
    [Property(MaxTest = 60)]
    public Property ALineAndAWayWalkedOverTheGridOnlyAnswerAsTheWholeWalk() => Prop.ForAll(
        Gen.Choose(0, int.MaxValue).ToArbitrary(), Lines(3000).ArrayOf(150).ToArbitrary(), (seed, lines) =>
        {
            var rng = new Rng(new RngState { S = (uint)seed });
            int density = 1 + (int)rng.Below(30);
            var rows = Enumerable.Range(0, 60).Select(_ => new string([.. Enumerable.Range(0, 200).Select(_ => rng.Below(100) < density ? '#' : ' ')]));
            var w = new Scenario(Layout.Parse([.. rows]));
            var m = w.M.Creatures;
            var body = Catcher.Body;
            foreach (var ((x0, y0), (x1, y1)) in lines)
            {
                Spot? whole = null;
                Rays.Walk(x0, y0, (long)x1 - x0, (long)y1 - y0, at =>
                {
                    if (!m.Stops(at)) return false;
                    whole = at;
                    return true;
                });
                if (m.FirstSolid(x0, y0, x1, y1) != whole) return false.Label($"sight ({x0}, {y0}) to ({x1}, {y1}): {whole}");
                // A body's way from where it may stand, as Clear walks it all: in steps of half a cell.
                if (m.Overlaps(body, x0, y0)) continue;
                long dx = (long)x1 - x0, dy = (long)y1 - y0;
                int steps = (int)Math.Max(1, (Math.Max(Math.Abs(dx), Math.Abs(dy)) + Unit / 2 - 1) / (Unit / 2));
                bool clear = true;
                for (int i = 1; i <= steps && clear; i++) clear = !m.Overlaps(body, x0 + (int)(dx * i / steps), y0 + (int)(dy * i / steps));
                if (m.Clear(body, x0, y0, x1, y1) != clear) return false.Label($"way ({x0}, {y0}) to ({x1}, {y1}): {clear}");
            }
            return true.ToProperty();
        });

    /// <summary>A review's case: a line from far off through a wall cell's exact corner is stopped by it, as the whole walk is.</summary>
    [Fact]
    public void ALineFromFarOffThroughAWallsCornerIsStoppedByIt()
    {
        var rows = Enumerable.Range(0, 60).Select(y => new string([.. Enumerable.Range(0, 200).Select(x => (x, y) == (58, 19) ? '#' : ' ')]));
        var m = new Scenario(Layout.Parse([.. rows])).M.Creatures;
        Assert.Equal(new Spot(58, 19), m.FirstSolid(60_500, 20_500, m.Middle(-1465), m.Middle(-285)));
        Assert.False(m.Sees(60_500, 20_500, (-1465, -285)));
    }
}
