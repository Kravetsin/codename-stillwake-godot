using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Debris;
using Stillwake.Sim.Items;
using Xunit;
using AroundHeroes = Stillwake.Content.AroundHeroes;
using Body = Stillwake.Sim.Debris.Body;
using DebrisSpec = Stillwake.Content.Debris;
using HalfBox = Stillwake.Content.HalfBox;
using Inventory = Stillwake.Content.Inventory;

namespace Stillwake.Sim.Tests;

/// <summary>
/// Debris, lines and floating loot in open space (open-space): nothing ends at the ship's grid; what floats far off goes as the
/// far field does, unseen for its linger or out of every hero's hard box, but near the ship, a body or a towed piece.
/// </summary>
public class OpenSpaceDebrisTests
{
    private static readonly AroundHeroes Around = (AroundHeroes)DebrisSpec.Far.Anchor;
    private const int Unit = Rays.Cell;

    /// <summary>
    /// 320×60 cells of space round a hull at columns 150 to 155, rows 28 to 30: its stream's box spans columns 22 to 283 and rows 4 to
    /// 54; the build zone is the whole grid, so loot counts as near the ship from column -136 to 455 and row -96 to 155.
    /// </summary>
    private static Scenario Ship() => new(DebrisZonesTests.Open(320, 60, 150, 28, 6, 3));

    /// <summary>A spot a thousand cells left of the grid, past every box.</summary>
    private static readonly Spot Far = new(-1000, 30);

    /// <summary>The ship with hero 0 at <paramref name="at"/>, in creative mode so it never passes out there.</summary>
    private static Scenario Out(Spot at) => Ship().Do(new SetCreative(true)).Do(new Enter(at.X, at.Y)).Run();

    private static IEnumerable<Piece> FarPieces(Scenario w) => w.M.Debris.Pieces.Where(p => p.Zone == DebrisSpec.Far.Id);
    private static DebrisState Debris(Scenario w) => (DebrisState)w.M.Debris.Slice;
    private static Spot SpotOf(Piece p) => Spot.Under(p.X, p.Y);
    private static bool Within(Spot a, Spot b, HalfBox box) => Math.Abs((long)a.X - b.X) <= box.X && Math.Abs((long)a.Y - b.Y) <= box.Y;

    /// <summary>The first far piece, run till one spawns.</summary>
    private static Piece FirstFar(Scenario w)
    {
        for (int t = 0; t < 100 && !FarPieces(w).Any(); t++) w.Run();
        return FarPieces(w).First();
    }

    /// <summary>A piece of <paramref name="item"/> put out by hand in the middle of <paramref name="at"/>, still.</summary>
    private static Piece Put(Scenario w, Spot at, string item)
    {
        var debris = Debris(w);
        var p = new Piece { Id = debris.NextId++, Zone = DebrisSpec.Far.Id, Item = item, X = at.X * Unit + Unit / 2, Y = at.Y * Unit + Unit / 2, SeenAt = debris.Clock };
        p.Start = p.X;
        debris.Pieces.Add(p);
        SentryTests.Guarded(w);
        return p;
    }

    /// <summary>The first slot of <paramref name="peer"/>'s inventory holding <paramref name="item"/>; slot -1 for none.</summary>
    private static Items.Place SlotOf(Scenario w, string item, int peer = 0) => new(w.M.Items.Inventory(peer).Select((s, i) => (s, i)).FirstOrDefault(t => t.s?.Item == item, (null, -1)).i);

    /// <summary>A spot between the keep and hard boxes' heights below <paramref name="at"/>: out of its keep box, in its hard box.</summary>
    private static Spot Aside(Spot at) => at with { Y = at.Y + (Around.Keep.Y + Around.Hard.Y) / 2 };

    [Fact]
    public void SpawnsTheFarFieldOnTheRingRoundAHeroFarOffTheGrid()
    {
        var w = Out(Far);
        var piece = FirstFar(w);
        var at = SpotOf(piece);
        Assert.True(Within(at, Far, Around.RingTo) && !Within(at, Far, DebrisSpec.View), $"{at}");
        Assert.Null(w.M.Grid.CellOf(at));
        w.Run(200);
        Assert.True(FarPieces(w).Count() > 20);
        Assert.All(FarPieces(w), p => Assert.Null(w.M.Grid.CellOf(SpotOf(p))));
    }

