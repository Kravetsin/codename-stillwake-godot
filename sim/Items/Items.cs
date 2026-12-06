using Stillwake.Content;
using Stillwake.Sim.Chips;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Knowledge;
using Stillwake.Sim.Rooms;

namespace Stillwake.Sim.Items;

/// <summary>Moves up to <c>Count</c> from <c>Src</c> to <c>Dst</c>, within the sender's inventory, between it and a crate, or between crates.</summary>
public sealed record Move(Place Src, Target Dst, int Count) : Command;

/// <summary>
/// Throws up to <c>Count</c> from a slot from spot <c>At</c>, the sender's body as its client reports it, on the grid or off it in open
/// space (space-layers), the way it faces: -1 left, 1 right.
/// </summary>
public sealed record Drop(Place Src, int Count, Spot At, int Facing) : Command;

/// <summary>Picks up as much of floor stack <c>Id</c> as fits into the sender's inventory; the rest stays.</summary>
public sealed record PickUp(int Id) : Command;

/// <summary>Switches the sender's creative mode, from the dev panel: no other peer's rules change.</summary>
public sealed record SetCreative(bool On) : Command;

/// <summary>
/// Puts up to <c>Count</c> of <c>Item</c> into the sender's inventory out of nothing, as much as fits: creative mode
/// only, from the dev panel's item picker. A battery comes full.
/// </summary>
public sealed record Spawn(string Item, int Count) : Command;

/// <summary>
/// The sender's hero runs electric item <c>Item</c>, one it carries (<c>On</c>), or stops what it runs: sent while
/// its client's run differs from the sim's, as <c>Thrust</c> is. A run draws the item's <c>Draw</c> every tick (0055).
/// For a toy (<see cref="Content.Toys"/>) it switches that toy on or off, whatever the hand runs (inventor-toys).
/// </summary>
public sealed record Run(string Item, bool On) : Command;

/// <summary>
/// Sorts the sender's bag, its own slots past the hotbar, or with <c>Crate</c> every slot of that crate (0008):
/// stacks alike merged, then laid from the first slot by group and id. The hotbar and the equipment stay as they are.
/// </summary>
public sealed record Sort(int? Crate = null) : Command;

/// <summary>A peer's inventory and the machines some moves touch, as the moves would leave them.</summary>
/// <param name="Crates">The machines the moves touched, in the order they were first touched.</param>
public sealed record Shown(IReadOnlyList<Stack?> Inventory, IReadOnlyList<(int Crate, IReadOnlyList<Stack?> Slots)> Crates);

/// <summary>What any module may read of the items. Slots are live: a reader never writes them.</summary>
public interface IItemsQueries
{
    IReadOnlyList<Stack?> Inventory(int peer);
    IReadOnlyList<Stack?> Crate(int id);
    bool CanSmelt(int id);
    /// <summary>Whether <paramref name="peer"/> is in creative mode: it pays as if it had the items, and nothing is taken from it.</summary>
    bool Creative(int peer);
    bool SlotOpen(int peer, Place place);
    IReadOnlyList<(string Item, int Count)> Totals(int peer);
    string? ShortOf(int peer, IReadOnlyList<(string Item, int Count)> cost);
    string? FullFor(int peer, IReadOnlyList<(string Item, int Count)> cost);
    /// <summary>What a peer and every crate on its surface hold (craft-from-crates): what a paid craft may take.</summary>
    IReadOnlyList<(string Item, int Count)> StockTotals(int peer);
    string? ShortOfStock(int peer, IReadOnlyList<(string Item, int Count)> cost);
    string? FullForStock(int peer, IReadOnlyList<(string Item, int Count)> cost);
    string? OutputFull(int id, IReadOnlyList<(string Item, int Count)> cost);
    IReadOnlyList<(string Item, int Count)> InputsLack(int id, IReadOnlyList<(string Item, int Count)> cost);
    IReadOnlyList<FloorStack> Floor { get; }
    /// <summary>The items' clock, ticks since the world began: what a floor stack's <c>At</c> counts in.</summary>
    int Ticks { get; }
    string? PickUpProblem(int peer, int id);
    int PickUpAmount(int peer, int id);
    Shown AfterMoves(int peer, IReadOnlyList<Command> moves);
    IReadOnlyList<Stashed> StashPlan(int peer, Stash stash, IReadOnlyList<Command> before);
    bool Equipped(int peer, string item);
    string? WornIn(int peer, string kind);
    (int Charge, int Capacity) BeltCharge(int peer);
    bool CanDrain(int peer, int amount);
    string? Running(int peer);
    /// <summary>The toys <paramref name="peer"/> has on (inventor-toys), in Content order; none for none.</summary>
    IReadOnlyList<string> ToysOn(int peer);
    string? WeaponProblem(int peer, string weapon, bool running);
    int HeldFor(int id, string item);
    int RoomFor(int id, Stack stack);
    string? KeptAt(int id, int slot);
    IReadOnlyList<string> FittedTo(int machine);
    Boost Boost(int machine);
    string? FitProblem(int peer, Place from, int machine);
    /// <summary>The hotbar slot the peer's hero holds in its hand (tool-in-hand).</summary>
    int Wielding(int peer);
    Stack? ToolStack(int peer, string item);
    int Damage(int peer, string tool);
    /// <summary>What a hit of weapon <paramref name="tool"/> by <paramref name="peer"/> takes off a wall, back wall or plant.</summary>
    int BlockDamage(int peer, string tool);
}

/// <summary>How a module that depends on the items may change them.</summary>
public interface IItemsOps
{
    IReadOnlyList<(string Item, int Count)> Take(int peer, IReadOnlyList<(string Item, int Count)> cost);
    void Give(int peer, IReadOnlyList<(string Item, int Count)> cost);
    IReadOnlyList<(string Item, int Count)> TakeStock(int peer, IReadOnlyList<(string Item, int Count)> cost);
    /// <summary>Takes up to <paramref name="count"/> of <paramref name="item"/> that <paramref name="peer"/>'s stock really holds, creative or not; how many it took.</summary>
    int TakeHeld(int peer, string item, int count);
    void GiveStock(int peer, IReadOnlyList<(string Item, int Count)> cost);
    void Smelt(int id, IReadOnlyList<(string Item, int Count)> besides);
    void Consume(int id, int slot);
    /// <summary>
    /// Uses up one smelt of machine <paramref name="id"/>'s first slot and counts its yields obtained, made into a store rather
    /// than its slots (the fermenter's fuel, fuel-liquid); returns them. The caller checks the input holds a smelt.
    /// </summary>
    IReadOnlyList<(string Item, int Count)> SmeltOut(int id);
    void Output(int id, IReadOnlyList<(string Item, int Count)> cost);
    void TakeInputs(int id, IReadOnlyList<(string Item, int Count)> cost);
    /// <summary>
    /// Gives what fits, the rest falling at <paramref name="at"/>, on the grid or floating off it; <paramref name="noted"/> false for a gain
    /// its caller shows itself (<see cref="ItemsModule.Gains"/>).
    /// </summary>
    IReadOnlyList<(string Item, int Count)> GiveOrDrop(int peer, IReadOnlyList<(string Item, int Count)> cost, Spot at, bool noted = true);
    IReadOnlyList<(string Item, int Count)> GiveWhatFits(int peer, IReadOnlyList<(string Item, int Count)> cost);
    void DropAt(int peer, IReadOnlyList<(string Item, int Count)> cost, Spot at);
    void Spray(IReadOnlyList<(string Item, int Count)> loot, Spot at, int away, int most = Content.Floor.SprayMost);
    void Caught(IReadOnlyList<(string Item, int Count)> loot);
    void Charge(int id, int slot, int amount);
    bool Drain(int peer, int amount);
    void StopRunning(int peer);
    /// <summary>Switches off every toy <paramref name="peer"/> has on: crew's, as its hero passes out or leaves (inventor-toys).</summary>
    void StopToys(int peer);
    void LeaveBody(int peer, Spot at);
    void Kit(int peer);
    Stack? TakeFrom(int id, int slot, int count);
    int PutIn(int id, Stack stack);
    void LayDown(Stack stack, Spot at);
    /// <summary>All machine <paramref name="id"/> holds, slots and fitted modules, laid on <paramref name="cell"/> for anyone, as it breaks.</summary>
    void Spill(int id, int cell);
    /// <summary>Notes a gain to <paramref name="peer"/> at <paramref name="at"/> that went into no inventory: a delivered blueprint or upgrade, shown as loot (2026-11-08-mafia-deliveries).</summary>
    void NoteDelivered(int peer, string good, Spot at);
    /// <summary>Floor stack <paramref name="floorId"/> taken whole, all it holds of its own with it, as a salvage drone takes it (salvage-drones); null for one gone.</summary>
    Stack? Lift(int floorId);
    /// <summary>
    /// Floor stack <paramref name="floorId"/> gone with all it holds, picked up by no one: floating loot no hero has seen for long, as Debris
    /// judges it (space-layers). A stack gone already is let be.
    /// </summary>
    void Lose(int floorId);
}

