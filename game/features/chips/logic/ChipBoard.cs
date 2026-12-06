using System;
using System.Collections.Generic;
using System.Linq;
using Stillwake.Content;
using C = Stillwake.Content.Chips;

namespace Stillwake.Game.Features.Chips;

/// <summary>What the chip-board window decides itself (chip-board): where a dropped chip's trace leaves from, which chips fit the
/// merge place, and a new hero's air.</summary>
public static class ChipBoard
{
    /// <summary>A new hero's air: the lungs' less what the overseers' seals take.</summary>
    public static int NewHeroAir => Stillwake.Content.Crew.Lungs + C.Overseers.SelectMany(o => o.Effects).Where(e => e.Stat == ChipStat.Air).Sum(e => e.Amount);

    /// <summary>
    /// Where a chip dropped at (<paramref name="x"/>, <paramref name="y"/>) gets its trace from: the nearest of the processor (its
    /// middle at 0, <paramref name="core"/> its half size), while its side has <paramref name="pinFree"/>, and <paramref name="hosts"/>,
    /// the branch's seated chips with a free tip, by the edge of a chip <paramref name="chip"/> half across; the processor on a tie.
    /// <paramref name="host"/> null is a processor pin; false when the branch has neither.
    /// </summary>
    public static bool Source(double x, double y, bool pinFree, double core, IEnumerable<(int Id, double X, double Y)> hosts, double chip, out int? host)
    {
        host = null;
        double best = pinFree ? Math.Sqrt((x * x) + (y * y)) - core : double.MaxValue;
        foreach (var (id, hx, hy) in hosts)
        {
            double d = Math.Sqrt(((x - hx) * (x - hx)) + ((y - hy) * (y - hy))) - chip;
            if (d < best) (best, host) = (d, id);
        }
        return best < double.MaxValue;
    }

    /// <summary>The merge place's slots: four chips of storage merge into one.</summary>
    public const int MergeSlots = 4;

    /// <summary>
    /// Whether a chip, <paramref name="living"/> or an <paramref name="organ"/>, fits the merge place beside the chips already
    /// <paramref name="picked"/>, each living or not: never an organ, living only with living, only while a slot is free. The
    /// sim's <c>Merge</c> refuses the rest; the client never sends a mix.
    /// </summary>
    public static bool FitsMerge(bool living, bool organ, IReadOnlyCollection<bool> picked) =>
        !organ && picked.Count < MergeSlots && picked.All(p => p == living);
}

/// <summary>
/// Which chips in storage are news, for the drop toast (chip-board): one the world has not shown since it was first read here.
/// The first read of a world, and a chip seen on the board before, raise none: a subtree pulled back, or a load.
/// </summary>
public sealed class ChipNews
{
    private readonly HashSet<int> _seen = [];
    private object? _world;

    /// <summary>The chips of <paramref name="stored"/> new since the last read of <paramref name="world"/>; <paramref name="placed"/> are seen too.</summary>
    public List<int> Read(object world, IEnumerable<int> stored, IEnumerable<int> placed)
    {
        bool first = !ReferenceEquals(world, _world);
        if (first)
        {
            _world = world;
            _seen.Clear();
        }
        foreach (int id in placed) _seen.Add(id);
        var fresh = new List<int>();
        foreach (int id in stored)
            if (_seen.Add(id) && !first) fresh.Add(id);
        return fresh;
    }
}
