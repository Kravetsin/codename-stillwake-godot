using System.Text.Json.Serialization;

namespace Stillwake.Sim.Items;

/// <summary>
/// Some of one item in a slot: <c>Count</c> from 1 to the item's stack limit. What one item of it holds of its
/// own is on the stack, only on items of a stack of one: <c>Charge</c> (a battery's, from 0 to its <c>Capacity</c>),
/// zero for anything else; and <c>Module</c>, the module fitted into a tool (0098), none for anything else. Neither is
/// written in a save while it has none. A copy made with <c>with</c> keeps both.
/// </summary>
public sealed record Stack(
    string Item,
    int Count,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Charge = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Module = null)
{
    /// <summary>
    /// Whether this and <paramref name="other"/> are of one item and hold alike of their own, charge and module: only
    /// those merge, onto a slot, on the floor or in a drone's cargo; a move of one onto the other otherwise swaps them.
    /// </summary>
    public bool Alike(Stack other) => Item == other.Item && Charge == other.Charge && Module == other.Module;

    /// <summary>Whether this is alike a new stack of <paramref name="item"/>, which holds nothing of its own.</summary>
    public bool Alike(string item) => Item == item && Charge == 0 && Module == null;
}

/// <summary>Where a stack is: a slot of machine <c>Crate</c>, or of the sender's own inventory when there is none.</summary>
public sealed record Place(int Slot, int? Crate = null);

/// <summary>Where a move goes: a slot as a <see cref="Place"/>, or, with no slot, that side as a whole.</summary>
public sealed record Target(int? Slot = null, int? Crate = null)
{
    public static implicit operator Target(Place p) => new(p.Slot, p.Crate);
}

/// <summary>
/// What a hero left where it died (0061): the peer it was and the items module's tick it died on. Every floor
/// stack it left carries one, alike, so the stacks of one death are one body and stacks of two never merge.
/// </summary>
public sealed record Body(int Peer, int Died);

/// <summary>A stack lying on the floor, flying where it was thrown, or floating in space, for anyone to pick up.</summary>
public sealed class FloorStack
{
    /// <summary><see cref="By"/> for a stack no peer dropped, which anyone may pick up at once: peer ids are never negative.</summary>
    public const int Nobody = -1;

    [JsonInclude] public int Id { get; internal set; }
    [JsonInclude] public string Item { get; internal set; } = "";
    /// <summary>From 1 to the item's stack limit.</summary>
    [JsonInclude] public int Count { get; internal set; }
    /// <summary>What its one item holds of its own, as <see cref="Stack.Charge"/>: kept from the slot it was dropped from to the one it is picked into.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Charge { get; internal set; }
    /// <summary>The module fitted into its tool, as <see cref="Stack.Module"/>, kept as its charge is; none for most, and unwritten in a save.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Module { get; internal set; }
    /// <summary>The grid's cell it is in, kept with its position; null off the grid, floating in open space (space-layers), and unwritten then.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Cell { get; internal set; }
    /// <summary>Its bottom middle, and its speed, in thousandths of a cell and per tick.</summary>
    [JsonInclude] public int X { get; internal set; }
    [JsonInclude] public int Y { get; internal set; }
    [JsonInclude] public int Vx { get; internal set; }
    [JsonInclude] public int Vy { get; internal set; }
    /// <summary>The peer that dropped it (or <see cref="Nobody"/>), and on which of the module's ticks: its own may not take it back at once.</summary>
    [JsonInclude] public int By { get; internal set; }
    [JsonInclude] public int At { get; internal set; }
    /// <summary>Whose body it is part of, when a hero left it where it died (0061); none for anything else, and unwritten in a save.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Body? Body { get; internal set; }

    /// <summary>The spot it is in, on the grid or off it: the one its bottom middle point lies just above.</summary>
    [JsonIgnore] public Spot Spot => new(Spot.Down(X, Rays.Cell), Spot.Down(Y - 1, Rays.Cell));

