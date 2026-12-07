using System.Text.Json.Serialization;
using Stillwake.Sim.Items;

namespace Stillwake.Sim.Debris;

/// <summary>
/// One piece drifting by, its middle at <see cref="X"/>, <see cref="Y"/> in thousandths of a cell, on the grid or off it,
/// within <c>Space.Reach</c> (space-layers). It moves by <see cref="Vx"/>, <see cref="Vy"/> a tick from <see cref="Start"/>, at first its
/// own drift left by <see cref="Speed"/>, as the host player's bodies feed it (<see cref="Moved"/>), and is gone by its zone's rule
/// (<c>DebrisModule.Gone</c>). Read by others, changed by debris alone.
/// </summary>
public sealed class Piece
{
    /// <summary>Its id: they grow in spawn order and are never reused.</summary>
    [JsonInclude] public int Id { get; internal set; }
    /// <summary>The zone it spawned in, by its id in <c>Debris.Zones</c>: the stream past the ship, or the far field round the heroes.</summary>
    [JsonInclude] public string Zone { get; internal set; } = "";
    /// <summary>
    /// The layer of space it spawned in (<c>Content.SpaceLayers</c>), kept wherever it is towed: a far piece's above <c>home</c>, by its
    /// spawn's altitude. Null, and unwritten, for <c>home</c>: every other zone's, a far one there and one spawned before layers (<c>DebrisModule.LayerOf</c>).
    /// </summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Layer { get; internal set; }
    /// <summary>The item it is: salvage caught as itself, a container that opens when caught, or wreckage broken with an axe.</summary>
    [JsonInclude] public string Item { get; internal set; } = "";
    [JsonInclude] public int X { get; internal set; }
    [JsonInclude] public int Y { get; internal set; }
    /// <summary>Its own drift left a tick, in thousandths of a cell: what it starts moving at, and what the host player's body eases back to.</summary>
    [JsonInclude] public int Speed { get; internal set; }
    /// <summary>How far it moves across a tick, in thousandths of a cell, right positive: <c>−Speed</c> as it spawns, then the feed's (debris-physics).</summary>
    [JsonInclude] public int Vx { get; internal set; }
    /// <summary>How far it moves down a tick, in thousandths of a cell: none as it spawns, then the feed's (debris-physics).</summary>
    [JsonInclude] public int Vy { get; internal set; }
    /// <summary>How it is turned about its middle, in 65536ths of a turn, clockwise as the screen shows it; 0 upright.</summary>
    [JsonInclude] public int Angle { get; internal set; }
    /// <summary>How far it turns a tick, in 65536ths of a turn, clockwise positive: its own from its id as it spawns (<c>DebrisModule.TumbleOf</c>).</summary>
    [JsonInclude] public int Spin { get; internal set; }
    /// <summary>Where its way begins: <see cref="X"/> at its first tick, but for a piece a world begins with.</summary>
    [JsonInclude] public int Start { get; internal set; }
    /// <summary>Where its way ends: the band's and a delivery's go once <see cref="X"/> is below it, unseen (the stream's by its box, this its left edge as it spawned); 0 for the far field's.</summary>
    [JsonInclude] public int End { get; internal set; }
    /// <summary>The hit points axes have taken off it: below its kind's <c>Wreckage</c> hit points, and none for a piece caught by hand.</summary>
    [JsonInclude] public int Damage { get; internal set; }
    /// <summary>
    /// Of <see cref="Damage"/>, what a salvaging tool's hits took (the plasma cutter): its share of the hit points is the chance
    /// its loot comes half again when it breaks. None for most, and unwritten.
    /// </summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Cut { get; internal set; }
    /// <summary>The mafia's delivery it carries (2026-11-08-mafia-deliveries), by its id in <c>Knowledge</c>; 0, and unwritten, for any other piece.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Delivery { get; internal set; }
    /// <summary>The last blow a weapon landed on it (a wreck), or null: what a creature guarding it answers (the sentry).</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Blow? Struck { get; internal set; }
    /// <summary>The clock it was last in some hero's keep box, for a zone round the heroes; 0 for the stream's, never despawned by distance.</summary>
    [JsonInclude] public int SeenAt { get; internal set; }
}

