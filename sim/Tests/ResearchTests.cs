using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Content;
using Stillwake.Sim.Building;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Items;
using Stillwake.Sim.Research;
using Xunit;
using ResearchSpec = Stillwake.Content.Research;
using Slot = Stillwake.Sim.Items.Place;

namespace Stillwake.Sim.Tests;

/// <summary>
/// What is known, and the market's terminal (terminal-market): every lot open from the start, bought with credits and its resources from
/// the bag, then the crates; what the bag and the crates hold sold at once.
/// </summary>
public class ResearchTests
{
    private const int Width = 10;
    /// <summary>The cell of the map's character at (<paramref name="x"/>, <paramref name="y"/>), doubled (0104).</summary>
    private static int At(int x, int y) => 2 * y * 2 * Width + 2 * x;

    /// <summary>Ten wide, granting <paramref name="known"/> or, with null, everything: a crate in a room.</summary>
    private static Layout Map(IReadOnlyList<string>? known)
    {
        string[] rows =
        [
            "##########",
            "#KK......#",
            "#........#",
            "##########",
        ];
        var layout = Layout.Parse(rows, null);
        return known == null ? layout : layout with { Known = known };
    }

    /// <summary>A world knowing what the wreck does and <paramref name="known"/>, with <paramref name="credits"/> earned.</summary>
    private static Scenario SetUp(int credits = 0, IReadOnlyList<string>? known = null)
    {
        var w = new Scenario(Map([.. ResearchSpec.StartKnown, .. known ?? []]), doubled: true);
        w.M.Knowledge.Earn(credits);
        return w;
    }

    private static int CrateOf(Scenario w) => w.M.Grid.MachinesOf("crate").Single().Id;
    private static TechNode Node(string id) => ResearchSpec.Node(id)!;
    private static int Price(string item) => Market.PriceOf(item)!.Value;

    private static int Bag(Scenario w, string item, int peer = 0) => w.M.Items.Inventory(peer).Take(Inventory.Slots).Sum(s => s?.Item == item ? s.Count : 0);
    private static int Crated(Scenario w, string item) => w.M.Items.Crate(CrateOf(w)).Sum(s => s?.Item == item ? s.Count : 0);

    // Buying.

    [Fact]
    public void BuysALotWithNoResourcesSpendingItsPriceAndKnowingWhatItOpensAlone()
    {
        var bag = Node("bag1");
        Assert.Empty(bag.Pay);
        var w = SetUp(credits: Prices.Of(bag) + 2);
        Assert.False(w.M.Research.Knows(0, "bag1"));
        w.Do(new BuyBlock("bag1")).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(2, w.M.Research.Credits);
        Assert.True(w.M.Research.Done(0, bag));
        Assert.False(w.M.Research.Knows(0, "bag1"));
        ResearchTesting.Receive(w);
        Assert.True(w.M.Research.Knows(0, "bag1"));
        Assert.False(w.M.Research.Knows(0, "bag2"));
    }

    [Fact]
    public void ALotsResourcesLeaveTheBagFirstThenTheCrates()
    {
        var lot = Node("bag3");
        Assert.Equal([("iron", 5)], lot.Pay);
        var w = SetUp(credits: Prices.Of(lot)).GiveItems(0, ("iron", 3));
        w.FillCrate(CrateOf(w), ("iron", 4));
        w.Do(new BuyBlock("bag3")).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((0, 2, 0), (Bag(w, "iron"), Crated(w, "iron"), w.M.Research.Credits));
        Assert.Equal(["bag3"], w.M.Knowledge.Deliveries.Select(d => d.Good));
    }

    [Fact]
    public void ALotOfTwoResourcesTakesBoth()
    {
        var lot = Node("heavyHelmet");
        Assert.Equal([("frame", 3), ("glass", 2)], lot.Pay);
        var w = SetUp().Afford("heavyHelmet").GiveItems(0, ("glass", 1));
        w.Do(new BuyBlock("heavyHelmet")).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((0, 1), (Bag(w, "frame"), Bag(w, "glass")));
    }