    [Fact]
    public void KeepsAFarPieceOffTheGridWhileSeenAndLetsItGoItsLingerAfter()
    {
        var w = Out(Far);
        var piece = FirstFar(w);
        // Set still beside the hero: seen every tick, however long.
        w.Do(new Moved(w.M.Debris.Clock, [new Body(piece.Id, Far.X * Unit + 5_500, Far.Y * Unit + 500, 0, 0, 0, 0)], [])).Run(Around.Linger + 10);
        Assert.Empty(w.Refusals);
        Assert.Equal(Debris(w).Clock, piece.SeenAt);
        w.Do(new Enter(Far.X, Aside(Far).Y)).Run();
        int seen = piece.SeenAt;
        Assert.Equal(Debris(w).Clock - 1, seen);
        w.Run(seen + Around.Linger - 1 - Debris(w).Clock);
        Assert.NotNull(w.M.Debris.PieceById(piece.Id));
        w.Run();
        Assert.Null(w.M.Debris.PieceById(piece.Id));
    }

    [Fact]
    public void AStreamPieceKnockedOutOfItsBoxStaysWhileSeenAndGoesOnceNot()
    {
        // A hero above the box, rows -16 and up being in it, sees the piece fed out to it.
        var w = Out(new Spot(140, -40));
        Piece? piece = null;
        for (int t = 0; t < 200 && piece == null; t++) piece = w.Run().M.Debris.Pieces.FirstOrDefault(p => p.Zone == DebrisSpec.Ship.Id);
        Assert.NotNull(piece);
        w.Do(new Moved(w.M.Debris.Clock, [new Body(piece.Id, 140_500, -39_500, -piece.Speed, 0, 0, 0)], [])).Run(50);
        Assert.Empty(w.Refusals);
        Assert.NotNull(w.M.Debris.PieceById(piece.Id));
        w.Do(new Enter(140, -400)).Run();
        Assert.Null(w.M.Debris.PieceById(piece.Id));
    }

    [Fact]
    public void AStreamPieceStartingPastASmallGridStillReachesTheShip()
    {
        // 40×20, the hull at columns 10 to 15 and rows 8 to 10: the stream starts at column 143, far past the grid's right edge.
        var w = new Scenario(DebrisZonesTests.Open(40, 20, 10, 8, 6, 3) with { DebrisAtStart = 0 });
        Piece? piece = null;
        for (int t = 0; t < 200 && piece == null; t++) piece = w.Run().M.Debris.Pieces.FirstOrDefault(p => p.Zone == DebrisSpec.Ship.Id);
        Assert.NotNull(piece);
        Assert.Equal((143_500, (10 - DebrisSpec.Lead) * Unit), (piece.Start, piece.End));
        while (piece.X >= 16 * Unit)
        {
            w.Run();
            Assert.Same(piece, w.M.Debris.PieceById(piece.Id));
        }
        // Past the hull and on, left of the grid, till its end.
        w.Run((piece.X - piece.End) / piece.Speed - 1);
        Assert.NotNull(w.M.Debris.PieceById(piece.Id));
        Assert.True(piece.X < 0);
        w.Run(2);
        Assert.Null(w.M.Debris.PieceById(piece.Id));
    }

