using Stillwake.Game.Features.Chips;
using Xunit;

namespace Stillwake.Game.Tests;

/// <summary>What the chip-board window decides itself (chip-board): where a dropped chip's trace leaves from, which chips fit a merge, and which drops are news.</summary>
public class ChipBoardTests
{
    private const double Core = 50, Chip = 20;

    [Fact]
    public void AChipDroppedNearTheProcessorTakesAPin()
    {
        Assert.True(ChipBoard.Source(0, 100, pinFree: true, Core, [(7, 0, 400)], Chip, out int? host));
        Assert.Null(host);
    }

    [Fact]
    public void AChipDroppedNearASeatedOneTakesItsTip()
    {
        Assert.True(ChipBoard.Source(0, 380, pinFree: true, Core, [(7, 0, 400), (8, 300, 300)], Chip, out int? host));
        Assert.Equal(7, host);
    }

    [Fact]
    public void WithNoFreePinOnlyATipIsLeft()
    {
        Assert.True(ChipBoard.Source(0, 60, pinFree: false, Core, [(7, 0, 400)], Chip, out int? host));
        Assert.Equal(7, host);
    }

    [Fact]
    public void ABranchWithNeitherHasNoSource()
    {
        Assert.False(ChipBoard.Source(0, 60, pinFree: false, Core, [], Chip, out int? host));
        Assert.Null(host);
    }

    [Fact]
    public void TheProcessorWinsATie()
    {
        // 150 from the middle less the core's 50, and 120 from the chip less its 20: both 100.
        Assert.True(ChipBoard.Source(0, 150, pinFree: true, Core, [(7, 0, 270)], Chip, out int? host));
        Assert.Null(host);
    }

    [Fact]
    public void AnyChipButAnOrganStartsAMerge()
    {
        Assert.True(ChipBoard.FitsMerge(living: false, organ: false, []));
        Assert.True(ChipBoard.FitsMerge(living: true, organ: false, []));
        Assert.False(ChipBoard.FitsMerge(living: false, organ: true, []));
    }

    [Fact]
    public void LivingChipsMergeOnlyWithLivingChips()
    {
        Assert.True(ChipBoard.FitsMerge(living: true, organ: false, [true, true]));
        Assert.False(ChipBoard.FitsMerge(living: false, organ: false, [true]));
        Assert.False(ChipBoard.FitsMerge(living: true, organ: false, [false, false]));
        Assert.True(ChipBoard.FitsMerge(living: false, organ: false, [false]));
    }

    [Fact]
    public void FourChipsFillAMerge()
    {
        Assert.True(ChipBoard.FitsMerge(living: false, organ: false, [false, false, false]));
        Assert.False(ChipBoard.FitsMerge(living: false, organ: false, [false, false, false, false]));
    }

    [Fact]
    public void AWorldsFirstReadRaisesNoNews()
    {
        var news = new ChipNews();
        Assert.Empty(news.Read(new object(), [1, 2, 3], []));
    }

    [Fact]
    public void AChipNewToTheTrayIsNewsOnce()
    {
        var (news, world) = (new ChipNews(), new object());
        news.Read(world, [1], []);
        Assert.Equal([2], news.Read(world, [1, 2], []));
        Assert.Empty(news.Read(world, [1, 2], []));
    }

    [Fact]
    public void AChipPulledBackFromTheBoardIsNoNews()
    {
        var (news, world) = (new ChipNews(), new object());
        news.Read(world, [], [5, 6]);
        Assert.Empty(news.Read(world, [5, 6], []));
    }

    [Fact]
    public void ALoadedWorldStartsAfresh()
    {
        var news = new ChipNews();
        news.Read(new object(), [1], []);
        Assert.Empty(news.Read(new object(), [1, 2], []));
    }
}
