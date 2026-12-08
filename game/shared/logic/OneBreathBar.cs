using System;

namespace Stillwake.Game.Shared;

/// <summary>
/// The air bar under One breath (keystone-socket, the pick «Тень на лёгких»): seated, the long bar holds a moment, greys and goes, and one
/// cold notch lights at the bar's start; taken out, the notch goes and the long bar comes back. Plain C#: read with the suit gauge's
/// timer, never every frame; stepped each frame.
/// </summary>
public sealed class OneBreathBar
{
    /// <summary>Seconds: the long bar held after the seat is read, then its change to the notch; after the keystone is out, the wait, then the way back.</summary>
    public const double Wait = 0.8, ToNotchS = 1.4, BackWait = 0.3, BackS = 1.3;

    /// <summary>The notch's length, block units: two of the long bar's units, so it reads as a mark, not as a crumb of air.</summary>
    public const float NotchLength = 12;

    private bool _read;
    private double _age = double.MaxValue;

    /// <summary>Whether One breath was seated at the last read.</summary>
    public bool Seated { get; private set; }

    /// <summary>Whether the long bar keeps its last read: under One breath the sim's air is one unit, which the notch shows.</summary>
    public bool Frozen => Seated;

    /// <summary>A read: One breath <paramref name="seated"/> or not. The first is shown at once, as a world loads.</summary>
    public void Read(bool seated)
    {
        if (!_read)
        {
            (_read, Seated) = (true, seated);
            return;
        }
        if (seated != Seated) (Seated, _age) = (seated, 0);
    }

    /// <summary>Moves it <paramref name="seconds"/> on.</summary>
    public void Step(double seconds)
    {
        if (_age < double.MaxValue) _age += Math.Max(0, seconds);
    }

    /// <summary>How visible the long bar is.</summary>
    public double LongAlpha => Seated ? 1 - Smooth((ToNotch - 0.3) / 0.5) : Smooth((Back - 0.3) / 0.7);

    /// <summary>How grey the long bar's light has gone.</summary>
    public double Grey => Seated ? Smooth(ToNotch / 0.4) : 0;

    /// <summary>How visible the notch is.</summary>
    public double Notch => Seated ? Smooth((ToNotch - 0.4) / 0.4) : 1 - Smooth(Back / 0.5);

    private double ToNotch => Smooth((_age - Wait) / ToNotchS);

    private double Back => Math.Clamp((_age - BackWait) / BackS, 0, 1);

    private static double Smooth(double s) => AirMotion.Smooth(s);
}
