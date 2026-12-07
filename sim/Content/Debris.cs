namespace Stillwake.Content;

/// <summary>
/// Debris drifting by (ADRs 0006, 0009 and 0052), in <see cref="Zones"/>, each spawning on a beat of its
/// own by its own anchor. Times are in ticks, positions and speeds in thousandths of a cell, distances
/// in cells. The stream past the ship (<see cref="Ship"/>): a piece spawns <see cref="Every"/> ticks plus
/// up to <see cref="Jitter"/> more after the last, while fewer than <see cref="Max"/> of its own are out:
/// <see cref="Lead"/> cells right of the hull, or farther right past every hero's <see cref="View"/> that
/// holds that point, in a row of the hull's own and <see cref="Margin"/> more above and below; it drifts
/// left at a speed of its own between <see cref="DriftMin"/> and <see cref="DriftMax"/> a tick, and is gone
/// <see cref="Lead"/> cells left of the hull, or once out of its box, when no hero sees it. Its kind is drawn by weight from
/// <see cref="Kinds"/>. The wreck's world begins with <see cref="AtStart"/> out, each already somewhere
/// along its way, so a player waits for none. The far field (<see cref="Far"/>) spawns round every hero
/// out past the stream.
/// </summary>
public static class Debris
{
    public const int Every = 60;
    public const int Jitter = 40;
    public const int Max = 60;
    public const int AtStart = 20;
    public const int DriftMin = 60;
    public const int DriftMax = 110;
    public const int Margin = 24;
    public const int Lead = 128;

    /// <summary>
    /// A hero's view round their reported cell, in cells either way: more than the farthest zoom shows on any
    /// screen (the client's 192×108 cells), with room for a report's lag. No zone spawns a piece in any hero's, nor takes one away in it.
    /// </summary>
    public static readonly HalfBox View = new(120, 68);

    /// <summary>
    /// How far from the pointer, in thousandths of a cell, a piece is still aimed at: a piece drifting by
    /// is small and moving, and a pointer exactly on it is hard to keep.
    /// </summary>
    public const int AimRadius = 3000;

    /// <summary>
    /// How fast a piece may tumble, in 65536ths of a turn a tick (debris-physics): 160 is 0.31 rad/s, the prototype's fastest
    /// (0.3); a small piece turns between half of it and it, a turn in 20 to 40 s, round the 0.25 rad/s the client once drew.
    /// </summary>
    public const int TumbleMax = 160;

    /// <summary>The slowest any piece tumbles, in 65536ths of a turn a tick: 0.046 rad/s, the prototype's slowest (0.05), a turn in 2.3 minutes.</summary>
    public const int TumbleMin = 24;

    /// <summary>
    /// A piece up to this many cells along its longer side may tumble at <see cref="TumbleMax"/>; a longer one's fastest falls as
    /// one over its side, so a big wreck turns slowly as it did rocking: a 4-cell wreck at most 80, a 12-cell derelict 26.
    /// </summary>
    public const int TumbleSide = 2;

    /// <summary>
    /// The host player's body of a piece (debris-physics) is a box this many thousandths of its picture either way: the
    /// prototype's 800, as a picture's corners are mostly empty.
    /// </summary>
    public const int ShapeShare = 800;

    /// <summary>
    /// A body's mass per cell² of its box, in thousandths: 1000, the prototype's, so a cell² weighs one, the unit
    /// <c>Harpoon.Brake</c> is in. Every piece alike: only how much bigger one is than another matters.
    /// </summary>
    public const int Density = 1000;

    /// <summary>
    /// How fast a body eases back to its own drift and tumble, in thousandths of the difference a tick: 25, the prototype's
    /// (0.506 a second), so a knocked or let-go piece settles back into the stream in some five seconds.
    /// </summary>
    public const int Drag = 25;

    /// <summary>
    /// How hard a burst pushes a body (debris-bursts): mass times thousandths of a cell a second for each point of its power, falling
    /// off to none at its <c>Blast.Push</c>. 300: a cargo container (a 6.4 × 3.2 box weighing 20.5) 13 cells off a drum (300, push 30),
    /// just past its wave, drifts off at 300 × 300 × 17/30 / 20.5, 2.5 cells a second, 4.1 from a charge (500). A small piece (a 1.6-cell
    /// box, 2.56) at a drum's middle would take 35 cells a second, at a charge's 59: <see cref="BurstFastest"/> holds that down.
    /// </summary>
    public const int BurstPush = 300;

