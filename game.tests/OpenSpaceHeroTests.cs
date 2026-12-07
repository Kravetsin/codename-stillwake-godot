using Stillwake.Game.Features.Crew;
using Stillwake.Sim;
using Stillwake.Sim.Debris;
using Xunit;
using Spec = Stillwake.Content.Hero;
using Structure = Stillwake.Content.Structure;

namespace Stillwake.Game.Tests;

/// <summary>
/// The hero past the grid (space-layers A-5): on the ship every spot off it is open space, swum and flown through with no wall
/// and back; a planet's edge still walls; the hands aim at a piece out there.
/// </summary>
public class OpenSpaceHeroTests
{
    private const int Unit = Hero.Unit;

    /// <summary>A small ship: a block of hull in open space, 20 by 12 cells, room for a hero under it.</summary>
    private static Ship Small() => HeroTests.ShipFrom([Open, "   ####   ", Open, Open, Open, Open]);

    private static readonly string Open = new(' ', 10);

    /// <summary>Where a hero is put out in open space on the grid: below the hull and right of it, so no way out runs into it.</summary>
    private static readonly Spot Beside = new(16, 11);

    /// <summary><paramref name="hero"/> stepped <paramref name="steps"/> times with <paramref name="input"/>.</summary>
    private static Hero Stepped(Ship ship, Hero hero, HeroInput input, int steps)
    {
        for (int i = 0; i < steps; i++) hero = hero.Step(input, ship);
        return hero;
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    public void OnTheShipSwimsPastEachEdgeOfTheGridWithNoWallAndBack(int x, int y)
    {
        var ship = Small();
        // Put out in open space on the grid, not swum there: on no tether.
        var start = Hero.At(Beside);
        Assert.True(ship.Space(start.BodySpot));
        // Thirty cells past the far edge each way, a swim step at a time.
        int steps = (ship.Width + 30) * Unit / Spec.Swim;
        var swim = HeroTests.Still with { X = x, Y = y };
        var out_ = Stepped(ship, start, swim, steps);
        Assert.Equal((start.X + x * steps * Spec.Swim, start.Y + y * steps * Spec.Swim), (out_.X, out_.Y));
        Assert.Null(ship.CellOf(out_.BodySpot));
        Assert.True(ship.Space(out_.BodySpot));
        Assert.False(ship.Hull(out_.BodySpot));
        Assert.Null(out_.Anchor);
        var back = Stepped(ship, out_, HeroTests.Still with { X = -x, Y = -y }, steps);
        Assert.Equal((start.X, start.Y), (back.X, back.Y));
    }

    [Fact]
    public void OnTheShipFliesAJetpack2000CellsOutAndBackWithNoWall()
    {
        var ship = Small();
        var start = Hero.At(Beside);
        var right = HeroTests.Still with { Jetpack = true, Thrust = new Point(Unit, 0) };
        var h = start;
        for (int i = 0; i < 10_000 && h.X < 2000 * Unit; i++) h = h.Step(right, ship);
        Assert.True(h.X >= 2000 * Unit, $"stopped at {h.X}");
        var left = right with { Thrust = new Point(-Unit, 0) };
        for (int i = 0; i < 20_000 && h.X > start.X; i++) h = h.Step(left, ship);
        Assert.True(h.X <= start.X, $"stopped at {h.X} on the way back");
        Assert.Equal(start.Y, h.Y);
    }

    [Fact]
    public void OnTheShipOpenSpaceEndsOnlyAtTheReach()
    {
        var ship = Small();
        int reach = Stillwake.Content.Space.Reach;
        foreach (var (inside, past) in new[]
        {
            (new Spot(-reach, 0), new Spot(-reach - 1, 0)),
            (new Spot(ship.Width - 1 + reach, 0), new Spot(ship.Width + reach, 0)),
            (new Spot(0, -reach), new Spot(0, -reach - 1)),
            (new Spot(0, ship.Height - 1 + reach), new Spot(0, ship.Height + reach)),
        })
        {
            Assert.Equal((Structure.Empty, true), (ship.StructureAt(inside), ship.Space(inside)));
            Assert.Equal((null, false), (ship.StructureAt(past), ship.Space(past)));
        }
    }

    [Fact]
    public void OnAPlanetTheGridsEdgeStillWalls()
    {
        var world = new TestWorld("""
            ......
            .#S#..
            .###..
            """).Step(new OpenSurface(Stillwake.Content.Surfaces.TestStrip.Id));
        var m = Registry.On(world.World, 1);
        var ship = Ship.Of(m.Grid, m.Rooms, rules: m.Rules);
        foreach (var off in new[] { new Spot(-1, 10), new Spot(ship.Width, 10), new Spot(40, -1), new Spot(40, ship.Height) })
        {
            Assert.Null(ship.StructureAt(off));
            Assert.False(ship.Space(off));
        }
        // Thrown upward past the top, the hero stops at the edge: its head at row 0.
        var thrown = Hero.At(new Spot(40, 10)) with { Vy = -40 * Unit };
        Assert.Equal(Spec.Height, thrown.Step(HeroTests.Still, ship).Y);
    }

    [Fact]
    public void OffTheGridAimsAtAPieceByItsSpotWithNoCell()
    {
        // The first seed whose first piece is a small one, not a wreck.
        TestWorld w;
        for (uint seed = 1; ; seed++)
        {
            w = new TestWorld(Layout.Parse(["#".PadRight(12), .. Enumerable.Repeat(new string(' ', 12), 7)]).Doubled(), seed);
            for (int i = 0; i < Stillwake.Content.Debris.Every; i++) w.Step();
            if (Stillwake.Content.Wreckage.HpOf(w.M.Debris.Pieces[0].Item) == null) break;
        }
        // Moved forty cells right of the grid, still; peer 0's hero out there, its middle three cells left of it.
        int px = (w.M.Grid.Width + 40) * Unit + 500, py = 5 * Unit + 500;
        w = w.Edit(root =>
        {
            var first = root["slices"]!["debris"]!["pieces"]![0]!;
            (first["x"], first["start"], first["y"], first["speed"]) = (px, px, py, 0);
        });
        var hero = new Hero(px - 3 * Unit, py + Hero.MiddleUp, 0, 0, false, 1);
        w.Step(new Stillwake.Sim.Crew.Enter(hero.BodySpot.X, hero.BodySpot.Y));
        var piece = w.M.Debris.Pieces[0];
        Assert.Null(w.M.Grid.CellOf(Spot.Under(piece.X, piece.Y)));
        var aim = Aiming.AimAt(w.M, 0, hero, ((double)piece.X / Unit, (double)piece.Y / Unit));
        Assert.Equal(piece.Id, aim?.Piece);
        Assert.Null(aim!.Cell);
        Assert.True(aim.InReach);
        Assert.Equal(new Use(new Grab(piece.Id), null), aim.Press);
        // Off the grid with no piece by the pointer, nothing is aimed at.
        Assert.Null(Aiming.AimAt(w.M, 0, hero, ((double)piece.X / Unit + 30, (double)piece.Y / Unit)));
    }
}