    [Fact]
    public void AWreckBrokenFarOffTheGridFloatsItsLootToBePickedUpAndLetGoUnseen()
    {
        var w = Out(Far);
        var wreck = Put(w, Far with { X = Far.X + 3 }, "engineBlock");
        ((IDebrisOps)w.M.Debris).Hit(0, wreck.Id, Content.Wreckage.HpOf("engineBlock")!.Value);
        var loot = w.M.Items.Floor.ToList();
        Assert.True(loot.Count >= 4);
        Assert.All(loot, s => Assert.Equal(((int?)null, Far with { X = Far.X + 3 }), (s.Cell, s.Spot)));
        w.Run();
        w.Do(new PickUp(loot[0].Id)).Run();
        Assert.Empty(w.Refusals);
        Assert.Contains(w.M.Items.Totals(0), t => t.Item == loot[0].Item);
        Assert.DoesNotContain(w.M.Items.Floor, s => s.Id == loot[0].Id);
        w.Run(Around.Linger + 10);
        Assert.Equal(loot.Count - 1, w.M.Items.Floor.Count);
        // Out of every keep box, in a hard one: gone the far field's linger after it was last seen.
        w.Do(new Enter(Far.X, Aside(Far).Y)).Run();
        w.Run(Around.Linger - 2);
        Assert.Equal(loot.Count - 1, w.M.Items.Floor.Count);
        w.Run();
        Assert.Empty(w.M.Items.Floor);
        Assert.Empty(Debris(w).StacksSeen);
    }

    [Fact]
    public void AStackThrownFromTheAirlockIsKeptNearTheShipSeenOrNot()
    {
        var w = Out(new Spot(5, 30)).GiveItems(0, ("scrap", 5));
        w.Do(new Drop(SlotOf(w, "scrap"), 5, new Spot(-50, 30), 0)).Run();
        Assert.Empty(w.Refusals);
        w.Do(new Enter(Far.X, Far.Y)).Run(Around.Linger + 100);
        var stack = Assert.Single(w.M.Items.Floor);
        Assert.Null(stack.Cell);
        Assert.True(stack.Spot.X < -50 && w.M.Debris.NearShip.Contains(stack.Spot.X, stack.Spot.Y), $"{stack.Spot}");
        Assert.Empty(Debris(w).StacksSeen);
    }

    [Fact]
    public void ADeathFarOffTheGridLeavesTheBodyThereTillItsTimeIsUp()
    {
        var w = Ship().Do(new Enter(Far.X, Far.Y)).GiveItems(0, ("scrap", 7)).Run();
        for (int i = 0; i < 2 * Scenario.Full * Content.Crew.BreathEvery && w.M.Crew.HeroOf(0)!.Out == 0; i++) w.Run();
        // Never again: woken at the spawn, it would die there and leave another.
        w.Do(new SetCreative(true)).Run();
        var body = Assert.Single(w.M.Items.Floor);
        Assert.Equal(((int?)null, "scrap", 7), (body.Cell, body.Item, body.Count));
        Assert.True(body.Spot.X < -900, $"{body.Spot}");
        int died = body.Body!.Died, ticks = ((ItemsState)w.M.Items.Slice).Ticks;
        w.Run(died + Content.Floor.BodyLasts - 1 - ticks);
        Assert.Same(body, Assert.Single(w.M.Items.Floor));
        w.Run();
        Assert.Empty(w.M.Items.Floor);
    }

    [Fact]
    public void DropsAndStashesFarOffTheGridAreTaken()
    {
        var w = Out(Far).GiveItems(0, ("scrap", 5));
        w.Do(new Drop(SlotOf(w, "scrap"), 2, Far, 0)).Run();
        Assert.Empty(w.Refusals);
        var dropped = Assert.Single(w.M.Items.Floor);
        Assert.Equal(((int?)null, Far, 2), (dropped.Cell, dropped.Spot, dropped.Count));

        // Crates on the grid's top edge, stashed into from three cells above it.
        var store = new Scenario("KKKK....\nKKKK....", cells: true).Do(new SetCreative(true)).Do(new Enter(1, -3)).Run();
        int crate = store.M.Grid.MachineAt(store.At(0, 0))!.Id;
        store.Put(0, new Stack("scrap", 1), crate: crate).Put(Inventory.Hotbar, new Stack("scrap", 4));
        store.Do(new Stash(new Spot(1, -3), [])).Run();
        Assert.Empty(store.Refusals);
        Assert.Equal(new Stack("scrap", 5), store.M.Items.Crate(crate)[0]);
        Assert.Null(store.M.Items.Inventory(0)[Inventory.Hotbar]);
    }

