using System.Diagnostics.CodeAnalysis;

namespace Stillwake.Content;

/// <summary>Something a hero carries, by the id saves store: never rename one.</summary>
/// <param name="Stack">The most of it one inventory slot holds.</param>
/// <param name="Yields">
/// Smelted at a fed station into these: salvage, caught as debris, into materials and canisters, never more
/// salvage; silicon on into glass, where it is hotter.
/// </param>
/// <param name="SmeltTicks">Ticks at full speed a fed station takes to smelt one; given with <paramref name="Yields"/>.</param>
/// <param name="Heat">How hot a fed station must be to smelt it (<see cref="Station.Heat"/>): the furnace's 1, or the electric smelter's 2.</param>
/// <param name="Process">
/// What a fed station does to it, matched to the station's <see cref="Station.Process"/>: "smelt" (a furnace, the
/// electric smelter), "crush" (the crusher), "grow" (a grow capsule) or "ferment" (the fermenter). At a station of another
/// process it sits in the input, never worked.
/// </param>
/// <param name="Byproducts">
/// What one gives besides its yields only by chance, each entry a loot roll (<see cref="LootEntry"/>, its <c>OneIn</c> the
/// chance): ore's quartz, a fruit's seed. Drawn from the world's Rng as the work completes, and as a raw food is eaten; its
/// outputs must take every entry's most.
/// </param>
/// <param name="SmeltTakes">How many of it one smelt works, all taken as it completes: a fed station waits for them in its input.</param>
/// <param name="BurnTicks">Ticks a fire, a furnace's or a burner generator's, burns on one: a fuel.</param>
/// <param name="Equip">Equipment: the kind of a hero's equipment slot it is worn in, of <c>Inventory.Equipment</c>; none for anything else.</param>
/// <param name="Capacity">
/// The most charge one holds, stored as <see cref="Charge"/> says: a battery, a general store any electric
/// tool runs on. Only for a stack of one, and never in a cost, so paying with one never destroys its charge.
/// </param>
/// <param name="Draw">
/// An electric tool or a toy: what it draws every tick it runs or is on, hitting or not, in thousandths of a power-tick (stored
/// charge, <see cref="Charge"/>), from the belt's batteries. Held, the energy bar shows; its card shows the draw.
/// </param>
/// <param name="Gear">
/// What a hero keeps when it dies: its tools, what it wears and the batteries. Everything else it carries is
/// left where it died, a body for anyone to pick up (0061).
/// </param>
/// <param name="Group">Where a sort puts it (0008): its group first, in <see cref="ItemGroup"/>'s order, then its id.</param>
/// <param name="Tank">
/// A helmet: the air it holds past the lungs, in units, its own part of the hero's air while worn (air-segments); 0 for anything else.
/// </param>
/// <param name="Switch">A body with a mode its wearer switches on and off, by V or its key on the tablet's edge (2026-11-03-the-regen-suit).</param>
/// <param name="Low">
/// A helmet or a body: the degrees it adds to how cold its wearer withstands, negative (gear-roles), summed with the other worn
/// piece's from <see cref="Temperature.BareLow"/>; null for anything else.
/// </param>
/// <param name="High">A helmet or a body: the degrees it adds to how hot its wearer withstands (gear-roles), summed as <paramref name="Low"/> from <see cref="Temperature.BareHigh"/>.</param>
public sealed record ItemSpec(
    string Id,
    int Stack,
    IReadOnlyList<(string Item, int Count)>? Yields = null,
    int? SmeltTicks = null,
    int Heat = 1,
    string Process = "smelt",
    IReadOnlyList<LootEntry>? Byproducts = null,
    int SmeltTakes = 1,
    int? BurnTicks = null,
    string? Equip = null,
    int? Capacity = null,
    int? Draw = null,
    bool Gear = false,
    ItemGroup Group = ItemGroup.Material,
    int Tank = 0,
    bool Switch = false,
    int? Low = null,
    int? High = null);

/// <summary>The groups a sort orders a bag or a crate by (0008), in this order: tools first, the rest last.</summary>
public enum ItemGroup
{
    Tool,
    Wearable,
    /// <summary>Materials, parts and what the farm grows: the default.</summary>
    Material,
    /// <summary>What caught debris becomes, smelted into materials.</summary>
    Salvage,
    /// <summary>Never carried but in creative mode: containers, wreckage, derelicts; and the drone, a bay's.</summary>
    Other,
}

