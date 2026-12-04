using System;
using System.Collections.Generic;
using System.Linq;
using Stillwake.Content;
using Stillwake.Sim.Research;

namespace Stillwake.Game.Features.Research;

/// <summary>Whether a good is a kind of upgrade, bought step by step, or a lot of its own.</summary>
public enum MarketShelf
{
    Upgrades,
    Blueprints,
}

/// <summary>What a good's row says, from what the sim says of its steps.</summary>
public enum MarketTile
{
    /// <summary>Its next step can be bought.</summary>
    Affordable,

    /// <summary>Its next step cannot be bought now: the credits or a resource are short.</summary>
    Dear,

    /// <summary>Every step is bought: a blueprint owned, or a kind of upgrade bought out.</summary>
    Owned,
}

/// <summary>
/// A good on the market's terminal, one row (terminal-market): a kind of upgrade, its lots as the steps of one ladder, or a lot of its own.
/// Its id is the upgrade's kind or the lot's id.
/// </summary>
public sealed record MarketGood(string Id, MarketShelf Shelf, IReadOnlyList<TechNode> Steps);

/// <summary>A good as the sim has it now: what its row says, the step its button buys, how many of its steps are bought.</summary>
public readonly record struct MarketState(MarketTile Tile, TechNode? Next, int Bought, int Steps);

/// <summary>The market's goods, worked out from <c>Content.Research</c>, and what each one's row says.</summary>
public static class MarketGoods
{
    /// <summary>
    /// The goods of <paramref name="lots"/>, each kind of upgrade once with its lots in the order the list gives them, which is the order their prices
    /// rise in (<c>MarketGoodsTests</c>), then the other lots in the list's order.
    /// </summary>
    public static IReadOnlyList<MarketGood> Of(IEnumerable<TechNode> lots)
    {
        var steps = new Dictionary<string, List<TechNode>>(StringComparer.Ordinal);
        var kinds = new List<string>();
        var others = new List<MarketGood>();
        foreach (var lot in lots)
        {
            if (Upgrades.Of(lot.Id) is not { } upgrade)
            {
                others.Add(new MarketGood(lot.Id, MarketShelf.Blueprints, [lot]));
                continue;
            }
            if (!steps.TryGetValue(upgrade.Kind, out var ladder))
            {
                steps[upgrade.Kind] = ladder = [];
                kinds.Add(upgrade.Kind);
            }
            ladder.Add(lot);
        }
        return [.. kinds.Select(kind => new MarketGood(kind, MarketShelf.Upgrades, steps[kind])), .. others];
    }

    /// <summary>What <paramref name="good"/>'s row says, from whether each step is bought and why the next cannot be bought.</summary>
    public static MarketState StateOf(MarketGood good, Func<TechNode, bool> done, Func<TechNode, string?> problem)
    {
        int bought = 0;
        TechNode? next = null;
        foreach (var step in good.Steps)
        {
            if (done(step)) bought++;
            else next ??= step;
        }
        if (next == null) return new MarketState(MarketTile.Owned, null, bought, good.Steps.Count);
        return new MarketState(problem(next) == null ? MarketTile.Affordable : MarketTile.Dear, next, bought, good.Steps.Count);
    }

    /// <summary>
    /// Sold as a blueprint, the right to build or craft it: no upgrade, no gear sold a piece at a time, not the confiscated container.
    /// </summary>
    public static bool IsBlueprint(MarketGood good) => good.Shelf != MarketShelf.Upgrades && !ResearchModule.Repeats(good.Steps[0].Id);
}
