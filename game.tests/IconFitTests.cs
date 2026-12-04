using Stillwake.Game.Render;
using Xunit;

namespace Stillwake.Game.Tests;

/// <summary>A good's picture keeps its proportions in a square box: a wide blueprint thumbnail is never squashed.</summary>
public class IconFitTests
{
    [Fact]
    public void AWidePictureFillsTheWidthAndSitsInTheMiddle() =>
        Assert.Equal((10f, 25f, 20f, 10f), IconFit.Into(48, 24, 10, 20, 20, 20));

    [Fact]
    public void ATallPictureFillsTheHeightAndSitsInTheMiddle() =>
        Assert.Equal((15f, 20f, 10f, 20f), IconFit.Into(12, 24, 10, 20, 20, 20));

    [Fact]
    public void ASquarePictureFillsTheBox() =>
        Assert.Equal((10f, 20f, 20f, 20f), IconFit.Into(64, 64, 10, 20, 20, 20));
}
