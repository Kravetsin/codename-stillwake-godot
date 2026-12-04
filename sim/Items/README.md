# Items

## Files

| File | Purpose |
| --- | --- |
| `Deliveries.cs` | Where deliveries go (`Receiving`) |
| `Floor.cs` | Stacks on the floor |
| `Fuzz.cs` | Commands for the desync suite |
| `Gains.cs` | `Gain`, the journal |
| `Hand.cs` | `Wield`, the hand |
| `Items.cs` | The module |
| `Modules.cs` | Fits a module into a machine (0086) |
| `Stacks.cs` | Slot rules: give, take, move |
| `Stash.cs` | The bag into crates in reach |
| `State.cs` | The saved slice |
| `Spray.cs` | A kill's loot dealt into pieces |
| `Stock.cs` | A peer's own slots, then every crate |
| `ToolStats.cs` | What a tool works with (0098) |

Every stack of items (0008).

- **Depends on:** `Grid` (machines, floors), `Rooms` (space, open cells), `Knowledge` (`Obtain`, `Knows`, `Find`).
- **State** (saved, sorted lists; derived only `Gains`): `Inventories` by peer, once changed; `Crates` holding something,
  by id; `Creative` peers; `Floor` (`FloorStack`, id order), `NextFloorId`; `Ticks`; `Kept` (0062); `Running`, a `Runner` a
  peer (0055); `Toys` on (inventor-toys), `Fitted` by machine, module (0086) and `Hands` (tool-in-hand), saved only when set.
- **Start:** all empty; `Kit` gives `Inventory.Kit` (0107) to a peer's first hero.

## Rules

- **Slots:** an inventory is `Inventory.Slots`, then one equipment slot per `Inventory.Equipment` kind (0047), then the
  trash (trash-slot); `SlotOpen` says which are open. A `Stack`: `Item`, `Count`, `Charge`, `Module`. The first row is the hotbar.
- **Own slots:** `Inventory.Start` and the bag upgrades its peer `Knows`; creative, all.
  A shut slot keeps its stack, unseen by give, take, sort, stash.
- **Finds** (own-knowledge): before research, each non-creative peer's slots `Find` an item first held, in order.
- **Per-item values** (0053, 0098): `Charge` (thousandths of a power-tick) and `Module` (a module on a
  tool among its `Hosts`) live on a stack of one and go with it. Stacks merge only
  when `Alike` (item, charge, module); a whole stack onto one not alike swaps. Stacks made from a cost hold none. Saved if set.
- **Tools work in hand** (tool-in-hand): `ToolStack(peer, item)` is the hand's (`Wielding`) stack of that item, else none.
  `ToolStats.Of(stack)` folds the modules' trades (`Boost.Plus`, 0100): damage a gain rounded
  down, draw a cost rounded up, pace the weapon's. `Damage(peer, tool)`: that stack's, else the weapon's.
- **Equipment** holds only an item whose `Equip` is its kind: `items.notEquipment` (0047). Worn items
  are never taken nor counted (`Totals`). `WornIn(peer, kind)`: what is worn.
- **Obtained** (the-board): `Output`, `Smelt`, `GiveOrDrop`, `Spray`, `Caught`, `DropAt` for `Nobody` count, `GiveWhatFits`
  what it gave; the rest moves or refunds.
- **Gains** (head-tally): `GiveOrDrop` notes at its cell in unsaved `Gains`, a grab not; `NoteDelivered` a good.
- **Give and take** all of a cost or none (0008): giving fills stacks of the item in slot order, then empty
  own slots; taking empties own slots from the last, the hotbar last. `Spawn` (creative) gives what
  fits, batteries full. `TakeStock`/`GiveStock`: the same over own slots, then each crate (craft-from-crates).
  `TakeHeld` (terminal-market): up to a count of what the stock really holds, creative or not, in `TakeStock`'s order.