/// <summary>
/// Everything a hero carries. Every material is an item by the same id; the salvage items are what
/// debris becomes when caught; a container caught opens, a wreck broken too; parts are crafted, but the
/// circuit, salvaged.
/// </summary>
public static class Items
{
    public static readonly IReadOnlyList<ItemSpec> All =
    [
        // Four smelted into an iron at any furnace (2026-11-08-scrap-to-iron): where scrap piles up, at a loss on purpose.
        new("scrap", 999, Yields: [("iron", 1)], SmeltTicks: 80, SmeltTakes: 4),
        // What the nailer fires (Content.Shots), made of scrap at the pod.
        new("nail", 250),
        new("iron", 999),
        // Liquids are kept in tanks and cisterns, not crates (industrial-oxygen): a few a slot.
        new("canister", 5),
        // Eaten (food-and-the-body): a meal each, from supply pods and fridges.
        new("ration", 20),
        new("cannedMeat", 20),
        // The black market's stimulant (food-tuning): eaten like a meal, the lungs hold more.
        new("stim", 10),
        // Cooked at the galley: a meal each.
        new("porridge", 20),
        new("hash", 20),
        new("broth", 20),
        new("roast", 20),
        new("stew", 20),
        new("planks", 200, BurnTicks: 400),
        new("scrapChunk", 250, Yields: [("scrap", 4)], SmeltTicks: 60, Group: ItemGroup.Salvage),
        new("hullPlate", 250, Yields: [("iron", 2), ("scrap", 1)], SmeltTicks: 100, Group: ItemGroup.Salvage),
        // Dug out of a planet's stone (0077): bulk, crushed into gravel with now and then a quartz, or built back as stone.
        // Players see "Rock".
        new("rock", 999, Yields: [("gravel", 2)], SmeltTicks: 160, Process: "crush", Byproducts: [new("quartz", 1, 1, OneIn: 12)], Group: ItemGroup.Salvage),
        // Broken out of asteroids (0054): crushed into iron ore and gravel, a quartz one time in two, the only silicon space gives.
        new("asteroidOre", 250, Yields: [("ironOre", 1), ("gravel", 2)], SmeltTicks: 120, Process: "crush", Byproducts: [new("quartz", 1, 1, OneIn: 2)], Group: ItemGroup.Salvage),
        // The crusher's: iron ore smelted at the furnace; quartz into silicon where it is hot, at the electric smelter; gravel
        // four to a glass there too, and into soil and stone's own uses.
        new("ironOre", 250, Yields: [("iron", 1)], SmeltTicks: 80),
        new("quartz", 250, Yields: [("silicon", 1)], SmeltTicks: 120, Heat: 2),
        new("gravel", 999, Yields: [("glass", 1)], SmeltTicks: 160, Heat: 2, SmeltTakes: 4),
        // Dug out of a planet's caves (0080): copper ore from its veins, an ingot an ore at the furnace's heat, as slow as rock.
        new("copperOre", 250, Yields: [("copper", 1)], SmeltTicks: 160, Group: ItemGroup.Salvage),
        new("copper", 250),
        // From ice veins and crystals; melted into a bottle of water at the furnace (water), the jump's and the engine's cost to come.
        new("ice", 50, Yields: [(Water.Item, 1)], SmeltTicks: 40),
        // A glass bottle of melted ice, poured into a cistern (water); a few a slot, as canisters.
        new(Water.Item, 5),
        // Broken off the deep's crystals and out of geodes: for sensors and machine modules to come.
        new("crystal", 100),
        // Off the violet glowcaps: the farm's second crop, grown as a seed is into three glowberries, whose crushing gives back
        // 1.1 spores on average, so a farm of them keeps itself where seeds slowly run out (fruit-not-biomass). Had only on a planet.
        new("spore", 250, Yields: [("glowberry", 3)], SmeltTicks: 9600, Process: "grow"),
        // Flakes out of the glinting mica in cave walls: for sensors and the radar to come.
        new("mica", 250),
        // Lodestone, a natural magnet, out of the heat's cracks over the bedrock: a motor's magnet.
        new("magnetite", 250),
        // Yellow lumps out of the deep stone's pockets (blasting-charge): the blasting charge's.
        new("sulfur", 250),
        // What the deep caches give (blasting-charge): sold at the market's terminal, used in nothing.
        new("opal", 50),
        // Two sulfur in an iron tube (blasting-charge): thrown, it bursts where it lands, breaking the ground round it.
        new("blastCharge", 50),
        // Out of the ruins (0085): scrap of their alloy, a cell of wall dug or a spire cache opened; walls of it built.
        new("alloyScrap", 250),
        // What the arc makers' homes give (0091): the cloth of their rugs and banners, which burns till the ship makes things of
        // it; a whole lamp of theirs, kept till its blueprint comes.
        new("cloth", 200, BurnTicks: 200),
        new("arcLamp", 10),
        // A shard of the sky the arc makers built round (0096): four from a spire's cradle, one from a home's niche; each is an
        // arc module (0086). Kept, as tools are, when a hero dies.
        new("arcShard", 8, Gear: true, Group: ItemGroup.Tool),
        // Made of that relic at the circuit assembler (0086): fitted into an electric station, twice its speed for twice its
        // power (Modules). Gear, kept when a hero dies.
        new("arcModule", 1, Gear: true, Group: ItemGroup.Tool),
        // Containers: caught, they open into their loot (Loot), and are never carried.
        new("supplyPod", 1, Group: ItemGroup.Other),
        new("fridge", 1, Group: ItemGroup.Other),
        new("cargoCrate", 1, Group: ItemGroup.Other),
        // Wreckage: broken by a weapon into its loot (Wreckage), and never carried either.
        new("hullSection", 1, Group: ItemGroup.Other),
        new("cargoContainer", 1, Group: ItemGroup.Other),
        new("machineBlock", 1, Group: ItemGroup.Other),
        new("cableRack", 1, Group: ItemGroup.Other),
        new("tankCluster", 1, Group: ItemGroup.Other),
        new("shieldSlab", 1, Group: ItemGroup.Other),
        // A fuel drum, bursting as it breaks (fuel-drums).
        new("fuelDrum", 1, Group: ItemGroup.Other),
        // A clod of some ship's farm, drifting with a sprout: seeds and soil when broken.
        new("soilClod", 1, Group: ItemGroup.Other),
        new("asteroid", 1, Group: ItemGroup.Other),
        new("asteroidSmall", 1, Group: ItemGroup.Other),
        new("asteroidLarge", 1, Group: ItemGroup.Other),
        new("asteroidRich", 1, Group: ItemGroup.Other),
        // Derelicts, in the far field's outer tiers alone (0056): big, slow to break, rich in what wrecks give.
        new("engineBlock", 1, Group: ItemGroup.Other),
        new("cargoHold", 1, Group: ItemGroup.Other),
        new("podCluster", 1, Group: ItemGroup.Other),
        // The mafia's deliveries (2026-11-08-mafia-deliveries): a parcel caught whole, a crate and the seized container broken.
        new("parcel", 1, Group: ItemGroup.Other),
        new("deliveryCrate", 1, Group: ItemGroup.Other),
        new("confiscated", 1, Group: ItemGroup.Other),
        // The stretches' wreckage (docs/decisions/2026-11-15-stretches-of-space.md): an ice block broken into ice, a contraband crate into its contraband.
        new("iceBlock", 1, Group: ItemGroup.Other),
        new("contrabandCrate", 1, Group: ItemGroup.Other),
        // The mafia's goods out of a contraband crate: sold at the market's terminal for their worth (terminal-market).
        new(Stretches.Contraband, 50),
        // Parts, made at the Fabricator (Crafts) of materials; then assemblies, of parts.
        new("wire", 250),
        new("plate", 250),
        new("gear", 250),
        new("tube", 250),
        new("rotor", 100),
        // A rotor wound with copper round a lodestone, at the Former: what radar and the engine will be built of.
        new("motor", 50),
        new("frame", 100),
        new("coil", 200),
        // Smelted from quartz at the electric smelter (0057): circuits and solar cells.
        new("silicon", 250),
        new("glass", 250),
        // Salvaged from cable racks and derelicts (Loot), and made at the circuit assembler of silicon and wire (0057).
        new("circuit", 100),
        // Silicon, glass and wire, made at the circuit assembler: what a solar panel is built of.
        new("solarCell", 100),
        // The light-sensitive sheet of a solar panel: no craft makes one and nothing drops one, only a panel taken apart
        // gives it back, so the wreck's own panel can always be built again, and no second one.
        new("photoPanel", 20),
        // Two circuits driving a rotor through a coil, made at the circuit assembler: what slides a launch platform's deck
        // open, the last part built of what space gives (the drop pod's, to come).
        new("deckDrive", 50),
        // The ship computer's, the radar's and the drop pod's parts, at the circuit assembler of what space gives: the last made before a planet.
        new("processor", 50),
        new("display", 50),
        new("transceiver", 50),
        // The engine's parts, of what a planet gives (ruins' alloy, the deepest band's magnetite in a motor, the deep's crystal):
        // the last made. A nozzle and a fuel pump at the Former, an igniter at the circuit assembler.
        new("nozzle", 20),
        new("fuelPump", 20),
        new("igniter", 20),
        // Made at the circuit assembler: docked in a drone bay it charges and flies items about (0062); a stack of one, a battery of its own.
        new("drone", 1, Capacity: Charge.Drone, Group: ItemGroup.Other),
        // Its kin for space (salvage-drones): a battery as a drone's, and a canister's air from its bay to fly out on.
        new("salvageDrone", 1, Capacity: Charge.Drone, Group: ItemGroup.Other),
        // The farm (fruit-not-biomass): a seed grows in a grow capsule into four fruit, each eaten, or crushed into biomass and,
        // one time in five, its seed: 0.8 a crop, so the farm slowly eats seeds and supply pods refill it. A glowberry gives a
        // spore one time in 3 and another one time in 30: 1.1 a crop of three. Biomass ferments into biofuel, at the fermenter only (power-chain).
        new("seed", 100, Yields: [("fruit", 4)], SmeltTicks: 9600, Process: "grow"),
        new("fruit", 100, Yields: [("biomass", 1)], SmeltTicks: 40, Process: "crush", Byproducts: [new("seed", 1, 1, OneIn: 5)]),
        new("glowberry", 100, Yields: [("biomass", 1)], SmeltTicks: 40, Process: "crush", Byproducts: [new("spore", 1, 1, OneIn: 3), new("spore", 1, 1, OneIn: 30)]),
        // Pressed at the Former of rock and planks: what a grow capsule is built on.
        new("soil", 999),
        new("biomass", 250, Yields: [("biofuel", 1)], SmeltTicks: 160, Process: "ferment"),
        // A litre can of the engine's, the drop pod's and the biofuel generator's fuel, poured into their stores (fuel-liquid): 20
        // a stack, 20 litres. The furnace and the burner generator burn it four times as long as a plank.
        new("biofuel", 20, BurnTicks: 1600),
        // What a planet's grazers give besides biomass (Creatures): hide for the cape; fat, a fuel burning twice a plank, or
        // fermented into biofuel as biomass is, so hunting fuels the ship. In a fuel slot it burns, in the fermenter it ferments.
        new("hide", 100),
        new("fat", 100, Yields: [("biofuel", 1)], SmeltTicks: 160, BurnTicks: 800, Process: "ferment"),
        // Tools, made as parts are.
        // Every hero comes aboard with one (Inventory.Kit, 0107): it builds plans and takes marks apart.
        new("screwdriver", 1, Gear: true, Group: ItemGroup.Tool),
        new("fireAxe", 1, Gear: true, Group: ItemGroup.Tool),
        new("harpoon", 1, Gear: true, Group: ItemGroup.Tool),
        new("grapple", 1, Gear: true, Group: ItemGroup.Tool),
        // A gun (Content.Shots): one nail a shot.
        new("nailer", 1, Gear: true, Group: ItemGroup.Tool),
        // A gun of a sky shard (2026-10-27-the-railgun): a nail a shot and the belt's charge for it.
        new("railgun", 1, Gear: true, Group: ItemGroup.Tool),
        // Electric: draws from the belt's batteries while it drills (0053, 0054); a power-tick a tick, so a battery lasts it 90 s (lighter-tools).
        new("drill", 1, Draw: 1000, Gear: true, Group: ItemGroup.Tool),
        // Electric: a builder working a 2×2 square while the belt pays its draw, one cell flat (power-driver).
        new("powerDriver", 1, Draw: 1000, Gear: true, Group: ItemGroup.Tool),
        // The salvage tools (salvage-tools): two electric, run as the drill is; two swung or thrust. The grinder draws
        // twice the drill, its price for three times the drill on wrecks (lighter-tools).
        new("grinder", 1, Draw: 2000, Gear: true, Group: ItemGroup.Tool),
        new("plasmaCutter", 1, Draw: 1000, Gear: true, Group: ItemGroup.Tool),
        new("spear", 1, Gear: true, Group: ItemGroup.Tool),
        new("sledgehammer", 1, Gear: true, Group: ItemGroup.Tool),
        // Swung as the axe, for stone once the drill is flat (the-pickaxe).
        new("pickaxe", 1, Gear: true, Group: ItemGroup.Tool),
        // The inventor's toys (Toys), switched on from the bag, each drawing while on. Provisional (inventor-toys): a battery runs the
        // lamp drone alone ten minutes, the scanner seven and a half, the reel half an hour.
        new(Toys.Lamp, 1, Draw: 150, Gear: true, Group: ItemGroup.Tool),
        new(Toys.Scanner, 1, Draw: 200, Gear: true, Group: ItemGroup.Tool),
        new(Toys.Reel, 1, Draw: 50, Gear: true, Group: ItemGroup.Tool),
        // Equipment, worn in a slot of its kind (Inventory.Equipment).
        new("jetpack", 1, Equip: "back", Gear: true, Group: ItemGroup.Wearable),
        // Holds charge for any electric tool, worn on the belt; filled at a charging station.
        new("battery", 1, Equip: "belt", Capacity: Charge.Battery, Gear: true, Group: ItemGroup.Wearable),
        // A battery wound round a sky shard at the arc bench (0099): three batteries' charge, worn and filled as one is.
        new("accumulator", 1, Equip: "belt", Capacity: Charge.Accumulator, Gear: true, Group: ItemGroup.Wearable),
        // The basic suit (2026-10-27-suits-are-worn): the helmet's tank the hero's air while worn; each piece adds its degrees
        // to how cold and how hot its wearer withstands (gear-roles), the pair −110° / +50°; both free at the pod.
        new(Helmet.Basic, 1, Equip: Helmet.Slot, Gear: true, Group: ItemGroup.Wearable, Tank: 25, Low: -50, High: 10),
        new(Suit.Basic, 1, Equip: Suit.Slot, Gear: true, Group: ItemGroup.Wearable, Low: -60, High: 10),
        new(Suit.Regen, 1, Equip: Suit.Slot, Gear: true, Group: ItemGroup.Wearable, Switch: true, Low: -60, High: 10),
        new(Suit.Heat, 1, Equip: Suit.Slot, Gear: true, Group: ItemGroup.Wearable, Low: -50, High: 20),
        // For the jetpack's long flights (2026-11-03-the-heavy-helmet): 100, not twice 45, so it reads as more than a doubling.
        new(Helmet.Heavy, 1, Equip: Helmet.Slot, Gear: true, Group: ItemGroup.Wearable, Tank: 80, Low: -50, High: 10),
        // Air or warmth in the head slot (gear-roles): the heated one, made in space, trades the heavy one's air and some heat for cold.
        new(Helmet.Heated, 1, Equip: Helmet.Slot, Gear: true, Group: ItemGroup.Wearable, Tank: 50, Low: -90, High: 0),
        // The heat suit's helmet, made on the planet: heat for cold.
        new(Helmet.HeatProof, 1, Equip: Helmet.Slot, Gear: true, Group: ItemGroup.Wearable, Tank: 25, Low: -30, High: 30),
        // Softens enemies' blows and the cold a fifth (2026-10-27-the-cape-is-worn).
        new(Cape.Item, 1, Equip: Cape.Slot, Gear: true, Group: ItemGroup.Wearable),
    ];

