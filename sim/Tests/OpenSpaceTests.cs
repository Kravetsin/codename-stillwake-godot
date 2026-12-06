using System.Text.Json.Nodes;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Sim.Crew;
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

    /// <summary>Spots 3 000 cells past the grid left, right, above and below, through its middle.</summary>
    private static Spot[] Away(Grid.IGridQueries grid) =>
    [
        new(-3000, grid.Height / 2), new(grid.Width - 1 + 3000, grid.Height / 2),
        new(grid.Width / 2, -3000), new(grid.Width / 2, grid.Height - 1 + 3000),
    ];

    [Fact]
    public void AHeroFarOffTheShipsGridIsAfloatUnderOpenSkyInTheDeepsColdAndNothingIsRefused()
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
            // The cold that place had before the grid ended: past the field's spans, the deep's.
            Assert.Equal(Content.Temperature.Deep, w.M.Crew.TemperatureAt(spot));
            Assert.True(w.M.Rooms.Afloat(spot));
            Assert.Equal(Rooms.RoomsModule.Space, w.M.Rooms.RoomAt(spot));
            Assert.True(w.M.Crew.OpenSky(spot));
            Assert.False(w.M.Grid.Solid(spot) || w.M.Grid.Blocks(spot));
            Assert.Null(w.M.Grid.BackAt(spot));
            Assert.Equal(Content.Structure.Empty, w.M.Grid.StructureAt(spot));
        }
    }

    [Fact]
    public void TheGridsEdgeAndTheSpotPastItReadTheDeepsColdAsTheFieldsSpansReachIt()
    {
        var w = World();
        var grid = w.M.Grid;
        foreach (var (edge, past) in new (Spot, Spot)[]
        {
            (new(0, grid.Height / 2), new(-1, grid.Height / 2)), (new(grid.Width - 1, grid.Height / 2), new(grid.Width, grid.Height / 2)),
            (new(grid.Width / 2, 0), new(grid.Width / 2, -1)), (new(grid.Width / 2, grid.Height - 1), new(grid.Width / 2, grid.Height)),
        })
            Assert.Equal((Content.Temperature.Deep, Content.Temperature.Deep), (w.M.Crew.TemperatureAt(edge), w.M.Crew.TemperatureAt(past)));
    }

    [Fact]
    public void TheDeepsSpansRunFromTheFieldsLineToTheEdgeOfTodaysWorld()
    {
        // Today's 2048×1024 world round its 1024×512 zone, pinned: a smaller grid (A-6) must not move them.
        Assert.Equal((2048 - 1024) / 2 - Content.Field.Margin, Content.Field.Deep.X);
        Assert.Equal((1024 - 512) / 2 - Content.Field.Margin, Content.Field.Deep.Y);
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
    public void AFormatSeventySevenHerosCellBecomesItsSpotByItsOwnSurfacesWidth()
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
        save["format"] = 77;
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
}