    /// <summary>
    /// The fastest a burst sends a body, in thousandths of a cell a second: 36 cells a second, a little over what a drum gives a small piece
    /// at its middle, some 70 cells before <see cref="Drag"/> settles it; a charge's small pieces fly so out to some 12 cells. Pushing
    /// light pieces as far as a big wreck needs, by mass alone, would fling them past 60.
    /// </summary>
    public const int BurstFastest = 36_000;

    /// <summary>
    /// The host player feeds a body's pose to the sim once a corner of its box strays this far from the sim's, in thousandths of a
    /// cell: a sixteenth of a cell, half a pixel, one threshold for place and turn; a guest eases each correction away. Only bodies
    /// knocked or towed off their drift stray at all, so the wire stays near empty.
    /// </summary>
    public const int FeedSlack = 60;

    /// <summary>
    /// At most this many bodies a tick in the feed, the farthest strayed first and the rest the next tick: some 1 KB a tick at
    /// worst, the whole far field fed again in half a second after a stall.
    /// </summary>
    public const int FeedMost = 64;

    /// <summary>
    /// A guest's rope on the host player's client is anchored at its last heard place carried on its last velocity this many
    /// ticks at most, then held: 0.5 s, past a lost packet or two.
    /// </summary>
    public const int AnchorAhead = 10;

    /// <summary>
    /// The stream's kinds by weight: its one tier. A piece every 4 s, the more of them plain salvage, what a hero starts on
    /// (first-hour-pace); wrecks, racks and clods come about as often as when a piece came every 10 s.
    /// </summary>
    public static readonly IReadOnlyList<(string Item, int Weight)> Kinds =
    [
        ("scrapChunk", 130),
        ("hullPlate", 92),
        ("cargoCrate", 36),
        ("supplyPod", 15),
        // A galley's fridge torn loose (food-and-the-body): rations and canned meat.
        ("fridge", 10),
        // Wreckage (Wreckage): 29 of 314, a wreck about every 45 s; the cable rack a third as common as the rest, circuits found
        // being rare (economy rework); a fuel drum a little more common than the tanks (fuel-drums).
        ("hullSection", 9),
        ("cargoContainer", 6),
        ("machineBlock", 3),
        ("cableRack", 1),
        ("tankCluster", 3),
        ("shieldSlab", 3),
        // Seeds' second source beside supply pods (0060): 2 of 314 of some 900 spawns an hour, one every 10 minutes or so.
        ("soilClod", 2),
        ("fuelDrum", 4),
    ];

    /// <summary>
    /// The zone id of the mafia's deliveries (2026-11-08-mafia-deliveries): no entry of <see cref="Zones"/>, so no beat, no cap and no despawn
    /// but the stream's end; spawned one by one on the row of the lifepod's hatch, not by a draw.
    /// </summary>
    public const string DeliveryZone = "delivery";

    /// <summary>A delivered upgrade, caught whole by hand; a delivered blueprint or gear, broken open.</summary>
    public const string Parcel = "parcel", DeliveryCrate = "deliveryCrate";

    /// <summary>Every kind a delivery comes as: the parcel, the crate and the seized container.</summary>
    public static readonly IReadOnlyList<string> DeliveryKinds = [Parcel, DeliveryCrate, Research.Confiscated];

    /// <summary>How far, in cells, the last delivery must have drifted from the lane's start before the next comes, so a row of them spaces itself.</summary>
    public const int DeliveryGap = 8;

    /// <summary>How many pieces a debris net holds, whatever each is (docs/decisions/2026-11-03-debris-net.md); a full one lets everything pass.</summary>
    public const int NetHolds = 10;

    /// <summary>The kinds a debris net catches: small salvage and the containers; wrecks, clods and asteroids pass through it.</summary>
    public static readonly IReadOnlyList<string> NetCatches = ["scrapChunk", "hullPlate", "cargoCrate", "supplyPod", "fridge"];

    /// <summary>The stream past the ship, as it always was: by the hull, in one tier.</summary>
    public static readonly DebrisZone Ship = new("ship", new ByHull(Margin, Lead), Every, Jitter, Max, DriftMin, DriftMax, [new(0, Kinds)]);

