using System;
using System.Linq;
using Stillwake.Game.Features.Backdrop;
using Xunit;

namespace Stillwake.Game.Tests;

/// <summary>Frost's glare noise (space-layers): a soft tile, 0 to 1, that repeats with no seam and has no hard edge anywhere.</summary>
public class GlareNoiseTests
{
    private static readonly float[] Tile = GlareNoise.Bake();
    private const int N = GlareNoise.Size;

    private static float At(int x, int y) => Tile[((y + N) % N) * N + (x + N) % N];

    [Fact]
    public void ItSpansZeroToOne()
    {
        Assert.Equal(N * N, Tile.Length);
        Assert.Equal(0f, Tile.Min());
        Assert.Equal(1f, Tile.Max());
    }

    [Fact]
    public void ItIsTheSameEveryBake() => Assert.Equal(Tile, GlareNoise.Bake());

    /// <summary>
    /// Neighbours never jump, across the tile's own seam either: the finest octave's cells are 8 pixels, so a step is at most a few
    /// hundredths. The shader's float hash it replaced jumped by up to 1 at its cells' edges, drawn as rectangles.
    /// </summary>
    [Fact]
    public void NeighboursNeverJumpAcrossCellsOrTheSeam()
    {
        float worst = 0;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                worst = Math.Max(worst, Math.Max(Math.Abs(At(x + 1, y) - At(x, y)), Math.Abs(At(x, y + 1) - At(x, y))));
        Assert.InRange(worst, 0.01f, 0.08f);
    }
}
