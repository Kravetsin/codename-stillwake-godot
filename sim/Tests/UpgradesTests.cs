using Stillwake.Content;
using Stillwake.Sim.Items;
using Stillwake.Sim.Research;
using Xunit;
using Slot = Stillwake.Sim.Items.Place;
using Tree = Stillwake.Content.Research;

namespace Stillwake.Sim.Tests;

/// <summary>Room bought with credits on the black market (2026-10-30-room-upgrades).</summary>
public class UpgradesTests
{
    private static readonly string[] Rows =
    [
        "##########",
        "#........#",
        "#........#",
        "##########",
    ];
    private static readonly int Belt = Inventory.Slots + Inventory.Equipment.ToList().IndexOf("belt");

    /// <summary>A world knowing nothing: a test grants each upgrade it needs.</summary>
    private static Scenario World() => new Scenario(Layout.Parse(Rows, null) with { Known = [] }, doubled: true);

    /// <summary>Upgrade <paramref name="id"/> known, as a purchase leaves it: its price is the market's tests'.</summary>
    private static void Grant(Scenario w, string id) => w.M.Knowledge.Grant(id);

    private static string[] Reasons(Scenario w) => [.. w.Refusals.Select(r => r.Reason)];

    [Fact]
    public void AnInventoryStartsWithTheHotbarAndTwoRowsAndEachBagUpgradeAddsToIt()
    {
        var w = World().GiveItems(0, ("wire", 1));
        Assert.Equal(9 + 2 * 9, Inventory.Start);
        Assert.True(w.M.Items.SlotOpen(0, new Slot(Inventory.Start - 1)));
        Assert.False(w.M.Items.SlotOpen(0, new Slot(Inventory.Start)));
        w.Do(new Move(new Slot(0), new Target(Inventory.Start), 1)).Run();
        Assert.Equal(new[] { "items.noSlot" }, Reasons(w));
        Assert.Equal("wire", w.M.Items.Inventory(0)[0]?.Item);
        Grant(w, "bag1");
        Assert.True(w.M.Items.SlotOpen(0, new Slot(Inventory.Start)));
        Assert.False(w.M.Items.SlotOpen(0, new Slot(Inventory.Start + 1)));
        w.Do(new Move(new Slot(0), new Target(Inventory.Start), 1)).Run();
        Assert.Equal("wire", w.M.Items.Inventory(0)[Inventory.Start]?.Item);
    }

    [Fact]
    public void AFreshHeroInTheWreckOwnsTheStartingSlotsAndEachBagUpgradeWithNothingToPairWith()
    {
        var w = new Scenario(Registry.Wreck with { Meteors = false });
        w.Do(new Stillwake.Sim.Crew.Enter(w.M.Crew.Spawn)).Run();
        Assert.NotNull(w.M.Crew.HeroOf(0));
        Assert.All(Enumerable.Range(0, Inventory.Start), i => Assert.True(w.M.Items.SlotOpen(0, new Slot(i)), $"slot {i}"));
        Assert.False(w.M.Items.SlotOpen(0, new Slot(Inventory.Start)));
        Grant(w, "bag1");
        Assert.True(w.M.Items.SlotOpen(0, new Slot(Inventory.Start)));
    }

    [Fact]
    public void WhatIsGivenFillsOnlyTheOpenSlots()
    {
        var w = World();
        int stack = Content.Items.Get("canister").Stack;
        Assert.Null(w.M.Items.FullFor(0, [("canister", Inventory.Start * stack)]));
        Assert.Equal("items.full", w.M.Items.FullFor(0, [("canister", Inventory.Start * stack + 1)]));
        Grant(w, "bag1");
        Assert.Null(w.M.Items.FullFor(0, [("canister", Inventory.Start * stack + 1)]));
    }

    [Fact]
    public void TheBeltStartsWithOneSlotAndEachUpgradeOpensTheNext()
    {
        var w = World().GiveItems(0, ("battery", 1));
        int bag = w.M.Items.Inventory(0).ToList().FindIndex(s => s?.Item == "battery");
        w.Do(new Move(new Slot(bag), new Target(Belt + 1), 1)).Run();
        Assert.Equal(new[] { "items.noSlot" }, Reasons(w));
        w.Do(new Move(new Slot(bag), new Target(Belt), 1)).Run();
        Assert.Equal("battery", w.M.Items.Inventory(0)[Belt]?.Item);
        Grant(w, "belt1");
        Assert.True(w.M.Items.SlotOpen(0, new Slot(Belt + 1)));
        Assert.False(w.M.Items.SlotOpen(0, new Slot(Belt + 2)));
    }

    [Fact]
    public void CreativeModeOpensEverySlotOfItsPeerAloneAndNoMachines()
    {
        var w = World().Do(new SetCreative(true)).Run();
        Assert.True(w.M.Items.SlotOpen(0, new Slot(Inventory.Slots - 1)));
        Assert.True(w.M.Items.SlotOpen(0, new Slot(Belt + 2)));
        Assert.False(w.M.Items.SlotOpen(1, new Slot(Inventory.Slots - 1)));
        Assert.False(w.M.Items.SlotOpen(1, new Slot(Belt + 2)));
    }

    [Fact]
    public void AnUpgradeIsBoughtWithCreditsAsABlockIs()
    {
        var w = World();
        var node = Tree.Node("bag1")!;
        w.Do(new BuyBlock("bag1")).Run();
        Assert.Equal(new[] { "research.noCredits" }, Reasons(w));
        w.M.Knowledge.Earn(Prices.Of(node));
        w.Do(new BuyBlock("bag1")).Run();
        Assert.Equal(0, w.M.Research.Credits);
        Assert.True(w.M.Research.Done(0, node));
        ResearchTesting.Receive(w);
        Assert.True(w.M.Items.SlotOpen(0, new Slot(Inventory.Start)));
    }

    [Fact]
    public void EveryUpgradeIsALotOfTheMarketAndTheSlotsAddUpToTheMost()
    {
        Assert.All(Upgrades.All, u => Assert.NotNull(Tree.Node(u.Id)));
        Assert.Equal(Inventory.Slots, Inventory.Start + Upgrades.Added(Upgrades.Bag, _ => true));
        Assert.Equal(Inventory.Equipment.Count(e => e == "belt"), Inventory.BeltStart + Upgrades.Added(Upgrades.Belt, _ => true));
    }

    [Fact]
    public void WithinAKindEachUpgradeCostsMoreThanTheLast()
    {
        foreach (var kind in Upgrades.All.GroupBy(u => u.Kind))
        {
            var prices = kind.Select(u => u.Credits).ToList();
            Assert.Equal(prices.Order(), prices);
        }
    }
}
