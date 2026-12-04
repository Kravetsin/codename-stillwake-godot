using System.Reflection;
using Stillwake.Content;
using Xunit;
using DebrisSpec = Stillwake.Content.Debris;

namespace Stillwake.Sim.Tests;

/// <summary>Smelting, fuel, crafts, stations, research and what is reachable from the wreck.</summary>
public partial class ContentTests
{
    /// <summary>
    /// Every fed station's outputs take the most any one smelt of its process makes, its yields and
    /// every byproduct at its most (<c>ItemsModule.MostMade</c>): a crusher's three for a glowberry, biomass and both spores.
    /// </summary>
    [Fact]
    public void ItemsSmeltAtEveryFedStationOfTheirProcessWhoseOutputsTakeTheMostOneSmeltMakes()
    {
        foreach (var station in Stations.All.Where(s => s.Fed))
        {
            var spec = Machines.Get(station.Machine);
            int outputs = spec.Slots!.Value - spec.Inputs!.Value;
            foreach (var item in Content.Items.All.Where(i => i.Yields != null && i.Process == station.Process))
                // One making into its fuel store makes nothing else (fuel-liquid).
                if (spec.FuelHolds != null) Assert.True(item.Yields!.All(y => y.Item == Content.Fuel.Item) && item.Byproducts == null, $"{station.Machine}: {item.Id}");
                else Assert.True(SlotsFor(Sim.Items.ItemsModule.MostMade(item)) <= outputs, $"{station.Machine}: {item.Id}");
        }
    }

    /// <summary>
    /// A smelt takes from one up to a stack of its input, its input slot holding them all; byproducts are loot rolls of
    /// what is worked, a one-in of two or more where given (one in one is a yield), a count never negative.
    /// </summary>
    [Fact]
    public void SmeltsTakeAtMostAStackAndByproductsAreRollsOfWhatIsWorked()
    {
        foreach (var item in Content.Items.All)
        {
            Assert.InRange(item.SmeltTakes, 1, item.Stack);
            if (item.SmeltTakes > 1) Assert.NotNull(item.Yields);
            if (item.Byproducts is not { } byproducts) continue;
            Assert.NotNull(item.Yields);
            foreach (var by in byproducts)
            {
                Assert.True(Content.Items.TryGet(by.Item, out _), $"{item.Id}: {by.Item}");
                Assert.InRange(by.Min, 0, by.Max);
                Assert.True(by.Max > 0, $"{item.Id}: {by.Item}");
                Assert.True(by.OneIn is null or >= 2, $"{item.Id}: {by.Item}");
            }
        }
    }

    /// <summary>
    /// Four processes, each with a station: crush (the crusher), ferment (the fermenter), grow (the grow capsule) and smelt (the
    /// furnace, the smelter); an item's is one of them. A crop grows into its fruit, crushed for its seed back (fruit-not-biomass).
    /// </summary>
    [Fact]
    public void EveryItemsProcessHasAFedStationAndACropGrowsIntoFruitCrushedForItsSeed()
    {
        var processes = Stations.All.Where(s => s.Fed).Select(s => s.Process).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(["crush", "ferment", "grow", "smelt"], processes);
        Assert.All(Stations.All.Where(s => !s.Fed), s => Assert.Equal("smelt", s.Process));
        Assert.All(Content.Items.All, item => Assert.Contains(item.Process, processes));
        Assert.Equal(["spore", "seed"], Content.Items.All.Where(i => i.Process == "grow").Select(i => i.Id));
        foreach (var crop in Content.Items.All.Where(i => i.Process == "grow"))
        {
            var fruit = Content.Items.Get(crop.Yields!.Single().Item);
            Assert.Equal("crush", fruit.Process);
            Assert.NotNull(Foods.Of(fruit.Id));
            Assert.Contains(fruit.Byproducts!, b => b.Item == crop.Id);
        }
        Assert.Equal(["growCapsule"], Stations.All.Where(s => s.Process == "grow").Select(s => s.Machine));
        // Biofuel only at the fermenter (power-chain): of biomass and fat.
        Assert.Equal(["fermenter"], Stations.All.Where(s => s.Process == "ferment").Select(s => s.Machine));
        Assert.Equal(["biomass", "fat"], Content.Items.All.Where(i => i.Process == "ferment").Select(i => i.Id));
    }

    // Fuel

    [Fact]
    public void FuelBurnsForWholeTicksLongEnoughToSmeltSomethingAndIsNoSalvage()
    {
        var fuels = Content.Items.All.Where(i => i.BurnTicks != null).ToList();
        Assert.NotEmpty(fuels);
        foreach (var spec in fuels)
        {
            Assert.True(spec.BurnTicks > 0, spec.Id);
            Assert.NotEqual(ItemGroup.Salvage, spec.Group);
            // A fuel that smelts (fat) smelts into a fuel burning longer, so smelting it is worth the fire.
            foreach (var (made, _) in spec.Yields ?? []) Assert.True(Content.Items.Get(made).BurnTicks > spec.BurnTicks, spec.Id);
        }
        int fastest = Content.Items.All.Min(s => s.SmeltTicks ?? int.MaxValue);
        Assert.True(fuels.Max(s => s.BurnTicks!.Value) > fastest);
    }

    [Fact]
    public void FuelBreathesAFireInWholeUnitsOnWholeBeatsItsFuelASlotThingsArePutInto()
    {
        Constants(typeof(Content.Furnace));
        Assert.True(Content.Furnace.Breath > 0);
        Assert.True(Content.Furnace.BreathEvery > 0);
        // The furnace's fuel after its input; the generator's its only slot. Either is put into.
        Assert.Equal(1, Machines.Get("furnace").FuelSlot);
        Assert.Equal(0, Machines.Get("burnerGenerator").FuelSlot);
        Assert.All(Machines.All.Where(m => m.FuelSlot != null), m => Assert.True(m.FuelSlot < (m.Inputs ?? m.Slots)));
    }

    // Salvage

