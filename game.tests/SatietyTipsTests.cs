using System.Linq;
using Stillwake.Game.Features.Crew;
using Stillwake.Game.Shared;
using Xunit;
using Diet = Stillwake.Content.Diet;

namespace Stillwake.Game.Tests;

/// <summary>The HUD's satiety dial (satiety): its ring by the kcal held, the kcal under it, and by the pointer the kcal and hunger's costs.</summary>
public class SatietyTipsTests
{
    [Fact]
    public void TheRingFillsByTheKcalOfTheCapacityAndTheNumberIsTheKcal()
    {
        Assert.Equal((0f, 0.5f, 1f), (SatietyTips.Share(0), SatietyTips.Share(Diet.Capacity / 2), SatietyTips.Share(Diet.Capacity)));
        Assert.Equal(("0", "1250"), (SatietyTips.Number(0), SatietyTips.Number(1250)));
    }

    [Fact]
    public void FedTheTipSaysTheKcalOfTheCapacity()
    {
        var tip = SatietyTips.Of(1250, hungry: false);
        Assert.Equal("Satiety", tip.Name);
        Assert.Equal([("1250 / 2500 kcal", Tone.Plain)], tip.Lines.Select(l => (l.Text, l.Tone)));
    }

    [Fact]
    public void HungryTheTipSaysTheKcalThenWhatHungerCostsByTheDietsNumbersThenWhatEndsIt()
    {
        var tip = SatietyTips.Of(0, hungry: true);
        Assert.Equal("Hungry", tip.Name);
        Assert.Equal(
            [("0 / 2500 kcal", Tone.Plain), ("Air use when running +25%", Tone.Bad), ("Work speed −25%", Tone.Bad), ("Eat something", Tone.Dim)],
            tip.Lines.Select(l => (l.Text, l.Tone)));
    }
}
