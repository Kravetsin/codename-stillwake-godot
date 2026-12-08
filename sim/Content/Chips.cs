using System.Text.Json.Serialization;

namespace Stillwake.Content;

/// <summary>A branch of the hero's processor (chip-board): air, charge and satiety are the player's; the overseers' sits on top.</summary>
public enum Branch { Air, Charge, Satiety, Overseers }

/// <summary>
/// What a chip's plus or minus changes (chip-board): air in units, run in percent of the body's speed, hunger in percent of the
/// satiety drain, regen in units of a breath given back for charge.
/// </summary>
public enum ChipStat { Air, Run, Hunger, Regen }

/// <summary>When a living chip acts: always, while the hero runs, with no air round it, on a planet, low on air.</summary>
public enum When { Always, Running, Vacuum, Planet, LowAir }

/// <summary>What a living chip does to the chip it grips: multiplies its numbers, or takes its minuses away.</summary>
public enum Living { None, Amplifier, Muffler }

/// <summary>What an organ lets the body do while fed: breathe, draw charge from the belt, eat.</summary>
public enum Organ { None, Lungs, Battery, Stomach }

/// <summary>One plus or minus of a chip: a stat and its amount, signed (<see cref="Chips.IsMinus"/> says which is bad).</summary>
public sealed record Effect(ChipStat Stat, int Amount);

/// <summary>
/// One plus or minus a family rolls: <paramref name="PerTier"/> times the tier, signed, rolled a fifth either way, at least one;
/// <paramref name="Fixed"/> when the tier alone sets it, unrolled.
/// </summary>
public sealed record Roll(ChipStat Stat, int PerTier, bool Fixed = false);

