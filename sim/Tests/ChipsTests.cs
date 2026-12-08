using System.Text.Json.Nodes;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Content;
using Stillwake.Sim.Atmosphere;
using Stillwake.Sim.Chips;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Items;
using Xunit;
using C = Stillwake.Content.Chips;
using Hero = Stillwake.Sim.Crew.Hero;

namespace Stillwake.Sim.Tests;

/// <summary>The hero's chip board (chip-board, docs/plans/board.md): its commands, feeding, grips, living chips, organs and drops.</summary>
public class ChipsTests
{
    /// <summary>A pod in a vacuum room, never aired; the spawn right of it.</summary>
    private const string PodRoom = """
        ###########
        #.........#
        #..OOO...S#
        #..OOO....#
        #..OOO....#
        ###########
        """;

    /// <summary>Nine wide, doubled: a sealed room with a vent above a tank, the spawn inside it.</summary>
    private const string Room = """
        #########
        #V..S...#
        #TT.....#
        #TT.....#
        #########
        """;

    private static int AtPod(int x, int y) => y * 22 + x;
    /// <summary>Right of the pod past its air's reach: vacuum, and no pod.</summary>
    private static readonly int Beyond = AtPod(14, 6);

    private static Hero HeroOf(Scenario w, int id = 0) => w.M.Crew.HeroOf(id)!;
    private static Board BoardOf(Scenario w, int peer = 0) => w.M.Chips.BoardOf(peer);
    private static Chip ChipOf(Scenario w, int id, int peer = 0) =>
        BoardOf(w, peer).Seated.Concat(BoardOf(w, peer).Storage).Concat(BoardOf(w, peer).Living).Single(c => c.Id == id);
    private static IEnumerable<string> Reasons(Scenario w) => w.Refusals.Select(r => r.Reason);

    private static Scenario Breaths(Scenario w, int count) =>
        w.Run(count * Content.Crew.BreathEvery - w.Crew().Clock % Content.Crew.BreathEvery);

    /// <summary>The pod room with hero 0 out in the vacuum past the pod, suited and fed.</summary>
    private static Scenario Out(uint seed = 1)
    {
        var w = new Scenario(PodRoom, seed);
        w.Do(new EnterCell(Beyond)).Run();
        return w.Fed();
    }

    /// <summary>A chip of <paramref name="family"/> into peer 0's storage, its rolls at their tier's number unless given.</summary>
    private static Chip Give(Scenario w, string family, int tier = 1, int tips = 0, When when = When.Always, int peer = 0, params Effect[] effects)
    {
        var kind = C.Of(family);
        var chip = new Chip { Family = family, Tier = tier, Tips = tips, When = when };
        chip.EffectsList.AddRange(effects.Length > 0 ? effects : kind.Rolls.Select(r => new Effect(r.Stat, r.PerTier * tier)));
        return w.M.Chips.Give(peer, chip);
    }

    /// <summary>A chip seated on a pin at (<paramref name="x"/>, <paramref name="y"/>), the command run.</summary>
    private static Chip Seat(Scenario w, Chip chip, int x, int y, int? host = null)
    {
        w.Do(new Install(chip.Id, host, x, y)).Run();
        return chip;
    }

    private static Situation Calm => default;

    // The starting board.

    [Fact]
    public void ANewHeroHasItsOrgansSeatedAndFedOneCoreEachAndOneSpareAndNothingSaved()
    {
        var w = Out();
        var board = BoardOf(w);
        Assert.Equal([1, 1, 1], board.Cores);
        Assert.Equal([C.Lungs, C.Battery, C.Stomach], board.Seated.Select(c => c.Family));
        Assert.All(board.Seated, c => Assert.True(c.Fed));
        Assert.Empty(board.Storage);
        Assert.True(w.M.Chips.On(0, Organ.Lungs) && w.M.Chips.On(0, Organ.Battery) && w.M.Chips.On(0, Organ.Stomach));
        Assert.Contains("\"chips\":{\"nextChip\":4,\"boards\":[]}", w.World.Save());
    }

    [Fact]
    public void TheSealsAirAndRunApplyFromTheStartTheirWordsOnlyAreWords()
    {
        var w = Out();
        var totals = w.M.Crew.ChipsOf(0);
        Assert.Equal((-10, -20, 0, 0), (totals.Air, totals.Run, totals.Hunger, totals.Regen));
        Assert.Equal(Scenario.Full, w.M.Crew.CapacityOf(0));
        Assert.Equal(800, w.M.Crew.RunOf(0));
    }

    // SetCores.

    [Fact]
    public void ACoreMovesBetweenBranchesWithinTheFourThePlayerHas()
    {
        var w = Out();
        w.Do(new SetCores(Branch.Air, 2)).Run();
        Assert.Equal([2, 1, 1], BoardOf(w).Cores);
        w.Do(new SetCores(Branch.Charge, 2)).Run();
        Assert.Equal(["chips.noFreeCore"], Reasons(w));
        w.Do(new SetCores(Branch.Satiety, 0)).Do(new SetCores(Branch.Charge, 2)).Run();
        Assert.Equal([2, 2, 0], BoardOf(w).Cores);
        Assert.Single(w.Refusals);
    }

    [Theory]
    [InlineData(Branch.Air, -1)]
    [InlineData(Branch.Overseers, 1)]
    [InlineData(Branch.Air, 5)]
    public void CoresBelowNoneToTheOverseersOrPastTheSpareAreRefused(Branch branch, int n)
    {
        var w = Out().Do(new SetCores(branch, n)).Run();
        Assert.Equal(["chips.noFreeCore"], Reasons(w));
        Assert.Equal([1, 1, 1], BoardOf(w).Cores);
    }