    /// <summary>
    /// Salvage smelts into materials and canisters, never more salvage; rock and asteroid ore are crushed into gravel, iron
    /// ore and quartz, which smelt on into glass, iron and silicon (0057, smelt-chances): whole amounts in whole ticks,
    /// byproducts too, each step of a chain as hot as the one before it or hotter, never back into what it came from.
    /// </summary>
    [Fact]
    public void SmeltingMakesWholeAmountsInWholeTicksOfItemsThatAreNotSalvageAndChainsOnlyUpInHeat()
    {
        string[] refined = ["silicon", "glass", "biomass", "biofuel", "copper", "ironOre", "gravel", "quartz", Content.Water.Item, "fruit", "glowberry", "seed", "spore"];
        foreach (var spec in Content.Items.All)
        {
            Assert.True(spec.Yields != null == (spec.SmeltTicks != null), spec.Id);
            if (spec.Yields == null) continue;
            Assert.True(spec.SmeltTicks > 0, spec.Id);
            Assert.NotEmpty(spec.Yields);
            foreach (var (item, amount) in spec.Yields.Concat((spec.Byproducts ?? []).Select(b => (b.Item, b.Max))))
            {
                // What the Yields type held in TypeScript, materials and canisters, then silicon, glass, biomass, biofuel and
                // copper, and the crusher's iron ore, gravel and quartz; water melted of ice (water); the farm's fruit and crops.
                Assert.True(Materials.TryGet(item, out _) || item == "canister" || refined.Contains(item), item);
                Assert.True(Content.Items.TryGet(item, out var yielded), item);
                Assert.Null(Loot.Of(item));
                Assert.True(yielded!.Yields == null || yielded.Heat >= spec.Heat, item);
                Assert.True(amount > 0, item);
            }
            // Taken apart in its own slot, one piece yields what that slot and an empty inventory hold.
            Assert.True(SlotsFor(spec.Yields) <= Inventory.Slots, spec.Id);
        }
        // What is smelted from something and smelts on yields what smelts no more: a chain of two, no cycle. The farm alone
        // loops, on purpose: a crop grows into fruit, crushed into biomass and, by chance, its crop back (fruit-not-biomass).
        string[] farm = ["spore", "seed", "fruit", "glowberry"];
        var chained = Content.Items.All.Where(i => i.Yields != null && Content.Items.All.Any(f =>
            f.Yields?.Any(y => y.Item == i.Id) == true || f.Byproducts?.Any(b => b.Item == i.Id) == true)).ToList();
        Assert.Equal(["scrap", "ironOre", "quartz", "gravel", .. farm, "biomass"], chained.Select(i => i.Id));
        Assert.All(chained.Where(c => !farm.Contains(c.Id)), spec => Assert.All(spec.Yields!, y => Assert.Null(Content.Items.Get(y.Item).Yields)));
    }

    // Research

    /// <summary>Every blueprint by the name the build menu gives its card.</summary>
    private static IEnumerable<string> Blueprints()
    {
        static string Titled(string id) => id.Length == 0 ? "" : char.ToUpperInvariant(id[0]) + id[1..];
        return Materials.All.SelectMany(m => new[] { $"wall{Titled(m.Id)}", $"backWall{Titled(m.Id)}" })
            .Concat(Builds.All.Select(b => b.Id))
            .Concat(Machines.All.Where(m => m.Menu != null).Select(m => m.Kind));
    }

    [Fact]
    public void ResearchGrantsOnlyBlueprintsAndCraftsThereAreNamingNoneTwice()
    {
        var names = Blueprints().Concat(Crafts.All.Select(c => c.Item)).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        foreach (var id in Content.Research.StartKnown) Assert.Contains(id, names);
    }

    // Crafts and stations

    /// <summary>
    /// Every craft is made at some queued station (0057): the pod gives what a castaway is given, the suit and the
    /// screwdriver (0046, 0107); the workbench the basic parts and what is assembled, the jetpack, the drill and the cape
    /// among them (2026-10-27-the-cape-is-worn), the toys (inventor-toys), and the battery, which the assembler makes too (battery-workbench); the Former those parts again, and alone frames, soil (0060), the motor of a
    /// planet's copper and the nozzle; the electronics, circuits, solar cells and the deck drive, and the fuel pump, the circuit
    /// assembler alone; the arc crafts the arc bench (0099, 2026-10-27-the-railgun); the dishes the galley (food-and-the-body).
    /// </summary>
    [Fact]
    public void EveryCraftIsMadeSomewhereThePodTheSuitTheWorkbenchWhatIsAssembledTheFormerWhatIsStampedAndEveryQueuedStationLaysEachOfItsCraftsOutOnce()
    {
        string[] pod = [Content.Helmet.Basic, Content.Suit.Basic, Screwdrivers.Basic.Item];
        string[] parts = ["wire", "plate", "gear", "tube", "coil", "rotor"];
        string[] tools = ["fireAxe", "harpoon", "nailer", "nail", "jetpack", "heatedHelmet", "cape", "drill", "grinder", "spear", "sledgehammer", "pickaxe", "grapple", "blastCharge", "heatSuit", "heatHelmet", .. Toys.All];
        string[] electronics = ["circuit", "solarCell", "battery", "drone", "salvageDrone", "deckDrive", "processor", "display", "transceiver", "igniter", "fuelPump"], arc = ["arcModule", "accumulator", "railgun"];
        string[] formed = ["frame", "motor", "soil", "nozzle"];
        string[] dishes = [Foods.Porridge, Foods.Hash, Foods.Broth, Foods.Roast, Foods.Stew];
        Assert.Empty(Crafts.All.Select(c => c.Item).Except([.. pod, .. parts, .. tools, .. formed, .. electronics, .. arc, .. dishes]));
        Assert.Equal(dishes, Stations.Get("galley").Rows.SelectMany(r => r));
        Assert.Equal(pod, Stations.Get("lifepod").Rows.SelectMany(r => r));
        Assert.Equal(parts.Concat(tools).Append("battery").Order(StringComparer.Ordinal), Stations.Get("workbench").Rows.SelectMany(r => r).Order(StringComparer.Ordinal));
        Assert.Equal(parts.Concat(formed).Order(StringComparer.Ordinal), Stations.Get("former").Rows.SelectMany(r => r).Order(StringComparer.Ordinal));
        Assert.All(tools, item => Assert.Equal(["workbench"], Stations.All.Where(s => s.Rows.Any(r => r.Contains(item))).Select(s => s.Machine)));
        Assert.Equal(arc, Stations.Get("arcBench").Rows.SelectMany(r => r));
        Assert.Equal(electronics, Stations.Get("assembler").Rows.SelectMany(r => r));
        Assert.All(formed, item => Assert.Equal(["former"], Stations.All.Where(s => s.Rows.Any(r => r.Contains(item))).Select(s => s.Machine)));
        Assert.All(Crafts.All, c => Assert.Contains(Stations.All, s => s.Rows.Any(r => r.Contains(c.Item))));
        foreach (var station in Stations.All.Where(s => !s.Fed))
        {
            var placed = station.Rows.SelectMany(row => row).ToList();
            Assert.Equal(placed.Count, placed.Distinct().Count());
            Assert.All(placed, craft => Assert.True(Crafts.TryGet(craft, out _), $"{station.Machine} lays out {craft}"));
            foreach (var row in station.Rows) Assert.InRange(row.Count, 1, Stations.RowMost);
        }
    }

