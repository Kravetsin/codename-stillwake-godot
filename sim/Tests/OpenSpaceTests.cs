using System.Text.Json.Nodes;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Sim.Creatures;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Debris;
using Xunit;

namespace Stillwake.Sim.Tests;

/// <summary>
/// A hero's place is a spot in the plane (space-layers, A-1): off the ship's grid every question about a place answers open
/// space; a planet's or a vessel's grid stays closed past its edge.
/// </summary>
public class OpenSpaceTests
{
    /// <summary>A lifepod in a room with no air, centred in a world of <c>Content.World</c>'s size, as a new world's wreck is.</summary>
    private const string PodRoom = """
        ###########
        #.........#
        #..OOO...S#
        #..OOO....#
        #..OOO....#
        ###########
        """;

    private const int Reach = Content.Space.Reach;

    private static Scenario World() => new(Layout.Parse(PodRoom).Doubled().InWorld());

    /// <summary>The same room in the 2048×1024 grid every world had before open space: an older save's.</summary>
    private static Scenario BigWorld() => new(Layout.Parse(PodRoom).Doubled().InWorld(2048, 1024));

    /// <summary>Spots 3 000 cells past the grid left, right, above and below, through its middle.</summary>
    private static Spot[] Away(Grid.IGridQueries grid) =>
    [
        new(-3000, grid.Height / 2), new(grid.Width - 1 + 3000, grid.Height / 2),
        new(grid.Width / 2, -3000), new(grid.Width / 2, grid.Height - 1 + 3000),
    ];

    [Fact]
    public void AHeroFarOffTheShipsGridIsAfloatUnderOpenSkyInItsAltitudesColdAndNothingIsRefused()
    {
        foreach (var spot in Away(World().M.Grid))
        {
            var w = World();
            w.Do(new Enter(spot.X, spot.Y)).Run();
            // Whole breaths there: no cell to breathe from, the suit's air spent as in any vacuum.
            w.Run(3 * Content.Crew.BreathEvery);
            Assert.Empty(w.Refusals);
            var hero = w.M.Crew.HeroOf(0)!;
            Assert.Equal(spot, hero.At);
            Assert.Null(w.M.Grid.CellOf(spot));
            // Its altitude's cold (space-layers): the hull's in the zone's rows however far aside, the layers' above, the deep's far under.
            var zone = w.M.Grid.Zone;
            int expected = spot.Y < zone.Top ? Altitudes.DegreesAt(Content.SpaceLayers.Ship, zone.Top - spot.Y)
                : spot.Y > zone.Bottom ? Content.Temperature.Deep : Content.Temperature.Hull;
            Assert.Equal(expected, w.M.Crew.TemperatureAt(spot));
            Assert.True(w.M.Rooms.Afloat(spot));
            Assert.Equal(Rooms.RoomsModule.Space, w.M.Rooms.RoomAt(spot));
            Assert.True(w.M.Crew.OpenSky(spot));
            Assert.False(w.M.Grid.Solid(spot) || w.M.Grid.Blocks(spot));
            Assert.Null(w.M.Grid.BackAt(spot));
            Assert.Equal(Content.Structure.Empty, w.M.Grid.StructureAt(spot));
        }
    }

    [Fact]
    public void ABigGridsEdgeAndTheSpotPastItReadTheSameColdByAltitude()
    {
        // Under the zone the deep's, as the field's span reaches the bottom edge; aside the hull's; above the layers' (space-layers).
        var w = BigWorld();
        var grid = w.M.Grid;
        int top = Altitudes.DegreesAt(Content.SpaceLayers.Ship, grid.Zone.Top);
        foreach (var (edge, past, degrees) in new (Spot, Spot, int)[]
        {
            (new(0, grid.Height / 2), new(-1, grid.Height / 2), Content.Temperature.Hull),
            (new(grid.Width - 1, grid.Height / 2), new(grid.Width, grid.Height / 2), Content.Temperature.Hull),
            (new(grid.Width / 2, grid.Height - 1), new(grid.Width / 2, grid.Height), Content.Temperature.Deep),
        })
            Assert.Equal((degrees, degrees), (w.M.Crew.TemperatureAt(edge), w.M.Crew.TemperatureAt(past)));
        var (topEdge, abovePast) = (new Spot(grid.Width / 2, 0), new Spot(grid.Width / 2, -1));
        Assert.Equal(top, w.M.Crew.TemperatureAt(topEdge));
        Assert.Equal(Altitudes.DegreesAt(Content.SpaceLayers.Ship, grid.Zone.Top + 1), w.M.Crew.TemperatureAt(abovePast));
    }