    // Install.

    [Fact]
    public void AChipSeatedOnAPinIsFedOnlyOnceItsBranchHasACoreForIt()
    {
        var w = Out();
        var tank = Seat(w, Give(w, C.Tank, 2), -300, 100);
        Assert.Empty(w.Refusals);
        Assert.Equal((null, -300, 100), (tank.Host, tank.X, tank.Y));
        Assert.False(tank.Fed);
        Assert.Equal(Scenario.Full, w.M.Crew.CapacityOf(0));
        w.Do(new SetCores(Branch.Air, 2)).Run();
        Assert.True(tank.Fed);
        Assert.Equal(Scenario.Full + 24, w.M.Crew.CapacityOf(0));
        Assert.Equal(1000 - 200 - 60, w.M.Crew.RunOf(0));
    }

    [Fact]
    public void AChipSitsOnAFreeTipOfAChipOfItsBranch()
    {
        var w = Out();
        var alveoli = Seat(w, Give(w, C.Alveoli, tips: 1), -300, 0);
        var tank = Seat(w, Give(w, C.Tank), -400, 0, host: alveoli.Id);
        Assert.Empty(w.Refusals);
        Assert.Equal(alveoli.Id, tank.Host);
        // The lungs' tip is free too.
        var second = Seat(w, Give(w, C.Tank), -350, -100, host: 1);
        Assert.Equal(1, second.Host);
        Assert.Empty(w.Refusals);
    }

    [Fact]
    public void InstallRefusesAChipNotInStorageALivingOneAHostGoneOnAnotherBranchOrAnOverseer()
    {
        var w = Out();
        var amp = Give(w, C.Amplifier);
        var tank = Give(w, C.Tank);
        w.Do(new Install(99, null, -300, 0))
            .Do(new Install(amp.Id, null, -300, 0))
            .Do(new Install(tank.Id, 98, -300, 0))
            .Do(new Install(tank.Id, 2, -300, 0))
            .Do(new Install(tank.Id, -1, -300, 0))
            .Run();
        Assert.Equal(["chips.gone", "chips.gone", "chips.gone", "chips.wrongBranch", "chips.wrongBranch"], Reasons(w));
        Assert.Contains(tank, BoardOf(w).Storage);
        // Seated, it is gone from storage: a second click finds nothing.
        w.Refusals.Clear();
        w.Do(new Install(tank.Id, null, -300, 0)).Do(new Install(tank.Id, null, -300, 50)).Run();
        Assert.Equal(["chips.gone"], Reasons(w));
    }

    [Fact]
    public void ASideTakesSevenChipsOnItsPinsAndAHostNoMoreThanItsTips()
    {
        var w = Out();
        // The lungs take one pin.
        for (int i = 0; i < C.Pins - 1; i++) Seat(w, Give(w, C.Tank), -300, i * 40);
        Assert.Empty(w.Refusals);
        var eighth = Give(w, C.Tank);
        w.Do(new Install(eighth.Id, null, -300, 400)).Run();
        Assert.Equal(["chips.noPlace"], Reasons(w));
        // The lungs' one tip.
        Seat(w, eighth, -350, 400, host: 1);
        Assert.Single(w.Refusals);
        w.Do(new Install(Give(w, C.Tank).Id, 1, -350, 450)).Run();
        Assert.Equal(["chips.noPlace", "chips.noPlace"], Reasons(w));
    }

    // Remove.

