namespace Stillwake.Content;

/// <summary>An upgrade bought on the tree (2026-10-30-room-upgrades): one more step of its <c>Kind</c> for the whole crew, a slot, for <c>Credits</c>.</summary>
public sealed record Upgrade(string Id, string Kind, int Credits);

/// <summary>What the credits can buy besides blueprints: more room. Each is a lot of <see cref="Research.Nodes"/>, granted as a blueprint is.</summary>
public static class Upgrades
{
    public const string Bag = "bag", Belt = "belt";

    public static readonly IReadOnlyList<Upgrade> All =
    [
        new("bag1", Bag, 200),
        new("bag2", Bag, 300),
        new("bag3", Bag, 500),
        new("bag4", Bag, 800),
        new("bag5", Bag, 1200),
        new("bag6", Bag, 1800),
        new("bag7", Bag, 2500),
        new("bag8", Bag, 4000),
        new("bag9", Bag, 5000),
        new("bag10", Bag, 8000),
        new("bag11", Bag, 15000),
        new("belt1", Belt, 2000),
        new("belt2", Belt, 8000),
    ];

    private static readonly Dictionary<string, Upgrade> ById = All.ToDictionary(u => u.Id, StringComparer.Ordinal);

    /// <summary>The upgrade named <paramref name="id"/>; null for none.</summary>
    public static Upgrade? Of(string id) => ById.GetValueOrDefault(id);

    /// <summary>The steps of <paramref name="kind"/> that the upgrades <paramref name="granted"/> add.</summary>
    public static int Added(string kind, Func<string, bool> granted)
    {
        int added = 0;
        foreach (var upgrade in All)
            if (upgrade.Kind == kind && granted(upgrade.Id)) added++;
        return added;
    }
}