    /// <summary>
    /// The arc bench is the arc branch's station (0099): every craft of a sky shard sits there and nowhere else, each holds a
    /// shard in its cost, and the bench is built of what the pod, the
    /// Former and salvage give, and a shard: nothing it makes is needed to build it.
    /// </summary>
    [Fact]
    public void EveryArcCraftSitsAtTheArcBenchHoldsAShardAndTheBenchIsBuiltWithoutThem()
    {
        var bench = Stations.Get("arcBench");
        var crafts = bench.Rows.SelectMany(r => r).ToList();
        Assert.Equal(["arcModule", "accumulator", "railgun"], crafts);
        Assert.All(crafts, c => Assert.Contains(Crafts.Get(c).Cost, e => e.Item == Content.Ruins.Shard));
        Assert.Equal(crafts, Crafts.All.Where(c => c.Cost.Any(e => e.Item == Content.Ruins.Shard)).Select(c => c.Item));
        Assert.All(crafts, c => Assert.Equal(["arcBench"], Stations.All.Where(s => s.Rows.Any(r => r.Contains(c))).Select(s => s.Machine)));
        var spec = Machines.Get("arcBench");
        Assert.True(spec is { Tunes: true, Draws: null, Makes: null, FuelSlot: null, Inputs: 1, Width: 4, Height: 4 });
        Assert.Contains(spec.Cost, e => e.Item == Content.Ruins.Shard);
        // Built of what exists before it: none of its cost is made at the bench itself.
        Assert.All(spec.Cost, e => Assert.DoesNotContain(e.Item, crafts));
        Assert.All(spec.Cost.Where(e => e.Item != Content.Ruins.Shard), e => Assert.Contains(Stations.All.Where(s => s.Machine != "arcBench"), s => s.Rows.Any(r => r.Contains(e.Item))));
        Assert.Equal(["arcBench"], Machines.All.Where(m => m.Tunes).Select(m => m.Kind));
        // The accumulator: three batteries' charge, worn on the belt as one is.
        Assert.True(Content.Items.Get("accumulator") is { Stack: 1, Equip: "belt", Gear: true, Capacity: Charge.Accumulator });
        Assert.Equal(3 * Charge.Battery, Charge.Accumulator);
    }

    /// <summary>
    /// A queued station makes from a queue, with inputs enough for the most distinct items any craft of its needs, but
    /// the pod, paid by hand by design (0057); a fed one takes into its input and smelts at some heat; each has one
    /// energy at most, a machine's, and works every unit and smelt in whole ticks at full share.
    /// </summary>
    [Fact]
    public void StationsAreMachinesQueuedOrFedEachWorkingInWholeTicks()
    {
        Assert.Equal(Stations.All.Count, Stations.All.Select(s => s.Machine).Distinct().Count());
        foreach (var station in Stations.All)
        {
            Assert.True(Machines.TryGet(station.Machine, out var spec), station.Machine);
            Assert.NotNull(spec!.Slots);
            Assert.False(spec.Draws != null && spec.FuelSlot != null, station.Machine);
            Assert.True(station.Speed > 0, station.Machine);
            if (station.Fed)
            {
                Assert.Equal((0, 0), (station.QueueMost, station.Rows.Count));
                Assert.True(spec.Inputs >= 1, station.Machine);
                foreach (var item in Content.Items.All.Where(i => i.SmeltTicks != null))
                    Assert.Equal(0, item.SmeltTicks!.Value * 1000 % station.Speed);
            }
            else
            {
                Assert.True(station.QueueMost > 0, station.Machine);
                int most = station.Rows.SelectMany(r => r).Max(craft => Crafts.Get(craft).Cost.Select(c => c.Item).Distinct().Count());
                // The pod and the workbench are paid by hand, so they take nothing in.
                if (station.Machine is "lifepod" or "workbench") Assert.Equal(0, spec.Inputs);
                // The arc bench and the galley are paid by hand too; the one input is the tool's (0099), the fire's.
                else if (spec.Tunes || spec.FuelSlot != null) Assert.Equal(1, spec.Inputs);
                else Assert.True(spec.Inputs >= most, $"{station.Machine}: {spec.Inputs} inputs, a craft of {most} items");
                foreach (var craft in station.Rows.SelectMany(r => r)) Assert.Equal(0, Crafts.Get(craft).Ticks * 1000 % station.Speed);
            }
        }
        Assert.All(Content.Items.All, i => Assert.True(i.Heat > 0, i.Id));
        Assert.InRange(Stations.Get("lifepod").Speed, 1, 1000);
    }

    [Fact]
    public void CraftsMakeItemsOfWholeUnitsOfOtherRealItemsInWholeTicks()
    {
        foreach (var craft in Crafts.All)
        {
            Assert.True(Content.Items.TryGet(craft.Item, out _), craft.Item);
            // The basic helmet, body and screwdriver alone are free: what the pod gives (2026-10-27-suits-are-worn, 0107).
            if (craft.Item != Content.Suit.Basic && craft.Item != Content.Helmet.Basic && craft.Item != Screwdrivers.Basic.Item) Assert.NotEmpty(craft.Cost);
            foreach (var (item, amount) in craft.Cost)
            {
                Assert.True(Content.Items.TryGet(item, out _), item);
                Assert.NotEqual(craft.Item, item);
                Assert.True(amount > 0, item);
            }
            Assert.True(craft.Ticks > 0, craft.Item);
        }
    }

