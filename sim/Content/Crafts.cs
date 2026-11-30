using System.Diagnostics.CodeAnalysis;

namespace Stillwake.Content;

/// <summary>A part a queued station makes, one unit at a time: what one unit costs, how long it takes and how many it makes.</summary>
/// <param name="Item">The item made, <paramref name="Makes"/> a unit; the craft is named by it.</param>
/// <param name="Cost">Whole units of items one unit takes: all of a paid craft's taken when it is queued, one fed from a station's inputs a unit's as it begins.</param>
/// <param name="Ticks">Ticks one unit takes at full speed, 20 to a second.</param>
/// <param name="Makes">How many of its item a unit makes: a batch for ammunition (nailer-auto).</param>
public sealed record Craft(string Item, IReadOnlyList<(string Item, int Count)> Cost, int Ticks, int Makes = 1);

/// <summary>Every craft, by the item made: what each station of <see cref="Stations"/> makes is in its rows (the crafting module).</summary>
public static class Crafts
{
    public static readonly IReadOnlyList<Craft> All =
    [
        new("wire", [("scrap", 2)], Ticks: 30),
        new("plate", [("iron", 2)], Ticks: 60),
        new("gear", [("iron", 1)], Ticks: 60),
        new("tube", [("iron", 1)], Ticks: 60),
        new("rotor", [("gear", 1), ("wire", 2)], Ticks: 90),
        new("frame", [("plate", 3), ("tube", 2)], Ticks: 120),
        new("coil", [("wire", 4)], Ticks: 90),
        new("fireAxe", [("iron", 2), ("planks", 1)], Ticks: 60),
        // Free at the pod, made again should one be lost: without it nothing is built (0107), not even the furnace.
        new("screwdriver", [], Ticks: 20),
        // A tube and its line of wire, no coil: the first ring's, so salvage comes in from the first iron on (first-hour-pace).
        new("harpoon", [("tube", 1), ("wire", 8)], Ticks: 100),
        // The climber's harpoon (grapple-climbs): a sturdier tube, a geared winch and its motor's coil.
        new("grapple", [("tube", 2), ("gear", 2), ("coil", 1), ("wire", 8)], Ticks: 120),
        // The first gun (shots-are-the-sims): after the harpoon, as what it fights is only met flying; the axe's time.
        new("nailer", [("tube", 1), ("plate", 2), ("wire", 2)], Ticks: 60),
        // Ten nails of ten scrap in a second (nailer-auto): a gun firing three a second needs them in handfuls.
        new("nail", [("scrap", 10)], Ticks: 20, Makes: 10),
        // Of the deep's sulfur (blasting-charge): had only after a planet's been dug.
        new("blastCharge", [("sulfur", 2), ("tube", 1)], Ticks: 40),
        // Free, a convention: the hero has to go and take them (2026-10-27-suits-are-worn). Five seconds each at the pod.
        new("helmet", [], Ticks: 20),
        new("suit", [], Ticks: 20),
        // Of the ruins' cloth and a grazer's hide, at the Former (2026-10-27-the-cape-is-worn): none before the first planet.
        new("cape", [("cloth", 2), ("hide", 2)], Ticks: 60),
        new("jetpack", [("frame", 1), ("tube", 3), ("coil", 2), ("gear", 2), ("canister", 1), ("wire", 4)], Ticks: 240),
        new("battery", [("plate", 2), ("coil", 2), ("wire", 4), ("circuit", 1)], Ticks: 120),
        // The basic helmet plated over and wound in heating coils (gear-roles): space parts only, so it is made before a landing.
        new(Helmet.Heated, [("helmet", 1), ("coil", 2), ("wire", 2), ("plate", 2)], Ticks: 120),
        // Mica for its weave and the planet's alloy for its seams (2026-11-14-heat-limits): so after a landing.
        new("heatSuit", [("mica", 4), ("alloyScrap", 4), ("plate", 2), ("tube", 2)], Ticks: 240),
        // Its pair (gear-roles): the basic helmet tiled in mica and the planet's alloy, behind heat glass.
        new(Helmet.HeatProof, [("helmet", 1), ("mica", 2), ("alloyScrap", 2), ("glass", 1)], Ticks: 120),
        new("drill", [("frame", 1), ("rotor", 2), ("coil", 2), ("gear", 4), ("tube", 2), ("circuit", 2)], Ticks: 240),
        // The salvage tools (salvage-tools), all at the workbench: the grinder round a planet's motor, so after a landing;
        // the spear and the sledgehammer of the first parts.
        new("grinder", [("motor", 1), ("plate", 2), ("gear", 2), ("coil", 1), ("circuit", 2)], Ticks: 240),
        new("spear", [("tube", 2), ("plate", 2), ("wire", 2)], Ticks: 120),
        new("sledgehammer", [("plate", 4), ("tube", 1), ("planks", 1)], Ticks: 120),
        // The drill's fallback underground (the-pickaxe): two plates for its spike, cut from a rib, and a tube for its haft, all of the first wrecks.
        new("pickaxe", [("plate", 2), ("tube", 1)], Ticks: 90),
        // The inventor's toys at the workbench (inventor-toys), of the first parts and a salvaged circuit; provisional. The lamp drone
        // hovers on a rotor round its coil's light; the scanner reads through its circuits; the reel winds its thread on a geared tube.
        new(Toys.Lamp, [("rotor", 1), ("plate", 1), ("coil", 1), ("circuit", 1)], Ticks: 120),
        new(Toys.Scanner, [("coil", 1), ("circuit", 2), ("wire", 4)], Ticks: 120),
        new(Toys.Reel, [("gear", 2), ("tube", 1), ("wire", 6)], Ticks: 90),
        // Electronics, at the circuit assembler: of silicon and wire, and with glass, a solar cell.
        new("circuit", [("silicon", 1), ("wire", 3)], Ticks: 120),
        new("solarCell", [("silicon", 1), ("glass", 2), ("wire", 2)], Ticks: 150),
        new("processor", [("circuit", 6), ("silicon", 3), ("coil", 2)], Ticks: 360),
        new("display", [("glass", 4), ("circuit", 2), ("wire", 6)], Ticks: 240),
        new("transceiver", [("coil", 4), ("circuit", 3), ("tube", 2), ("glass", 2)], Ticks: 300),
        // Pressed at the Former only: a grow capsule's bed (0060), of the crusher's gravel.
        new("soil", [("gravel", 2), ("planks", 1)], Ticks: 60),
        // At the Former only: a rotor in copper windings, of the first planet's ores alone (planet-variety). Canisters are
        // salvaged, not made: an electrolyser will fill them (2026-11-06-no-ice-canister).
        new("motor", [("rotor", 1), ("copper", 6), ("coil", 2)], Ticks: 180),
        // At the circuit assembler: a drone, of a rotor, plates, a circuit and the battery it will run on (0062).
        new("drone", [("rotor", 2), ("plate", 3), ("circuit", 2), ("battery", 1)], Ticks: 240),
        // A salvage drone (salvage-drones, salvage-trips): the drone's craft with nozzles for a canister's air where it has rotors.
        new("salvageDrone", [("nozzle", 2), ("plate", 3), ("circuit", 2), ("battery", 1)], Ticks: 240),
        new("deckDrive", [("circuit", 3), ("rotor", 2), ("coil", 2)], Ticks: 300),
        // The engine's parts, the last made: a nozzle pressed of the ruins' heat-proof alloy lined with copper, and a fuel pump
        // of a motor at the Former; an igniter, a coil's spark, at the circuit assembler.
        new("nozzle", [("alloyScrap", 12), ("copper", 6)], Ticks: 300),
        new("fuelPump", [("motor", 2), ("tube", 4), ("plate", 2)], Ticks: 240),
        new("igniter", [("copper", 2), ("coil", 1), ("circuit", 2), ("wire", 4)], Ticks: 180),
        // The galley's dishes (food-and-the-body): a dish's recipe is its cost, its rates its own (Foods).
        new(Foods.Porridge, [(Foods.Fruit, 2), (Foods.Ration, 1)], Ticks: 200),
        new(Foods.Hash, [(Foods.CannedMeat, 1), (Foods.Fruit, 2)], Ticks: 200),
        new(Foods.Broth, [(Foods.Glowberry, 2), (Water.Item, 1)], Ticks: 200),
        new(Foods.Roast, [("fat", 2)], Ticks: 300),
        new(Foods.Stew, [("fat", 1), (Foods.Glowberry, 1), (Water.Item, 1)], Ticks: 300),
        // At the arc bench (0099): a sky shard wound into a module an electric station or the drill takes (0086, 0096), in ten seconds.
        new("arcModule", [("arcShard", 1), ("mica", 4), ("coil", 4), ("circuit", 4), ("frame", 1)], Ticks: 200),
        // At the arc bench (0099): a battery wound round a sky shard with a planet's copper, three batteries' charge, in ten seconds.
        new("accumulator", [("arcShard", 1), ("battery", 2), ("copper", 4), ("mica", 4), ("circuit", 2)], Ticks: 200),
        // At the arc bench (2026-10-27-the-railgun): two rails of copper wound with coils round a sky shard, in ten seconds.
        new("railgun", [("arcShard", 1), ("copper", 8), ("coil", 4), ("crystal", 2), ("tube", 2), ("frame", 1), ("circuit", 3)], Ticks: 200),
    ];

    private static readonly Dictionary<string, Craft> ByItem = All.ToDictionary(c => c.Item, StringComparer.Ordinal);

    /// <summary>The craft making <paramref name="item"/>; throws for an item no craft makes.</summary>
    public static Craft Get(string item) => ByItem[item];

    public static bool TryGet(string item, [MaybeNullWhen(false)] out Craft craft) => ByItem.TryGetValue(item, out craft);
}
