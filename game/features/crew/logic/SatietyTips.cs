using System;
using Stillwake.Game.Shared;
using static Stillwake.Game.I18n.En;
using Diet = Stillwake.Content.Diet;

namespace Stillwake.Game.Features.Crew;

/// <summary>What the HUD's satiety dial shows and says (satiety): how full its ring is, the kcal under it, and hunger's costs.</summary>
public static class SatietyTips
{
    /// <summary>How much of its ring the dial fills, 0 to 1: the hero's kcal of <c>Diet.Capacity</c>.</summary>
    public static float Share(int satiety) => Math.Clamp((float)satiety / Diet.Capacity, 0, 1);

    /// <summary>The number under the dial: the hero's kcal.</summary>
    public static string Number(int satiety) => Math.Max(0, satiety).ToString();

    /// <summary>How much more air a hungry hero's running breath costs than a fed one's, in percent.</summary>
    public static int SprintPercent => (Diet.HungrySprint - Diet.Sprint) * 100 / Diet.Sprint;

    /// <summary>How much slower a hungry hero works than a fed one, in percent.</summary>
    public static int WorkPercent => (Diet.Work - Diet.HungryWork) * 100 / Diet.Work;

    /// <summary>The dial's tip: the kcal of the capacity; while hungry, what hunger costs and what ends it.</summary>
    public static Tip Of(int satiety, bool hungry)
    {
        var kcal = new TipLine(T("crew.kcalOf", ("n", Number(satiety)), ("of", Diet.Capacity)));
        return hungry
            ? new(T("crew.hungry"), kcal,
                new TipLine(T("crew.hungerSprint", ("n", SprintPercent)), Tone.Bad),
                new TipLine(T("crew.hungerWork", ("n", WorkPercent)), Tone.Bad),
                new TipLine(T("crew.hungryWhy"), Tone.Dim))
            : new(T("crew.satiety"), kcal);
    }
}