    /// <summary>The far field's outer tier, from 512 cells out of the hull in <c>home</c>, and <c>rime</c>'s with its ice: before <see cref="Far"/>, which reads it.</summary>
    private static readonly IReadOnlyList<(string Item, int Weight)> FarOuter =
    [
        ("scrapChunk", 8), ("hullPlate", 12), ("cargoCrate", 12), ("supplyPod", 20), ("fridge", 12), ("hullSection", 12),
        ("cargoContainer", 16), ("machineBlock", 16), ("cableRack", 1), ("tankCluster", 16), ("shieldSlab", 12), ("fuelDrum", 8),
        ("engineBlock", 2), ("cargoHold", 1), ("podCluster", 2), ("asteroidLarge", 2), ("asteroidRich", 2),
    ];

    /// <summary>
    /// The far field round every hero out past the stream (0052), tuned by <c>DebrisDensityTests</c>: a hero
    /// sees some 4 pieces at the default zoom and 30 to 40 at the farthest, hovering or flying. The ring hugs
    /// the farthest view (120 × 68), so what spawns on its right drifts into sight soon; a beat every tick
    /// while a hero's keep box holds fewer than 110, so a hero flying by jetpack meets a piece a second;
    /// pieces left out of the small keep box go soon, at the hard box. 640 in all: four heroes' shares and
    /// what lingers. No jitter, so a world with no hero out takes no draw for it. Small salvage near the
    /// ship; the farther out, the more and the bigger the wrecks. Out past 256 the derelicts (0056), one spawn
    /// in some 80, and past 512 one in 28, with big and rich rock: a sortie's prize, one or two a sortie
    /// (<c>DebrisDensityTests</c>). Cable racks are rare, 1 in 135 to 172, since a flying hero meets 150 to 300
    /// spawns a minute: found circuits are a few for the first electric machines, the sentries' a fighter's bonus,
    /// and the assembler makes the rest (economy rework). The weights are 0052's four times over, so the rare fit in whole.
    /// </summary>
    public static readonly DebrisZone Far = new("far",
        new AroundHeroes(PerHero: 110, RingFrom: new(122, 72), RingTo: new(128, 84), Keep: new(136, 96), Hard: new(200, 128), Linger: 600),
        Every: 1, Jitter: 0, Max: 640, DriftMin, DriftMax,
        [
            new(0,
            [
                ("scrapChunk", 48), ("hullPlate", 32), ("cargoCrate", 24), ("supplyPod", 16), ("fridge", 12), ("hullSection", 16),
                ("cargoContainer", 12), ("machineBlock", 8), ("cableRack", 1), ("tankCluster", 8), ("shieldSlab", 4), ("fuelDrum", 4),
            ]),
            new(256,
            [
                ("scrapChunk", 24), ("hullPlate", 24), ("cargoCrate", 20), ("supplyPod", 20), ("fridge", 12), ("hullSection", 16),
                ("cargoContainer", 16), ("machineBlock", 12), ("cableRack", 1), ("tankCluster", 12), ("shieldSlab", 8), ("fuelDrum", 6),
                ("engineBlock", 1), ("cargoHold", 1),
            ]),
            new(512, FarOuter),
        ])
    {
        // Up the layers of space (space-layers): rime the outer tier with ice; frost twice its derelicts and rich rock, half its
        // plain salvage, more ice.
        Layers =
        [
            new(SpaceLayers.Rime, [.. FarOuter, ("iceBlock", 4)]),
            new(SpaceLayers.Frost,
            [
                ("scrapChunk", 4), ("hullPlate", 6), ("cargoCrate", 12), ("supplyPod", 20), ("fridge", 12), ("hullSection", 12),
                ("cargoContainer", 16), ("machineBlock", 16), ("cableRack", 1), ("tankCluster", 16), ("shieldSlab", 12), ("fuelDrum", 8),
                ("engineBlock", 4), ("cargoHold", 2), ("podCluster", 4), ("asteroidLarge", 2), ("asteroidRich", 4), ("iceBlock", 8),
            ]),
        ],
    };

