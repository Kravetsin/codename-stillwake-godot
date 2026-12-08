using System.Text.Json.Serialization;
using Stillwake.Content;

namespace Stillwake.Sim.Chips;

/// <summary>A chip on a hero's board (chip-board): in storage, seated on a branch, or a living one lying on the board.</summary>
public sealed class Chip
{
    /// <summary>Its id, unique on its board: the organs' 1 to 3 on every board, a dropped chip's from the world's counter.</summary>
    [JsonInclude] public int Id { get; internal set; }
    /// <summary>Its family, of <see cref="Content.Chips.Families"/>.</summary>
    [JsonInclude] public string Family { get; internal set; } = "";
    /// <summary>Its tier, 1 to <see cref="Content.Chips.Tiers"/>; 0 for an organ.</summary>
    [JsonInclude] public int Tier { get; internal set; }
    /// <summary>Its pluses and minuses as rolled; none for an organ or a living chip.</summary>
    [JsonIgnore] public IReadOnlyList<Effect> Effects => EffectsList;
    [JsonInclude, JsonPropertyName("effects")] internal List<Effect> EffectsList { get; set; } = [];
    /// <summary>The places it gives other chips of its branch, as rolled.</summary>
    [JsonInclude] public int Tips { get; internal set; }
    /// <summary>When a living chip acts, as rolled; <see cref="When.Always"/> for the rest.</summary>
    [JsonInclude] public When When { get; internal set; }
    /// <summary>Seated, the chip whose tip it sits on; null on a processor's pin, or not seated.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Host { get; internal set; }
    /// <summary>Where it is on the board, seated or lying, in board units, the processor's middle at 0; 0 in storage.</summary>
    [JsonInclude] public int X { get; internal set; }
    [JsonInclude] public int Y { get; internal set; }

    /// <summary>Seated: whether a core of its branch feeds it now. Derived.</summary>
    [JsonIgnore] public bool Fed { get; internal set; }
    /// <summary>Living and lying: the seated chip its root grips, null asleep with none in reach. Derived.</summary>
    [JsonIgnore] public int? Grip { get; internal set; }

    /// <summary>Its family's row, by <see cref="Family"/>; never saved.</summary>
    [JsonIgnore] public ChipFamily Kind => Content.Chips.Of(Family);
}

/// <summary>A hero's board, by its peer (chip-board): cores, storage, seated chips, living chips and the keystone's socket.</summary>
public sealed class Board
{
    /// <summary>The peer whose board it is.</summary>
    [JsonInclude] public int Peer { get; internal set; }
    /// <summary>Cores given to the air, charge and satiety branches, in that order.</summary>
    [JsonIgnore] public IReadOnlyList<int> Cores => CoresList;
    /// <summary>Chips not on the board, by id.</summary>
    [JsonIgnore] public IReadOnlyList<Chip> Storage => StorageList;
    /// <summary>Slot chips seated on the player's branches, in install order: a host always before the chips on its tips.</summary>
    [JsonIgnore] public IReadOnlyList<Chip> Seated => SeatedList;
    /// <summary>Living chips lying on the board, in the order they were planted.</summary>
    [JsonIgnore] public IReadOnlyList<Chip> Living => LivingList;
    /// <summary>The keystone seated in the processor's one socket (keystone-socket); null with none, so older saves load as they were.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Chip? Keystone { get; internal set; }

    /// <summary>Changes since the world loaded, for the client to redraw by. Derived.</summary>
    [JsonIgnore] public int Version { get; internal set; }

    [JsonInclude, JsonPropertyName("cores")] internal List<int> CoresList { get; set; } = [];
    [JsonInclude, JsonPropertyName("storage")] internal List<Chip> StorageList { get; set; } = [];
    [JsonInclude, JsonPropertyName("seated")] internal List<Chip> SeatedList { get; set; } = [];
    [JsonInclude, JsonPropertyName("living")] internal List<Chip> LivingList { get; set; } = [];
}

/// <summary>
/// The chips' slice. Public so modules can be typed by it, its members internal: others go through
/// <see cref="IChipsQueries"/>.
/// </summary>
public sealed class ChipsState
{
    /// <summary>The id the next dropped chip takes, one counter for the world.</summary>
    [JsonInclude] internal int NextChip { get; set; } = Content.Chips.FirstId;
    /// <summary>Every written board, by peer; a peer with none has the starting board.</summary>
    [JsonInclude] internal List<Board> Boards { get; set; } = [];
}
