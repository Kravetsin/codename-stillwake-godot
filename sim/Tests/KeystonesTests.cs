using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Content;
using Stillwake.Sim.Atmosphere;
using Stillwake.Sim.Chips;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Items;
using Stillwake.Sim.Sky;
using Xunit;
using C = Stillwake.Content.Chips;
using Hero = Stillwake.Sim.Crew.Hero;

namespace Stillwake.Sim.Tests;

/// <summary>The keystone socket and One breath (docs/plans/keystones.md): the socket's command, the drop in frost, the rule in Crew.</summary>
public class KeystonesTests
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

    /// <summary>Right of the pod past its air's reach: vacuum, and no pod.</summary>
    private static readonly int Beyond = 6 * 22 + 14;

    private static Hero HeroOf(Scenario w, int id = 0) => w.M.Crew.HeroOf(id)!;
    private static Board BoardOf(Scenario w, int peer = 0) => w.M.Chips.BoardOf(peer);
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

    /// <summary>A One breath keystone into peer <paramref name="peer"/>'s storage, as a drop would put it.</summary>
    private static Chip Key(Scenario w, int peer = 0) => w.M.Chips.Give(peer, new Chip { Family = C.OneBreath });

    /// <summary>A slot chip of <paramref name="family"/> at tier 1 into peer 0's storage, its rolls at their tier's number.</summary>
    private static Chip Give(Scenario w, string family) =>
        w.M.Chips.Give(0, NewChip(family));

    private static Chip NewChip(string family)
    {
        var chip = new Chip { Family = family, Tier = 1 };
        chip.EffectsList.AddRange(C.Of(family).Rolls.Select(r => new Effect(r.Stat, r.PerTier)));
        return chip;
    }

    /// <summary>One breath seated on hero 0, the command run.</summary>
    private static Scenario Seated(Scenario w)
    {
        w.Do(new SetKeystone(Key(w).Id)).Run();
        Assert.Equal(C.OneBreath, w.M.Chips.KeystoneOf(0));
        return w;
    }

    // The socket.

    [Fact]
    public void AKeystoneIsSeatedFromStorageAndTakenBackToIt()
    {
        var w = Out();
        var key = Key(w);
        Assert.Null(w.M.Chips.KeystoneOf(0));
        w.Do(new SetKeystone(key.Id)).Run();
        Assert.Empty(w.Refusals);
        Assert.Same(key, BoardOf(w).Keystone);
        Assert.Empty(BoardOf(w).Storage);
        Assert.Equal(C.OneBreath, w.M.Chips.KeystoneOf(0));
        // Nothing of the branches moves: a keystone takes no core and is never seated on a branch.
        Assert.Equal([1, 1, 1], BoardOf(w).Cores);
        Assert.DoesNotContain(BoardOf(w).Seated, c => c.Kind.Keystone);
        w.Do(new SetKeystone(null)).Run();
        Assert.Empty(w.Refusals);
        Assert.Null(BoardOf(w).Keystone);
        Assert.Null(w.M.Chips.KeystoneOf(0));
        Assert.Equal([key.Id], BoardOf(w).Storage.Select(c => c.Id));
    }

    [Fact]
    public void ASecondKeystoneOnAFullSocketIsRefusedAndTheFirstStays()
    {
        var w = Out();
        var first = Key(w);
        var second = Key(w);
        w.Do(new SetKeystone(first.Id)).Run().Do(new SetKeystone(second.Id)).Run();
        Assert.Equal(["chips.gone"], Reasons(w));
        Assert.Same(first, BoardOf(w).Keystone);
        Assert.Equal([second.Id], BoardOf(w).Storage.Select(c => c.Id));
    }

    [Fact]
    public void AnEmptySocketCannotBeEmptied()
    {
        var w = Out().Do(new SetKeystone(null)).Run();
        Assert.Equal(["chips.gone"], Reasons(w));
    }

    [Fact]
    public void ASlotChipALivingChipOrOneNotInStorageIsNoKeystone()
    {
        var w = Out();
        var tank = Give(w, C.Tank);
        var amp = Give(w, C.Amplifier);
        w.Do(new SetKeystone(tank.Id)).Do(new SetKeystone(amp.Id)).Do(new SetKeystone(99)).Do(new SetKeystone(1)).Run();
        Assert.Equal(["chips.gone", "chips.gone", "chips.gone", "chips.gone"], Reasons(w));
        Assert.Null(BoardOf(w).Keystone);
    }

    [Fact]
    public void AKeystoneIsNeverInstalledOnABranchNorPlanted()
    {
        var w = Out();
        var key = Key(w);
        w.Do(new Install(key.Id, null, -300, 0)).Do(new Plant(key.Id, -300, 50)).Run();
        Assert.Equal(["chips.gone", "chips.gone"], Reasons(w));
        Assert.Equal([key.Id], BoardOf(w).Storage.Select(c => c.Id));
    }

    [Fact]
    public void KeystonesNeverMerge()
    {
        var w = Out();
        var ids = new[] { Key(w).Id, Give(w, C.Tank).Id, Give(w, C.Tank).Id, Give(w, C.Tank).Id };
        w.Do(new Merge(ids[0], ids[1], ids[2], ids[3])).Run();
        var keys = new[] { Key(w).Id, Key(w).Id, Key(w).Id };
        w.Do(new Merge(ids[0], keys[0], keys[1], keys[2])).Run();
        Assert.Equal(["chips.cannotMerge", "chips.cannotMerge"], Reasons(w));
        Assert.Equal(7, BoardOf(w).Storage.Count);
    }

    [Fact]
    public void TheSocketSurvivesASaveAndAnEmptyOneWritesNothing()
    {
        var w = Out();
        var key = Key(w);
        Assert.DoesNotContain("\"keystone\":{", w.World.Save());
        w.Do(new SetKeystone(key.Id)).Run();
        Assert.Contains("\"keystone\":{", w.World.Save());
        w.Reload();
        Assert.Equal((key.Id, C.OneBreath), (BoardOf(w).Keystone!.Id, w.M.Chips.KeystoneOf(0)));
        Assert.Equal(C.FirstId + 1, w.M.Chips.NextChip);
        Breaths(w, 3);
        Assert.Equal(1, HeroOf(w).Air);
    }

    // One breath.

    [Fact]
    public void OneBreathHoldsAirAtOneWhateverTheAirChipsAndIgnoresTheLungs()
    {
        var w = Out();
        var tank = Give(w, C.Tank);
        w.Do(new Install(tank.Id, null, -300, 0)).Do(new SetCores(Branch.Air, 2)).Run();
        Assert.True(tank.Fed);
        Assert.True(w.M.Crew.CapacityOf(0) > Scenario.Full);
        Seated(w);
        Assert.Equal((Keystones.OneBreathAir, 1), (w.M.Crew.CapacityOf(0), HeroOf(w).Air));
        Assert.Equal([(AirPart.Lungs, 1)], w.M.Crew.PartsOf(0).Select(p => (p.Key, p.Size)));
        // Dark lungs: still one unit, no last breath.
        w.Do(new SetCores(Branch.Air, 0)).Run();
        Breaths(w, Content.Crew.LastBreath / Content.Crew.BreathEvery + 2);
        Assert.Equal((1, 1, 0, 0), (w.M.Crew.CapacityOf(0), HeroOf(w).Air, HeroOf(w).Gasp, HeroOf(w).Out));
    }

    [Fact]
    public void AirStaysOneRunningThrustingAndHungryInVacuumForAMinute()
    {
        var w = new Scenario(PodRoom).Wear(0, Content.Jetpack.Item);
        w.Do(new EnterCell(Beyond)).Run();
        Seated(w);
        HeroOf(w).Satiety = 0;
        HeroOf(w).Surplus = 0;
        w.Do(new Exert(true)).Do(new Thrust(true)).Run();
        Assert.True(HeroOf(w).Thrusting && HeroOf(w).Exerting);
        Assert.True(w.M.Crew.Hungry(0));
        for (int t = 0; t < 60 * World.TicksPerSecond; t++)
        {
            w.Run();
            Assert.Equal((1, 0, 0), (HeroOf(w).Air, HeroOf(w).Gasp, HeroOf(w).Out));
        }
    }

    [Fact]
    public void TheLowAirConditionNeverHoldsUnderOneBreath()
    {
        var w = Seated(Out());
        Assert.True(w.M.Crew.SituationOf(0).Vacuum);
        Assert.False(w.M.Crew.SituationOf(0).LowAir);
        w.Do(new SetKeystone(null)).Run();
        Assert.True(w.M.Crew.SituationOf(0).LowAir);
    }

    [Fact]
    public void ACanisterIsRefusedTheAirIsFull()
    {
        var w = Seated(Out()).GiveItems(0, (Content.Crew.Canister, 1));
        w.Do(new SetCores(Branch.Air, 0)).Run().Do(new Refill()).Run();
        Assert.Equal(["crew.suitFull"], Reasons(w));
        Assert.Equal(1, w.M.Items.Inventory(0).Sum(s => s?.Item == Content.Crew.Canister ? s.Count : 0));
    }

    [Fact]
    public void AOneUnitShockPassesTheHeroOutOnThatTickWithNoLastBreath()
    {
        var w = Seated(Out());
        int hurts = HeroOf(w).Hurts;
        w.M.Crew.Shock(0, 1, Harm.Shock);
        Assert.Equal((0, 0, Content.Crew.PassOut), (HeroOf(w).Air, HeroOf(w).Gasp, HeroOf(w).Out));
        Assert.Equal((hurts + 1, Harm.Shock), (HeroOf(w).Hurts, HeroOf(w).Hurt));
    }

    [Fact]
    public void ACreaturesBlowKills()
    {
        var w = Seated(Out());
        w.M.Crew.Blow(0, 1, Harm.Blow);
        Assert.Equal((Content.Crew.PassOut, Harm.Blow), (HeroOf(w).Out, HeroOf(w).Hurt));
    }

    [Fact]
    public void ACapeSparingABlowWholeLeavesTheHeroAliveAndUnhurt()
    {
        var w = Seated(Out().Wear(0, Content.Cape.Item));
        int hurts = HeroOf(w).Hurts;
        // The fifth a blow is spared, carried, makes a whole unit this time.
        HeroOf(w).Spared = 1000 - Content.Cape.Guard;
        w.M.Crew.Blow(0, 1, Harm.Blow);
        Assert.Equal((0, hurts, 1), (HeroOf(w).Out, HeroOf(w).Hurts, HeroOf(w).Air));
        // The next lands.
        w.M.Crew.Blow(0, 1, Harm.Blow);
        Assert.Equal(Content.Crew.PassOut, HeroOf(w).Out);
    }

    [Fact]
    public void CreativeModeTakesNoHurtAndHoldsTheOneUnit()
    {
        var w = Seated(Out()).Do(new SetCreative(true)).Run();
        w.M.Crew.Shock(0, 5, Harm.Shock);
        Breaths(w, 2);
        Assert.Equal((0, 1, 1), (HeroOf(w).Out, HeroOf(w).Air, w.M.Crew.CapacityOf(0)));
    }

    [Fact]
    public void ARegenChipDrawsNoCharge()
    {
        var w = Out();
        int belt = Content.Inventory.Slots + Content.Inventory.Equipment.ToList().IndexOf(Charge.Belt);
        w.Put(belt, new Stack("battery", 1, Charge.Battery));
        var regen = Give(w, C.Regen);
        w.Do(new Install(regen.Id, null, 300, 0)).Do(new SetCores(Branch.Charge, 2)).Run();
        Assert.True(regen.Fed);
        Seated(w);
        Breaths(w, 10);
        Assert.Equal(Charge.Battery, w.M.Items.Inventory(0)[belt]!.Charge);
    }

    [Fact]
    public void SeatedDuringALastBreathItEndsAndTakenOutTheHeroKeepsOneUnit()
    {
        var w = Out();
        HeroOf(w).Air = 0;
        Breaths(w, 1);
        Assert.InRange(HeroOf(w).Gasp, 1, Content.Crew.LastBreath);
        Seated(w);
        Assert.Equal((1, 0), (HeroOf(w).Air, HeroOf(w).Gasp));
        // Taken out off the breath's beat: the one unit kept in the lungs, the chips' part empty.
        while (w.Crew().Clock % Content.Crew.BreathEvery != 0) w.Run();
        w.Do(new SetKeystone(null)).Run();
        Assert.Equal((1, 0, Scenario.Full), (HeroOf(w).Air, HeroOf(w).Gasp, w.M.Crew.CapacityOf(0)));
    }

    [Fact]
    public void DeathKeepsTheSocketAndThePrintBreathesByIt()
    {
        var w = Seated(Out());
        w.M.Crew.Shock(0, 1, Harm.Shock);
        w.Run(Content.Crew.PassOut + 1);
        Assert.Equal((0, 1), (HeroOf(w).Out, HeroOf(w).Air));
        Assert.Equal(C.OneBreath, w.M.Chips.KeystoneOf(0));
    }

    /// <summary>The tank's oxygen after a minute in an aired room: with no hero, a hero running in it, One breath seated or not.</summary>
    private static int OxygenAfterAMinute(bool hero, bool oneBreath)
    {
        var w = new Scenario(HandPiped.Chained("""
            #########
            #V..S...#
            #TT.....#
            #TT.....#
            #########
            """), doubled: true).Do(new SetCreative(true));
        w.Pipe(18 * 2 + 2, 18 * 4 + 5).Run();
        int tank = w.M.Grid.Machines.First(m => m.Kind == "tank").Id;
        w.Do(new LoadCanister(tank)).Do(new SetCreative(false)).Run();
        int room = w.M.Rooms.RoomAt(18 * 4 + 8)!.Value;
        for (int i = 0; i < 1000 && w.M.Atmosphere.StatusOf(room) != RoomStatus.Aired; i++) w.Run();
        if (oneBreath) Seated(w);
        if (hero) w.Do(new EnterCell(w.M.Crew.Spawn)).Do(new Exert(true)).Run().Fed();
        w.Run(60 * World.TicksPerSecond);
        if (hero) Assert.Equal(oneBreath ? 1 : Scenario.Full, HeroOf(w).Air);
        return w.M.Atmosphere.OxygenIn(tank);
    }

    [Fact]
    public void TheRoomsAirIsUntouched()
    {
        Assert.Equal(OxygenAfterAMinute(hero: false, oneBreath: false), OxygenAfterAMinute(hero: true, oneBreath: true));
        Assert.True(OxygenAfterAMinute(hero: true, oneBreath: false) < OxygenAfterAMinute(hero: false, oneBreath: false));
    }

    [Fact]
    public void LavaKills()
    {
        var map = Layout.Parse("""
            S......
            .......
            .......
            .......
            #######
            #######
            """).WithMaterials("""
            .......
            .......
            .......
            .......
            tllllll
            bbbbbbb
            """);
        var w = Seated(new Scenario(map, doubled: true));
        // Standing on the lava at column 4 (LavaTests' OnLava): the first breath there passes the hero out.
        w.Do(new EnterCell(2 * 2 * 14 + 2 * 4)).Run();
        for (int t = 0; t < Content.Crew.BreathEvery && HeroOf(w).Out == 0; t++)
        {
            Assert.Equal(1, HeroOf(w).Air);
            w.Run();
        }
        Assert.Equal((Content.Crew.PassOut, 0, Harm.Burn), (HeroOf(w).Out, HeroOf(w).Gasp, HeroOf(w).Hurt));
    }

    [Fact]
    public void AStormsGritGrindsNothingAndItsPaceStays()
    {
        var w = new Scenario("""
            ............
            .##########.
            .#..D..S..#.
            .##########.
            ............
            """);
        w.Do(new EnterCell(w.M.Crew.Spawn)).Do(new OpenSurface(Content.Surfaces.TestStrip.Id)).Run();
        w.Do(new Transfer(1)).Run();
        Seated(w);
        int width = 2 * Content.Surfaces.TestStrip.Rows[0].Length, open = 2 * 29 * width + 2 * 20 + width;
        w.Do(new EnterCell(open)).Do(new StretchNow(Content.Stretches.DustStorm.Id)).Run(Content.Stretches.DustStorm.Warning);
        var crew = w.On(1).Crew;
        Assert.True(crew.GritAt(w.SpotOf(open, 1)) > 0);
        Assert.True(crew.PaceAt(w.SpotOf(open, 1)) < 1000);
        w.Run(25 * Content.Crew.BreathEvery);
        Assert.Equal((1, 0, 0), (crew.HeroOf(0)!.Air, crew.HeroOf(0)!.Gasp, crew.HeroOf(0)!.Out));
    }

    // The drop.

    /// <summary>The world's random state, as its save holds it.</summary>
    private static uint RngOf(Scenario w) => JsonDocument.Parse(w.World.Save()).RootElement.GetProperty("rng").GetUInt32();

    /// <summary>How many draws took the world's Rng from <paramref name="before"/> to <paramref name="after"/>: mulberry32 steps by a constant.</summary>
    private static uint DrawsBetween(uint before, uint after)
    {
        const uint step = 0x6d2b79f5;
        uint inverse = step;
        // Newton's iteration for the inverse of an odd number modulo 2^32.
        for (int i = 0; i < 5; i++) inverse = unchecked(inverse * (2 - step * inverse));
        return unchecked((after - before) * inverse);
    }

    /// <summary>The draws a slot or living chip dropped by a piece of <paramref name="hp"/> takes in <paramref name="layer"/>, a keystone roll not counted.</summary>
    private static uint DrawsOf(Chip chip, int hp, string layer) =>
        (uint)(1 + 1 + hp / C.RollEveryHp + C.RollsIn(layer) + 1 + chip.Kind.Rolls.Count(r => !r.Fixed) + 1 + (chip.Kind.Living != Living.None ? 1 : 0));

    [Theory]
    [InlineData(SpaceLayers.Home)]
    [InlineData(SpaceLayers.Rime)]
    public void HomeAndRimeDropNoKeystoneAndDrawNothingMoreForOne(string layer)
    {
        var w = Out();
        for (int i = 0; i < 200; i++)
        {
            uint before = RngOf(w);
            w.M.Chips.Drop(0, "engineBlock", 200, layer);
            var chip = BoardOf(w).Storage[^1];
            Assert.False(chip.Kind.Keystone);
            Assert.Equal(DrawsOf(chip, 200, layer), DrawsBetween(before, RngOf(w)));
        }
    }

    [Fact]
    public void FrostDrawsOnceMoreAndDropsOneBreathOnceThenNeverAgain()
    {
        var w = Out();
        int keys = 0;
        for (int i = 0; i < 300; i++)
        {
            uint before = RngOf(w);
            int next = w.M.Chips.NextChip;
            w.M.Chips.Drop(0, "engineBlock", 200, SpaceLayers.Frost);
            var chip = BoardOf(w).Storage.Single(c => c.Id == next);
            if (chip.Kind.Keystone)
            {
                keys++;
                Assert.Equal((C.OneBreath, 0, 0), (chip.Family, chip.Tier, chip.Tips));
                Assert.Empty(chip.Effects);
                // The chance, the tiers, the keystone roll and its family.
                Assert.Equal((uint)(1 + 1 + 200 / C.RollEveryHp + C.RollsIn(SpaceLayers.Frost) + 1 + 1), DrawsBetween(before, RngOf(w)));
                // Seated, the socket counts as found too.
                w.Do(new SetKeystone(chip.Id)).Run();
            }
            else Assert.Equal(DrawsOf(chip, 200, SpaceLayers.Frost) + 1, DrawsBetween(before, RngOf(w)));
        }
        Assert.Equal(1, keys);
        Assert.Equal(C.OneBreath, w.M.Chips.KeystoneOf(0));
    }

    [Fact]
    public void AKeystoneDropsAboutOneTimeInTwentyInFrostIntoTheBreakersStorage()
    {
        int keys = 0, drops = 0;
        for (uint seed = 1; seed <= 400; seed++)
        {
            var w = new Scenario(PodRoom, seed);
            w.M.Chips.Drop(1, "engineBlock", 200, SpaceLayers.Frost);
            Assert.Empty(BoardOf(w, 0).Storage);
            var chip = Assert.Single(BoardOf(w, 1).Storage);
            Assert.Equal(C.FirstId, chip.Id);
            drops++;
            if (chip.Kind.Keystone) keys++;
        }
        // 50‰ of 400: 20 expected.
        Assert.InRange(keys, 8, 36);
        Assert.Equal(400, drops);
    }

    // The generic suites, with One breath in play: the fuzz alone never finds a keystone, which drops only in frost.

    /// <summary>A wreck world with One breath given to every peer the fuzz sends from, seated by peers 0, 2 and 4.</summary>
    private static World Keyed(uint seed, Registry m)
    {
        var world = World.Create(seed, Registry.Wreck, m.All);
        for (int peer = 0; peer < 5; peer++) m.Chips.Give(peer, new Chip { Family = C.OneBreath });
        world.Step([.. new[] { 0, 2, 4 }.Select(p => new SetKeystone(m.Chips.BoardOf(p).Storage.Single(c => c.Kind.Keystone).Id) { From = p })]);
        return world;
    }

    [Theory]
    [InlineData(3u)]
    [InlineData(42u)]
    public void WithOneBreathSeatedTwoWorldsStayAlikeAndASaveLoadsAndPlaysOnTheSame(uint seed)
    {
        var rng = new Rng(new RngState { S = seed });
        var (a, b) = (new Registry(), new Registry());
        var (first, second) = (Keyed(seed, a), Keyed(seed, b));
        int breathing = 0;
        for (int i = 0; i < 300; i++)
        {
            var commands = ModulesTests.RandomCommands(first, rng);
            first.Step(commands);
            second.Step(commands);
            Assert.True(first.Hash() == second.Hash(), $"tick {i}: two worlds differ");
            breathing += a.Crew.Heroes.Count(h => h.Out == 0 && a.Chips.KeystoneOf(h.Id) == C.OneBreath);
        }
        // One breath ran: heroes awake under it, tick after tick.
        Assert.True(breathing > 100, $"{breathing} hero-ticks under One breath");

        var c = new Registry();
        var loaded = World.Load(first.Save(), c.All);
        Assert.Equal(first.Save(), loaded.Save());
        for (int i = 0; i < 300; i++)
        {
            var commands = ModulesTests.RandomCommands(first, rng);
            first.Step(commands);
            loaded.Step(commands);
            Assert.True(first.Hash() == loaded.Hash(), $"tick {i} after the load: the loaded world differs");
        }
        Assert.Equal(first.Save(), loaded.Save());
    }

    // Invariants.

    /// <summary>What must hold of the socket; null when it does, else what broke.</summary>
    internal static string? SocketBroken(Board board)
    {
        if (board.Keystone is { } key && !key.Kind.Keystone) return $"socket holds {key.Family}";
        if (board.Seated.Concat(board.Living).FirstOrDefault(c => c.Kind.Keystone) is { } on) return $"keystone {on.Id} on the board";
        return null;
    }

    [Property(MaxTest = 40)]
    public Property WithOneBreathSeatedAnAwakeHerosAirIsExactlyOne()
    {
        var steps = from n in Gen.Choose(1, 40) from s in Gen.Choose(0, int.MaxValue).ArrayOf(n) select s;
        return Prop.ForAll(steps.ToArbitrary(), all =>
        {
            var w = new Scenario(PodRoom).Wear(0, Content.Jetpack.Item).GiveItems(0, (Content.Crew.Canister, 3));
            w.Do(new EnterCell(Beyond)).Run();
            Key(w);
            foreach (int step in all)
            {
                var rng = new Rng(new RngState { S = (uint)step + 1 });
                switch (step % 6)
                {
                    case 0: w.Do(new SetKeystone(BoardOf(w).Keystone == null ? BoardOf(w).Storage.FirstOrDefault(c => c.Kind.Keystone)?.Id : null)); break;
                    case 1: w.M.Crew.Shock(0, (int)rng.Below(4), Harm.Shock); break;
                    case 2: if (w.M.Crew.HeroOf(0) is { } h) h.Air = (int)rng.Below(3); break;
                    default: w.Do(w.M.Crew.Fuzz(rng, 0)!); break;
                }
                w.Run(1 + (int)rng.Below(30));
                if (SocketBroken(BoardOf(w)) is string why) return false.Label($"after {step}: {why}");
                if (w.M.Crew.HeroOf(0) is { Out: 0 } hero && w.M.Chips.KeystoneOf(0) == C.OneBreath && hero.Air != 1)
                    return false.Label($"after {step}: air {hero.Air}");
            }
            return true.ToProperty();
        });
    }
}