    [Fact]
    public void AFullBagCatchingFarOffTheGridLeavesWhatDidNotFitFloating()
    {
        var w = Out(Far);
        w.GiveItems(0, ("canister", (Inventory.Slots - Inventory.Kit.Count) * Content.Items.Get("canister").Stack));
        var chunk = Put(w, Far with { X = Far.X + 1 }, "scrapChunk");
        w.Do(new Grab(chunk.Id)).Run();
        Assert.Empty(w.Refusals);
        var left = Assert.Single(w.M.Items.Floor);
        Assert.Equal(("scrapChunk", (int?)null), (left.Item, left.Cell));
        Assert.True(Within(left.Spot, Far, new HalfBox(2, 2)), $"{left.Spot}");
    }

    [Fact]
    public void TwoStillStacksOffTheGridNeverMergeNearOrFar()
    {
        var w = Out(Far).GiveItems(0, ("scrap", 9));
        var there = Far with { X = Far.X + 30 };
        w.Do(new Drop(SlotOf(w, "scrap"), 3, Far, 0)).Do(new Drop(SlotOf(w, "scrap"), 3, Far, 0))
            .Do(new Drop(SlotOf(w, "scrap"), 3, there, 0)).Run(100);
        Assert.Empty(w.Refusals);
        Assert.Equal([3, 3, 3], w.M.Items.Floor.Select(s => s.Count));
        Assert.Equal(2, w.M.Items.Floor.Count(s => s.Spot.X < there.X - 10));
    }

    [Fact]
    public void FloatingLootSeenFarOffIsSavedAndLoadsToGoAtTheSameTick()
    {
        var w = Out(Far).GiveItems(0, ("scrap", 4));
        w.Do(new Drop(SlotOf(w, "scrap"), 4, Far, 0)).Run(10);
        w.Do(new Enter(Far.X, Aside(Far).Y)).Run(50);
        var stack = Assert.Single(w.M.Items.Floor);
        Assert.Equal(stack.Id, Assert.Single(Debris(w).StacksSeen).Stack);
        var copy = new Scenario(DebrisZonesTests.Open(320, 60, 150, 28, 6, 3)).Reload(w.World.Save());
        Assert.Equal(w.World.Hash(), copy.World.Hash());
        Assert.Equal(Debris(w).StacksSeen.Select(s => (s.Stack, s.At)), Debris(copy).StacksSeen.Select(s => (s.Stack, s.At)));
        for (int t = 0; t < Around.Linger && w.M.Items.Floor.Count > 0; t++)
        {
            w.Run();
            copy.Run();
            Assert.Equal(w.World.Hash(), copy.World.Hash());
        }
        Assert.Empty(w.M.Items.Floor);
        Assert.Empty(copy.M.Items.Floor);
    }

    [Fact]
    public void OnAPlanetADropOffTheGridIsRefused()
    {
        var w = new Scenario(Layout.Parse(["......", "......", "######"]) with { Kind = Content.Surfaces.TestStrip.Id })
            .Do(new EnterCell(6 + 2)).GiveItems(0, ("scrap", 5)).Run();
        w.Do(new Drop(SlotOf(w, "scrap"), 2, new Spot(-1, 1), 0)).Run();
        Assert.Equal(["items.noCell"], w.Refusals.Select(r => r.Reason));
        Assert.Empty(w.M.Items.Floor);
    }

    // The invariant.


    private sealed record Step(int Kind, int Peer, int X, int Y, int Ticks);

    /// <summary>
    /// Heroes entering anywhere, near the grid and far off it, creative or not, so some die out there; dropping, hooking and long waits:
    /// after every tick each far piece or floating stack off the grid is in some hero's hard box and was seen within the far field's
    /// linger, near the ship, a body or towed. Seen is tracked here, by the boxes, not read from the module.
    /// </summary>
    [Property(MaxTest = 25)]
    public Property EverythingFloatingOffTheGridIsSeenLatelyNearTheShipABodyOrTowed() => FloatingRule();

    /// <summary>A drum burst broke a piece by a hard box's edge after the sweep, its loot left out of every box for a tick.</summary>
    [Property(MaxTest = 6, Replay = "12334831352114008232,14333709427526963761")]
    public Property LootABurstThrowsPastEveryHardBoxIsLostTheSameTick() => FloatingRule();