    /// <summary>Beyond content.test.ts: nothing costs what no player could ever get.</summary>
    [Fact]
    public void EveryItemACostNamesIsCaughtSmeltedOrCrafted()
    {
        // What every hero comes aboard with, besides.
        var had = new HashSet<string>(Inventory.Kit.Select(k => k.Item), StringComparer.Ordinal);
        // Every zone's: rock, which soil costs, is broken out of the band's asteroids, not the ship's stream.
        foreach (var (item, _) in DebrisSpec.Zones.SelectMany(z => z.Tiers).SelectMany(t => t.Kinds))
        {
            had.Add(item);
            foreach (var entry in Loot.Of(item) ?? []) had.Add(entry.Item);
        }
        foreach (var item in Content.Items.All)
            foreach (var (made, _) in item.Yields ?? []) had.Add(made);
        foreach (var craft in Crafts.All) had.Add(craft.Item);
        // What a planet's ground gives dug, its ores among it (ore-pockets).
        foreach (var m in Materials.All.Where(m => m.Natural))
            foreach (var (item, _) in m.Cost) had.Add(item);
        // What a planet's growth gives (0080), and what creatures drop.
        foreach (var (item, _) in Flora.Every.SelectMany(k => k.Yields)) had.Add(item);
        foreach (var entry in Content.Creatures.All.SelectMany(s => s.Yields)) had.Add(entry.Item);
        had.UnionWith(WrecksOwn);
        var costs = AllBuilds().Select(b => b.Cost).Concat(Crafts.All.Select(c => c.Cost)).Append(Content.Power.CableCost);
        foreach (var (item, _) in costs.SelectMany(c => c)) Assert.Contains(item, had);
    }

    [Fact]
    public void NoCraftIsMadeOfItselfThroughTheCraftsItsCostNames()
    {
        // Depth first over the crafts' costs: an item met again on the path in is a cycle.
        var done = new HashSet<string>(StringComparer.Ordinal);
        void Walk(string item, List<string> path)
        {
            Assert.False(path.Contains(item), $"a cycle: {string.Join(" > ", path.Append(item))}");
            if (done.Contains(item) || !Crafts.TryGet(item, out var craft)) return;
            path.Add(item);
            foreach (var (part, _) in craft.Cost) Walk(part, path);
            path.RemoveAt(path.Count - 1);
            done.Add(item);
        }
        foreach (var craft in Crafts.All) Walk(craft.Item, []);
    }

    /// <summary>
    /// What only the wreck's own machines give, taken apart: the photosensitive panel in its cargo pile, had once, never
    /// made. Every item is had of something else besides.
    /// </summary>
    private static readonly string[] WrecksOwn = ["photoPanel"];

    /// <summary>
    /// What the wreck can come to, walking stations (0057): an item is reachable when it is salvage — what any
    /// zone's debris is or breaks into — or made at a reachable station from reachable items: crafted at a queued
    /// one that lays it out, smelted at a fed one hot enough. A station is reachable when it is built into the ship,
    /// or its blueprint is known and its cost reachable. What the rule grants is known once its parts are had (docs/decisions/2026-11-05-the-board.md); what only
    /// the market opens is taken as bought, credits not walked, every price being earned by selling. Debris of the kinds
    /// <paramref name="never"/> is left out, as if it never drifted by, and so are a planet's items of them. Aboard only: what a
    /// planet gives is not had. What only the wreck's own machines give (<see cref="WrecksOwn"/>) is had from the start.
    /// </summary>
    private static (HashSet<string> Items, HashSet<string> Known) Reachable(IReadOnlyList<Station> stations, params string[] never) =>
        Reachable(stations, planet: false, never);

    /// <summary>
    /// <see cref="Reachable(IReadOnlyList{Station}, string[])"/>, and with <paramref name="planet"/> what a planet's ground
    /// and growth give besides (0077, 0080), dug and felled with the axe the wreck starts knowing, and what the creatures living
    /// on a planet type drop.
    /// </summary>
    private static (HashSet<string> Items, HashSet<string> Known) Reachable(IReadOnlyList<Station> stations, bool planet, params string[] never) =>
        Walk(stations, planet, bought: true, never);

    /// <summary>The walk of <see cref="Reachable(IReadOnlyList{Station}, bool, string[])"/>; without <paramref name="bought"/>, nothing the market sells is had.</summary>
    private static (HashSet<string> Items, HashSet<string> Known) Walk(IReadOnlyList<Station> stations, bool planet, bool bought, string[] never)
    {
        // And what every hero comes aboard with: the screwdriver.
        var had = new HashSet<string>(WrecksOwn.Concat(Inventory.Kit.Select(k => k.Item)), StringComparer.Ordinal);
        if (planet)
        {
            var hunted = PlanetTypes.All.SelectMany(t => t.Creatures).SelectMany(h => Content.Creatures.Get(h.Species).Yields).Select(y => (y.Item, 0));
            foreach (var (item, _) in Materials.All.Where(m => m.Breaks).SelectMany(m => m.Cost).Concat(Flora.Every.SelectMany(k => k.Yields)).Concat(hunted))
                if (!never.Contains(item)) had.Add(item);
        }
        foreach (var (item, _) in DebrisSpec.Zones.SelectMany(z => z.Tiers).SelectMany(t => t.Kinds).Where(k => !never.Contains(k.Item)))
        {
            had.Add(item);
            foreach (var entry in Loot.Of(item) ?? []) had.Add(entry.Item);
        }
        var known = new HashSet<string>(Content.Research.StartKnown, StringComparer.Ordinal);
        if (bought)
        {
            foreach (var node in Content.Research.Nodes.Where(n => n.Tab == Content.Research.Market)) known.Add(node.Id);
            // The mafia's deliveries: its gear had whole, and the kinds it comes as; the seized container's loot is had otherwise (2026-11-08-mafia-deliveries).
            foreach (var gear in Content.Research.GearSold) had.Add(gear);
            had.UnionWith(DebrisSpec.DeliveryKinds);
        }
        var built = new HashSet<string>(StringComparer.Ordinal);
        var walked = Stillwake.Sim.Research.Blueprints.All.Where(b => Content.Research.Node(b.Id)?.Tab != Content.Research.Market).Select(b => (b.Id, b.Cost, Craft: false))
            .Concat(Crafts.All.Where(c => Content.Research.Node(c.Item)?.Tab != Content.Research.Market).Select(c => (Id: c.Item, c.Cost, Craft: true))).ToList();
        for (bool more = true; more;)
        {
            more = false;
            foreach (var (id, cost, craft) in walked.Where(w => !known.Contains(w.Id) && w.Cost.All(c => had.Contains(c.Item))))
                if (!craft || stations.Any(s => built.Contains(s.Machine) && s.Rows.Any(r => r.Contains(id)))) more |= known.Add(id);
            foreach (var station in stations)
            {
                var spec = Machines.Get(station.Machine);
                if (spec.Fixed || (known.Contains(station.Machine) && spec.Cost.All(c => had.Contains(c.Item))))
                    more |= built.Add(station.Machine);
            }
            foreach (var station in stations.Where(s => built.Contains(s.Machine)))
            {
                var made = station.Fed
                    ? Content.Items.All.Where(i => had.Contains(i.Id) && i.Yields != null && i.Process == station.Process && i.Heat <= station.Heat).SelectMany(i => i.Yields!.Select(y => y.Item).Concat((i.Byproducts ?? []).Select(b => b.Item)))
                    : station.Rows.SelectMany(r => r).Where(c => known.Contains(c) && Crafts.Get(c).Cost.All(p => had.Contains(p.Item)));
                foreach (var item in made.ToList()) more |= had.Add(item);
            }
        }
        return (had, known);
    }

