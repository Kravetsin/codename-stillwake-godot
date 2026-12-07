# Concept

A living document: what is decided about the game and what is still open. Technical decisions live in
[decisions/](decisions/).

## Pillars

- Raft in space: an always-moving ship salvages debris on its way. Within a place it only drifts: it
  is never steered or turned.
- Factorio-style automation turns salvage into production that grows and upgrades the ship.
- Side view: the ship is seen in cross-section.
- Online co-op for 4+ players, a hero each, in host-owned worlds.
- A meditative pace with real dangers.

## Decided

- **The arc:** a castaway, alone in a small fragment of a wrecked ship, drifts and survives on what
  floats by; sets up the first processes and builds floor upon floor, filling them with machines.
  The first stage ends with an engine and a radar. The radar finds what happens within its range —
  places and events; the ship stays where it is, and the crew flies there in its shuttle, up to four, a course set on the
  radar ([shuttle-flight](decisions/2026-11-16-shuttle-flight.md)), each place a world of its own opened for the
  visit and closed once everyone is home ([vessel-worlds](decisions/2026-11-09-vessel-worlds.md)). From then on the ship is improved
  and production automated, to bring the technology that fends off what is out there and reaches
  further places.
- **Places and their dangers:** the starting space is mild — debris, light meteors every few minutes
  that break a weak hull now and then, and now and then a random event such as a great cluster of
  debris or another wreck. Harder places bring their own dangers (see meteors below). As the crew gets further, the ship
  drifts through stretches of space, seen coming for three minutes: the ice belt, once the heated helmet is found, bitter cold
  and ice to mine; the contraband drift, once the railgun is, the mafia's crates that bring the catchers
  ([stretches-of-space](decisions/2026-11-15-stretches-of-space.md)).
- **No hand-holding:** no tutorial text and no highlighted "click here". The player learns by trying,
  picks their own path and pace; the world hints by colour, light and motion only.
- **Who:** a scavenger who was a slave aboard a ship, thin, in what was issued, a tracker still on the leg.
- **Start:** the hero is left alive in the torn-off scoop of a scavenger, and has to make it livable to
  survive: an iron room whose air the lifepod makes, a lock each way, the open hold on the left and on the right a
  landing where debris comes straight at them ([the-scoop](decisions/2026-10-31-the-scoop.md)); in the hold, under red lamps, the piles its last crew gathered reward the first axe ([hold-piles](decisions/2026-10-31-hold-piles.md)). The hero is a plain human, an exiled inventor: a lamp drone, a scanner and a throw reel are crafted gadgets, switched on in the bag and paid from the belt ([inventor-toys](decisions/2026-11-30-inventor-toys.md)). Everything is caught as debris: a furnace built of caught salvage burns
  planks from cargo crates and breathes its room's air, and smelts the rest into materials; a crate
  comes after, of planks and iron ([0016](decisions/0016-breathe-where-the-air-is.md),
  [0023](decisions/0023-a-furnace-burns-fuel.md)).
- **Space has no edge:** the wreck lies in the middle of a 1024×512 build zone, the only place the ship is built, and space
  goes on past it every way, there to fly out into ([0048](decisions/0048-a-big-world-a-build-zone-inside-it.md),
  [open-space](decisions/2026-12-07-open-space.md)).
- **Layers of space, colder and richer up:** above the ship space is split into layers hung at altitudes, `home` (Причал)
  by the ship, `rime` (Изморозь) some 320 rows above the hull, `frost` (Стужа) higher; the cold falls smoothly with
  height, so the gear a hero wears decides how far up it goes, and each layer's far wrecks are richer. A piece keeps the
  layer it spawned in. Space's look eases with the camera's height, the layer's name is in the thermometer's hover
  ([space-layers](decisions/2026-12-07-space-layers.md)).
- **Room is bought:** a hero starts with the hotbar and two rows of bag on the wrist ([inventor-toys](decisions/2026-11-30-inventor-toys.md)), and one belt slot. The black
  market sells more for credits, a slot at a time, for the whole crew ([upgrades](decisions/2026-10-30-room-upgrades.md)).