    [Fact]
    public void EveryLotIsBuyableAtTickZero()
    {
        var w = SetUp();
        foreach (var lot in ResearchSpec.Nodes) w.Afford(lot.Id);
        Assert.All(ResearchSpec.Nodes, lot => Assert.Null(w.M.Research.BuyProblem(lot, 0)));
        foreach (var lot in ResearchSpec.Nodes) w.Do(new BuyBlock(lot.Id));
        w.Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(ResearchSpec.Nodes.Select(n => n.Id), w.M.Knowledge.Deliveries.Select(d => d.Good));
        Assert.Equal(0, w.M.Research.Credits);
        Assert.All(ResearchSpec.Nodes.SelectMany(n => n.Pay), p => Assert.Equal(0, Bag(w, p.Item)));
    }

    /// <summary>The user's prices (2026-11-03-the-heavy-helmet): a craft's lot priced by its worth, as a blueprint's.</summary>
    [Fact]
    public void TheHeavyHelmetCostsFiveThousandAndBoughtIsDelivered()
    {
        Assert.Equal(5000, Prices.Of(Node("heavyHelmet")));
        var w = SetUp(credits: 100_000).GiveItems(0, ("frame", 3), ("glass", 2));
        Assert.False(w.M.Research.Knows(0, "heavyHelmet"));
        w.Do(new BuyBlock("heavyHelmet")).Run();
        Assert.Empty(w.Refusals);
        Assert.True(w.M.Knowledge.InFlight("heavyHelmet"));
        Assert.Equal(100_000 - 5000, w.M.Research.Credits);
    }

    /// <summary>The regen suit (2026-11-03-the-regen-suit), sold whole (2026-11-08-mafia-deliveries): eight times its worth, twelve thousand.</summary>
    [Fact]
    public void TheRegenSuitCostsTwelveThousand()
    {
        Assert.Equal(12000, Prices.Of(Node("regenSuit")));
    }

    /// <summary>Gear (2026-11-08-mafia-deliveries): the power driver, sold again and again, each bought one delivered and paid in full.</summary>
    [Fact]
    public void GearIsBoughtTwiceAndEachIsDeliveredAndPaid()
    {
        var w = SetUp().Afford("powerDriver").Afford("powerDriver");
        w.Do(new BuyBlock("powerDriver")).Run().Do(new BuyBlock("powerDriver")).Run();
        Assert.Empty(w.Refusals);
        Assert.False(w.M.Research.Done(0, Node("powerDriver")));
        Assert.Equal(["powerDriver", "powerDriver"], w.M.Knowledge.Deliveries.Select(d => d.Good));
        Assert.Equal((0, 0), (w.M.Research.Credits, Bag(w, "gear")));
    }

    /// <summary>Two buys of one lot on a tick go in stamp order: the second finds it on its way.</summary>
    [Fact]
    public void TwoBuysOfOneLotOnATickTheSecondIsRefusedBought()
    {
        var w = SetUp().Afford("bag3").Afford("bag3", peer: 1);
        w.Do(new BuyBlock("bag3")).Do(new BuyBlock("bag3") { From = 1 }).Run();
        Assert.Equal(["research.bought"], w.Refusals.Select(r => r.Reason));
        Assert.Equal((0, 5), (Bag(w, "iron"), Bag(w, "iron", peer: 1)));
        Assert.Equal(Prices.Of(Node("bag3")), w.M.Research.Credits);
    }

    [Fact]
    public void WhatALotOpensIsPlannedOnceDelivered()
    {
        var w = SetUp().Afford("solarPanel");
        var panel = new Placement("machine", "solarPanel");
        Assert.Equal("building.unknown", w.M.Building.Problem(At(5, 2), panel, 0));
        w.Do(new BuyBlock("solarPanel")).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal("building.unknown", w.M.Building.Problem(At(5, 2), panel, 0));
        ResearchTesting.Receive(w);
        Assert.NotEqual("building.unknown", w.M.Building.Problem(At(5, 2), panel, 0));
    }

