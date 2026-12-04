using Stillwake.Content;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Items;
using Stillwake.Sim.Knowledge;

namespace Stillwake.Sim.Research;

/// <summary>A blueprint or a craft as the world knows it: what it costs, and whether it is known.</summary>
/// <param name="Placement">What a blueprint places; null for a craft, named by the item it makes.</param>
public sealed record Recipe(string Id, Placement? Placement, IReadOnlyList<(string Item, int Count)> Cost, bool Known);

/// <summary>Buys the market's lot <paramref name="Block"/> from anywhere: the ship's credits and its resources from the sender's bag, then the crates.</summary>
public sealed record BuyBlock(string Block) : Command;

/// <summary>Sells up to <c>Count</c> of <c>Item</c> from the sender's bag, then the crates, paid at once (terminal-market).</summary>
public sealed record SellStock(string Item, int Count) : Command;

/// <summary>What the rule grants by: a thing, its parts, and for a craft the machines that make it; null for a blueprint.</summary>
internal sealed record Walkable(string Id, string[] Parts, string[]? Stations);

/// <summary>
/// The research slice: empty, as what is known and earned is the world's <c>Knowledge</c>. Public so modules can be
/// typed by it.
/// </summary>
public sealed class ResearchState;

/// <summary>What any module may read of the research.</summary>
public interface IResearchQueries
{
    /// <summary>Whether any player knows the blueprint, craft or upgrade <paramref name="id"/>: what the ship's machines and the world's events go by.</summary>
    bool KnowsAny(string id);
    /// <summary>Whether <paramref name="peer"/> may use <paramref name="placement"/>'s blueprint: known to them, or every one in its creative mode.</summary>
    bool Knows(int peer, Placement placement);
    /// <summary>Whether <paramref name="peer"/> may use the blueprint or craft <paramref name="id"/>: known to them, or every one in its creative mode.</summary>
    bool Knows(int peer, string id);
    /// <summary>Every blueprint, then every craft, as <paramref name="peer"/> knows it now.</summary>
    IReadOnlyList<Recipe> Recipes(int peer);
    /// <summary>The ship's credits.</summary>
    int Credits { get; }
    /// <summary>
    /// Whether lot <paramref name="node"/> is done for <paramref name="peer"/>: bought by the crew, all it opens known or on its way
    /// (2026-11-08-mafia-deliveries); every one in their creative mode. Never gear or the confiscated container.
    /// </summary>
    bool Done(int peer, TechNode node);

    /// <summary>Why <paramref name="peer"/> cannot buy lot <paramref name="block"/> now; null when it can.</summary>
    string? BuyProblem(TechNode block, int peer);
}

/// <summary>
/// Knowing blueprints and crafts (docs/decisions/2026-11-05-the-board.md): what the world knows, what the rule grants it, and the market's terminal
/// it buys more from and sells to (terminal-market). The state is the world's <c>Knowledge</c>; research holds the rules.
/// </summary>
public sealed class ResearchModule : Module<ResearchState>, IResearchQueries
{
    /// <summary>Every blueprint, then every craft: its id, what it places, its cost.</summary>
    private static readonly IReadOnlyList<(string Id, Placement? Placement, IReadOnlyList<(string Item, int Count)> Cost)> Every =
    [
        .. Research.Blueprints.All.Select(b => (b.Id, (Placement?)b.Placement, b.Cost)),
        .. Content.Crafts.All.Select(c => (c.Item, (Placement?)null, c.Cost)),
    ];

    /// <summary>The id of every blueprint, then every craft, then every upgrade: what a map with no <c>Layout.Known</c> is granted (<c>Knowledge</c>).</summary>
    public static readonly IReadOnlyList<string> Ids = [.. Every.Select(e => e.Id), .. Content.Upgrades.All.Select(u => u.Id)];

    /// <summary>
    /// What the rule walks: every blueprint and craft in <see cref="Every"/>'s order, but what only the market opens. Upgrades are no recipes.
    /// A part every hero comes aboard with (<see cref="Content.Inventory.Kit"/>, the drone's core) waits for nothing.
    /// </summary>
    internal static readonly Walkable[] Walked =
    [
        .. Every.Where(e => Content.Research.Node(e.Id) is null).Select(e => new Walkable(
            e.Id,
            [.. e.Cost.Select(c => c.Item).Where(item => !Content.Inventory.Kit.Any(k => k.Item == item))],
            e.Placement != null ? null : [.. Content.Stations.All.Where(s => s.Rows.Any(r => r.Contains(e.Id))).Select(s => s.Machine)])),
    ];

    private readonly IGridQueries _grid;
    private readonly IItemsQueries _items;
    private readonly IItemsOps _itemsOps;
    private readonly IKnowledgeQueries _knowledge;
    private readonly IKnowledgeOps _knowledgeOps;
    private int _knowledgeSeen = -1, _gridSeen = -1;

    public override string Id => "research";

    public ResearchModule(IGridQueries grid, IItemsQueries items, IItemsOps itemsOps, IKnowledgeQueries knowledge, IKnowledgeOps knowledgeOps)
    {
        _grid = grid;
        _items = items;
        _itemsOps = itemsOps;
        _knowledge = knowledge;
        _knowledgeOps = knowledgeOps;
        Handles<BuyBlock>(c => BuyProblem(c), Apply);
        Handles<SellStock>(SellProblem, Sell);
        System(Phase.Derivation, Walk);
    }

