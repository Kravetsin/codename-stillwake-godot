namespace Stillwake.Content;

/// <summary>
/// A lot of the black market's terminal (terminal-market): it opens one blueprint, craft, upgrade or piece of gear, or the confiscated
/// container, bought with credits and a few resources from the buyer's bag and crates.
/// </summary>
/// <param name="Id">The one blueprint, craft, upgrade or gear it opens, named as <see cref="Research"/> says.</param>
/// <param name="Times">How many times its worth it costs in credits.</param>
/// <param name="Pay">The resources it costs beside its credits: none, one or two kinds.</param>
public sealed record TechNode(string Id, int Times, IReadOnlyList<(string Item, int Count)> Pay);

/// <summary>
/// Knowing blueprints and crafts (docs/decisions/2026-11-05-the-board.md). Blueprints are named as the build menu names their cards: a wall
/// or a back wall by its kind and material (<c>wallIron</c>, <c>backWallScrap</c>), anything else by the grid's name for it
/// (<c>floor</c>, <c>furnace</c>); a craft by the item it makes (<c>wire</c>). Each is understood by the rule, or bought at a
/// lot of <see cref="Nodes"/>. Cables are no blueprint and always known.
/// </summary>
public static class Research
{
    /// <summary>
    /// What the wreck knows from its start: nothing (docs/decisions/2026-11-05-the-board.md). A castaway writes down what they find, the first walls at
    /// the first chunk, and what the pod makes for nothing is understood on the first tick, having no part to wait for.
    /// </summary>
    public static readonly IReadOnlyList<string> StartKnown = [];

    /// <summary>The confiscated container: bought again and again, broken for a random lot (2026-11-08-mafia-deliveries).</summary>
    public const string Confiscated = "confiscated";

    /// <summary>What the confiscated container costs: parts of about that worth come out of it (its <c>Loot</c>).</summary>
    public const int ConfiscatedPrice = 1500;

    /// <summary>
    /// What the mafia sells as items, delivered, never as blueprints, and so never bought for good (2026-11-08-mafia-deliveries); the
    /// stimulant too (food-tuning).
    /// </summary>
    public static readonly IReadOnlyList<string> GearSold = ["powerDriver", "heavyHelmet", "plasmaCutter", "regenSuit", Foods.Stim];

    /// <summary>An upgrade: its price its own, and <paramref name="pay"/> beside it.</summary>
    private static TechNode Up(string id, params (string Item, int Count)[] pay) => new(id, 1, pay);

    /// <summary>
    /// Every lot of the market, all open from the start (terminal-market), in the order the terminal lists them: each kind of upgrade's
    /// steps in the order their prices rise. The resources are provisional, the toy's (toy/market-costs). The heavy helmet with the
    /// frames the jetpack is made of (2026-11-03-the-heavy-helmet); the regen suit eight times its worth (2026-11-03-the-regen-suit); gear
    /// delivered as items at the prices its blueprints had (2026-11-08-mafia-deliveries).
    /// </summary>
    public static readonly IReadOnlyList<TechNode> Nodes =
    [
        Up("bag1"),
        Up("bag2"),
        Up("bag3", ("iron", 5)),
        Up("bag4", ("iron", 5)),
        new(Foods.Stim, 2, []),
        Up("bag5", ("plate", 5)),
        Up("bag6", ("plate", 5)),
        Up("belt1", ("plate", 5)),
        new("powerDriver", 4, [("gear", 4)]),
        Up("bag7", ("glass", 3)),
        Up("bag8", ("glass", 3)),
        new("heavyHelmet", 4, [("frame", 3), ("glass", 2)]),
        new(Confiscated, 1, []),
        new("solarPanel", 5, [("circuit", 3)]),
        Up("bag9", ("circuit", 3)),
        new("salvageDrone", 3, [("coil", 3)]),
        new("plasmaCutter", 4, [("coil", 3), ("circuit", 2)]),
        Up("bag10", ("hide", 3)),
        Up("bag11", ("hide", 3)),
        Up("belt2", ("mica", 3)),
        new("regenSuit", 8, [("hide", 3), ("mica", 2)]),
    ];

    private static readonly Dictionary<string, TechNode> ById = Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);

    /// <summary>The lot named <paramref name="id"/>; null for none.</summary>
    public static TechNode? Node(string id) => ById.GetValueOrDefault(id);
}