    private static readonly Dictionary<string, ItemSpec> ById = All.ToDictionary(i => i.Id, StringComparer.Ordinal);

    /// <summary>The item by its id; throws for an id that is none.</summary>
    public static ItemSpec Get(string id) => ById[id];

    public static bool TryGet(string id, [MaybeNullWhen(false)] out ItemSpec spec) => ById.TryGetValue(id, out spec);
}

/// <summary>
/// A hero's inventory, which starts empty: <see cref="Slots"/> slots of its own, the first row the hotbar,
/// then its equipment, a slot for each kind in <see cref="Equipment"/>: the head (a helmet), the back, three on the belt,
/// then the body, the helmet's mount (its lamp) and the cape, last so older slots keep their places. Giving, taking and picking up use only its own slots; a slot of equipment holds only an item
/// whose <c>Equip</c> is its kind.
/// </summary>
public static class Inventory
{
    /// <summary>The most an inventory's own slots can come to (2026-10-30-room-upgrades); <see cref="Start"/> are open at first, the rest by <see cref="Upgrades"/>.</summary>
    public const int Slots = 38;

    /// <summary>The own slots open from the start: the hotbar and two rows.</summary>
    public const int Start = 27;

    /// <summary>The belt slots open from the start, of those in <see cref="Equipment"/>.</summary>
    public const int BeltStart = 1;

