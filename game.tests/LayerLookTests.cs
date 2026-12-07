using System;
using System.Collections.Generic;
using System.Linq;
using Stillwake.Game.Features.Backdrop;
using Xunit;
using Spec = Stillwake.Content;

namespace Stillwake.Game.Tests;

/// <summary>
/// The backdrop's look by the camera's altitude (space-layers, «Блик»): today's at and under the zone's top, rime's at its anchor,
/// frost's at its own and above, smoothstepped between with no step.
/// </summary>
public class LayerLookTests
{
    private static readonly Spec.Layering Ship = Spec.SpaceLayers.Ship;

    private static SpaceLook At(float altitude) => LayerLook.At(Ship, altitude);

    /// <summary>Every part of a look as a number, colours a channel each.</summary>
    private static float[] Parts(SpaceLook l) =>
    [
        l.Space.R, l.Space.G, l.Space.B, l.Star.R, l.Star.G, l.Star.B, l.StarBright, l.StarShare, l.Wreck.R, l.Wreck.G, l.Wreck.B,
        l.Dust, l.DustColour.R, l.DustColour.G, l.DustColour.B, l.Glare, l.GlareColour.R, l.GlareColour.G, l.GlareColour.B,
    ];

    [Fact]
    public void AtAndUnderTheZonesTopItIsTodaysBackdropExactly()
    {
        foreach (float altitude in new[] { 0f, -0.5f, -1, -300, -100_000 })
            Assert.Equal(LayerLook.Today, At(altitude));
        // Today's as the backdrop draws it: project.godot's clear colour, the stars', the far wrecks' and the dust's own, no glare.
        Assert.Equal((Backdrop.Space, Backdrop.StarColour, Backdrop.WreckTint, Backdrop.DustColour), (LayerLook.Today.Space, LayerLook.Today.Star, LayerLook.Today.Wreck, LayerLook.Today.DustColour));
        Assert.Equal((1f, 1f, 1f, 0f), (LayerLook.Today.StarBright, LayerLook.Today.StarShare, LayerLook.Today.Dust, LayerLook.Today.Glare));
    }

    [Fact]
    public void AtTheLayersAnchorsItIsRimesThenFrostsAndFrostsAllTheWayUp()
    {
        Assert.Equal([0, 384, 896], Ship.Layers.Select(l => l.At));
        Assert.Equal(Ship.Layers.Count, LayerLook.Anchors.Length);
        Assert.Equal(LayerLook.Rime, At(384));
        foreach (float altitude in new[] { 896f, 900, 2000, 1_000_000 })
            Assert.Equal(LayerLook.Frost, At(altitude));
    }

    [Fact]
    public void ThePickedLooksNumbersAreTheGlarePages()
    {
        static (float, float, float) Rgb(int r, int g, int b) => (r / 255f, g / 255f, b / 255f);
        var (rime, frost) = (LayerLook.Rime, LayerLook.Frost);
        Assert.Equal((Rgb(5, 21, 28), Rgb(200, 236, 246), Rgb(34, 66, 76), Rgb(190, 222, 228)), (rime.Space, rime.Star, rime.Wreck, rime.DustColour));
        Assert.Equal((1f, 1f, 1f, 0f), (rime.StarBright, rime.StarShare, rime.Dust, rime.Glare));
        Assert.Equal((Rgb(38, 44, 52), Rgb(236, 240, 246), Rgb(20, 24, 30), Rgb(210, 214, 222), Rgb(150, 160, 172)),
            (frost.Space, frost.Star, frost.Wreck, frost.DustColour, frost.GlareColour));
        Assert.Equal((0.45f, 0.8f, 0.5f, 0.6f), (frost.StarBright, frost.StarShare, frost.Dust, frost.Glare));
        // The glare's colour waits at frost's below, so it never fades in from black.
        Assert.Equal(frost.GlareColour, LayerLook.Today.GlareColour);
    }

    [Fact]
    public void IsContinuousAtEveryAnchor()
    {
        foreach (var layer in Ship.Layers)
        {
            float[] below = Parts(At(layer.At - 0.01f)), at = Parts(At(layer.At)), above = Parts(At(layer.At + 0.01f));
            for (int i = 0; i < at.Length; i++)
            {
                Assert.True(Math.Abs(below[i] - at[i]) < 1e-4f, $"part {i} steps under {layer.At}");
                Assert.True(Math.Abs(above[i] - at[i]) < 1e-4f, $"part {i} steps over {layer.At}");
            }
        }
    }

    [Fact]
    public void EachPartMovesOneWayWithinASegmentEasedInAndOut()
    {
        var anchors = Ship.Layers.Select(l => (float)l.At).ToArray();
        for (int s = 0; s + 1 < anchors.Length; s++)
        {
            var steps = new List<float[]>();
            for (float a = anchors[s]; a <= anchors[s + 1]; a += 1) steps.Add(Parts(At(a)));
            for (int i = 0; i < steps[0].Length; i++)
            {
                int sign = Math.Sign(steps[^1][i] - steps[0][i]);
                for (int k = 1; k < steps.Count; k++)
                    Assert.True(sign * (steps[k][i] - steps[k - 1][i]) >= -1e-6f, $"part {i} turns back in segment {s} at {anchors[s] + k}");
            }
        }
        // Smoothstep: a quarter of the way up, about a sixth of the change (0.156), half way half.
        var (lo, hi) = (LayerLook.Rime.Space.G, LayerLook.Frost.Space.G);
        Assert.Equal(lo + (hi - lo) * 0.15625f, At(384 + 128).Space.G, 4);
        Assert.Equal(lo + (hi - lo) * 0.5f, At(640).Space.G, 4);
    }
}
