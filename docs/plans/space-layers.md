# Plan: open space, then layers of space

Space round the ship was a fixed 2048×1024 sheet of cells: everything that reached its end was removed or stopped, three
quarters of its cells could never be built on and still cost memory on every peer, and flying up paid no more than flying
sideways. Stage A is done (2026-12-07, ADR [open-space](../decisions/2026-12-07-open-space.md)). This plan makes space a boundless plane of coordinates with the grid only where the ship is built (stage A),
then splits it into layers stacked upward, each colder and richer than the one below (stage B). Rules confirmed with the
user on 2026-12-06; designed by `design-author`, cut by `design-reviewer` (three rounds for stage A), reviewed by `/review-plan`.

**Stage A** is a refactor the player does not see until its client step: A-1 to A-4 and A-6 go straight to ship, each its
own PR, mergeable alone (each moves the client callers it breaks, so the game builds). A-5 is a try the user flies before it
ships. **Stage B** is one mechanic: B-1 and B-2 are built on one branch as a try, played, then shipped in one PR with their
docs. Time is in ticks, 20 a second; the jetpack flies 30 cells a second. Each save format step takes the next free format
number when it merges (81 after stage A), as two developers share them.

## Words used here

- **Spot:** a place in the plane, `Spot(X, Y)` in whole cells. The grid's first cell is (0, 0); spots go on past the grid
  every way, negative left of it and above it.
- **Cell:** the grid's own index, `y·W + x`, valid only on the grid.
- **Build zone:** where the ship may be built (1024×512). **Grid:** the build zone and its rim, the only stored cells.
- **Stream box:** the box the stream past the ship lives in: the hull's rows ± `Debris.Margin`, `Debris.Lead` either side.
- **Floating loot:** item stacks lying in space (`FloorStack`), a dead hero's body among them.
- **Layer line:** where one layer meets the next. **Field's line:** the build zone grown by `Field.Margin` (128), as today.
- **Altitude:** a row of space itself, counted upward. Layers hang at altitudes, not on the ship. Today the ship never
  climbs, so altitude 0 is its build zone's top and a spot's altitude is its rows above that top. On a new world the
  hull's top is about 190 rows below the zone's top, so a layer line at altitude 128 is some 320 rows above the hull.

## Rules (the user's, 2026-12-05/06)

- **Space has no edge in any direction.** A hero is a spot; debris spawns round each hero and goes away from them, as the
  far field already does (0052). Empty space is apart from the build zone: no cells, no memory, no wall.
- **The grid is the build zone and a rim** (64 cells every side on a new world). Outside it, on the ship, every question
  about a place answers *open space*: no wall, no room, no air, afloat, open sky. Planets and vessel worlds keep their
  closed edges. Old saves keep their 2048×1024 grid; outside their build zone acts as space too.
- **Everything with a position works outside the grid:** loot from a broken wreck floats there, sentries ride their
  derelict, a catcher follows its hero, shots fly their whole life, items can be dropped and stashed, a body stays where its
  hero died. Logistics and salvage drones stay in the build zone.
