using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Stillwake.Sim;

/// <summary>
/// Old saves made loadable (0031): each step turns a save of one format into the next, the JSON of
/// <see cref="World.Save"/> in and out, so a save from any format since <see cref="Oldest"/> loads in
/// this build. Every bump of <see cref="World.SaveFormat"/> ships its step. A module new to a format
/// gets its slice from the step, by hand — empty where a running world allows it, else made from the
/// other slices — never a silent default, so a forgotten step fails loudly in <see cref="World.Load"/>.
/// Only saves read from disk are upgraded: a guest's welcome and a resync come from this very build.
/// Format 37 replaced research by analysis with trade and a tech tree (2026-10-30-trade-and-tech): no save before it
/// migrates, the tree having no way to say what an older world had studied, and nothing released.
/// </summary>
public static class Migrations
{
    /// <summary>The oldest format a save may have and still load: the tech tree's first.</summary>
    public const int Oldest = 39;

    /// <summary>Where each of format 71's six suit colours is among format 72's eight.</summary>
    private static readonly int[] Colours72 = [0, 1, 5, 7, 2, 6];

    /// <summary>The market's five orders as format 57 had them, in turn.</summary>
    private static readonly (string Item, int Count)[][] OldOrders58 =
    [
        [("scrapChunk", 40), ("iron", 20), ("planks", 20)],
        [("plate", 30), ("gear", 20)],
        [("glass", 20), ("silicon", 20), ("frame", 10)],
        [("circuit", 20)],
        [("copper", 20), ("mica", 10), ("hide", 5)],
    ];

    /// <summary>What each level wants as format 58 first had it: the goods its base counts.</summary>
    private static readonly (string Item, int Count)[][] NewOrders58 =
    [
        [("scrapChunk", 40), ("iron", 20), ("planks", 20)],
        [("plate", 30), ("gear", 20), ("wire", 30)],
        [("glass", 20), ("silicon", 20), ("frame", 10)],
        [("circuit", 15), ("coil", 10), ("tube", 30)],
        [("copper", 40), ("mica", 20), ("hide", 15)],
    ];