- **Move** (0008) takes the least of `Count`, what `Src` holds and what fits, onto an empty slot or a stack alike; part
  of a stack onto one not alike is refused. No `Dst` slot: that side's open slots. A machine with `Inputs` takes items
  only into its first `Inputs` slots (`items.takeOnly`, 0057); one with none takes nothing. A charger holds only
  items with a `Capacity` (`items.notBattery`, 0053); an arc bench's vise only a tool a module fits (`items.notTool`,
  0099); one that `Takes` an item only it; a `SlotTakes` slot (a bay's fuel) only with its item, checked first, deliveries
  too (`items.notTaken`). Onto the trash it replaces what it held, lost.
- **Sort** (0008): the bag past the hotbar, or every slot of a `crate`. Alike stacks merge, then lay by `ItemGroup`, id, module, charge (fullest first), count; hotbar and equipment stay.
- **Stash** (quick-stash): bag stacks not in `Keep` move into each `Container` within `StashReach` of `Cell`,
  through walls, holding the item, nearest then by id.
- **Charge** (0053): `Power` fills it, never past full; `Drain(peer, thousandths)` whole from the first belt battery
  holding it; creative none.
- **Creative**, a peer's (creative-per-player): `Take*` take nothing, return it whole; `ShortOf*` pass; its slots and trash open.
- **Running** (0055): `Run(Item, On)`, one thing a hero; a toy (`Toys`) switches alone, any on at once. Each tick, by peer,
  a run draws its stack's boosted `Draw` (thousandths) through `Drain`, then the peer's toys their summed `Draw` through one;
  each stops when the belt cannot pay (all toys), the hand lets go, a toy leaves its own slots, or the hero passes out or
  leaves (`StopRunning`, `StopToys`).
- **Modules** (0086): `Fit` takes a module out of every slot into one of its `Hosts`, one of each kind a machine;
  `Unfit` returns it. `Boost(machine)` sums their trades in thousandths over 1000 (`Gain` rounds down, `Cost` up).
  At an arc bench (0099) `Fit`/`Unfit` act on the vise's tool stack; its `Fitted` stays empty.
- **`Spill(machine, cell)`** (unified-damage): a breaking machine's slots, then modules, laid at the cell for anyone; `Kept` forgotten.
- **Inputs remember** their last item (`KeptAt`) till a hand empties one; deliveries go where `Receiving` says (0062).
- **Surfaces** (0076): `Depart`/`Arrive` (`ICarries`) carry a peer's inventory, run, toys, hand; `Inherit` keeps `Creative`.
- **The floor**: a drop is thrown the way its hero faces. Each tick, by id: a stack
  inside anything built is pushed out breadth-first to `PushReach`, a room's open cell first, ties by index, else rises a cell. Afloat it flies on, drifting only outside with no back wall; else falls (`Fall`), bounces (`BounceOf`, loot-pieces), slides. Gone past the grid's edge or `Lasts`
  after a drop. Alike stacks resting in a cell merge, the later time kept.
  `Spray` (kill-feel): loot a unit a piece up to `SprayMost` (a burst's `BurstPieces`), away from the striker.
- **Machines and ladders hold no stack** (0106). **Picking up** gives what fits; the dropper waits `OwnPickupDelay`; `Lift` one whole.
- **Bodies** (0061): `LeaveBody(peer, cell)` drops every non-`Gear` own stack, still, by
  `FloorStack.Nobody`, tagged `Body(Peer, Died)`. Gear and worn items stay; creative, none. Each is gone
  `BodyLasts` after death; stacks merge only within one body or outside any.

## Commands

`Move` (`items.noCrate`, `noSlot`, `takeOnly`, `notEquipment`, `notBattery`, `notTool`, `notTaken`, `empty`, `full`); `Drop`
(`noCrate`, `noSlot`, `empty`, `noCell`); `PickUp` (`gone`, `tooSoon`, `full`); `Sort` (`noCrate`, `notCrate`); `Run`
(`notElectric`; on: `notHeld`, a toy `notCarried`, `flat`); `Fit` (`noMachine`, `noCrate`, `noSlot`, `empty`, `notModule`, `fitted`,
`noTool`); `Unfit` (`notFitted`, `noTool`, `noSlot`, `full`); `Wield` (`notHotbar`); `SetCreative`; `Stash`, never refused; `Spawn` (`notCreative`, `full`). A negative
cost throws.

## Invariants

- Stacks hold 1 to their limit; equipment only its kind (`EquipmentTests`). A machine has an entry only while it holds.
- Take and give change totals by the cost or not at all; move, drop, pick-up, sort, stash change none (`StashTests`), the trash's
  aside (`TrashTests`); a sort is idempotent (`SortTests`). Charge stays in capacity (`ChargeTests`); a run draws its `Draw`
  or stops (`RunTests`). Fits, spills, deaths, a tool's module lose nothing, the trash aside (`ArcModuleTests`, `DrillArcTests`,
  `DeathTests`, `MachineBreakTests`).

## Deliberately not handled

- An inventory or body is a peer id's: after a load, whoever joins in it; a body outlasts its owner.
- Reach is the client's, a stash's `Cell` too. A stale pick, or a drone after a sort, takes what is there.
- A stack pushed out of a wall in space with no room in reach drifts away.
- A module in a machine gone not by `Building` stays in `Fitted`: none goes so.
- A fit shows once its tick runs (0014). Charge never leaks; short of a tick's draw, it waits (0053).