    [Fact]
    public void RemovingAChipTakesItsWholeSubtreeBackToStorageInIdOrder()
    {
        var w = Out();
        var alveoli = Seat(w, Give(w, C.Alveoli, tips: 2), -300, 0);
        var a = Seat(w, Give(w, C.Alveoli, tips: 1), -400, 0, host: alveoli.Id);
        var b = Seat(w, Give(w, C.Tank), -400, 80, host: alveoli.Id);
        var c = Seat(w, Give(w, C.Tank), -500, 0, host: a.Id);
        var other = Seat(w, Give(w, C.Tank), -300, 200);
        w.Do(new Remove(alveoli.Id)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal([alveoli.Id, a.Id, b.Id, c.Id], BoardOf(w).Storage.Select(s => s.Id));
        Assert.Equal([1, 2, 3, other.Id], BoardOf(w).Seated.Select(s => s.Id));
        Assert.All(BoardOf(w).Storage, s => Assert.Equal((null, 0, 0, false), (s.Host, s.X, s.Y, s.Fed)));
    }

    [Fact]
    public void AnOverseersChipCannotBeRemovedAndOneNotSeatedIsGone()
    {
        var w = Out();
        var tank = Give(w, C.Tank);
        w.Do(new Remove(-4)).Do(new Remove(-1)).Do(new Remove(tank.Id)).Do(new Remove(77)).Run();
        Assert.Equal(["chips.sealed", "chips.sealed", "chips.gone", "chips.gone"], Reasons(w));
    }

    // Plant and uproot.

    [Fact]
    public void ALivingChipIsPlantedMovedAndUprootedAndNothingElseIs()
    {
        var w = Out();
        var amp = Give(w, C.Amplifier);
        var tank = Give(w, C.Tank);
        w.Do(new Plant(amp.Id, -200, 100)).Run();
        Assert.Equal([amp.Id], BoardOf(w).Living.Select(l => l.Id));
        w.Do(new Plant(amp.Id, -250, 120)).Run();
        Assert.Equal((-250, 120), (amp.X, amp.Y));
        w.Do(new Plant(tank.Id, 0, 0)).Do(new Uproot(tank.Id)).Do(new Uproot(55)).Run();
        Assert.Equal(["chips.gone", "chips.gone", "chips.gone"], Reasons(w));
        w.Do(new Uproot(amp.Id)).Run();
        Assert.Empty(BoardOf(w).Living);
        Assert.Contains(amp, BoardOf(w).Storage);
        Assert.Null(amp.Grip);
    }

    // Feeding.

    [Fact]
    public void ABranchFeedsItsOrganFirstThenItsChipsInInstallOrder()
    {
        var w = Out();
        var first = Seat(w, Give(w, C.Tank), -300, 0);
        var second = Seat(w, Give(w, C.Tank), -300, 100);
        w.Do(new SetCores(Branch.Air, 2)).Run();
        Assert.Equal((true, true, false), (ChipOf(w, 1).Fed, first.Fed, second.Fed));
        // The lungs out: the two cores go to the chips; back in, last installed, they are fed first again.
        w.Do(new Remove(1)).Run();
        Assert.Equal((true, true), (first.Fed, second.Fed));
        w.Do(new Install(1, null, -250, -20)).Run();
        Assert.Equal((true, true, false), (ChipOf(w, 1).Fed, first.Fed, second.Fed));
    }

    [Fact]
    public void AnOrganOnAChipsTipIsFedAfterTheChipsItHangsFromButBeforeTheRest()
    {
        var w = Out();
        var other = Seat(w, Give(w, C.Tank), -300, 200);
        var alveoli = Seat(w, Give(w, C.Alveoli, tips: 1), -300, 0);
        w.Do(new Remove(1)).Run();
        w.Do(new Install(1, alveoli.Id, -400, 0)).Do(new SetCores(Branch.Air, 2)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((true, true, false), (alveoli.Fed, ChipOf(w, 1).Fed, other.Fed));
    }

    [Fact]
    public void WithNoCoreABranchIsDarkAndItsChipsDoNothing()
    {
        var w = Out();
        var nerve = Seat(w, Give(w, C.Nerve, 2), 300, 0);
        w.Do(new SetCores(Branch.Charge, 2)).Run();
        Assert.Equal(-10 - 10, w.M.Crew.ChipsOf(0).Air);
        w.Do(new SetCores(Branch.Charge, 0)).Run();
        Assert.False(nerve.Fed);
        Assert.Equal(-10, w.M.Crew.ChipsOf(0).Air);
        Assert.False(w.M.Chips.On(0, Organ.Battery));
    }

    // Grips.

    [Fact]
    public void ALivingChipGripsTheNearestSeatedChipInReachAndANearerOneSeatedLaterTakesIt()
    {
        var w = Out();
        var far = Seat(w, Give(w, C.Tank), -300, 0);
        var amp = Give(w, C.Amplifier);
        w.Do(new Plant(amp.Id, -300, 140)).Run();
        Assert.Equal(far.Id, amp.Grip);
        var near = Seat(w, Give(w, C.Tank), -300, 100);
        Assert.Equal(near.Id, amp.Grip);
        w.Do(new Remove(near.Id)).Run();
        Assert.Equal(far.Id, amp.Grip);
    }

    [Fact]
    public void AGripTieGoesToTheLowerIdAndOutOfReachALivingChipSleeps()
    {
        var w = Out();
        var a = Seat(w, Give(w, C.Tank), -300, -400);
        var b = Seat(w, Give(w, C.Tank), -300, -200);
        var amp = Give(w, C.Amplifier);
        w.Do(new Plant(amp.Id, -300, -300)).Run();
        Assert.Equal(a.Id, amp.Grip);
        w.Do(new Plant(amp.Id, 600, 600)).Run();
        Assert.Null(amp.Grip);
        Assert.False(w.M.Chips.Acts(0, amp.Id, Calm));
        // Exactly at reach still grips.
        w.Do(new Plant(amp.Id, -300 + C.Reach, -400)).Run();
        Assert.Equal(a.Id, amp.Grip);
    }

    // Living chips at work.

    [Fact]
    public void TheStrongestAmplifierMultipliesItsChipsPlusAndMinusHalfAwayFromZeroAndTheOutdoneOneEatsToo()
    {
        var w = Out();
        var tank = Seat(w, Give(w, C.Tank, effects: [new(ChipStat.Air, 3), new(ChipStat.Run, -3)]), -300, 0);
        w.Do(new SetCores(Branch.Air, 2)).Run();
        var weak = Give(w, C.Amplifier, 1);
        var strong = Give(w, C.Amplifier, 2);
        w.Do(new Plant(weak.Id, -300, 60)).Do(new Plant(strong.Id, -300, -60)).Run();
        var working = w.M.Chips.WorkingOf(0, Calm).Single(x => x.Chip == tank.Id);
        // ×1.5: 4.5 → 5 either way.
        Assert.Equal([new Effect(ChipStat.Air, 5), new Effect(ChipStat.Run, -5)], working.Now);
        Assert.True(working.Amplified);
        var totals = w.M.Chips.TotalsOf(0, Calm);
        Assert.Equal(ChipsModule.AppetiteOf(weak) + ChipsModule.AppetiteOf(strong), totals.Hunger);
        Assert.Equal((20, 30), (ChipsModule.AppetiteOf(weak), ChipsModule.AppetiteOf(strong)));
    }

    [Fact]
    public void AMufflerTakesItsChipsMinusesAfterTheAmplifierAndLeavesThePluses()
    {
        var w = Out();
        var adrenaline = Seat(w, Give(w, C.Adrenaline, 2), 0, 300);
        w.Do(new SetCores(Branch.Satiety, 2)).Run();
        var muffler = Give(w, C.Muffler);
        var amp = Give(w, C.Amplifier, 4);
        w.Do(new Plant(muffler.Id, 60, 300)).Do(new Plant(amp.Id, -60, 300)).Run();
        var working = w.M.Chips.WorkingOf(0, Calm).Single(x => x.Chip == adrenaline.Id);
        Assert.Equal([new Effect(ChipStat.Run, 24), new Effect(ChipStat.Air, 0)], working.Now);
        Assert.True(working.Amplified && working.Muffled);
        Assert.Equal(C.MufflerHunger + C.AmplifierHunger + 4 * C.AmplifierHungerPerTier, w.M.Chips.TotalsOf(0, Calm).Hunger);
    }

    [Theory]
    [InlineData(When.Always, false, false, false, false, true)]
    [InlineData(When.Running, false, false, false, false, false)]
    [InlineData(When.Running, true, false, false, false, true)]
    [InlineData(When.Vacuum, false, false, false, false, false)]
    [InlineData(When.Vacuum, false, true, false, false, true)]
    [InlineData(When.Planet, false, true, false, false, false)]
    [InlineData(When.Planet, false, false, true, false, true)]
    [InlineData(When.LowAir, true, true, true, false, false)]
    [InlineData(When.LowAir, false, false, false, true, true)]
    public void ALivingChipActsOnlyWhileItsConditionHolds(When when, bool running, bool vacuum, bool planet, bool lowAir, bool acts)
    {
        var w = Out();
        Seat(w, Give(w, C.Tank), -300, 0);
        w.Do(new SetCores(Branch.Air, 2)).Run();
        var amp = Give(w, C.Amplifier, when: when);
        w.Do(new Plant(amp.Id, -300, 60)).Run();
        Assert.Equal(acts, w.M.Chips.Acts(0, amp.Id, new Situation(running, vacuum, planet, lowAir, Hungry: false)));
    }

    [Fact]
    public void ALivingChipSleepsWhileTheHeroIsHungryOrItsGripIsDark()
    {
        var w = Out();
        var tank = Seat(w, Give(w, C.Tank), -300, 0);
        var amp = Give(w, C.Amplifier);
        w.Do(new Plant(amp.Id, -300, 60)).Run();
        Assert.False(tank.Fed);
        Assert.False(w.M.Chips.Acts(0, amp.Id, Calm));
        w.Do(new SetCores(Branch.Air, 2)).Run();
        Assert.True(w.M.Chips.Acts(0, amp.Id, Calm));
        Assert.False(w.M.Chips.Acts(0, amp.Id, Calm with { Hungry = true }));
        HeroOf(w).Satiety = 0;
        Assert.True(w.M.Crew.SituationOf(0).Hungry);
        Assert.Equal(0, w.M.Crew.ChipsOf(0).Hunger);
    }

    [Fact]
    public void CrewReadsTheHerosSituation()
    {
        var w = Out();
        Assert.Equal(new Situation(false, true, false, false, false), w.M.Crew.SituationOf(0));
        w.Do(new Exert(true)).Run();
        HeroOf(w).Air = C.LowAir - 1;
        Assert.Equal(new Situation(true, true, false, true, false), w.M.Crew.SituationOf(0));
        Assert.Equal(default, w.M.Crew.SituationOf(5));
    }

    // Effects in the body.

    [Fact]
    public void AirChipsGrowTheirOwnPartPastTheLungsAndMinusesNeverTakeItBelowTheFloor()
    {
        var w = Out();
        var tank = Seat(w, Give(w, C.Tank, effects: [new(ChipStat.Air, 40)]), -300, 0);
        w.Do(new SetCores(Branch.Air, 2)).Run();
        Assert.Equal([(AirPart.Lungs, Content.Crew.Lungs), (AirPart.Chips, 30)], w.M.Crew.PartsOf(0).Select(p => (p.Key, p.Size)));
        w.Do(new Remove(tank.Id)).Run();
        var drain = Seat(w, Give(w, C.Nerve, effects: [new(ChipStat.Air, -500)]), 300, 0);
        w.Do(new SetCores(Branch.Air, 1)).Do(new SetCores(Branch.Charge, 2)).Run();
        Assert.True(drain.Fed);
        Assert.Equal(C.AirFloor, w.M.Crew.CapacityOf(0));
        w.Run(2);
        Assert.True(HeroOf(w).Air <= C.AirFloor);
    }

    [Fact]
    public void RunNeverDropsBelowTheFloor()
    {
        var w = Out();
        Seat(w, Give(w, C.Tank, effects: [new(ChipStat.Run, -500)]), -300, 0);
        w.Do(new SetCores(Branch.Air, 2)).Run();
        Assert.Equal(C.RunFloor, w.M.Crew.RunOf(0));
    }

    [Fact]
    public void HungerFromChipsShortensTheDrainRoundedDownNeverBelowTheShortest()
    {
        var w = Out();
        var metabolism = Seat(w, Give(w, C.Metabolism, effects: [new(ChipStat.Hunger, 50)]), 0, 300);
        w.Do(new SetCores(Branch.Satiety, 2)).Run();
        HeroOf(w).Surplus = 0;
        int satiety = HeroOf(w).Satiety;
        // 24 × 100 / 150 = 16 ticks a kcal.
        w.Run(16 * 10);
        Assert.InRange(satiety - HeroOf(w).Satiety, 10, 11);
        w.Do(new Remove(metabolism.Id)).Run();
        Seat(w, Give(w, C.Metabolism, effects: [new(ChipStat.Hunger, 10_000)]), 0, 300);
        satiety = HeroOf(w).Satiety;
        w.Run(Diet.ShortestDrain * 10);
        Assert.InRange(satiety - HeroOf(w).Satiety, 10, 11);
    }

    [Fact]
    public void AHelmetChangeLeavesTheAirAlone()
    {
        var w = Out().GiveItems(0, (Content.Helmet.Heated, 1));
        int air = HeroOf(w).Air;
        int head = Content.Inventory.Slots + Content.Inventory.Equipment.ToList().IndexOf(Content.Helmet.Slot);
        int bag = w.M.Items.Inventory(0).ToList().FindIndex(s => s?.Item == Content.Helmet.Heated);
        w.Do(new Move(new Items.Place(bag), new Target(head), 1)).Run();
        Assert.Equal(Content.Helmet.Heated, w.M.Items.WornIn(0, Content.Helmet.Slot));
        Assert.Equal((Scenario.Full, air), (w.M.Crew.CapacityOf(0), HeroOf(w).Air));
    }

    // Dark organs.

    [Fact]
    public void DarkLungsRunTheLastBreathEvenByThePodAndACoreBackInTimeSavesTheHero()
    {
        var w = new Scenario(PodRoom);
        w.Do(new EnterCell(w.M.Crew.Spawn)).Run();
        Assert.True(w.M.Crew.ByPod(HeroOf(w).At));
        w.Do(new SetCores(Branch.Air, 0)).Run(2);
        Assert.Equal((0, 0), (HeroOf(w).Air, w.M.Crew.CapacityOf(0)));
        Assert.InRange(HeroOf(w).Gasp, 1, Content.Crew.LastBreath);
        w.Do(new Refill()).Run();
        Assert.Equal(["crew.noLungs"], Reasons(w));
        w.Do(new SetCores(Branch.Air, 1)).Run();
        Breaths(w, 3);
        Assert.Equal((0, 0), (HeroOf(w).Gasp, HeroOf(w).Out));
        Assert.True(HeroOf(w).Air > 0);
    }

    [Fact]
    public void DarkLungsPassTheHeroOutInAnAiredRoomAndTheBoardOutlivesTheDeath()
    {
        var w = new Scenario(HandPiped.Chained(Room), doubled: true).Do(new SetCreative(true));
        w.Pipe(18 * 2 + 2, 18 * 4 + 5).Run();
        w.Do(new LoadCanister(w.M.Grid.Machines.First(m => m.Kind == "tank").Id)).Do(new SetCreative(false)).Run();
        int room = w.M.Rooms.RoomAt(18 * 4 + 8)!.Value;
        for (int i = 0; i < 1000 && w.M.Atmosphere.StatusOf(room) != RoomStatus.Aired; i++) w.Run();
        w.Do(new EnterCell(w.M.Crew.Spawn)).Run();
        Assert.True(w.M.Atmosphere.AiredAt(w.M.Grid.CellOf(HeroOf(w).At)!.Value));
        w.Do(new Remove(1)).Run();
        w.Run(Content.Crew.LastBreath + 2);
        Assert.True(HeroOf(w).Out > 0);
        Assert.Contains(BoardOf(w).Storage, c => c.Id == 1);
        w.Run(Content.Crew.PassOut + 1);
        Assert.Equal(0, HeroOf(w).Out);
        Assert.Contains(BoardOf(w).Storage, c => c.Id == 1);
    }

    [Fact]
    public void CreativeModeKeepsAirAndSatietyFullWhateverIsDark()
    {
        var w = Out().Do(new SetCreative(true)).Do(new SetCores(Branch.Air, 0)).Do(new SetCores(Branch.Satiety, 0)).Run(40);
        Assert.Equal((Scenario.Full, Scenario.Full, 0), (HeroOf(w).Air, w.M.Crew.CapacityOf(0), HeroOf(w).Gasp));
        Assert.Equal(Diet.Capacity, HeroOf(w).Satiety);
    }

    [Fact]
    public void ADarkStomachRefusesFoodAndTheBarKeepsDraining()
    {
        var w = Out().GiveItems(0, (Foods.Ration, 1));
        HeroOf(w).Surplus = 0;
        w.Do(new SetCores(Branch.Satiety, 0)).Run();
        int satiety = HeroOf(w).Satiety;
        w.Do(new Eat(Foods.Ration)).Run(Diet.DrainEvery * 3);
        Assert.Equal(["crew.noStomach"], Reasons(w));
        Assert.Equal(satiety - 3, HeroOf(w).Satiety);
    }

    [Fact]
    public void ADarkBatteryPaysNothingAsFlatBatteries()
    {
        var w = Out();
        w.Put(Content.Inventory.Slots + Content.Inventory.Equipment.ToList().IndexOf(Charge.Belt), new Stack("battery", 1, Charge.Battery));
        Assert.True(w.M.Items.CanDrain(0, 1000));
        w.Do(new SetCores(Branch.Charge, 0)).Run();
        Assert.False(w.M.Items.CanDrain(0, 1000));
        Assert.False(w.M.Items.Drain(0, 1000));
        Assert.Equal(Charge.Battery, w.M.Items.Inventory(0).First(s => s?.Item == "battery")!.Charge);
    }

    // The regen chip, once the regen suit.

    [Fact]
    public void ARegenChipGivesABreathBackForChargeAndKeepsAHeroWithNoAirAlive()
    {
        var w = Out();
        int belt = Content.Inventory.Slots + Content.Inventory.Equipment.ToList().IndexOf(Charge.Belt);
        w.Put(belt, new Stack("battery", 1, Charge.Battery));
        var regen = Seat(w, Give(w, C.Regen, effects: [new(ChipStat.Regen, 1)]), 300, 0);
        w.Do(new SetCores(Branch.Charge, 2)).Run();
        Assert.True(regen.Fed);
        HeroOf(w).Air = 0;
        Breaths(w, Content.Crew.LastBreath / Content.Crew.BreathEvery + 2);
        Assert.Equal((0, 0), (HeroOf(w).Gasp, HeroOf(w).Out));
        int paid = Charge.Battery - w.M.Items.Inventory(0)[belt]!.Charge;
        Assert.True(paid > 0 && paid % (C.RegenCost * Charge.Scale) == 0);
        // Out of cores, the last breath starts.
        w.Do(new SetCores(Branch.Charge, 1)).Run();
        Breaths(w, 1);
        Assert.InRange(HeroOf(w).Gasp, 1, Content.Crew.LastBreath);
    }

    [Fact]
    public void ABatteryGivesAHundredAndTwentyAirToARegenChip() => Assert.Equal(120, Charge.Battery / (C.RegenCost * Charge.Scale));

    // Drops.

    [Fact]
    public void ABrokenPieceDropsAChipIntoTheBreakersStorageByItsHitPoints()
    {
        int dropped = 0, best = 0;
        for (uint seed = 1; seed <= 60; seed++)
        {
            var w = new Scenario(PodRoom, seed);
            w.M.Chips.Drop(0, "engineBlock", 180, null);
            var board = BoardOf(w);
            dropped += board.Storage.Count;
            if (board.Storage.FirstOrDefault() is { } chip)
            {
                best = Math.Max(best, chip.Tier);
                Assert.Equal(C.FirstId, chip.Id);
                Assert.Equal(C.FirstId + 1, w.M.Chips.NextChip);
                Assert.Contains(chip.Family, C.PoolOf("engineBlock", null)!);
                Assert.All(chip.Effects, e => Assert.NotEqual(0, e.Amount));
            }
        }
        // 90% a piece, nineteen rolls of the tier.
        Assert.InRange(dropped, 45, 60);
        Assert.True(best >= 3);
    }

    [Fact]
    public void RockAndNobodyDropNothingAndDrawNothing()
    {
        var w = Out();
        string Rng() => JsonNode.Parse(w.World.Save())!["rng"]!.ToJsonString();
        string before = Rng();
        w.M.Chips.Drop(-1, "hullSection", 1000, SpaceLayers.Frost);
        w.M.Chips.Drop(0, "asteroid", 1000, SpaceLayers.Frost);
        w.M.Chips.Drop(0, "contrabandCrate", 1000, null);
        Assert.Equal(before, Rng());
        Assert.Empty(BoardOf(w).Storage);
    }

    [Fact]
    public void BreakingAPieceInPlayDropsForTheBreaker()
    {
        var hits = 0;
        for (uint seed = 1; seed <= 30 && hits == 0; seed++)
        {
            var w = new Scenario(PodRoom, seed).Run(Content.Debris.Every);
            if (w.M.Debris.Pieces.Count == 0) continue;
            var piece = w.M.Debris.Pieces[0];
            piece.Item = "engineBlock";
            w.Do(new EnterCell(Beyond)).Run();
            Assert.True(w.M.Debris.Hit(0, piece.Id, 100_000));
            hits += BoardOf(w).Storage.Count;
            // The stream flows past the ship in home: air chips only.
            Assert.All(BoardOf(w).Storage, c => Assert.Equal(Branch.Air, C.Of(c.Family).Branch));
        }
        Assert.True(hits > 0);
    }

    /// <summary>The families <paramref name=count/> engine blocks broken in <paramref name=layer/> drop, one world a seed.</summary>
    private static List<string> DroppedIn(string? layer, int count)
    {
        var families = new List<string>();
        for (uint seed = 1; seed <= count; seed++)
        {
            var w = new Scenario(PodRoom, seed);
            w.M.Chips.Drop(0, "engineBlock", 180, layer);
            families.AddRange(BoardOf(w).Storage.Select(c => c.Family));
        }
        return families;
    }

    [Fact]
    public void HomeDropsAirChipsOnlyNoChargeNoBiohack()
    {
        var families = DroppedIn(SpaceLayers.Home, 60);
        Assert.NotEmpty(families);
        Assert.All(families, f => Assert.Equal(Branch.Air, C.Of(f).Branch));
        Assert.All(C.PoolOf("engineBlock", SpaceLayers.Home)!, f => Assert.Equal(Branch.Air, C.Of(f).Branch));
    }

    [Theory]
    [InlineData(SpaceLayers.Rime)]
    [InlineData(SpaceLayers.Frost)]
    public void TheLayersAboveDropChargeAndBiohackToo(string layer)
    {
        var branches = DroppedIn(layer, 60).Select(f => C.Of(f).Branch).Distinct().ToList();
        Assert.Contains(Branch.Air, branches);
        Assert.Contains(Branch.Charge, branches);
        Assert.Contains(Branch.Satiety, branches);
    }

    [Fact]
    public void AHigherLayerRollsTheTierMoreTimes()
    {
        Assert.Equal((0, 1, 2, 0), (C.RollsIn(SpaceLayers.Home), C.RollsIn(SpaceLayers.Rime), C.RollsIn(SpaceLayers.Frost), C.RollsIn(null)));
        // The same seed draws the same first rolls, so the extra ones never make a tier worse; some make it better.
        int better = 0;
        for (uint seed = 1; seed <= 60; seed++)
        {
            int TierIn(string layer)
            {
                var w = new Scenario(PodRoom, seed);
                w.M.Chips.Drop(0, "hullSection", 15, layer);
                return BoardOf(w).Storage.SingleOrDefault()?.Tier ?? 0;
            }
            var (home, frost) = (TierIn(SpaceLayers.Home), TierIn(SpaceLayers.Frost));
            Assert.Equal(home > 0, frost > 0);
            Assert.True(frost >= home);
            if (frost > home) better++;
        }
        Assert.True(better > 0);
    }

    [Fact]
    public void TheNextChipIdAndTheBoardSurviveASave()
    {
        var w = Out();
        var tank = Seat(w, Give(w, C.Tank, 3), -300, 0);
        var amp = Give(w, C.Amplifier, 2, when: When.Vacuum);
        w.Do(new Plant(amp.Id, -300, 50)).Do(new SetCores(Branch.Air, 2)).Run();
        w.Reload();
        Assert.Equal(C.FirstId + 2, w.M.Chips.NextChip);
        var board = BoardOf(w);
        Assert.Equal([2, 1, 1], board.Cores);
        var seated = board.Seated.Single(c => c.Id == tank.Id);
        Assert.Equal((C.Tank, 3, -300, 0, true), (seated.Family, seated.Tier, seated.X, seated.Y, seated.Fed));
        Assert.Equal(tank.Effects, seated.Effects);
        var living = board.Living.Single();
        Assert.Equal((When.Vacuum, tank.Id), (living.When, living.Grip));
        Assert.Equal(C.FirstId + 2, Give(w, C.Tank).Id);
    }

    // Merging.

    /// <summary>Four chips of <paramref name="families"/> at <paramref name="tiers"/> merged on a world of <paramref name="seed"/>: the board after.</summary>
    private static (Scenario W, int[] Ids) Merged(uint seed, string[] families, int[] tiers)
    {
        var w = Out(seed);
        var ids = families.Select((family, i) => Give(w, family, tiers[i]).Id).ToArray();
        w.Do(new Merge(ids[0], ids[1], ids[2], ids[3])).Run();
        return (w, ids);
    }

    [Fact]
    public void FourStoredChipsMergeIntoOneNewChipAndAreGone()
    {
        var (w, ids) = Merged(1, [C.Tank, C.Tank, C.Alveoli, C.Tank], [1, 1, 1, 1]);
        Assert.Empty(w.Refusals);
        var made = Assert.Single(BoardOf(w).Storage);
        Assert.Equal(C.FirstId + 4, made.Id);
        Assert.Equal(C.FirstId + 5, w.M.Chips.NextChip);
        Assert.DoesNotContain(made.Id, ids);
        Assert.Contains(made.Family, C.MergePoolOf(Branch.Air, living: false));
        Assert.All(made.Effects, e => Assert.NotEqual(0, e.Amount));
    }

    [Theory]
    [InlineData(new[] { 2, 2, 3, 3 }, new[] { 2, 3 })]
    [InlineData(new[] { 1, 1, 1, 2 }, new[] { 1, 2 })]
    [InlineData(new[] { 2, 3, 3, 3 }, new[] { 3, 4 })]
    [InlineData(new[] { 1, 1, 2, 2 }, new[] { 1, 2 })]
    [InlineData(new[] { 4, 4, 4, 4 }, new[] { 4 })]
    public void TheTierIsTheAverageAHalfRoundingDownThenHalfTheTimeOneUpNeverPastTheLast(int[] tiers, int[] outcomes)
    {
        var seen = new SortedSet<int>();
        for (uint seed = 1; seed <= 40; seed++)
            seen.Add(Assert.Single(BoardOf(Merged(seed, [C.Tank, C.Tank, C.Tank, C.Tank], tiers).W).Storage).Tier);
        Assert.Equal(outcomes, seen);
    }

    [Fact]
    public void EachChipIsAQuarterOfTheChanceForItsBranch()
    {
        int charge = 0, runs = 400;
        for (uint seed = 1; seed <= runs; seed++)
        {
            var made = Assert.Single(BoardOf(Merged(seed, [C.Tank, C.Alveoli, C.Tank, C.Nerve], [1, 1, 1, 1]).W).Storage);
            if (made.Kind.Branch == Branch.Charge) charge++;
            else Assert.Equal(Branch.Air, made.Kind.Branch);
        }
        // A quarter of 400 is 100; three spreads either way.
        Assert.InRange(charge, 70, 130);
    }

    [Fact]
    public void LivingChipsMergeIntoALivingChipWithItsCondition()
    {
        var families = new SortedSet<string>();
        for (uint seed = 1; seed <= 20; seed++)
        {
            var (w, _) = Merged(seed, [C.Amplifier, C.Muffler, C.Amplifier, C.Amplifier], [1, 1, 1, 1]);
            Assert.Empty(w.Refusals);
            var made = Assert.Single(BoardOf(w).Storage);
            Assert.NotEqual(Living.None, made.Kind.Living);
            families.Add(made.Family);
        }
        Assert.Equal([C.Amplifier, C.Muffler], families);
    }

    [Fact]
    public void LivingAndSlotChipsOrAnOrganNeverMerge()
    {
        var w = Out();
        var tanks = Enumerable.Range(0, 3).Select(_ => Give(w, C.Tank).Id).ToArray();
        var amp = Give(w, C.Amplifier);
        w.Do(new Merge(tanks[0], tanks[1], tanks[2], amp.Id)).Run();
        w.Do(new Remove(1)).Run();
        w.Do(new Merge(tanks[0], tanks[1], tanks[2], 1)).Run();
        Assert.Equal(["chips.cannotMerge", "chips.cannotMerge"], Reasons(w));
        Assert.Equal(5, BoardOf(w).Storage.Count);
    }

    [Fact]
    public void AMergeOfAChipTwiceASeatedOneOrOneGoneIsRefused()
    {
        var w = Out();
        var ids = Enumerable.Range(0, 4).Select(_ => Give(w, C.Tank).Id).ToArray();
        Seat(w, ChipOf(w, ids[3]), -300, 0);
        w.Do(new Merge(ids[0], ids[0], ids[1], ids[2]))
            .Do(new Merge(ids[0], ids[1], ids[2], ids[3]))
            .Do(new Merge(ids[0], ids[1], ids[2], 99))
            .Run();
        Assert.Equal(["chips.gone", "chips.gone", "chips.gone"], Reasons(w));
        Assert.Equal(3, BoardOf(w).Storage.Count);
        Assert.Equal(C.FirstId + 4, w.M.Chips.NextChip);
    }

    // Invariants.

    private static readonly string[] Families = [C.Tank, C.Alveoli, C.Nerve, C.Regen, C.Adrenaline, C.Metabolism, C.Amplifier, C.Muffler, C.OneBreath];

    /// <summary>What must hold of a board after any edit; null when it does, else what broke.</summary>
    private static string? Broken(Scenario w)
    {
        var board = BoardOf(w);
        if (board.Cores.Any(n => n < 0) || board.Cores.Sum() > C.Cores - C.OverseerCores) return $"cores {string.Join(",", board.Cores)}";
        for (int b = 0; b < board.Cores.Count; b++)
        {
            var seated = board.Seated.Where(s => s.Kind.Branch == (Branch)b).ToList();
            if (seated.Count(s => s.Fed) != Math.Min(board.Cores[b], seated.Count)) return $"branch {b} feeds {seated.Count(s => s.Fed)} of {seated.Count} on {board.Cores[b]}";
        }
        foreach (var s in board.Seated)
            if (s.Fed && s.Host is int h && !board.Seated.Single(x => x.Id == h).Fed) return $"chip {s.Id} fed, its host {h} dark";
        if (KeystonesTests.SocketBroken(board) is string socket) return socket;
        var ids = board.Seated.Concat(board.Storage).Concat(board.Living).Concat(board.Keystone is { } key ? [key] : []).Select(c => c.Id).ToList();
        if (ids.Distinct().Count() != ids.Count || ids.Any(id => id < 1 || id >= w.M.Chips.NextChip)) return $"ids {string.Join(",", ids)}";
        long reach = (long)C.Reach * C.Reach;
        foreach (var l in board.Living)
        {
            long D(Chip s) => (long)(s.X - l.X) * (s.X - l.X) + (long)(s.Y - l.Y) * (s.Y - l.Y);
            var nearest = board.Seated.Where(s => D(s) <= reach).OrderBy(D).ThenBy(s => s.Id).FirstOrDefault();
            if (l.Grip != nearest?.Id) return $"living {l.Id} grips {l.Grip}, not {nearest?.Id}";
        }
        return null;
    }

    private static int Count(Scenario w) => BoardOf(w).Seated.Count + BoardOf(w).Storage.Count + BoardOf(w).Living.Count + (BoardOf(w).Keystone == null ? 0 : 1);

    [Property(MaxTest = 80)]
    public Property AnyEditsKeepTheBoardWhole()
    {
        var steps = from n in Gen.Choose(1, 60) from s in Gen.Choose(0, int.MaxValue).ArrayOf(n) select s;
        return Prop.ForAll(steps.ToArbitrary(), all =>
        {
            var w = Out();
            foreach (int step in all)
            {
                var rng = new Rng(new RngState { S = (uint)step + 1 });
                if (step % 3 == 0)
                    Give(w, Families[(int)rng.Below((ulong)Families.Length)], 1 + (int)rng.Below(4), (int)rng.Below(3), (When)rng.Below(5));
                else
                {
                    int before = Count(w), next = w.M.Chips.NextChip;
                    var command = w.M.Chips.Fuzz(rng, 0)!;
                    w.Do(command).Run();
                    if (command is Merge && w.M.Chips.NextChip > next && Count(w) != before - 3) return false.Label($"a merge left {Count(w)} of {before}");
                }
                if (Broken(w) is string why) return false.Label($"after {step}: {why}");
            }
            return true.ToProperty();
        });
    }

    // World-wide.

    [Fact]
    public void ACommandFromAnotherSurfaceAndOneSentBeforeALandingReachTheBoard()
    {
        var w = new Scenario(PodRoom) { Bare = true };
        w.Do(new EnterCell(w.M.Crew.Spawn)).Do(new OpenSurface(Surfaces.TestStrip.Id)).Run();
        // Sent from the ship, landing on the strip the same tick: it reads no cells, so it stands.
        w.Do(new Transfer(1)).Do(new SetCores(Branch.Air, 2) { Surface = 0 }).Run();
        Assert.Equal(1, w.World.SurfaceOf(0));
        Assert.Empty(w.Refusals);
        Assert.Equal([2, 1, 1], BoardOf(w).Cores);
        // From the strip itself.
        w.Do(new SetCores(Branch.Air, 1) { Surface = 1 }).Run();
        Assert.Equal([1, 1, 1], BoardOf(w).Cores);
        Assert.Same(w.M.Chips, w.On(1).Chips);
        Assert.Equal(w.M.Chips.BoardOf(0).Cores, w.On(1).Crew.ChipsOf(0).Lungs ? [1, 1, 1] : []);
    }
}