/// <summary>
/// A family of chips (chips.md): its branch, its rolls, the places it may give other chips (<paramref name="TipsLeast"/> to
/// <paramref name="TipsMost"/>), and for a living one what it does. A <paramref name="Keystone"/> (keystone-socket) sits only in the
/// processor's socket, never on a branch: its rule, read by the module it bends, is all it does.
/// </summary>
public sealed record ChipFamily(string Id, Branch Branch, IReadOnlyList<Roll> Rolls, int TipsLeast = 0, int TipsMost = 0, Living Living = Living.None,
    Organ Organ = Organ.None,
    // A chip saves its family row whole (Chip.Kind): written only when set, so every save without a keystone stays as it was.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Keystone = false);

/// <summary>
/// An overseer's chip (chip-board): fixed for every hero, never removed; <paramref name="Host"/> its keeper, null on a pin; a seal whose
/// debuff has no stat yet, and a keeper, says <paramref name="Says"/>, the last word of its i18n key.
/// </summary>
public sealed record Overseer(int Id, string Family, int? Host, int X, int Y, IReadOnlyList<Effect> Effects, string? Says = null);

/// <summary>A chip a new hero's board starts with seated: an organ on a pin of its branch.</summary>
public sealed record Starting(int Id, string Family, int X, int Y);

/// <summary>
/// The hero's chip board (chip-board, docs/plans/board.md): the processor's cores, its pins, the families of chips, the organs and
/// overseers every board starts with, the living chips' strength, and where chips drop. The toy's numbers (toy/triangle).
/// </summary>
public static class Chips
{
    /// <summary>The processor's cores: the overseers take <see cref="OverseerCores"/>, the player the rest.</summary>
    public const int Cores = 16;

    /// <summary>The cores the overseers' branch keeps fed: 3 keepers and 9 seals.</summary>
    public const int OverseerCores = 12;

    /// <summary>The cores each of the player's branches starts with: the organ's.</summary>
    public const int StartingCores = 1;

    /// <summary>The pins on each side of the processor: chips seated straight on it.</summary>
    public const int Pins = 7;

    /// <summary>How far a living chip's root reaches, in board units, middle to middle.</summary>
    public const int Reach = 150;

    /// <summary>Air under which a hero is low on air, in units (the low-air condition) [mine].</summary>
    public const int LowAir = 15;

    /// <summary>The least air capacity chips leave a hero with fed lungs, in units [mine].</summary>
    public const int AirFloor = 10;

    /// <summary>The slowest chips make a hero run, in thousandths of the body's speed: the toy's 30%.</summary>
    public const int RunFloor = 300;

    /// <summary>The chance a piece drops a chip, in thousandths per hit point: the toy's 0.5%.</summary>
    public const int DropPerHp = 5;

    /// <summary>A piece rolls its tier once, and once more for every this many hit points: the best roll wins.</summary>
    public const int RollEveryHp = 10;

    /// <summary>The tiers a chip may have.</summary>
    public const int Tiers = 4;

    /// <summary>The tier roll, out of 100: I half the time, II 30, III 15, IV 5.</summary>
    public static readonly IReadOnlyList<int> TierOdds = [50, 30, 15, 5];

    /// <summary>An amplifier's factor by tier, in thousandths: ×1.3, ×1.5, ×1.75, ×2.</summary>
    public static readonly IReadOnlyList<int> Amplify = [1300, 1500, 1750, 2000];

    /// <summary>The share of its chip's minuses a muffler takes, in thousandths: all.</summary>
    public const int Muffle = 1000;

    /// <summary>How much faster an acting amplifier makes the hero hungry, in percent: this and <see cref="AmplifierHungerPerTier"/> a tier.</summary>
    public const int AmplifierHunger = 10, AmplifierHungerPerTier = 10;

    /// <summary>How much faster an acting muffler makes the hero hungry, in percent.</summary>
    public const int MufflerHunger = 20;

    /// <summary>The most a regen chip gives back a breath, in units, a tier (regen chip, the regen suit's old <c>RegenMost</c>).</summary>
    public const int RegenPerTier = 1;

    /// <summary>What each unit a regen chip gives back costs the belt, in power-ticks (<see cref="Charge"/>): a battery's 1800 make 120.</summary>
    public const int RegenCost = 15;

    /// <summary>The families, by id.</summary>
    public const string Lungs = "lungs", Battery = "battery", Stomach = "stomach", Keeper = "keeper", Seal = "seal",
        Tank = "tank", Alveoli = "alveoli", Nerve = "nerveNode", Adrenaline = "adrenaline", Metabolism = "metabolism", Regen = "regen",
        Amplifier = "amplifier", Muffler = "muffler", OneBreath = "oneBreath";

    /// <summary>
    /// Every family (chips.md): the organs, the overseers' two, the slot families stage 1 wires and the living ones. Every slot chip has
    /// a minus; a tier raises the plus and the minus together.
    /// </summary>
    public static readonly IReadOnlyList<ChipFamily> Families =
    [
        new(Lungs, Branch.Air, [], 1, 1, Organ: Organ.Lungs),
        new(Battery, Branch.Charge, [], 1, 1, Organ: Organ.Battery),
        new(Stomach, Branch.Satiety, [], 1, 1, Organ: Organ.Stomach),
        new(Keeper, Branch.Overseers, [], 3, 3),
        new(Seal, Branch.Overseers, []),
        new(Tank, Branch.Air, [new(ChipStat.Air, 12), new(ChipStat.Run, -3)]),
        new(Alveoli, Branch.Air, [new(ChipStat.Air, 6), new(ChipStat.Run, -2)], 1, 2),
        new(Nerve, Branch.Charge, [new(ChipStat.Run, 3), new(ChipStat.Air, -5)], 0, 1),
        // The regen suit's breath for charge, now a chip (suits keep only temperature); its minus a first guess [mine, open].
        new(Regen, Branch.Charge, [new(ChipStat.Regen, RegenPerTier, Fixed: true), new(ChipStat.Air, -4)]),
        new(Adrenaline, Branch.Satiety, [new(ChipStat.Run, 6), new(ChipStat.Air, -8)]),
        // chips.md's +15% run and hunger faster, by tier [mine]: 5% and 10% a tier.
        new(Metabolism, Branch.Satiety, [new(ChipStat.Run, 5), new(ChipStat.Hunger, 10)], 1, 1),
        new(Amplifier, Branch.Satiety, [], Living: Living.Amplifier),
        new(Muffler, Branch.Satiety, [], Living: Living.Muffler),
        // Its branch only names the rule it bends: a keystone is never seated on one.
        new(OneBreath, Branch.Air, [], Keystone: true),
    ];

    /// <summary>The keystone families (keystone-socket), in this order: what a keystone drop draws from.</summary>
    public static readonly IReadOnlyList<string> KeystoneFamilies = [.. Families.Where(f => f.Keystone).Select(f => f.Id)];

    private static readonly Dictionary<string, ChipFamily> ById = Families.ToDictionary(f => f.Id, StringComparer.Ordinal);

    /// <summary>The family <paramref name="id"/>.</summary>
    public static ChipFamily Of(string id) => ById[id];

    /// <summary>Whether <paramref name="amount"/> of <paramref name="stat"/> is a minus: less air, run or regen, more hunger.</summary>
    public static bool IsMinus(ChipStat stat, int amount) => stat == ChipStat.Hunger ? amount > 0 : amount < 0;

    /// <summary>The organs every board starts with seated, one on each player branch's pin, ids 1 to 3 on every board.</summary>
    public static readonly IReadOnlyList<Starting> Organs =
    [
        new(1, Lungs, -250, -20),
        new(2, Battery, 250, 20),
        new(3, Stomach, -20, 250),
    ];

    /// <summary>The first id a dropped chip takes: past the organs'.</summary>
    public const int FirstId = 4;

    /// <summary>
    /// The overseers (надзиратели), on every board, always fed: 3 keepers on the processor's top, each holding 3 seals. Seals carry the
    /// debuffs the toy's did, its words-only three (hungrier, gadgets weaker, charge leaking) words here too until their stats. Negative ids.
    /// </summary>
    public static readonly IReadOnlyList<Overseer> Overseers =
    [
        new(-1, Keeper, null, -230, -300, [], "watches"),
        new(-2, Keeper, null, 0, -330, [], "shocks"),
        new(-3, Keeper, null, 230, -300, [], "beacon"),
        new(-4, Seal, -1, -380, -400, [new(ChipStat.Run, -5)]),
        new(-5, Seal, -1, -260, -470, [new(ChipStat.Air, -5)]),
        new(-6, Seal, -1, -390, -250, [], "hungrier"),
        new(-7, Seal, -2, -110, -480, [new(ChipStat.Run, -5)]),
        new(-8, Seal, -2, 0, -500, [], "gadgetsWeaker"),
        new(-9, Seal, -2, 110, -480, [new(ChipStat.Run, -5)]),
        new(-10, Seal, -3, 260, -470, [new(ChipStat.Air, -5)]),
        new(-11, Seal, -3, 380, -400, [], "chargeLeaks"),
        new(-12, Seal, -3, 390, -250, [new(ChipStat.Run, -5)]),
    ];

    /// <summary>What wreckage drops no chips: rock, soil and ice hold no machines; a contraband crate will drop only its own.</summary>
    private static readonly HashSet<string> NoChips = new(["asteroid", "asteroidSmall", "asteroidLarge", "asteroidRich", "soilClod", "iceBlock", "contrabandCrate"], StringComparer.Ordinal);

    /// <summary>Every family wreckage may drop: a surface without layers of space drops them all, as do <c>rime</c> and <c>frost</c>.</summary>
    private static readonly IReadOnlyList<string> Pool = [Tank, Alveoli, Nerve, Regen, Adrenaline, Metabolism, Amplifier, Muffler];

    /// <summary>
    /// What wreckage drops in each layer of space (space-layers, chips.md): <c>home</c> air only, no charge and no biohack (the user); the
    /// layers above everything. Keystones drop only in <see cref="Keystones.Layer"/>, on top of these (the user).
    /// </summary>
    private static readonly IReadOnlyList<(string Layer, IReadOnlyList<string> Pool, int Rolls)> ByLayer =
    [
        (SpaceLayers.Home, [Tank, Alveoli], 0),
        (SpaceLayers.Rime, Pool, 1),
        (SpaceLayers.Frost, Pool, 2),
    ];

    /// <summary>
    /// The families a broken <paramref name=item/> may drop in <paramref name=layer/> of space, null on a surface without layers (a
    /// planet, a vessel): every family. Null for wreckage that drops none.
    /// </summary>
    public static IReadOnlyList<string>? PoolOf(string item, string? layer) =>
        NoChips.Contains(item) ? null : layer is null ? Pool : LayerOf(layer).Pool;

    /// <summary>
    /// The tier rolls a piece broken in <paramref name=layer/> gets over its hit points' (chips.md: the higher, the better) [mine: one a
    /// layer]; none off the layers.
    /// </summary>
    public static int RollsIn(string? layer) => layer is null ? 0 : LayerOf(layer).Rolls;

    private static (string Layer, IReadOnlyList<string> Pool, int Rolls) LayerOf(string layer)
    {
        foreach (var entry in ByLayer)
            if (string.Equals(entry.Layer, layer, StringComparison.Ordinal)) return entry;
        throw new ArgumentException($"no chips for layer {layer}", nameof(layer));
    }

    /// <summary>The families a merge may give: <paramref name="branch"/>'s slot chips, or every living family for living chips.</summary>
    public static IReadOnlyList<string> MergePoolOf(Branch branch, bool living) =>
        Pool.Where(f => living ? Of(f).Living != Living.None : Of(f).Living == Living.None && Of(f).Branch == branch).ToList();
}
