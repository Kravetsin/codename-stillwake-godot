# Satiety: one bar in kcal

## Problem

A hero holds three timed meals, each with buffs and a refresh window: food is a loadout puzzle, and how fed the hero is
cannot be read at a glance. The user wants one kcal bar and no buffs; the buffs come back later as biohack chips on the
build board (a client toy on `toy/triangle` today), so the drain is one place a chip can change.

## Player experience

1. A printed hero wakes with an empty bar, the hunger sign lit.
2. RMB on a ration in the hotbar: +500 kcal, the bar fills, hunger goes dark.
3. The bar drains, 50 kcal a minute.
4. A stew at a full bar wastes nothing outright: the excess becomes time of slower drain, and the gauge shows it.
5. At 0 the hero is hungry again: running costs more air, work is slower.

## Rules

Confirmed with the user unless marked **[proposed]**.

- One bar per hero, in kcal, up to `Diet.Capacity` 2500 **[proposed]**. Eating adds the food's kcal.
- It drains 1 kcal every `Diet.DrainEvery` 24 ticks: 50 kcal a minute, a full bar 50 min **[proposed]**.
- Overfill: the bar fills to capacity; each kcal of excess is `Diet.SurplusTicks` 10 ticks (2 kcal a second) of drain
  every `Diet.SlowEvery` 32 ticks instead of 24 (25% slower). More excess adds to the time left **[proposed]**; it counts
  down every tick, the bar at 0 too. A full bar never refuses food.
- Hungry: the bar at 0, awake, not creative. The penalties stay: `Diet.HungrySprint`, `Diet.HungryWork`.
- Fed work is `Diet.Work`, a breath `Diet.Rest`/`Sprint`, a canister `Crew.CanisterRefill`: no food bonus anywhere.
- A print starts at 0, hungry. Creative holds the bar full **[proposed]**.
- Fruit still rolls its byproducts when eaten.
- Removed: the meals' rates (calm, deep, work, lungs), the food part of the air, the purge (command, hold-spot, retching),
  and the stimulant (sale, research, loot, item). The stim returns with the board as a biohack consumable.
- Food cards say only `+N kcal`.

kcal per food **[proposed]**: seed 150, fruit 150, glowberry 100, ration 500, canned meat 450, porridge 600, hash 700,
broth 300, roast 900, stew 800.

## Approach

Crew owns it, as it owns meals today. `Hero` gets two saved fields with public getters, nothing derived:

- `Satiety` — kcal, 0..`Diet.Capacity`;
- `Surplus` — ticks of slowed drain left.

`Meal`, `Eaten`, `Purges` go.

**Eat** is refused only with `crew.noHero` (none, or out), `crew.notFood`, `items.notEnough`. It takes one item, adds
`min(kcal, room)`, and adds `excess × SurplusTicks` to `Surplus`.

**Digest**, in Crew's simulation system in place of the meal countdown, for each awake hero in id order:
- creative: the bar full;
- at 0: nothing accrues;
- else on `Clock % IntervalOf(hero) == 0` it loses 1 kcal: `DrainEvery`, or `SlowEvery` while `Surplus > 0`;
- `Surplus` counts down a tick. `IntervalOf` is the one place a chip will change the drain.

`Hungry`, `BreathCost`, `Works` test `Satiety == 0`. Passing out zeroes both fields. The air layout loses
`AirPart.Food`. `RatesOf`, `PurgeProblem`, the refusals `crew.sameFood`, `crew.mealsFull`, `crew.noMeals` go. The client
reads `HeroOf(id).Satiety`, `.Surplus` and `Hungry`.

**Client.** One satiety gauge replaces the meal dials and the purge/hunger dial in the vitals row: the fill, the hungry
state, a slowed-drain mark while `Surplus > 0`. By the pointer: kcal / capacity and hunger's costs. Its look is a pick.

## Determinism and co-op

Input enters only through `Eat`. All integers, timed by Crew's saved `Clock` as the breath is; when the interval switches
at most 1 kcal lands a tick early or late. The counters are the hero's, so they cross surfaces with it and reach a late joiner in the snapshot.

## Saves

`SaveFormat` 76 → 77, its step drops `meals`, `purges`, a `food` part of a hero's `shape`, and every `stim` stack.

## Deliberately not handled

- Surplus has no cap: 50 rations eaten give hours of slow drain, and cost 50 rations.
- Running and resting drain alike; chips come later.
- Old saves load hungry, their meals dropped: saves break at release.
- A stim delivery in flight at load arrives empty: dev saves only.
- Food buffs, chips, the stimulant's return, feeding another hero.

## Steps

1. Content: `Diet` (`Capacity`, `DrainEvery`, `SlowEvery`, `SurplusTicks`), `Food(Id, Kcal)`; `Rates`, `Caps`, `Meals`,
   `RefreshWithin` and the stim out of `Foods`, `Items`, `Market`, `Research`, `Debris`.
2. Crew: `Hero.Satiety`, `Surplus`; `Eat`, the drain, `Hungry`, `BreathCost`, `Works`, `RefillOf`, the air layout, pass
   out; `Purge` out; `Fuzz`.
3. Save step 76 → 77 in `Migrations`.
4. Tests: `SatietyTests` (one per rule and refusal; the invariant 0 ≤ satiety ≤ capacity proven to bite) in place of
   `MealsTests`; the others that named meals, rates or the stim fixed.
5. Client: a stand-in gauge in place of `MealSlots`, food cards `+N kcal`, the purge and retching out, i18n En/Ru.
6. A pick page for the gauge's look; the pick replaces the stand-in.
