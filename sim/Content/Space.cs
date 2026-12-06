namespace Stillwake.Content;

/// <summary>Space round the ship, a plane with no edge (space-layers).</summary>
public static class Space
{
    /// <summary>
    /// How far past the grid a spot may be, in cells, every way: the integers' one limit, some 9 hours of straight flight. A
    /// place sent past it is clamped to it; times a thousand it still fits an int.
    /// </summary>
    public const int Reach = 1_000_000;
}