- **Things are learned by having them,** each player for themselves: a blueprint or craft is understood once that player has had one of each of its parts caught, made,
  taken apart, dug, felled or looted, and a craft once a machine making it stands
  too; known stays known, and a purchase is known to everyone ([own-knowledge](decisions/2026-11-21-own-knowledge.md)). The wreck knows nothing from its start: the first walls at the first chunk. A hologram holds a board that writes
  itself: a note for each thing this player found, threads to pale shapes of what is closest to done, each saying what it lacks; a note picked
  shows what it takes, where it is made and what it goes into ([the-board](decisions/2026-11-05-the-board.md)).
- **Salvage is sold** at the black market's terminal, the tablet's other page (M), from the first minute and from
  anywhere: what is priced in the bag and the crates sells at once, at prices that never fall and always pay more for
  what is refined. What things are worth is worked out from their recipes ([trade-and-tech](decisions/2026-10-30-trade-and-tech.md)).
  Credits buy only there: room, and what cannot be made. Every lot is open from the start, paid in credits and a few
  resources from the buyer's bag and crates ([terminal-market](decisions/2026-12-04-terminal-market.md)).
  A purchase drifts in along the lifepod hatch's row, to be caught or broken open: an upgrade a parcel, the rest a crate; gear
  is sold as items, again and again, and a confiscated container breaks into a random lot
  ([mafia-deliveries](decisions/2026-11-08-mafia-deliveries.md)).
  Every electric thing
  is built of circuits, and only those: the press, the crusher and the jetpack need none. Found circuits are rare, a rack
  drifting by now and then and two or three off each sentry on the derelicts; the rest are made at the circuit
  assembler of silicon and wire ([stamped-and-assembled](decisions/2026-10-29-stamped-and-assembled.md)). Silicon starts as asteroid ore: the crusher breaks it into iron ore, gravel and, one
  time in two, quartz, which the electric smelter melts into silicon; four gravel melt there into a glass; a planet's
  rock crushes into gravel, a quartz only one time in twelve ([the-crusher](decisions/2026-10-28-the-crusher.md)). The
  solar panel is built of solar cells, silicon and glass assembled with wire, and of a photosensitive panel nothing makes:
  the hold's cargo pile holds a world's only one, and its blueprint is sold on the black market for many credits
  ([black-market](decisions/2026-10-31-black-market.md), [hold-piles](decisions/2026-10-31-hold-piles.md), [trade-and-tech](decisions/2026-10-30-trade-and-tech.md),
  [0041](decisions/0041-wreckage-of-many-kinds-and-circuits.md),
  [photo-panel](decisions/2026-10-29-photo-panel.md)).
- **The lifepod,** as Subnautica's Lifepod 5, is the floor that is always there: built into the ship,
  never taken apart. Heroes are made at its hatch, at the start bare and after dying in what they wore,
  their air full; standing by it, a hero's air slowly fills with the pod's own, even in a ship open to space
  ([0028](decisions/0028-the-lifepod-and-crafting-by-machine-only.md)). It also makes its room's air as a first generator, with no power, so
  the room can always get it back ([the-scoop](decisions/2026-10-31-the-scoop.md)).
- **Suits are worn** and taken off, a helmet and a body mixed as the player likes: they hold no air, only
  add degrees of cold and heat to the bare body's ([chip-board](decisions/2026-12-06-chip-board.md)), −110° and +50° for the basic pair ([body-temperature](decisions/2026-11-18-body-temperature.md), [gear-roles](decisions/2026-11-21-gear-roles.md)); the basic ones free at the pod, more to come ([suits-are-worn](decisions/2026-10-27-suits-are-worn.md)). The
  heated helmet adds +50, made at the workbench round the basic one, good to −150° and so the ice belt's; the heat helmet and heat suit, of mica and alloy, stand +80° ([gear-roles](decisions/2026-11-21-gear-roles.md)).
  A canister breathed gives 20, then not another for 25 s. A hero has one satiety bar of 2500 kcal, draining 50 a minute;
  each food adds its kcal, and what a full bar cannot hold slows the drain by a quarter for up to ten minutes
  ([satiety-bar](decisions/2026-12-05-satiety-bar.md)). Food changes nothing else: what it once gave the body is to come back
  as biohack chips. At 0 a hero is hungry, as the pod prints it: running costs more air and work goes slower, shown by a sign. Rations are found in supply
  pods, rations and canned meat in drifting fridges and in derelicts' vending machines; a seed may be eaten as a snack.
  The farm grows fruit and glowberries; the galley, a range needing no power, cooks them with rations, meat, fat and
  water into five dishes, each filling more than what went in. Food of every kind sells at the terminal.