/// <summary>
/// Every stack of items: inventories, what machines hold, the floor, creative mode
/// (packages/sim/src/modules/items). A cost is a list of items with whole amounts, as content writes them.
/// </summary>
public sealed partial class ItemsModule : Module<ItemsState>, IItemsQueries, IItemsOps, ICarries
{
    private readonly IGridQueries _grid;
    private readonly IRoomsQueries _rooms;

    private readonly IKnowledgeQueries _knowledge;
    private readonly IKnowledgeOps _knowledgeOps;
    private readonly IChipsQueries _chips;

    /// <summary>
    /// An inventory's own slots open now, before its equipment: what giving, taking and picking up use (2026-10-30-room-upgrades).
    /// The bag rows and what upgrades add; creative, all.
    /// </summary>
    private int Own(int peer) =>
        OpenOf(Content.Upgrades.Bag, Content.Inventory.Start, Content.Inventory.Slots, Creative(peer), id => _knowledge.Knows(peer, id));

    /// <summary>
    /// The first <paramref name="start"/> slots of a kind and what upgrades <paramref name="known"/> add; with <paramref name="all"/> (a creative peer's) all
    /// <paramref name="most"/>.
    /// </summary>
    private static int OpenOf(string kind, int start, int most, bool all, Func<string, bool> known) =>
        all ? most : Math.Min(most, start + Content.Upgrades.Added(kind, known));

    /// <summary>A machine's input slots, its every slot for one with no outputs.</summary>
    private static int InputsOf(MachineSpec spec) => spec.Inputs ?? spec.Slots ?? 0;

    /// <summary>
    /// Whether <paramref name="place"/>, of a machine or of <paramref name="peer"/>'s inventory, is open: not one waiting on an
    /// upgrade, which holds nothing and is not shown. The trash is open only in creative mode (trash-slot): what it holds
    /// as a peer leaves it waits there, unseen, till it is back.
    /// </summary>
    public bool SlotOpen(int peer, Place place)
    {
        if (place.Crate is not null) return true;
        if (place.Slot < Content.Inventory.Slots) return place.Slot < Own(peer);
        if (place.Slot == Content.Inventory.Trash) return Creative(peer);
        int belt = Array.IndexOf(Belt, place.Slot);
        return belt < 0 || belt < OpenOf(Content.Upgrades.Belt, Content.Inventory.BeltStart, Belt.Length, Creative(peer), id => _knowledge.Knows(peer, id));
    }

    public override string Id => "items";

    public ItemsModule(IGridQueries grid, IRoomsQueries rooms, IKnowledgeQueries knowledge, IKnowledgeOps knowledgeOps, IChipsQueries chips)
    {
        _grid = grid;
        _rooms = rooms;
        _knowledge = knowledge;
        _knowledgeOps = knowledgeOps;
        _chips = chips;
        Handles<Drop>(DropProblem, ApplyDrop);
        Handles<PickUp>(c => PickUpProblem(c.From, c.Id), ApplyPickUp);
        Handles<SetCreative>(_ => null, ApplySetCreative);
        Handles<Spawn>(SpawnProblem, ApplySpawn);
        Handles<Move>(MoveProblem, ApplyMove);
        Handles<Run>(RunProblem, ApplyRun);
        Handles<Wield>(WieldProblem, ApplyWield);
        Handles<Sort>(SortProblem, ApplySort);
        Handles<Stash>(_ => null, ApplyStash);
        Handles<Fit>(c => FitProblem(c.From, c.Module, c.Machine), ApplyFit);
        Handles<Unfit>(UnfitProblem, ApplyUnfit);
        // Before research walks in the same phase: what a hand holds is that player's find (own-knowledge), however it came.
        System(Phase.Derivation, Finds);
        // After derivation: falling reads the rooms, rebuilt by then.
        System(Phase.Simulation, () =>
        {
            State.Ticks += 1;
            Runs();
            FloorRules.Settle(State, _grid, _rooms, Rules.Fall(Content.Floor.Gravity));
        });
    }

    /// <summary>
    /// Each peer finds every item in their inventory, equipment too, in peer and slot order (own-knowledge): a lookup a slot, a write only for a
    /// new one. One pass catches every road in, a crate's or a friend's, as no inventory write is left out. A creative peer, knowing all, finds
    /// nothing: what it spawned is found once it is held out of creative.
    /// </summary>
    private void Finds()
    {
        foreach (var held in State.Inventories)
            if (!Creative(held.Id))
                foreach (var stack in held.Slots)
                    if (stack != null && !_knowledge.HasFound(held.Id, stack.Item)) _knowledgeOps.Find(held.Id, stack.Item);
    }

    /// <summary>
    /// Every run draws its item's <c>Draw</c> from its peer's belt for this tick, in peer order, boosted by the module fitted
    /// into the stack it runs (<see cref="ToolStack"/>, 0098); one whose belt cannot pay the tick, or whose item its hand no
    /// longer holds (tool-in-hand), stops (0055). Then the toys (inventor-toys): one no longer in its peer's own slots goes off, and each
    /// peer's toys pay their summed <c>Draw</c> through one <see cref="Drain"/>, all going off when the belt cannot pay it.
    /// </summary>
    private void Runs()
    {
        var running = State.Running;
        for (int i = 0; i < running.Count;)
        {
            var r = running[i];
            if (ToolStack(r.Peer, r.Item) is { } stack && Drain(r.Peer, DrawOf(stack))) i++;
            else running.RemoveAt(i);
        }
        var toys = State.Toys;
        toys.RemoveAll(t => !Carries(t.Peer, t.Item));
        for (int from = 0; from < toys.Count;)
        {
            int peer = toys[from].Peer, to = from, draw = 0;
            for (; to < toys.Count && toys[to].Peer == peer; to++) draw += Content.Items.Get(toys[to].Item).Draw ?? 0;
            if (Drain(peer, draw)) from = to;
            else toys.RemoveRange(from, to - from);
        }
    }

    /// <summary>Whether <paramref name="peer"/> holds <paramref name="item"/> in its own open slots: the hotbar and the bag rows open to it.</summary>
    private bool Carries(int peer, string item)
    {
        var slots = Inventory(peer);
        int own = Own(peer);
        for (int i = 0; i < own; i++)
            if (slots[i]?.Item == item) return true;
        return false;
    }

