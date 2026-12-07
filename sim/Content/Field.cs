namespace Stillwake.Content;

/// <summary>
/// The field round the build zone (0048): out to <see cref="Margin"/> cells past the zone's edge space cools from
/// <c>Temperature.Hull</c> to <c>Temperature.Space</c>, and past it on to <c>Temperature.Deep</c> <see cref="Deep"/> cells
/// further (body-temperature). By the ship only under the zone: above it the layers of space decide (<see cref="SpaceLayers"/>),
/// and sideways nothing does.
/// </summary>
public static class Field
{
    /// <summary>How far past the build zone the field reaches, in cells, every way.</summary>
    public const int Margin = 128;

    /// <summary>
    /// How far past the field's line space cools on to <c>Temperature.Deep</c>, in cells: <c>X</c> across, <c>Y</c> up and down.
    /// The spans from the field's line to the edge of a 2048×1024 world, where the deep was measured before space opened, so a
    /// grid of any size reads the same degrees at the same place.
    /// </summary>
    public static readonly HalfBox Deep = new(384, 128);
}