    /// <summary>The first row of <see cref="Slots"/>, chosen with keys 1 to 9: a sort leaves it as it is (0008).</summary>
    public const int Hotbar = 9;

    /// <summary>How far a stash reaches, in cells from the hero's cell to a crate's nearest, through walls (2026-11-06-quick-stash).</summary>
    public const int StashReach = 12;

    /// <summary>
    /// What every hero comes aboard with, into its first slots (0107): the screwdriver that builds. Cables and pipes are laid from
    /// the plan (plan modes).
    /// </summary>
    public static readonly IReadOnlyList<(string Item, int Count)> Kit = [(Screwdrivers.Basic.Item, 1)];

    /// <summary>The kinds of the equipment slots, in slot order after <see cref="Slots"/>.</summary>
    public static readonly IReadOnlyList<string> Equipment = [Helmet.Slot, "back", "belt", "belt", "belt", Suit.Slot, Cape.Slot];

    /// <summary>
    /// The trash (trash-slot), after the equipment: a stack moved in replaces what it held, which is gone. Nothing but a move
    /// naming it reaches it, so it is neither paid from, given into, sorted, stashed nor left in a body.
    /// </summary>
    public static readonly int Trash = Slots + Equipment.Count;

    /// <summary>Every slot of an inventory: its own, then its equipment, then the trash.</summary>
    public static readonly int Total = Trash + 1;
}

