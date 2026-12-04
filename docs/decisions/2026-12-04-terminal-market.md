# The black market is a terminal: every lot open, paid in credits and resources, sold to at once

- Status: accepted
- Date: 2026-12-04
- Supersedes [mafia-reputation](2026-11-08-mafia-reputation.md), [trade-capsule](2026-10-30-trade-capsule.md) and
  [trade-station-later](2026-11-06-trade-station-later.md): no reputation, no capsule, no trade station; with them
  [trade-capsule-ink](2026-11-04-trade-capsule-ink.md) and [market-grid](2026-11-03-market-grid.md), the capsule's look
  and the grid of ciphered goods
- Amends [mafia-deliveries](2026-11-08-mafia-deliveries.md): a parcel drifts in along the lifepod hatch's row, not a station's

## Context

The first credits waited for a built trade station and a 30-second capsule flight, and most lots stayed behind the
mafia's levels. A new crew could neither earn nor buy freely, and what a player gathered never paid for a purchase.
The user played the other way in a throwaway toy (`toy/market-costs`, [toy-stage](2026-12-03-toy-stage.md)) and said yes.

## Decision

- **The market is a terminal** on the tablet's market page (M), the wallet in its head, from the first minute and from
  anywhere. Two tabs: BUY and SELL.
- **Every lot is open from the start**, in one ordered list (`Content.Research.Nodes`): a lot opens what a block did, plus
  `Pay`, 0–2 `(item, count)`. Rings, gates, orders and the decipher are gone. A lot's price is still `Prices.Of`.
- **Buying** (`BuyBlock`) takes the credits, then the `Pay` from the buyer's bag, then the crates of their surface, in
  `TakeStock`'s order; a creative buyer pays credits alone. Refused, in order: `research.bought`, `research.locked`,
  `research.noCredits`, `items.notEnough`. The bill shows what the lot gives and what it costs against what is had; a
  blueprint lot is marked as a blueprint, "the right to build it, not the thing".
- **Selling joins Research** (`SellStock(Item, Count)`); the `Trade` module goes. Items' `TakeHeld` takes up to `Count`
  of what the sender really holds, creative or not, and the credits rise at once by `taken × Market.PriceOf`. Gear, tools
  and toys have no price and never sell. Refused `research.nothingToSell`. The terminal sends ×1, ×10 or all.
- **Deliveries** drift in along the row of the lifepod's hatch (`ICrewQueries.Spawn`); how one is caught or broken, gear one
  piece at a time, the confiscated container, the wanted level and the catchers are unchanged.
- **Gone:** the trade station and its automatic twin, trade slots and their upgrades, the capsule and its flight, the mafia's
  reputation (`Knowledge.Reputation`, `Sold`, `SoldWorth`), the station's art, screen and sounds.
- **Save:** format 76; its step drops the `trade` slice, the reputation and the sold counts, the stations with their
  goods, capsules and half-built frames, the slot upgrades known or queued, and drone jobs naming a station. Credits stay.

## Deliberate omissions

- No reputation in any form, no sell rocket, capsule, lockout or journal: the user rejected them.
- Selling needs no place, has no confirmation or undo, and prices never fall.
- Where the market is heading has no hooks yet: rotating lots, services (bribes, express delivery, tips to a wreck), chips.
- An old station's goods and a capsule in flight are lost across the bump: saves break at release.
- "All" sells what was held at the terminal's last read; drones moving goods meanwhile sell less, never refused.
- One player may sell the crew's crates: friends play together, no permissions ([0002](0002-coop-model.md)).
- Stock is the bag and the crates of the sender's surface: on a planet one pays from its crates while the parcel still
  comes to the ship.
- A creative player can spawn an item and sell it: friends, no anti-cheat.
- Contraband loses its reputation role and sells at its worth.