- **The chip board** ([chip-board](decisions/2026-12-06-chip-board.md)), each hero's processor, opens on V. Broken wreckage drops chips into its storage; seated on
  the air, charge and satiety branches, each fed by a core, they change how much air the hero holds (45 at the start, the
  lungs' 55 less the seals'), how fast it runs and how fast it gets hungry. Living chips laid beside one amplify or muffle
  it. The organs, lungs, battery and stomach, are chips too: left without a core, the hero cannot breathe, power gear or
  eat. The overseers' keepers and seals hold the rest of the processor, their debuffs fixed for now. A regen chip turns
  belt charge into air, a unit a breath at most.
- **Parts are made by machines only,** as in Subnautica and RimWorld: wire of scrap; plates, gears and
  tubes of iron, which any furnace also smelts of four scrap, at a loss ([scrap-to-iron](decisions/2026-11-08-scrap-to-iron.md)); and of those parts a rotor (a gear and wire), a frame (plates) and a coil (wire). A
  recipe shows what a thing is made of: the harpoon is a tube and its line of wire
  ([0046](decisions/0046-recipes-show-what-a-thing-is-made-of.md), [first-hour-pace](decisions/2026-10-31-first-hour-pace.md)). The pod's
  Fabricator, opened with E under the inventory, where every machine opens ([0058](decisions/0058-one-place-for-every-machine-window.md)), gives only the suit and the
  screwdriver. The first bench is the workbench, built of raw salvage as the furnace is: no power, a fifth of full speed, a
  queue the crew shares, paid when queued, made one at a time into its outputs; it makes the basic parts and the first tools
  ([the-workbench](decisions/2026-10-28-the-workbench.md)). Most builds cost parts, so the furnace feeds the workbench
  before it feeds the hull. Machines for parts the player builds are
  powered, faster and with longer queues: the Former first, a press that alone stamps frames, motors, soil and the
  nozzle, and presses the parts at five times the
  pod's speed; then the electric smelter, twice the furnace's speed and hotter: what needs more heat than
  a machine has goes in, and the machine shows it is too cold, cold blue, rather than refusing it; then the
  circuit assembler, circuits of silicon and wire and solar cells of silicon, glass and wire
  ([0057](decisions/0057-stations-one-model-for-every-crafting-machine.md)).
- **The farm** grows what the ship burns: seeds come from supply pods, one or two in every other pod, and from
  soil clods, earth torn from some ship's farm drifting by now and then with a sprout, broken into one to three
  seeds and a little soil; soil is pressed at the Former of gravel and planks; a grow capsule, a glass capsule on a base built of soil, glass, a frame,
  a circuit and wire, grows a planted seed under its pink lamp on power in eight minutes, the plant rising through
  four pictures, into 4 fruit, eaten raw or crushed into biomass, either way its seed back one time in 5, so the farm
  slowly eats its seeds and salvage refills them; a planet's spores grow the same way into 3 glowberries, 1.1 spores back on average, a farm that keeps itself.
  Biomass ferments into biofuel at the fermenter, a powered vat of the capsule's parts and the only way to biofuel: the
  fuel the drop pod burns going down and the engine will burn on the first jump
  ([0060](decisions/0060-the-farm-a-grow-capsule-is-a-fed-station.md), [the-power-chain](decisions/2026-11-06-the-power-chain.md)).
- **The engine** is the last thing built, of a planet's parts: a nozzle of the ruins' alloy and copper, a fuel pump round a
  motor of the deepest magnetite, an igniter of a crystal. It stands at the stern, its nozzle out through the hull into
  space, its tank taking biofuel alone, cabled to power; it does not fire yet, the jump to come
  ([the-engine-through-the-hull](decisions/2026-10-25-the-engine-through-the-hull.md)).
- **Spacewalks:** on a tether from the hull at first, swimming slowly; an oxygen jetpack worn on the back
  frees the hero from it, its thrust paid in the suit's air, and canisters breathed refill the suit
  ([0047](decisions/0047-equipment-the-jetpack-and-the-slower-swim.md)).
