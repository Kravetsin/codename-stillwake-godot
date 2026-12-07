namespace Stillwake.Content;

/// <summary>
/// A layer of space (space-layers): its id, the altitude it starts at (<see cref="From"/>, in rows above the build zone's top while
/// the ship never climbs), and its <see cref="Degrees"/> set at altitude <see cref="At"/>.
/// </summary>
public sealed record SpaceLayer(string Id, int From, int Degrees, int At);

/// <summary>
/// Space split into layers stacked upward (space-layers), in order of <see cref="SpaceLayer.From"/>, the first holding every altitude
/// under the next: between two anchors the degrees run straight, and past the last they fall <paramref name="ColderBy"/> every
/// <paramref name="Every"/> rows, so cold, not a wall, is the ceiling.
/// </summary>
public sealed record Layering(IReadOnlyList<SpaceLayer> Layers, int ColderBy, int Every);

/// <summary>The ship's layers of space (space-layers): placeholders the user tunes in play. Their ids key the chips' drop tables.</summary>
public static class SpaceLayers
{
    /// <summary>The layers' ids: the starting one, the cold one, the coldest; <c>ember</c>, a hot one below, is reserved.</summary>
    public const string Home = "home", Rime = "rime", Frost = "frost";

    /// <summary>
    /// −100° at the zone's top (the hull's), some −116° at <c>rime</c>'s line; −150° at <c>rime</c>'s middle; −220° at 896; then 10° colder
    /// every 64 rows. <c>home</c> holds everything under the zone too.
    /// </summary>
    public static readonly Layering Ship = new(
        [
            new(Home, int.MinValue, Temperature.Hull, 0),
            new(Rime, 128, -150, 384),
            new(Frost, 640, -220, 896),
        ],
        ColderBy: 10, Every: 64);
}
