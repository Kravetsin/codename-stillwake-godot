# One satiety bar in kcal, no food buffs

- Status: accepted; supersedes [food-tuning](2026-11-15-food-tuning.md); supersedes [food-and-the-body](2026-11-12-food-and-the-body.md)'s
  meal slots and the body's rates, and [food-and-gear-cards](2026-11-14-food-and-gear-cards.md)' food rows
- Date: 2026-12-05

## Context

A hero held three timed meals, each giving the body rates (calm, deep, work, lungs): food was a loadout puzzle, and how fed a
hero was could not be read at a glance. The build board being designed (a client toy, `toy/triangle`) gives the body its
bonuses as biohack chips, so the user moved the dishes' buffs there and asked for one plain bar first, ahead of the board.

## Decision

- **One bar per hero**, `Hero.Satiety`, in kcal up to `Diet.Capacity` 2500. A food adds its `Kcal` (real-ish: a ration 500,
  a stew 800, a fruit 150). The user chose kcal over abstract points: the numbers mean something without learning.
- **It drains** 1 kcal every `Diet.DrainEvery` 24 ticks of Crew's clock: 50 a minute, a full bar in 50 minutes. One query,
  `IntervalOf`, sets the pace: a chip will change the drain there and nowhere else.
- **Eating past a full bar** is never refused. The user found losing the excess outright too harsh: each kcal past the top
  becomes `Diet.SurplusTicks` 10 ticks (2 kcal a second) of drain every `Diet.SlowEvery` 32 ticks, 25% slower, up to
  `Diet.SurplusMost`, ten minutes; food past that adds nothing. The user asked for both the short rate and the cap after a
  first try at 25 minutes per 50 points felt endless.
- **Hungry** is an empty bar, awake; its costs stay (`Diet.HungrySprint`, `Diet.HungryWork`). A print wakes at 0. Creative
  holds the bar full.
- **Gone:** the meals' rates (no calm cut of a breath, no work bonus, a canister always `Crew.CanisterRefill`, no food part
  of the air), the purge (nothing to swap), and the stimulant: meant as a consumable that strengthens every biohack chip and
  speeds the drain, it waits for the board.
- **The HUD**: the meal dials and the hunger dial give way to one dial, the pick «Кольцо»: a wheat ring filling clockwise over
  a dark-brown track, hunger's sign inside, the kcal under it; a thin cream arc outside while a surplus lasts, its share of
  ten minutes; hungry, the ring empty and breathing ochre. Its tip says the kcal, the slowed drain's time left, hunger's costs.
- **Cards** say only `+N kcal`: minutes would lie once chips change the drain.

## Consequences

- `World.SaveFormat` 77: meals, purges, a food part of the air and stim stacks are dropped; old heroes load hungry.
- The galley's dishes differ only in how much they fill until chips arrive.
- Running and resting drain alike; a hero who eats fifty rations gets ten minutes of slow drain and no more.