    protected override ItemsState Init(Layout layout) => new();

    /// <summary>A new surface keeps who is in creative mode on the one it was opened from: a dev setting of each peer, kept per surface.</summary>
    protected override void Inherit(Module from) => State.Creative = [.. ((ItemsModule)from).State.Creative];

    /// <summary>
    /// What a peer takes from surface to surface (0076): its slots, equipment and belt with their charge, the electric item it runs, its
    /// hand and the toys it has on.
    /// </summary>
    private sealed record Carried(Stack?[]? Slots, string? Running, int Hand, IReadOnlyList<string> Toys);

    /// <summary><paramref name="peer"/>'s inventory, its run and its hand, gone from this surface; null when it has none of them here.</summary>
    public object? Depart(int peer)
    {
        int at = State.Inventories.FindIndex(h => h.Id == peer);
        var slots = at >= 0 ? State.Inventories[at].Slots : null;
        if (at >= 0) State.Inventories.RemoveAt(at);
        string? running = Running(peer);
        int hand = Wielding(peer);
        var toys = ToysOn(peer);
        StopRunning(peer);
        StopToys(peer);
        SetHand(peer, 0);
        return slots == null && running == null && hand == 0 && toys.Count == 0 ? null : new Carried(slots, running, hand, toys);
    }

    /// <summary>Takes what <paramref name="peer"/> carried as it left: the tool it ran runs on here and its toys stay on, its belt paying from this tick.</summary>
    public void Arrive(int peer, object? carried, Spot? at)
    {
        if (carried is not Carried c) return;
        // A seat's inventory is on one surface only: one here already is our bug.
        if (State.Inventories.Exists(h => h.Id == peer) || Running(peer) != null || ToysOn(peer).Count > 0)
            throw new InvalidOperationException($"items: peer {peer} arrives where its inventory is already");
        if (c.Slots != null) Stacks.SetInventory(State, peer, c.Slots);
        SetHand(peer, c.Hand);
        if (c.Running is { } item)
        {
            int index = State.Running.FindIndex(r => r.Peer > peer);
            State.Running.Insert(index < 0 ? State.Running.Count : index, new Runner { Peer = peer, Item = item });
        }
        foreach (string toy in c.Toys) SwitchOn(peer, toy);
    }

    // Queries.

    /// <summary><paramref name="peer"/>'s slots in order, each a stack or null; live and read-only.</summary>
    public IReadOnlyList<Stack?> Inventory(int peer) => Stacks.InventoryOf(State, peer);

    /// <summary>
    /// The item slot <paramref name="slot"/> of machine <paramref name="id"/> remembers, held or burnt down to nothing:
    /// the last put in an input of a fed station or a fire, until a hand takes it all out (0062); null for none.
    /// </summary>
    public string? KeptAt(int id, int slot) => KeptIndex(id, slot) is int at and >= 0 ? State.Kept[at].Item : null;

    /// <summary>What machine <paramref name="id"/> holds, slot by slot: a crate, a furnace; none for a machine holding no items.</summary>
    public IReadOnlyList<Stack?> Crate(int id) => Stacks.CrateOf(State, id, HolderOf(id)?.Slots ?? 0);

    /// <summary>
    /// Whether fed station <paramref name="id"/> has in its input what smelts or grows, as many as one smelt takes
    /// (<c>ItemSpec.SmeltTakes</c>), the most one may make fitting its outputs (<see cref="MostMade"/>).
    /// </summary>
    public bool CanSmelt(int id)
    {
        if (HolderOf(id) is not { Inputs: int inputs } holder) return false;
        var slots = Stacks.CrateOf(State, id, holder.Slots!.Value);
        // Fewer of anything fit wherever more do, so room for the most is room for any draw.
        return Smeltable(slots) is { } spec && Stacks.Fits(slots, inputs, MostOf(spec));
    }

    public bool Creative(int peer) => State.Creative.BinarySearch(peer) >= 0;

    /// <summary>How much of each item <paramref name="peer"/> carries in its own slots, its equipment left out, in the order first found: what it could pay with.</summary>
    public IReadOnlyList<(string Item, int Count)> Totals(int peer)
    {
        var totals = new List<(string Item, int Count)>();
        var slots = Inventory(peer);
        for (int i = 0; i < Own(peer); i++)
        {
            var s = slots[i];
            if (s == null) continue;
            int at = totals.FindIndex(t => t.Item == s.Item);
            if (at < 0) totals.Add((s.Item, s.Count));
            else totals[at] = (s.Item, totals[at].Count + s.Count);
        }
        return totals;
    }

    /// <summary><c>items.notEnough</c> when <paramref name="peer"/> cannot pay <paramref name="cost"/>; never in creative mode.</summary>
    public string? ShortOf(int peer, IReadOnlyList<(string Item, int Count)> cost)
    {
        bool cannot = Stacks.Taken(Inventory(peer), cost, Own(peer)) == null;
        return cannot && !Creative(peer) ? "items.notEnough" : null;
    }

    /// <summary><c>items.full</c> when <paramref name="cost"/> does not fit into <paramref name="peer"/>'s inventory, creative mode or not.</summary>
    public string? FullFor(int peer, IReadOnlyList<(string Item, int Count)> cost) =>
        Stacks.Placed(Inventory(peer), cost, Own(peer)) == null ? "items.full" : null;

    /// <summary>
    /// <c>items.full</c> when <paramref name="cost"/> does not fit into machine <paramref name="id"/>'s
    /// outputs, its slots past its inputs: where what a crafting machine makes goes.
    /// </summary>
    public string? OutputFull(int id, IReadOnlyList<(string Item, int Count)> cost) =>
        Outputs(id, cost) == null ? "items.full" : null;

    /// <summary>
    /// What of <paramref name="cost"/> machine <paramref name="id"/>'s inputs, its first <c>Inputs</c> slots, lack, item
    /// by item in the order the cost names them; none when they hold it all: a queued station's unit fed from them.
    /// </summary>
    public IReadOnlyList<(string Item, int Count)> InputsLack(int id, IReadOnlyList<(string Item, int Count)> cost)
    {
        var slots = Crate(id);
        int inputs = Math.Min(InputsOf(id), slots.Count);
        var lack = new List<(string Item, int Count)>();
        var asked = new List<(string Item, int Count)>();
        foreach (var (item, need) in Stacks.Entries(cost))
        {
            int have = 0;
            for (int i = 0; i < inputs; i++)
                if (slots[i] is { } s && s.Item == item) have += s.Count;
            // An item named twice is wanted twice: what an earlier naming asks for is not there for this one.
            foreach (var (named, n) in asked)
                if (named == item) have -= n;
            asked.Add((item, need));
            if (have < need) lack.Add((item, need - Math.Max(0, have)));
        }
        return lack;
    }

    /// <summary>The stacks on the floor, in id order; live and read-only.</summary>
    public IReadOnlyList<FloorStack> Floor => State.Floor;

    public int Ticks => State.Ticks;

    /// <summary>Why peer <paramref name="peer"/>'s pick-up of stack <paramref name="id"/> would be refused: gone, too soon, or no room for any.</summary>
    public string? PickUpProblem(int peer, int id)
    {
        var stack = State.Floor.Find(s => s.Id == id);
        if (stack == null) return "items.gone";
        if (stack.By == peer && State.Ticks - stack.At < Content.Floor.OwnPickupDelay) return "items.tooSoon";
        return PickUpAmount(peer, stack) == 0 ? "items.full" : null;
    }

    /// <summary>How much of stack <paramref name="id"/> a pick-up by <paramref name="peer"/> would take now; none for no such stack.</summary>
    public int PickUpAmount(int peer, int id) => State.Floor.Find(s => s.Id == id) is { } stack ? PickUpAmount(peer, stack) : 0;