/// <summary>
/// A harpoon's line (debris-physics): hero <see cref="By"/>'s, hooked in piece <see cref="Piece"/> at (<see cref="HookX"/>,
/// <see cref="HookY"/>) in thousandths of a cell from its middle in its own frame, <see cref="Length"/> long. The host player's
/// rope pulls the piece by it and feeds its length; the sim only keeps it. At most one a hero and one a piece.
/// </summary>
public sealed class Line
{
    /// <summary>The peer whose hero holds it.</summary>
    [JsonInclude] public int By { get; internal set; }
    /// <summary>The piece it is hooked in, by id: always one out.</summary>
    [JsonInclude] public int Piece { get; internal set; }
    [JsonInclude] public int HookX { get; internal set; }
    [JsonInclude] public int HookY { get; internal set; }
    /// <summary>How long it is, in thousandths of a cell: the span it was hooked at, then wound in and paid out by the host player's rope.</summary>
    [JsonInclude] public int Length { get; internal set; }
    /// <summary>Whether its holder winds it in: the left button held (<c>Wind</c>).</summary>
    [JsonInclude] public bool Winds { get; internal set; }
}

/// <summary>A blow on a piece: peer <see cref="By"/>'s weapon, at the debris clock <see cref="At"/>; the last in host order of a tick wins.</summary>
public sealed class Blow
{
    [JsonInclude] public int By { get; internal set; }
    [JsonInclude] public int At { get; internal set; }
}

/// <summary>A zone's beat: the clock at which it next spawns.</summary>
public sealed class Beat
{
    /// <summary>The zone's id in <c>Debris.Zones</c>.</summary>
    [JsonInclude] public string Zone { get; internal set; } = "";
    [JsonInclude] public int Next { get; internal set; }
}

/// <summary>
/// When a floating stack far from the ship was last seen (space-layers): floor stack <see cref="Stack"/>'s, by its id in Items, at
/// the debris clock <see cref="At"/>, as a far piece's <see cref="Piece.SeenAt"/>.
/// </summary>
public sealed class StackSeen
{
    [JsonInclude] public int Stack { get; internal set; }
    [JsonInclude] public int At { get; internal set; }
}

/// <summary>
/// A kind of debris some hero of the world has caught or broken (0066), and what has come out of it so far:
/// the Handbook's record, one for the whole world. Read by others, changed by debris alone.
/// </summary>
public sealed class FoundKind
{
    /// <summary>The kind, by its item: a piece's <see cref="Piece.Item"/>.</summary>
    [JsonInclude] public string Kind { get; internal set; } = "";
    /// <summary>The items seen come out of it, each once, in the order first seen; the kind itself for a piece caught as itself.</summary>
    [JsonInclude, JsonPropertyName("items")] internal List<string> Seen { get; set; } = [];

    /// <summary>The items seen come out of it, each once, in the order first seen; live and read-only.</summary>
    [JsonIgnore] public IReadOnlyList<string> Items => Seen;

    /// <summary>The looks caught or broken (<c>Content.Looks</c>, from 0), each once, in the order first seen.</summary>
    [JsonInclude, JsonPropertyName("looks")] internal List<int> SeenLooks { get; set; } = [];

    /// <summary>The looks caught or broken, each once, in the order first seen; live and read-only.</summary>
    [JsonIgnore] public IReadOnlyList<int> Looks => SeenLooks;
}

/// <summary>
/// A piece a debris net caught (docs/decisions/2026-11-03-debris-net.md): held in net <see cref="Net"/> till a hero collects what it gives. Read by
/// others, changed by debris alone.
/// </summary>
public sealed class NetEntry
{
    /// <summary>The net's machine id: ids are never reused, so a net built again on the spot starts empty.</summary>
    [JsonInclude] public int Net { get; internal set; }
    /// <summary>The piece's id, as it drifted: what its look is chosen by (<c>Content.Looks.Of</c>).</summary>
    [JsonInclude] public int Id { get; internal set; }
    /// <summary>The piece's kind, its <see cref="Piece.Item"/>.</summary>
    [JsonInclude] public string Kind { get; internal set; } = "";
    /// <summary>The cell of its middle when caught: where what it gives floats out if the net is gone.</summary>
    [JsonInclude] public int Cell { get; internal set; }
    /// <summary>What it gives still: its salvage item, or a container's loot rolled when caught, less what was collected.</summary>
    [JsonInclude, JsonPropertyName("items")] internal List<Stack> Stacks { get; set; } = [];

