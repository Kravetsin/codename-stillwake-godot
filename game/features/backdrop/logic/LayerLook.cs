using Stillwake.Content;

namespace Stillwake.Game.Features.Backdrop;

/// <summary>
/// How space's backdrop looks at one altitude (space-layers, «Блик» picked on the tint page): space's colour, the stars' colour,
/// brightness and the share of them shown (the dimmest go first), the far wrecks' colour, the dust's amount and colour, and a
/// pale glare falling from the top of the screen. Colours are 0 to 1 a channel.
/// </summary>
public readonly record struct SpaceLook(
    (float R, float G, float B) Space, (float R, float G, float B) Star, float StarBright, float StarShare,
    (float R, float G, float B) Wreck, float Dust, (float R, float G, float B) DustColour, float Glare, (float R, float G, float B) GlareColour);

/// <summary>
/// The backdrop's look by the camera's altitude (space-layers): today's at the zone's top and below, rime's at its anchor, frost's
/// at its anchor and above, eased between by smoothstep, so climbing has no step. The anchors are the layers' own (<c>SpaceLayer.At</c>).
/// </summary>
public static class LayerLook
{
    private static (float, float, float) Rgb(int r, int g, int b) => (r / 255f, g / 255f, b / 255f);

    /// <summary>The glare's colour, frost's, taken before it shows so it never fades in from black.</summary>
    private static readonly (float, float, float) Silver = Rgb(150, 160, 172);

    /// <summary>Today's backdrop, as <c>Stars</c>, <c>FarWrecks</c> and <c>Dust</c> draw it: the look at home.</summary>
    public static readonly SpaceLook Today = new(Game.Backdrop.Space, Game.Backdrop.StarColour, 1, 1,
        Game.Backdrop.WreckTint, 1, Game.Backdrop.DustColour, 0, Silver);

    /// <summary>Rime's: a dark cold teal, the stars, wrecks and dust turned toward it.</summary>
    public static readonly SpaceLook Rime = Today with
    {
        Space = Rgb(5, 21, 28),
        Star = Rgb(200, 236, 246),
        Wreck = Rgb(34, 66, 76),
        DustColour = Rgb(190, 222, 228),
    };

    /// <summary>Frost's: a silver glare from above that dims the stars and leaves the far wrecks as silhouettes.</summary>
    public static readonly SpaceLook Frost = Today with
    {
        Space = Rgb(38, 44, 52),
        Star = Rgb(236, 240, 246),
        StarBright = 0.45f,
        StarShare = 0.8f,
        Glare = 0.6f,
        GlareColour = Silver,
        Wreck = Rgb(20, 24, 30),
        Dust = 0.5f,
        DustColour = Rgb(210, 214, 222),
    };

    /// <summary>The looks at the layers' anchors, in the layers' order: home's, rime's, frost's.</summary>
    public static readonly SpaceLook[] Anchors = [Today, Rime, Frost];

    /// <summary>
    /// The look at <paramref name="altitude"/>, rows above the build zone's top: the first anchor's at or under its altitude, the
    /// last's at or over its, and between two smoothstepped from one to the next.
    /// </summary>
    public static SpaceLook At(Layering layering, float altitude)
    {
        var layers = layering.Layers;
        if (altitude <= layers[0].At) return Anchors[0];
        for (int i = 1; i < layers.Count; i++)
            if (altitude < layers[i].At)
            {
                float u = (altitude - layers[i - 1].At) / (layers[i].At - layers[i - 1].At);
                return Mix(Anchors[i - 1], Anchors[i], u * u * (3 - 2 * u));
            }
        return Anchors[layers.Count - 1];
    }

    /// <summary><paramref name="a"/> turned <paramref name="k"/> of the way to <paramref name="b"/>, every part alike.</summary>
    public static SpaceLook Mix(SpaceLook a, SpaceLook b, float k) => new(
        Mix(a.Space, b.Space, k), Mix(a.Star, b.Star, k), Lerp(a.StarBright, b.StarBright, k), Lerp(a.StarShare, b.StarShare, k),
        Mix(a.Wreck, b.Wreck, k), Lerp(a.Dust, b.Dust, k), Mix(a.DustColour, b.DustColour, k), Lerp(a.Glare, b.Glare, k),
        Mix(a.GlareColour, b.GlareColour, k));

    private static float Lerp(float a, float b, float k) => a + (b - a) * k;

    private static (float R, float G, float B) Mix((float R, float G, float B) a, (float R, float G, float B) b, float k) =>
        (Lerp(a.R, b.R, k), Lerp(a.G, b.G, k), Lerp(a.B, b.B, k));
}
