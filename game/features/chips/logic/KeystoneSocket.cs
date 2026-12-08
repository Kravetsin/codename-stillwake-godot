using System;

namespace Stillwake.Game.Features.Chips;

/// <summary>
/// The keystone socket as picked («Тень на лёгких», keystone-socket): where it sits on the processor's package, how a keystone sinks into
/// it, its light running under the glass to the lungs' pin, the lungs going dark, the glow while one waits in storage, and when the
/// seated chips' air numbers are struck. Plain C#: stepped by the board's window each frame from what its timer last read.
/// </summary>
public sealed class KeystoneSocket
{
    /// <summary>The socket's middle, board px from the processor's: the package's free corner between charge and satiety.</summary>
    public const float X = 78, Y = 78;
    /// <summary>The dotted diamond's half diagonal; the keystone's own; how near its middle a drop or a pull counts as on it.</summary>
    public const float Diamond = 26, Key = 21, Catch = Diamond + 8;
    /// <summary>Seconds: a keystone sinking in; pulled up out of it; the empty socket's glow coming and going.</summary>
    public const float SeatS = 1.6f, UnseatS = 0.3f, GlowInS = 0.8f, GlowOutS = 0.6f;
    /// <summary>Seconds: the strike drawn across an air number, after a seat and after a keystone is taken out.</summary>
    public const float StrikeS = 0.3f, StrikeAfterSeat = 0.8f, StrikeAfterOut = 0.3f;
    /// <summary>The glow's slow breath, seconds; the light running the path once lit, board px a second, and the gap between runs.</summary>
    public const float BreathS = 2.8f, RunSpeed = 60, RunGap = 120;

    private float _in, _out;

    /// <summary>How far a keystone has sunk in, 0 out to 1 seated: falls fast while the hand pulls it.</summary>
    public float Seat { get; private set; }

    /// <summary>How much the empty socket glows: while a keystone waits in storage.</summary>
    public float Glow { get; private set; }

    /// <summary>How far the seated chips' air numbers are struck through, 0 to 1.</summary>
    public float Strike { get; private set; }

    /// <summary>Whether nothing the still board draws is moving: the lungs and the strikes at rest.</summary>
    public bool Settled => Seat is 0 or 1 && Strike is 0 or 1;

    /// <summary>
    /// Moves it <paramref name="seconds"/> on: a keystone <paramref name="seated"/> (or just dropped on it), the hand
    /// <paramref name="pulled"/> on it, one <paramref name="stored"/> in storage.
    /// </summary>
    public void Step(float seconds, bool seated, bool pulled, bool stored)
    {
        float s = Math.Max(0, seconds);
        Seat = seated && !pulled ? Math.Min(1, Seat + (s / SeatS)) : Math.Max(0, Seat - (s / UnseatS));
        Glow = stored && !seated ? Math.Min(1, Glow + (s / GlowInS)) : Math.Max(0, Glow - (s / GlowOutS));
        (_in, _out) = seated ? (_in + s, 0f) : (0f, _out + s);
        if (seated && _in >= StrikeAfterSeat) Strike = Math.Min(1, Strike + (s / StrikeS));
        else if (!seated && _out >= StrikeAfterOut) Strike = Math.Max(0, Strike - (s / StrikeS));
    }

    /// <summary>At rest at once, as the sim holds it: a world read the first time.</summary>
    public void Settle(bool seated, bool stored)
    {
        Seat = Strike = seated ? 1 : 0;
        Glow = stored && !seated ? 1 : 0;
        (_in, _out) = seated ? (StrikeAfterSeat, 0f) : (0f, StrikeAfterOut);
    }

    /// <summary>The glow's breath at <paramref name="seconds"/> on the board's clock, 0.4 to 1.</summary>
    public static float Breath(double seconds) => 0.7f + (0.3f * (float)Math.Sin(seconds * Math.Tau / BreathS));

    /// <summary>How big the keystone is drawn as it sinks: a little over its size, settling in the first fifth of the seat.</summary>
    public static float Sink(float seat) => 1 + (0.08f * (1 - Smooth(seat / 0.2f)));

    /// <summary>How lit the keystone's exhale stroke is: after the first fifth of the seat.</summary>
    public static float Lit(float seat) => Clamp01((seat - 0.2f) / 0.2f);

    /// <summary>How much of the path under the glass the light has run.</summary>
    public static float Run(float seat) => Clamp01((seat - 0.2f) / 0.35f);

    /// <summary>How dark the lungs have gone: their trace, chip, twig and core on the die, once the light has reached them.</summary>
    public static float Dark(float seat) => Clamp01((seat - 0.55f) / 0.35f);

    /// <summary>
    /// The light's path under the package, board px from the processor's middle: out of the socket's near tip, along the bottom
    /// inside the rim, up the air side to the lungs' pin at <paramref name="pinY"/>.
    /// </summary>
    public static (float X, float Y)[] Path(float pinY) => [(62, 62), (42, 42), (-42, 42), (-42, pinY), (-47, pinY)];

    private static float Clamp01(float v) => Math.Clamp(v, 0, 1);

    private static float Smooth(float v)
    {
        v = Clamp01(v);
        return v * v * (3 - (2 * v));
    }
}
