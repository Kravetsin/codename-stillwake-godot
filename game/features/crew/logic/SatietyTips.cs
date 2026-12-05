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

    /// <summary>How much of the outer arc a surplus fills, 0 to 1: its ticks left of <c>Diet.SurplusMost</c>.</summary>
    public static float SurplusShare(int surplus) => Math.Clamp((float)surplus / Diet.SurplusMost, 0, 1);

    /// <summary>How much slower the bar drains while a surplus lasts, in percent.</summary>
    public static int SlowPercent => (Diet.SlowEvery - Diet.DrainEvery) * 100 / Diet.SlowEvery;

    /// <summary>Ticks as minutes and seconds, <c>m:ss</c>.</summary>
    public static string Clock(int ticks)
    {
        int s = Math.Max(0, ticks) / Stillwake.Sim.World.TicksPerSecond;
        return $"{s / 60}:{s % 60:00}";
    }

    /// <summary>The number under the dial: the hero's kcal.</summary>
    public static string Number(int satiety) => Math.Max(0, satiety).ToString();

    /// <summary>How much more air a hungry hero's running breath costs than a fed one's, in percent.</summary>
    public static int SprintPercent => (Diet.HungrySprint - Diet.Sprint) * 100 / Diet.Sprint;

    /// <summary>How much slower a hungry hero works than a fed one, in percent.</summary>
    public static int WorkPercent => (Diet.Work - Diet.HungryWork) * 100 / Diet.Work;

    /// <summary>
    /// The dial's tip: the kcal of the capacity; while a surplus lasts, how much slower the bar drains and for how long; while
    /// hungry, what hunger costs and what ends it.
    /// </summary>
    public static Tip Of(int satiety, int surplus, bool hungry)
    {
        var kcal = new TipLine(T("crew.kcalOf", ("n", Number(satiety)), ("of", Diet.Capacity)));
        TipLine[] slowed = surplus > 0 ? [new(T("crew.slowed", ("n", SlowPercent), ("t", Clock(surplus))), Tone.Good)] : [];
        return hungry
            ? new(T("crew.hungry"), [kcal, .. slowed,
                new TipLine(T("crew.hungerSprint", ("n", SprintPercent)), Tone.Bad),
                new TipLine(T("crew.hungerWork", ("n", WorkPercent)), Tone.Bad),
                new TipLine(T("crew.hungryWhy"), Tone.Dim)])
            : new(T("crew.satiety"), [kcal, .. slowed]);
    }
}
