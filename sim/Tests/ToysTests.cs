using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Content;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Items;
using Xunit;
using Move = Stillwake.Sim.Items.Move;
using Slot = Stillwake.Sim.Items.Place;

namespace Stillwake.Sim.Tests;

/// <summary>The inventor's toys (docs/plans/inventor-toys.md): switched on from the bag, each drawing from the belt beside the tool in hand.</summary>
public class ToysTests
{
    private static readonly string Lamp = Toys.Lamp, Scanner = Toys.Scanner, Reel = Toys.Reel;
    private const string Drill = "drill";
    private static readonly int LampDraw = DrawOf(Lamp), ScannerDraw = DrawOf(Scanner), DrillDraw = DrawOf(Drill);
    private static readonly int Full = Charge.Battery;
    private static readonly int Belt = Inventory.Slots + 2;
    /// <summary>A bag slot past the hotbar.</summary>
    private static readonly int Bag = Inventory.Hotbar + 3;

    /// <summary>Hull with no room: no air, so a hero aboard breathes its suit dry and passes out.</summary>
    private const string Vacuum = "S.......";

    private static int DrawOf(string item) => Content.Items.Get(item).Draw!.Value;
    private static Stack Battery(int charge) => new("battery", 1, charge);
    private static string[] Reasons(Scenario w) => [.. w.Refusals.Select(r => r.Reason)];
    private static int BeltOf(Scenario w, int peer = 0) => w.M.Items.BeltCharge(peer).Charge;
    private static IReadOnlyList<string> On(Scenario w, int peer = 0) => w.M.Items.ToysOn(peer);

    /// <summary>A crate and room beside it, peer 0 with <paramref name="toys"/> in its bag and a battery of <paramref name="charge"/> on its belt.</summary>
    private static Scenario Carrying(int charge, params string[] toys)
    {
        var w = new Scenario(string.Join("\n", "KKKK........", "KKKK........"), cells: true).Put(Belt, Battery(charge));
        for (int i = 0; i < toys.Length; i++) w.Put(Bag + i, new Stack(toys[i], 1));
        return w;
    }

    private static int CrateOf(Scenario w) => w.M.Grid.MachineAt(w.At(0, 0))!.Id;

    [Fact]
    public void SwitchedOnFromTheBagItDrawsItsDrawEveryTick()
    {
        var w = Carrying(Full, Lamp).Do(new Run(Lamp, true)).Run(5);
        Assert.Empty(w.Refusals);
        Assert.Equal([Lamp], On(w));
        Assert.Equal(Full - 5 * LampDraw, BeltOf(w));
    }

    [Fact]
    public void TwoToysDrainTheirSumAndAreListedInContentOrder()
    {
        var w = Carrying(Full, Scanner, Lamp).Do(new Run(Scanner, true)).Do(new Run(Lamp, true)).Do(new Run(Lamp, true)).Run(4);
        Assert.Empty(w.Refusals);
        Assert.Equal([Lamp, Scanner], On(w));
        Assert.Equal(Full - 4 * (LampDraw + ScannerDraw), BeltOf(w));
    }

    [Fact]
    public void TheToolOnThenAToyOnBothStayOnAndEitherOffLeavesTheOther()
    {
        var w = Carrying(Full, Lamp).GiveItems(0, (Drill, 1)).Wields(Drill);
        w.Do(new Run(Drill, true)).Run().Do(new Run(Lamp, true)).Run(3);
        Assert.Equal(Drill, w.M.Items.Running(0));
        Assert.Equal([Lamp], On(w));
        Assert.Equal(Full - 4 * DrillDraw - 3 * LampDraw, BeltOf(w));
        w.Do(new Run(Drill, false)).Run();
        Assert.Null(w.M.Items.Running(0));
        Assert.Equal([Lamp], On(w));
        w.Do(new Run(Drill, true)).Do(new Run(Lamp, false)).Run();
        Assert.Equal(Drill, w.M.Items.Running(0));
        Assert.Empty(On(w));
    }

    [Fact]
    public void TheToolPaysFirst()
    {
        // Enough for the drill's tick and not the lamp's after it: the lamp goes off, the drill runs on.
        var w = Carrying(2 * (DrillDraw + LampDraw) - 1, Lamp).GiveItems(0, (Drill, 1)).Wields(Drill);
        w.Do(new Run(Drill, true)).Do(new Run(Lamp, true)).Run();
        Assert.Equal([Lamp], On(w));
        w.Run();
        Assert.Equal(Drill, w.M.Items.Running(0));
        Assert.Empty(On(w));
        Assert.Equal(LampDraw - 1, BeltOf(w));
    }