/// <summary>Stacks on the floor.</summary>
public static class Floor
{
    /// <summary>
    /// Ticks before a peer may pick up a stack it dropped itself: walking on, it would take it straight
    /// back. Anyone else may at once.
    /// </summary>
    public const int OwnPickupDelay = 40;

    /// <summary>How fast a stack is thrown forward, in thousandths of a cell a tick: about six cells.</summary>
    public const int ThrowSpeed = 400;

    /// <summary>How fast a stack is thrown up, in thousandths of a cell a tick.</summary>
    public const int ThrowLift = 300;

    /// <summary>
    /// A creature's loot sprays out of it (2026-10-29-kill-feel): dealt into at most this many pieces, a unit each, the rest
    /// riding on each item's last; every item at least one piece.
    /// </summary>
    public const int SprayMost = 6;

    /// <summary>
    /// What a burst breaks is thrown out of where it burst in at most this many pieces, every item at least one
    /// (2026-11-16-loot-pieces): a dozen objects in the crater rather than a stack a cell carpeting it.
    /// </summary>
    public const int BurstPieces = 14;

    /// <summary>A sprayed piece's speed across, away from the striker, and up, in thousandths of a cell a tick: a draw between the two.</summary>
    public const int SprayLeast = 60, SprayFastest = 200, SprayLiftLeast = 200, SprayLiftMost = 320;

