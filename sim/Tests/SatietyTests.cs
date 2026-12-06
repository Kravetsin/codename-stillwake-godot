using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Items;
using Xunit;
using CrewSpec = Stillwake.Content.Crew;
using Diet = Stillwake.Content.Diet;
using Foods = Stillwake.Content.Foods;

namespace Stillwake.Sim.Tests;

/// <summary>Satiety (satiety): one bar of kcal per hero, filled by eating, drained by the ticks; at 0 the hero is hungry.</summary>
public class SatietyTests
{
    /// <summary>Open hull with no room: no air, every breath from the suit.</summary>
    private const string Vacuum = "S.......";
    private const int Breath = CrewSpec.BreathEvery;

    private static Hero HeroOf(Scenario w, int id = 0) => w.M.Crew.HeroOf(id)!;
    private static string[] Reasons(Scenario w) => w.Refusals.Select(r => r.Reason).ToArray();
    private static int Kcal(string food) => Foods.Of(food)!.Kcal;
    private static int Carried(Scenario w, string item) => w.M.Items.Inventory(0).Sum(s => s?.Item == item ? s.Count : 0);

    /// <summary>Hero 0 aboard out of any air, carrying <paramref name="items"/>, two ticks before a breath.</summary>
    private static Scenario In(params (string Item, int Count)[] items)
    {
        var w = new Scenario(Vacuum);
        if (items.Length > 0) w.GiveItems(0, items);
        w.Do(new EnterCell(1)).Run(Breath - 2);
        return w;
    }

    private static Scenario Eat(Scenario w, string food, int peer = 0) => w.Do(new Eat(food) { From = peer }).Run();

    /// <summary>Runs <paramref name="ticks"/>, the air kept full so the hero never passes out.</summary>
    private static Scenario Breathing(Scenario w, int ticks)
    {
        for (int done = 0; done < ticks; done += 1000)
        {
            HeroOf(w).Air = Scenario.Full;
            w.Run(Math.Min(1000, ticks - done));
        }
        return w;
    }

    [Fact]
    public void EveryFoodGivesItsKcal()
    {
        Assert.Equal(
            [(Foods.Seed, 150), (Foods.Fruit, 150), (Foods.Glowberry, 100), (Foods.Ration, 500), (Foods.CannedMeat, 450), (Foods.Porridge, 600),
             (Foods.Hash, 700), (Foods.Broth, 300), (Foods.Roast, 900), (Foods.Stew, 800)],
            Foods.All.Select(f => (f.Id, f.Kcal)));
        Assert.Equal((2500, 24, 32, 10, 12_000), (Diet.Capacity, Diet.DrainEvery, Diet.SlowEvery, Diet.SurplusTicks, Diet.SurplusMost));
    }

    [Fact]
    public void APrintedHeroWakesHungryWithAnEmptyBar()
    {
        var w = new Scenario(Vacuum).Do(new EnterCell(1)).Run();
        Assert.Equal((0, 0), (HeroOf(w).Satiety, HeroOf(w).Surplus));
        Assert.True(w.M.Crew.Hungry(0));
    }

    [Fact]
    public void ARationAddsItsKcalIsTakenFromTheBagAndEndsHunger()
    {
        var w = Eat(In((Foods.Ration, 2)), Foods.Ration);
        Assert.Empty(w.Refusals);
        Assert.Equal((Kcal(Foods.Ration), 0), (HeroOf(w).Satiety, HeroOf(w).Surplus));
        Assert.Equal(1, Carried(w, Foods.Ration));
        Assert.False(w.M.Crew.Hungry(0));
    }

    [Fact]
    public void TheBarLosesOneKcalEveryTwentyFourTicks()
    {
        var w = In();
        HeroOf(w).Satiety = Diet.Capacity;
        // Any 240 ticks of the clock hold ten of its multiples of 24.
        Breathing(w, 10 * Diet.DrainEvery);
        Assert.Equal(Diet.Capacity - 10, HeroOf(w).Satiety);
        // 50 kcal a minute: half an hour, 1250 more.
        Breathing(w, 30 * 60 * World.TicksPerSecond);
        Assert.Equal(Diet.Capacity - 10 - 30 * 50, HeroOf(w).Satiety);
    }