    [Fact]
    public void ABeltThatCannotPayATickSwitchesEveryToyOffAndTheyStayOffAfterCharging()
    {
        int tick = LampDraw + ScannerDraw;
        var w = Carrying(2 * tick + tick - 1, Lamp, Scanner).Do(new Run(Lamp, true)).Do(new Run(Scanner, true)).Run(2);
        Assert.Equal([Lamp, Scanner], On(w));
        // One battery cannot pay the two together, though it could pay the lamp: both go off, paying nothing.
        w.Run();
        Assert.Empty(On(w));
        Assert.Equal(tick - 1, BeltOf(w));
        w.Put(Belt, Battery(Full)).Run(20);
        Assert.Empty(On(w));
        Assert.Equal(Full, BeltOf(w));
    }

    [Fact]
    public void OffStopsItsDrawAndIsNeverRefused()
    {
        var w = Carrying(Full, Lamp).Do(new Run(Lamp, true)).Run(2).Do(new Run(Lamp, false)).Run(10);
        Assert.Empty(On(w));
        Assert.Equal(Full - 2 * LampDraw, BeltOf(w));
        // Off for a toy not on, or not carried at all, is no refusal.
        w.Do(new Run(Lamp, false)).Do(new Run(Reel, false)).Run();
        Assert.Empty(w.Refusals);
    }

    [Fact]
    public void MovedIntoACrateItGoesOff()
    {
        var w = Carrying(Full, Lamp).Do(new Run(Lamp, true)).Run(2);
        w.Do(new Move(new Slot(Bag), new Target(0, CrateOf(w)), 1)).Run(5);
        Assert.Empty(w.Refusals);
        Assert.Empty(On(w));
        Assert.Equal(Full - 2 * LampDraw, BeltOf(w));
    }

    [Fact]
    public void DroppedFromTheBagItGoesOff()
    {
        var w = Carrying(Full, Lamp).Do(new Run(Lamp, true)).Run(2);
        w.Do(new Drop(new Slot(Bag), 1, w.SpotOf(w.At(6, 1)), 1)).Run(5);
        Assert.Empty(w.Refusals);
        Assert.Empty(On(w));
        Assert.Equal(Full - 2 * LampDraw, BeltOf(w));
    }

    [Fact]
    public void MovedWithinTheBagItStaysOn()
    {
        var w = Carrying(Full, Lamp).Do(new Run(Lamp, true)).Run().Do(new Move(new Slot(Bag), new Target(2), 1)).Run(3);
        Assert.Equal([Lamp], On(w));
        Assert.Equal(Full - 4 * LampDraw, BeltOf(w));
    }

    [Fact]
    public void TheDeathDropKeepsTheToyAsGearButSwitchesItOff()
    {
        var w = new Scenario(Vacuum).Put(Belt, Battery(Full)).Put(Bag, new Stack(Lamp, 1)).Put(Bag + 1, new Stack("scrap", 5));
        w.Do(new EnterCell(1)).Run().Do(new Run(Lamp, true)).Run(2).Do(new Succumb()).Run();
        Assert.Empty(w.Refusals);
        Assert.Empty(On(w));
        Assert.Equal(new Stack(Lamp, 1), w.M.Items.Inventory(0)[Bag]);
        Assert.Null(w.M.Items.Inventory(0)[Bag + 1]);
        int left = BeltOf(w);
        w.Run(10);
        Assert.Equal(left, BeltOf(w));
    }

    [Fact]
    public void PassingOutSwitchesEveryToyOff()
    {
        var w = new Scenario(Vacuum).Put(Belt, Battery(Full)).Put(Bag, new Stack(Lamp, 1)).Put(Bag + 1, new Stack(Reel, 1));
        w.Do(new EnterCell(1)).Run().Do(new Run(Lamp, true)).Do(new Run(Reel, true)).Run();
        Assert.Equal([Lamp, Reel], On(w));
        for (int ticks = 0; ticks < 4000 && w.M.Crew.HeroOf(0)!.Out == 0; ticks++) w.Run();
        Assert.True(w.M.Crew.HeroOf(0)!.Out > 0);
        Assert.Empty(On(w));
    }

    [Fact]
    public void LeavingSwitchesEveryToyOff()
    {
        var w = new Scenario(Vacuum).Put(Belt, Battery(Full)).Put(Bag, new Stack(Lamp, 1));
        w.Do(new EnterCell(1)).Run().Do(new Run(Lamp, true)).Run().Do(new Leave()).Run(5);
        Assert.Empty(On(w));
    }

