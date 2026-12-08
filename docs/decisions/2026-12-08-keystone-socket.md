# Keystones

- Status: accepted
- Date: 2026-12-08

## Context

A hero who reached `frost` found the same kinds of chips as in `rime`, only better rolls: nothing found changed a rule of the
body, and air was managed on every trip. The chip board ([chip-board](2026-12-06-chip-board.md)) kept a socket for a
keystone, a chip that breaks one rule at a big cost (chips.md §4); stage 3 of the board ships the socket with its first
keystone, «Одно дыхание» (One breath), and its source. Marks: (u) the user decided it, [mine] Claude's choice, accepted.

## Decision

- **Chips owns the socket.** A keystone is a `ChipFamily` flagged `Keystone`, not a fourth `Branch`, which every walk of
  branches would meet [mine]. It has no core, tier, rolls or tips: storage, ids and drops carry it unchanged. The board
  saves `Keystone`, a chip or null. One socket, ever (u: two would make the hero immortal).
- **`SetKeystone(chip)`** seats a stored keystone, **`SetKeystone(null)`** takes it back to storage, any time, whatever the
  hero is doing (u, 2026-12-07). A full socket refuses a second (`chips.gone`): a swap ships with the second family.
  Keystones never install, plant or merge (`chips.cannotMerge`, u). The board, socket too, survives death (u).
- **`KeystoneOf(peer)`** names the seated family; the module whose rule it bends reads it. No rule enum or hooks are added
  for the five keystones still to come.
- **One breath, in Crew** (u): breathe anywhere, forever; air is exactly `Keystones.OneBreathAir` 1 whatever the air chips,
  `AirFloor` and the lungs (u, 2026-12-07: the lungs are not needed). No breath, thrust, sprint, grit or regen moves it,
  no room or pod gives to it, a canister is refused `crew.suitFull`. Any hurt (a shock, a blow past the cape, lava's burn)
  passes the hero out that tick, with no last breath (u, 2026-12-07). Low air never holds, so low-air living chips do
  not eat for it [mine]. Taken out, the hero keeps 1 unit. Thrust is free and grit harmless: they follow from "breathe
  anywhere" [mine].
- **The drop** (u): only in `frost` (`Keystones.Layer`), a flat `Keystones.PerDrop` 50‰ that a dropped chip is a keystone
  (u: the chance; [mine]: the number), drawn after the tier rolls so `home` and `rime` draw nothing more. Its family comes
  from those the peer has in neither storage nor socket [mine]; with all found the drop is a slot chip. Into the breaker's
  storage.
- **The look «Тень на лёгких»**, picked by the user on its pick page: a dotted diamond on the package's corner between the
  charge and satiety sides, glowing while a keystone waits in storage; seated, One breath's light runs under the glass to
  the lungs' pin and the lungs go dark; air numbers are struck through; the HUD's air bar greys into one notch.
- **Shipped without the user playing it** (the user's call, 2026-12-08: «В main без пробы»).

## Consequences

- No `World.SaveFormat` bump: `Keystone` is written only when seated, and the family's `Keystone` flag only when true.
- The emergency breath is possible: a hero at the end of its air seats One breath, walks home and takes it out, one hit
  from death all the way (u: any time).
- Air minuses (Adrenaline, Nerve node, Regen) cost nothing under One breath: the build it exists for.
- Only one family exists, so each peer finds one keystone ever until the next ships.

## Not handled

- The other five keystones of chips.md §4, keystones at the market, a second socket, a swap rule, selling or dismantling a
  keystone, seeing another player's socket.
- Each saved chip still writes its whole family row (`Chip.Kind`): saves and hashes are larger than they need be. Dropping it
  changes the save bytes, so it waits for a format bump.