    /// <summary>Every craft and blueprint opens from the wreck's start, walking the rule on what is caught, dug on a planet or made at its stations.</summary>
    [Fact]
    public void EveryCraftAndBlueprintOpensFromTheWrecksStartWalkingTheRule()
    {
        var (_, known) = Reachable(Stations.All, planet: true);
        var recipes = Stillwake.Sim.Research.Blueprints.All.Select(b => b.Id).Concat(Crafts.All.Select(c => c.Item));
        Assert.Equal([], recipes.Where(id => !known.Contains(id)).ToArray());
    }

    /// <summary>
    /// The way to power and the press, under the rule: at most this much of the workbench's work. Each item is made once if it is a part,
    /// or as many times as what is made from it asks, the more: a rotor's gear counts towards the gears too.
    /// </summary>
    [Fact]
    public void TheFormerAndBurnerAreUnderstoodWithin540SecondsOfTheBench()
    {
        var bench = Stations.Get("workbench");
        var made = Crafts.All.Where(c => bench.Rows.Any(r => r.Contains(c.Item))).ToList();
        var parts = Machines.Get("former").Cost.Concat(Machines.Get("burnerGenerator").Cost).Select(c => c.Item).ToHashSet(StringComparer.Ordinal);
        int Times(string item) => Math.Max(
            parts.Contains(item) ? 1 : 0,
            made.Sum(c => c.Cost.Where(x => x.Item == item).Sum(x => x.Count * Times(c.Item))));
        int total = made.Sum(c => Times(c.Item) * (c.Ticks * 1000 / bench.Speed));
        Assert.True(total <= 540 * 20, $"{total / 20} s of the workbench");
    }

    /// <summary>Losing one station shuts what is made at it and everything after: the walk bites.</summary>
    [Fact]
    public void WithoutAStationAWholeStageStaysShut()
    {
        var (had, known) = Reachable([.. Stations.All.Where(s => s.Machine != "former")]);
        Assert.DoesNotContain("frame", had);
        Assert.DoesNotContain("crusher", known);
        Assert.DoesNotContain("dropPod", known);
    }

    /// <summary>Selling refined pays: a priced craft or a fixed yield is worth more than what goes in, or nothing would be worth processing. Soil is dug, its craft for a ship with no ground.</summary>
    [Fact]
    public void EveryPricedCraftAndYieldSellsForMoreThanItsPricedInputs()
    {
        foreach (var craft in Crafts.All.Where(c => Market.PriceOf(c.Item) != null && c.Item != "soil"))
        {
            int inputs = craft.Cost.Sum(c => (Market.PriceOf(c.Item) ?? 0) * c.Count);
            Assert.True(Market.PriceOf(craft.Item) * craft.Makes > inputs, $"{craft.Item}: {craft.Makes} x {Market.PriceOf(craft.Item)} for {inputs}");
        }
        // Scrap into iron is the one smelt at a loss (2026-11-08-scrap-to-iron): a way out for what piles up.
        foreach (var item in Content.Items.All.Where(i => i.Yields != null && Market.PriceOf(i.Id) != null && i.Id != "scrap"))
        {
            int yields = item.Yields!.Sum(y => (Market.PriceOf(y.Item) ?? 0) * y.Count);
            // A byproduct pays what it does on average: crushing ore pays by its quartz, gravel now being cheap.
            yields += item.Byproducts?.Sum(b => (Market.PriceOf(b.Item) ?? 0) * b.Min / (b.OneIn ?? 1)) ?? 0;
            if (yields > 0) Assert.True(yields > Market.PriceOf(item.Id) * item.SmeltTakes, $"{item.Id}: {item.SmeltTakes} at {Market.PriceOf(item.Id)} yield {yields}");
        }
    }

    /// <summary>What no one buys: wreckage whole, tools, what is worn, what stores or flies by itself, the arc's, the photosensitive panel nothing makes.</summary>
    private static readonly string[] Unpriced = ["arcShard", "arcModule", "supplyPod", "fridge", "cargoCrate", "hullSection", "cargoContainer", "machineBlock", "cableRack", "tankCluster", "shieldSlab", "fuelDrum", "soilClod", "asteroid", "asteroidSmall", "asteroidLarge", "asteroidRich", "engineBlock", "cargoHold", "podCluster", "parcel", "deliveryCrate", "confiscated", "iceBlock", "contrabandCrate", "photoPanel", "drone", "salvageDrone", "screwdriver", "fireAxe", "harpoon", "grapple", "nailer", "railgun", "drill", "powerDriver", "grinder", "plasmaCutter", "spear", "sledgehammer", "pickaxe", "lightDrone", "throwReel", "jetpack", "dormantCore", "scanner", "battery", "accumulator", "helmet", "suit", "heavyHelmet", "heatedHelmet", "heatHelmet", "regenSuit", "heatSuit", "cape"];

    /// <summary>Everything is priced or named here as what no one buys; raw salvage is, so the first credits need nothing made.</summary>
    [Fact]
    public void EveryItemIsPricedOrNamedUnpricedAndTheStreamsChunkIsPriced()
    {
        Assert.NotNull(Market.PriceOf("scrapChunk"));
        Assert.Contains("scrapChunk", DebrisSpec.Zones.SelectMany(z => z.Tiers).SelectMany(t => t.Kinds).SelectMany(k => (Loot.Of(k.Item) ?? []).Select(e => e.Item).Append(k.Item)));
        var unpriced = Content.Items.All.Where(i => Market.PriceOf(i.Id) == null).Select(i => i.Id).ToList();
        Assert.True(unpriced.All(Unpriced.Contains), string.Join(", ", unpriced.Select(id => $"\"{id}\"")));
        Assert.All(Unpriced, id => Assert.Null(Market.PriceOf(id)));
    }

