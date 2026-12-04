using Xunit;
using static Stillwake.Game.I18n.En;
using Spec = Stillwake.Content;

namespace Stillwake.Game.Tests;

/// <summary>The tablet's and the market terminal's words: both keys named, every refusal said, every resource a lot asks named.</summary>
public class TechTreeTextTests
{
    [Fact]
    public void NamesBothKeysAndSaysEveryRefusal()
    {
        Assert.All((string[])["research.key", "research.marketKey"], key => Assert.True(Table.ContainsKey(key), key));
        string[] market = ["kind.upgrade", "kind.blueprint", "kind.gear", "kind.lot"];
        Assert.All([.. market.Select(m => "market." + m), "bought", "locked", "noCredits", "nothingToSell"], why => Assert.True(Table.ContainsKey($"research.{why}"), why));
        Assert.True(Table.ContainsKey("items.notEnough"));
    }

    [Fact]
    public void NamesEveryItemALotAsks()
    {
        Assert.All(Spec.Research.Nodes.SelectMany(n => n.Pay), p => Assert.True(Table.ContainsKey($"item.{p.Item}"), p.Item));
    }
}
