# Crew

## Files

| File | Purpose |
| --- | --- |
| `Crew.cs` | The module. |
| `Fuzz.cs` | Commands drawn. |
| `Harm.cs` | `Harm`, what hurt. |
| `Signal.cs` | `Signal`, a tracker's. |
| `State.cs` | `Hero`, `CrewState`. |

Heroes: where (as each client says), breathing, passing out.

- **Depends on:** `Atmosphere` (`Breathe`, `AiredAt`); `Grid` (`Width`, `Height`, `Zone`, `WallAt`, `BackAt`, `MachineAt`); `Items` (`Equipped`, `WornIn`,
  `ShortOf`, `Creative`; ops `Take`, `Drain`, `StopRunning`, `LeaveBody`, `Kit`, `GiveOrDrop`); `Players` (`Worn`, ops); `Sky` (`Now`); `Chips` (`TotalsOf`, `On`, `KeystoneOf`).
- **State** (`CrewState`, all saved): `Spawn` — the first lifepod's hatch (`Content.Crew.PodHatch`), else the
  first `S`, else cell 0; `Pod` — its top-left or null (`Fixed`); `Clock`; `Heroes` — by peer id, in id
  order.

## Rules

- **Air** (air-segments, chip-board): `Hero.Air`, "the suit", in parts (`PartsOf`): the lungs (`Crew.Lungs`), then the chips'
  air total (`AirPart.Chips`), capacity never under `Chips.AirFloor`; spent last first, a part gone taking its fill (`Shape`).
  Helmets and bodies hold no air, only degrees. Recut first each tick, awake.
- **The chips** (chip-board): `SituationOf(peer)` (running, vacuum, planet, low air, hungry) goes to `Chips`; `ChipsOf` its
  totals. Dark lungs: air 0 and the last breath runs anywhere, by the pod and aired rooms too. Dark
  stomach: the bar drains. `RunOf` = `max(Chips.RunFloor, 1000 + 10 × Run)`‰, the client's speed.
