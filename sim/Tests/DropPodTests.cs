using Stillwake.Content;
using Stillwake.Sim.Building;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Items;
using Stillwake.Sim.Landing;
using Xunit;

namespace Stillwake.Sim.Tests;

/// <summary>
/// The drop pod's first slice, the bell: a machine four cells by six standing only on a launch platform, a hero boarding it
/// and leaving it, one hero a pod, its one slot taking biofuel only. Nothing launches yet.
/// </summary>
public class DropPodTests
{
    /// <summary>A room four characters tall over a run of two platform pieces in its floor, space under it.</summary>
    private static readonly string[] Bare =
    [
        "##########",
        "#........#",
        "#........#",
        "#........#",
        "#........#",
        "###__#####",
        "          ",
    ];

    /// <summary>The same room, a drop pod standing on its run.</summary>
    private static readonly string[] Stood =
    [
        "##########",
        "#........#",
        "#..ZZ....#",
        "#..ZZ....#",
        "#..ZZ....#",
        "###__#####",
        "          ",
    ];

    private const int Wide = 20;
    private static int At(int x, int y) => y * Wide + x;
    private static readonly Placement Pod = new("machine", "dropPod");
    private static string[] Reasons(Scenario w) => w.Refusals.Select(r => r.Reason).ToArray();
    private static Scenario World(string[] rows) => new(Layout.Parse(rows), doubled: true);
    private static int PodId(Scenario w) => Assert.Single(w.M.Grid.MachinesWith(MachineTrait.Seats)).Id;

    [Fact]
    public void IsABellFourByCellsSixOfFramesPlatesGlassTubesAProcessorAndADisplayOnTheShipTab()
    {
        var spec = Machines.Get("dropPod");
        Assert.Equal((4, 6), (spec.Width, spec.Height));
        Assert.Equal(["frame", "plate", "glass", "tube", "processor", "display"], spec.Cost.Select(c => c.Item));
        Assert.Equal(MachineTrait.Seats | MachineTrait.Lands | MachineTrait.HoldsFuel, spec.Traits);
        Assert.Equal(1, spec.Slots);
        Assert.Equal((0, "biofuel"), spec.SlotTakes);
        Assert.Equal(20, spec.FuelHolds);
        Assert.Equal(MenuTabs.Ship, spec.Menu!.Tab);
        // Its blueprint opens with the computer's parts analysed: late in space.
        Assert.DoesNotContain("dropPod", Content.Research.StartKnown);
    }

    [Fact]
    public void IsPlannedOnlyWithALaunchPlatformUnderAllOfItsBottomRow()
    {
        var w = World(Bare);
        // Over the run: the two pieces, cells 6 to 9 of row 10, its bottom row just above them.
        Assert.Null(w.M.Grid.PlacementProblem(At(6, 4), Pod));
        // Half over the run, beside it, and a row too high.
        Assert.Equal("grid.noPlatform", w.M.Grid.PlacementProblem(At(4, 4), Pod));
        Assert.Equal("grid.noPlatform", w.M.Grid.PlacementProblem(At(10, 4), Pod));
        Assert.Equal("grid.noPlatform", w.M.Grid.PlacementProblem(At(6, 3), Pod));
        w.Do(new PlacePlan(At(4, 4), Pod)).Do(new PlacePlan(At(6, 4), Pod)).Run();
        Assert.Equal(["grid.noPlatform"], Reasons(w));
        Assert.Equal(At(6, 4), Assert.Single(w.M.Building.Plans).Cell);
    }

    [Fact]
    public void StandsOnAnOpenRunTooButNeverWhereTheGroundIsAnythingElse()
    {
        // A floor laid where the pod would stand is no platform.
        var floored = World([.. Bare[..5], "###==#####", Bare[6]]);
        Assert.Equal("grid.noPlatform", floored.M.Grid.PlacementProblem(At(6, 4), Pod));
        // An open run is a platform still: the pod may be planned over it.
        var open = World([.. Bare[..5], "###~~#####", Bare[6]]);
        Assert.Equal(Structure.PlatformOpen, open.M.Grid.StructureAt(At(6, 10)));
        Assert.Null(open.M.Grid.PlacementProblem(At(6, 4), Pod));
    }

    /// <summary>A surface off the ship as the grid sees it: where only Landing places a pod, on the ground.</summary>
    private sealed class OffShip : ISurfaces
    {
        public int Here => 1;
        public Content.Surfaces.Kind Kind => PlanetTypes.Small;
        public void Send(int peer, int surface) => throw new NotSupportedException();
        public bool CanOpen => false;
        public bool Landed => false;
        public bool Away => false;
        public void LeavePlanet() => throw new NotSupportedException();
        public int OpenPlanet(string kind, IReadOnlyList<string>? ores) => throw new NotSupportedException();
        public int Open(string kind, uint seed, IReadOnlyList<Content.WreckStep>? wreck = null) => throw new NotSupportedException();
        public uint Seed => 0;
        public IReadOnlyList<Content.WreckStep>? Wreck => null;
        public Built? Vessel => null;
        public int Visit(int peer, string kind, uint seed, IReadOnlyList<Content.WreckStep>? wreck = null) => throw new NotSupportedException();
    }