    /// <summary>What it holds as a slot would hold it, every value of its own with it.</summary>
    internal Stack AsStack() => new(Item, Count, Charge, Module);
}

/// <summary>A peer's inventory, or what a machine holds: the slots, each a stack or null.</summary>
internal sealed class Held
{
    /// <summary>The peer's id, or the machine's.</summary>
    public int Id { get; set; }
    public Stack?[] Slots { get; set; } = [];
}

/// <summary>An electric item a peer's hero runs (0055), or a toy it has on: it draws its <c>Draw</c> from that peer's belt every tick.</summary>
internal sealed class Runner
{
    public int Peer { get; set; }
    public string Item { get; set; } = "";
}

/// <summary>The item an input slot of a fed station or a fire remembers (0062): what drones keep it full of, held or not.</summary>
public sealed record Kept(int Machine, int Slot, string Item);

/// <summary>A module fitted into a machine (0086): out of every slot, so drones and moves never see it.</summary>
public sealed record Fitted(int Machine, string Module);

/// <summary>The items' slice. Public so modules can be typed by it; its members internal.</summary>
public sealed class ItemsState
{
    /// <summary>The inventories changed at least once, by peer id, in id order; one never changed is empty.</summary>
    [JsonInclude] internal List<Held> Inventories { get; set; } = [];
    /// <summary>The machines holding something, by machine id, in id order; an empty one has no entry.</summary>
    [JsonInclude] internal List<Held> Crates { get; set; } = [];
    /// <summary>The peers in creative mode, ascending: each pays as if it had the items, and nothing is taken from it.</summary>
    [JsonInclude] internal List<int> Creative { get; set; } = [];
    /// <summary>Stacks on the floor, in id order.</summary>
    [JsonInclude] internal List<FloorStack> Floor { get; set; } = [];
    [JsonInclude] internal int NextFloorId { get; set; } = 1;
    /// <summary>The electric items heroes run, one at most a peer, in peer order.</summary>
    [JsonInclude] internal List<Runner> Running { get; set; } = [];
    /// <summary>Ticks since the world began, counted here: the module's own clock.</summary>
    [JsonInclude] internal int Ticks { get; set; }
    /// <summary>What input slots remember, by machine and slot, in that order: the last item put in, until taken out by hand.</summary>
    [JsonInclude] internal List<Kept> Kept { get; set; } = [];
    /// <summary>The modules fitted into machines (0086), by machine, then module, ordinal.</summary>
    /// <summary>The hands holding a hotbar slot other than the first (tool-in-hand), in peer order.</summary>
    [JsonIgnore] internal List<Hand> Hands { get; set; } = [];
    [JsonIgnore] internal List<Fitted> Fitted { get; set; } = [];
    /// <summary>The toys switched on (inventor-toys), each a peer's item at most once, in peer order, then Content order.</summary>
    [JsonIgnore] internal List<Runner> Toys { get; set; } = [];

    /// <summary><see cref="Toys"/> as a save writes it: left out while none is on, so a save without toys is as it was.</summary>
    [JsonInclude, JsonPropertyName("toys"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal List<Runner>? ToysSaved
    {
        get => Toys.Count == 0 ? null : Toys;
        set => Toys = value ?? [];
    }

    /// <summary><see cref="Fitted"/> as a save writes it: left out while none is fitted, so a save without modules is as it was.</summary>
    [JsonInclude, JsonPropertyName("fitted"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal List<Fitted>? FittedSaved
    {
        get => Fitted.Count == 0 ? null : Fitted;
        set => Fitted = value ?? [];
    }

    /// <summary><see cref="Hands"/> as a save writes it: left out while every hand holds the first slot, as a save from before the hand.</summary>
    [JsonInclude, JsonPropertyName("wielding"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal List<Hand>? HandsSaved
    {
        get => Hands.Count == 0 ? null : Hands;
        set => Hands = value ?? [];
    }
}