    /// <summary>The tablet needs no machine (2026-10-30-tablet-tree): a world with none buys all the same.</summary>
    [Fact]
    public void BuysWithNoMachineInTheWorld()
    {
        var w = new Scenario(Layout.Parse(["##########", "#........#", "#........#", "##########"], null) with { Known = ResearchSpec.StartKnown }, doubled: true);
        w.M.Knowledge.Earn(100_000);
        w.Do(new BuyBlock("bag1")).Run();
        Assert.Empty(w.Refusals);
        Assert.True(w.M.Knowledge.InFlight("bag1"));
    }

    /// <summary>A creative buyer pays the credits and none of the resources, as <c>TakeStock</c> takes nothing of it.</summary>
    [Fact]
    public void ACreativeBuyerPaysCreditsAndNoResources()
    {
        var w = SetUp(credits: Prices.Of(Node("bag3"))).GiveItems(0, ("iron", 2));
        w.Do(new SetCreative(true)).Run();
        w.Do(new BuyBlock("bag3")).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((0, 2), (w.M.Research.Credits, Bag(w, "iron")));
        Assert.True(w.M.Knowledge.InFlight("bag3"));
    }

    // What buying refuses, each leaving everything as it was.

    /// <summary>What a map grants is bought already: refused, nothing charged.</summary>
    [Fact]
    public void ALotKnownFromTheMapIsBought()
    {
        var w = SetUp(credits: 100_000, known: ["bag3"]).GiveItems(0, ("iron", 5));
        w.Do(new BuyBlock("bag3")).Run();
        Assert.Equal(["research.bought"], w.Refusals.Select(r => r.Reason));
        Assert.Equal((100_000, 5), (w.M.Research.Credits, Bag(w, "iron")));
    }

    [Fact]
    public void RefusesALotBoughtAlready()
    {
        var w = SetUp(credits: 100_000);
        w.Do(new BuyBlock("bag1")).Run();
        w.Do(new BuyBlock("bag1")).Run();
        Assert.Equal(["research.bought"], w.Refusals.Select(r => r.Reason));
        Assert.Equal(100_000 - Prices.Of(Node("bag1")), w.M.Research.Credits);
        Assert.Single(w.M.Knowledge.Deliveries);
    }

    /// <summary>No such lot: neither a made-up name nor what the rule grants, which is understood, never bought.</summary>
    [Fact]
    public void RefusesALotThereIsNot()
    {
        var w = SetUp(credits: 100_000);
        w.Do(new BuyBlock("noSuchBlock")).Run();
        w.Do(new BuyBlock("furnace")).Run();
        Assert.Equal(["research.locked", "research.locked"], w.Refusals.Select(r => r.Reason));
        Assert.False(w.M.Research.Knows(0, "furnace"));
        Assert.Equal(100_000, w.M.Research.Credits);
        Assert.Empty(w.M.Knowledge.Deliveries);
    }

    [Fact]
    public void RefusesALotShortOfCreditsAndLeavesThemAndTheResourcesAlone()
    {
        int price = Prices.Of(Node("bag3"));
        var w = SetUp(credits: price - 1).GiveItems(0, ("iron", 5));
        w.Do(new BuyBlock("bag3")).Run();
        Assert.Equal(["research.noCredits"], w.Refusals.Select(r => r.Reason));
        Assert.Equal((price - 1, 5), (w.M.Research.Credits, Bag(w, "iron")));
        Assert.Empty(w.M.Knowledge.Deliveries);
    }