    /// <summary>What it gives still; live and read-only.</summary>
    [JsonIgnore] public IReadOnlyList<Stack> Items => Stacks;
}

/// <summary>
/// A wreck that bursts as it breaks (<c>Wreckage.Bursts</c>, fuel-drums), broken and not yet gone off: at <paramref name="At"/>, its
/// middle's spot when it broke, on the grid or past it, by peer <paramref name="Peer"/> (<c>FloorStack.Nobody</c> for a creature's shot or burst), its blast its
/// kind's, <paramref name="Kind"/>. A record of public properties, as the saves write those alone.
/// </summary>
public sealed record PendingBurst(Spot At, int Peer, string Kind);

/// <summary>
/// The debris slice. Public so it can be named, its members internal: others read
/// <see cref="DebrisModule.Pieces"/>.
/// </summary>
public sealed class DebrisState
{
    /// <summary>The pieces out, of every zone, in spawn order: so in id order.</summary>
    [JsonInclude] internal List<Piece> Pieces { get; set; } = [];
    /// <summary>The id the next piece takes: ids are never reused.</summary>
    [JsonInclude] internal int NextId { get; set; } = 1;
    /// <summary>Ticks this module has run.</summary>
    [JsonInclude] internal int Clock { get; set; }
    /// <summary>Each zone's beat, a zone's added the first tick it has none, due its <c>Every</c> on from then.</summary>
    [JsonInclude] internal List<Beat> Beats { get; set; } = [];
    /// <summary>Pieces put out at once on the first tick, the map's <c>Layout.DebrisAtStart</c>.</summary>
    [JsonInclude] internal int AtStart { get; set; }
    /// <summary>The harpoons' lines (debris-physics), in the order hooked: at most one a hero and one a piece, each on a piece out.</summary>
    [JsonInclude] internal List<Line> Lines { get; set; } = [];
    /// <summary>Every kind found (0066), in the order first found: appended, never sorted nor taken away.</summary>
    [JsonInclude] internal List<FoundKind> Found { get; set; } = [];
    /// <summary>What every debris net holds, in catch order; an entry goes once collected whole or dropped with its net.</summary>
    [JsonIgnore] internal List<NetEntry> Held { get; set; } = [];

    /// <summary><see cref="Held"/> as saved: not written while empty, so a world without nets saves as before them.</summary>
    [JsonInclude, JsonPropertyName("held"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal List<NetEntry>? HeldSaved
    {
        get => Held.Count == 0 ? null : Held;
        set => Held = value ?? [];
    }

    /// <summary>
    /// Wrecks broken that burst and have not gone off, in the order broken: drained by Creatures as its shots fly
    /// (<see cref="IDebrisOps.TakeBursting"/>). Saved, as a shot breaks one after that tick's drain.
    /// </summary>
    [JsonIgnore] internal List<PendingBurst> Bursting { get; set; } = [];

    /// <summary>
    /// Each floating stack's seen tick (space-layers): the floor stacks out of the near box round the ship and no body's, in stack id
    /// order, kept by <c>DebrisModule.LetFloatingGo</c>; one back near the ship, or gone, drops out.
    /// </summary>
    [JsonIgnore] internal List<StackSeen> StacksSeen { get; set; } = [];

    /// <summary><see cref="StacksSeen"/> as saved: not written while empty, so a world with no loot afloat far out saves as before.</summary>
    [JsonInclude, JsonPropertyName("stacksSeen"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal List<StackSeen>? StacksSeenSaved
    {
        get => StacksSeen.Count == 0 ? null : StacksSeen;
        set => StacksSeen = value ?? [];
    }

    /// <summary><see cref="Bursting"/> as saved: not written while empty, so a world with none saves as before drums.</summary>
    [JsonInclude, JsonPropertyName("bursting"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal List<PendingBurst>? BurstingSaved
    {
        get => Bursting.Count == 0 ? null : Bursting;
        set => Bursting = value ?? [];
    }
}
