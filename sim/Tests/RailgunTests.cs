using Stillwake.Sim.Creatures;
using Stillwake.Sim.Items;
using Xunit;
using Spec = Stillwake.Content;

namespace Stillwake.Sim.Tests;

/// <summary>
/// The railgun (2026-10-27-the-railgun): a nail at 300 cells a second, a tenth of its pull, through everything its hit takes, keeping
/// 650‰ at each, 24, 15, 9, 5, 3, 1; never hitting a thing it passed again; 120 of the belt's charge a shot.
/// </summary>
public class RailgunTests
{
    private const int Unit = CreaturesModule.Unit;
    private static readonly Spec.Gun Gun = Spec.Shots.Railgun;
    private static readonly int Belt = Spec.Inventory.Slots + 2;
    private const int Right = 0;

    /// <summary><see cref="ShotsTests.Space"/> with the railgun in hand and a full battery on the belt.</summary>
    private static Scenario Space() => ShotsTests.Space().GiveItems(0, (Gun.Item, 1)).Wields(Gun.Item).Put(Belt, new Stack("battery", 1, Spec.Charge.Battery));

    private static Fire Along(int row, int column = 10) => new(Gun.Item, column * Unit + Unit / 2, row * Unit + Unit / 2, Right);

    /// <summary>
    /// The first planet, a cell a character: 60 open columns by 20 over three rows of soil, and soil standing in columns
    /// <paramref name="from"/> to <paramref name="to"/>; the hero at column 2 with the railgun, nails and a full battery.
    /// </summary>
    private static Scenario Ground(int from, int to) => Ground(x => x >= from && x <= to);

    /// <summary>The strip of the first planet with soil standing in the columns <paramref name="soil"/> picks, the hero armed with the railgun.</summary>
    private static Scenario Ground(Func<int, bool> soil)
    {
        var rows = Enumerable.Range(0, 20).Select(_ => string.Concat(Enumerable.Range(0, 60).Select(x => soil(x) ? '#' : '.')))
            .Concat(Enumerable.Repeat(new string('#', 60), 3));
        var layout = Layout.Parse(string.Join('\n', rows)).WithMaterials(string.Join('\n', Enumerable.Repeat(new string('s', 60), 23)))
            with
        { Kind = Spec.PlanetTypes.First.Id };
        return CreaturesTesting.Planet(layout, CreaturesTesting.Lifeless, cells: true).Do(new EnterCell(19 * 60 + 2))
            .GiveItems(0, (Gun.Item, 1), ("nail", 10)).Wields(Gun.Item).Put(Belt, new Stack("battery", 1, Spec.Charge.Battery)).Run();
    }

    private static int Charge(Scenario w) => w.M.Items.Inventory(0)[Belt]!.Charge / Spec.Charge.Scale;

    [Fact]
    public void ItPassesAWreckItCannotBreakHittingItOnceAcrossItsCellsAndTheNextForWhatIsKept()
    {
        var w = Space();
        var (first, second) = (PierceTests.Wreck(w, 40, 180), PierceTests.Wreck(w, 70, 180));
        var (hits, end) = PierceTests.Flown(w, Along(10));
        Assert.Equal([(ShotTarget.Wreck, 24, false), (ShotTarget.Wreck, 15, false)], hits.Take(2).Select(h => (h.What, h.Damage, h.Broke)));
        Assert.Equal((24, 15), (first.Damage, second.Damage));
        Assert.False(end.Met);
        Assert.Equal(1800 - Gun.Energy, Charge(w));
    }

