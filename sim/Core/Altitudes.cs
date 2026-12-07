using Stillwake.Content;

namespace Stillwake.Sim;

/// <summary>
/// Layers of space (space-layers): which one an altitude is in, and its degrees there. Altitudes come from Grid's
/// <c>AltitudeOf</c>, the one place a spot becomes one.
/// </summary>
public static class Altitudes
{
    /// <summary>The layer at <paramref name="altitude"/>: the last whose <see cref="SpaceLayer.From"/> is at or under it, the first under every one's.</summary>
    public static SpaceLayer LayerAt(Layering layering, int altitude)
    {
        var all = layering.Layers;
        var layer = all[0];
        for (int i = 1; i < all.Count && all[i].From <= altitude; i++) layer = all[i];
        return layer;
    }

    /// <summary>
    /// The degrees at <paramref name="altitude"/>: the first anchor's under it, straight between two anchors, and past the last
    /// <see cref="Layering.ColderBy"/> colder every <see cref="Layering.Every"/> rows; rounded toward the warmer, no step at a layer's line.
    /// </summary>
    public static int DegreesAt(Layering layering, int altitude)
    {
        var all = layering.Layers;
        if (altitude <= all[0].At) return all[0].Degrees;
        for (int i = 1; i < all.Count; i++)
        {
            var (low, high) = (all[i - 1], all[i]);
            if (altitude <= high.At) return low.Degrees + Warmer((long)(high.Degrees - low.Degrees) * (altitude - low.At), high.At - low.At);
        }
        var last = all[^1];
        return last.Degrees + Warmer(-(long)layering.ColderBy * (altitude - last.At), layering.Every);
    }

    /// <summary><paramref name="n"/> over <paramref name="d"/>, a positive span, rounded up: toward the warmer.</summary>
    private static int Warmer(long n, int d) => (int)(n >= 0 ? (n + d - 1) / d : n / d);
}
