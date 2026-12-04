using System;
using System.Collections.Generic;
using System.Linq;
using Stillwake.Content;
using Stillwake.Game.Features.Research;
using Stillwake.Sim.Research;
using Xunit;

namespace Stillwake.Game.Tests;

/// <summary>The market's goods and what their rows on the terminal say (terminal-market).</summary>
public class MarketGoodsTests
{
    private static readonly IReadOnlyList<MarketGood> Goods = MarketGoods.Of(Content.Research.Nodes);

    private static MarketGood Good(string id) => Goods.Single(g => g.Id == id);

    /// <summary>What the sim says with <paramref name="bought"/> had and <paramref name="problem"/> the reason the next cannot be bought.</summary>
    private static MarketState State(string id, string[] bought, string? problem = null)
    {
        var had = new HashSet<string>(bought, StringComparer.Ordinal);
        return MarketGoods.StateOf(Good(id), n => had.Contains(n.Id), _ => problem);
    }

    [Fact]
    public void EachKindOfUpgradeIsOneGoodItsLotsInOrderThenTheRestInTheListsOrder()
    {
        Assert.Equal(["bag", "belt", "stim", "powerDriver", "heavyHelmet", "confiscated", "solarPanel", "salvageDrone", "plasmaCutter", "regenSuit"], Goods.Select(g => g.Id));
        Assert.Equal(Enumerable.Range(1, 11).Select(i => "bag" + i), Good("bag").Steps.Select(s => s.Id));
        Assert.Equal(MarketShelf.Upgrades, Good("belt").Shelf);
        Assert.Equal(MarketShelf.Blueprints, Good("solarPanel").Shelf);
        Assert.Equal(MarketShelf.Blueprints, Good("powerDriver").Shelf);
    }

    [Fact]
    public void EveryLaddersPriceRisesStepByStep()
    {
        foreach (var good in Goods.Where(g => g.Shelf == MarketShelf.Upgrades))
        {
            var prices = good.Steps.Select(Prices.Of).ToArray();
            Assert.True(prices.Zip(prices.Skip(1)).All(p => p.First < p.Second), $"{good.Id}: {string.Join(", ", prices)}");
        }
    }

    [Fact]
    public void ALadderOffersItsFirstStepNotBought() =>
        Assert.Equal(new MarketState(MarketTile.Affordable, Content.Research.Node("bag2"), 1, 11), State("bag", ["bag1"]));

    [Fact]
    public void ShortOfCreditsOrAResourceItIsDear()
    {
        Assert.Equal(MarketTile.Dear, State("bag", ["bag1"], "research.noCredits").Tile);
        Assert.Equal(MarketTile.Dear, State("heavyHelmet", [], "items.notEnough").Tile);
    }

    [Fact]
    public void BoughtOutItIsOwnedWithNothingNext()
    {
        Assert.Equal(new MarketState(MarketTile.Owned, null, 2, 2), State("belt", ["belt1", "belt2"]));
        Assert.Equal(MarketTile.Owned, State("solarPanel", ["solarPanel"]).Tile);
    }

    [Fact]
    public void AHoleInAnOldSavesLadderIsOfferedFirst()
    {
        var state = State("bag", ["bag1", "bag3"]);
        Assert.Equal("bag2", state.Next!.Id);
        Assert.Equal(2, state.Bought);
    }

    [Fact]
    public void ABlueprintIsNoUpgradeNoGearAndNotTheSeizedLot()
    {
        Assert.True(MarketGoods.IsBlueprint(Good("solarPanel")));
        Assert.False(MarketGoods.IsBlueprint(Good("bag")));
        Assert.False(MarketGoods.IsBlueprint(Good("heavyHelmet")));
        Assert.False(MarketGoods.IsBlueprint(Good(Content.Research.Confiscated)));
    }
}
