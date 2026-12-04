# Design: the terminal market

Played in the toy `toy/market-costs` (2026-12-04); the rules below are the user's unless marked **[Claude]**.

## Problem

The first credits wait for a built trade station and a 30-second capsule flight, and most lots stay behind the mafia's
levels. A new crew cannot earn or buy freely, and the resources a player gathers never pay for a purchase.

## Player experience

1. In the first minute the hero opens the tablet's market: a terminal, the wallet in its header. SELL lists everything
   priced in the bag and the crates, by total value; ×10 on scrap and the credits rise at once.
2. BUY lists every lot with one price column, "300 + iron×5", what is short in red.
3. Picking a lot fills the bill on the right: what it gives (a slot upgrade "slots 3 → 4", an item its card's numbers, a
   blueprint "build: as many as you like"), what it costs against what you have (credits; each resource with how many are
   in the bag and in crates). A blueprint lot shows its icon on a blueprint grid, a BLUEPRINT tag, "a blueprint: the right
   to build it, not the thing", and BUY BLUEPRINT.
4. BUY: the credits leave, the iron leaves the bag, then the crates.
5. A parcel drifts in along the row of the lifepod's hatch; the hero catches it or breaks it.

**When it goes wrong:** 3 iron held, the lot wants 5: the bill shows it red, the button dim. Another player spends the iron
between reads: the click is refused with `items.notEnough`, nothing taken.

## Out of scope

- Reputation in any form: levels, orders, gates, rings, the decipher, the solar panel's "once circuits sell" gate.
- A sell rocket, a capsule flight, a lockout, a journal (all rejected by the user).
- Being near anything to sell; sell confirmation or undo; falling prices.
- Gear one at a time, the confiscated container, `Prices.Of`, the wanted level, catchers, how a delivery is caught: unchanged.
- Where the market is heading, no hooks for them: rotating "fresh delivery" lots, services (bribe, express delivery, a tip
  to a wreck), the module board's chips.
- Old trade stations' contents and capsules in flight across the save bump.

## Approach

- **Content:** the market is one ordered list of lots. A lot is a former block: same id, opens the same things (a
  blueprint, a craft, gear, an upgrade, the confiscated container), plus `Pay`, 0–2 `(item, count)`, and no `Needs`: rings,
  gates and orders go. Starting `Pay`: the toy's table **[Claude, provisional]**. Gone: `tradeSlots1–6`,
  `Upgrades.TradeSlots`/`TradeStart`, `tradeStation`, `autoTradeStation`, traits `Sells` and `AutoSends`,
  `Market.CapsuleFlight`.
- **Research:** `BuyBlock` refuses in order `research.bought` (bought or on its way, unless the lot repeats: gear, the
  container), `research.locked` (no such lot), `research.noCredits`, `items.notEnough` (`ShortOfStock(From, Pay)`); applies
  `Spend`, `TakeStock`, `Deliver`. A creative buyer pays credits and no `Pay`, as `TakeStock` already does for creative.
  `BuyProblem(block, peer)` replaces `BuyProblem(block)`; `Done` and `InFlight` stay. Gone (the one list): `Reached`,
  `Standing`, `Rise`, `Points`, the level step of `Walk`, `research.reputation`.
- **Knowledge:** gone: `Reputation`, `Level`, `Open`, `BaseOf`, `BaseWorth`, `Sold`, `SoldWorth`, `Sell` (only reputation
  and their own tests read them). `Earn` clamps the credits at `int.MaxValue`.
- **Selling joins Research; the Trade module goes** (one terminal buys and sells; Research already holds Items and
  Knowledge). `SellStock(Item, Count)`: refused `research.nothingToSell` when `Count < 1`, the item has no
  `Market.PriceOf` (gear, tools, toys never sell), or none is held; else takes up to `Count` with Items' `TakeHeld` and earns
  `taken × PriceOf` at once (a `long`, clamped by `Earn`). The terminal's ×1/×10/all send `Count` 1, 10, or what was held
  at its last read.
- **Items:** trade-slot rules go. New `TakeHeld(peer, item, count) → taken`: takes what is really held, creative or not, in
  `TakeStock`'s order (own slots from the last, the hotbar last, then the surface's crates in list order), skipping worn,
  shut and trash slots; a taken stack's charge or module goes with it. **[Claude]** So a creative player can sell what it
  holds (the user plays in creative) but not what it does not; it can still spawn an item and sell it: accepted, friends
  (0002).
- **Logistics:** the trade-station job goes.
- **Debris:** deliveries spawn on the row of the lifepod's hatch (`ICrewQueries.Spawn`); they no longer wait for a
  station.
- **Client:** the tablet's market tab becomes the terminal, Control nodes, read four times a second; icons through
  `GoodIcons.Fitted`; i18n keys En and Ru. Gone: `StationScreens`, `CapsuleFlights`, `CapsulePath`, `Cipher`,
  `MarketReveal`, `MarketGrid`, levels-seen counts, the station's panel parts, art and building keys, `CapsuleScenario`.
- **Save:** `World.SaveFormat` bumped; one `Migrations` step, on the root and every surface, removes: the whole `trade`
  slice (`Sim.Restore` wants slice names to match the modules); Knowledge's `reputation`, `sold`, `soldWorth`; the ids
  `tradeStation`, `autoTradeStation`, `tradeSlots*` from `granted` and every learner's `Granted`; queued `deliveries` of
  those goods and their Debris pieces (no refund: saves break at release); station machines from `grid.machines`, their
  `crates` and `kept` entries (contents lost), half-built station frames, and Logistics jobs naming a station (the drone
  idle, its cargo dropped where it is). Credits stay. Every place found by searching the save for the removed ids and
  `MachineTrait.Sells`; the old-save test asserts none remains.