    [Fact]
    public void TheDeepsSpansRunFromTheFieldsLineToTheEdgeOfTodaysWorld()
    {
        // Today's 2048×1024 world round its 1024×512 zone, pinned: a smaller grid (A-6) must not move them.
        Assert.Equal((2048 - 1024) / 2 - Content.Field.Margin, Content.Field.Deep.X);
        Assert.Equal((1024 - 512) / 2 - Content.Field.Margin, Content.Field.Deep.Y);
    }

    [Fact]
    public void ANewWorldsGridIsItsBuildZoneAndTheRimEveryWayAndAnOldOnesKeepsItsSize()
    {
        var small = World().M.Grid;
        Assert.Equal((Content.World.ZoneWidth + 2 * Content.World.Rim, Content.World.ZoneHeight + 2 * Content.World.Rim), (small.Width, small.Height));
        var rim = Content.World.Rim;
        Assert.Equal(new Box(rim, rim, rim + Content.World.ZoneWidth - 1, rim + Content.World.ZoneHeight - 1), small.Zone);
        var big = BigWorld().M.Grid;
        Assert.Equal((2048, 1024, new Box(512, 256, 1535, 767)), (big.Width, big.Height, big.Zone));
    }

    /// <summary>
    /// An older save keeps its 2048×1024 grid (format 81, the last saved before open space): it loads with its saved size and zone,
    /// plays on with a hero far past it, and saves and loads again with them.
    /// </summary>
    [Fact]
    public void AnOldSavesBigGridLoadsAndPlaysOnWithItsOwnSize()
    {
        string save = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "format-81.json"));
        var m = new Registry();
        var world = Sim.World.Load(Migrations.Upgrade(save), m.All);
        var big = (2048, 1024, new Box(512, 256, 1535, 767));
        Assert.Equal(big, (m.Grid.Width, m.Grid.Height, m.Grid.Zone));
        var far = new Spot(-3000, 500);
        var rng = new Rng(new RngState { S = 7 });
        world.Step([new Enter(far.X, far.Y) { From = 0 }]);
        Assert.Equal(far, m.Crew.HeroOf(0)!.At);
        Assert.True(m.Rooms.Afloat(far) && m.Crew.OpenSky(far) && m.Grid.CellOf(far) == null);
        for (int i = 0; i < 600; i++) world.Step(ModulesTests.RandomCommands(world, rng));
        var again = new Registry();
        Sim.World.Load(world.Save(), again.All);
        Assert.Equal(big, (again.Grid.Width, again.Grid.Height, again.Grid.Zone));
    }

    /// <summary>
    /// The cold measures from the build zone, never the grid (A-1): a spot in the field, in the deep and past it reads the same
    /// degrees on an older save's big grid as on a new world's small one, though only the big grid holds some of them.
    /// </summary>
    [Fact]
    public void EverySpotReadsTheSameDegreesOnABigGridAndASmallOne()
    {
        var (small, big) = (World(), BigWorld());
        var (sz, bz) = (small.M.Grid.Zone, big.M.Grid.Zone);
        // From the zone's top-left corner: 300 cells above it and 500 to its left, and a spread of others round it.
        foreach (var (dx, dy) in new[] { (-500, -300), (500 + sz.Width, -300), (-500, 300 + sz.Height), (-64, 10), (10, -100), (-200, 40), (-900, -900), (3000, 50) })
        {
            int expected = big.M.Crew.TemperatureAt(new Spot(bz.Left + dx, bz.Top + dy));
            Assert.Equal(expected, small.M.Crew.TemperatureAt(new Spot(sz.Left + dx, sz.Top + dy)));
        }
        // Not all one cold: the hull's aside in the zone's rows, the layers' above, the field's and the deep's under.
        Assert.Equal(Content.Temperature.Hull, small.M.Crew.TemperatureAt(new Spot(sz.Left - 64, sz.Top + 10)));
        Assert.Equal(Altitudes.DegreesAt(Content.SpaceLayers.Ship, 300), small.M.Crew.TemperatureAt(new Spot(sz.Left - 500, sz.Top - 300)));
        Assert.NotEqual(Content.Temperature.Deep, small.M.Crew.TemperatureAt(new Spot(sz.Left - 64, sz.Bottom + 64)));
        Assert.Equal(Content.Temperature.Deep, small.M.Crew.TemperatureAt(new Spot(sz.Left - 500, sz.Bottom + 300)));
    }

    [Fact]
    public void AnEnterPastTheReachIsClampedToIt()
    {
        var w = World();
        var grid = w.M.Grid;
        w.Do(new Enter(int.MinValue, int.MaxValue)).Run();
        Assert.Equal(new Spot(-Reach, grid.Height - 1 + Reach), w.M.Crew.HeroOf(0)!.At);
        w.Do(new Enter(int.MaxValue, -Reach - 1)).Run();
        Assert.Equal(new Spot(grid.Width - 1 + Reach, -Reach), w.M.Crew.HeroOf(0)!.At);
        Assert.Empty(w.Refusals);
    }

    [Fact]
    public void OffAPlanetsOrAVesselsGridEveryPlaceIsSolid()
    {
        string[] rows = ["......", "......", "######"];
        foreach (string kind in new[] { Content.Surfaces.TestStrip.Id, Content.Vessels.Kinds[0].Id })
        {
            var w = new Scenario(Layout.Parse(rows) with { Kind = kind });
            foreach (var spot in Away(w.M.Grid))
            {
                Assert.True(w.M.Grid.Solid(spot) && w.M.Grid.Blocks(spot), $"{kind} at {spot}");
                Assert.NotNull(w.M.Grid.BackAt(spot));
                Assert.Null(w.M.Rooms.RoomAt(spot));
                Assert.False(w.M.Rooms.Afloat(spot));
            }
        }
    }

    /// <summary>A grid's size and a spot anywhere up to the reach past it, and once in a while on it.</summary>
    private static Arbitrary<(int Width, int Height, Spot At)> Spots() =>
        (from width in Gen.Choose(1, 40)
         from height in Gen.Choose(1, 30)
         from near in Gen.Choose(0, 1)
         from x in near == 1 ? Gen.Choose(-2, width + 1) : Gen.Choose(-Reach, width - 1 + Reach)
         from y in near == 1 ? Gen.Choose(-2, height + 1) : Gen.Choose(-Reach, height - 1 + Reach)
         select (width, height, new Spot(x, y))).ToArbitrary();

    [Property(MaxTest = 200)]
    public Property ASpotIsACellOnlyOnTheGridAndACellsSpotIsItsOwn()
    {
        return Prop.ForAll(Spots(), t =>
        {
            var w = new Scenario(Layout.Parse(Enumerable.Repeat(new string('.', t.Width), t.Height).ToArray()));
            var grid = w.M.Grid;
            bool on = t.At.X >= 0 && t.At.Y >= 0 && t.At.X < t.Width && t.At.Y < t.Height;
            int? cell = grid.CellOf(t.At);
            if (cell.HasValue != on) return false;
            if (cell is int c && (c != t.At.Y * t.Width + t.At.X || grid.SpotOf(c) != t.At)) return false;
            // Every cell's spot is on the grid and names it back.
            for (int i = 0; i < t.Width * t.Height; i++)
                if (grid.CellOf(grid.SpotOf(i)) != i) return false;
            return true;
        });
    }

    [Property(MaxTest = 300)]
    public Property TheFloorHelperRoundsDownEveryWay()
    {
        var gen = from a in Gen.Choose(-2 * Reach, 2 * Reach) from b in Gen.Choose(1, 4096) select (a, b);
        return Prop.ForAll(gen.ToArbitrary(), t =>
        {
            long q = Spot.Down(t.a, t.b);
            return q * t.b <= t.a && t.a < (q + 1) * t.b;
        });
    }

    [Fact]
    public void AFormatSeventyEightHerosCellBecomesItsSpotByItsOwnSurfacesWidth()
    {
        // Hero 0 aboard the ship, hero 1 on the strip, whose grid is narrower: each cell decoded by its own width.
        var w = World();
        w.Do(new EnterCell(w.M.Crew.Spawn) { From = 0 }).Do(new EnterCell(w.M.Crew.Spawn) { From = 1 })
            .Do(new OpenSurface(Content.Surfaces.TestStrip.Id) { From = 1 }).Run();
        w.Do(new Transfer(1) { From = 1 }).Run();
        Assert.Empty(w.Refusals);
        int shipWidth = w.M.Grid.Width, stripWidth = w.On(1).Grid.Width;
        Assert.NotEqual(shipWidth, stripWidth);
        var strip = w.On(1).Crew.HeroOf(1)!.At;

        var save = JsonNode.Parse(w.World.Save())!.AsObject();
        save["format"] = 78;
        var aboard = save["slices"]!["crew"]!["heroes"]![0]!.AsObject();
        aboard.Remove("at");
        // A cell above the grid's top row, as a client could send before spots: no sentinel, it floors to row −1.
        aboard["cell"] = -3;
        var down = save["surfaces"]!.AsArray().Select(s => s!["slices"]!["crew"]!["heroes"]!.AsArray()).Single(h => h.Count > 0)[0]!.AsObject();
        down.Remove("at");
        down["cell"] = strip.Y * stripWidth + strip.X;

        string upgraded = Migrations.Upgrade(save.ToJsonString());
        Assert.DoesNotContain("\"cell\":-3", upgraded);
        w.Reload(upgraded);
        Assert.Equal(new Spot(shipWidth - 3, -1), w.M.Crew.HeroOf(0)!.At);
        Assert.Equal(strip, w.On(1).Crew.HeroOf(1)!.At);
        w.Run(100);
        Assert.Empty(w.Refusals);
    }

    /// <summary>A piece of <paramref name="item"/> put out by hand, its middle at (<paramref name="x"/>, <paramref name="y"/>) in thousandths of a cell, <paramref name="damage"/> taken.</summary>
    private static Piece Put(Scenario w, int x, int y, string item, int damage = 0)
    {
        var debris = (DebrisState)w.M.Debris.Slice;
        var p = new Piece { Id = debris.NextId++, Zone = Content.Debris.Far.Id, Item = item, X = x, Y = y, Start = x, SeenAt = debris.Clock, Damage = damage };
        debris.Pieces.Add(p);
        SentryTests.Guarded(w);
        return p;
    }

    private const int Unit = Rays.Cell, Right = 0, Left = 128, Up = 192;
    private static readonly string Nailer = Content.Shots.Nailer.Item, Axe = Content.Weapons.Axe.Item;

    [Fact]
    public void ANailFiredPastTheShipsGridHitsAWreckOnItAndOneFiredAwayFliesItsWholeLifeThere()
    {
        // The ship's open space, 320 cells by 20; hero 0 30 cells left of it.
        var w = ShotsTests.Space();
        // Hero 1 on the grid, hero 0 off it: both keep the wreck seen (space-layers).
        w.Do(new Enter(-30, 10)).Do(new EnterCell(16 * 320 + 20) { From = 1 }).Run();
        var wreck = Put(w, 20_000, 10_000, "engineBlock");
        w.Do(new Fire(Nailer, -29_500, 10_500, Right)).Run(30);
        Assert.Empty(w.Refusals);
        Assert.Equal(Content.Shots.DamageOf(Nailer, Content.Shots.Nail.Id), wreck.Damage);

        w.Do(new Fire(Nailer, -30_500, 10_500, Left)).Run();
        var away = w.M.Creatures.Shots[^1];
        int life = away.Left, flown = 0;
        ShotEnd? end = null;
        for (; flown < 2 * life && end == null; flown++)
        {
            w.Run();
            end = w.M.Creatures.Ended.Any(e => e.Id == away.Id) ? w.M.Creatures.Ended.Single(e => e.Id == away.Id) : null;
        }
        // Its life spent, not cut at the grid it never met: where it last flew, nothing met.
        Assert.Equal(life, flown);
        Assert.NotNull(end);
        var e = end.Value;
        Assert.False(e.Met);
        Assert.Equal(10, e.At.Y);
        Assert.True(e.At.X <= -30 - Content.Shots.Nailer.Reach + 1, $"{e.At}");
    }

    [Fact]
    public void AnAxeOnTheShipsEdgeStrikesAWreckPastIt()
    {
        var w = ShotsTests.Space();
        w.Do(new Enter(0, 10)).Run();
        // Put out and struck on one tick, the command first.
        // A drum, 4 cells by 4, its box clear of the grid.
        var wreck = Put(w, -3_500, 10_500, "fuelDrum");
        Assert.Equal(new[] { wreck }, w.M.Debris.Struck(Axe, 500, 10_500, Left));
        w.Do(new HewWrecks(Axe, 500, 10_500, Left)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(Content.Weapons.Axe.Damage, wreck.Damage);
        Assert.Equal(0, wreck.Struck!.By);
    }

    [Fact]
    public void ADrumBurstingPastTheShipsGridIsLoggedForItsPushAndHurtsTheHeroesInItsWave()
    {
        // Hero 0 on the grid's edge, 3 cells from the drum; hero 1 off the grid 7 cells past it; hero 2 17 cells, past its wave of 12.
        var w = ShotsTests.Space();
        w.Do(new Enter(0, 10)).Do(new Enter(-10, 10) { From = 1 }).Do(new Enter(-20, 10) { From = 2 }).Run();
        var hurts = Enumerable.Range(0, 3).Select(p => w.M.Crew.HeroOf(p)!.Hurts).ToList();
        var drum = Put(w, -2_500, 10_500, "fuelDrum", Content.Wreckage.HpOf("fuelDrum")!.Value - 1);
        w.Do(new HewPieces(Axe, [drum.Id])).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal([new PendingBurst(new Spot(-3, 10), 0, "fuelDrum")], w.M.Creatures.DrumBursts);
        var drumBlast = Content.Blasting.Drum;
        var logged = w.M.Building.Bursts[^1];
        Assert.Equal((new Spot(-3, 10), drumBlast.Power, drumBlast.Push), (logged.At, logged.Power, logged.Push));
        Assert.Equal([hurts[0] + 1, hurts[1] + 1, hurts[2]], Enumerable.Range(0, 3).Select(p => w.M.Crew.HeroOf(p)!.Hurts));
    }

    [Fact]
    public void OnAPlanetANailStillEndsAtTheGridsEdge()
    {
        var w = new Scenario(Layout.Parse(string.Join('\n', Enumerable.Repeat("......", 9).Append("######"))) with { Kind = Content.Surfaces.TestStrip.Id })
            .Do(new EnterCell(8 * 6 + 2)).GiveItems(0, (Nailer, 1), (Content.Shots.Nail.Id, 5)).Wields(Nailer).Run();
        w.Do(new Fire(Nailer, 2_500, 5_500, Up)).Run();
        ShotEnd? end = null;
        for (int t = 0; t < 20 && end == null; t++)
        {
            w.Run();
            end = w.M.Creatures.Ended.Count > 0 ? w.M.Creatures.Ended.Single() : null;
        }
        Assert.Equal(new ShotEnd(1, Ref.Hero(0), Content.Shots.Nail.Id, Nailer, new Spot(2, 0), false), end);
        // Nor fires from past it, where every place is solid.
        w.Do(new Fire(Nailer, 2_500, -1, Up)).Run();
        Assert.Equal("creatures.blocked", w.Refusals.Single().Reason);
    }

    [Fact]
    public void ARayWalkedAcrossTheWholeReachVisitsEveryColumnOnceWithoutOverflowing()
    {
        // From the reach's left end to past its right, the widest a walk can be: every column once, in order.
        int from = -Reach * Unit + Unit / 2;
        long run = 2L * Reach * Unit + 40 * Unit;
        int count = 0, row = 0;
        long last = -Reach - 1L;
        bool ordered = true;
        Rays.Walk(from, Unit / 2, run, 0, at =>
        {
            ordered &= at.X == last + 1 && at.Y == row;
            last = at.X;
            count++;
            return false;
        });
        Assert.True(ordered);
        Assert.Equal(2 * Reach + 41, count);
        // And down a diagonal from the far corner: no column or row skipped.
        long x = Reach, y = Reach;
        bool stepped = true;
        int corner = Reach * Unit + Unit / 2;
        Rays.Walk(corner, corner, -2L * Reach * Unit, -2L * Reach * Unit + 7, at =>
        {
            stepped &= Math.Abs(at.X - x) + Math.Abs(at.Y - y) <= 2 && at.X <= x && at.Y <= y;
            (x, y) = (at.X, at.Y);
            return false;
        });
        Assert.True(stepped);
        Assert.Equal((-Reach, -Reach), (x, y));
    }

    [Fact]
    public void AFormatSeventyNineDrumsPendingBurstCellBecomesItsSpot()
    {
        var w = World();
        int width = w.M.Grid.Width;
        var save = JsonNode.Parse(w.World.Save())!.AsObject();
        save["format"] = 79;
        save["slices"]!["debris"]!["bursting"] = new JsonArray(new JsonObject { ["cell"] = 600 * width + 1000, ["peer"] = 2, ["kind"] = "fuelDrum" });
        w.Reload(Migrations.Upgrade(save.ToJsonString()));
        Assert.Equal([new PendingBurst(new Spot(1000, 600), 2, "fuelDrum")], ((DebrisState)w.M.Debris.Slice).Bursting);
    }
}
