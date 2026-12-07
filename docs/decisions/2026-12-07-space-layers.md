# Space layers

- Status: accepted; supersedes [temperature-gradients](2026-11-14-temperature-gradients.md)' afloat rule on the ship and
  [open-space](2026-12-07-open-space.md)'s cold above and beside the zone
- Date: 2026-12-07

## Context

Open space ([open-space](2026-12-07-open-space.md)) gave the ship a plane with no edge, but flying up paid no more than
flying sideways. The user wanted space split into layers stacked upward (2026-12-05/06), each colder and richer than the one
below: the higher, the better the reward, because getting there takes gear. The layers hang in space, not on the ship
(the user, 2026-12-07), so building the hull taller never moves them and a ship that one day climbs moves through them.

## Decision

- **Layers hang at altitudes.** Grid's `AltitudeOf(spot)`, the zone's top minus the row, is the one place a spot becomes
  an altitude; every caller asks it. While the ship never climbs, altitude 0 is the build zone's top. Nothing is saved: a
  ship's altitude comes with the mechanic that moves it, if it is ever built.
- **Ids** (`Content.SpaceLayers`, keying the chips' drop tables): `home` below altitude 128, everything under the zone
  included; `rime` 128 to 639; `frost` 640 and up. `ember`, a hot belt below the ship, is reserved.
- **The cold by altitude only.** A kind with `Layers` (the ship's) reads its afloat degrees by `Altitudes.DegreesAt`: each
  layer's degrees set at an anchor altitude, straight between anchors, rounded toward the warmer, no step at a layer line;
  past the last anchor 10° colder every 64 rows, so cold, not a wall, is the ceiling. The zone's rows read
  `Temperature.Hull`; below the zone the old curve by depth holds until `ember`. A spot's column never matters: sideways
  there is no cold of its own. Vessel worlds and planets keep their rules.
- **A piece keeps its spawn layer.** `Piece.Layer` is stamped from the spawn spot, saved only above `home` (null,
  unwritten, is `home`; no format step). `Debris.LayerOf(piece)` serves whoever rolls a piece's loot; a towed piece keeps it.
- **Far kinds by layer.** The far field draws its kinds by the spawn spot's layer (`DebrisZone.Layers`, `KindsIn`), one draw
  as before: `home` keeps its three tiers by distance from the hull; `rime` the ≥512 tier plus `iceBlock`; `frost` that
  with the derelicts and rich rock doubled, plain salvage halved, more ice. The stream, the band, stretches and deliveries
  stay `home`; stretches and the ice belt's chill reach every layer.
- **Seen without words:** the backdrop eases through the «Блик» look (the user's pick) by the camera's altitude —
  space's colour, the stars, the far wrecks and the dust, a glare from above — smoothstepped between the layers' anchors
  (`LayerLook`). A new look sets shader parameters only: the glare is stirred by a noise tile baked once (`GlareNoise`), as
  a float hash in the shader broke into rectangles; the far wrecks mix space and tint in a shader and are never drawn
  again for a look, as redrawing them each frame of a climb cost frames. The thermometer's hover names the layer first:
  Berth, Rime, Frost (Причал, Изморозь, Стужа).
- **Placeholder numbers,** to tune in play: −100° at altitude 0, −150° at 384, −220° at 896.

## Rejected

- **Layers on the ship** (counted from the hull): a taller hull would lift them, and a steerable ship would carry them.
- **A step at each line**, or a wall at the top: the cold falls smoothly, as a planet's bands do.
- **Checking what a hero wears:** the cold decides who gets in, through the gear that exists. No new item.

## Deliberately not handled

- `ember` (it needs hot space, a rock kind and planet gear); a cold suit for upper `frost`, a named gap.
- Mob clusters drifting through, the worm guarding the upper layers, small craft.
- Stretches, hazards or creatures of one layer; meteors, flares and lightning outside the grid.
- The chip drop tables: the chip session writes them, keyed on the ids.
- Motes or other per-layer particles: later, with their own pick.

## Consequences

- The basic pair (holds to −110°, freezes past −155°) is slowed from altitude 85, some 43 rows before `rime`'s line where
  `home` reads about −116°, and freezes from 428, a little past `rime`'s middle. The heated helmet with the basic suit
  holds through `rime`, slowed past 392, and freezes from 721, 81 rows into `frost`.
- Two heroes each 96 rows or more from a layer line get only their own layer's far pieces; within the spawn ring's reach
  of a line a hero gets both. The far field's cap stays shared.
- Open questions for the user: every number above, tuned in play; the tint's strength once more layers exist.