    [Fact]
    public void ItBreaksTwoCellsOfSoilCracksTheThirdWithWhatTheSecondLeftAndStopsThereTheLoperBehindUnhurt()
    {
        // 140 breaks soil's 40, 65 % of the 100 left (65) the next, 65 % of its 25 (16) cracks the third and ends there (unified-damage).
        var w = Ground(30, 32);
        var loper = w.Let(Spec.Creatures.Loper, 40, 19);
        int row = 17 * 60;
        var (hits, end) = PierceTests.Flown(w, new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right));
        Assert.Equal([(ShotTarget.Solid, 140, true), (ShotTarget.Solid, 65, true), (ShotTarget.Solid, 16, false)], hits.Select(h => (h.What, h.Damage, h.Broke)));
        Assert.Equal((null, null), (w.M.Grid.WallAt(row + 30)?.Id, w.M.Grid.WallAt(row + 31)?.Id));
        Assert.Equal(16, w.M.Building.Cracks.Single(c => c.Cell == row + 32).Damage);
        Assert.Equal((row + 32, true), (end.Cell, end.Met));
        Assert.Equal(0, loper.Damage);
    }

    [Fact]
    public void PastTwoCellsOfSoilItFliesOnAndHurtsTheLoperBehindAsAShotThatPiercedTwo()
    {
        var w = Ground(30, 31);
        var loper = w.Let(Spec.Creatures.Loper, 40, 19);
        var (hits, _) = PierceTests.Flown(w, new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right));
        Assert.Equal([(ShotTarget.Solid, 140, true), (ShotTarget.Solid, 65, true), (ShotTarget.Creature, 9, false)], hits.Take(3).Select(h => (h.What, h.Damage, h.Broke)));
        Assert.Equal(9, loper.Damage);
    }

    [Fact]
    public void ALoperBeforeTheSoilLeavesItsBlockDamageWholeABodyFoldingOnlyWhatBodiesTake()
    {
        var w = Ground(34, 34);
        var loper = w.Let(Spec.Creatures.Loper, 28, 19);
        var (hits, _) = PierceTests.Flown(w, new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right));
        Assert.Equal([(ShotTarget.Creature, 24), (ShotTarget.Solid, 140)], hits.Take(2).Select(h => (h.What, h.Damage)));
        Assert.Equal(24, loper.Damage);
    }

    [Fact]
    public void AShotSavedMidFlightKeepsWhatItCarriesForTheNextCell()
    {
        // Two cells broken in the first tick leave 16 for the soil at 48, met the next tick, after a save.
        Scenario Fired() => Ground(x => x is 30 or 31 or 48).Do(new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right)).Run();
        var (kept, loaded) = (Fired(), Fired().Reload());
        Assert.Equal(16, loaded.M.Creatures.Shots.Single().Carry);
        kept.Run(5);
        loaded.Run(5);
        Assert.Equal(16, loaded.M.Building.Cracks.Single(c => c.Cell == 17 * 60 + 48).Damage);
        Assert.Equal(kept.M.Building.Cracks, loaded.M.Building.Cracks);
    }

    [Fact]
    public void ItStopsWhereItsHitTakesNothingAtBedrockAndAboard()
    {
        var rows = Enumerable.Repeat(new string('.', 30) + "#" + new string('.', 29), 20).Concat(Enumerable.Repeat(new string('#', 60), 3));
        var looks = Enumerable.Repeat(new string('.', 30) + "b" + new string('.', 29), 20).Concat(Enumerable.Repeat(new string('s', 60), 3));
        var layout = Layout.Parse(string.Join('\n', rows)).WithMaterials(string.Join('\n', looks)) with { Kind = Spec.PlanetTypes.First.Id };
        var w = CreaturesTesting.Planet(layout, CreaturesTesting.Lifeless, cells: true).Do(new EnterCell(19 * 60 + 2))
            .GiveItems(0, (Gun.Item, 1), ("nail", 10)).Wields(Gun.Item).Put(Belt, new Stack("battery", 1, Spec.Charge.Battery)).Run();
        var (hits, end) = PierceTests.Flown(w, new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right));
        Assert.Equal((17 * 60 + 30, true), (end.Cell, end.Met));
        Assert.Equal((ShotTarget.Solid, 0, false), (hits.Single().What, hits.Single().Damage, hits.Single().Broke));
        Assert.Equal("bedrock", w.M.Grid.WallAt(17 * 60 + 30)?.Id);

        var aboard = new Scenario(".....#....\n..........", cells: true).Do(new EnterCell(2)).GiveItems(0, (Gun.Item, 1), ("nail", 1)).Wields(Gun.Item)
            .Put(Belt, new Stack("battery", 1, Spec.Charge.Battery)).Run();
        var (_, at) = PierceTests.Flown(aboard, new Fire(Gun.Item, Unit + Unit / 2, Unit / 2, Right));
        Assert.Equal((5, true), (at.Cell, at.Met));
        Assert.NotNull(aboard.M.Grid.WallAt(5));
    }

    [Fact]
    public void ABatteryOfExactlyAShotsChargePaysItEmptyAndNoNailsIsRefusedFirstForThem()
    {
        var w = ShotsTests.Space().GiveItems(0, (Gun.Item, 1)).Wields(Gun.Item).Put(Belt, new Stack("battery", 1, Gun.Energy * Spec.Charge.Scale));
        w.Do(Along(10)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(0, Charge(w));
        // Neither nails nor a battery: refused for the nails first.
        var bare = new Scenario(".....\n.....", cells: true).Do(new EnterCell(2)).GiveItems(0, (Gun.Item, 1)).Wields(Gun.Item).Run();
        bare.Do(new Fire(Gun.Item, Unit / 2, Unit / 2, Right)).Run();
        Assert.Equal("items.notEnough", bare.Refusals.Single().Reason);
        // In creative it fires with neither.
        var creative = new Scenario(".....\n.....", cells: true).Do(new EnterCell(2)).GiveItems(0, (Gun.Item, 1)).Wields(Gun.Item).Do(new SetCreative(true)).Run();
        creative.Do(new Fire(Gun.Item, Unit / 2, Unit / 2, Right)).Run();
        Assert.Empty(creative.Refusals);
    }

    [Fact]
    public void AShotCostsItsChargeRefusedAsFlatBelowItSpendingNothingAndFreeInCreative()
    {
        var w = ShotsTests.Space().GiveItems(0, (Gun.Item, 1)).Wields(Gun.Item).Put(Belt, new Stack("battery", 1, (Gun.Energy - 1) * Spec.Charge.Scale));
        int nails = w.M.Items.Totals(0).Where(t => t.Item == "nail").Sum(t => t.Count);
        w.Do(Along(10)).Run();
        Assert.Equal("items.flat", w.Refusals.Single().Reason);
        Assert.Equal((Gun.Energy - 1, nails), (Charge(w), w.M.Items.Totals(0).Where(t => t.Item == "nail").Sum(t => t.Count)));
        Assert.Empty(w.M.Creatures.Shots);

        var creative = Space().Do(new SetCreative(true)).Run();
        creative.Do(Along(10)).Run();
        Assert.Equal(1800, Charge(creative));
        Assert.Single(creative.M.Creatures.Shots);
    }

    [Fact]
    public void FiredLevelOnAPlanetItsNailGainsTwentyNineATickTheCopyFlyingAlike()
    {
        var w = Ground(58, 58);
        var fire = new Fire(Gun.Item, 3 * Unit, 12 * Unit, Right);
        var copy = ShotFlight.Launch(Gun, fire.X, fire.Y, fire.Heading);
        w.Do(fire).Run();
        for (int t = 1; t <= 3; t++)
        {
            var shot = w.M.Creatures.Shots.Single();
            copy = w.M.Creatures.StepOf(copy, Spec.Shots.Nail, Gun.Item, []).Next;
            Assert.Equal(29 * t, shot.VY);
            Assert.Equal((shot.X, shot.Y, shot.VY), (copy.X, copy.Y, copy.VY));
            w.Run();
        }
    }

    [Fact]
    public void ItsNailFallsATenthOfTheNailersOnAPlanetOrAboardAndNotAtAllAfloat()
    {
        var planet = Spec.PlanetTypes.First;
        int nail = Spec.Shots.Nail.Weight * Spec.Creatures.Gravity;
        Assert.Equal(29, ShotFlight.Gravity(planet, Spec.Shots.Nail, Gun, afloat: false));
        Assert.Equal(planet.Fall(nail), ShotFlight.Gravity(planet, Spec.Shots.Nail, Spec.Shots.Nailer, afloat: false));
        // Afloat in open space nothing falls; aboard the ship, the ship's own gravity, the whole.
        Assert.Equal(0, ShotFlight.Gravity(Spec.Surfaces.Ship, Spec.Shots.Nail, Gun, afloat: true));
        Assert.Equal(nail * Gun.Fall / 1000, ShotFlight.Gravity(Spec.Surfaces.Ship, Spec.Shots.Nail, Gun, afloat: false));
    }

    [Fact]
    public void ASaveMadeJustAfterItPassedAWreckLoadsAndNeverHitsItAgain()
    {
        Scenario Passed()
        {
            var w = Space();
            PierceTests.Wreck(w, 40, 180);
            // Ten and a half columns, then 15 a tick: inside the wreck's box (35..44) at the end of the second tick.
            return w.Do(Along(10)).Run(2);
        }
        var kept = Passed();
        var shot = kept.M.Creatures.Shots.Single();
        Assert.Single(shot.Passed);
        var loaded = Passed().Reload();
        Assert.Single(loaded.M.Creatures.Shots.Single().Passed);
        kept.Run(30);
        loaded.Run(30);
        Assert.Equal(24, kept.M.Debris.Pieces.Single().Damage);
        Assert.Equal(kept.World.Hash(), loaded.World.Hash());
    }

    [Fact]
    public void AClientsCopyFliesThroughTheWreckAndTheSoilAsTheSimDoesCarryingWhatEachBrokenCellLeft()
    {
        var wrecked = Space();
        PierceTests.Wreck(wrecked, 40, 180);
        foreach (var (w, fire) in new[] { (wrecked, Along(10)), (Ground(30, 32), new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right)) })
        {
            var copy = ShotFlight.Launch(Gun, fire.X, fire.Y, fire.Heading);
            IReadOnlyList<ShotPass> passed = [];
            int? carry = null;
            var predicted = new List<(ShotTarget, int, bool)>();
            int? copyEnd = null;
            for (int t = 0; t < 60 && copyEnd == null; t++)
            {
                var step = w.M.Creatures.StepOf(copy, Spec.Shots.Nail, Gun.Item, passed, carry);
                predicted.AddRange(step.Hits.Select(h => (h.What, h.Damage, h.Broke)));
                (copy, passed, carry) = (step.Next, step.Passed, step.Carry);
                if (step.Met >= 0 || step.Next.Left <= 0) copyEnd = step.Met;
            }
            var (hits, end) = PierceTests.Flown(w, fire);
            Assert.Equal(hits.Select(h => (h.What, h.Damage, h.Broke)), predicted);
            Assert.Equal(end.Met ? end.Cell : -1, copyEnd);
        }
    }

    /// <summary>The test strip, a cell a character: <see cref="Ground"/>'s soil in columns 30 to 32, the hero with the railgun and nails.</summary>
    private static Scenario Strip()
    {
        var rows = Enumerable.Range(0, 20).Select(_ => string.Concat(Enumerable.Range(0, 60).Select(x => x is >= 30 and <= 32 ? '#' : '.')))
            .Concat(Enumerable.Repeat(new string('#', 60), 3));
        var layout = Layout.Parse(string.Join('\n', rows)).WithMaterials(string.Join('\n', Enumerable.Repeat(new string('s', 60), 23)))
            with
        { Kind = Spec.Surfaces.TestStrip.Id };
        return new Scenario(layout, doubled: false).Do(new EnterCell(19 * 60 + 2)).GiveItems(0, (Gun.Item, 1), ("nail", 10)).Wields(Gun.Item).Run();
    }

    /// <summary>The first planet as <see cref="Ground"/>'s, with <paramref name="column"/> holding what <paramref name="at"/> draws instead of soil, rows 14 to 19.</summary>
    private static Scenario Planet(int column, char at, char look, Box? zone = null)
    {
        var rows = Enumerable.Range(0, 20).Select(y => string.Concat(Enumerable.Range(0, 60).Select(x => (x == column || x == column + 1) && y >= 14 ? at : '.')))
            .Concat(Enumerable.Repeat(new string('#', 60), 3));
        var looks = Enumerable.Range(0, 20).Select(y => string.Concat(Enumerable.Range(0, 60).Select(x => (x == column || x == column + 1) && y >= 14 ? look : '.')))
            .Concat(Enumerable.Repeat(new string('s', 60), 3));
        var layout = Layout.Parse(string.Join('\n', rows)).WithMaterials(string.Join('\n', looks)) with { Kind = Spec.PlanetTypes.First.Id };
        if (zone is { } z) layout = layout with { Zone = z };
        return CreaturesTesting.Planet(layout, CreaturesTesting.Lifeless, cells: true).Do(new EnterCell(19 * 60 + 2))
            .GiveItems(0, (Gun.Item, 1), ("nail", 10)).Wields(Gun.Item).Put(Belt, new Stack("battery", 1, Spec.Charge.Battery)).Run();
    }

    [Fact]
    public void ItHitsADoorOfSeveralCellsOnceAndTheLoperBehindForWhatIsKept()
    {
        var w = Planet(30, 'D', '.');
        var loper = w.Let(Spec.Creatures.Loper, 40, 19);
        var fire = new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right);
        // A door is 500 strong (damage-scale): three shots crack it, the fourth breaks it and goes on.
        for (int i = 0; i < Spec.Builds.Get("door").Strength / Spec.Shots.BlockDamageOf(Gun.Item, Spec.Shots.Nail.Id); i++) PierceTests.Flown(w, fire);
        Assert.Equal(0, loper.Damage);
        var (hits, _) = PierceTests.Flown(w, fire);
        Assert.Single(hits, h => h.What == ShotTarget.Solid && h.Damage > 0);
        Assert.Equal(15, loper.Damage);
    }

    [Fact]
    public void ItStopsAtAPlanetsFogBreakingNothingThere()
    {
        var w = Planet(30, '#', 's', new Box(0, 0, 29, 22));
        var (_, end) = PierceTests.Flown(w, new Fire(Gun.Item, 25 * Unit, 17 * Unit + Unit / 2, Right));
        Assert.Equal((17 * 60 + 30, true), (end.Cell, end.Met));
        Assert.Empty(w.M.Building.Cracks);
    }

    [Fact]
    public void WhatItKeepsThroughEachBodyIs650RoundedDownAndItsBlockDamageMeetsTheFirstCellWhole()
    {
        Assert.Equal([24, 15, 9, 5, 3, 1, 0], Enumerable.Range(0, 7).Select(n => Spec.Shots.DamageOf(Gun.Item, Spec.Shots.Nail.Id, n)));
        Assert.Equal(140, Spec.Shots.BlockDamageOf(Gun.Item, Spec.Shots.Nail.Id));
    }

    /// <summary>
    /// Heroes armed with the railgun and a battery of five shots, firing every third tick any way from beside them, through the
    /// strip's soil past two lopers or in space through wrecks: a world saved and loaded every tick plays on as the live one, shots
    /// passing what stands or carrying what a broken cell left, and the belt refusing once flat. The generic suites never arm a hero so. On the test strip itself, not a
    /// planet of CreaturesTesting's, whose creatures' surface a reload forgets.
    /// </summary>
    [Theory]
    [InlineData(false, 3u)]
    [InlineData(true, 5u)]
    public void ArmedAndFiringAWorldSavedAndLoadedEveryTickPlaysOnAsTheLiveOne(bool space, uint seed)
    {
        Scenario Armed()
        {
            var w = space ? ShotsTests.Space().GiveItems(0, (Gun.Item, 1)).Wields(Gun.Item) : Strip();
            if (space) foreach (int column in (int[])[30, 50, 70, 90]) PierceTests.Wreck(w, column, 180);
            else
            {
                w.Let(Spec.Creatures.Loper, 40, 19);
                w.Let(Spec.Creatures.Loper, 46, 19);
            }
            return w.Put(Belt, new Stack("battery", 1, 5 * Gun.Energy * Spec.Charge.Scale));
        }
        var (live, loaded) = (Armed(), Armed());
        var rng = new Rng(new RngState { S = seed });
        int passing = 0;
        for (int t = 0; t < 120; t++)
        {
            if (t % 3 == 0 && live.M.Crew.HeroOf(0) is { } hero && live.M.Grid.CellOf(hero.At) is int cell)
            {
                int width = live.M.Grid.Width;
                var fire = new Fire(Gun.Item, cell % width * Unit + (int)rng.Below(2 * Unit), (cell / width - 2) * Unit + (int)rng.Below(Unit),
                    space ? (int)rng.Below(16) - 8 & 255 : (int)rng.Below(Spec.Headings.Turn));
                live.Do(fire);
                loaded.Do(fire);
            }
            live.Run();
            loaded = loaded.Run().Reload();
            Assert.Equal(live.World.Hash(), loaded.World.Hash());
            if (live.M.Creatures.Shots.Any(s => s.Passed.Count > 0 || s.Carry != null)) passing++;
        }
        Assert.True(passing > 0, "no shot passed anything nor carried a cell's surplus");
        Assert.Contains(live.Refusals, r => r.Reason == "items.flat");
    }
}