- **Catching:** by hand on the tether, within reach; farther out, a hand harpoon made at the Fabricator
  shoots a rod on a line up to 20 cells into a piece, small or a wreck, and the left button held winds the rope in,
  the piece swinging and knocking others aside, to catch with E or chop with the axe; it fires again 5 s after its shot
  ([0044](decisions/0044-the-harpoon-reels-a-piece-to-a-point.md), [debris-host-physics](decisions/2026-11-23-debris-host-physics.md)). Shot into a wall it pulls the hero there, and hanging it
  fires on once reloaded; a grappling gun made of ship parts grips only walls, pulls at once and fast and reloads in a second,
  so a hero climbs out of a planet's deep shot by shot ([grapple-climbs](decisions/2026-11-07-grapple-climbs.md)); a net hung on the bow holds ten small pieces drifting into
  it till a hero empties it with E ([the-debris-net](decisions/2026-11-03-debris-net.md)).
- **Wreckage** drifts among the small debris, too big to catch: a hull section, a cargo container,
  a machine block, an electronics rack, oxygen tanks, a shield slab and, rarely, a soil clod, each broken with the fire axe
  into what its picture shows it holds, floating where it was
  ([0034](decisions/0034-wreckage-and-the-axe.md), [0041](decisions/0041-wreckage-of-many-kinds-and-circuits.md)).
- **Death** is a suit run dry, or a body frozen or overheated: the hero wakes at the pod with its tools, its jetpack and its batteries, and
  everything else it carried lies where it fell, a body in its suit with a beacon blinking, pointed at from the
  screen's edge. Anyone may pick it up, as any stack; out in space it drifts with the rest and leaves the world
  at its edge, and wherever it is, it is gone ten minutes after the death
  ([0061](decisions/0061-death-leaves-a-body.md)).
- **Dangers:** yes — the game can hurt you: the cold and the vacuum, lava, grazers that ram when struck, and sentries on
  the far field's derelicts, which pounce at a hero near and strike one farther with an arc of static, aimed a moment
  before, at once; at the bottom of each spire, two guards that fly fists first at a hero, stick where they land, and fall with
  the shard, so a hero kills them for circuits or takes the shard and leaves; and breakers, the dead fleet's service machines
  asleep in nests on far wrecks, that wake in packs to take a hero apart and are there to be mown down
  ([companion-fights](decisions/2026-11-22-companion-fights.md)). Which others is open.
- **Temperature:** every place has one in degrees: space −100° by the ship, colder only with height above it (−150° in `rime`, −220° in `frost` and falling on) and with depth below it into the
  deep, an aired room +20°, a planet smoothly by its depth, the first one mild on its surface and cold in its caves
  ([temperature-gradients](decisions/2026-11-14-temperature-gradients.md), [space-layers](decisions/2026-12-07-space-layers.md), [mild-surface](decisions/2026-11-18-mild-surface.md)).
  A suit withstands down to its limit and up to its high, the cape adds 5°. Past either the hero's own body cools from 37° or
  heats, slowing it on foot and at its tools, and at 28° or 42° it dies after a last breath: how far a hero goes from the
  ship is its suit's to decide, not its air's ([body-temperature](decisions/2026-11-18-body-temperature.md)). The HUD shows
  the body to a tenth on a dial beside the charge's and the satiety's ([hud-dials](decisions/2026-11-18-hud-dials.md)).
- **Night on a planet:** a day of twenty minutes, the last six of them night. At night the open sky is 20° colder: a bare hero with no
  back wall behind feels it; caves, tunnels and back walls shelter. Dusk dims the light a minute before, and the dark is lit
  by the hero's lamp drone ([inventor-toys](decisions/2026-11-30-inventor-toys.md), [night-chills](decisions/2026-11-07-night-chills.md)); the sun crosses the sky by the hour
  ([moving-sun](decisions/2026-11-18-moving-sun.md)). Storms come: the dust's grit grinds a suit's air out in the open, the
  rain's lightning strikes every 12–18 s ([mild-surface](decisions/2026-11-18-mild-surface.md)).
