namespace Stillwake.Game.Features.Backdrop;

/// <summary>
/// The soft value noise that stirs frost's glare (space-layers, «Блик»), baked once into a tile that repeats: three octaves of
/// <see cref="Cells"/> pixels a lattice cell, weighted as the page's, normalised to 0..1. Baked, not hashed per pixel in a shader:
/// a float hash of big coordinates broke at its cells' edges into hard rectangles.
/// </summary>
public static class GlareNoise
{
    /// <summary>The tile's side, in pixels of the noise.</summary>
    public const int Size = 256;

    /// <summary>Each octave's lattice cell in pixels, and its weight.</summary>
    private static readonly (int Cells, float Weight)[] Octaves = [(32, 0.5f), (16, 0.3f), (8, 0.2f)];

    /// <summary>The tile, row by row, each value 0 to 1: its last column and row run on into its first, so it repeats seamlessly.</summary>
    public static float[] Bake()
    {
        var values = new float[Size * Size];
        for (int o = 0; o < Octaves.Length; o++)
        {
            var (cells, weight) = Octaves[o];
            int period = Size / cells;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int ix = x / cells, iy = y / cells;
                    float fx = Smooth((x % cells) / (float)cells), fy = Smooth((y % cells) / (float)cells);
                    float a = Lattice(ix, iy, period, o), b = Lattice(ix + 1, iy, period, o);
                    float c = Lattice(ix, iy + 1, period, o), d = Lattice(ix + 1, iy + 1, period, o);
                    float top = a + (b - a) * fx, bottom = c + (d - c) * fx;
                    values[y * Size + x] += weight * (top + (bottom - top) * fy);
                }
        }
        float min = float.MaxValue, max = float.MinValue;
        foreach (float v in values) (min, max) = (System.Math.Min(min, v), System.Math.Max(max, v));
        for (int i = 0; i < values.Length; i++) values[i] = (values[i] - min) / (max - min);
        return values;
    }

    private static float Smooth(float f) => f * f * (3 - 2 * f);

    /// <summary>A lattice point's value, 0 to 1, wrapped at <paramref name="period"/> so the tile repeats: an exact integer hash.</summary>
    private static float Lattice(int x, int y, int period, int octave)
    {
        uint h = (uint)(x % period) * 0x8DA6B343u ^ (uint)(y % period) * 0xD8163841u ^ (uint)octave * 0xCB1AB31Fu;
        h ^= h >> 16;
        h *= 0x7FEB352Du;
        h ^= h >> 15;
        h *= 0x846CA68Bu;
        h ^= h >> 16;
        return (h & 0xFFFFFF) / (float)0xFFFFFF;
    }
}
