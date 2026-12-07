# Open space

- Status: accepted; supersedes [0048](0048-a-big-world-a-build-zone-inside-it.md)'s one 2048×1024 size for every world,
  [0050](0050-the-edge-is-made-of-oxygen.md)'s edge of the world and [0052](0052-debris-by-zones-around-every-hero.md)'s
  removal of what reaches the grid's edge and its point off the grid that spawns nothing; its cold above and beside the
  zone superseded by [space-layers](2026-12-07-space-layers.md)
- Date: 2026-12-07

## Context

Space round the ship was a fixed 2048×1024 sheet of cells (0048): whatever reached its end was removed or stopped, a hero
met a wall there, and three quarters of its cells could never be built on yet cost memory on every peer, in every grid-sized
array, a save and a welcome. The user wanted space with no edge (2026-12-05/06), the grid only where the ship is built, and
later layers of space stacked upward ([space-layers](2026-12-07-space-layers.md)).

## Decision

- **Space is a boundless plane of spots.** A place is a `Spot(X, Y)` in whole cells, the grid's first cell (0, 0), going on
  past the grid every way. One floor helper (`Spot.Down`) decodes thousandths and cells left of and above the grid.
  `IGridQueries.CellOf(Spot)` is null off the grid, `SpotOf(cell)` goes back.
- **The grid is the build zone and its rim,** the only stored cells: a new world is `Content.World`, the 1024×512 zone and
  `World.Rim` (64) every side, 1152×640 (`Layout.InWorld`). An older world keeps the 2048×1024 grid it was saved with; its
  `Width`, `Height` and `Zone` are saved, and nothing reads a fixed rim or a fixed place of the zone: the wreck's dress, the
  starting belt and the cold read the saved zone.
- **Off the grid, on the ship, every question about a place answers open space,** in Grid alone (`Solid`, `Blocks`,
  `BackAt`, `StructureAt` by spot), on a surface whose kind has debris: no wall, no room, no air, afloat, open sky. On a
  planet or a vessel world off the grid is solid, as its closed edge always was.
- **The cold reads the zone, not the grid:** `Temperature.Hull` in the zone, falling to space's at the field's line
  (`Field.Margin`, 128 out) and on to the deep's `Field.Deep` (384 across, 128 up and down) past it, the spans of the old
  sheet kept as numbers, so every spot reads the same degrees on a big grid and a small one. Past the deep, colder than which
  nothing gets, a hero flies on.
- **One limit, `Space.Reach`:** 1 000 000 cells from the grid every way, some 9 hours of straight flight. A hero's `Enter`,
  a towed piece and a body's way are clamped to it; no wall anyone meets. Nothing is placed past 100 000 cells.
- **Everything with a position works outside:** heroes (format 79), rays, shots and blasts (format 80), debris, lines and
  floating loot, creatures (format 81), drops and stashes. Logistics and salvage drones, building, digging, liquids, air and
  cables stay on the grid.
- **What goes away, and when:** far pieces and floating loot no hero has seen for `Linger` (30 s), or out of every hero's hard
  box; floating loot in the build zone grown by the far field's keep box counts as seen, so a stack thrown from the airlock
  drifts as before. A stream piece goes only unseen and out of its box, a band piece or a delivery past its end unseen. A
  body goes after `BodyLasts` and never by distance; a towed piece never. Creatures go by the keep boxes as on the grid: those
  round a hero far out stay, those by a ship no hero is near go, and a wreck's guards are not spawned again.
- **Format steps:** 79 makes each hero's saved cell its spot, 80 a pending drum burst's, 81 drops creature memories that held
  cells (paths, aims). A new world's smaller grid needs none: a save holds its own size.

## Rejected

- **A bigger sheet:** the wall only moves, and every peer pays for cells no one builds on.
- **Chunks of grid streamed round each hero:** cells out there hold nothing; a spot answering open space is enough until
  something is built off the grid, which nothing is.
- **Resizing older saves to the small grid:** their cells past the new rim would have to go or be moved; they cost what they
  always did, and the next release breaks saves anyway.

## Deliberately not handled

- Building, digging, liquids, air, cables and drones outside the grid; vessel worlds open to space.
- Meteors, flares, lightning, hazards and stretches of their own outside the grid; a net catches only on the grid.
- The hero controller treats a spot past `Space.Reach` as solid, where the sim clamps a hero; Grid and the views read it
  open. No one flies there (some 9 hours out).
- Sleeping surfaces nobody is on; a floating origin in the client (past some 250 000 cells its float32 makes bodies shake); a
  physics space per hero.
- The layers of space and their cold: [space-layers](2026-12-07-space-layers.md).

## Consequences

- Each grid-sized `int` array of a new ship world is 2.9 MB, not 8.4: 65% less on every peer. The new wreck's world holds
  22 MB after a load, not 62, and loads in 42 ms, not 80 (`BudgetTests`, a desk). Older worlds cost what they did.
- The field's line (128 out) and the deep lie past a new world's grid: the deep's cold is reached in open space, not at an
  edge. The client's frost reads the same degrees as before at the same place.
- A ship cannot grow past its zone, as before: the rim is never built on.