- **Enter and report**: `Enter(X, Y)` puts the sender's hero at that spot (`Hero.At`; open-space), clamped to
  `Space.Reach` past the grid, made full (bare, empty on a peer's first) if none. Sent on a new room or air side,
  each `Crew.ReportEvery` ticks off its spot, `ReportThreatened` threatened.
- **The breath**: every `Crew.BreathEvery` ticks, in id order, each awake hero breathes: by
  the pod (`ByPod`) up to `Crew.PodRefill` of its endless air, then `Breathe` the rest of a unit (only on the grid) and `FillOf(capacity)` for
  the suit, which pays any shortfall.
- **Thin air** (0076): `ThinAir` n: the suit pays the shortfall each n-th breath in full, exertion too; off the
  beat `Owed` moves only where air covers it.
- **Colours, looks, skins** (looks-are-printed, hero-skins), `Players`': a hero coming in wears the first unworn of
  `Crew.Colours`, else the least worn; a peer's first gets the kit. `PickColour` a free
  colour; `ChooseLook` the next print's; `ChooseSkins` worn at once.
- **Leave** (a peer gone): the hero goes, colour freed, tool stopped, inventory kept.
- **Surfaces** (`ICarries`): `Depart` gives up the `Hero`, `Arrive` takes it at a spot (clamped) or the spawn.
- **Exertion:** `Exert(On)`, sent running or on a wheel: a breath costs `Crew.Exerted`.
- **The jetpack**: `Thrust(On)`, sent as thrust changes; awake, thrusting pays a unit a
  `Jetpack.TicksPerUnit` ticks, before the breath; cleared with no jetpack, on a planet or out.
- **The regen chip** (chip-board): a fed chip with `Regen` gives back up to its total a breath, after the thin-air clamp,
  `Chips.RegenCost` power-ticks a unit, after any tool.
- **A canister** (food-and-the-body): `Refill` takes one, adds `Crew.CanisterRefill` up to capacity,
  sets `CanisterIn` to `Crew.CanisterCooldown`, counted down; creative neither takes nor cools.
- **Satiety** (satiety-bar): `Hero.Satiety`, kcal up to `Diet.Capacity`, loses 1 each `IntervalOf` ticks of `Clock` (`DrainEvery`,
  `SlowEvery` while `Hero.Surplus` lasts; shortened by the chips' `Hunger` %, rounded down, never under `ShortestDrain`),
  awake; creative holds it full. `Eat(Item)` adds `Kcal`; past a full bar each kcal is `SurplusTicks` of `Surplus`, up to
  `SurplusMost`. A fruit rolls its `Byproducts`. A print wakes at 0. Hungry (0, awake):
  a sprint costs `HungrySprint`, thousandths to `Owed`; `Works` (Building's `Work`) adds `Work`, hungry `HungryWork`, to
  `Worked`, returning whole ticks.
- **The last breath** (the-last-breath): air run dry starts `Hero.Gasp` at `Crew.LastBreath`, counted down; air back (regen too) ends it, a covered breath only with no grit or lava. Lava, shocks and blows past the air cut `Crew.LastBreathPerUnit` a unit; running, thrust nothing.
- **Passing out is death**: a spent last breath puts it out `Crew.PassOut` ticks (tool stopped), then made at the spawn, full, dressed, hungry; `LeaveBody` leaves all but gear where it fell. It clears the air, `CanisterIn`, `Satiety`, `Surplus`, `Owed`, `Worked`.
- **Degrees** (temperature-gradients, body-temperature, space-layers): `TemperatureAt(spot)`: `Room`
  aired, afloat by altitude up the layers and by the field down, a vessel's by its field, a planet's by depth, `Deep` off a
  closed grid, the open sky `Chill` colder. `Felt` under `LowOf`, `Heat` over `HighOf` (`Bare*` + helmet's + suit's,
  gear-roles; `Cape.Warmth` lower) cost no air: they move the client's body; its death is `Succumb`. `PaceAt`, `GritAt`: a
  storm's `Pace`, `Grit` there, unaired; grit paid from the suit after the regen chip (mild-surface).
- **Lava burns**: lava at the spot or `Lava.Reach` rows under (`Burns`) costs the suit `Lava.Burn` more a breath.
- **A shock** (`Shock`), **a blow** (`Blow`, Creatures') take an awake hero's air, then its last breath; none in
  creative. Hurts (hurts-are-shown), lava too: `Hero.Hurts` counts, `Hero.Hurt` the last's `Harm`.
- **The cape** (the-cape-is-worn) spares `Cape.Guard`‰ of a blow, the rest in `Hero.Spared`; blows land before
  the breath.
- **One breath** (keystone-socket, `KeystoneOf`): air held at `Keystones.OneBreathAir` 1, one lungs part, whatever the lungs and
  chips: no breath, thrust, grit or regen moves it, no room or pod gives to it, a canister is `suitFull`, a last breath
  ends, low air is never true. Any hurt passes the hero out that tick (a blow the cape spares whole does not land).
  Taken out, 1 unit is kept.
- **The wanted meter** (catcher-loot): `Loot` adds `Market.WorthOf` to an awake, not creative hero's
  `Wanted` up to `Need` (drawn at 0); afloat, not full, drains `Wanted.Drain` a breath in `Wanted.Belt`. Filled,
  `Coming` counts `Wanted.ComingLeast..Most` breaths down. `SignalOf`: `Calm`, `Coming`, `Hunted`. `CallOff` empties it (out,
  departing, a hunt's end); `Track` (dev).
- **Creative mode** (`Items`): air fills each tick, awake, whatever is dark. **Order:** after `Atmosphere`, `Sky`, in simulation.

## API

- **Queries** (`ICrewQueries`): `Spawn`; `ByPod`; `CapacityOf`, `PartsOf`, `SituationOf`, `ChipsOf`, `RunOf`; `Hungry`; `TemperatureAt`, `LayerAt`, `PaceAt`, `LowOf`, `Felt`, `HighOf`, `Heat`, `OpenSky`;
  `SuccumbProblem`; `SignalOf`, `Hunted`; `HeroOf` or null; `Heroes`, live, by id. On the module: `Burns`, `GritAt`, `RefillProblem`, `EatProblem`, the client's checks.
- **Commands** (refused `crew.<why>`, or `items.notEnough`): `Enter(X, Y)`, `ChooseLook(Look)`, `ChooseSkins(Ids)`: never;
  `PickColour(Colour)`: `noHero`, `noSuchColour`, `colourTaken`; `Leave`, `Exert(On)`, `Track`: `noHero`; `Thrust(On)`: `noHero`,
  `noJetpack`; `Refill`: `noHero`/out, `noLungs`, `suitFull`, `canisterCooling`; `Eat(Item)`: `noHero`/out, `notFood`, `noStomach`;
  `Succumb`: `noHero`/out/creative. **Ops** (`ICrewOps`): `Shock`, `Blow`, `Loot`, `CallOff`, `Works`.
- **Fuzz:** every command, refusal; `Enter` off grid.

## Invariants

- Air holds within 0 and capacity, a last breath runs only with none, awake (`SuitsTests`, `FieldTests`); exactly 1
  under One breath (`KeystonesTests`).
- A seat's hero is on its surface (`World.SurfaceOf`) and no other (`SurfacesTests`).
- `Satiety` within 0 and `Diet.Capacity`, `Surplus` within 0 and `Diet.SurplusMost`; hungry is an empty bar, awake (`SatietyTests`).

## Deliberately not handled

- A `Move` or `Drop` landing while out meets emptied slots: moves what is left, or is refused.
- The sim trusts the client's spot (grit, lava a second late) and its body: no check of a `Succumb` or slowness.
- Peer ids are saved: after a load whoever joins a slot is its hero; heroes of peers gone stay.
- A podless spawn in vacuum passes a hero out over and over.