    private int PickUpAmount(int peer, FloorStack stack)
    {
        var (_, left) = Stacks.PlacedSome(Inventory(peer), stack.AsStack(), Own(peer));
        return stack.Count - left;
    }

    /// <summary>
    /// <paramref name="peer"/>'s inventory and the machines <paramref name="moves"/> touch — <see cref="Move"/>s,
    /// <see cref="Drop"/>s, <see cref="Sort"/>s and <see cref="Stash"/>es — as they would be after them, in order, each as the command would apply it and
    /// skipped where it would be refused: what a client shows of its own moves before their tick runs
    /// (0013). Copies; the world is untouched.
    /// </summary>
    public Shown AfterMoves(int peer, IReadOnlyList<Command> moves) => Fold(peer, moves, null);

    /// <summary><see cref="AfterMoves"/>, the parts of its last <see cref="Stash"/> into <paramref name="lastStash"/>.</summary>
    private Shown Fold(int peer, IReadOnlyList<Command> moves, List<Stashed>? lastStash)
    {
        var shown = new List<(int? Crate, IReadOnlyList<Stack?> Slots)>();
        void Show(int? crate, IReadOnlyList<Stack?> slots)
        {
            int at = shown.FindIndex(s => s.Crate == crate);
            if (at < 0) shown.Add((crate, slots));
            else shown[at] = (crate, slots);
        }
        IReadOnlyList<Stack?> SlotsOf(Target side)
        {
            int at = shown.FindIndex(s => s.Crate == side.Crate);
            return at >= 0 ? shown[at].Slots : SideOf(peer, side);
        }
        foreach (var m in moves)
        {
            switch (m)
            {
                case Drop d:
                    if (DropSide(SlotsOf, d.Src, out var slots) == null
                        && Stacks.TakenFrom(slots, d.Src.Slot, d.Count, out var left, out _) == null)
                        Show(d.Src.Crate, left);
                    break;
                case Move mv:
                    if (Into(mv.Dst, out var dst) != null) break;
                    if (MoveSides(SlotsOf, mv.Src, dst, out var from, out var to, out bool same) != null) break;
                    if (Moved(peer, from, to, same, mv.Src, dst, mv.Count, out var after, out var into) != null) break;
                    Show(mv.Src.Crate, after);
                    Show(mv.Dst.Crate, into);
                    break;
                case Sort so:
                    if (SortProblem(so) == null) Show(so.Crate, Sorted(peer, SlotsOf(new Target(Crate: so.Crate)), so.Crate));
                    break;
                case Stash st:
                    var parts = Stashes(peer, st, SlotsOf, (side, slots) => Show(side.Crate, slots));
                    if (lastStash != null)
                    {
                        lastStash.Clear();
                        lastStash.AddRange(parts);
                    }
                    break;
                default:
                    throw new ArgumentException($"items.afterMoves: {m.GetType().Name} is no move");
            }
        }
        int own = shown.FindIndex(s => s.Crate == null);
        return new Shown(
            own >= 0 ? shown[own].Slots : Inventory(peer),
            shown.Where(s => s.Crate != null).Select(s => (s.Crate!.Value, s.Slots)).ToList());
    }

    /// <summary>Whether <paramref name="peer"/> wears <paramref name="item"/> in one of its equipment slots: a jetpack on its back.</summary>
    public bool Equipped(int peer, string item)
    {
        var slots = Inventory(peer);
        for (int i = Content.Inventory.Slots; i < Content.Inventory.Trash; i++)
            if (slots[i]?.Item == item) return true;
        return false;
    }

    /// <summary>
    /// The item <paramref name="peer"/> wears in its first equipment slot of <paramref name="kind"/>, or null: the suit it
    /// wears, whichever suit that is (2026-10-27-suits-are-worn).
    /// </summary>
    public string? WornIn(int peer, string kind)
    {
        int at = Content.Inventory.Equipment.ToList().IndexOf(kind);
        return at < 0 ? null : Inventory(peer)[Content.Inventory.Slots + at]?.Item;
    }

    /// <summary>
    /// What the batteries on <paramref name="peer"/>'s belt hold (<c>Content.Charge.Belt</c>), summed, and what
    /// they would hold full: what an electric tool held runs on, and the energy bar shows.
    /// </summary>
    public (int Charge, int Capacity) BeltCharge(int peer)
    {
        int charge = 0, capacity = 0;
        var slots = Inventory(peer);
        foreach (int slot in Belt)
            if (slots[slot] is { } s && Content.Items.Get(s.Item).Capacity is int full)
                (charge, capacity) = (charge + s.Charge, capacity + full);
        return (charge, capacity);
    }

    /// <summary>The inventory's belt slots, in slot order: the batteries an electric tool drains, left to right.</summary>
    private static readonly int[] Belt =
    [
        .. Enumerable.Range(0, Content.Inventory.Equipment.Count)
            .Where(i => Content.Inventory.Equipment[i] == Content.Charge.Belt)
            .Select(i => Content.Inventory.Slots + i),
    ];

    // Operations.

    /// <summary>
    /// Takes <paramref name="cost"/> from <paramref name="peer"/> and returns what it took: all of it. A creative peer pays as if
    /// it had the items: nothing leaves its slots, and all is returned, so what records a payment records it alike.
    /// Check <see cref="ShortOf"/> first.
    /// </summary>
    public IReadOnlyList<(string Item, int Count)> Take(int peer, IReadOnlyList<(string Item, int Count)> cost)
    {
        if (Stacks.IsNothing(cost)) return [];
        if (Creative(peer)) return [.. cost];
        var left = Stacks.Taken(Inventory(peer), cost, Own(peer))
            ?? throw new InvalidOperationException("items.take: not enough; check ShortOf first");
        Stacks.SetInventory(State, peer, left);
        return [.. cost];
    }

    /// <summary>Gives <paramref name="cost"/> to <paramref name="peer"/>, in creative mode too. The caller checks <see cref="FullFor"/> first.</summary>
    public void Give(int peer, IReadOnlyList<(string Item, int Count)> cost)
    {
        if (Stacks.IsNothing(cost)) return;
        var more = Stacks.Placed(Inventory(peer), cost, Own(peer))
            ?? throw new InvalidOperationException("items.give: no room; check FullFor first");
        Stacks.SetInventory(State, peer, more);
    }

    /// <summary>
    /// Turns one smelt of what fed station <paramref name="id"/> holds in its input, its <c>SmeltTakes</c>, into its yields
    /// and <paramref name="besides"/>, what was drawn (a crop's seeds, byproducts), put into its outputs. The caller checks
    /// <see cref="CanSmelt"/> first, and gives besides no more than <see cref="MostMade"/> allows.
    /// </summary>
    public void Smelt(int id, IReadOnlyList<(string Item, int Count)> besides)
    {
        int inputs = HolderOf(id)?.Inputs ?? 0;
        var slots = Crate(id);
        var outputs = Smelted(slots, inputs, besides);
        if (outputs == null || Stacks.TakenFrom(slots, 0, Content.Items.Get(slots[0]!.Item).SmeltTakes, out var left, out _) != null)
            throw new InvalidOperationException("items.smelt: nothing to smelt; check CanSmelt");
        Obtained(Content.Items.Get(slots[0]!.Item).Yields!);
        Obtained(besides);
        SetMachine(id, [.. left.Take(inputs), .. outputs]);
    }