    /// <summary>
    /// Afloat, a sprayed piece flies this share of its speed in thousandths, up or down by a draw, rounded toward none: nothing
    /// slows it there, and past the grid's edge it is gone.
    /// </summary>
    public const int SpraySpaceShare = 300;

    /// <summary>
    /// How near a hero, in cells box distance from its middle, a stack nobody dropped flies to it and is picked up (the
    /// client's magnet, 2026-10-29-kill-feel); one it overlaps it picks up as ever.
    /// </summary>
    public const int PickUpReach = 2;

    /// <summary>
    /// How many whole cells round a hero's body (its stacks' cell) a hero touching it takes it all, as far as it fits: the body lying
    /// some five cells long holds them inside (the client's, 2026-10-29-body-bag).
    /// </summary>
    public const int BodyReach = 2;

    /// <summary>Inside the ship: what a stack gains falling each tick.</summary>
    public const int Gravity = 60;

    /// <summary>Inside the ship: a stack's fastest fall.</summary>
    public const int MaxFall = 1000;

    /// <summary>Inside the ship: what landing takes off a stack's speed.</summary>
    public const int Friction = 80;

    /// <summary>
    /// Inside the ship: the share of its speed, in thousandths, a stack keeps bouncing off what it hits, by what it is made of
    /// (2026-11-16-loot-pieces): soil and what grows thud, stone knocks once, metal rings twice, crystal bounces highest. Any
    /// item not named here bounces as stone.
    /// </summary>
    public static int BounceOf(string item) => Bounces.TryGetValue(item, out int share) ? share : StoneBounce;

