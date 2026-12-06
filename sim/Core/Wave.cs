using Stillwake.Content;

namespace Stillwake.Sim;

/// <summary>
/// A blast spreading from a spot as a wave, cheapest way first (2026-10-29-meteor-wave, round-blasts): a meteor's and a blasting
/// charge's (blasting-charge). A spot costs <see cref="Damage.Step"/> and what its caller says entering it costs more, times the
/// length of the step to it: <see cref="Straight"/> to a side, up or down, <see cref="Aslant"/> aslant, so the wave keeps round in
/// even ground as in the open. Past the charge, or farther than <c>most</c> cells from where it starts, it is not reached. It
/// spreads in the plane, in a box round its start, on the grid or past it (space-layers): what a place past the grid costs is its
/// caller's word. Whole numbers and buckets by cost, so every peer finds the same spots in the same order. One per module, its
/// buffers kept between blasts.
/// </summary>
public sealed class Wave
{
    /// <summary>A step's length, in fifths of a cell: 5 to a side, up or down, 7 aslant (7/5 ≈ √2), what a cell's cost is multiplied by.</summary>
    public const int Straight = 5, Aslant = 7;

    private int[] _spent = [], _left = [];
    private List<Spot>[] _byCost = [];
    private readonly List<Spot> _unpaid = [];

    /// <summary>
    /// Spreads from <paramref name="start"/>, reached at <paramref name="first"/>, with <paramref name="charge"/> to spend, within
    /// <paramref name="most"/> cells of it; costs in a straight step's units, as callers count them. <paramref name="enter"/> says what
    /// entering a neighbour costs besides the step, or null where the wave stops; <paramref name="reached"/> hears each spot once, in
    /// rising cost (ties in the order found), with what reaching it cost, rounded up: an aslant step costs 7/5 of a straight one.
    /// <paramref name="unpaid"/>, after, hears each spot the wave came to the edge of but could not pay to enter, by row then column,
    /// once, with the most left for it on its cheapest way there once the step is paid, in the units of its entry cost, rounded down,
    /// when that is at least 1 (unified-damage): what a burst cracks it by. A start dearer than the charge hears the whole charge.
    /// </summary>
    public void Spread(Spot start, int first, int charge, int most, Func<Spot, int?> enter, Action<Spot, int> reached,
        Action<Spot, int>? unpaid = null)
    {
        if (first > charge)
        {
            if (charge >= 1) unpaid?.Invoke(start, charge);
            return;
        }
        int side = 2 * most + 1, cx = start.X, cy = start.Y, budget = charge * Straight;
        if (_spent.Length < side * side) (_spent, _left) = (new int[side * side], new int[side * side]);
        Array.Fill(_spent, int.MaxValue, 0, side * side);
        Array.Fill(_left, 0, 0, side * side);
        _unpaid.Clear();
        if (_byCost.Length < budget + 1) _byCost = [.. Enumerable.Range(0, budget + 1).Select(_ => new List<Spot>())];
        foreach (var bucket in _byCost) bucket.Clear();
        int Box(Spot at) => (at.Y - cy + most) * side + at.X - cx + most;
        _spent[Box(start)] = first * Straight;
        _byCost[first * Straight].Add(start);
        for (int cost = first * Straight; cost <= budget; cost++)
            for (int i = 0; i < _byCost[cost].Count; i++)
            {
                var at = _byCost[cost][i];
                if (_spent[Box(at)] != cost) continue;
                reached(at, (cost + Straight - 1) / Straight);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var next = new Spot(at.X + dx, at.Y + dy);
                        if (dx == 0 && dy == 0) continue;
                        if ((long)(next.X - cx) * (next.X - cx) + (long)(next.Y - cy) * (next.Y - cy) > (long)most * most) continue;
                        if (enter(next) is not int more) continue;
                        int length = dx != 0 && dy != 0 ? Aslant : Straight, to = cost + length * (Damage.Step + more);
                        if (to > budget)
                        {
                            // Clamped first, so a step dearer than what is left never divides a negative.
                            if (unpaid != null) Owe(Box(next), next, Math.Max(0, budget - cost - length * Damage.Step) / length);
                            continue;
                        }
                        if (to >= _spent[Box(next)]) continue;
                        _spent[Box(next)] = to;
                        _byCost[to].Add(next);
                    }
            }
        if (unpaid == null) return;
        // By row then column: on the grid, ascending by cell.
        _unpaid.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        foreach (var at in _unpaid)
            if (_spent[Box(at)] == int.MaxValue) unpaid(at, _left[Box(at)]);
    }

    /// <summary>Keeps <paramref name="left"/> for <paramref name="at"/>, at <paramref name="box"/> in the buffers, if at least 1 and the most yet.</summary>
    private void Owe(int box, Spot at, int left)
    {
        if (left < 1) return;
        if (_left[box] == 0) _unpaid.Add(at);
        _left[box] = Math.Max(_left[box], left);
    }
}