## Determinism and co-op

Inputs are commands stamped with `From`. A sale is `taken × PriceOf` in a `long`, `Earn` clamps at `int.MaxValue`.
`TakeHeld` takes in `TakeStock`'s order. Two buys of one non-repeating lot on a tick: stamp order, the second
`research.bought`. Nothing new is client-authoritative.

## Trade-offs accepted

- "All" goes stale while drones move goods: it sells what is held, never refused.
- One player sells the crew's crates: sold; friends play together, no permissions (0002).
- A delivery lost past its end loses its credits and resources, as today with credits.
- Contraband loses its reputation role and sells at its worth.
- A map with no lifepod: deliveries ride its first spawn; only test maps lack one.
- Stock is the bag and the crates on the hero's surface: on a planet one sells and pays from the planet's crates, while the
  parcel still comes to the ship.

## Tests

- Scenarios: sell ×N from the bag; bag then crate; more than held; unpriced; none held; a worn item never sold; creative
  sells only what it holds. Buy credits plus `Pay` from the bag then crates; a lot with no `Pay`; every lot buyable at
  tick 0; gear twice. Each refusal leaves state untouched. A delivery spawns on the spawn row with no station. An old save
  with a station, a capsule away and a reputation loads, credits kept.
- Invariants: credits never negative; a sale's credits equal what left's worth.
- Content: every `Pay` has 0–2 kinds of real items.

## Cost

Content, Research, Knowledge, Items, Logistics, Debris, Registry (migration); Trade removed; `net` tests; client research,
items, building, crew and dev. No new module. Docs: an ADR superseding mafia-reputation, trade-capsule and
trade-station-later; the concept's market lines.

## Plan

Each step builds and its touched projects' tests pass; one branch `feat/terminal-market`, one PR.

1. **Content.** Lots as `(Id, Times, Pay)` in one ordered list, `Pay` from the toy's `MarketCostToy` table without
   `tradeSlots`. Remove `tradeSlots1–6`, `Upgrades.TradeSlots`/`TradeStart`, `tradeStation`, `autoTradeStation`,
   `MachineTrait.Sells`/`AutoSends`, `Market.CapsuleFlight`, the rings, gates and orders; fix the contraband comments
   (`Market.cs`, `Items.cs`). A content test: every `Pay` 0–2 kinds of real items. Replace the first-credits test
   (`ContentTests.Production.cs`) with "the wreck's start gives something with a `PriceOf` with nothing bought".
2. **Items.** `TakeHeld` as above, its README line; trade-slot rules go.
3. **Knowledge.** Remove `Reputation`, `Level`, `Open`, `BaseOf`, `BaseWorth`, `Sold`, `SoldWorth`, `Sell` and their tests
   (`CountsTests` parts).
4. **Research.** `BuyBlock` with `Pay` (refusals and order above), `BuyProblem(block, peer)`, `SellStock` and
   `research.nothingToSell`; remove the list under Approach. Tests:
   the scenarios above, `ReputationTests` and `Mafia.cs` deleted, `ResearchTests` updated, the invariant.
5. **Trade removed;** Logistics' trade-station job removed; Debris spawns deliveries on `ICrewQueries.Spawn`'s row
   (`DeliveriesTests`). Registry wiring, `World.SaveFormat` bump with its `Migrations` step (Save above), the old-save
   test: a root and a planet surface, a station with goods, a capsule away, a reputation, a queued `tradeSlots3` delivery,
   a learner knowing `tradeStation`. Fix `WreckTests`, `LogisticsTests`, `UpgradesTests`, `MachineTraitsTests`,
   `net/Tests/DesyncTests` (no station, no `tradeSlots1`); `BudgetTests` drops the thousand-stations case (selling is a
   command now, no per-tick cost).
6. **Client.** The terminal as the tablet's market tab (Control nodes, four reads a second, `GoodIcons.Fitted`, i18n En
   and Ru), the bill and the blueprint marking as in the toy's `game/toys/market-terminal/MarketTerminal.cs`;
   `TabletKey` glows when some lot can be bought now (`BuyProblem(lot, me)` null), as it does today with credits alone. Remove `StationScreens`, `CapsuleFlights` (and its `SurfaceViews` line), `CapsulePath`,
   `Cipher`, `MarketReveal`, `MarketGrid`, `MarketGoods` shelves by level and their tests, levels-seen counts,
   `InventoryPanel.Machine` station parts, `BoardDistricts` entry, crew `use.open.*Station` keys, building keys, the
   `--tree` dev mode's standing, `CapsuleScenario`; fix `TechTreeTextTests`, `BuildMenuDataTests`,
   `BuildingToolsTests`, `HoloShapeTests`.
7. **Try:** build, launch for the user. **Ship after the user's yes:** full suite, format, the ADR, READMEs (Research,
   Knowledge, Items, Logistics, Debris, `game/features/research`, `tools/anime-art`), map, glossary, concept, plans
   `economy.md` and `creative-per-player.md` fixed, `black-market.md` and `black-market-reputation.md` deleted, the
   station's art exporters (`tools/anime-art/subjects`), this plan deleted.