- **Hunting:** a planet's grazers, met in small herds of one kind, drop what they are made of, by their size: biomass, now and then a seed, hide and fat;
  sentries, scrap. Fat burns twice as long as a plank, or ferments into biofuel as biomass does, so hunting
  fuels the ship; hide goes with the ruins' cloth into the cape, which spares a fifth of blows and adds 5° against the cold. Both are a
  planet's, so nothing needed before the first landing is made of them.
- **Fighting:** the axe and the drill up close; with the reel switched on, the right button throws the axe, the
  sledgehammer or the spear and hauls it back on its thread ([inventor-toys](decisions/2026-11-30-inventor-toys.md)); almost at the start, the nailer, made at the Fabricator, firing
  nails of a scrap each, made ten at a time, a burst while held ([nailer-auto](decisions/2026-11-23-nailer-auto.md)), arcing under a planet's gravity, straight in space, breaking wrecks and blocks as it hits; a hit is
  the gun's damage and its projectile's added, so guns to come fire the same nails their own way
  ([shots-are-the-sims](decisions/2026-10-26-shots-are-the-sims.md)).
- **Salvage tools,** made at the workbench past the axe and the drill: the angle grinder, three times the drill on wrecks and
  near useless on walls; the spear, a little past the axe; the sledgehammer, a blow every 1.8 s that breaks a light wreck
  outright; and the plasma cutter, bought on the black market, cutting wrecks only and drawing half again their loot
  by its share of the cutting ([salvage-tools](decisions/2026-11-04-salvage-tools.md)).
- **Time runs only while the game runs.** Nothing happens offline and there is no offline progress,
  unlike the Factory in Tossit.
- **Characters** are assembled from parts with simple keyframed movement; the parts exist mainly for
  customization ([0003](decisions/0003-character-rig.md)).
- **Pixel art,** a pixel of art a pixel of the world, eight to a cell (0104; drawn at sixteen till redrawn), on trial until the team
  settles the style: doors, pipes and machines are tiles and pictures (first drawn as text in the
  TypeScript prototype, now PNGs in `game/art`); a wall is cut from its material's one picture where it stands, so walls
  side by side make one surface; the hero's parts are pictures too, moved and turned smoothly by
  its rig.
- **Look: simple textures carried by light.** Light also tells the ship's state: an unpowered room is
  dark but for light drones, a venting room flashes red, starlight comes in through windows.
- **Oxygen works like a power grid.** It comes as liquid: canisters are poured into tanks, and a powered
  vaporizer turns the liquid of the tanks piped to its input into air for the vents piped to its output
  ([liquid-oxygen](decisions/2026-10-30-liquid-oxygen.md)); canisters are salvaged, not made
  ([no-ice-canister](decisions/2026-11-06-no-ice-canister.md)); only the lifepod makes its air from nothing. A room is a space
  closed by walls and closed doors around it and back walls behind it, recomputed only when something is built, broken
  or a door moves. **Air is a bubble round each source** ([air bubbles](decisions/2026-11-05-air-bubbles.md)): a working
  vent holds as many cells round itself as its vaporizers' making pays the leak of, more behind good walls, fewer behind
  leaky ones, the far edge going first ([0011](decisions/0011-air-lies-around-the-vents.md)). Each cell leaks through what
  it touches, its back wall and the hull beside it, each as its material decides
  ([0020](decisions/0020-walls-of-materials-front-and-back.md)). Open doors pass air, closed ones stop it: opened onto an empty
  room, a bubble grows on through the door; a room shut off with no vent of its own loses its air. Air never jumps: a
  few cells a beat, it flows toward the vents, the farthest going first. A hero breathes room air standing in it, and the
  suit refills there; a breath costs the vaporizers' stores, never a cell. Drones fly in any room holding air.
  A breach, or a way to space through open doors, makes a room vent: its air goes and its network drains fast until a
  valve cuts it off or the hole is patched. Without air a hero breathes from the suit tank.
- **Power runs on cables** laid point to point between machines and anchors, hanging inside the
  ship and taut out in space; a network short of power slows everything on it alike. Solar panels
  work only under the stars, out in space with no back wall behind them ([0043](decisions/0043-a-solar-panel-needs-the-stars.md)); the oxygen vaporizer is the first thing that needs power
  ([0017](decisions/0017-power-runs-on-cables.md)). The first power the player builds is the burner
  generator, of plates, gears, a rotor and wire: the furnace's fire turning a flywheel, it burns
  planks and breathes its room's air, and makes power while it burns, wherever it stands
  ([0045](decisions/0045-a-burner-generator-shares-the-furnaces-fire.md)). At the planet stage, round a planet's fuel pump,
  the biofuel generator burns biofuel alone for well over twice the burner's power, its fuel the fermenter's
  ([the-power-chain](decisions/2026-11-06-the-power-chain.md)).
