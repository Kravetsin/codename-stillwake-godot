namespace Stillwake.Content;

/// <summary>A food: what is eaten, and the kcal it adds to a hero's satiety (satiety).</summary>
public sealed record Food(string Id, int Kcal);

/// <summary>The diet's numbers (satiety): one bar of kcal per hero, its drain, and what hunger costs.</summary>
public static class Diet
{
    /// <summary>The most kcal a hero's satiety holds.</summary>
    public const int Capacity = 2500;

    /// <summary>Ticks per kcal lost: 50 kcal a minute, a full bar in 50 minutes.</summary>
    public const int DrainEvery = 24;

    /// <summary>Ticks per kcal lost while a surplus lasts: 25% slower.</summary>
    public const int SlowEvery = 32;

    /// <summary>The fewest ticks per kcal hunger from chips may bring the drain to (chip-board) [mine]: four times the plain drain.</summary>
    public const int ShortestDrain = 6;

    /// <summary>Ticks of slowed drain each kcal eaten past a full bar adds.</summary>
    public const int SurplusTicks = 10;

    /// <summary>The most ticks of slowed drain a surplus holds: 10 minutes; food past it adds nothing.</summary>
    public const int SurplusMost = 12_000;

    /// <summary>Thousandths of a unit a breath costs: at rest, and running (<c>Crew.Exerted</c> units).</summary>
    public const int Rest = 1000, Sprint = Crew.Exerted * 1000;

    /// <summary>What a running breath costs a hungry hero: hunger never kills, it tires.</summary>
    public const int HungrySprint = 2500;

    /// <summary>Thousandths of a tick a <c>Work</c> command is worth: fed; hungry, every fourth moves nothing.</summary>
    public const int Work = 1000, HungryWork = 750;
}

/// <summary>Everything eaten (satiety): the raw foods and the galley's dishes, each an item.</summary>
public static class Foods
{
    public const string Seed = "seed", Ration = "ration", CannedMeat = "cannedMeat", Fruit = "fruit", Glowberry = "glowberry";

    /// <summary>The galley's dishes: builder's porridge, spacer's hash, glow broth, roast and hunter's stew.</summary>
    public const string Porridge = "porridge", Hash = "hash", Broth = "broth", Roast = "roast", Stew = "stew";

    /// <summary>Every food and its kcal.</summary>
    public static readonly IReadOnlyList<Food> All =
    [
        // A snack: eat it or plant it, the player's choice.
        new(Seed, 150),
        // The farm's crops (fruit-not-biomass), eaten raw: each may give back its seed or spore, as crushing it does.
        new(Fruit, 150),
        new(Glowberry, 100),
        // Supply pods and a derelict's fridge.
        new(Ration, 500),
        new(CannedMeat, 450),
        // The galley's dishes: the longer a recipe, the more it gives.
        new(Porridge, 600),
        new(Hash, 700),
        new(Broth, 300),
        new(Roast, 900),
        new(Stew, 800),
    ];

    private static readonly Dictionary<string, Food> ById = All.ToDictionary(f => f.Id, StringComparer.Ordinal);

    /// <summary>The food <paramref name="id"/> is; null for anything not eaten.</summary>
    public static Food? Of(string id) => ById.GetValueOrDefault(id);
}