    [Fact]
    public void InCreativeModeToysDrawNothingWithOrWithoutABattery()
    {
        var w = Carrying(LampDraw - 1, Lamp, Scanner).Do(new SetCreative(true)).Do(new Run(Lamp, true)).Do(new Run(Scanner, true)).Run(100);
        Assert.Empty(w.Refusals);
        Assert.Equal([Lamp, Scanner], On(w));
        Assert.Equal(LampDraw - 1, BeltOf(w));
    }

    [Fact]
    public void RefusedWhenNotInTheOwnOpenSlotsOrWhenTheBeltCannotPayTheToolEveryToyAndThisOne()
    {
        var w = Carrying(Full);
        int crate = CrateOf(w);
        // In a crate, carried by another peer, carried by none: none is in the sender's own slots.
        w.Put(0, new Stack(Lamp, 1), crate: crate).Put(Bag, new Stack(Reel, 1), peer: 1);
        w.Do(new Run(Lamp, true)).Do(new Run(Reel, true)).Do(new Run(Scanner, true)).Run();
        Assert.Equal(["items.notCarried", "items.notCarried", "items.notCarried"], Reasons(w));
        Assert.Empty(On(w));
        // The drill and the lamp fit what the battery holds; the scanner as well does not.
        var flat = Carrying(DrillDraw + LampDraw + ScannerDraw - 1, Lamp, Scanner).GiveItems(0, (Drill, 1)).Wields(Drill);
        flat.Do(new Run(Drill, true)).Do(new Run(Lamp, true)).Do(new Run(Scanner, true)).Run();
        Assert.Equal(["items.flat"], Reasons(flat));
        Assert.Equal(Drill, flat.M.Items.Running(0));
        Assert.Equal([Lamp], On(flat));
        // Switched on again, one already on counts once.
        var again = Carrying(LampDraw, Lamp).Do(new Run(Lamp, true)).Do(new Run(Lamp, true)).Run();
        Assert.Empty(again.Refusals);
    }

    [Fact]
    public void ToysStayOnOverASaveAndALoad()
    {
        var w = Carrying(Full, Lamp, Reel).Do(new Run(Reel, true)).Do(new Run(Lamp, true)).Run(2).Reload().Run(3);
        Assert.Equal([Lamp, Reel], On(w));
        Assert.Equal(Full - 5 * (LampDraw + DrawOf(Reel)), BeltOf(w));
    }

    [Fact]
    public void ToysStayOnAcrossSurfacesPayingThere()
    {
        var w = new Scenario(string.Join("\n", "............", ".##########.", ".#..D..S..#.", ".##########.", "............"));
        w.Do(new EnterCell(w.M.Crew.Spawn)).Do(new OpenSurface(Content.Surfaces.TestStrip.Id)).Run();
        w.Put(Belt, Battery(Full)).Put(Bag, new Stack(Lamp, 1)).Put(Bag + 1, new Stack(Scanner, 1));
        w.Do(new Run(Scanner, true)).Do(new Run(Lamp, true)).Run();
        w.Do(new Transfer(1)).Run();
        var there = w.On(1);
        Assert.Equal([Lamp, Scanner], there.Items.ToysOn(0));
        Assert.Empty(w.M.Items.ToysOn(0));
        Assert.Equal(Full - 2 * (LampDraw + ScannerDraw), there.Items.BeltCharge(0).Charge);
    }

    [Fact]
    public void EveryToyIsACarriedItemThatDrawsAndIsMadeAtTheWorkbench()
    {
        Assert.Equal(3, Toys.All.Count);
        Assert.Equal(Toys.All.Count, Toys.All.Distinct().Count());
        var bench = Stations.Get("workbench").Rows.SelectMany(r => r).ToList();
        Assert.All(Toys.All, toy =>
        {
            var spec = Content.Items.Get(toy);
            Assert.True(spec.Draw > 0, toy);
            Assert.True(spec.Gear, toy);
            Assert.Null(spec.Equip);
            Assert.Contains(toy, bench);
            Assert.Contains(Crafts.All, c => c.Item == toy);
        });
        // The lamp alone runs about ten minutes on a starting battery, the scanner costs a little more, the reel less.
        Assert.InRange(Charge.Battery / LampDraw / World.TicksPerSecond, 9 * 60, 11 * 60);
        Assert.True(ScannerDraw > LampDraw && DrawOf(Reel) < LampDraw);
    }

    // Invariants.

    private abstract record Step;
    private sealed record Sending(Command Sent) : Step;
    private sealed record Waiting(int Ticks) : Step;

    /// <summary>The crate of <see cref="Stocked"/> and a spot of its floor.</summary>
    private static readonly (int Crate, Spot Floor) Spots = Stocked() is var s ? (CrateOf(s), s.SpotOf(s.At(6, 1))) : default;