    /// <summary>Three iron held and the lot wants five: refused, nothing taken, from the bag or the crate.</summary>
    [Fact]
    public void RefusesALotShortOfItsResourcesAndTakesNothing()
    {
        int price = Prices.Of(Node("bag3"));
        var w = SetUp(credits: price).GiveItems(0, ("iron", 2));
        w.FillCrate(CrateOf(w), ("iron", 1));
        w.Do(new BuyBlock("bag3")).Run();
        Assert.Equal(["items.notEnough"], w.Refusals.Select(r => r.Reason));
        Assert.Equal((price, 2, 1), (w.M.Research.Credits, Bag(w, "iron"), Crated(w, "iron")));
        Assert.Empty(w.M.Knowledge.Deliveries);
    }

    /// <summary>The resources go between the read and the click: the click is refused, nothing taken.</summary>
    [Fact]
    public void ResourcesSpentByAnotherBeforeTheClickRefuseIt()
    {
        var w = SetUp(credits: Prices.Of(Node("bag3")));
        w.FillCrate(CrateOf(w), ("iron", 5));
        Assert.Null(w.M.Research.BuyProblem(Node("bag3"), 0));
        w.M.Items.TakeStock(1, [("iron", 1)]);
        w.Do(new BuyBlock("bag3")).Run();
        Assert.Equal(["items.notEnough"], w.Refusals.Select(r => r.Reason));
        Assert.Equal((Prices.Of(Node("bag3")), 4), (w.M.Research.Credits, Crated(w, "iron")));
    }

    // Selling.

