# The chip board: each hero's processor of chips

- Status: accepted; supersedes [the regen suit](2026-11-03-the-regen-suit.md); supersedes [the heavy helmet](2026-11-03-the-heavy-helmet.md);
  supersedes [air segments](2026-11-15-air-segments.md)' helmet part
- Date: 2026-12-06

## Context

The hero's body never changed: breaking wreckage gave materials only, and nothing found changed how far a hero went on a
breath, how fast it ran or how soon it got hungry. A client toy (`toy/triangle`) tried a board of chips the user played and
liked; the satiety bar ([satiety-bar](2026-12-05-satiety-bar.md)) had already cleared food's buffs for it. The user then
moved air and the like off the gear: suits give only resistance to temperature. The chips themselves are in `docs/plans/chips.md`; this is the toy as played, for
every hero, saved, built in three stages: the board, merging, then the socket ([keystone-socket](2026-12-08-keystone-socket.md)).

## Decision

- **A module, `Chips`, world-wide** as `Players` and `Knowledge`: a board belongs to a peer, not a surface, so nothing is
  carried between surfaces. It is the first world-wide module with commands: a module marked `IWorldWide` has its
  handlers found from any surface, and such a command skips the `world.elsewhere` check, since it reads no cells: an edit
  sent just before a landing stands. Items, Crew and Debris read it; it reads nothing but Content and has no systems.
- **The processor** has 16 cores: 12 the overseers' (3 keepers, 9 seals, always fed, content, never saved), 4 the
  player's, 1/1/1 to the organs at the start and 1 spare. A seated chip takes a core of its branch while fed.
- **Feeding (user):** a branch feeds its organ first, the chips it hangs from before it, then its chips in install
  order. A host precedes its children, so a child is never fed while its host is dark. A fixed order, never trace length.
- **Places:** a side has 7 pins; a chip has 0–2 tips. A chip goes onto its branch's pin or a free tip of a chip of its
  branch. The client picks the place and sends it; the sim counts pins and tips; overlaps are the client's to prevent. Removing a chip
  takes its subtree back to storage. The overseers' chips cannot be removed.
- **Grip (user):** a living chip grips the nearest seated chip of the player's branches within reach, ties by id,
  recomputed on every change, so a nearer chip seated later takes it; none in reach, it sleeps. It never grips an
  overseer's chip, or a muffler would undo a seal.
- **Living chips at work:** on one chip the strongest amplifier acts, then the strongest muffler takes its share of the
  minuses; every acting one eats, outdone or not (the toy's). One acts only while its grip is fed, its condition holds
  (always, running, vacuum, on a planet, low air) and the hero is not hungry.
- **Dark organs (user):** lungs without a core: no air, the last breath runs everywhere, helmet, aired room and pod alike,
  `crew.noLungs` on a canister; the board survives death, so the player puts a core back. Stomach: eating refused
  (`crew.noStomach`), the bar keeps draining. Battery: `Drain` pays nothing, as with flat batteries. Creative keeps air and
  satiety full whatever is dark.
- **Effects reach the body** through Crew: air past the lungs as its own part, never under a floor; a run speed the
  client multiplies by, never under 30%; the satiety drain's interval shortened by the hunger percent, rounded down.
- **Suits keep only temperature (user):** helmets lose their air; the lungs take the basic helmet's 25 and the seals'
  10, 55, so a new hero breathes 45 as before. The heavy helmet goes, differing only in air. The regen suit goes, its
  breath for charge a chip on the charge branch; its minus (−4 air a tier) is Claude's, provisional. The suit mode and its
  V key go: V opens the board.
- **Drops:** the breaker of a wreck gets a chip by the toy's rule, by hit points; rock, soil, ice and contraband crates
  drop none, and a break by nobody draws no Rng, so their streams stay as they were.
- **Merging (stage 2, user, 2026-12-06):** four stored chips give one new chip: each a quarter of the chance for its
  branch, the tier their average, a half rounding down, then half the time one up. Living chips merge only with living
  chips; organs never [Claude's: else a player could burn its own lungs]. The window shows no odds: the result is a surprise.
- **Save format 78** adds the empty slice, drops `SuitOn` and the helmet's air part, and turns a heavy helmet and a regen
  suit into the basic ones (saves break at release anyway).

## Consequences

- Air, speed and hunger now grow by finds, not gear; gear is chosen for the cold and heat alone.
- A player can kill their own hero by taking the lungs' core: the processor shows why, and the window opens during the
  last breath.
- Seals cannot break until their source is designed: the toy's seal-break moment waits.
- Storage has no cap; merging is the way to thin it. Boards are keyed by peer id, as heroes are.
- Chips reorder only by pulling and reseating, the subtree coming out too: a fixed order reads easily.
- A seated chip shows a few ticks after the drag, with no prediction (0002).
- A dark battery refuses with the flat batteries' words; the processor, not the refusal, says why.
- The regen suit's and heavy helmet's pictures stay unused in `game/art` until cleaned.
