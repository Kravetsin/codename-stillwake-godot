using Stillwake.Content;
using Stillwake.Sim.Building;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Grid;
using Xunit;
using Diet = Stillwake.Content.Diet;
using Foods = Stillwake.Content.Foods;
using Hero = Stillwake.Sim.Crew.Hero;

namespace Stillwake.Sim.Tests;

/// <summary>
/// Work speed (food-and-the-body, rule 3): a <c>Work</c> is worth the hero's work rate in thousandths of a tick, a fed one's
/// one tick, a hungry one's every fourth nothing (satiety).
/// </summary>
public class WorkSpeedTests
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
    private static int At(int x, int y) => 2 * y * 18 + 2 * x;
    private static string[] Reasons(Scenario w) => w.Refusals.Select(r => r.Reason).ToArray();
    private static Hero HeroOf(Scenario w) => w.M.Crew.HeroOf(0)!;
    private static Plan PlanOf(Scenario w, int id) => w.M.Building.Plans.Single(p => p.Id == id);

    public enum Fed { Hungry, Seed, Ration }

    /// <summary>Hero 0 at (1, 1), carrying <paramref name="items"/>: hungry as printed, on a seed, or on a ration.</summary>
    private static Scenario Fresh(Fed fed, params (string Item, int Count)[] items)
    {
        var w = new Scenario(Open).GiveItems(0, [.. items, (Foods.Ration, 1), (Foods.Seed, 1)]);
        w.Do(new EnterCell(At(1, 1))).Run();
        if (fed == Fed.Ration) w.Do(new Eat(Foods.Ration)).Run();
        if (fed == Fed.Seed) w.Do(new Eat(Foods.Seed)).Run();
        Assert.Empty(w.Refusals);
        return w;
    }

    /// <summary>How many <c>Work</c>s plan 1 takes to finish.</summary>
    private static int WorksToFinish(Scenario w)
    {
        int works = 0;
        while (w.M.Building.Plans.Count > 0)
        {
            w.Do(new Work(1)).Run();
            works++;
            Assert.Empty(w.Refusals);
        }
        return works;
    }

    [Theory]
    // An iron wall is 14 ticks of one part. Hungry, three ticks every four Works; fed one a Work, whatever was eaten (satiety).
    [InlineData(Fed.Hungry, 19)]
    [InlineData(Fed.Seed, 14)]
    [InlineData(Fed.Ration, 14)]
    public void AWallTakesTheWorksItsHerosRateMakesOfItsTicks(Fed fed, int works)
    {
        var w = Fresh(fed, ("plate", 1)).Do(new PlacePlan(At(5, 2), Wall)).Run();
        Assert.Equal(works, WorksToFinish(w));
        Assert.Equal("iron", w.M.Grid.WallAt(At(5, 2))?.Id);
    }

    [Theory]
    // Its 160 build ticks are 80 to take apart.
    [InlineData(Fed.Hungry, 107)]
    [InlineData(Fed.Seed, 80)]
    [InlineData(Fed.Ration, 80)]
    public void TakingATankApartScalesAlike(Fed fed, int works)
    {
        var w = Fresh(fed).Do(new Place(At(3, 2), Tank)).Run().Do(new Deconstruct(At(3, 2), "machine")).Run();
        Assert.Equal(works, WorksToFinish(w));
        Assert.Null(w.M.Grid.MachineAt(At(3, 2)));
    }

    [Fact]
    public void AWorkFromAPeerWithNoHeroIsWorthOneTick()
    {
        var w = new Scenario(Open).Do(new Items.SetCreative(true)).Do(new PlacePlan(At(5, 2), Wall)).Run();
        Assert.Null(w.M.Crew.HeroOf(0));
        Assert.Equal(Costs.BuildOf(Wall).BuildTicks, WorksToFinish(w));
    }

    [Fact]
    public void ACreativeHerosWorkIsWorthOneTickItsWorkedUntouched()
    {
        var w = Fresh(Fed.Hungry).Do(new Items.SetCreative(true)).Do(new PlacePlan(At(5, 2), Wall)).Run();
        Assert.Equal(Costs.BuildOf(Wall).BuildTicks, WorksToFinish(w));
        Assert.Equal(0, HeroOf(w).Worked);
    }

    [Fact]
    public void WorkedIsSavedAndPassingOutClearsIt()
    {
        var w = Fresh(Fed.Hungry, ("plate", 1)).Do(new PlacePlan(At(5, 2), Wall)).Run().Do(new Work(1)).Run();
        Assert.Equal(Diet.HungryWork, HeroOf(w).Worked);
        w.Reload();
        Assert.Equal(750, HeroOf(w).Worked);
        HeroOf(w).Air = 0;
        while (HeroOf(w).Out == 0) w.Run();
        Assert.Equal(0, HeroOf(w).Worked);
    }
}
