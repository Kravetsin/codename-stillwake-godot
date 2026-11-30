using System;
using System.Collections.Generic;
using Spec = Stillwake.Content;

namespace Stillwake.Game.Features.Energy;

/// <summary>
/// The toys' outer ring round the charge dial (inventor-toys): an arc for each toy on, in Content order from the top clockwise, each
/// its <c>Draw</c> over the sum of every toy's draw of a full turn, so all of them on make the whole ring and a later toy never
/// overflows it. In radians, the dial's: 0 to the right, clockwise down.
/// </summary>
public static class ToyArcs
{
    /// <summary>Where the ring starts: the top.</summary>
    public const float Top = -MathF.PI / 2;

    /// <summary>The gap at each end of an arc, radians, so two side by side read as two.</summary>
    public const float Gap = 0.07f;

    /// <summary>What every toy draws a tick, summed: a full turn. Never 0, as every toy draws (ContentTests).</summary>
    private static readonly int All = SumOf(Spec.Toys.All);

    /// <summary>The arcs of the toys <paramref name="on"/>, in Content order whatever order it lists them in.</summary>
    public static IReadOnlyList<(string Item, float From, float To)> Of(IReadOnlyList<string> on)
    {
        var arcs = new List<(string, float, float)>();
        float at = Top;
        foreach (string toy in Spec.Toys.All)
        {
            if (!Contains(on, toy)) continue;
            float turn = 2 * MathF.PI * SumOf([toy]) / All;
            arcs.Add((toy, at + Gap, at + turn - Gap));
            at += turn;
        }
        return arcs;
    }

    /// <summary>The toy whose arc of <paramref name="arcs"/> lies at <paramref name="angle"/>, gaps counted in; none between them.</summary>
    public static string? At(IReadOnlyList<(string Item, float From, float To)> arcs, float angle)
    {
        foreach (var (item, from, to) in arcs)
        {
            // Unwound onto the arc's own turn from its start.
            float a = from - Gap + Wrap(angle - (from - Gap));
            if (a <= to + Gap) return item;
        }
        return null;
    }

    /// <summary>
    /// Whether toys that were <paramref name="was"/> on went off together because the belt could not pay them: none is on now, and no store of
    /// <paramref name="stores"/> holds a tick of their draw (the sim pays them from one). Passing out with charge left is not it.
    /// </summary>
    public static bool WentFlat(IReadOnlyList<string> was, IReadOnlyList<string> now, IReadOnlyList<(int Charge, int Capacity)?> stores)
    {
        if (was.Count == 0 || now.Count > 0) return false;
        int draw = SumOf(was);
        foreach (var store in stores)
            if (store is { } s && s.Charge >= draw) return false;
        return true;
    }

    private static int SumOf(IEnumerable<string> toys)
    {
        int sum = 0;
        foreach (string toy in toys) sum += Spec.Items.Get(toy).Draw ?? 0;
        return sum;
    }

    private static bool Contains(IReadOnlyList<string> list, string item)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] == item) return true;
        return false;
    }

    /// <summary><paramref name="a"/> wrapped into a turn from 0.</summary>
    private static float Wrap(float a) => ((a % (2 * MathF.PI)) + 2 * MathF.PI) % (2 * MathF.PI);
}