    [Fact]
    public void OffTheShipStandsOnGroundUnderAllOfItsBottomRowAndNoPlatformIsNeeded()
    {
        // Ground with a gap two characters wide: the pod's four columns stand on it whole, or not at all.
        var w = new Scenario(Layout.Parse([
            "          ",
            "          ",
            "          ",
            "          ",
            "          ",
            "###  #####",
            "##########",
        ]), doubled: true);
        w.M.Grid.Where = new OffShip();
        Assert.Null(w.M.Grid.PlacementProblem(At(10, 4), Pod));
        Assert.Equal("grid.noGround", w.M.Grid.PlacementProblem(At(6, 4), Pod));
        Assert.Equal("grid.noGround", w.M.Grid.PlacementProblem(At(10, 3), Pod));
    }

    [Fact]
    public void ASeatedHeroIsRefusedAJumpToAVessel()
    {
        var w = World(Stood).Do(new EnterCell(At(12, 9))).Run();
        w.Do(new Board(PodId(w))).Do(new Sim.Places.Find("shuttle")).Run();
        w.Do(new Sim.Places.Jump(w.M.Places.Contacts[^1].Id)).Run();
        Assert.Equal(["places.seated"], Reasons(w));
        Assert.Single(w.World.Surfaces);
    }

    [Fact]
    public void SeatsTheHeroThatBoardsItAndLetsItLeave()
    {
        var w = World(Stood).Do(new EnterCell(At(12, 9))).Run();
        int pod = PodId(w);
        Assert.Null(w.M.Landing.SeatOf(0));
        w.Do(new Board(pod)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(pod, w.M.Landing.SeatOf(0));
        Assert.Equal(0, w.M.Landing.RiderOf(pod));
        w.Do(new Alight()).Run();
        Assert.Null(w.M.Landing.SeatOf(0));
        Assert.Null(w.M.Landing.RiderOf(pod));
    }

    [Fact]
    public void RefusesAnotherHeroInATakenPodASeatedOneANonePodAndLeavingUnseated()
    {
        var w = World(Stood).Do(new EnterCell(At(12, 9))).Do(new EnterCell(At(13, 9)) { From = 1 }).Run();
        int pod = PodId(w), crate = pod + 100;
        w.Do(new Alight()).Do(new Board(pod)).Do(new Board(pod) { From = 1 }).Do(new Board(pod)).Do(new Board(crate) { From = 1 }).Run();
        Assert.Equal(["landing.notSeated", "landing.taken", "landing.seated", "landing.noPod"], Reasons(w));
        Assert.Equal(pod, w.M.Landing.SeatOf(0));
        Assert.Null(w.M.Landing.SeatOf(1));
    }

    [Fact]
    public void FreesTheSeatOfAHeroThatLeftThePodTakenApartOrAHeroPassedOut()
    {
        var w = World(Stood).Do(new EnterCell(At(12, 9))).Run();
        int pod = PodId(w);
        w.Do(new Board(pod)).Do(new Leave()).Run();
        Assert.Null(w.M.Landing.RiderOf(pod));
        w.Do(new EnterCell(At(12, 9))).Do(new Board(pod)).Run();
        Assert.Equal(0, w.M.Landing.RiderOf(pod));
        w.Do(new SetCreative(true)).Do(new Deconstruct(At(6, 4), "machine")).Run();
        for (int i = 0; i < 400 && w.M.Grid.MachineById(pod) != null; i++) w.Do(new Work(w.M.Building.Plans.Single().Id)).Run();
        Assert.Null(w.M.Grid.MachineById(pod));
        Assert.Empty(w.M.Landing.Seats);
    }

    [Fact]
    public void TakesBiofuelIntoItsSlotAndNothingElse()
    {
        var w = World(Stood).Do(new EnterCell(At(12, 9))).GiveItems(0, ("biofuel", 3), ("scrap", 2)).Run();
        int pod = PodId(w);
        int Slot(string item) => w.M.Items.Inventory(0).ToList().FindIndex(s => s?.Item == item);
        w.Do(new Move(new Stillwake.Sim.Items.Place(Slot("scrap")), new Target(null, pod), 2)).Run();
        Assert.Equal(["items.notTaken"], Reasons(w));
        w.Do(new Move(new Stillwake.Sim.Items.Place(Slot("biofuel")), new Target(null, pod), 3)).Run();
        // Its hopper pours a can a tick into its store (fuel-liquid).
        Assert.Equal((new Stack("biofuel", 2), Content.Fuel.Can), (w.M.Items.Crate(pod)[0], w.M.Fuel.FuelIn(pod)));
        w.Run(2);
        Assert.Equal((null, 3 * Content.Fuel.Can), (w.M.Items.Crate(pod)[0], w.M.Fuel.FuelIn(pod)));
    }
}
