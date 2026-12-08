using Stillwake.Game.Features.Chips;
using Stillwake.Game.Shared;
using Xunit;

namespace Stillwake.Game.Tests;

/// <summary>
/// The keystone socket and the air bar under One breath as «Тень на лёгких» has them: the seat, its light and the lungs going dark,
/// the glow while a keystone waits, the strike over air numbers, the long bar giving way to one notch and coming back.
/// </summary>
public class KeystoneSocketTests
{
    private static void Run(KeystoneSocket s, float seconds, bool seated, bool pulled = false, bool stored = false)
    {
        for (float t = 0; t < seconds - 1e-4f; t += 0.01f) s.Step(0.01f, seated, pulled, stored);
    }

    private static void Run(OneBreathBar b, double seconds)
    {
        for (double t = 0; t < seconds - 1e-6; t += 0.01) b.Step(0.01);
    }

    [Fact]
    public void AKeystoneSinksInOverTheSeatAndTheLungsGoDarkOnlyOnceTheLightHasRun()
    {
        var s = new KeystoneSocket();
        Run(s, 0.8f, seated: true);
        Assert.Equal(0.5f, s.Seat, 2);
        Assert.Equal(0, KeystoneSocket.Dark(s.Seat));
        Assert.True(KeystoneSocket.Run(s.Seat) > 0.8f);
        Run(s, 0.8f, seated: true);
        Assert.Equal(1, s.Seat);
        Assert.Equal(1, KeystoneSocket.Dark(s.Seat));
        Assert.Equal(1, KeystoneSocket.Lit(s.Seat));
        Assert.Equal(1, KeystoneSocket.Sink(s.Seat));
    }

    [Fact]
    public void PulledItComesUpFastAndTheLungsComeBack()
    {
        var s = new KeystoneSocket();
        s.Settle(seated: true, stored: false);
        Run(s, KeystoneSocket.UnseatS, seated: true, pulled: true);
        Assert.Equal(0, s.Seat, 3);
        Assert.Equal(0, KeystoneSocket.Dark(s.Seat));
        Run(s, KeystoneSocket.SeatS, seated: true);
        Assert.Equal(1, s.Seat);
    }

    [Fact]
    public void TheEmptySocketGlowsOnlyWhileAKeystoneWaitsInStorage()
    {
        var s = new KeystoneSocket();
        Run(s, 1, seated: false, stored: false);
        Assert.Equal(0, s.Glow);
        Run(s, KeystoneSocket.GlowInS, seated: false, stored: true);
        Assert.Equal(1, s.Glow, 3);
        Run(s, KeystoneSocket.GlowOutS, seated: true, stored: false);
        Assert.Equal(0, s.Glow, 3);
    }

    [Fact]
    public void AirNumbersAreStruckWithTheNotchAndUnstruckAfterTheKeystoneIsOut()
    {
        var s = new KeystoneSocket();
        Run(s, KeystoneSocket.StrikeAfterSeat - 0.02f, seated: true);
        Assert.Equal(0, s.Strike);
        Run(s, 0.02f + KeystoneSocket.StrikeS, seated: true);
        Assert.Equal(1, s.Strike, 3);
        Run(s, KeystoneSocket.StrikeAfterOut - 0.02f, seated: false);
        Assert.Equal(1, s.Strike, 3);
        Run(s, 0.02f + KeystoneSocket.StrikeS, seated: false);
        Assert.Equal(0, s.Strike, 3);
        Assert.True(s.Settled);
    }

    [Fact]
    public void ThePathEndsAtTheLungsPinInsideTheRim()
    {
        var path = KeystoneSocket.Path(-12);
        Assert.Equal((-47f, -12f), path[^1]);
        foreach (var (x, y) in path[1..]) Assert.True(System.Math.Max(System.Math.Abs(x), System.Math.Abs(y)) < 50);
    }

    [Fact]
    public void AWorldLoadedWithOneBreathShowsTheNotchAtOnce()
    {
        var b = new OneBreathBar();
        b.Read(true);
        Assert.Equal(1, b.Notch);
        Assert.Equal(0, b.LongAlpha);
        Assert.True(b.Frozen);
    }

    [Fact]
    public void SeatedTheLongBarHoldsThenGreysAndGivesWayToTheNotch()
    {
        var b = new OneBreathBar();
        b.Read(false);
        b.Read(true);
        Run(b, OneBreathBar.Wait - 0.02);
        Assert.Equal(1, b.LongAlpha);
        Assert.Equal(0, b.Grey);
        Assert.Equal(0, b.Notch);
        Run(b, 0.02 + OneBreathBar.ToNotchS);
        Assert.Equal(0, b.LongAlpha, 3);
        Assert.Equal(1, b.Grey, 3);
        Assert.Equal(1, b.Notch, 3);
    }

    [Fact]
    public void TakenOutTheNotchGoesAndTheLongBarComesBack()
    {
        var b = new OneBreathBar();
        b.Read(true);
        b.Read(false);
        Assert.False(b.Frozen);
        Assert.Equal(1, b.Notch);
        Assert.Equal(0, b.LongAlpha);
        Run(b, OneBreathBar.BackWait + OneBreathBar.BackS);
        Assert.Equal(0, b.Notch, 3);
        Assert.Equal(1, b.LongAlpha, 3);
        Assert.Equal(0, b.Grey);
    }
}