    public IReadOnlyList<(string Item, int Count)> SmeltOut(int id)
    {
        var slots = Crate(id);
        if (slots.Count == 0 || slots[0] is not { } input || Content.Items.Get(input.Item) is not { Yields: { } yields } spec
            || Stacks.TakenFrom(slots, 0, spec.SmeltTakes, out var left, out _) != null)
            throw new InvalidOperationException("items.smeltOut: nothing to smelt");
        Obtained(yields);
        SetMachine(id, left);
        return yields;
    }

    /// <summary>Uses up one of what slot <paramref name="slot"/> of machine <paramref name="id"/> holds: fuel burnt. The caller checks it holds one.</summary>
    public void Consume(int id, int slot)
    {
        if (Stacks.TakenFrom(Crate(id), slot, 1, out var left, out _) != null)
            throw new InvalidOperationException("items.consume: nothing there");
        SetMachine(id, left);
    }

    /// <summary>Puts <paramref name="cost"/> into machine <paramref name="id"/>'s outputs: what it made. The caller checks <see cref="OutputFull"/> first.</summary>
    public void Output(int id, IReadOnlyList<(string Item, int Count)> cost)
    {
        if (Stacks.IsNothing(cost)) return;
        var slots = Outputs(id, cost) ?? throw new InvalidOperationException("items.output: no room; check OutputFull first");
        Obtained(cost);
        SetMachine(id, slots);
    }

    /// <summary>
    /// Takes <paramref name="cost"/> from machine <paramref name="id"/>'s inputs, each item from its first slot first: a
    /// unit fed from them begun. In creative mode too, as a smelt takes its item. The caller checks <see cref="InputsLack"/> first.
    /// </summary>
    public void TakeInputs(int id, IReadOnlyList<(string Item, int Count)> cost)
    {
        if (Stacks.IsNothing(cost)) return;
        var left = Stacks.Taken(Crate(id), cost, InputsOf(id), firstFirst: true)
            ?? throw new InvalidOperationException("items.takeInputs: not there; check InputsLack first");
        SetMachine(id, left);
    }

    /// <summary>
    /// Gives <paramref name="peer"/> as much of <paramref name="cost"/> as fits; the rest falls at <paramref name="at"/>, as if
    /// <paramref name="peer"/> dropped it there, floating off the grid in open space. Returns what went into the inventory, by item in
    /// the order the cost first names it.
    /// </summary>
    public IReadOnlyList<(string Item, int Count)> GiveOrDrop(int peer, IReadOnlyList<(string Item, int Count)> cost, Spot at, bool noted = true)
    {
        if (Stacks.IsNothing(cost)) return [];
        Obtained(cost);
        var (slots, left) = Stacks.PlacedSome(Inventory(peer), cost, Own(peer));
        Stacks.SetInventory(State, peer, slots);
        var given = Given(cost, left);
        DropAt(peer, left, at);
        if (noted) Note(peer, given, at);
        return given;
    }

    /// <summary>
    /// Gives <paramref name="peer"/> as much of <paramref name="cost"/> as fits, counting only that as obtained, and returns the
    /// rest: what a debris net keeps of an entry a hero collects (docs/decisions/2026-11-03-debris-net.md).
    /// </summary>
    public IReadOnlyList<(string Item, int Count)> GiveWhatFits(int peer, IReadOnlyList<(string Item, int Count)> cost)
    {
        if (Stacks.IsNothing(cost)) return [];
        var (slots, left) = Stacks.PlacedSome(Inventory(peer), cost, Own(peer));
        Stacks.SetInventory(State, peer, slots);
        Obtained(Given(cost, left));
        return left;
    }

    /// <summary>What of <paramref name="cost"/> went in, <paramref name="left"/> left over: by item, in the order the cost first names it.</summary>
    private static List<(string Item, int Count)> Given(IReadOnlyList<(string Item, int Count)> cost, IReadOnlyList<(string Item, int Count)> left)
    {
        var given = new List<(string Item, int Count)>();
        foreach (var (item, _) in cost)
        {
            if (given.Exists(g => g.Item == item)) continue;
            int count = cost.Where(c => c.Item == item).Sum(c => c.Count) - left.Where(l => l.Item == item).Sum(l => l.Count);
            if (count > 0) given.Add((item, count));
        }
        return given;
    }

    /// <summary>What the crew obtains is counted where a stack is born: here, never when one only moves or a payment comes back.</summary>
    private void Obtained(IReadOnlyList<(string Item, int Count)> cost)
    {
        foreach (var (item, count) in Stacks.Entries(cost)) _knowledgeOps.Obtain(item, count);
    }

    /// <summary>Counts <paramref name="loot"/> obtained, born held outside any stack: a salvage drone's catch, carried until it reaches a crate.</summary>
    public void Caught(IReadOnlyList<(string Item, int Count)> loot) => Obtained(loot);

    /// <summary>
    /// Lets <paramref name="cost"/> fall on spot <paramref name="at"/>, on the grid or off it, as if peer <paramref name="peer"/> dropped it
    /// there, still; <see cref="FloorStack.Nobody"/> for a stack anyone may take at once.
    /// </summary>
    public void DropAt(int peer, IReadOnlyList<(string Item, int Count)> cost, Spot at)
    {
        if (peer == FloorStack.Nobody) Obtained(cost);
        foreach (var (item, count) in Stacks.Entries(cost))
            if (count > 0) FloorRules.LayDown(State, new Stack(item, count), at, 0, _grid, peer);
    }

    /// <summary>
    /// Throws <paramref name="loot"/> out of spot <paramref name="at"/> for anyone to take (2026-10-29-kill-feel): in pieces
    /// (<see cref="SprayRules.Pieces"/>), each flying to the side <paramref name="away"/> points, or a drawn side for 0, at a drawn
    /// speed and lift; afloat a share of them, up or down. Drawn from the world's Rng, so every peer throws the same. At most
    /// <paramref name="most"/> pieces, every item at least one.
    /// </summary>
    public void Spray(IReadOnlyList<(string Item, int Count)> loot, Spot at, int away, int most = Content.Floor.SprayMost)
    {
        Obtained(loot);
        bool afloat = _rooms.Afloat(at);
        foreach (var (item, count) in SprayRules.Pieces(Stacks.Entries(loot), most))
        {
            int side = away != 0 ? Math.Sign(away) : Random.Below(2) == 0 ? -1 : 1;
            int vx = side * (Content.Floor.SprayLeast + (int)Random.Below(Content.Floor.SprayFastest - Content.Floor.SprayLeast + 1));
            int vy = -(Content.Floor.SprayLiftLeast + (int)Random.Below(Content.Floor.SprayLiftMost - Content.Floor.SprayLiftLeast + 1));
            if (afloat)
            {
                if (Random.Below(2) == 0) vy = -vy;
                (vx, vy) = (vx * Content.Floor.SpraySpaceShare / 1000, vy * Content.Floor.SpraySpaceShare / 1000);
            }
            FloorRules.LayDown(State, new Stack(item, count), at, vx, _grid, FloorStack.Nobody, vy: vy);
        }
    }

    /// <summary>
    /// Adds up to <paramref name="amount"/> of charge, stored scaled, to what slot <paramref name="slot"/> of machine
    /// <paramref name="id"/> holds, never past its <c>Capacity</c>: a charging station's tick, a drone bay's share for one
    /// drone. The caller checks it holds an item that has one.
    /// </summary>
    public void Charge(int id, int slot, int amount)
    {
        if (amount < 0) throw new ArgumentException($"items.charge: {amount} is no charge");
        var slots = Crate(id);
        if (slot < 0 || slot >= slots.Count || slots[slot] is not { } s || Content.Items.Get(s.Item).Capacity is not int full)
            throw new InvalidOperationException("items.charge: nothing there holds charge");
        var charged = slots.ToArray();
        charged[slot] = s with { Charge = Math.Min(full, s.Charge + amount) };
        SetMachine(id, charged);
    }