    /// <summary>
    /// The asteroid band (0054): ore in two bands 44 to 88 rows above the hull's top and below its bottom,
    /// past the tether's 24 cells, so only a jetpack reaches it. A beat every 2 to 3 minutes, as space's only
    /// silicon comes of its quartz (economy rework), at most 3 out; drifting from the stream's start to its end as the stream does. Small and
    /// middling rock nearer; on its far edge, rows 72 to 88 out, more large and the rich (0056). Every piece
    /// of the band spawns <see cref="Lead"/> (128) columns right of the hull, so its distance is twice its rows
    /// past it once they pass 64: the far edge is the tier from 144.
    /// </summary>
    public static readonly DebrisZone Asteroids = new("asteroids", new HullBand(From: 44, To: 88, Lead), Every: 2400, Jitter: 1200, Max: 3,
        DriftMin, DriftMax,
        [
            new(0, [("asteroidSmall", 3), ("asteroid", 4), ("asteroidLarge", 1)]),
            new(2 * 72, [("asteroidSmall", 1), ("asteroid", 3), ("asteroidLarge", 3), ("asteroidRich", 2)]),
        ]);

    /// <summary>
    /// Every zone, in the order they spawn on a tick: the stream first, so a world with no hero out draws as it always did; the
    /// stretches' last, each beating only while its stretch runs (<c>Stretches</c>).
    /// </summary>
    public static readonly IReadOnlyList<DebrisZone> Zones = [Ship, Far, Asteroids, Stretches.IceBelt.Zone!, Stretches.ContrabandDrift.Zone!];
}

/// <summary>
/// A zone of debris: where its pieces spawn (<paramref name="Anchor"/>), on a beat of its own of
/// <paramref name="Every"/> ticks plus up to <paramref name="Jitter"/>, while fewer than <paramref name="Max"/>
/// of its own are out, drifting left by <paramref name="DriftMin"/> to <paramref name="DriftMax"/> a tick;
/// its kinds drawn from the <paramref name="Tiers"/>, in order of the distance from the hull each starts at.
/// </summary>
public sealed record DebrisZone(string Id, ZoneAnchor Anchor, int Every, int Jitter, int Max, int DriftMin, int DriftMax, IReadOnlyList<DebrisTier> Tiers)
{
    /// <summary>The stretch it belongs to (<c>Stretches</c>): it spawns only while that one runs. Null for a zone always there.</summary>
    public string? Stretch { get; init; }

    /// <summary>
    /// Its kinds by the layer of space a piece spawns in (space-layers), in place of its tiers there; a layer not listed draws by
    /// the tiers. None for a zone whose pieces are all <c>home</c>'s.
    /// </summary>
    public IReadOnlyList<LayerKinds> Layers { get; init; } = [];

    /// <summary>The kinds it draws in layer <paramref name="layer"/>, or null for its tiers'.</summary>
    public IReadOnlyList<(string Item, int Weight)>? KindsIn(string layer)
    {
        for (int i = 0; i < Layers.Count; i++)
            if (Layers[i].Layer == layer) return Layers[i].Kinds;
        return null;
    }
}

/// <summary>The kinds by weight a zone draws in layer of space <paramref name="Layer"/> (space-layers), whatever the distance from the hull.</summary>
public sealed record LayerKinds(string Layer, IReadOnlyList<(string Item, int Weight)> Kinds);

/// <summary>
/// The kinds by weight a zone draws at <paramref name="From"/> cells or more from the hull's box, measured
/// as <c>max(dx, 2·dy)</c> (rows count double: the world is half as tall), up to where the next tier starts.
/// </summary>
public sealed record DebrisTier(int From, IReadOnlyList<(string Item, int Weight)> Kinds);

/// <summary>Where a zone's pieces spawn: a record for each way of anchoring them.</summary>
public abstract record ZoneAnchor;

/// <summary>
/// By the hull: in its rows and <paramref name="Margin"/> more above and below, from <paramref name="Lead"/>
/// cells right of it to as far left of it. That box, the hull grown so, is the stream's. A piece starts
/// farther right past every hero's <see cref="Debris.View"/> that holds its start, so none sees it appear.
/// </summary>
public sealed record ByHull(int Margin, int Lead) : ZoneAnchor;

