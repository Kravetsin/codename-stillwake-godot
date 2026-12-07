namespace Stillwake.Content;

/// <summary>
/// The grid of every new ship world, in cells: its build zone (0048) and <see cref="Rim"/> cells round it every way, the only
/// cells stored. Space goes on past it with no edge (open-space); older worlds keep the 2048×1024 grid they were saved with.
/// </summary>
public static class World
{
    public const int ZoneWidth = 1024;
    public const int ZoneHeight = 512;

    /// <summary>The cells of grid round the build zone every way: room for what stands at the zone's edge to be seen and walked round.</summary>
    public const int Rim = 64;

    public const int Width = ZoneWidth + 2 * Rim;
    public const int Height = ZoneHeight + 2 * Rim;
}