    /// <summary>
    /// Takes <paramref name="amount"/> thousandths of a power-tick (stored charge, <c>Content.Charge.Scale</c>) from the first battery
    /// on <paramref name="peer"/>'s belt, in slot order, that holds at least that much, and whether one did: a running electric tool's
    /// <c>Draw</c> for a tick (0055), its toys'. One battery pays it whole, so the belt drains left to right. Nothing is taken from
    /// a creative peer.
    /// </summary>
    public bool Drain(int peer, int amount)
    {
        // A dark battery organ pays nothing, as flat batteries (chip-board), creative or not.
        if (!_chips.On(peer, Organ.Battery)) return false;
        if (Payer(peer, amount) is not int slot) return Creative(peer);
        if (Creative(peer)) return true;
        var drained = Inventory(peer).ToArray();
        drained[slot] = drained[slot]! with { Charge = drained[slot]!.Charge - amount };
        Stacks.SetInventory(State, peer, drained);
        return true;
    }

    /// <summary>Whether <see cref="Drain"/> would take <paramref name="amount"/> thousandths of a power-tick from <paramref name="peer"/>'s belt now: always for a creative peer.</summary>
    public bool CanDrain(int peer, int amount) => _chips.On(peer, Organ.Battery) && (Creative(peer) || Payer(peer, amount) != null);

    /// <summary>The electric item <paramref name="peer"/>'s hero runs, drawing from its belt every tick (0055); none while it runs none.</summary>
    public string? Running(int peer) => State.Running.Find(r => r.Peer == peer)?.Item;

    public IReadOnlyList<string> ToysOn(int peer)
    {
        var on = new List<string>();
        foreach (var t in State.Toys)
            if (t.Peer == peer) on.Add(t.Item);
        return on;
    }

    /// <summary>
    /// Why <paramref name="peer"/>'s hit with <paramref name="weapon"/> would be refused, the same for whatever it hits (0054):
    /// <c>items.flat</c> for an electric weapon no battery on its belt can pay a tick of, boosted by its module as it runs
    /// (never in creative mode), and with
    /// <paramref name="running"/>, as a hit applies, <c>items.notRunning</c> for one its hero does not run (0055). The client asks
    /// without: it sends its <c>Run</c> before the hit, in the same frame.
    /// </summary>
    public string? WeaponProblem(int peer, string weapon, bool running)
    {
        if (Content.Items.Get(weapon).Draw is not int draw) return null;
        if (!CanDrain(peer, ToolStack(peer, weapon) is { } stack ? DrawOf(stack) : draw)) return "items.flat";
        return running && Running(peer) != weapon ? "items.notRunning" : null;
    }

    /// <summary>Stops whatever <paramref name="peer"/>'s hero runs: crew's, as the hero passes out or leaves. Nothing while it runs nothing.</summary>
    public void StopRunning(int peer) => State.Running.RemoveAll(r => r.Peer == peer);

    public void StopToys(int peer) => State.Toys.RemoveAll(t => t.Peer == peer);

    /// <summary><paramref name="peer"/>'s <paramref name="toy"/> on, in its place: peer order, then Content order; nothing for one on already.</summary>
    private void SwitchOn(int peer, string toy)
    {
        int rank = Content.Toys.IndexOf(toy), at = 0;
        for (; at < State.Toys.Count; at++)
        {
            var t = State.Toys[at];
            if (t.Peer == peer && t.Item == toy) return;
            if (t.Peer > peer || t.Peer == peer && Content.Toys.IndexOf(t.Item) > rank) break;
        }
        State.Toys.Insert(at, new Runner { Peer = peer, Item = toy });
    }

    /// <summary>
    /// What a hero comes aboard with (0107), given the first time <paramref name="peer"/> has a hero: <see cref="Content.Inventory.Kit"/>
    /// in its first slots. Nothing for a peer that has an inventory already, emptied or not.
    /// </summary>
    public void Kit(int peer)
    {
        if (State.Inventories.Exists(h => h.Id == peer)) return;
        Give(peer, Content.Inventory.Kit);
    }

    /// <summary>
    /// <paramref name="peer"/>'s hero died at <paramref name="at"/> (0061): every stack in its own slots that is
    /// not <c>Gear</c> falls there, still, in slot order, for anyone to pick up at once, each a part of one
    /// <see cref="Body"/> named by the peer and this tick. Gear and what is worn stay. Nothing for a creative peer,
    /// from whom nothing is ever taken; nothing to leave leaves no body. Off the grid in open space it floats there.
    /// </summary>
    public void LeaveBody(int peer, Spot at)
    {
        if (Creative(peer)) return;
        var slots = Inventory(peer).ToArray();
        var left = new List<Stack>();
        for (int i = 0; i < Own(peer); i++)
            if (slots[i] is { } s && !Content.Items.Get(s.Item).Gear)
            {
                left.Add(s);
                slots[i] = null;
            }
        if (left.Count == 0) return;
        Stacks.SetInventory(State, peer, slots);
        var body = new Body(peer, State.Ticks);
        foreach (var s in left) FloorRules.LayDown(State, s, at, 0, _grid, FloorStack.Nobody, body);
    }

    /// <summary>The first belt slot of <paramref name="peer"/>'s, in slot order, whose battery holds at least <paramref name="amount"/> thousandths of a power-tick; none for none.</summary>
    private int? Payer(int peer, int amount)
    {
        if (amount < 0) throw new ArgumentException($"items.drain: {amount} is no charge");
        var slots = Inventory(peer);
        foreach (int slot in Belt)
            if (slots[slot] is { } s && Content.Items.Get(s.Item).Capacity != null && s.Charge >= amount) return slot;
        return null;
    }

    // Commands.

    /// <summary>
    /// <c>items.notElectric</c> for an item with no <c>Draw</c>; turning on, <c>items.notHeld</c> when the sender's
    /// hand holds none (tool-in-hand), and <c>items.flat</c> when its belt cannot pay a tick of the draw, its module's boost in it (never in
    /// creative mode). A toy turning on (inventor-toys): <c>items.notCarried</c> when the sender's own open slots hold none, and
    /// <c>items.flat</c> when its belt cannot pay one tick of the tool it runs, every toy it has on and this one, all from one battery.
    /// </summary>
    private string? RunProblem(Run c)
    {
        if (Content.Items.Get(c.Item).Draw is not int draw) return "items.notElectric";
        if (!c.On) return null;
        if (Content.Toys.Is(c.Item))
        {
            if (!Carries(c.From, c.Item)) return "items.notCarried";
            int all = (Running(c.From) is { } tool && ToolStack(c.From, tool) is { } held ? DrawOf(held) : 0) + draw;
            foreach (string on in ToysOn(c.From))
                if (on != c.Item) all += Content.Items.Get(on).Draw ?? 0;
            return CanDrain(c.From, all) ? null : "items.flat";
        }
        if (ToolStack(c.From, c.Item) is not { } stack) return "items.notHeld";
        return CanDrain(c.From, DrawOf(stack)) ? null : "items.flat";
    }

    /// <summary>A hero runs one thing: on replaces what it ran, off stops whatever it runs. A toy switches alone, the run untouched.</summary>
    private void ApplyRun(Run c)
    {
        if (Content.Toys.Is(c.Item))
        {
            if (c.On) SwitchOn(c.From, c.Item);
            else State.Toys.RemoveAll(t => t.Peer == c.From && t.Item == c.Item);
            return;
        }
        StopRunning(c.From);
        if (!c.On) return;
        int at = State.Running.FindIndex(r => r.Peer > c.From);
        State.Running.Insert(at < 0 ? State.Running.Count : at, new Runner { Peer = c.From, Item = c.Item });
    }