    /// <summary>Step <c>i</c> turns a save of format <c>Oldest + i</c> into one of the next format.</summary>
    public static readonly IReadOnlyList<Func<JsonObject, JsonObject>> Steps =
    [
        // 39 → 40: trade by capsule (2026-10-30-trade-capsule); the sales' beat is gone, what stood in a station stays there to send.
        root =>
        {
            root["slices"]!["trade"]!.AsObject().Remove("ticks");
            foreach (var surface in root["surfaces"]!.AsArray()) surface!["slices"]!["trade"]!.AsObject().Remove("ticks");
            return root;
        },
        // 40 → 41: the inventory's room bought by upgrades (2026-10-30-room-upgrades); a world keeps what it had open, its equipment moved up.
        root =>
        {
            var granted = root["slices"]!["knowledge"]!["granted"]!.AsArray();
            var known = granted.Select(g => g!.GetValue<string>()).Concat(["bag1", "bag2", "bag3", "bag4", "bag5", "bag6", "bag7", "bag8", "bag9", "belt1", "belt2", "tradeSlots1", "tradeSlots2"]).Distinct().ToList();
            known.Sort(StringComparer.Ordinal);
            root["slices"]!["knowledge"]!["granted"] = new JsonArray([.. known.Select(k => (JsonNode)k)]);
            foreach (var slices in new[] { root["slices"]! }.Concat(root["surfaces"]!.AsArray().Select(s => s!["slices"]!)))
            {
                foreach (var held in slices["items"]!["inventories"]!.AsArray()) held!["slots"] = InventoryOf41(held["slots"]!.AsArray());
                var stations = slices["grid"]!["machines"]!.AsArray().Where(m => m!["kind"]!.GetValue<string>() is "tradeStation" or "autoTradeStation").Select(m => m!["id"]!.GetValue<int>()).ToHashSet();
                foreach (var held in slices["items"]!["crates"]!.AsArray())
                    if (stations.Contains(held!["id"]!.GetValue<int>()))
                        while (held["slots"]!.AsArray().Count < 8) held["slots"]!.AsArray().Add(null);
            }
            return root;
        },
        // 41 → 42: the fluff is gone from the game (2026-11-01-creatures-in-ink), and so are the ones a world had.
        root =>
        {
            foreach (var surface in root["surfaces"]!.AsArray())
            {
                var creatures = surface!["slices"]!["creatures"]!["creatures"]!.AsArray();
                foreach (var fluff in creatures.Where(c => c!["species"]!.GetValue<string>() == "fluff").ToList()) creatures.Remove(fluff);
            }
            return root;
        },
        // 42 → 43: the tree is gone (docs/decisions/2026-11-05-the-board.md), its gates' deposits with it; what they opened stays granted.
        root =>
        {
            root["slices"]!["knowledge"]!.AsObject().Remove("deposits");
            return root;
        },
        // 43 → 44 (liquid-oxygen): the bytes stay, their meaning changes. A tank's oxygen is now liquid, a generator's
        // store and work its gas and progress; a tank piped straight to a vent no longer airs it, and the player re-pipes.
        root => root,
        // 44 → 45 (water): a module added, its slice empty on the ship and every surface: no cistern held water before it.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                slices["water"] = new JsonObject { ["cisterns"] = new JsonArray(), ["making"] = new JsonArray() };
            return root;
        },
        // 45 → 46 (ports-left-to-right): a machine takes on its left and gives on its right, so the tank's and the
        // electrolyser's ports swapped sides and the pod's moved right; a pipe ending at a port's old cell ends at its new one.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                slices["pipes"]!["spans"] = SpansOf46(slices["grid"]!, slices["pipes"]!["spans"]!.AsArray());
            return root;
        },
        // 46 → 47 (2026-11-03-charger-two): the charger holds two batteries; what one held stays in its first slot.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
            {
                var chargers = slices["grid"]!["machines"]!.AsArray().Where(m => m!["kind"]!.GetValue<string>() == "charger").Select(m => m!["id"]!.GetValue<int>()).ToHashSet();
                foreach (var held in slices["items"]!["crates"]!.AsArray())
                    if (chargers.Contains(held!["id"]!.GetValue<int>()))
                        while (held["slots"]!.AsArray().Count < 2) held["slots"]!.AsArray().Add(null);
            }
            return root;
        },
        // 47 → 48 (salvage-drones): a drone bay has a fifth slot, its fuel slot of canisters; its drones stay in the first four.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
            {
                var bays = slices["grid"]!["machines"]!.AsArray().Where(m => m!["kind"]!.GetValue<string>() == "droneBay").Select(m => m!["id"]!.GetValue<int>()).ToHashSet();
                foreach (var held in slices["items"]!["crates"]!.AsArray())
                    if (bays.Contains(held!["id"]!.GetValue<int>()))
                        while (held["slots"]!.AsArray().Count < 5) held["slots"]!.AsArray().Add(null);
            }
            return root;
        },
        // 48 → 49 (2026-11-04-salvage-trips): a salvage drone's net holds several catches, each kept for its look; the piece
        // it caught moves from its target and its kind into the net, a stack it lifted in as its item.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                foreach (var drone in slices["logistics"]?["drones"]?.AsArray() ?? [])
                {
                    var d = drone!.AsObject();
                    if (d["caught"] is { } caught)
                    {
                        d["net"] = new JsonArray(new JsonObject { ["kind"] = caught.GetValue<string>(), ["piece"] = d["piece"]?.GetValue<int>() ?? 0 });
                        d.Remove("caught");
                        d.Remove("piece");
                    }
                    else if (d["load"] is JsonArray { Count: > 0 } load)
                        d["net"] = new JsonArray(new JsonObject { ["kind"] = load[0]!["item"]!.GetValue<string>(), ["piece"] = 0 });
                }
            return root;
        },
        // 49 → 50 (2026-11-04-footprint-is-the-picture): the workbench stands five cells tall and the arc bench four, their whole
        // pictures, where each stood two with the rest drawn over the cells above; one built or planned keeps its floor, its top up.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
            {
                int width = slices["grid"]!["width"]!.GetValue<int>();
                int Up(string? kind) => kind switch { "workbench" => 3 * width, "arcBench" => 2 * width, _ => 0 };
                foreach (var machine in slices["grid"]!["machines"]!.AsArray())
                    machine!["cell"] = machine["cell"]!.GetValue<int>() - Up(machine["kind"]!.GetValue<string>());
                foreach (var plan in slices["building"]?["plans"]?.AsArray() ?? [])
                    if (plan!["place"] is { } place && place["layer"]?.GetValue<string>() == "machine")
                        plan["cell"] = plan["cell"]!.GetValue<int>() - Up(place["kind"]?.GetValue<string>());
            }
            return root;
        },
        // 50 → 51 (2026-11-06-no-ice-canister): the canister's craft is gone, so are its queued entries and its grant; the ice
        // paid for them goes with them, a planet's ice being all a player could have queued it of.
        root =>
        {
            const string gone = "canister";
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                foreach (var queue in slices["crafting"]?["queues"]?.AsArray() ?? [])
                {
                    var entries = queue!["entries"]!.AsArray();
                    if (entries.FirstOrDefault()?["recipe"]?.GetValue<string>() == gone) queue["progress"] = 0;
                    foreach (var entry in entries.Where(e => e!["recipe"]!.GetValue<string>() == gone).ToList()) entries.Remove(entry);
                }
            if (root["slices"]!["knowledge"]?["granted"] is JsonArray granted)
                foreach (var grant in granted.Where(g => g!.GetValue<string>() == gone).ToList()) granted.Remove(grant);
            return root;
        },
        // 51 → 52 (2026-11-07-radar-mast): the radar antenna is a mast six cells tall where it stood four; one built or planned
        // keeps the roof it stood on, its top two cells up.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
            {
                int width = slices["grid"]!["width"]!.GetValue<int>();
                int Up(string? kind) => kind switch { "radarAntenna" => 2 * width, _ => 0 };
                foreach (var machine in slices["grid"]!["machines"]!.AsArray())
                    machine!["cell"] = machine["cell"]!.GetValue<int>() - Up(machine["kind"]!.GetValue<string>());
                foreach (var plan in slices["building"]?["plans"]?.AsArray() ?? [])
                    if (plan!["place"] is { } place && place["layer"]?.GetValue<string>() == "machine")
                        plan["cell"] = plan["cell"]!.GetValue<int>() - Up(place["kind"]?.GetValue<string>());
            }
            return root;
        },
        // 52 → 53 (2026-11-07-creative-per-player): creative mode is each peer's; a world in creative mode keeps it for every peer
        // that has an inventory on any surface.
        root =>
        {
            var all = new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)).ToList();
            var peers = all.SelectMany(s => s["items"]!["inventories"]!.AsArray().Select(h => h!["id"]!.GetValue<int>())).Distinct().Order().ToList();
            foreach (var slices in all)
            {
                if (slices["items"]!["creative"] is JsonArray) continue;
                bool on = slices["items"]!["creative"]?.GetValue<bool>() == true;
                slices["items"]!["creative"] = new JsonArray([.. (on ? peers : []).Select(p => (JsonNode)p)]);
            }
            return root;
        },
        // 53 → 54 (2026-11-07-night-chills): the sky, a module added right after the grid; a planet in an older save wakes at the
        // start of its day. Loading reads slices in the modules' order, so each slices object is rebuilt with it in its place.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
            {
                var obj = slices.AsObject();
                var kept = obj.ToList();
                obj.Clear();
                foreach (var (name, slice) in kept)
                {
                    obj[name] = slice;
                    if (name == "grid") obj["sky"] = new JsonObject { ["time"] = 0 };
                }
            }
            return root;
        },
        // 54 → 55 (2026-11-08-lurker-attacks): a capback's first move is a vent where it was a pounce; one mid-pounce stops where it is.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                foreach (var creature in slices["creatures"]?["creatures"]?.AsArray() ?? [])
                    if (creature!["species"]?.GetValue<string>() == "capback")
                        (creature["act"], creature["vx"], creature["vy"]) = (null, 0, 0);
            return root;
        },
        // 55 → 56 (flowing-liquids): a module added, its slice where it runs, after building, on the ship and every
        // surface: no clock run, no cell changed; a planet grows its lakes again from its seed as it loads.
        root =>
        {
            root["slices"] = Inserted56(root["slices"]!.AsObject());
            foreach (var surface in (root["surfaces"]?.AsArray() ?? []))
                surface!["slices"] = Inserted56(surface["slices"]!.AsObject());
            return root;
        },
        // 56 → 57 (generated-vessels): the places module joins last, on the ship and every surface: no contact found, no vessel out.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                slices["places"] = new JsonObject { ["contacts"] = new JsonArray(), ["nextContactId"] = 1 };
            return root;
        },
        // 57 → 58 (2026-11-08-mafia-reputation): orders give way to reputation; the world's level is the old orders met in turn, the
        // next counted from now. Both order lists frozen here, so a later change to the market's never changes what this step makes.
        root =>
        {
            var knowledge = root["slices"]!["knowledge"]!.AsObject();
            var sold = (knowledge["sold"]?.AsArray() ?? []).ToDictionary(s => s!["item"]!.GetValue<string>(), s => s!["count"]!.GetValue<int>(), StringComparer.Ordinal);
            int level = 0;
            while (level < OldOrders58.Length && OldOrders58[level].All(d => sold.GetValueOrDefault(d.Item) >= d.Count)) level++;
            var start = level < NewOrders58.Length ? NewOrders58[level] : [];
            knowledge["soldWorth"] = 0;
            knowledge["reputation"] = new JsonObject
            {
                ["level"] = level,
                ["base"] = new JsonArray([.. start.Select(d => d.Item).Order(StringComparer.Ordinal)
                    .Select(item => (JsonNode)new JsonObject { ["item"] = item, ["count"] = sold.GetValueOrDefault(item) })]),
                ["baseWorth"] = 0,
            };
            return root;
        },
        // 58 → 59 (2026-11-08-radar-contacts): a contact has a place on the orbit and a time left. One held already lies at the
        // nearest, right of the ship, and stays the whole 15 min (numbers frozen here); the radar's own first comes 15 min on.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                foreach (var contact in slices["places"]?["contacts"]?.AsArray() ?? [])
                    (contact!["offset"], contact["left"]) = (25, 18_000);
            return root;
        },
        // 59 → 60 (2026-11-08-mafia-deliveries): the mafia's gear is sold as items, its crafts gone, so are their queued entries and their
        // blueprints; the parts paid for them go with them, as the canister's did at 51 (pre-release, no refund).
        root =>
        {
            string[] gone = ["scanner", "powerDriver", "heavyHelmet", "plasmaCutter", "regenSuit"];
            bool Gone(JsonNode? id) => gone.Contains(id!.GetValue<string>(), StringComparer.Ordinal);
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                foreach (var queue in slices["crafting"]?["queues"]?.AsArray() ?? [])
                {
                    var entries = queue!["entries"]!.AsArray();
                    if (entries.FirstOrDefault() is { } first && Gone(first["recipe"])) queue["progress"] = 0;
                    foreach (var entry in entries.Where(e => Gone(e!["recipe"])).ToList()) entries.Remove(entry);
                }
            if (root["slices"]!["knowledge"]?["granted"] is JsonArray granted)
                foreach (var grant in granted.Where(Gone).ToList()) granted.Remove(grant);
            return root;
        },
        // 60 → 61 (unified-damage): strengths and block damages move to tenths, so a saved crack's damage changes meaning; cracks
        // heal in seconds anyway, so they go rather than being scaled (a pile's, still in hit points, with them).
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                if (slices["building"]?["cracks"] is JsonArray cracks) cracks.Clear();
            return root;
        },
        // 61 → 62 (catcher-loot): the wanted meter fills by the worth of loot, not by breaths of activity, so a saved one changes
        // meaning; it empties, its need drawn again. A hunt on goes on: its catcher calls it off as it ends.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                if (slices["crew"]?["heroes"] is JsonArray heroes)
                    foreach (var hero in heroes.OfType<JsonObject>())
                    {
                        hero.Remove("stirring");
                        hero.Remove("wanted");
                        hero.Remove("need");
                    }
            return root;
        },
        // 62 → 63 (food-and-the-body): the galley burns fuel, its first slot; what it made moves one slot on, into its outputs.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
            {
                var galleys = slices["grid"]!["machines"]!.AsArray().Where(m => m!["kind"]!.GetValue<string>() == "galley").Select(m => m!["id"]!.GetValue<int>()).ToHashSet();
                foreach (var held in slices["items"]!["crates"]!.AsArray())
                    if (galleys.Contains(held!["id"]!.GetValue<int>())) held["slots"]!.AsArray().Insert(0, null);
            }
            return root;
        },
        // 63 → 64 (vessel-worlds): a vessel lies on a surface of its own, so the grid keeps no reserved box; one an old save had
        // beside the ship stays there as plain cells, built on and taken apart like any.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]!)))
                (slices["grid"] as JsonObject)?.Remove("reserved");
            return root;
        },
        // 64 → 65 (hungry-respawn): the pod prints no paste, no food any more; a hero holding some loses it, hungry with nothing else.
        // A closed surface, a vessel not yet boarded, has no slices to look in.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                foreach (var hero in slices["crew"]!["heroes"]!.AsArray().Select(h => h!.AsObject()))
                {
                    if (hero["meals"] is not JsonArray meals) continue;
                    foreach (var paste in meals.Where(m => m!["food"]!.GetValue<string>() == "podPaste").ToList()) meals.Remove(paste);
                    if (meals.Count == 0) hero.Remove("meals");
                }
            return root;
        },
        // 65 → 66 (trash-slot): every inventory gets the trash, an empty slot after its equipment; a closed surface has none.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                foreach (var held in slices["items"]!["inventories"]!.AsArray())
                    held!["slots"]!.AsArray().Add(null);
            return root;
        },
        // 66 → 67 (fuel-liquid): biofuel is a liquid in stores, saved last. The cans in a pod's, a biofuel generator's or an engine's
        // slot, and in a fermenter's output, all go into its store, over its capacity if they were; a pod in the air carries them.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                var stores = new JsonArray();
                var slots = new Dictionary<int, int>();
                // A store that is a station (the fermenter) made its fuel into its output, slot 1; the others took it into slot 0.
                foreach (var m in slices["grid"]!["machines"]!.AsArray())
                    if (Content.Machines.TryGet(m!["kind"]!.GetValue<string>(), out var spec) && spec.Is(Content.MachineTrait.HoldsFuel))
                        slots[m["id"]!.GetValue<int>()] = Content.Stations.TryGet(spec.Kind, out _) ? 1 : 0;
                var crates = slices["items"]!["crates"]!.AsArray();
                foreach (var held in crates.OfType<JsonObject>().ToList())
                {
                    int id = held["id"]!.GetValue<int>();
                    if (!slots.TryGetValue(id, out int slot)) continue;
                    var all = held["slots"]!.AsArray();
                    int cans = slot < all.Count && all[slot] is JsonObject s && s["item"]!.GetValue<string>() == Content.Fuel.Item ? s["count"]!.GetValue<int>() : 0;
                    if (cans > 0) all[slot] = null;
                    // The fermenter's output slot goes: it holds one slot now, its input.
                    if (slot == 1)
                        while (all.Count > 1) all.RemoveAt(all.Count - 1);
                    if (all.All(x => x == null)) crates.Remove(held);
                    if (cans > 0) stores.Add(new JsonObject { ["machine"] = id, ["amount"] = cans * Content.Fuel.Can });
                }
                foreach (var flight in slices["landing"]!["flights"]!.AsArray().OfType<JsonObject>())
                    if (flight["load"] is JsonObject load && load["item"]!.GetValue<string>() == Content.Fuel.Item)
                    {
                        flight["fuel"] = load["count"]!.GetValue<int>() * Content.Fuel.Can;
                        flight["load"] = null;
                    }
                slices.AsObject()["fuel"] = new JsonObject { ["stores"] = stores };
            }
            return root;
        },
        // 67 → 68 (light-drone): the helmet lamp is the light drone. Every string in the save that is the old id is the item, its
        // craft or its blueprint, wherever it lies; the lists kept sorted by id are sorted again.
        root =>
        {
            Renamed68(root);
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                if (slices["knowledge"] is not JsonObject knowledge) continue;
                if (knowledge["granted"] is JsonArray granted) SortedBy68(granted, g => g!.GetValue<string>());
                if (knowledge["sold"] is JsonArray sold) SortedBy68(sold, t => t!["item"]!.GetValue<string>());
                if (knowledge["reputation"]?["base"] is JsonArray goods) SortedBy68(goods, t => t!["item"]!.GetValue<string>());
            }
            return root;
        },
        // 68 → 69 (light-drone): the scanner is a mode of the light drone, no item. Every saved scanner stack, worn, carried, in a
        // crate, on the floor or in a load, is a drone, its count kept; a save that held one knows the mode. A delivery stays.
        root =>
        {
            bool had = false;
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                foreach (var slice in slices.AsObject().Where(p => p.Key != "knowledge").Select(p => p.Value))
                    had |= Drones69(slice);
            if (had && root["slices"]!["knowledge"]?["granted"] is JsonArray granted && !granted.Any(g => g!.GetValue<string>() == "scanner"))
            {
                granted.Add("scanner");
                SortedBy68(granted, g => g!.GetValue<string>());
            }
            return root;
        },
        // 69 → 70 (drone-companion): the mount slot is gone, the drone a pairing. An inventory of format 69's 47 slots loses its
        // seventh equipment slot; a peer whose drone sat there is paired. Nothing else of old saves is kept (saves break at release).
        root =>
        {
            var paired = new SortedSet<int>();
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                foreach (var held in slices["items"]!["inventories"]!.AsArray())
                {
                    var slots = held!["slots"]!.AsArray();
                    if (slots.Count != Mount70 + 3) continue;
                    if (slots[Mount70] is JsonObject drone && drone["item"]!.GetValue<string>() == "lightDrone") paired.Add(held["id"]!.GetValue<int>());
                    slots.RemoveAt(Mount70);
                }
            if (root["slices"]!["players"] is JsonObject players) players["drones"] = new JsonArray([.. paired.Select(p => (JsonNode)p)]);
            return root;
        },
        // 70 → 71 (drone-lessons): the lessons, rules only, save an empty slice aboard and on every open surface. A lamp or scanner the
        // crew bought stays known to all (saves break at release).
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                slices.AsObject()["lessons"] = new JsonObject();
            return root;
        },
        // 71 → 72 (drone-colour): the eight suit colours in their own order: a hero keeps its colour, or its nearest, the amber one
        // gone for lime.
        root =>
        {
            foreach (var worn in root["slices"]!["players"]?["colours"]?.AsArray() ?? [])
                worn!["colour"] = Colours72[worn["colour"]!.GetValue<int>()];
            return root;
        },
        // 72 → 73 (debris-physics): every piece tumbles, its angle and spin from its id as a new one's are, on every surface.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                foreach (var piece in slices["debris"]?["pieces"]?.AsArray() ?? [])
                {
                    var (angle, spin) = Debris.DebrisModule.TumbleOf(piece!["id"]!.GetValue<int>(), piece["item"]!.GetValue<string>());
                    (piece["angle"], piece["spin"]) = (angle, spin);
                }
            return root;
        },
        // 73 → 74 (debris-physics): every piece moves at its own drift, and every reel is dropped: lines take their place, none yet.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                foreach (var piece in slices["debris"]?["pieces"]?.AsArray() ?? [])
                {
                    (piece!["vx"], piece["vy"]) = (-(piece["speed"]?.GetValue<int>() ?? 0), 0);
                    piece.AsObject().Remove("reel");
                }
            return root;
        },
        // 74 → 75 (inventor-toys): the companion is gone. The pairings, the cores, the heroes' light and meeting, the lost core, the
        // lessons' slice, the deeds, the alien core and every light drone are dropped, nothing converted (saves break at release).
        root =>
        {
            if (root["slices"]!["players"] is JsonObject players)
                foreach (var key in new[] { "drones", "cores" }) players.Remove(key);
            foreach (var learner in root["slices"]!["knowledge"]?["learners"]?.AsArray() ?? []) learner!.AsObject().Remove("deeds");
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                slices.AsObject().Remove("lessons");
                if (slices["crew"] is JsonObject crew)
                {
                    crew.Remove("coreLost");
                    foreach (var hero in crew["heroes"]?.AsArray() ?? [])
                        foreach (var key in new[] { "shining", "meets" }) hero!.AsObject().Remove(key);
                }
                if (slices["grid"]?["machines"] is JsonArray machines)
                    foreach (var core in machines.Where(m => m!["kind"]!.GetValue<string>() == "alienCore").ToList()) machines.Remove(core);
                Dropped(slices, "lightDrone");
            }
            return root;
        },
        // 75 → 76 (terminal-market): the market is a terminal; the trade stations, their capsules and slots, and the mafia's reputation
        // are gone. A station's goods, a capsule away, a half-built station and a queued slot upgrade are lost, no refund (saves break at
        // release); the credits stay. A drone bound for a station lays its cargo where it is, as for any target gone.
        root =>
        {
            static bool Gone(string id) => id is "tradeStation" or "autoTradeStation" || id.StartsWith("tradeSlots", StringComparison.Ordinal);
            if (root["slices"]!["knowledge"] is JsonObject knowledge)
            {
                foreach (var key in new[] { "sold", "soldWorth", "reputation" }) knowledge.Remove(key);
                if (knowledge["granted"] is JsonArray granted)
                    foreach (var grant in granted.Where(g => Gone(g!.GetValue<string>())).ToList()) granted.Remove(grant);
                foreach (var learner in knowledge["learners"]?.AsArray() ?? [])
                    if (learner!["granted"] is JsonArray own)
                        foreach (var grant in own.Where(g => Gone(g!.GetValue<string>())).ToList()) own.Remove(grant);
                var lost = new HashSet<int>();
                if (knowledge["deliveries"] is JsonArray deliveries)
                    foreach (var delivery in deliveries.Where(d => Gone(d!["good"]!.GetValue<string>())).ToList())
                    {
                        lost.Add(delivery!["id"]!.GetValue<int>());
                        deliveries.Remove(delivery);
                    }
                foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                    if (slices["debris"]?["pieces"] is JsonArray pieces)
                        foreach (var piece in pieces.Where(p => p!["delivery"]?.GetValue<int>() is int d && lost.Contains(d)).ToList()) pieces.Remove(piece);
            }
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                slices.AsObject().Remove("trade");
                if (slices["grid"]?["machines"] is not JsonArray machines) continue;
                var stations = machines.Where(m => Gone(m!["kind"]!.GetValue<string>())).ToList();
                var ids = stations.Select(m => m!["id"]!.GetValue<int>()).ToHashSet();
                foreach (var station in stations) machines.Remove(station);
                if (slices["items"] is JsonObject items)
                {
                    if (items["crates"] is JsonArray crates)
                        foreach (var held in crates.Where(c => ids.Contains(c!["id"]!.GetValue<int>())).ToList()) crates.Remove(held);
                    if (items["kept"] is JsonArray kept)
                        foreach (var entry in kept.Where(k => ids.Contains(k!["machine"]!.GetValue<int>())).ToList()) kept.Remove(entry);
                }
                if (slices["logistics"]?["off"] is JsonArray off)
                    foreach (var id in off.Where(o => ids.Contains(o!.GetValue<int>())).ToList()) off.Remove(id);
                if (slices["building"]?["plans"] is JsonArray plans)
                    foreach (var plan in plans.Where(p => p!["place"]?["kind"] is JsonValue kind && Gone(kind.GetValue<string>())).ToList()) plans.Remove(plan);
            }
            return root;
        },
        // 76 → 77 (satiety): one bar of kcal in place of three meals; the purge and the stimulant are gone. Meals, purges, the food part
        // of a hero's air and every stim stack are dropped, nothing converted: an old hero loads hungry (saves break at release).
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                foreach (var hero in slices["crew"]?["heroes"]?.AsArray() ?? [])
                {
                    foreach (var key in new[] { "meals", "purges" }) hero!.AsObject().Remove(key);
                    if (hero!["shape"] is JsonArray shape)
                        foreach (var part in shape.Where(p => p!["key"]?.GetValue<string>() == "food").ToList()) shape.Remove(part);
                }
                Dropped(slices, "stim");
            }
            return root;
        },
        // 77 → 78 (chip-board): the chips' empty slice, world-wide on the ship's list, last. Suits keep only temperature: the suit's
        // mode and a helmet's part of a hero's air are dropped, the heavy helmet becomes the basic one and the regen suit the basic body
        // wherever they are (saves break at release).
        root =>
        {
            root["slices"]!.AsObject()["chips"] = new JsonObject { ["nextChip"] = Content.Chips.FirstId, ["boards"] = new JsonArray() };
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
                foreach (var hero in slices["crew"]?["heroes"]?.AsArray() ?? [])
                {
                    hero!.AsObject().Remove("suitOn");
                    if (hero["shape"] is JsonArray shape)
                        foreach (var part in shape.Where(p => p!["key"]?.GetValue<string>() != "lungs").ToList()) shape.Remove(part);
                }
            Renamed(root, "heavyHelmet", "helmet");
            Renamed(root, "regenSuit", "suit");
            return root;
        },
        // 78 → 79 (open-space): a hero is at a spot in the plane, not a grid cell. Each hero's cell becomes its column and row
        // by the width of its own surface's grid, rounded down, so one the fuzz left off the grid stays off it.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                if (slices["crew"]?["heroes"] is not JsonArray heroes || slices["grid"]?["width"] is not JsonValue w) continue;
                int width = w.GetValue<int>();
                foreach (var hero in heroes)
                {
                    if (hero!["cell"] is not JsonValue saved) continue;
                    int cell = saved.GetValue<int>(), y = Spot.Down(cell, width);
                    hero.AsObject().Remove("cell");
                    hero["at"] = new JsonObject { ["x"] = cell - y * width, ["y"] = y };
                }
            }
            return root;
        },
        // 79 → 80 (open-space): a drum's pending burst is at a spot in the plane, not a grid cell. Each one's cell becomes its
        // column and row by the width of its own surface's grid, as a hero's did in 79.
        root =>
        {
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                if (slices["debris"]?["bursting"] is not JsonArray bursting || slices["grid"]?["width"] is not JsonValue w) continue;
                int width = w.GetValue<int>();
                foreach (var burst in bursting)
                {
                    if (burst!["cell"] is not JsonValue saved) continue;
                    int cell = saved.GetValue<int>(), y = Spot.Down(cell, width);
                    burst.AsObject().Remove("cell");
                    burst["at"] = new JsonObject { ["x"] = cell - y * width, ["y"] = y };
                }
            }
            return root;
        },
        // 80 → 81 (open-space): a creature's memories of places are spots in the plane, not grid cells. Its path and every
        // note that held a cell are dropped, its gather with them: a creature from an older save plans and aims again.
        root =>
        {
            string[] forgotten = ["aim", "blinkAt", "blinkTo", "driftX", "driftY", "held", "sampleX", "sampleY", "sought", "spot"];
            foreach (var slices in new[] { root["slices"]! }.Concat((root["surfaces"]?.AsArray() ?? []).Select(s => s!["slices"]).OfType<JsonNode>()))
            {
                if (slices["creatures"]?["creatures"] is not JsonArray creatures) continue;
                foreach (var creature in creatures.OfType<JsonObject>())
                {
                    creature.Remove("path");
                    if (creature["mem"] is not JsonArray mem) continue;
                    for (int i = mem.Count - 1; i >= 0; i--)
                        if (mem[i]?["key"]?.GetValue<string>() is { } key && forgotten.Contains(key, StringComparer.Ordinal)) mem.RemoveAt(i);
                    if (mem.Count == 0) creature.Remove("mem");
                }
            }
            return root;
        },
        // 81 → 82 (chip-board): a chip no longer saves its family's whole row beside the family's id.
        root =>
        {
            if (root["slices"]?["chips"]?["boards"] is not JsonArray boards) return root;
            foreach (var board in boards.OfType<JsonObject>())
            {
                var chips = new[] { "storage", "seated", "living" }.SelectMany(k => board[k] as JsonArray ?? []).Append(board["keystone"]);
                foreach (var chip in chips.OfType<JsonObject>()) chip.Remove("kind");
            }
            return root;
        },
    ];

    /// <summary><paramref name="node"/> with every string value <paramref name="from"/> in it, however deep, made <paramref name="to"/>.</summary>
    private static void Renamed(JsonNode? node, string from, string to)
    {
        JsonNode? Of(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) && s == from ? JsonValue.Create(to) : null;
        switch (node)
        {
            case JsonObject o:
                foreach (var key in o.Select(p => p.Key).ToList())
                    if (Of(o[key]) is { } renamed) o[key] = renamed;
                    else Renamed(o[key], from, to);
                break;
            case JsonArray a:
                for (int i = 0; i < a.Count; i++)
                    if (Of(a[i]) is { } renamed) a[i] = renamed;
                    else Renamed(a[i], from, to);
                break;
        }
    }

    /// <summary>Every <paramref name="item"/> stack in <paramref name="node"/>, however deep, gone: a slot left empty, any other list's entry removed.</summary>
    private static void Dropped(JsonNode? node, string item, bool slots = false)
    {
        bool Gone(JsonNode? n) => n is JsonObject o && o.ContainsKey("count") && o["item"] is JsonValue v && v.TryGetValue(out string? id) && id == item;
        switch (node)
        {
            case JsonObject o:
                foreach (var key in o.Select(p => p.Key).ToList()) Dropped(o[key], item, key == "slots");
                break;
            case JsonArray a:
                for (int i = a.Count - 1; i >= 0; i--)
                {
                    if (!Gone(a[i])) Dropped(a[i], item);
                    else if (slots) a[i] = null;
                    else a.RemoveAt(i);
                }
                break;
        }
    }

    /// <summary>Format 69's mount slot: the seventh equipment slot after 38 own ones, the cape and the trash after it.</summary>
    private const int Mount70 = 44;

    /// <summary>Every stack in <paramref name="node"/>, however deep, of <c>scanner</c> made <c>lightDrone</c>; whether there was one.</summary>
    private static bool Drones69(JsonNode? node)
    {
        bool had = false;
        switch (node)
        {
            case JsonObject o:
                if (o["item"] is JsonValue v && v.TryGetValue(out string? item) && item == "scanner" && o.ContainsKey("count"))
                {
                    o["item"] = "lightDrone";
                    had = true;
                }
                foreach (var key in o.Select(p => p.Key).ToList()) had |= Drones69(o[key]);
                break;
            case JsonArray a:
                foreach (var n in a) had |= Drones69(n);
                break;
        }
        return had;
    }

    /// <summary><paramref name="node"/> with every string value <c>helmetLamp</c> in it, however deep, made <c>lightDrone</c>.</summary>
    private static void Renamed68(JsonNode? node)
    {
        static JsonNode? Of(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) && s == "helmetLamp" ? JsonValue.Create("lightDrone") : null;
        switch (node)
        {
            case JsonObject o:
                foreach (var key in o.Select(p => p.Key).ToList())
                    if (Of(o[key]) is { } renamed) o[key] = renamed;
                    else Renamed68(o[key]);
                break;
            case JsonArray a:
                for (int i = 0; i < a.Count; i++)
                    if (Of(a[i]) is { } renamed) a[i] = renamed;
                    else Renamed68(a[i]);
                break;
        }
    }

    /// <summary><paramref name="list"/> sorted ordinally by <paramref name="key"/>, in place.</summary>
    private static void SortedBy68(JsonArray list, Func<JsonNode?, string> key)
    {
        var sorted = list.OrderBy(key, StringComparer.Ordinal).ToList();
        list.Clear();
        foreach (var n in sorted) list.Add(n);
    }

    /// <summary>The slices with liquids' empty one after building's, where its module runs: a save holds them in that order.</summary>
    private static JsonObject Inserted56(JsonObject slices)
    {
        var all = slices.ToList();
        slices.Clear();
        var inserted = new JsonObject();
        foreach (var (id, slice) in all)
        {
            inserted[id] = slice;
            if (id == "building") inserted["liquids"] = new JsonObject { ["clock"] = 0, ["cells"] = new JsonArray() };
        }
        return inserted;
    }

    /// <summary><paramref name="old"/> with each end at a moved port's old cell at its new one, in order, a span made twice or made a point gone.</summary>
    private static JsonArray SpansOf46(JsonNode grid, JsonArray old)
    {
        int width = grid["width"]!.GetValue<int>();
        var moved = new Dictionary<int, int>();
        foreach (var machine in grid["machines"]!.AsArray())
        {
            int cell = machine!["cell"]!.GetValue<int>();
            int At(int x, int y) => cell + y * width + x;
            switch (machine["kind"]!.GetValue<string>())
            {
                case "tank": (moved[At(0, 2)], moved[At(3, 2)]) = (At(3, 2), At(0, 2)); break;
                case "electrolyser": (moved[At(3, 5)], moved[At(0, 5)]) = (At(0, 5), At(3, 5)); break;
                case "lifepod": moved[At(0, 5)] = At(5, 5); break;
            }
        }
        int To(JsonNode span, string end) => moved.TryGetValue(span[end]!.GetValue<int>(), out int now) ? now : span[end]!.GetValue<int>();
        var spans = old.Select(s => (A: To(s!, "a"), B: To(s!, "b"), Paid: s!["paid"]!.GetValue<bool>()))
            .Select(s => (A: Math.Min(s.A, s.B), B: Math.Max(s.A, s.B), s.Paid)).Where(s => s.A != s.B)
            .OrderBy(s => s.A).ThenBy(s => s.B).ToList();
        var kept = new JsonArray();
        for (int i = 0; i < spans.Count; i++)
            if (i == 0 || (spans[i].A, spans[i].B) != (spans[i - 1].A, spans[i - 1].B))
                kept.Add(new JsonObject { ["a"] = spans[i].A, ["b"] = spans[i].B, ["paid"] = spans[i].Paid });
        return kept;
    }

    /// <summary>An inventory of 36 own slots, then its equipment, as 38 own slots, then the same equipment.</summary>
    private static JsonArray InventoryOf41(JsonArray old)
    {
        JsonNode?[] Take(int from, int count) => [.. old.Skip(from).Take(count).Select(n => n?.DeepClone())];
        var none = new JsonNode?[1];
        return new JsonArray([.. Take(0, 36), none[0], none[0], .. Take(36, 8)]);
    }

    /// <summary>The format a save says it has.</summary>
    public static int FormatOf(string save) => JsonNode.Parse(save)!["format"]!.GetValue<int>();

    /// <summary>
    /// <paramref name="save"/> in this build's format, every step run from its own; a save of this
    /// format comes back as it is, and one older than <see cref="Oldest"/> or newer than this build as
    /// it is too, for <see cref="World.Load"/> to refuse with its reason.
    /// </summary>
    public static string Upgrade(string save)
    {
        int format = FormatOf(save);
        if (format == World.SaveFormat || format < Oldest || format > World.SaveFormat) return save;
        var root = JsonNode.Parse(save)!.AsObject();
        for (int f = format; f < World.SaveFormat; f++)
        {
            root = Steps[f - Oldest](root);
            root["format"] = f + 1;
        }
        return root.ToJsonString();
    }
}
