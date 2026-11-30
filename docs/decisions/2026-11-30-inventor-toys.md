# The inventor's toys: a lamp drone, a scanner and a reel, switched on in the bag

- Status: accepted; supersedes [drone-companion](2026-11-21-drone-companion.md), [drone-frame](2026-11-21-drone-frame.md),
  [drone-lessons](2026-11-21-drone-lessons.md), [drone-meeting](2026-11-21-drone-meeting.md), [drone-motion](2026-11-21-drone-motion.md),
  [drone-windows](2026-11-21-drone-windows.md), [find-scan](2026-11-21-find-scan.md), [light-drone](2026-11-21-light-drone.md),
  [drone-spring](2026-11-22-drone-spring.md), [drone-thoughts](2026-11-22-drone-thoughts.md), [drone-tow](2026-11-22-drone-tow.md),
  [form-vision](2026-11-22-form-vision.md),
  [drone-abilities](2026-11-27-drone-abilities.md); supersedes in part [drone-threads](2026-11-21-drone-threads.md) and
  [thread-icons](2026-11-21-thread-icons.md) (no drone and no wheels; the ember icons, keys and scan dots stand),
  [scan-form](2026-11-21-scan-form.md) (no reticle; the dots come and go in place), [companion-fights](2026-11-22-companion-fights.md)
  (the throw is the reel's), [drone-colour](2026-11-22-drone-colour.md) (no drone burns; the eight suit colours stand) and
  [food-and-gear-cards](2026-11-14-food-and-gear-cards.md) (food's coral)
- Date: 2026-11-30

## Context

The hero's lamp, scanner and throw came from an alien drone, met in a vision, taught by lessons and paired once. Every function
grew onto it, and its look read as a living vine rather than a machine. In a game about engineering the user wants the hero to be
a plain human, an exiled inventor, each job done by a device made for it, paid from the same belt as power tools.

## Decision

- **No companion.** The drone, its core, meeting, lessons, forms, wheel, windows and tow are removed. A new world starts in the
  old wreck with no alien core; the bag is on the wrist screen and every tablet window opens from the first second.
- **Toys** are items listed in `Spec.Toys` (`sim/Content/Toys.cs`): the lamp drone (`lightDrone`), the helmet scanner and the
  throw reel. They are gear crafted at the workbench and learned by the usual rule. Each carries the `Draw` tools have, in
  thousandths of a power-tick a tick for every runner: lamp 150, scanner 200, reel 50; tools' draws were multiplied by 1000.
- **Switched on in the bag.** A right-click on a toy in the hero's own slots sends `Run(item, on)`; any number may be on. Refused
  with `items.notCarried` or `items.flat`. Toys pay after the held tool through the same `Drain`; when the belt cannot pay a
  tick, all of that hero's toys go off and stay off until switched on again. Leaving the own slots, passing out or leaving the
  world switches a toy off. Creative pays nothing. The only query is `ToysOn(peer)`.
- **On screen:** a toy that is on is framed in its slot's turquoise; the energy dial grows an arc per toy on, a click on one
  switches it off. The lamp drone, «Латунный шар», hovers by the head and lights where the hero looks. The scanner, three green
  lenses on the helmet's cheek, shows a wreck's hit points under the pointer. The reel, «Круглая катушка» on the back of the
  wrist, lets the right button throw an axe, sledgehammer or spear, its thread tied from the throw and hauling it home. The
  pictures are raw GPT paint cut by `tools/pick-kit/pages/toys/export.js`, which writes `ToyInk.cs` and `ScannerInk.cs`.
- **Slot colours by kind** (`Slots.TintOf`): tools amber, worn items green, gadgets turquoise `#4fd6c4`, food raspberry
  `#e46fc0`, the rest plain. Picked on pages, 2026-11-30.
- **Cards in the slot's colour.** Food's and a gadget's medium card is edged, and its kind written, in that colour. A gadget's
  card lists its key on the key row (`RMB on / off`) and its draw as the battery row, as a power tool's; its words say only
  what it does.

## Deliberately not handled

- How toys are activated once there are many of them (a key, a wheel, a limit) is open; the right-click switch is what is
  built. With two lamp drones carried only one flies: a toy is on per item id.
- The reel drains while on rather than per throw; a per-throw cost waits for the activation decision.
- Energy sources beyond batteries and charging stations (kinetic, static, isotope) are parked.
- Bag icons are the toys' side views: a compact icon risked no longer looking like the thing.
- Saves break (format 75); the old wreck appears only in new worlds.