    /// <summary>
    /// <c>items.noCrate</c> for a crate that names no machine holding items, <c>items.notCrate</c> for one holding
    /// them that is not a crate: a machine's slots have their places. Reach is the client's, as for a move.
    /// </summary>
    private string? SortProblem(Sort c)
    {
        if (c.Crate is not int id) return null;
        if (!IsCrate(id)) return "items.noCrate";
        return Content.Machines.Is(_grid.MachineById(id)!.Kind, Content.MachineTrait.Container) ? null : "items.notCrate";
    }

    private void ApplySort(Sort c) => SetSide(c.From, new Target(Crate: c.Crate), Sorted(c.From, SideOf(c.From, new Target(Crate: c.Crate)), c.Crate));

    /// <summary><paramref name="slots"/> sorted as <see cref="Sort"/> sorts them: a crate's all, an inventory's own past the hotbar.</summary>
    private Stack?[] Sorted(int peer, IReadOnlyList<Stack?> slots, int? crate) =>
        crate == null ? Stacks.Sorted(slots, Content.Inventory.Hotbar, Own(peer)) : Stacks.Sorted(slots, 0, slots.Count);

    private string? DropProblem(Drop c)
    {
        var problem = DropSide(side => SideOf(c.From, side), c.Src, out var slots)
            ?? Stacks.TakenFrom(slots, c.Src.Slot, c.Count, out _, out _);
        if (problem != null) return problem;
        // Off the grid only where space is open (the ship's), and never past the reach (space-layers).
        return _grid.CellOf(c.At) == null && (_grid.Solid(c.At) || c.At.Reached(_grid.Width, _grid.Height) != c.At) ? "items.noCell" : null;
    }

    private void ApplyDrop(Drop c)
    {
        if (Stacks.TakenFrom(SideOf(c.From, c.Src), c.Src.Slot, c.Count, out var left, out var taken) != null)
            throw new InvalidOperationException("items.drop: refused in apply");
        SetSide(c.From, c.Src, left);
        ForgetEmptied(c.Src);
        FloorRules.LayDown(State, taken, c.At, Math.Sign(c.Facing) * Content.Floor.ThrowSpeed, _grid, c.From);
    }

    /// <summary>Puts the sender into creative mode or out of it, the list kept ascending.</summary>
    private void ApplySetCreative(SetCreative c)
    {
        int at = State.Creative.BinarySearch(c.From);
        if (c.On && at < 0) State.Creative.Insert(~at, c.From);
        else if (!c.On && at >= 0) State.Creative.RemoveAt(at);
    }

    private string? SpawnProblem(Spawn c)
    {
        if (!Creative(c.From)) return "items.notCreative";
        return Stacks.PlacedSome(Inventory(c.From), Spawned(c), Own(c.From)).Left == c.Count ? "items.full" : null;
    }

    private void ApplySpawn(Spawn c) =>
        Stacks.SetInventory(State, c.From, Stacks.PlacedSome(Inventory(c.From), Spawned(c), Own(c.From)).Slots);

    /// <summary>What a spawn makes, as one stack however many slots it takes; a count below 1 is a caller's bug.</summary>
    private static Stack Spawned(Spawn c)
    {
        if (c.Count < 1) throw new InvalidOperationException("items.spawn: a count below 1");
        return new Stack(c.Item, c.Count, Charge: Content.Items.Get(c.Item).Capacity ?? 0);
    }

    public Stack? Lift(int floorId)
    {
        int at = State.Floor.FindIndex(s => s.Id == floorId);
        if (at < 0) return null;
        var stack = State.Floor[at];
        State.Floor.RemoveAt(at);
        return stack.AsStack();
    }

    public void Lose(int floorId)
    {
        int at = State.Floor.FindIndex(s => s.Id == floorId);
        if (at >= 0) State.Floor.RemoveAt(at);
    }

    private void ApplyPickUp(PickUp c)
    {
        var stack = State.Floor.Find(s => s.Id == c.Id)
            ?? throw new InvalidOperationException("items.pickUp: applied to a stack that is gone");
        var (slots, left) = Stacks.PlacedSome(Inventory(c.From), stack.AsStack(), Own(c.From));
        Stacks.SetInventory(State, c.From, slots);
        stack.Count = left;
        if (stack.Count == 0) State.Floor.Remove(stack);
    }

    private string? MoveProblem(Move c) =>
        Into(c.Dst, out var dst)
        ?? MoveSides(side => SideOf(c.From, side), c.Src, dst, out var from, out var to, out bool same)
        ?? Moved(c.From, from, to, same, c.Src, dst, c.Count, out _, out _);

    private void ApplyMove(Move c)
    {
        if (MoveProblem(c) != null) throw new InvalidOperationException("items.move: refused in apply");
        Into(c.Dst, out var dst);
        MoveSides(side => SideOf(c.From, side), c.Src, dst, out var from, out var to, out bool same);
        Moved(c.From, from, to, same, c.Src, dst, c.Count, out var after, out var into);
        SetSide(c.From, c.Src, after);
        SetSide(c.From, dst, into);
        ForgetEmptied(c.Src);
    }

    // Helpers.

    /// <summary>
    /// Writes machine <paramref name="id"/>'s slots, every write of a machine's: each input slot that remembers (a fed
    /// station's, a fire's, <see cref="Remembers"/>) remembers what it holds now, or, emptied, what it held, so a slot
    /// burnt or smelted down to nothing still remembers its item (0062). Only a hand taking it out forgets.
    /// </summary>
    private void SetMachine(int id, Stack?[] slots)
    {
        if (Remembers(id) is int inputs)
        {
            var was = Crate(id);
            for (int slot = 0; slot < inputs && slot < slots.Length; slot++)
                if ((slots[slot] ?? was[slot])?.Item is { } item) Remember(id, slot, item);
        }
        Stacks.SetCrate(State, id, slots);
    }

    /// <summary>How many of machine <paramref name="id"/>'s first slots remember their item: a fed station's or a fire's inputs, its fuel slot too; null for any other.</summary>
    private int? Remembers(int id)
    {
        if (_grid.MachineById(id) is not { } m || !Machines.TryGet(m.Kind, out var spec) || spec.Slots is not int all) return null;
        bool fed = Content.Stations.TryGet(m.Kind, out var station) && station.Fed;
        return fed || spec.FuelSlot != null ? spec.Inputs ?? all : null;
    }

    private void Remember(int id, int slot, string item)
    {
        int at = KeptIndex(id, slot);
        if (at >= 0)
        {
            if (State.Kept[at].Item != item) State.Kept[at] = new Kept(id, slot, item);
        }
        else State.Kept.Insert(~at, new Kept(id, slot, item));
    }

    /// <summary>A slot a hand has just taken everything out of forgets its item: <c>Move</c> and <c>Drop</c> from it.</summary>
    private void ForgetEmptied(Place src)
    {
        if (src.Crate is not int id || Crate(id) is var slots && src.Slot < slots.Count && slots[src.Slot] != null) return;
        int at = KeptIndex(id, src.Slot);
        if (at >= 0) State.Kept.RemoveAt(at);
    }

