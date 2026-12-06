using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Content;
using Stillwake.Sim.Building;
using Stillwake.Sim.Grid;
using Xunit;

namespace Stillwake.Sim.Tests;

/// <summary>packages/sim/src/modules/building/building.test.ts, ported.</summary>
public class BuildingTests
{
    private static readonly Placement Wall = Placement.Wall("iron");
    private static readonly Placement Tank = new("machine", "tank");

    /// <summary>Nine characters wide, doubled to 18 cells (0104).</summary>
    private const string Open = """
        #########
        #.......#
        #.......#
        #.......#
        #########
        """;
    /// <summary>The cell of the character at (<paramref name="x"/>, <paramref name="y"/>) of a nine-wide map: its block's top-left.</summary>
    private static int At(int x, int y) => 2 * y * 18 + 2 * x;

    /// <summary>A plan as a value, its deliveries as text, so plans compare by what they hold.</summary>
    internal static (int Id, int Cell, int Progress, Placement? Place, string? Clear, string Delivered) Of(Plan p) =>
        (p.Id, p.Cell, p.Progress, p.Place, p.Clear, string.Join(" ", p.Delivered.Select(s => $"{s.Item}:{s.Count}")));

    /// <summary>A blueprint as <c>Plans</c> shows it before anything is delivered.</summary>
    private static (int, int, int, Placement?, string?, string) Placed(int id, int cell, Placement place) => Of(Plan.Blueprint(id, cell, place));

    /// <summary>A mark as <c>Plans</c> shows it.</summary>
    private static (int, int, int, Placement?, string?, string) Marked(int id, int cell, string layer) => Of(Plan.Mark(id, cell, layer));

    private static (int, int, int, Placement?, string?, string)[] PlansOf(Scenario w) => w.M.Building.Plans.Select(Of).ToArray();
    private static string[] Reasons(Scenario w) => w.Refusals.Select(r => r.Reason).ToArray();
    private static int[] Ids(IEnumerable<Plan> plans) => plans.Select(p => p.Id).ToArray();

