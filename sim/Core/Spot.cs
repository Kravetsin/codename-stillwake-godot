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

    /// <summary>The spot under the point (<paramref name="x"/>, <paramref name="y"/>) in thousandths of a cell (<see cref="Rays.Cell"/>), rounded down.</summary>
    public static Spot Under(int x, int y) => new(Down(x, Rays.Cell), Down(y, Rays.Cell));

    /// <summary>
    /// This spot clamped to <c>Space.Reach</c> past a grid <paramref name="width"/> by <paramref name="height"/> cells every way: where a hero
    /// entered here is held, so a client reporting a body past it compares the same spot.
    /// </summary>
    public Spot Reached(int width, int height) =>
        new(Math.Clamp(X, -Content.Space.Reach, width - 1 + Content.Space.Reach), Math.Clamp(Y, -Content.Space.Reach, height - 1 + Content.Space.Reach));
}
