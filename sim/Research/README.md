# Research

## Files

| File | Purpose |
| --- | --- |
| `Blueprints.cs` | Every blueprint: what a card of the build menu places, by the name the tree knows it by. |
| `Prices.cs` | What a block costs, worked out from what it opens. |
| `Research.cs` | Knowing blueprints and crafts: what each player knows, what the rule grants them, and the market's terminal the crew buys from and sells to. |

Knowing blueprints and crafts ([the-board](../../docs/decisions/2026-11-05-the-board.md), [tablet-tree](../../docs/decisions/2026-10-30-tablet-tree.md),
[own-knowledge](../../docs/decisions/2026-11-21-own-knowledge.md)): each player for themself, purchases for the crew. The market's lots are data,
`Content/Research.cs`. A blueprint not known cannot be planned (`building.unknown`), a craft not known not queued
(`crafting.unknown`).

- **Depends on:** `Grid` (`MachinesOf`, `Version`, for the rule), `Items` (`Creative(peer)`, `ShortOfStock`, `StockTotals`; ops `TakeStock`, `TakeHeld`), `Knowledge` (what is known, the credits, `Spend`, `Earn`, `Deliver`).
- **State** (`ResearchState`): empty; all of it is the world's `Knowledge`, so a surface shares it.

## Rules

- A blueprint is named as the build menu names its card: a wall or back wall by kind and material (`wallIron`), anything
  else by the grid's name (`floor`, `furnace`). A craft by the item it makes. Cables are no blueprint and always known.
- **The black market** is a terminal on the tablet ([terminal-market](../../docs/decisions/2026-12-04-terminal-market.md)):
  one ordered list of lots (`Content.Research.Nodes`), every one open from the start; every upgrade stands there. A lot
  costs credits and its `Pay`, 0–2 `(item, count)` from the buyer's stock.
- What is known at the start is the map's `Layout.Known` (the wreck's `Content.Research.StartKnown`, empty); a map with none knows
  everything. A creative peer knows everything and sees every node done (`Knows(peer, …)`, `Done(peer, node)`); no one else does, so nothing it arms changes.
  The ship's machines and the world's events go by any player's knowing (`KnowsAny`): magnetic flares arm once anyone knows `ArmedBy`.
- **The rule** ([the-board](../../docs/decisions/2026-11-05-the-board.md), [one-to-understand](../../docs/decisions/2026-11-12-one-to-understand.md)): a blueprint or craft is understood by a player, and granted to them, once
  they have held one of each part (`Knowledge.HasFound`) and, for a craft, a machine that makes it stands on this surface. `Walk`, in
  the derivation phase after `Items` finds, walks each learner when `Knowledge.Version` or that surface's grid has moved, and on a
  load's first tick. A part of `Inventory.Kit` waits for nothing. What only the market
  opens (`Content.Research.Market`) and upgrades stay outside it. Known stays known, its machine gone or not.
- **A lot is done** when everything it opens is known or on its way (`Knowledge.InFlight`); gear and the confiscated container
  never are (`Repeats`): sold again and again, gear one to a hero.
- **A lot is bought** with `BuyBlock`, from anywhere. `Prices.Of` leaves the ship's credits: what it opens is worth (a
  blueprint its cost, a craft its item, gear its hand worth) times its `Times`, to two figures. Then its `Pay` leaves the
  sender's stock in `TakeStock`'s order, the bag before the crates; a creative buyer pays credits alone. An upgrade
  (`Content.Upgrades`) is bought the same way, and `Items` and `Crew` read what it opens.
- **A purchase is delivered** ([mafia-deliveries](../../docs/decisions/2026-11-08-mafia-deliveries.md)): `BuyBlock` spends and calls `Knowledge.Deliver`, granting
  nothing; `Debris` brings it along the lifepod hatch's row and grants it when caught or broken. Gear (`Content.Research.GearSold`) is an item,
  never a blueprint or a craft: its worth is a hand worth in `Content.Market`, its `Times` its old blueprint's.
- **Selling** is `SellStock(Item, Count)`, from anywhere: Items' `TakeHeld` takes up to `Count` of what the sender really
  holds, creative or not, and `Knowledge.Earn` adds `taken × Market.PriceOf` at once. Gear, tools and toys have no price
  and never sell.

## Refusals

| Key | When |
| --- | --- |
| `research.bought` | the lot is bought already, or on its way (never gear or the container) |
| `research.locked` | no such lot |
| `research.noCredits` | short of its price |
| `items.notEnough` | short of its `Pay` in the sender's bag and crates (`ShortOfStock`) |
| `research.nothingToSell` | a sale of less than one, of an item with no price, or of one not held |

## API

- **Queries** (`IResearchQueries`): `KnowsAny(id)`; `Knows(peer, placement)`, `Knows(peer, id)`; `Recipes(peer)`, every blueprint then every
  craft as `Recipe(Id, Placement, Cost, Known)` for that peer; `Credits`; `Done(peer, node)`; `BuyProblem(block, peer)`.
- **Commands:** `BuyBlock(Block)`, the lot named by what it opens; `SellStock(Item, Count)`. `Fuzz` draws both, refused ones too.

## Invariants

- Credits move here only by a lot's price and a sale's worth, and never go negative.
- A lot's state is worked out from what is known and on its way, never saved.
- After a walk nothing the rule allows is ungranted, and a world loaded before it grants the same (`UnderstandingTests`).

## Deliberately not handled

- "All" on the terminal sends what was held at its last read: drones moving goods meanwhile sell less, never refused.
- One player sells the crew's crates: friends play together, no permissions (0002).
- Stock is the bag and the crates of the sender's surface: on a planet one pays from its crates, the parcel still comes to the ship.
