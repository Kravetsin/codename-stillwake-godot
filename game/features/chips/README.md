# chips (client): the chip board's window

The hero's processor on V ([chip-board](../../../docs/decisions/2026-12-06-chip-board.md)), ported whole from the triangle
toy with the user's picks: the die «Под стеклом», the pins «Выводы QFP», the twigs «Табло», the living chips «Медуза». It
reads the board through `IChipsQueries` (`BoardOf`, `WorkingOf`, `Acts`) and `ICrewQueries` (`SituationOf`, the last
breath), on a timer and by the board's `Version`, and sends `SetCores`, `Install`, `Remove`, `Plant`, `Uproot`. What the
board holds and does is the sim's ([`sim/Chips`](../../../sim/Chips/README.md)); this draws it and lays its traces out.

## Files

| File | Holds |
| --- | --- |
| `ChipsWindow.cs` | the window: the processor, the branches' cores, seated chips and their traces, living chips and their roots, the tray, the drop toast, the refusals' words |
| `logic/ChipBoard.cs` | what the window decides itself: where a dropped chip's trace leaves from, which stored chips are news for the toast, a new hero's air |
| `logic/KeystoneSocket.cs` | the keystone socket as picked («Тень на лёгких»): its place, the seat, the light under the glass, the lungs going dark, the glow, the strikes |
| `logic/Chips.En.cs` | its words, the sim's `chips.*` refusals, `crew.noLungs`, `crew.noStomach` |
| `logic/Chips.Ru.cs` | the same in Russian |

## Rules

- **Opening:** V (`Bind.Chips`) opens and closes it whenever the menu is shut, the last breath too; `Main` counts it among
  the windows that make the game busy and puts it away with them.
- **Places:** a chip dropped on the board takes the nearest free place of its branch, a processor pin or a free tip of a
  seated chip, the processor on a tie (`ChipBoard.Source`); the sim counts pins and tips, the client keeps traces apart.
- **Traces** are routed at 45°, diving under older ones, now and then a meander, seeded by chip id: the same board draws
  the same on every load. A seated chip shows once the sim has it, a few ticks after the drag; a chip sent is kept off
  the tray for `SentFor` meanwhile.
- **Pulling out:** a chip comes out only when pulled `YankDistance`; an overseer's shocks the hand and flings the pointer.
- **The merge place**, at the tray's right end: four slots and a button. A stored chip dragged in waits there, off the
  tray, until the button sends `Merge`; a slot takes only what `ChipBoard.FitsMerge` allows (no organ, living with
  living), outlined red else. No odds or preview: the four only. The new chip's toast shows over the merge place.
- **The socket** (keystone-socket): a dotted diamond on the package's corner between charge and satiety, glowing blue while a keystone
  waits in storage. A keystone shows only under the tray's "all" tab and goes only into the socket: dropped on it, `SetKeystone`;
  pulled up and out, `SetKeystone(null)`. A full socket is never offered (one socket, no swap). Seated, One breath's light runs
  under the glass to the lungs' pin and the lungs go dark (trace, chip, twig, their core) though the sim still feeds them; air
  numbers are struck through while it sits. The HUD's air bar becomes one notch (`OneBreathBar`, read on the suit gauge's timer).
- **The toast:** a chip in storage the window has not seen since the world loaded; a subtree back from the board or a load
  raises none.
- **Cost:** the still board renders into a SubViewport only on a change; moving parts go in one triangle array a frame.
- Words-only seals (`chargeLeaks`, `gadgetsWeaker`) show their words; the card lists totals by stat.

## Deliberately not handled

- No prediction of an edit before the sim applies it (0002); another player's board is never shown.
- The window sits on canvas layer 90, as in the toy, above the menu and the pointer's layer.