    /// <summary>Below this speed, in thousandths of a cell a tick, a stack bouncing stops: no endless trembling on the floor.</summary>
    public const int BounceLeast = 150;

    private const int DullBounce = 0, StoneBounce = 250, MetalBounce = 400, CrystalBounce = 550;

    private static readonly Dictionary<string, int> Bounces = new(StringComparer.Ordinal)
    {
        ["soil"] = DullBounce,
        ["soilClod"] = DullBounce,
        ["biomass"] = DullBounce,
        ["spore"] = DullBounce,
        ["seed"] = DullBounce,
        ["fruit"] = DullBounce,
        ["glowberry"] = DullBounce,
        ["hide"] = DullBounce,
        ["fat"] = DullBounce,
        ["cloth"] = DullBounce,
        ["ration"] = DullBounce,
        ["porridge"] = DullBounce,
        ["hash"] = DullBounce,
        ["broth"] = DullBounce,
        ["roast"] = DullBounce,
        ["stew"] = DullBounce,
        ["iron"] = MetalBounce,
        ["copper"] = MetalBounce,
        ["ironOre"] = MetalBounce,
        ["copperOre"] = MetalBounce,
        ["magnetite"] = MetalBounce,
        ["nail"] = MetalBounce,
        ["plate"] = MetalBounce,
        ["gear"] = MetalBounce,
        ["wire"] = MetalBounce,
        ["tube"] = MetalBounce,
        ["hullPlate"] = MetalBounce,
        ["canister"] = MetalBounce,
        ["cannedMeat"] = MetalBounce,
        ["quartz"] = CrystalBounce,
        ["crystal"] = CrystalBounce,
        ["opal"] = CrystalBounce,
        ["arcShard"] = CrystalBounce,
        ["glass"] = CrystalBounce,
        ["silicon"] = CrystalBounce,
    };

    /// <summary>
    /// Out in space, where nothing falls or slows it, how fast a stack drifts back past the moving ship
    /// as debris does: past the grid's edge it is gone, thrown away.
    /// </summary>
    public const int SpaceDrift = 60;

    /// <summary>
    /// How many steps through what is built a stack inside it is pushed out to the nearest room cell:
    /// past a wall's thickness and out of the middle of the largest machine.
    /// </summary>
    public const int PushReach = 6;

    /// <summary>
    /// How long what a hero left where it died lies before it is gone, wherever it is: ten minutes at 20
    /// ticks a second (0061). Long enough to fly back for it; short enough that bodies never pile up.
    /// </summary>
    public const int BodyLasts = 12_000;

    /// <summary>
    /// How long any other stack lies on the floor after it was dropped before it is gone: ten minutes. The floor is
    /// worked every tick on every peer, so what is thrown away must not pile up.
    /// </summary>
    public const int Lasts = 12_000;
}