    [Fact]
    public void PlansEveryKindOfThingTheToolbarOffers()
    {
        Placement[] placements =
        [
            Placement.Wall("scrap"),
            Wall,
            new("structure", "floor"),
            new("structure", "ladder"),
            new("structure", "door"),
            new("machine", "vent"),
        ];
        var w = new Scenario(Open);
        for (int i = 0; i < placements.Length; i++)
            w.Do(new PlacePlan(i < 5 ? At(1 + i, 1) : At(1, 2), placements[i]));
        w.Do(new PlacePlan(At(3, 2), Tank)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal([.. placements, Tank], w.M.Building.Plans.Select(p => p.Place));
    }

    [Fact]
    public void KeepsWhatItPlannedInItsSliceAndLeavesTheGridAlone()
    {
        var w = new Scenario(Open).Do(new PlacePlan(At(1, 1), Wall)).Run();
        Assert.Equal([Placed(1, At(1, 1), Wall)], PlansOf(w));
        Assert.Equal(Structure.Empty, w.M.Grid.StructureAt(At(1, 1)));
    }

    [Fact]
    public void PassesTheGridsReasonOn()
    {
        var w = new Scenario(Open)
            .Do(new PlacePlan(At(0, 0), Wall))
            .Do(new PlacePlan(-1, new Placement("structure", "floor")))
            .Run();
        Assert.Equal(["grid.occupied", "grid.outOfBounds"], Reasons(w));
        Assert.Empty(w.M.Building.Plans);
    }

    [Fact]
    public void RefusesASecondPlanForASlotAlreadyPlannedEvenInTheSameTick()
    {
        var w = new Scenario(Open)
            .Do(new PlacePlan(At(2, 1), Wall))
            .Do(new PlacePlan(At(2, 1), new Placement("structure", "floor")))
            .Run();
        Assert.Equal(["building.planned"], Reasons(w));
        Assert.Equal([Placed(1, At(2, 1), Wall)], PlansOf(w));
    }

    [Fact]
    public void AsksTheGridFirstSoItsReasonWinsOverAClashWithAPlan()
    {
        var w = new Scenario(Open)
            .Do(new PlacePlan(At(1, 2), Tank))
            .Do(new PlacePlan(At(0, 2), Tank))
            .Run();
        Assert.Equal(["grid.blocked"], Reasons(w));
    }

    [Fact]
    public void NeverGivesACancelledPlansIdToANewOne()
    {
        var w = new Scenario(Open)
            .Do(new PlacePlan(At(1, 1), Wall))
            .Do(new PlacePlan(At(2, 1), Wall))
            .Run()
            .Do(new CancelPlan(2))
            .Run()
            .Do(new PlacePlan(At(3, 1), Wall))
            .Run();
        Assert.Equal([1, 3], Ids(w.M.Building.Plans));
    }

    [Fact]
    public void TreatsAPlannedMachineAsFillingItsWholeFootprint()
    {
        var w = new Scenario(Open)
            .Do(new PlacePlan(At(2, 2), Tank))
            .Do(new PlacePlan(At(3, 2), Tank))
            .Do(new PlacePlan(At(3, 2), Wall))
            .Do(new PlacePlan(At(4, 2), Tank))
            .Run();
        Assert.Equal(["building.planned", "building.planned"], Reasons(w));
        Assert.Equal([1], Ids(w.M.Building.PlansAt(At(3, 2))));
        Assert.Equal([2], Ids(w.M.Building.PlansAt(At(4, 2))));
        Assert.Empty(w.M.Building.PlansAt(At(6, 1)));
    }

    /// <summary>
    /// Plans claim their slots, so only another plan's build could fill one, and a plan refuses that:
    /// the tests' instant builds, standing in for builds, claim nothing planned either. A lamp built at
    /// once on a floor's blueprint left the floor's last tick of work throwing (GridTests' zone walk).
    /// </summary>
    [Fact]
    public void TestBuildsAtOnceFillNoSlotABlueprintClaimsSoItsWorkStillBuildsIt()
    {
        var floor = new Placement("structure", "floor");
        var w = new Scenario(Open)
            .Do(new Items.SetCreative(true))
            .Do(new PlacePlan(At(1, 1), floor))
            .Do(new PlacePlan(At(3, 2), Tank))
            .Run()
            .Do(new Place(At(1, 1), new Placement("machine", "lamp")))
            .Do(new Place(At(4, 2), Wall))
            .Run();
        Assert.Equal(["building.planned", "building.planned"], Reasons(w));
        Assert.Empty(w.M.Grid.Machines);
        for (int i = 0; i < Builds.Get("floor").BuildTicks; i++) w.Do(new Work(1)).Run();
        Assert.Equal(Structure.Floor, w.M.Grid.StructureAt(At(1, 1)));
    }

    [Fact]
    public void BuildsABlueprintAtOnceWhileInstantFreeAndKeepingNoPlanThroughASave()
    {
        // The hero carries nothing and creative mode is off: an instant build takes nothing.
        var w = new Scenario(Open).Do(new SetInstant(true)).Run().Reload();
        w.Do(new PlacePlan(At(1, 1), Wall)).Do(new PlacePlan(At(3, 2), Tank)).Run();
        Assert.Empty(w.Refusals);
        Assert.Empty(w.M.Building.Plans);
        Assert.Equal("iron", w.M.Grid.WallAt(At(1, 1))?.Id);
        Assert.Equal("tank", w.M.Grid.MachineAt(At(3, 2))?.Kind);
        // Its rules stand: a slot taken is refused as ever. Switched off, blueprints are plans again, their ids untouched.
        w.Do(new PlacePlan(At(1, 1), Wall)).Do(new SetInstant(false)).Run();
        w.Do(new PlacePlan(At(5, 1), Wall)).Run();
        Assert.Equal(["grid.occupied"], Reasons(w));
        Assert.False(w.M.Building.Instant);
        Assert.Equal([Placed(1, At(5, 1), Wall)], PlansOf(w));
    }

    [Fact]
    public void RefusesAWallAnywhereInAStandingHerosBodyAndNoFurther()
    {
        // Five blocks tall inside: a hero standing on the floor, row 12, has its feet in row 11, its middle 2⅝ cells up in
        // row 9 (the cell it reports), its head's top in row 6; under two cells wide, it spans the columns either side.
        const string tall = """
            #########
            #.......#
            #.......#
            #.......#
            #.......#
            #.......#
            #########
            """;
        int middle = 9 * 18 + 8;
        var w = new Scenario(tall).Do(new EnterCell(middle)).Do(new SetInstant(true)).Run();
        string?[] Down(int column) => Enumerable.Range(5, 7).Select(row => w.M.Building.Problem(row * 18 + column, Wall, 0)).ToArray();
        string?[] body = [null, .. Enumerable.Repeat("building.heroInside", 6)];
        Assert.Equal(body, Down(8));
        Assert.Equal(body, Down(7));
        Assert.Equal(body, Down(9));
        Assert.All(Down(6).Concat(Down(10)), Assert.Null);
    }

    [Fact]
    public void AHeroAboveTheGridsLastColumnBlocksNoWallAtItsFirstCell()
    {
        // At (W−1, −1) its old cell was −1, read as the column left of (0, 0): its body covered the grid's first cell.
        string[] rows = [".........", ".........", "#########"];
        var w = new Scenario(Layout.Parse(rows), doubled: true).Do(new Crew.Enter(17, -1)).Do(new SetInstant(true)).Run();
        Assert.Equal(new Spot(17, -1), w.M.Crew.HeroOf(0)!.At);
        Assert.Null(w.M.Building.Problem(0, Wall, 0));
        Assert.Equal("building.heroInside", w.M.Building.Problem(17, Wall, 0));
    }

    [Fact]
    public void RefusesAnInstantWallOnAHeroAsItsLastTickOfWorkWouldBe()
    {
        int hero = At(3, 1) + 18;
        var w = new Scenario(Open).Do(new EnterCell(hero)).Do(new SetInstant(true)).Run();
        Assert.Equal("building.heroInside", w.M.Building.Problem(hero + 18, Wall, 0));
        w.Do(new PlacePlan(hero + 18, Wall)).Do(new PlacePlan(hero + 2, Wall)).Run();
        Assert.Equal(["building.heroInside"], Reasons(w));
        Assert.Null(w.M.Grid.WallAt(hero + 18));
        Assert.Equal("iron", w.M.Grid.WallAt(hero + 2)?.Id);
        // Planned, a wall on a hero is no problem until its last tick.
        w.Do(new SetInstant(false)).Run();
        Assert.Null(w.M.Building.Problem(hero, Wall, 0));
    }

    [Fact]
    public void PlansABackWallBehindAPlannedWallAndInSpaceButNotWhereOneStandsOrIsPlanned()
    {
        var backWall = Placement.BackWall("scrap");
        // Space, a wall, two backed cells, one with no back wall, one backed, a wall, space.
        var w = new Scenario(Layout.Parse(["   #.. .#   "]))
            .Do(new PlacePlan(6, Wall))
            .Do(new PlacePlan(6, backWall))
            .Do(new PlacePlan(0, backWall))
            .Do(new PlacePlan(4, backWall))
            .Do(new PlacePlan(0, backWall))
            .Run();
        Assert.Equal(["grid.occupied", "building.planned"], Reasons(w));
        Assert.Equal([Placed(1, 6, Wall), Placed(2, 6, backWall), Placed(3, 0, backWall)], PlansOf(w));
    }

    [Fact]
    public void AnswersAGhostWithTheReasonTheCommandWouldGet()
    {
        var w = new Scenario(Open);
        Assert.Null(w.M.Building.Problem(At(1, 1), Wall, 0));
        w.Do(new PlacePlan(At(1, 1), Wall)).Run();
        Assert.Equal("building.planned", w.M.Building.Problem(At(1, 1), Wall, 0));
        Assert.Equal("grid.occupied", w.M.Building.Problem(At(0, 0), Wall, 0));
        Assert.Equal("building.nothingThere", w.M.Building.Problem(At(1, 2), "structure"));
    }

    /// <summary>grid.test.ts "tells which cells a machine would cover, and none past the grid's edge": the query plans cover cells by.</summary>
    [Fact]
    public void GridTellsWhichCellsAMachineWouldCoverAndNonePastTheGridsEdge()
    {
        var w = new Scenario("""
            ######
            #.TT.#
            #HTT=D
            ######
            """);
        // Doubled to twelve wide: the tank's 4×4 from (4, 2).
        int tank = 2 * 12 + 4;
        Assert.Equal(Enumerable.Range(0, 16).Select(i => tank + i / 4 * 12 + i % 4), w.M.Grid.Footprint("tank", tank));
        Assert.Null(w.M.Grid.Footprint("tank", 9));
        Assert.Null(w.M.Grid.Footprint("tank", 5 * 12 + 2));
        int vent = 6 * 12 + 10;
        Assert.Equal([vent, vent + 1, vent + 12, vent + 13], w.M.Grid.Footprint("vent", vent));
        Assert.Null(w.M.Grid.Footprint("nothing", tank));
    }

    // Deconstruction.

    /// <summary>Seven wide, doubled to 14: a tank, a floor and a ladder in a room.</summary>
    private const string Room = """
        #######
        #TT...#
        #TT=H.#
        #######
        """;
    /// <summary>The cell of the character at (<paramref name="x"/>, <paramref name="y"/>) of a seven-wide map: its block's top-left.</summary>
    private static int Cell(int x, int y) => 2 * y * 14 + 2 * x;

    [Fact]
    public void MarksWhatALayerOfACellHoldsOnce()
    {
        var w = new Scenario(Room)
            .Do(new Deconstruct(Cell(0, 0), "structure"))
            .Do(new Deconstruct(Cell(4, 1), "back"))
            .Do(new Deconstruct(Cell(0, 0), "structure"))
            .Run();
        Assert.Equal(["building.planned"], Reasons(w));
        Assert.Equal([Marked(1, Cell(0, 0), "structure"), Marked(2, Cell(4, 1), "back")], PlansOf(w));
    }

    [Fact]
    public void RefusesAMarkWhereThatLayerHoldsNothing()
    {
        var w = new Scenario(Room);
        foreach (var layer in new[] { "structure", "machine" }) w.Do(new Deconstruct(Cell(5, 1), layer));
        w.Do(new Deconstruct(-3, "structure")).Run();
        Assert.Equal(Enumerable.Repeat("building.nothingThere", 3), Reasons(w));
    }

    [Fact]
    public void RefusesTakingApartOrPlanningTheLifepodBuiltIntoTheShipCreativeModeOrNot()
    {
        var w = new Scenario("""
            #######
            #OOO..#
            #OOO..#
            #OOO..#
            #######
            """);
        int pod = w.M.Grid.Machines.Single().Id;
        w.Do(new Deconstruct(Cell(1, 1), "machine")).Do(new Deconstruct(Cell(2, 3), "machine")).Run();
        w.Do(new Items.SetCreative(true)).Run();
        w.Do(new Deconstruct(Cell(2, 2), "machine")).Do(new PlacePlan(Cell(1, 1), new Placement("machine", "lifepod"))).Run();
        w.Do(new PlacePlan(Cell(5, 1), new Placement("machine", "lifepod"))).Run();
        Assert.Equal(Enumerable.Repeat("building.fixed", 5), Reasons(w));
        Assert.Empty(w.M.Building.Plans);
        Assert.Equal(pod, w.M.Grid.MachineAt(Cell(2, 2))?.Id);
        // What it stands on and behind it are still the ship's to change.
        w.Do(new Deconstruct(Cell(1, 1), "back")).Run();
        Assert.Equal(5, w.Refusals.Count);
    }

    [Fact]
    public void KeepsAMachinesMarkAtItsTopLeftFromWhicheverCellItWasMarked()
    {
        var w = new Scenario(Room)
            .Do(new Deconstruct(Cell(2, 2), "machine"))
            .Do(new Deconstruct(Cell(1, 1), "machine"))
            .Run();
        Assert.Equal(["building.planned"], Reasons(w));
        Assert.Equal([Marked(1, Cell(1, 1), "machine")], PlansOf(w));
        Assert.Equal([1], Ids(w.M.Building.PlansAt(Cell(2, 2))));
    }

    [Fact]
    public void MarksEachLayerOfOneCellApartAWallAndItsBackWallTakeTwoMarks()
    {
        var w = new Scenario(Room)
            .Do(new Deconstruct(Cell(0, 0), "structure"))
            .Do(new Deconstruct(Cell(0, 0), "back"))
            .Run();
        Assert.Empty(w.Refusals);
        Assert.Equal([1, 2], Ids(w.M.Building.Plans));
    }

    [Fact]
    public void TakesAMachineFirstThenTheStructureAndTheBackPassingOverTheMarked()
    {
        var w = new Scenario(Room);
        (string, int)? Next(int c) => w.M.Building.ClearAt(c);
        // A tank, at a cell of the tank that is not its corner.
        Assert.Equal(("machine", Cell(1, 1)), Next(Cell(2, 2)));
        Assert.Equal(("machine", Cell(1, 1)), Next(Cell(1, 1)));
        w.Do(new Deconstruct(Cell(1, 1), "machine")).Run();
        Assert.Equal(("back", Cell(1, 1)), Next(Cell(1, 1)));
        // A wall: the wall, the wall behind, then the wall again, already marked.
        Assert.Equal(("structure", Cell(0, 1)), Next(Cell(0, 1)));
        w.Do(new Deconstruct(Cell(0, 1), "structure")).Run();
        Assert.Equal(("back", Cell(0, 1)), Next(Cell(0, 1)));
        w.Do(new Deconstruct(Cell(0, 1), "back")).Run();
        Assert.Equal(("structure", Cell(0, 1)), Next(Cell(0, 1)));
        // An empty cell of the room has only the wall behind it.
        Assert.Equal(("back", Cell(5, 1)), Next(Cell(5, 1)));
        w.Do(new ClearAt(Cell(5, 1), "back")).Run();
        Assert.Null(Next(Cell(5, 1)));
    }

    [Fact]
    public void LooksOnlyInTheLayersAskedForInTheirOrder()
    {
        var w = new Scenario(Room);
        (string, int)? Next(int c, params string[] layers) => w.M.Building.ClearAt(c, layers);
        // A wall, with the wall behind.
        Assert.Equal(("structure", Cell(0, 1)), Next(Cell(0, 1), "structure", "back"));
        Assert.Equal(("back", Cell(0, 1)), Next(Cell(0, 1), "back", "structure"));
        // A tank before its back wall, or the back wall before it, as asked.
        Assert.Equal(("machine", Cell(1, 1)), Next(Cell(1, 1), "machine", "back"));
        Assert.Equal(("back", Cell(1, 1)), Next(Cell(1, 1), "back", "machine"));
        // A machine's cell, asked for its structure only, has none.
        Assert.Null(Next(Cell(2, 2), "structure"));
        w.Do(new Deconstruct(Cell(0, 1), "structure")).Run();
        Assert.Equal(("back", Cell(0, 1)), Next(Cell(0, 1), "structure", "back"));
    }

    [Fact]
    public void LeavesTheGridRefusingAPlanInAMarkedSlotUntilTheThingIsGone()
    {
        var w = new Scenario(Room)
            .Do(new Deconstruct(Cell(3, 2), "structure"))
            .Do(new PlacePlan(Cell(3, 2), Wall))
            .Run();
        Assert.Equal(["grid.occupied"], Reasons(w));
    }

    [Fact]
    public void CancelsAPlanOrAMarkByIdAndRefusesOneThatIsNotThere()
    {
        var w = new Scenario(Open)
            .Do(new PlacePlan(At(1, 1), Wall))
            .Do(new Deconstruct(At(0, 0), "structure"))
            .Run()
            .Do(new CancelPlan(1))
            .Do(new CancelPlan(1))
            .Do(new CancelPlan(2))
            .Do(new CancelPlan(7))
            .Run();
        Assert.Equal(["building.noPlan", "building.noPlan"], Reasons(w));
        Assert.Empty(w.M.Building.Plans);
    }

    /// <summary>A placePlan (with a placement), a deconstruct (with a layer) or a cancelPlan (with an id).</summary>
    private sealed record Step(int Cell, Placement? Placement, string? Layer, int Id);

    /// <summary>Nine wide, doubled to 18, with room for a tank in the open.</summary>
    private const string Crowded = """
        #########
        #TT.-...#
        #TT=H...#
        #.......#
        #########
        """;

    /// <summary>Cells -1 to 181, a third of them from a few, so plans clash as fast-check's small values make them.</summary>
    private static readonly Gen<int> Cells = Gen.Frequency(
        (2, Gen.Choose(-1, 181)),
        (1, Gen.Choose(-1, 4)),
        (1, Gen.Elements(At(1, 1), At(2, 2), At(4, 1), At(3, 2), At(4, 3))));

    [Property(MaxTest = 100)]
    public Property NeverLetsTwoPlansShareASlotOrTwoMarksOneThingAndNumbersPlansInOrder()
    {
        var placement = Gen.Elements(
            Wall, new Placement("structure", "floor"), new Placement("structure", "door"),
            Tank, new Placement("machine", "vent"));
        var step = Gen.OneOf(
            from cell in Cells from p in placement select new Step(cell, p, null, 0),
            from cell in Cells from layer in Gen.Elements("structure", "machine") select new Step(cell, null, layer, 0),
            from id in Gen.Frequency((2, Gen.Choose(0, 160)), (3, Gen.Choose(0, 8))) select new Step(0, null, null, id));
        var tick = from n in Gen.Choose(0, 4) from s in step.ArrayOf(n) select s;
        var ticks = from n in Gen.Choose(0, 40) from t in tick.ArrayOf(n) select t;
        return Prop.ForAll(ticks.ToArbitrary(), Holds);
    }

    /// <summary>Whether, after <paramref name="ticks"/> of steps, plans are numbered in order and claim each slot and thing once.</summary>
    private static bool Holds(Step[][] ticks)
    {
        var w = new Scenario(Crowded);
        foreach (var tick in ticks)
        {
            foreach (var s in tick)
            {
                if (s.Placement != null) w.Do(new PlacePlan(s.Cell, s.Placement));
                else if (s.Layer != null) w.Do(new Deconstruct(s.Cell, s.Layer));
                else w.Do(new CancelPlan(s.Id));
            }
            w.Run();
        }
        var plans = w.M.Building.Plans;
        var ids = plans.Select(p => p.Id).ToArray();
        if (!ids.Order().SequenceEqual(ids) || ids.Distinct().Count() != ids.Length) return false;

        var claimed = new List<string>();
        foreach (var p in plans)
        {
            if (p.Clear is { } layer)
            {
                // A machine's marks are told apart by the machine, not by the cell the module kept.
                int? machine = layer == "machine" ? w.M.Grid.MachineAt(p.Cell)?.Id : null;
                string key = $"mark:{layer}:{machine ?? p.Cell}";
                if (claimed.Contains(key)) return false;
                claimed.Add(key);
                continue;
            }
            string slot = "solid";
            foreach (int c in FootprintOf(p))
            {
                string key = $"{slot}:{c}";
                if (claimed.Contains(key)) return false;
                claimed.Add(key);
            }
        }
        return true;
    }

    /// <summary>The cells a blueprint covers on the nine-wide map, doubled, worked out here, not by the module.</summary>
    private static IEnumerable<int> FootprintOf(Plan p)
    {
        if (p.Place is not { Layer: "machine" } place) return [p.Cell];
        var spec = Machines.Get(place.Kind);
        return Enumerable.Range(0, spec.Height).SelectMany(dy => Enumerable.Range(0, spec.Width).Select(dx => p.Cell + dy * 18 + dx));
    }
}