    /// <summary>Where a toy goes: its own bag slots, the belt (refused), the crate, or the floor.</summary>
    private static Gen<Step> StepOf(int crate, Spot floor)
    {
        var peer = Gen.Choose(0, 1);
        var item = Gen.Frequency((3, Gen.Elements(Toys.All.ToArray())), (1, Gen.Constant(Drill)));
        var run = from i in item
                  from turnsOn in Gen.Frequency((3, Gen.Constant(true)), (1, Gen.Constant(false)))
                  from p in peer
                  select (Step)new Sending(new Run(i, turnsOn) { From = p });
        var slot = Gen.Frequency((4, Gen.Choose(0, 12)), (1, Gen.Constant(Inventory.Slots + 2)));
        var move = from src in slot
                   from dst in slot
                   from p in peer
                   select (Step)new Sending(new Move(new Slot(src), new Target(dst), 1) { From = p });
        var stow = from src in slot
                   from p in peer
                   from back in Gen.Elements(true, false)
                   select (Step)new Sending(back ? new Move(new Slot(0, crate), new Target(src), 1) { From = p } : new Move(new Slot(src), new Target(0, crate), 1) { From = p });
        var drop = from src in slot from p in peer select (Step)new Sending(new Drop(new Slot(src), 1, floor, 1) { From = p });
        var pick = from p in peer from id in Gen.Choose(1, 6) select (Step)new Sending(new PickUp(id) { From = p });
        var creative = from turnsOn in Gen.Frequency((1, Gen.Constant(true)), (3, Gen.Constant(false)))
                       from p in peer
                       select (Step)new Sending(new SetCreative(turnsOn) { From = p });
        var wait = Gen.Frequency((3, Gen.Choose(1, 20)), (1, Gen.Choose(100, 900))).Select(t => (Step)new Waiting(t));
        return Gen.Frequency((5, run), (3, move), (2, stow), (1, drop), (1, pick), (1, creative), (5, wait));
    }

    /// <summary>Two peers with every toy and a drill in the hotbar, batteries of many charges on their belts, and a crate.</summary>
    private static Scenario Stocked()
    {
        var w = Carrying(30 * (LampDraw + ScannerDraw) + 7);
        foreach (int p in new[] { 0, 1 })
        {
            for (int i = 0; i < Toys.All.Count; i++) w.Put(1 + i, new Stack(Toys.All[i], 1), peer: p);
            w.Put(0, new Stack(Drill, 1), peer: p);
        }
        w.Put(Belt, Battery(Full / 40), peer: 1).Put(Belt + 1, Battery(DrillDraw + LampDraw), peer: 1);
        return w;
    }

    [Property(MaxTest = 200)]
    public Property AToyOnIsInItsPeersOwnOpenSlotsOnceAndPaidThisTick() =>
        Prop.ForAll(Gen.Choose(1, 40).SelectMany(n => StepOf(Spots.Crate, Spots.Floor).ArrayOf(n)).ToArbitrary(), steps =>
        {
            var w = Stocked();
            int paid = 0;
            void Holds()
            {
                foreach (int peer in new[] { 0, 1 })
                {
                    var on = w.M.Items.ToysOn(peer);
                    Assert.Equal(on.Distinct().Count(), on.Count);
                    Assert.Equal(on.OrderBy(Toys.IndexOf), on);
                    var slots = w.M.Items.Inventory(peer);
                    foreach (string toy in on)
                        Assert.Contains(Enumerable.Range(0, Inventory.Slots), i => slots[i]?.Item == toy && w.M.Items.SlotOpen(peer, new Slot(i)));
                }
            }
            foreach (var step in steps)
            {
                if (step is Sending c)
                {
                    w.Do(c.Sent).Run();
                    Holds();
                    continue;
                }
                for (int t = 0; t < ((Waiting)step).Ticks; t++)
                {
                    var before = new[] { 0, 1 }.Select(p => BeltOf(w, p)).ToArray();
                    w.Run();
                    Holds();
                    foreach (int peer in new[] { 0, 1 })
                    {
                        var on = w.M.Items.ToysOn(peer);
                        int draw = on.Sum(DrawOf) + (w.M.Items.Running(peer) is { } tool ? DrawOf(tool) : 0);
                        if (w.M.Items.Creative(peer)) Assert.Equal(before[peer], BeltOf(w, peer));
                        else Assert.Equal(before[peer] - draw, BeltOf(w, peer));
                        if (on.Count > 0 && !w.M.Items.Creative(peer)) paid++;
                    }
                }
            }
            return true.ToProperty().Classify(paid > 0, "paid");
        });
}
