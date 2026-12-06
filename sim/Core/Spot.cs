namespace Stillwake.Sim;

/// <summary>
/// A place in the plane in whole cells (space-layers): the grid's first cell is (0, 0), and spots go on past the grid every way,
/// negative left of it and above it, as far as <c>Space.Reach</c>. A cell is the grid's own index, valid only on the grid.
/// </summary>
public readonly record struct Spot(int X, int Y)
{
    /// <summary>
    /// <paramref name="a"/> divided by a positive <paramref name="b"/>, rounded down past zero too, as Math.floor does: the cell of a
    /// position in thousandths, or the column of a spot, left of and above the grid as well as on it. Never overflows.
    /// </summary>
    public static int Down(int a, int b)
    {
        int q = a / b;
        return a % b < 0 ? q - 1 : q;
    }
}