/// <summary>
/// By the hull, in two bands with a gap: the rows <paramref name=From/> to <paramref name=To/> beyond
/// its top row and as far below its bottom row, from <paramref name=Lead/> cells right of it to as far left
/// of it (0054), starting farther right as the stream's pieces do. Not a stream's box: the far field
/// spawns in it as anywhere.
/// </summary>
public sealed record HullBand(int From, int To, int Lead) : ZoneAnchor;

/// <summary>
/// Round every hero out past every stream's box, at the cell it last reported (0052): on a ring from
/// half-box <paramref name="RingFrom"/> out to <paramref name="RingTo"/> round it, never in a stream's box
/// nor in any hero's <see cref="Debris.View"/>, while fewer than
/// <paramref name="PerHero"/> of the zone are in its <paramref name="Keep"/> box. A piece out of every
/// hero's keep box for <paramref name="Linger"/> ticks, or out of every <paramref name="Hard"/> box at
/// all, is gone.
/// </summary>
public sealed record AroundHeroes(int PerHero, HalfBox RingFrom, HalfBox RingTo, HalfBox Keep, HalfBox Hard, int Linger) : ZoneAnchor;

/// <summary>A box round a cell: <paramref name="X"/> cells either way across, <paramref name="Y"/> up and down.</summary>
public sealed record HalfBox(int X, int Y);

/// <summary>
/// How many looks each kind of debris has, its pictures under the client's <c>art/debris</c>, and the one a piece wears:
/// picked by its id, so every peer draws a piece alike and the Handbook records the look seen (0066). A kind not
/// listed has one look, its item's picture.
/// </summary>
public static class Looks
{
    public static readonly IReadOnlyList<(string Kind, int Count)> All =
    [
        ("scrapChunk", 12), ("hullPlate", 12), ("cargoCrate", 8), ("supplyPod", 4), ("fridge", 2),
        ("hullSection", 1), ("cargoContainer", 1), ("machineBlock", 1), ("cableRack", 1), ("tankCluster", 1), ("shieldSlab", 1), ("fuelDrum", 1),
        ("soilClod", 3),
        ("asteroid", 6), ("asteroidSmall", 6), ("asteroidLarge", 6), ("asteroidRich", 6),
        ("engineBlock", 4), ("cargoHold", 4), ("podCluster", 4),
        ("parcel", 1), ("deliveryCrate", 1), ("confiscated", 1),
        // The stretches' (docs/decisions/2026-11-15-stretches-of-space.md): five druses; the case, the drum, the double bottom and the bundle.
        ("iceBlock", 5), ("contrabandCrate", 4),
    ];

    /// <summary>How many looks <paramref name="kind"/> has: one for a kind with no pictures of its own.</summary>
    public static int CountOf(string kind)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Kind == kind) return All[i].Count;
        return 1;
    }

    /// <summary>The look piece <paramref name="piece"/> of <paramref name="kind"/> wears, from 0: its id round its kind's looks.</summary>
    public static int Of(string kind, int piece) => piece % CountOf(kind);
}

/// <summary>One kind of thing a container holds: between <paramref name="Min"/> and <paramref name="Max"/> of <paramref name="Item"/>, in one of <paramref name="OneIn"/> of them.</summary>
public sealed record LootEntry(string Item, int Min, int Max, int? OneIn = null);