- **What goes away:** far pieces and floating loot that no hero has seen for `Linger` (30 s), as far debris does today.
  **Floating loot near the ship counts as seen** (the build zone grown by the far field's keep box), so a stack thrown out
  of the airlock drifts as it does today. Bodies and towed pieces never go away by distance or sight; a body still goes
  after `BodyLasts` (10 min), as today. **Creatures go by the keep boxes, as on the grid today:** those round a hero far out
  stay; those by the ship that no hero is near go (a hero 300 cells from the ship already loses them), and a wreck's guards
  are not spawned again.
- **No wall anyone meets.** The integers set one limit, `Space.Reach`: 1 000 000 cells from the grid every way, some 9 hours
  of straight flight; a spot past it is clamped to it. Past about 250 000 cells (2 hours) the client's float32 makes bodies
  shake; no content is placed past 100 000.
- **Layers are horizontal bands of space** parallel to the stream, hung at altitudes (the user, 2026-12-07: "in space"), so
  building the hull taller never moves them, and a ship that one day climbs would move through them rather than carry them. **The higher the layer, the better the reward**, because reaching it takes preparation and gear.
- **Layer ids**, for the drop tables the chip session writes (this plan writes no tables):

  | Id | Altitude (rows above the build zone's top while the ship never climbs) | Chips (user's rule) | Who holds it |
  | --- | --- | --- | --- |
  | `home` | below 128, everything under the zone included | **air only**: the starting layer | the basic pair, from the zone to its top line |
  | `rime` | 128 to 639 | **charge chips begin here** | the heated helmet; the basic pair is slowed from the line and freezes a little past the middle |
  | `frost` | 640 and every row higher | the best | the heated helmet some 70 rows in; the rest waits for a cold suit, not designed |
  | `ember` | reserved: below the ship, later | — | planet gear (mica); not in this plan |

- **What gets a hero in is gear that exists:** the cold a helmet and suit hold (gear-roles) and the air for the distance.
  Nothing checks what a hero wears; the cold decides. No new item.
- **The cold falls smoothly with height**, as a planet's bands do (temperature-gradients): one temperature per layer, set
  at an anchor row (`home`'s at the zone's top, `rime`'s at its middle, `frost`'s 256 rows in), straight between anchors, no
  step at a layer line. Above the last anchor it keeps falling, so cold, not a wall, is the ceiling.
  **Sideways there is no cold of its own:** a spot's degrees depend on its row only. **Below** the zone keeps today's curve
  by depth until `ember` replaces it. (Stage A keeps today's cold everywhere; this rule comes with B-1.)
- **A piece keeps the layer it spawned in.** A `rime` derelict towed home and broken by the hull is still `rime`; a `home`
  crate towed up stays `home`.
- **What drifts where:** `home` as today (the stream, the asteroid band, the far field's three tiers by distance from the
  hull); `rime` the far field's farthest tier and some ice blocks; `frost` twice the derelicts and rich rock, half the plain
  salvage, more ice. Stretches stay ship-wide; the ice belt's chill reaches every layer.
- **Seen without words:** the backdrop's tint eases with the camera's row, its colours picked by the user on a pick page;
  the layer's name is in the thermometer's hover. No motes yet.

## Player sequences

Stage A changes none of these but 5, 6 and the absence of a wall; the cold in 1, 2, 7 and 8 is stage B's.

1. **Up from the ship in the basic pair.** Past the zone the tint pales. At `rime`'s line (some 320 rows above the hull,
   11 s of thrust, a quarter of the basic air) the thermometer passes the suit's limit; the body cools, the hero slows, and
   a little past `rime`'s middle it would pass out (body-temperature): it turns back.
2. **With the heated helmet and canisters.** `rime` is workable; derelicts and ice drift there, and its pieces carry
   `rime`. `frost`'s line is some 830 rows above the hull (28 s of thrust); about 70 rows into it the heated helmet stops
   holding: a short dive on canisters.
3. **A prize towed home.** A harpoon or the drone tows a `rime` derelict down; broken by the hull, its drops read `rime`.
4. **Junk towed up.** A `home` crate dragged into `rime` and broken there still reads `home`: no charge chips for free.
5. **Death far out.** The hero freezes 2 000 cells from the ship: it wakes at the pod; the body with its load stays where
   it fell, drifting behind the ship at the stream's pace, for `BodyLasts`; the player flies back for it.
6. **Floating loot left behind.** A wreck broken far out and left: its loot is gone 30 s after no hero sees it. Thrown out
   of the airlock: it drifts past the ship as today.
7. **Sideways.** A hero flies 3 000 cells ahead of the ship in `home`: no wall, and from B-1 no extra cold; the far field
   keeps spawning round it, its tiers by distance from the hull as today.
8. **The ice belt while in `frost`.** Its 3 minutes of warning (far picture, radar band, hull frost) are the cue: its chill
   reaches every layer, and in `frost` it kills.
9. **Co-op, two layers.** Each hero gets the far field round itself, so the pieces of its own layer; within the spawn
   ring's reach of a layer line (up to 84 rows) it gets both. The far field's cap is shared. Heroes far apart each keep
   their own pieces, creatures and floating loot.
10. **Save and load far out:** heroes, pieces, floating loot and creatures load where they were. **A joiner** gets them in
    the welcome. **An old save** loads with its 2048×1024 grid, its build zone where it was; its layers count from that zone.

## Stage A — open space

One floor-division helper in Core decodes thousandths and cells (C#'s `/` truncates toward zero: wrong left of and above
the grid); it replaces `Floor.Down`, Live's and Creatures' `Down`, `Rays.FloorCell` and the client's `Hero.CellOf`.
`IGridQueries.CellOf(Spot)` bounds-checks before computing `y·W + x` and is null off the grid; `SpotOf(cell)` goes back.
The audit of every grid bound with its file:line was made on `899c9e15`; each step re-greps (`/ .*Width`, `% .*Width`,
`Width \* .*Height`, `.Height`) before it starts. Every step updates the README lines of the modules it touches.

### A-1 — Where a hero is (ship; a format step) — built on `feat/open-space-hero-spot`

- Core: `Spot`, the floor helper (`Spot.Down`), `Spot.Reached` (the clamp), `Content.Space.Reach`; Grid's `CellOf`, `SpotOf`.
- **One answer for outside, in Grid:** `Solid`, `Blocks`, `BackAt` by spot answer open outside on a surface whose kind has
  debris (`Surfaces.Kind.Debris`: only the ship), solid elsewhere; `StructureAt` by spot is empty off the grid on every
  kind. Rooms' `RoomAt`/`Afloat` by spot read it (Space outside). No other module repeats the rule.
- Crew: `Enter(int X, int Y)` replaces `Enter(int Cell)`, clamped to `Reach`; `Hero.At` replaces `Hero.Cell`;
  `TemperatureAt`, `PaceAt`, `GritAt`, `OpenSky`, `ByPod`, `Burns`, `Felt`, `Heat`, `InBelt` take a spot; the breath calls
  `Atmosphere.Breathe` only when `CellOf(At)` is a cell; `ICarries.Arrive` and `Depart` take a spot, and `Transfer` carries
  one. Items' `GiveOrDrop` and `LeaveBody` take a spot here; until A-3 a body off the grid is still left at the spawn
  (`LeaveBody` refuses a spot off the grid) and `GiveOrDrop`'s leftovers off the grid are lost. A bolt shocks only heroes on
  the grid.
- **The cold by spot:** `Afloat` measures from the build zone with `Field.Deep` (384 across, 128 up and down: today's
  spans from the field's line to `Deep`), not from the grid's size, so every spot, on the grid or off it, reads what that
  place reads today, and a smaller grid (A-6) changes nothing.
- Building's `HeroIn` (Rules.cs:240–248) and Digging.cs:133 by `Hero.At` (today a hero at (W−1, −1) blocks a wall at (0, 0)).
- Until A-3 and A-4, Debris and Creatures read a hero through `CellOf(At)`: off the grid is nowhere to them, as today.
- Client callers of `Hero.Cell` move to `At` in this step: `logic/Report.cs` (sends spots), `Danger.cs:35`,
  `HeroView.Hands.cs:536`, `features/hazards/BoltView.cs:236–237`, the dev demos (Creatures, Ground, Nailer, Railgun,
  `DebrisScenarios`, `PlanetScenarios`). The controller still walls at the grid: nothing is seen yet.
- Every fuzzer that draws a hero's place draws spots up to `Reach` every way.
- **Format step:** each hero's saved `Cell` becomes `At`, decoded with the floor helper by the width of that hero's own
  surface; no sentinel.
- Tests: a hero entered 3 000 cells left, right, above and below: the cold as at that place today, afloat, open sky,
  nothing refused; on a vessel or planet map: solid. `CellOf`/`SpotOf` round-trip on the grid, null off it every way, no
  overflow up to `Reach` (FsCheck). The format step's migration on a saved world.

### A-2 — Rays, shots and blasts walk the plane (ship; a format step) — built on `feat/open-space-rays`

- Core: `Rays.Fan`, `Cast`, `Walk` take no grid size and ask the callback of every spot, on the grid or past it; only it
  stops them. Each caller answers a spot off the grid with Grid's rule (`Blocks` or `Solid` by spot), so on a planet or a
  vessel a ray still stops at the edge. `ShotFlight.OnGrid` is gone; `Step` answers spots (`Met`, `Last`), the first met
  standing at an exact corner. `Spot.Under(x, y)` is the spot under a point in thousandths. `Wave.Spread` runs on spots in
  its box; `enter` is asked off the grid too, and Building answers 0 there on the ship, null past a closed edge.
- Shots: a shot ends by its life or what it meets; one meeting a closed edge ends unmet at its last spot, as before
  (`Creatures.EndOf`). `Fire` is refused (`creatures.blocked`) only past `Reach` or a closed edge. `ShotEnd.At`,
  `ShotEnd.Burst`, `ShotHit.At`, `ShotTick.End` are spots; `Live.Stops(spot)` is what stops a line or a shot (creatures'
  own movement still reads cells: A-4). Targets by spot: heroes by `At`, creatures and wrecks by box, cells only on the grid.
- Bursts: `IBuildingOps.Burst` takes a spot and logs every burst, off the grid too (`RecentBurst.At`), so the host's
  bodies are pushed out there; its wave breaks only cells; `Spray` goes from the burst's cell, else the lowest it broke.
  A drum's `PendingBurst.At` is the spot under its middle; a creature burst hurts heroes by `Hero.At`.
- Debris: `TurnedBox.Covers(Spot)`; `Struck`'s fan strikes wrecks past the grid; `Wrecks()` by the spot under a middle.
- Client: `ToolRays`, `GunHand` (`OwnShot.EndAt`), `ShotsView`, `ShotEnds`, `EscortBodies`, `DebrisBodies` walk and read
  spots; the width parameters went.
- **Format step 80** (not planned): a pending drum burst is saved (`debris.bursting`), so its `cell` becomes `at`, decoded
  by its own surface's width.
- Tests (`OpenSpaceTests`): a nail fired 30 cells off the ship's grid hits a wreck on it, one fired away flies its whole
  life; an axe on the grid's edge strikes a wreck past it (proved to bite by restoring the edge stop); a drum burst off the
  grid is logged with its push and hurts two heroes in its wave, one off the grid; on a planet a nail still ends at the
  edge and a muzzle past it is refused; a walk across the whole `Reach` visits every column once; the format step's
  migration. Burst and meteor tests on a tiny grid are ringed in bedrock: past the ship's grid a wave now gets round a row.
- Left for A-3: `Debris.Hit` drops a broken wreck's loot through the truncating `CellOf`; debris past the grid still goes
  each tick and is seen by no hero off it.

### A-3 — Debris, lines and floating loot outside (no format step) — built on `feat/open-space-debris`

- Debris: `Debris.CellOf` is gone; loot, deliveries, `PieceAt` and the net's catch go by `Spot.Under`; `Outside` by spot, so
  grab, hew and hook work outside. `FindHeroes` takes every hero's `At`, on the grid or off it.
- Drift: nothing ends at the grid's edge; only `Space.Reach` ends an unlined piece's way (`Reached`). Starts and ends are not
  clamped: the stream and a delivery start `Lead` right of the hull, the band's rows and the far ring spawn off the grid too
  (the far ring not past the reach). `Gone(piece)`: never on a line; **far** by `Kept` as before; **stream** only unseen
  out of its box (left of it, or above or below it short of its lead; with no hull past `End`), so never before it reaches
  the ship; **band and delivery** past `End`, unseen.
- **Floating loot, owned by Debris** (`LetFloatingGo`, after the drift): each floor stack in id order, a body's passed over,
  one in `NearShip` (the build zone grown by the far keep box) seen always; any other seen while in some hero's keep box,
  its last seen in the saved `StacksSeen` (by stack id, new entries from the tick before), lost out of every hard box or
  unseen for `Linger` through the new `IItemsOps.Lose`, in id order. Items' existing `Floor` query serves; no new one.
- Lines: `Moved` and the drift clamp a towed piece at `Reach` (in a `long`); `Lost()` went. A towed piece is never removed,
  its `SeenAt` kept current.
- Creatures, till A-4 (which removed it): a guard or pack spawns, and a nest wakes, only on a wreck whose middle is on the
  grid; a sentry dies once its wreck's middle drifts off it, as at the old edge.
- Items: `Drop`, `Stash`, `DropAt`, `Spray`, `LayDown`, `NoteDelivered` and `Gain.At` take a spot; `items.noCell` fires only
  where Grid answers solid (a planet's or vessel's edge) or past the reach; `FloorStack.Cell` is `int?`, null off the grid
  (written only when set), with `Spot` read from its position; stacks with no cell never merge; Floor.cs pushes and reads
  backs only on the grid. `GiveOrDrop`'s leftovers float where given; `LeaveBody` lays at the hero's spot and `PassOut`
  dropped its spawn fallback. A burst's spray goes from its own spot (A-2 took a cell it broke).
- Client: `Reach.HeroSpot` carries a spot; `PickUpsOf` and `FloorLayer` read `FloorStack.Spot`; the `Drop`/`Stash` senders,
  `BodyView`, `ItemsView`'s gains, `HillsDemo` and `DebrisScenarios` move with the API.
- Tests: `OpenSpaceDebrisTests` (the far ring round a hero outside; kept while seen, gone `Linger` after; a stream piece
  knocked out of its box stays seen and goes unseen; on a small grid it starts past the edge and still reaches the ship; a
  wreck broken outside floats its loot, picked up, the rest gone `Linger` unseen; a stack thrown from the airlock kept; a
  death outside leaves the body till `BodyLasts`; `Drop` and `Stash` outside; a full bag's overflow floats; still stacks
  never merge off the grid; on a planet a drop off the grid refused; the invariant, proved to bite by keeping lost stacks
  and far pieces). Elsewhere: a delivery lasts off the grid to its `End` (`DeliveriesTests`); band rows past a short grid
  (`AsteroidTests`); a line 1 000 cells out, a towed piece held at the reach and the feed's clamp (`LinesTests`); a sentry dying
  with its wreck off the grid, none spawned on one there (`SentryTests`); loot seen far off saved and loaded, gone on the
  same tick (`OpenSpaceDebrisTests`). Edge-removal tests now expect open space;
  the items fuzz drops and stashes up to just past `Reach`; Debris' fuzz floats the
  sender's items by its hero out past the ship, so the generic suites save worlds with `StacksSeen`; and the arc-module conservation properties set aside drops off
  the grid (`ArcModuleTests.Loses`), which float away unseen. The nets suite's hull is 60 rows and runs 1 200 ticks:
  the stream, no longer clamped to the grid, spreads its pieces over some 260 columns.
- Left for A-4: creatures ride wrecks off the grid; creatures and `Release` still read cells; a net catches only on the grid. The client's `Aim` off the grid
  falls back to the hero's cell (A-5).

### A-4 — Creatures outside (a format step) — built on `feat/open-space-creatures`

- `CreaturesModule.Plane`: the cells a body may cover, within `Reach` of the grid every way where the grid answers open
  outside (the ship), else the grid (planets and vessels exactly as before). `Solid(x, y)` stops past `Reach`, so walking,
  flying, paths and lairs stay in it; what nothing stops (a leaving catcher, a clinger off its wreck, a swarm's way, a flyer
  freed from a wall) is held in it by `Held`. `Stops(Spot)` unchanged.
- Hero lookups by spot: `HeroAt` and `FindHeroes` take every hero, on the grid or off it, so a hero far out keeps the
  creatures round it (keep boxes as before) and is hunted there; `InOpen`, `InSpace`, `InRoom` by spot.
- Clamps went: Clinger (rides past the grid; `Hold` and free flight `Held`), Flyer (`Unstick`, `Through`), Swarm (its way in
  the plane; "no home yet" is `WayTill` 0), Hunt (no clamp on goals, blinks, leads, `Footing` and `NearSpot` bounded by the
  plane), Paths (the window clamps to the plane), Bounty (`Lair` and `Gone` by the plane), Spawn's `LaidOut` and `Stands` by
  spot, Arcs, Shots (long run and rise). `Release` (dev) stays a cell, placed by `SpotOf`; a salvo's marks stay cells (thrown
  on the ground only), `Mark.At` a spot for the client.
- The A-3 stopgap went: guards and packs spawn, nests wake, sentries ride on wrecks off the grid.
- Memories that held cells hold spots: `Path` is `List<PathStep>(X, Y, Kind)`; `Sought`, `BlinkTo`, `Held`, `Spot`, the
  arc's `Aim` are two notes, X and Y biased by `Creature.SpotBias`; `Fight.Held`/`Ghost` are `Spot?`. **Format 81** drops
  every creature's `path` and the notes `aim`, `blinkAt`, `blinkTo`, `driftX`, `driftY`, `held`, `sampleX`, `sampleY`,
  `sought`, `spot`: a creature from an older save plans and aims again.
- Cost: `Clear` and `FirstSolid` walk only the part of a way that may touch the grid where the plane is open, so a catcher a
  million cells from its quarry costs no more than one beside it. The line stays exact: `Rays.Walk` with a box skips its own
  counters to where the ray may first be in the box and ends past it; `Clear` walks only the steps whose body may touch it.
- Client: `HunterView` reads `Fight.Held`/`Ghost` and `Mark.At` as spots.
- Tests: `OpenSpaceCreaturesTests` (a catcher hunts a hero 500 cells out round a full-height hull, past the grid's top or
  bottom, and hurts it; with the only hero far out, the creatures round it are kept, past `Linger`; two heroes 5 000 cells
  apart each keep pieces, floating loot and creatures; a line of sight and a body's way walked over the grid only answer as
  the whole walk does, bit by the first shortcut, which saw through a wall's corner; the format-80 migration); `SentryTests` (a sentry rides its wreck past the
  grid; a wreck off the grid takes guards as one on it does; on a wreck at the grid's top it sits past it and comes home);
  `CreaturesInvariantTests` gains the ship property (within `Reach`, out of the hull but a sentry or a leaving catcher;
  bit by dropping `Solid`'s reach). Planet tests set the grid's surface too (`CreaturesTesting.Planet`), so past its edge
  is solid there as in a real planet. The creatures fuzz fires from wrecks off the grid.
- Accepted limitation: a net catches only on the grid. It belongs to Debris and stands on the grid, so what it catches is
  on the grid too.
- Left for A-5: the hero still walls at the grid; the client's `Aim` off the grid.

### A-5 — The client opens (try, then ship) — built on `feat/open-space-client`, flown by the user 2026-12-07

- Controller (`logic/Hero.cs`): `Ship` answers by spot (`StructureAt`, `Space`, `Hull`, `Wet`, `Wading`, `CellOf`);
  `Ship.Of` asks Grid's `Solid(Spot)`, so off the grid is open on the ship and a wall on planets and vessels. A spot past
  `Space.Reach` is solid to the controller, where the sim clamps a hero (Grid and the views read it open: no one gets there,
  accepted). `BodySpot` and `FeetSpot` replace `BodyCell` and `FeetCell`; `TopOf` is read on planets only.
- Views: `HeroView` (and `Others`, `Hands`) read spots, a hero dead off the grid lies where the sim has it;
  `PixelBursts` asks Grid and Rooms by spot. `Aim.Cell` is `int?`, null off the grid: a piece out there is aimed at and
  grabbed by spot. Dev starts are spots (`OnCell` wraps a grid cell); `FarDemo`, `SortieDemo`, `AsteroidDemo` and `--edge`
  start off the grid.
- Found fine as they were: the camera (no limits), host physics (`DebrisBodies`, `TickBodies`: no grid bounds), the light
  map (past what is built is open and lit) and the star backdrop (repeats round the camera).
- Frames: 2 000 cells right of the bow among the far field, 700 left of the field's line and 700 rows above the hull: debris
  and stars, no seam (left and up the deep cold's frost, as today).
- Tests (`OpenSpaceHeroTests`): swimming 30 cells past each edge and back, a 2 000-cell jetpack flight out and back, open
  space ending only at the reach, a planet's edge still walling, an aim at a piece off the grid; five fail with the rule
  taken out.

### A-6 — A new world's grid is its build zone and rim; the ADR (ship) — built on `feat/open-space-small-grid`

- `Content.World` is the build zone and `World.Rim` (64) every side, 1152×640; `Layout.InWorld()` centres a map in it, and
  `InWorld(width, height)` in a grid of any size (the tests of older saves build the old 2048×1024 one). `Layout.OffsetIn(zone,
  …)` places a map in a zone; no format step: a save holds its own size and zone.
- What read a fixed size or the grid's middle reads the saved zone: the wreck's dress and motion (`WreckDress.CornerIn(grid)`),
  the starting belt (`Crew.InBelt`, the zone's middle, the same cell as the grid's on every world made so far), the dev
  `--edge` start's row. Re-grepped sim, net, game, tools and tests: the far field, stream, band and deliveries spawn by the hull
  and the heroes (A-3), the camera, radar and backdrop read no grid size, `--perf` and `--size` build their own grids, the
  title's new world is `Registry.Wreck`; the scrap atlas's torn pieces line up on either grid (the two corners differ by a
  multiple of the scrap picture).
- Tests: a new grid is the zone and the rim, an old one keeps 2048×1024 and its zone; the format-81 fixture loads with its big
  grid, a hero entered 3 000 cells past it is afloat, plays on and saves its size again; eight spots round the zone, field and
  deep, read the same degrees on both grids (`OpenSpaceTests`); the wreck's dress on both grids (`WreckDressTests`). Tests that
  were about the old sheet's cells (`FieldTests`, the deep at a grid's edge) run on the old 2048×1024 grid, built explicitly;
  the budget tests' heroes stand round the zone's corners, on a grid of any size.
- Budget (`BudgetTests.ANewWorldsSmallGridIsHeldAndLoadedForLessThanAnOldSavesBigOne`): each grid-sized `int` array 8.4 →
  2.9 MB; the wreck's world held after a load 62 → 22 MB, a load 80 → 42 ms (a desk, 2026-12-07); asserted: the small
  grid under half the big one's memory, and faster to load.
- ADR [open-space](../decisions/2026-12-07-open-space.md), superseding in part 0048 (the world's one size), 0050 (the edge)
  and 0052 (removal at the grid's edge); `docs/map.md`, `docs/concept.md`, the Grid and Registry READMEs.

Stage A is done.

## Stage B — layers of space (one try branch, one ship PR)

### B-1 — Layers in the sim (~350 lines)

- `Content.SpaceLayers` on the ship's kind: each layer's id, its first altitude, its degrees and the altitude they are set
  at; how fast the cold falls above the last anchor. Statics `Altitudes.LayerAt` and `Altitudes.DegreesAt(layering, altitude)` in Core, as `Terrain.BandOf` is,
  and one place that turns a spot into its altitude (Grid's `AltitudeOf(spot)`: the zone's top minus the row). Every
  caller asks that one function, never the zone's top itself, so a climbing ship later changes it alone. Nothing saved: a
  ship's altitude in space comes with the mechanic that moves the ship, if it is ever built (idea only).
- Crew's afloat degrees, any column: above the zone's top by the layers, straight between anchors, rounded toward the
  warmer; from the zone's top to its bottom `Temperature.Hull`; below it today's curve by depth. The field's line no longer
  matters afloat, so crossing it sideways has no step.
- Debris: `Piece.Layer`, a `string?` saved only above `home` (null, unwritten, is `home`), stamped from the spawn row; the far field draws its kinds by
  the spawn point's layer, `home` keeping today's three tiers. The stream, the asteroid band, stretches and deliveries are
  `home`. A query `LayerOf(piece)` for whoever rolls a piece's loot; every roll site (grab, break, net catch, drone catch,
  `Found`) has the piece at hand.
- Numbers (placeholders for play): `home` −100 at the zone's top, −116 at its top line; `rime` −150 at its middle
  (row 384); `frost` −220 at row 896; then about 10° colder every 64 rows. With them the basic pair (holds to −110, dies past
  −155) freezes from altitude 428, a little past `rime`'s middle; but `home` reads −116 at `rime`'s line, so it is slowed
  from 85, some 43 rows before the line (to tune in play). The heated helmet (−150, −195) lives through `rime`, slowed past 392,
  and freezes 81 rows into `frost`. `rime`'s far kinds: the far field's ≥512 tier plus `iceBlock` 4; `frost`'s: that with the
  derelicts (`engineBlock`, `cargoHold`, `podCluster`) and the rich rock (`asteroidRich`) doubled, the plain salvage
  (`scrapChunk`, `hullPlate`) halved, `iceBlock` 8.
- Tests: degrees at each line and anchor, never warmer going up, the same in every column; a far piece spawned in `rime`
  carries `rime` and its kinds; a piece towed down keeps its layer; two heroes each 96 rows or more from a layer line (past
  the spawn ring's 84 and a report's lag) get only their own layer's pieces; stream and band pieces are `home`; the gear's
  limits as above, both where it holds and where it fails (FsCheck: layers tile the rows).

### B-2 — Seen: the tint and the name

- A pick page of tints for `home`, `rime`, `frost` (CLAUDE.md, art picks); the backdrop's tint eases with the camera's row.
- The thermometer's hover adds the layer's name: `layer.home`, `layer.rime`, `layer.frost` in `logic/*.En.cs`, `*.Ru.cs`.
- The user flies B-1 and B-2 in creative and plain, then says yes. The ship PR carries the ADR `space-layers` (superseding
  temperature-gradients' afloat rule), the Crew, Debris and `f/backdrop` READMEs, `docs/concept.md`, `docs/glossary.md`.

## Determinism, saves, budget

- Inputs stay commands: `Enter(X, Y)` from the client, `Moved` from the host's physics, both clamped to `Reach`. Integers
  only; one floor helper; distances first compared by a box in whole cells, squares in `long` only inside it; `2·dy` and
  `x·Unit` stay in range up to `Reach`. Id order everywhere; `StacksSeen` in stack id order.
- Saves: three format steps (A-1 hero spots, A-2 pending drum bursts, A-4 creature memories), each with its migration test. `FloorStack.Cell` as
  `int?`, `StacksSeen` and `Piece.Layer` with initializers need none. Old saves keep their grid.
- Memory: a new ship world's grid-sized arrays shrink by 65%; nothing grows with distance flown. A layer lookup is a few
  comparisons per spawn and per temperature asked. The tint reads the camera's row each frame. A frame costs what is in view.

## Deliberately not handled

- `ember`, a hot belt below with magnetite: it needs space to be hot, a rock kind and planet gear.
- Mob clusters drifting through and their coordinates bought from the mafia; the worm guarding the upper layers; small craft.
- A cold suit for upper `frost`: a named gap, no item invented.
- Stretches, hazards or creatures of one layer; meteors, flares and lightning outside the grid.
- The chip drop tables: the chip session writes them, keyed on the ids above.
- Sleeping surfaces nobody is on; a floating origin in the client; a physics space per hero.
- Building, digging, liquids, air, cables and drones outside the grid; vessel worlds open to space.
- Motes or other per-layer particles: later, with their own pick.

## Open for the user

- The layers' Russian names for the hover (proposed: «Стоянка», «Иней», «Стужа»), and their tints, on the pick page.
- Every number in B-1, tuned in play.