    /// <summary>Where machine <paramref name="id"/>'s slot <paramref name="slot"/> is in <c>Kept</c>, or the complement of where it would go.</summary>
    private int KeptIndex(int id, int slot)
    {
        int lo = 0, hi = State.Kept.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var k = State.Kept[mid];
            int order = k.Machine != id ? k.Machine.CompareTo(id) : k.Slot.CompareTo(slot);
            if (order == 0) return mid;
            if (order < 0) lo = mid + 1;
            else hi = mid - 1;
        }
        return ~lo;
    }

    /// <summary>What machine <paramref name="id"/> is, when it holds items: a crate, a furnace.</summary>
    private MachineSpec? HolderOf(int id)
    {
        var machine = _grid.MachineById(id);
        return machine != null && Machines.TryGet(machine.Kind, out var spec) && spec.Slots != null ? spec : null;
    }

    private bool IsCrate(int id) => HolderOf(id) != null;

    /// <summary>How many of machine <paramref name="id"/>'s first slots take items in: all of a crate's, none of a machine holding none.</summary>
    private int InputsOf(int id) => HolderOf(id) is { } spec ? InputsOf(spec) : 0;

    /// <summary>Machine <paramref name="id"/>'s slots with <paramref name="cost"/> placed in its outputs, or null when it does not fit or holds no items.</summary>
    private Stack?[]? Outputs(int id, IReadOnlyList<(string Item, int Count)> cost)
    {
        if (HolderOf(id) is not { } spec) return null;
        int inputs = InputsOf(spec);
        var slots = Crate(id);
        return Stacks.Placed(slots.Skip(inputs).ToList(), cost) is { } placed ? [.. slots.Take(inputs), .. placed] : null;
    }

    /// <summary>The slots of one side of a move: machine <c>Crate</c>, or <paramref name="peer"/>'s inventory when there is none.</summary>
    private IReadOnlyList<Stack?> SideOf(int peer, Target side) => side.Crate is int id ? Crate(id) : Inventory(peer);

    private IReadOnlyList<Stack?> SideOf(int peer, Place side) => SideOf(peer, (Target)side);

    /// <summary>Writes one side of a move back.</summary>
    private void SetSide(int peer, Target side, Stack?[] slots)
    {
        if (side.Crate is int id) SetMachine(id, slots);
        else Stacks.SetInventory(State, peer, slots);
    }

    /// <summary>
    /// Where a move puts what it moves: into a machine with inputs, its first slot when none is named,
    /// and never past its inputs. A refusal key for a slot only taken from.
    /// </summary>
    private string? Into(Target dst, out Target into)
    {
        into = dst;
        if (dst.Crate is not int id || HolderOf(id)?.Inputs is not int inputs) return null;
        // A machine that only gives out (the lifepod) takes nothing in, whichever slot is named.
        if (inputs == 0) return "items.takeOnly";
        if (dst.Slot is not int slot) { into = dst with { Slot = 0 }; return null; }
        return slot >= inputs ? "items.takeOnly" : null;
    }

    /// <summary>The slots a drop takes from, or why it is refused before its stack is looked at.</summary>
    private string? DropSide(Func<Target, IReadOnlyList<Stack?>> slotsOf, Place src, out IReadOnlyList<Stack?> slots)
    {
        slots = [];
        if (src.Crate is int id && !IsCrate(id)) return "items.noCrate";
        slots = slotsOf(src);
        return src.Slot >= 0 && src.Slot < slots.Count ? null : "items.noSlot";
    }

    /// <summary>
    /// Why a move is refused before any stack is looked at, or its two sides, each read by
    /// <paramref name="slotsOf"/>: the world's for a command, a fold's own copies for <see cref="AfterMoves"/>.
    /// </summary>
    private string? MoveSides(
        Func<Target, IReadOnlyList<Stack?>> slotsOf, Place src, Target dst,
        out IReadOnlyList<Stack?> from, out IReadOnlyList<Stack?> to, out bool same)
    {
        from = to = [];
        same = false;
        if (src.Crate is int a && !IsCrate(a)) return "items.noCrate";
        if (dst.Crate is int b && !IsCrate(b)) return "items.noCrate";
        from = slotsOf(src);
        to = slotsOf(dst);
        static bool InRange(int slot, IReadOnlyList<Stack?> slots) => slot >= 0 && slot < slots.Count;
        if (!InRange(src.Slot, from) || (dst.Slot is int d && !InRange(d, to))) return "items.noSlot";
        same = src.Crate == dst.Crate;
        // A side as a whole means the other side: within one side a move names its slot.
        if (same && (dst.Slot == null || dst.Slot == src.Slot)) return "items.noSlot";
        return null;
    }

    /// <summary>
    /// A move as <see cref="Stacks.Moved"/> makes it, onto an inventory as a whole into its own slots only, onto a machine as a whole into its open ones,
    /// or why it is refused: also when it leaves an equipment slot of an inventory side holding what is not
    /// worn there (<c>items.notEquipment</c>), or a machine side holding what it does not take: a charging
    /// station anything without a charge to fill (<c>items.notBattery</c>), an arc bench's tool slot anything but a tool a module
    /// fits (<c>items.notTool</c>, 0099), a machine with <c>Takes</c> anything else (<c>items.notTaken</c>), put in or swapped in.
    /// </summary>
    private string? Moved(int peer,
        IReadOnlyList<Stack?> from, IReadOnlyList<Stack?> to, bool same, Place src, Target dst, int count,
        out Stack?[] after, out Stack?[] into)
    {
        (after, into) = ([], []);
        if (dst.Slot is int slot && !SlotOpen(peer, new Place(slot, dst.Crate))) return "items.noSlot";
        var moved = dst is { Crate: null, Slot: int trash } && trash == Content.Inventory.Trash
            ? Stacks.Trashed(from, to, same, src, count, out after, out into)
            : Stacks.Moved(from, to, same, src, dst, count, out after, out into, dst.Crate is int c ? InputsOf(c) : Own(peer));
        return moved
            ?? (src.Crate is int a ? Stacks.Unfit(HolderOf(a)!, after) : Stacks.Misfit(after))
            ?? (dst.Crate is int b ? Stacks.Unfit(HolderOf(b)!, into) : Stacks.Misfit(into));
    }

    /// <summary>
    /// A fed station's outputs after one smelt of its input: its yields and <paramref name="besides"/> placed; null when
    /// its input holds nothing worked, fewer than one smelt takes, or they do not fit.
    /// </summary>
    private static Stack?[]? Smelted(IReadOnlyList<Stack?> slots, int inputs, IReadOnlyList<(string Item, int Count)> besides) =>
        Smeltable(slots) is { } spec ? Stacks.Placed(slots.Skip(inputs).ToList(), [.. spec.Yields!, .. besides]) : null;

    /// <summary>The spec of what a fed station's input holds, when it is worked and as many as one smelt takes; null otherwise.</summary>
    private static ItemSpec? Smeltable(IReadOnlyList<Stack?> slots) =>
        slots.Count > 0 && slots[0] is { } input && Content.Items.Get(input.Item) is { Yields: not null } spec && input.Count >= spec.SmeltTakes
            ? spec
            : null;

    /// <summary>Derived: <see cref="MostMade"/> of each item a station was asked about, by its id: made once, so the check allocates nothing.</summary>
    private readonly Dictionary<string, IReadOnlyList<(string Item, int Count)>> _most = new(StringComparer.Ordinal);

    private IReadOnlyList<(string Item, int Count)> MostOf(ItemSpec spec)
    {
        if (!_most.TryGetValue(spec.Id, out var made)) _most[spec.Id] = made = MostMade(spec);
        return made;
    }

    /// <summary>
    /// The most one smelt of <paramref name="spec"/> makes: its yields and every byproduct at its <c>Max</c>, a glowberry's two
    /// spores both. What a fed station's outputs must have room for before it works.
    /// </summary>
    public static IReadOnlyList<(string Item, int Count)> MostMade(ItemSpec spec)
    {
        var made = new List<(string Item, int Count)>(spec.Yields ?? []);
        foreach (var by in spec.Byproducts ?? [])
            if (by.Max > 0) made.Add((by.Item, by.Max));
        return made;
    }
}