    [Fact]
    public void SellsTenFromTheBagForTheirPriceAtOnce()
    {
        var w = SetUp().GiveItems(0, ("scrap", 25));
        w.Do(new SellStock("scrap", 10)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((15, 10 * Price("scrap")), (Bag(w, "scrap"), w.M.Research.Credits));
    }

    [Fact]
    public void SellsFromTheBagFirstThenTheCrates()
    {
        var w = SetUp().GiveItems(0, ("wire", 3));
        w.FillCrate(CrateOf(w), ("wire", 5));
        w.Do(new SellStock("wire", 6)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((0, 2, 6 * Price("wire")), (Bag(w, "wire"), Crated(w, "wire"), w.M.Research.Credits));
    }

    /// <summary>More asked than held sells what is held, never refused: "all" read before a drone moved some.</summary>
    [Fact]
    public void AskingMoreThanIsHeldSellsWhatIsHeld()
    {
        var w = SetUp().GiveItems(0, ("iron", 4));
        w.Do(new SellStock("iron", 10)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((0, 4 * Price("iron")), (Bag(w, "iron"), w.M.Research.Credits));
    }

    /// <summary>Gear, tools and toys have no price: never sold, nothing taken.</summary>
    [Fact]
    public void RefusesToSellWhatHasNoPrice()
    {
        var w = SetUp().GiveItems(0, ("powerDriver", 1), ("helmet", 1));
        w.Do(new SellStock("powerDriver", 1)).Do(new SellStock("helmet", 1)).Run();
        Assert.Equal(["research.nothingToSell", "research.nothingToSell"], w.Refusals.Select(r => r.Reason));
        Assert.Equal((1, 1, 0), (Bag(w, "powerDriver"), Bag(w, "helmet"), w.M.Research.Credits));
    }

    [Fact]
    public void RefusesToSellWhatIsNotHeldOrNoneAsked()
    {
        var w = SetUp().GiveItems(0, ("iron", 4));
        w.Do(new SellStock("wire", 1)).Do(new SellStock("iron", 0)).Do(new SellStock("iron", -3)).Run();
        Assert.Equal(["research.nothingToSell", "research.nothingToSell", "research.nothingToSell"], w.Refusals.Select(r => r.Reason));
        Assert.Equal((4, 0), (Bag(w, "iron"), w.M.Research.Credits));
    }

    /// <summary>What is worn, in the trash or in a slot not bought yet is not the bag: never sold.</summary>
    [Fact]
    public void AWornTrashedOrShutSlotIsNeverSold()
    {
        var w = SetUp().Put(Inventory.Slots, new Stack("wire", 2)).Put(Inventory.Trash, new Stack("wire", 3)).Put(Inventory.Slots - 1, new Stack("wire", 4));
        Assert.False(w.M.Items.SlotOpen(0, new Slot(Inventory.Slots - 1)));
        w.Do(new SellStock("wire", 9)).Run();
        Assert.Equal(["research.nothingToSell"], w.Refusals.Select(r => r.Reason));
        w.Refusals.Clear();
        w.Put(0, new Stack("wire", 1));
        w.Do(new SellStock("wire", 9)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(Price("wire"), w.M.Research.Credits);
        Assert.Equal(new Stack("wire", 2), w.M.Items.Inventory(0)[Inventory.Slots]);
        Assert.Equal(new Stack("wire", 3), w.M.Items.Inventory(0)[Inventory.Trash]);
    }

    /// <summary>A creative player sells what it holds (the user plays in creative), never what it does not.</summary>
    [Fact]
    public void ACreativePlayerSellsOnlyWhatItHolds()
    {
        var w = SetUp();
        w.Do(new SetCreative(true)).Run();
        w.Do(new SellStock("iron", 5)).Run();
        Assert.Equal(["research.nothingToSell"], w.Refusals.Select(r => r.Reason));
        w.Refusals.Clear();
        w.GiveItems(0, ("iron", 3));
        w.Do(new SellStock("iron", 5)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal((0, 3 * Price("iron")), (Bag(w, "iron"), w.M.Research.Credits));
    }

    /// <summary>A sale's credits stop at the most an int holds, never wrap.</summary>
    [Fact]
    public void CreditsStopAtTheMostThereCanBe()
    {
        var w = SetUp(credits: int.MaxValue - 5).GiveItems(0, ("iron", 3));
        w.Do(new SellStock("iron", 3)).Run();
        Assert.Empty(w.Refusals);
        Assert.Equal(int.MaxValue, w.M.Research.Credits);
    }

    // Knowing.

    [Fact]
    public void ACreativePeerKnowsAndSeesEverythingDoneWhileTheWorldAndAnotherPeerDoNot()
    {
        var w = SetUp(credits: 3);
        w.Do(new SetCreative(true)).Run();
        Assert.True(w.M.Research.Knows(0, "engine"));
        Assert.All(ResearchSpec.Nodes, n => Assert.True(w.M.Research.Done(0, n), n.Id));
        Assert.False(w.M.Research.KnowsAny("engine"));
        Assert.False(w.M.Research.Knows(1, "engine"));
        Assert.Contains(ResearchSpec.Nodes, n => !w.M.Research.Done(1, n));
        Assert.Equal(3, w.M.Research.Credits);
    }

    [Fact]
    public void KnowsWhatIsGrantedAndNoMore()
    {
        string[] known = ["fireAxe", "crate"];
        var w = SetUp(known: known);
        Assert.True(w.M.Research.Knows(0, "fireAxe"));
        Assert.True(w.M.Research.Knows(0, new Placement("machine", "crate")));
        Assert.False(w.M.Research.Knows(0, "wire"));
        Assert.False(w.M.Research.Knows(0, new Placement("machine", "furnace")));
        Assert.Equal(known.Order(StringComparer.Ordinal), w.M.Research.Recipes(0).Where(r => r.Known).Select(r => r.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TakesTheSolarPanelApartForItsPartsAndBuildsItAgainOnceItsBlueprintIsBought()
    {
        // What it is built of comes back, its photosensitive panel too; its blueprint is the black market's (black-market).
        var w = new Scenario(Layout.Parse(["PPP       ", "          "], null) with { Known = ResearchSpec.StartKnown }, doubled: true);
        var panel = new Placement("machine", "solarPanel");
        var cost = Content.Machines.Get("solarPanel").Cost;
        Assert.False(w.M.Research.Knows(0, panel));
        w.Do(new Deconstruct(At(0, 0), "machine")).Run();
        int mark = w.M.Building.Plans.Single().Id;
        for (int t = 0; t < 400 && w.M.Grid.MachineAt(At(0, 0)) != null; t++) w.Do(new Work(mark)).Run();
        Assert.Null(w.M.Grid.MachineAt(At(0, 0)));
        Assert.All(cost, c => Assert.Equal(c.Count, w.M.Items.Inventory(0).Where(s => s?.Item == c.Item).Sum(s => s!.Count)));
        Assert.False(w.M.Research.Knows(0, panel));
        w.Do(new PlacePlan(At(0, 0), panel)).Run();
        Assert.Equal(["building.unknown"], w.Refusals.Select(r => r.Reason));
        w.Refusals.Clear();
        w.Afford("solarPanel").Do(new BuyBlock("solarPanel")).Run();
        Assert.Empty(w.Refusals);
        ResearchTesting.Receive(w);
        Assert.True(w.M.Research.Knows(0, panel));
    }

    [Fact]
    public void ListsEveryBlueprintThenEveryCraftWithItsCost()
    {
        var w = SetUp();
        var recipes = w.M.Research.Recipes(0);
        Assert.Equal(Blueprints.All.Count + Content.Crafts.All.Count, recipes.Count);
        var coil = recipes.Single(r => r.Id == "coil");
        Assert.Null(coil.Placement);
        Assert.Equal(Content.Crafts.Get("coil").Cost, coil.Cost);
    }

    [Fact]
    public void KnowsEveryBlueprintAndCraftOnAMapThatNamesNone()
    {
        var w = new Scenario(Map(null), doubled: true);
        Assert.All(w.M.Research.Recipes(0).Where(r => ResearchSpec.Node(r.Id) != null), r => Assert.True(r.Known, r.Id));
        Assert.True(w.M.Research.Knows(0, new Placement("machine", "solarPanel")));
    }

    [Fact]
    public void RefusesAPlanForABlueprintNotKnownButInCreativeMode()
    {
        var w = SetUp();
        var wall = Placement.Wall("iron");
        w.Do(new PlacePlan(At(6, 1), wall)).Run();
        Assert.Equal(new[] { "building.unknown" }, w.Refusals.Select(r => r.Reason));
        Assert.Equal("building.unknown", w.M.Building.Problem(At(6, 1), wall, 0));
        w.Do(new SetCreative(true)).Run();
        w.Do(new PlacePlan(At(6, 1), wall)).Run();
        Assert.Equal(new[] { "building.unknown" }, w.Refusals.Select(r => r.Reason));
        Assert.Single(w.M.Building.Plans);
    }

    /// <summary>The names building asks <c>Knows</c> by.</summary>
    [Fact]
    public void KnowsAPlacementByItsBlueprintNameAndEveryOneForACreativePeer()
    {
        var w = SetUp(known: ["wallScrap"]);
        Assert.Equal("wallIron", Blueprints.Of(Placement.Wall("iron")));
        Assert.Equal("backWallScrap", Blueprints.Of(Placement.BackWall("scrap")));
        Assert.Equal("floor", Blueprints.Of(new Placement("structure", "floor")));
        Assert.Equal("furnace", Blueprints.Of(new Placement("machine", "furnace")));
        Assert.True(w.M.Research.Knows(0, Placement.Wall("scrap")));
        Assert.False(w.M.Research.Knows(0, Placement.Wall("iron")));
        w.Do(new SetCreative(true)).Run();
        Assert.True(w.M.Research.Knows(0, Placement.Wall("iron")));
        Assert.True(w.M.Research.Knows(0, "rotor"));
        // The world knows no more for it, nor does another peer.
        Assert.False(w.M.Research.KnowsAny("wallIron"));
        Assert.False(w.M.Research.Knows(1, "rotor"));
    }

    [Fact]
    public void SavesAndLoadsCreditsAndWhatIsBought()
    {
        int price = Prices.Of(Node("bag1"));
        var w = SetUp(credits: price + 45).GiveItems(0, ("iron", 5));
        w.Do(new SellStock("iron", 5)).Do(new BuyBlock("bag1")).Run();
        var before = w.World.Save();
        w.Reload();
        Assert.Equal(before, w.World.Save());
        Assert.Equal(45 + 5 * Price("iron"), w.M.Research.Credits);
        Assert.Equal(["bag1"], w.M.Knowledge.Deliveries.Select(d => d.Good));
    }

    /// <summary>The whole market bought from the start with credits and its resources, every upgrade known once delivered.</summary>
    [Fact]
    public void TheWholeMarketIsBoughtWithCreditsAndResources()
    {
        var w = SetUp();
        foreach (var lot in ResearchSpec.Nodes)
        {
            w.Afford(lot.Id);
            w.Do(new BuyBlock(lot.Id)).Run();
        }
        Assert.Empty(w.Refusals);
        Assert.All(ResearchSpec.Nodes.Where(n => !ResearchModule.Repeats(n.Id)), n => Assert.True(w.M.Research.Done(0, n), n.Id));
        ResearchTesting.Receive(w);
        Assert.All(Upgrades.All, u => Assert.True(w.M.Research.Knows(0, u.Id), u.Id));
    }

    // The invariant.

    /// <summary>A step: a buy of a lot, a sale of an item, or the first lot not bought paid for and bought.</summary>
    private sealed record Step(string? Lot, string? Sold, int Count, bool Next = false);

    /// <summary>Credits never go negative, a sale earns exactly what left's worth, and a buy spends exactly its price.</summary>
    [Property(MaxTest = 40)]
    public Property CreditsMoveOnlyByASaleOrALot()
    {
        var step = Gen.OneOf(
            Gen.Elements(ResearchSpec.Nodes.ToArray()).Select(n => new Step(n.Id, null, 0)),
            Gen.Constant(new Step(null, null, 0, Next: true)),
            Gen.Constant(new Step(null, null, 0, Next: true)),
            from item in Gen.Elements("scrapChunk", "frame", "iron", "helmet", "wire")
            from count in Gen.Choose(-1, 30)
            select new Step(null, item, count));
        var steps = from n in Gen.Choose(0, 40) from s in step.ArrayOf(n) select s;
        return Prop.ForAll(steps.ToArbitrary(), all =>
        {
            var w = SetUp().GiveItems(0, ("scrapChunk", 20), ("iron", 12), ("helmet", 1));
            w.FillCrate(CrateOf(w), ("frame", 7), ("wire", 9));
            foreach (var s in all)
            {
                int credits = w.M.Research.Credits;
                if (s.Sold != null)
                {
                    int held = Held(w, s.Sold);
                    w.Do(new SellStock(s.Sold, s.Count)).Run();
                    int left = held - Held(w, s.Sold);
                    if (left < 0 || left > Math.Max(0, s.Count)) return false;
                    if (w.M.Research.Credits - credits != left * (Market.PriceOf(s.Sold) ?? 0)) return false;
                    continue;
                }
                string? lot = s.Lot;
                if (s.Next && ResearchSpec.Nodes.FirstOrDefault(n => !w.M.Research.Done(0, n)) is { } next)
                {
                    w.Afford(next.Id);
                    credits = w.M.Research.Credits;
                    lot = next.Id;
                }
                if (lot == null) continue;
                int refused = w.Refusals.Count;
                w.Do(new BuyBlock(lot)).Run();
                int spent = w.Refusals.Count == refused ? Prices.Of(Node(lot)) : 0;
                if (credits - w.M.Research.Credits != spent || w.M.Research.Credits < 0) return false;
            }
            return true;
        });
    }

    private static int Held(Scenario w, string item) => w.M.Items.StockTotals(0).Where(t => t.Item == item).Sum(t => t.Count);
}