    [Fact]
    public void FoodPastAFullBarFillsItAndTurnsTheExcessIntoSurplus()
    {
        var w = In((Foods.Ration, 1));
        HeroOf(w).Satiety = Diet.Capacity - 200;
        Eat(w, Foods.Ration);
        Assert.Empty(w.Refusals);
        // 200 kcal of room, 300 past it: ten ticks each, less the tick the eating ran, which may have drained a kcal.
        Assert.Equal(300 * Diet.SurplusTicks - 1, HeroOf(w).Surplus);
        Assert.InRange(HeroOf(w).Satiety, Diet.Capacity - 1, Diet.Capacity);
    }

    [Fact]
    public void TheSurplusHoldsTenMinutesAtMostAndFoodPastItAddsNothing()
    {
        var w = In((Foods.Stew, 1));
        (HeroOf(w).Satiety, HeroOf(w).Surplus) = (Diet.Capacity, Diet.SurplusMost - 100);
        Eat(w, Foods.Stew);
        Assert.Empty(w.Refusals);
        Assert.Equal(0, Carried(w, Foods.Stew));
        // Capped on the tick the eating ran, then a tick counted down.
        Assert.Equal(Diet.SurplusMost - 1, HeroOf(w).Surplus);
    }

    [Fact]
    public void AFullBarNeverRefusesFoodAndMoreExcessAddsToTheSurplus()
    {
        var w = In((Foods.Ration, 2));
        HeroOf(w).Satiety = Diet.Capacity;
        w.Do(new Eat(Foods.Ration)).Do(new Eat(Foods.Ration)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(0, Carried(w, Foods.Ration));
        Assert.Equal(2 * Kcal(Foods.Ration) * Diet.SurplusTicks - 1, HeroOf(w).Surplus);
        Assert.InRange(HeroOf(w).Satiety, Diet.Capacity - 1, Diet.Capacity);
    }

    [Fact]
    public void WhileASurplusLastsTheBarLosesOneKcalEveryThirtyTwoTicks()
    {
        var w = In();
        (HeroOf(w).Satiety, HeroOf(w).Surplus) = (1000, 10 * Diet.SlowEvery + 1);
        Breathing(w, 10 * Diet.SlowEvery);
        Assert.Equal((990, 1), (HeroOf(w).Satiety, HeroOf(w).Surplus));
        // The surplus spent, back to the plain drain.
        Breathing(w, 1 + 10 * Diet.DrainEvery);
        Assert.Equal(0, HeroOf(w).Surplus);
        Assert.InRange(HeroOf(w).Satiety, 979, 980);
    }

    [Fact]
    public void TheSurplusCountsDownWithTheBarEmptyToo()
    {
        var w = In();
        HeroOf(w).Surplus = 100;
        Breathing(w, 60);
        Assert.Equal((0, 40), (HeroOf(w).Satiety, HeroOf(w).Surplus));
        Assert.True(w.M.Crew.Hungry(0));
    }

    [Fact]
    public void TheHeroGoesHungryAsTheBarEmptiesNotBefore()
    {
        var w = In();
        HeroOf(w).Satiety = 1;
        Assert.False(w.M.Crew.Hungry(0));
        Breathing(w, Diet.DrainEvery);
        Assert.Equal(0, HeroOf(w).Satiety);
        Assert.True(w.M.Crew.Hungry(0));
        Breathing(w, 10 * Diet.DrainEvery);
        Assert.Equal(0, HeroOf(w).Satiety);
    }

    [Fact]
    public void RunningCostsTwoABreathFedAndFiveOverTwoHungry()
    {
        var w = In();
        HeroOf(w).Satiety = Diet.Capacity;
        w.Do(new Exert(true)).Run();
        int air = HeroOf(w).Air;
        w.Run(2 * Breath);
        Assert.Equal(air - 2 * CrewSpec.Exerted, HeroOf(w).Air);
        HeroOf(w).Satiety = 0;
        Assert.True(w.M.Crew.Hungry(0));
        air = HeroOf(w).Air;
        w.Run(2 * Breath);
        Assert.Equal(air - 5, HeroOf(w).Air);
    }

    [Fact]
    public void ABreathAtRestCostsOneFedOrHungry()
    {
        var w = In();
        int air = HeroOf(w).Air;
        w.Run(5 * Breath);
        Assert.Equal(air - 5, HeroOf(w).Air);
        HeroOf(w).Satiety = Diet.Capacity;
        w.Run(5 * Breath);
        Assert.Equal((air - 10, 0), (HeroOf(w).Air, HeroOf(w).Owed));
    }

    [Fact]
    public void WorkIsWorthATickFedAndThreeInFourHungry()
    {
        var w = In();
        Assert.Equal((0, 750), (w.M.Crew.Works(0), HeroOf(w).Worked));
        HeroOf(w).Worked = 0;
        HeroOf(w).Satiety = 1;
        Assert.Equal((1, 0), (w.M.Crew.Works(0), HeroOf(w).Worked));
    }

    [Fact]
    public void FoodLendsNoAirAndACanisterGivesItsOwnWhateverWasEaten()
    {
        var w = Eat(In((Foods.CannedMeat, 1), (Foods.Roast, 1), (CrewSpec.Canister, 1)), Foods.CannedMeat);
        Eat(w, Foods.Roast);
        int tank = Content.Items.Get(Content.Helmet.Basic).Tank;
        Assert.Equal([(AirPart.Lungs, CrewSpec.Lungs), (Content.Helmet.Basic, tank)], w.M.Crew.PartsOf(0).Select(p => (p.Key, p.Size)));
        Assert.Equal(Scenario.Full, w.M.Crew.CapacityOf(0));
        HeroOf(w).Air = 1;
        w.Do(new Refill()).Run();
        Assert.Equal(1 + CrewSpec.CanisterRefill, HeroOf(w).Air);
    }

    [Fact]
    public void RefusesEatingWithNoHeroOneOutANonFoodAndNoneCarried()
    {
        var w = new Scenario(Vacuum).GiveItems(0, (Foods.Ration, 1), (CrewSpec.Canister, 1));
        Eat(w, Foods.Ration);
        w.Do(new EnterCell(1)).Run();
        HeroOf(w).Out = 100;
        Eat(w, Foods.Ration);
        HeroOf(w).Out = 0;
        Eat(w, CrewSpec.Canister);
        Eat(w, Foods.CannedMeat);
        Assert.Equal(["crew.noHero", "crew.noHero", "crew.notFood", "items.notEnough"], Reasons(w));
        Assert.Equal((0, 0), (HeroOf(w).Satiety, HeroOf(w).Surplus));
        Assert.Equal((1, 1), (Carried(w, Foods.Ration), Carried(w, CrewSpec.Canister)));
    }

    [Fact]
    public void ACreativeHeroEatsTakingNothingItsBarHeldFullNeverHungry()
    {
        var w = new Scenario(Vacuum).Do(new SetCreative(true)).Do(new EnterCell(1)).Run();
        Assert.Equal(Diet.Capacity, HeroOf(w).Satiety);
        Eat(w, Foods.Ration);
        Assert.Empty(w.Refusals);
        HeroOf(w).Satiety = 0;
        Assert.False(w.M.Crew.Hungry(0));
        w.Run();
        Assert.Equal(Diet.Capacity, HeroOf(w).Satiety);
    }

    [Fact]
    public void PassingOutEmptiesTheBarAndTheSurplusAndThePrintWakesHungry()
    {
        var w = Eat(In((Foods.Ration, 1)), Foods.Ration);
        HeroOf(w).Surplus = 500;
        w.Run(Breath / 2);
        HeroOf(w).Air = 0;
        w.Run(Breath + CrewSpec.LastBreath + 1);
        Assert.True(HeroOf(w).Out > 0);
        Assert.Equal((0, 0), (HeroOf(w).Satiety, HeroOf(w).Surplus));
        Assert.False(w.M.Crew.Hungry(0));
        w.Run(CrewSpec.PassOut);
        Assert.Equal(0, HeroOf(w).Out);
        Assert.Equal((0, 0), (HeroOf(w).Satiety, HeroOf(w).Surplus));
        Assert.True(w.M.Crew.Hungry(0));
    }

    [Fact]
    public void TheBarCrossesToAnotherSurfaceWithItsSurplus()
    {
        var w = Eat(In((Foods.Ration, 1)), Foods.Ration);
        HeroOf(w).Surplus = 300;
        int satiety = HeroOf(w).Satiety;
        var carried = w.M.Crew.Depart(0);
        var there = new Scenario(Vacuum).Run(7);
        there.M.Crew.Arrive(0, carried, null);
        Assert.Equal((satiety, 300), (HeroOf(there).Satiety, HeroOf(there).Surplus));
    }

    [Fact]
    public void AFedHeroSavesAndLoadsAlike()
    {
        var w = Eat(In((Foods.Ration, 1)), Foods.Ration).Run(Breath / 2);
        HeroOf(w).Surplus = 321;
        var before = (HeroOf(w).Satiety, HeroOf(w).Surplus, HeroOf(w).Owed);
        w.Reload();
        Assert.Equal(before, (HeroOf(w).Satiety, HeroOf(w).Surplus, HeroOf(w).Owed));
    }

    /// <summary>A step: a hero eats one of these (<c>Eat</c>), or waits ticks; now and then passes out.</summary>
    private sealed record Step(int Hero, string? Food, int Ticks, bool Faint);

    private static readonly string[] Edible = [Foods.Ration, Foods.Roast, Foods.Seed, CrewSpec.Canister];

    private static readonly Gen<Step> Steps =
        from hero in Gen.Choose(0, 1)
        from food in Gen.Frequency((3, Gen.Elements(Edible).Select(f => (string?)f)), (1, Gen.Constant<string?>(null)))
        from ticks in Gen.Frequency((3, Gen.Choose(1, 40)), (1, Gen.Choose(500, 4000)))
        from faint in Gen.Frequency((12, Gen.Constant(false)), (1, Gen.Constant(true)))
        select new Step(hero, food, ticks, faint);

    [Property(MaxTest = 60)]
    public Property TheBarStaysInBoundsTheSurplusNeverNegativeAndHungerIsAnEmptyBarAwake()
    {
        var steps = from n in Gen.Choose(0, 30) from s in Steps.ArrayOf(n) select s;
        return Prop.ForAll(steps.ToArbitrary(), all =>
        {
            var w = new Scenario(Vacuum).GiveItems(0, (Foods.Ration, 20), (Foods.Roast, 20)).GiveItems(1, (Foods.Roast, 20), (Foods.Seed, 20));
            w.Do(new EnterCell(1) { From = 0 }).Do(new EnterCell(1) { From = 1 }).Run();
            foreach (var s in all)
            {
                foreach (int peer in new[] { 0, 1 })
                    if (HeroOf(w, peer).Out == 0) HeroOf(w, peer).Air = s.Faint && peer == s.Hero ? 0 : Scenario.Full;
                if (s.Food != null) w.Do(new Eat(s.Food) { From = s.Hero });
                w.Run(s.Ticks);
                foreach (var hero in w.M.Crew.Heroes)
                {
                    Assert.InRange(hero.Satiety, 0, Diet.Capacity);
                    Assert.InRange(hero.Surplus, 0, Diet.SurplusMost);
                    Assert.Equal(hero.Out == 0 && hero.Satiety == 0, w.M.Crew.Hungry(hero.Id));
                }
            }
        });
    }
}