    protected override ResearchState Init(Layout layout) => new();

    public override void Rebuild()
    {
        _knowledgeSeen = -1;
        _gridSeen = -1;
    }

    /// <summary>
    /// Grants what the rule allows (docs/decisions/2026-11-05-the-board.md), when a count or the grid has moved. One pass is enough: the rule reads
    /// counts and the grid, never what is granted, and a loaded world walks on its first tick, so it matches one that kept running.
    /// </summary>
    internal void Walk()
    {
        if (_knowledge.Version == _knowledgeSeen && _grid.Version == _gridSeen) return;
        // Each player understands from what they have held (own-knowledge); a grant moves the version, so the next tick walks once more, finding nothing.
        var learners = _knowledge.Learners;
        for (int p = 0; p < learners.Count; p++)
        {
            int peer = learners[p];
            for (int i = 0; i < Walked.Length; i++)
                if (!_knowledge.Knows(peer, Walked[i].Id) && Understood(peer, Walked[i])) _knowledgeOps.Grant(peer, Walked[i].Id);
        }
        _knowledgeSeen = _knowledge.Version;
        _gridSeen = _grid.Version;
    }

    /// <summary>Whether <paramref name="peer"/> has held each part of <paramref name="thing"/> and, for a craft, a machine that makes it stands on this surface.</summary>
    private bool Understood(int peer, Walkable thing)
    {
        for (int i = 0; i < thing.Parts.Length; i++)
            if (!_knowledge.HasFound(peer, thing.Parts[i])) return false;
        if (thing.Stations is not { } stations) return true;
        for (int i = 0; i < stations.Length; i++)
            if (_grid.MachinesOf(stations[i]).Count > 0) return true;
        return false;
    }

    // Queries.

    public bool KnowsAny(string id) => _knowledge.KnowsAny(id);

    public bool Knows(int peer, Placement placement) => Knows(peer, Research.Blueprints.Of(placement));

    public bool Knows(int peer, string id) => _items.Creative(peer) || _knowledge.Knows(peer, id);

    public IReadOnlyList<Recipe> Recipes(int peer) => Every.Select(e => new Recipe(e.Id, e.Placement, e.Cost, Knows(peer, e.Id))).ToList();

    public int Credits => _knowledge.Credits;

    public bool Done(int peer, TechNode node) => _items.Creative(peer) || Bought(node);

    /// <summary>Done, creative mode aside: the crew's purchase, known to everyone or on its way; never a lot that repeats.</summary>
    private bool Bought(TechNode node) => !Repeats(node.Id) && (_knowledge.Granted(node.Id) || _knowledge.InFlight(node.Id));

    /// <summary>Whether <paramref name="good"/> is sold again and again: gear, one to a hero, and the confiscated container.</summary>
    public static bool Repeats(string good) => good == Content.Research.Confiscated || Content.Research.GearSold.Contains(good, StringComparer.Ordinal);

    public string? BuyProblem(TechNode block, int peer)
    {
        if (Bought(block)) return "research.bought";
        if (Prices.Of(block) > _knowledge.Credits) return "research.noCredits";
        return _items.ShortOfStock(peer, block.Pay);
    }

    // Commands.

    private string? BuyProblem(BuyBlock c) => Content.Research.Node(c.Block) is { } block ? BuyProblem(block, c.From) : "research.locked";

    /// <summary>The credits leave, then the resources, the bag's before the crates'; a creative buyer pays credits alone, as <c>TakeStock</c> takes nothing of it.</summary>
    private void Apply(BuyBlock c)
    {
        var block = Content.Research.Node(c.Block)!;
        _knowledgeOps.Spend(Prices.Of(block));
        _itemsOps.TakeStock(c.From, block.Pay);
        // Granted to the crew only when its piece is caught or broken (2026-11-08-mafia-deliveries).
        _knowledgeOps.Deliver(block.Id);
    }

    /// <summary>
    /// Refused with none asked, an item the terminal never buys (gear, tools, toys: no <c>Market.PriceOf</c>), or none really held: a
    /// creative sender sells only what it holds.
    /// </summary>
    private string? SellProblem(SellStock c)
    {
        bool held = _items.StockTotals(c.From).Any(t => t.Item == c.Item && t.Count > 0);
        return c.Count < 1 || Market.PriceOf(c.Item) == null || !held ? "research.nothingToSell" : null;
    }

    /// <summary>Takes up to the count asked of what is held and earns its price for each taken, at once.</summary>
    private void Sell(SellStock c)
    {
        int taken = _itemsOps.TakeHeld(c.From, c.Item, c.Count);
        _knowledgeOps.Earn((long)taken * Market.PriceOf(c.Item)!.Value);
    }

    /// <summary>Buys at any lot and sells any item now and then, refused ones too.</summary>
    public override Command? Fuzz(Rng rng, int from)
    {
        if (rng.Below(8) != 0) return null;
        if (rng.Below(2) == 0)
        {
            var nodes = Content.Research.Nodes;
            return new BuyBlock(nodes[(int)rng.Below((uint)nodes.Count)].Id) { From = from };
        }
        var items = Content.Items.All;
        return new SellStock(items[(int)rng.Below((uint)items.Count)].Id, (int)rng.Below(21)) { From = from };
    }
}