    private static Property FloatingRule()
    {
        var spot = Gen.Frequency(
            (2, from x in Gen.Choose(-150, 470) from y in Gen.Choose(-100, 160) select (x, y)),
            (3, from x in Gen.Choose(-3000, 3000) from y in Gen.Choose(-2000, 2000) select (x, y)));
        var step = from kind in Gen.Frequency((3, Gen.Constant(0)), (3, Gen.Constant(1)), (2, Gen.Constant(2)), (1, Gen.Constant(3)), (3, Gen.Constant(4)))
                   from peer in Gen.Choose(0, 2)
                   from at in spot
                   from ticks in Gen.Frequency((3, Gen.Choose(1, 40)), (2, Gen.Choose(100, 700)))
                   select new Step(kind, peer, at.x, at.y, ticks);
        var cases = from creative in Gen.Elements(true, false) from n in Gen.Choose(1, 12) from steps in step.ArrayOf(n) select (creative, steps);
        return Prop.ForAll(cases.ToArbitrary(), c =>
        {
            var w = Ship().Do(new SetCreative(c.creative));
            for (int peer = 0; peer < 3; peer++) w.GiveItems(peer, ("scrap", 200));
            var seen = new Dictionary<(bool Stack, int Id), int>();
            foreach (var s in c.steps)
            {
                switch (s.Kind)
                {
                    case 0: w.Do(new Enter(s.X, s.Y) { From = s.Peer }); break;
                    case 1:
                        var at = w.M.Crew.HeroOf(s.Peer)?.At ?? new Spot(s.X, s.Y);
                        if (SlotOf(w, "scrap", s.Peer) is { Slot: >= 0 } slot)
                            w.Do(new Drop(slot, 1 + s.Ticks % 5, s.Ticks % 3 == 0 ? new Spot(s.X, s.Y) : at, s.Ticks % 3 - 1) { From = s.Peer });
                        break;
                    case 2:
                        var far = FarPieces(w).ToList();
                        if (far.Count > 0) w.Do(new Hook(far[Math.Abs(s.X) % far.Count].Id, 0, 0) { From = s.Peer });
                        break;
                    case 3: w.Do(new SetCreative(!c.creative)); break;
                }
                for (int t = 0; t < (s.Kind == 4 ? s.Ticks : 1); t++)
                {
                    w.Run();
                    if (Floating(w, seen) is { } broken) return false.Label(broken);
                }
            }
            return true.ToProperty();
        });
    }

    /// <summary>
    /// What breaks the rule after a tick, or null; <paramref name="seen"/> is the last tick each piece or stack was seen, kept here:
    /// on the tick it first floats far, and each tick in some hero's keep box, near the ship or towed.
    /// </summary>
    private static string? Floating(Scenario w, Dictionary<(bool Stack, int Id), int> seen)
    {
        int clock = Debris(w).Clock;
        var heroes = w.M.Crew.Heroes.Select(h => h.At).ToList();
        var near = w.M.Debris.NearShip;
        bool InKeep(Spot at) => heroes.Any(h => Within(at, h, Around.Keep));
        bool InHard(Spot at) => heroes.Any(h => Within(at, h, Around.Hard));
        string? Check(bool stack, int id, Spot at, bool kept)
        {
            if (kept || InKeep(at) || !seen.ContainsKey((stack, id))) seen[(stack, id)] = kept || InKeep(at) ? clock : clock - 1;
            if (kept) return null;
            if (!InHard(at)) return $"{(stack ? "stack" : "piece")} {id} at {at}, out of every hard box";
            if (clock - seen[(stack, id)] >= Around.Linger) return $"{(stack ? "stack" : "piece")} {id} at {at}, unseen since {seen[(stack, id)]}";
            return null;
        }
        foreach (var p in FarPieces(w))
            if (w.M.Grid.CellOf(SpotOf(p)) == null && Check(false, p.Id, SpotOf(p), w.M.Debris.LineOn(p.Id) != null) is { } broken)
                return broken;
        foreach (var s in w.M.Items.Floor)
            if (s.Cell == null && Check(true, s.Id, s.Spot, s.Body != null || near.Contains(s.Spot.X, s.Spot.Y)) is { } broken)
                return broken;
        return null;
    }
}