- **Building is cell by cell, in layers.** Structure: hull walls of different materials, floors,
  ladders, doors, airlocks. Back walls, of the same materials: behind every cell of a room, or it is
  open to space.
  A cell is 8 px; doors are built of 2×2 segments, hatches of 2×1 ([0104](decisions/0104-the-cell-is-8-px.md)).
  Networks: pipes and cables are straight spans between joints, pegs and machines' ports, laid at
  once and passing through walls ([0109](decisions/0109-pipes-are-spans.md)). Machines stand on floors. Materials either
  armour or seal, never both ([wall-roles](decisions/2026-10-29-wall-roles.md)): metal and laid stone stand up to
  meteors and leak at their seams, glass, mica and hide seal and give way, so a hull is built in layers.
  The plan (B) works on one layer at a time, the front or the back walls, switched with the middle button: the
  left button plans, the right marks for taking apart ([0110](decisions/0110-the-plan-has-a-focused-layer.md)). With it put away, the screwdriver held on a plan
  builds it by hand, putting in an item from the hero's pockets as each part of the work begins,
  and the pale plan turns into the real thing a part at a time, bottom up, a floor or a pipe from the
  left ([0063](decisions/0063-blueprints-are-paid-a-part-at-a-time.md)). Run out and the work stops
  where it is. Crafted tools will build faster than bare hands; drones come later.
- **The screen speaks without words.** What is always on screen shows the ship's state by colour
  and motion: a room losing air pulses red, pipes carrying oxygen glow, a low suit reddens the
  screen's edges, air escaping through the hull is seen leaving. Text is on demand, in overlays and by
  the pointer.
- **Light comes from sources, air has a view of its own.** Lamps on the power network, light drones
  and starlight through windows light the ship; a dark room means no light, never no air. Air is
  seen in its own view, as in Oxygen Not Included: the air overlay, cell by cell.
- **Meteors belong to places.** Each place throws meteors of some power at the hull from the side the
  drift comes from, seen flying in a moment before they strike; a hull cell breaks only if the power
  reaches its material's strength, and its blast tears on through the walls round it and behind until
  they soak it up: a strong outer layer spares what lies inside. The starting space throws light ones
  every few minutes from a quarter of an hour in, a cell of scrap or a few, iron almost never, till a hero
  has landed; then stronger ones, scrap torn in swathes, iron seldom, concrete never. The player patches
  the hole with what they have, a scrap wall of a raw chunk at the least, so repair is a steady cost
  ([weak-meteors-till-landing](decisions/2026-10-29-weak-meteors-till-landing.md)). Harder places, such as the rings round
  a planet, throw stronger ones, which asks for a better hull (hull-meteors, meteor-wave).
- **Magnetic flares break machines.** Once the player can build an oxygen generator, an aurora spreads across the sky
  every 8 to 15 minutes, lamps flicker and cables glow; then a flash, and a tenth to three tenths of the electric
  machines on the networks stop where they stand, cables and all. Held with the screwdriver, each is repaired for the
  work alone, and a wrench over it says so ([free-repair](decisions/2026-10-30-free-repair.md)). Fuses and
  shielded walls will protect them later.

## Open

- Which dangers besides meteors and flares, how often, how they are telegraphed; a peaceful mode as in Raft?
  Directions so far: enemies living in other wrecks, pirate raids.
- What the engine is for.
- How resources move between machines: belts, drones, or hired crew carrying them. In side view
  this shapes the ship's layout; carrying by hand comes first, so automation is felt as relief.
- Co-op start: one shared wreck, or separate wrecks that dock later?
- Art direction: style and mood; where sprites and character parts come from (drawn or rendered from
  3D).
- Which customization is cosmetic and which comes with equipment.
- What else catches: drones, catching on their own or emptying the nets?
- Planets: landing as in Starbound, for new resources and maybe growing plants; what it gives and how
  it works.
- Parallel activities for 4+ players on one ship.