    /// <summary>Every need names a node listed before it: the order the window looks for what to do next.</summary>
    [Fact]
    public void EveryNeedIsANodeListedBeforeIt()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in Content.Research.Nodes)
        {
            Assert.All(node.Needs, need => Assert.True(seen.Contains(need), $"{node.Id} needs {need}"));
            seen.Add(node.Id);
        }
    }

    /// <summary>The formula, pinned on a chain worked by hand: a chunk of 20 smelted in 3 seconds into 4 scrap, 2 of it wired in 1.5.</summary>
    [Fact]
    public void AStepIsWorthItsInputsAndTimeMarkedUpPerUnitRoundedUp()
    {
        // What the ground gives for a swing is worth next to nothing, whatever a recipe would make of it.
        Assert.Equal(1, Market.PriceOf("soil"));
        Assert.Equal(1, Market.PriceOf("rock"));
        Assert.Equal(20, Market.WorthOf("scrapChunk"));
        Assert.Equal(8, Market.WorthOf("scrap")); // (20 + 3) x 1.25 / 4 = 7.19
        Assert.Equal(22, Market.WorthOf("wire")); // (2 x 8 + 1.5) x 1.25 = 21.875
        Assert.Equal(116, Market.WorthOf("coil")); // (4 x 22 + 4.5) x 1.25 = 115.625
    }

    /// <summary>A craft that makes a batch shares its inputs among the batch: a nail is a tenth of its ten scrap, not all of it.</summary>
    [Fact]
    public void ACraftMakingABatchIsWorthItsShareOfIt()
    {
        Assert.Equal(11, Market.WorthOf("nail")); // (10 x 8 + 1) x 1.25 / 10 = 10.125
    }

    /// <summary>
    /// The first credits need nothing bought: no softlock can stand between the wreck's start and its first sale. They come
    /// after the bench's plates and a found circuit, not off raw salvage (2026-11-06-trade-station-later).
    /// </summary>
    [Fact]
    public void TheFirstCreditsNeedNothingBoughtButComeWithTheBenchesPlatesAndAFoundCircuit()
    {
        var (had, known) = Walk([Stations.Get("furnace"), Stations.Get("workbench")], planet: false, bought: false, []);
        Assert.Contains("tradeStation", known);
        Assert.All(Machines.Get("tradeStation").Cost, c => Assert.Contains(c.Item, had));
        Assert.DoesNotContain("tradeStation", Reachable([]).Known);
        Assert.Contains(Machines.Get("tradeStation").Cost, c => c.Item == "circuit");
    }

    /// <summary>The invariant: every item there is can be had from the wreck, caught, dug on a planet or made at a station reachable.</summary>
    [Fact]
    public void EveryItemIsReachableFromTheWreck()
    {
        var (had, _) = Reachable(Stations.All, planet: true);
        Assert.Equal([], Content.Items.All.Select(i => i.Id).Where(id => !had.Contains(id)).ToArray());
    }

    /// <summary>
    /// What the planet's caves give (0080) is had there alone: copper ore from its veins, smelted into copper at the furnace,
    /// and the motor of it at the Former; magnetite from the heat's cracks over the bedrock, crystal, spores and mica. Ice too, but
    /// for the ice belt's blocks aboard (docs/decisions/2026-11-15-stretches-of-space.md). Aboard, none of them.
    /// </summary>
    [Fact]
    public void WhatTheCavesGiveComesFromAPlanetAloneAndTheMotorNeedsItsCopper()
    {
        string[] planetary = ["copperOre", "copper", "magnetite", "motor", "crystal", "spore", "mica", "sulfur"];
        var aboard = Reachable(Stations.All).Items;
        Assert.All(planetary, item => Assert.DoesNotContain(item, aboard));
        Assert.Contains("ice", aboard);
        var (down, known) = Reachable(Stations.All, planet: true);
        Assert.All(planetary, item => Assert.Contains(item, down));
        Assert.Contains("motor", known);
        Assert.DoesNotContain("motor", Reachable([.. Stations.All.Where(s => s.Machine != "former")], planet: true).Items);
        Assert.Equal([("copper", 1)], Content.Items.Get("copperOre").Yields);
        Assert.Equal(1, Content.Items.Get("copperOre").Heat);
        Assert.Contains("copper", Crafts.Get("motor").Cost.Select(c => c.Item));
        // Magnetite lies only in the heat's cracks, and on the first planet they only in the band over the bedrock.
        var magnetic = Flora.Cave.Where(k => k.Yields.Any(y => y.Item == "magnetite")).ToList();
        Assert.Equal(["heatCrack"], magnetic.Select(k => k.Id));
        Assert.All(magnetic, k => Assert.Equal([0, 0, 0], k.Chances.Take(PlanetTypes.First.Bands.Count)));
    }

    /// <summary>
    /// Hide and fat come off a planet's grazers alone, so nothing before the first landing is made of them: aboard neither,
    /// nor the cape of the hide; on a planet both, and the cape. Without its hide, no cape; fat ferments into biofuel there.
    /// </summary>
    [Fact]
    public void HideAndFatComeOffAPlanetsGrazersAloneAndTheCapeNeedsTheHide()
    {
        var (aboard, opened) = Reachable(Stations.All);
        Assert.DoesNotContain("hide", aboard);
        Assert.DoesNotContain("fat", aboard);
        Assert.DoesNotContain(Cape.Item, opened);
        var (down, known) = Reachable(Stations.All, planet: true);
        Assert.Contains("hide", down);
        Assert.Contains("fat", down);
        Assert.Contains(Cape.Item, known);
        Assert.DoesNotContain(Cape.Item, Reachable(Stations.All, planet: true, "hide").Items);
        Assert.Equal([("biofuel", 1)], Content.Items.Get("fat").Yields);
        // The grazers drop them, the sentry its scrap.
        Assert.All(Content.Creatures.All.Where(s => s.Faction == Content.Creatures.Grazer), s => Assert.Equal(2, s.Yields.Count(y => y.Item is "hide" or "fat")));
        Assert.DoesNotContain(Content.Creatures.Sentry.Yields, y => y.Item is "hide" or "fat");
    }

    /// <summary>
    /// The engine is the last thing opened (2026-10-25-the-engine-through-the-hull): never aboard, only of a planet's
    /// parts, and with the ruins' alloy missing, neither it nor its nozzle. No ore only some
    /// planets hold goes into it, the computer or the radar's antenna, nor into the heat suit (planet-variety): the first planet
    /// alone is the way off it. Its card is the ship tab's last.
    /// </summary>
    [Fact]
    public void TheEngineOpensLastOfAPlanetsAlloyAndOfTheFirstPlanetsOresAlone()
    {
        Assert.DoesNotContain("engine", Reachable(Stations.All).Known);
        Assert.Contains("engine", Reachable(Stations.All, planet: true).Known);
        var (firstHas, firstKnows) = Reachable(Stations.All, planet: true, [.. Content.Landing.Varying]);
        foreach (var kind in new[] { "engine", "computer", "radarAntenna" }) Assert.Contains(kind, firstKnows);
        Assert.Contains(Suit.Heat, firstHas);
        foreach (var (missing, part) in new[] { ("alloyScrap", "nozzle") })
        {
            var (had, known) = Reachable(Stations.All, planet: true, missing);
            Assert.DoesNotContain(part, had);
            Assert.DoesNotContain("engine", known);
        }
        var ship = Machines.All.Where(m => m.Menu?.Tab == MenuTabs.Ship).Select(m => m.Menu!.Order)
            .Concat(Builds.All.Where(b => b.Menu?.Tab == MenuTabs.Ship).Select(b => b.Menu!.Order)).ToList();
        Assert.Equal(ship.Max(), Machines.Get("engine").Menu!.Order);
        Assert.Single(Machines.All, m => m.Menu?.Order == ship.Max() && m.Menu.Tab == MenuTabs.Ship);
    }

    /// <summary>
    /// The way down is had aboard: every blueprint and craft opens from what space gives alone but those named here, made of
    /// a planet's things, and the drop pod and its platform among the rest. A recipe that comes to need a planet's item before
    /// the first landing, a softlock, shows as a change to this list.
    /// </summary>
    [Fact]
    public void EverythingButAPlanetsOwnOpensFromWhatSpaceGivesAloneTheDropPodAmongThem()
    {
        string[] planetary = ["accumulator", "arcBench", "arcLamp", "arcModule", "backWallAlloy", "backWallHide", "backWallMica", "backWallStone", "biofuelGenerator", "blastCharge", "broth", "cape", "computer", "crewShuttle", "electrolyser", "engine", "fuelPump", "grinder", "heatHelmet", "heatSuit", "igniter", "motor", "nozzle", "radarAntenna", "railgun", "roast", "salvageDrone", "stew", "wallAlloy", "wallHide", "wallMica", "wallStone"];
        var (had, known) = Reachable(Stations.All);
        var recipes = Stillwake.Sim.Research.Blueprints.All.Select(b => (b.Id, b.Cost)).Concat(Crafts.All.Select(c => (Id: c.Item, c.Cost)));
        var locked = recipes.Where(r => !known.Contains(r.Id) || !r.Cost.All(c => had.Contains(c.Item))).Select(r => r.Id).Distinct().Order(StringComparer.Ordinal).ToArray();
        // The whole list in the message, so a failure names every recipe that moved, not the first few.
        Assert.True(locked.SequenceEqual(planetary.Order(StringComparer.Ordinal)), $"opened only on a planet: {string.Join(", ", locked.Select(id => $"\"{id}\""))}");
        Assert.Contains("dropPod", known);
        Assert.Contains(Builds.Platform, known);
    }

    /// <summary>
    /// The farm walks from salvage (0060): seeds from supply pods and soil clods, soil pressed at the Former or broken
    /// out of clods, the grow capsule bought once that is had, biomass grown in it and biofuel fermented from
    /// that at the fermenter, known from space's parts alone (power-chain). Without the capsule, neither biomass nor biofuel;
    /// without the fermenter, no biofuel, so no descent; without the Former, soil only from clods; without both, no soil and no capsule.
    /// </summary>
    [Fact]
    public void TheFarmIsReachableSeedsFromSalvageSoilAtTheFormerBiomassInTheCapsuleBiofuelFermented()
    {
        var (had, known) = Reachable(Stations.All);
        Assert.Contains("seed", had);
        foreach (var item in new[] { "seed", "soil", "biomass", "biofuel" }) Assert.Contains(item, had);
        Assert.Contains("growCapsule", known);
        Assert.Contains("fermenter", known);
        var (noFermenter, _) = Reachable([.. Stations.All.Where(s => s.Machine != "fermenter")]);
        Assert.Contains("biomass", noFermenter);
        Assert.DoesNotContain("biofuel", noFermenter);
        var (noCapsule, _) = Reachable([.. Stations.All.Where(s => s.Machine != "growCapsule")]);
        Assert.DoesNotContain("biomass", noCapsule);
        Assert.DoesNotContain("biofuel", noCapsule);
        var noFormer = Stations.All.Where(s => s.Machine != "former").ToList();
        Assert.Contains("soil", Reachable(noFormer).Items);
        var (noSoil, opened) = Reachable(noFormer, "soilClod");
        Assert.DoesNotContain("soil", noSoil);
        Assert.DoesNotContain("growCapsule", opened);
    }

    /// <summary>
    /// Seeds have two sources, supply pods and soil clods: either alone still reaches them, and nothing else gives
    /// them. A clod guarantees its seeds; a pod holds them one time in two.
    /// </summary>
    [Fact]
    public void SeedsComeFromSupplyPodsAndSoilClodsEitherAloneReachingThem()
    {
        Assert.Equal(["supplyPod", "soilClod"], Loot.All.Where(l => l.Entries.Any(e => e.Item == "seed")).Select(l => l.Container));
        Assert.Contains("seed", Reachable(Stations.All, "supplyPod").Items);
        Assert.Contains("seed", Reachable(Stations.All, "soilClod").Items);
        Assert.DoesNotContain("seed", Reachable(Stations.All, "supplyPod", "soilClod").Items);
        Assert.Null(Loot.Of("soilClod")!.Single(e => e.Item == "seed").OneIn);
        Assert.NotNull(Loot.Of("supplyPod")!.Single(e => e.Item == "seed").OneIn);
    }

    /// <summary>
    /// The soil clod: wreckage about as frail as the stream's frailest, the tank cluster and the cable rack, so the axe
    /// breaks it in a few hits; it breaks into 1 to 3 seeds and 1 to 2 soil, always, and nothing else; and it drifts
    /// only in the stream by the ship, rarely: one spawn in 50 or more of it, beside the supply pods.
    /// </summary>
    [Fact]
    public void TheSoilClodIsFrailWreckageOfTheStreamGivingSeedsAndALittleSoilAlways()
    {
        int hp = Wreckage.HpOf("soilClod")!.Value;
        Assert.InRange(hp, Wreckage.HpOf("tankCluster")!.Value, Wreckage.HpOf("cableRack")!.Value);
        Assert.InRange(hp / Weapons.Axe.Damage, 2, 5);
        Assert.Equal([new LootEntry("seed", 1, 3), new LootEntry("soil", 1, 2)], Loot.Of("soilClod"));
        Assert.Equal(1, Content.Items.Get("soilClod").Stack);
        var zones = DebrisSpec.Zones.Where(z => z.Tiers.Any(t => t.Kinds.Any(k => k.Item == "soilClod"))).ToList();
        Assert.Equal(new[] { DebrisSpec.Ship.Id }, zones.Select(z => z.Id));
        int weight = DebrisSpec.Kinds.Single(k => k.Item == "soilClod").Weight, all = DebrisSpec.Kinds.Sum(k => k.Weight);
        Assert.True(weight * 50 <= all, $"{weight} of {all}");
        Assert.True(weight < DebrisSpec.Kinds.Single(k => k.Item == "supplyPod").Weight);
    }

    /// <summary>
    /// Heat walks too: aboard, the crusher's quartz and gravel are had without the smelter, but silicon and glass only once
    /// it is; without the crusher none of them, the furnace too cold for what it would have made.
    /// </summary>
    [Fact]
    public void SiliconAndGlassAreReachableOnlyThroughTheCrusherAndTheElectricSmelter()
    {
        var (had, _) = Reachable([.. Stations.All.Where(s => s.Machine != "smelter")]);
        Assert.All(["quartz", "gravel"], item => Assert.Contains(item, had));
        Assert.All(["silicon", "glass"], item => Assert.DoesNotContain(item, had));
        var (uncrushed, _) = Reachable([.. Stations.All.Where(s => s.Machine != "crusher")]);
        Assert.All(["quartz", "gravel", "silicon", "glass"], item => Assert.DoesNotContain(item, uncrushed));
        Assert.All(["silicon", "glass"], item => Assert.Contains(item, Reachable(Stations.All).Items));
    }

    /// <summary>
    /// Solar cells walk the whole chain (0057): asteroid ore crushed into quartz and gravel, smelted into silicon and
    /// glass at the smelter, both with wire into solar cells at the circuit assembler, which salvaged circuits build.
    /// Without the assembler, the smelter or the crusher, no cell; circuits still come from salvage.
    /// </summary>
    [Fact]
    public void SolarCellsAreReachableOnlyThroughTheAssemblerTheSmelterAndTheCrusher()
    {
        Assert.Contains("solarCell", Reachable(Stations.All).Items);
        Assert.Contains("solarCell", Machines.Get("solarPanel").Cost.Select(c => c.Item));
        foreach (var without in new[] { "assembler", "smelter", "crusher" })
        {
            var (some, _) = Reachable([.. Stations.All.Where(s => s.Machine != without)]);
            Assert.DoesNotContain("solarCell", some);
            Assert.Contains("circuit", some);
        }
    }

    /// <summary>
    /// The photosensitive panel (2026-10-29-photo-panel) is had only of the hold's cargo pile or a solar panel taken apart: no
    /// debris, loot, smelt, craft, growth or creature gives one, so a world has one solar panel.
    /// </summary>
    [Fact]
    public void OnlyTheCargoPileOrASolarPanelTakenApartGivesAPhotosensitivePanelAndTheBlackMarketSellsItsBlueprint()
    {
        Assert.Equal(["photoPanel"], WrecksOwn);
        Assert.Contains(("photoPanel", 1), Machines.Get("pileCargo").Cost);
        Assert.Contains(("photoPanel", 1), Machines.Get("solarPanel").Cost);
        Assert.DoesNotContain("solarPanel", Content.Research.StartKnown);
        var listing = Content.Research.Node("solarPanel")!;
        Assert.Equal("blackMarket", listing.Tab);
        Assert.Equal(["order4"], listing.Needs);
        // Dear: more than any upgrade but the last bag's.
        Assert.InRange(Stillwake.Sim.Research.Prices.Of(listing), 8000, 15000);
        var given = DebrisSpec.Zones.SelectMany(z => z.Tiers).SelectMany(t => t.Kinds).Select(k => k.Item)
            .Concat(DebrisSpec.Zones.SelectMany(z => z.Tiers).SelectMany(t => t.Kinds).SelectMany(k => Loot.Of(k.Item) ?? []).Select(e => e.Item))
            .Concat(Content.Items.All.SelectMany(i => (i.Yields ?? []).Select(y => y.Item).Concat((i.Byproducts ?? []).Select(b => b.Item))))
            .Concat(Crafts.All.Select(c => c.Item))
            .Concat(Flora.Every.SelectMany(k => k.Yields).Select(y => y.Item))
            .Concat(Content.Creatures.All.SelectMany(s => s.Yields).Select(y => y.Item));
        Assert.DoesNotContain("photoPanel", given);
        var recipes = Stillwake.Sim.Research.Blueprints.All.Select(b => (b.Id, b.Cost)).Concat(Crafts.All.Select(c => (Id: c.Item, c.Cost)));
        Assert.Equal(["solarPanel"], recipes.Where(r => r.Cost.Any(c => c.Item == "photoPanel")).Select(r => r.Id));
    }

    /// <summary>
    /// The salvage drone (salvage-drones): a battery as a drone's, made at the assembler beside it, never sold, opened by a block
    /// on the market's fourth row priced within a fifth of the solar panel's.
    /// </summary>
    [Fact]
    public void TheSalvageDroneIsAnAssemblerCraftOnTheMarketsFourthRowWithinAFifthOfTheSolarPanelsPrice()
    {
        var item = Content.Items.Get(Content.Logistics.SalvageDrone);
        Assert.Equal((1, Charge.Drone, ItemGroup.Other), (item.Stack, item.Capacity, item.Group));
        Assert.Equal([("nozzle", 2), ("plate", 3), ("circuit", 2), ("battery", 1)], Crafts.Get(Content.Logistics.SalvageDrone).Cost);
        Assert.Contains(Stations.Get("assembler").Rows, row => row.Contains(Content.Logistics.Drone) && row.Contains(Content.Logistics.SalvageDrone));
        Assert.Null(Market.PriceOf(Content.Logistics.SalvageDrone));
        var block = Content.Research.Node(Content.Logistics.SalvageDrone)!;
        Assert.Equal("blackMarket", block.Tab);
        Assert.Equal(["order4"], block.Needs);
        int price = Stillwake.Sim.Research.Prices.Of(block), solar = Stillwake.Sim.Research.Prices.Of(Content.Research.Node("solarPanel")!);
        Assert.InRange(price * 5, solar * 4, solar * 6);
    }
}