/// <summary>
/// What a container opens into when caught, or a wreck breaks into, drawn entry by entry in order from the world's Rng: the
/// count first, in [Min, Max], after the one-in roll when there is one.
/// </summary>
public static class Loot
{
    public static readonly IReadOnlyList<(string Container, IReadOnlyList<LootEntry> Entries)> All =
    [
        ("cargoCrate",
        [
            new("planks", 3, 6),
        ]),
        // The farm's seeds come from supply pods (0060): one or two in every other pod; and from soil clods. A canister in
        // every other pod too (scarce-oxygen), and a ration (food-and-the-body).
        ("supplyPod",
        [
            new("canister", 1, 1, OneIn: 2),
            new("ration", 1, 1, OneIn: 2),
            new("scrap", 6, 6),
            new("seed", 1, 2, OneIn: 2),
        ]),
        // A galley's fridge (food-and-the-body): space's food, and its only canned meat.
        ("fridge",
        [
            new("ration", 1, 3),
            new("cannedMeat", 0, 2),
        ]),
        // A clod of some ship's farm, its sprout still in it: seeds always, and a little soil.
        ("soilClod",
        [
            new("seed", 1, 3),
            new("soil", 1, 2),
        ]),
        // Wreckage breaks into what it was made of (Wreckage).
        ("hullSection",
        [
            new("hullPlate", 2, 3),
            new("scrapChunk", 2, 4),
        ]),
        ("cargoContainer",
        [
            new("planks", 8, 12),
            new("scrapChunk", 1, 2),
            new("gear", 1, 2, OneIn: 4),
            new("wire", 2, 4, OneIn: 4),
        ]),
        ("machineBlock",
        [
            new("gear", 2, 4),
            new("hullPlate", 1, 2),
            new("scrapChunk", 1, 2),
            new("rotor", 1, 1, OneIn: 4),
        ]),
        // A sure circuit, one a rack; racks are rare and derelicts seldom hold one, sentries drop two or three (economy
        // rework), so the assembler makes the most.
        ("cableRack",
        [
            new("wire", 6, 10),
            new("scrapChunk", 1, 2),
            new("circuit", 1, 1),
        ]),
        ("tankCluster",
        [
            new("canister", 2, 3),
            new("scrapChunk", 1, 1),
        ]),
        // What is left of a fuel drum once it burst (fuel-drums).
        ("fuelDrum",
        [
            new("scrapChunk", 1, 1),
        ]),
        ("shieldSlab",
        [
            new("hullPlate", 5, 7),
            new("scrapChunk", 1, 2),
        ]),
        ("asteroid",
        [
            new("asteroidOre", 3, 5),
        ]),
        // The asteroid's kinds (0056): a hit point buys a little more ore the bigger the rock, and twice it in the rich.
        ("asteroidSmall",
        [
            new("asteroidOre", 1, 2),
        ]),
        ("asteroidLarge",
        [
            new("asteroidOre", 6, 9),
        ]),
        ("asteroidRich",
        [
            new("asteroidOre", 8, 12),
        ]),
        // Derelicts (0056): the wrecks' own loot, some five wrecks' worth in one place, so a sortie's air goes on breaking, not searching.
        ("engineBlock",
        [
            new("gear", 10, 16),
            new("hullPlate", 5, 8),
            new("scrapChunk", 5, 8),
            new("wire", 4, 8),
            new("rotor", 1, 2),
            new("circuit", 1, 1, OneIn: 6),
        ]),
        ("cargoHold",
        [
            new("planks", 36, 54),
            new("hullPlate", 3, 5),
            new("scrapChunk", 4, 6),
            new("gear", 3, 5),
            new("wire", 6, 10, OneIn: 2),
            new("canister", 1, 2, OneIn: 3),
        ]),
        // The confiscated container (2026-11-08-mafia-deliveries): parts of about its 1500 credits, now and then a piece of the mafia's gear.
        ("confiscated",
        [
            new("plate", 6, 10),
            new("wire", 8, 12),
            new("circuit", 2, 3),
            new("coil", 1, 2),
            new("glass", 4, 6, OneIn: 2),
            new("arcShard", 1, 1, OneIn: 12),
            new("powerDriver", 1, 1, OneIn: 24),
            new("plasmaCutter", 1, 1, OneIn: 30),
        ]),
        // The stretches' (docs/decisions/2026-11-15-stretches-of-space.md): the ice belt's blocks, melted into water; the drift's crates, each a hold of contraband.
        ("iceBlock",
        [
            new("ice", 6, 10),
        ]),
        // A smuggler's hold: its contraband, and now and then the black market's own gear, free (stretches; unique finds to come).
        ("contrabandCrate",
        [
            new(Stretches.Contraband, 1, 1),
            new("powerDriver", 1, 1, OneIn: 16),
            new("plasmaCutter", 1, 1, OneIn: 20),
        ]),
        // The farthest prize: air for the way home, and now and then a circuit.
        ("podCluster",
        [
            new("canister", 5, 8),
            new("scrapChunk", 5, 8),
            new("hullPlate", 3, 5),
            new("wire", 6, 10),
            new("circuit", 1, 1, OneIn: 3),
        ]),
    ];

    /// <summary>What <paramref name="item"/> opens into, or null when it is no container.</summary>
    public static IReadOnlyList<LootEntry>? Of(string item)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Container == item) return All[i].Entries;
        return null;
    }
}
