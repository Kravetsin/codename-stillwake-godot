using Spec = Stillwake.Content;

namespace Stillwake.Game.Shared;

/// <summary>How large every item slot is drawn: a setting of this machine's player (Esc → Settings).</summary>
public enum SlotScale
{
    /// <summary>44 px: the default, readable on a Full HD screen.</summary>
    Normal,
    /// <summary>60 px, for a larger screen.</summary>
    Large,
}

/// <summary>How a slot holding an item is tinted, by what the item is.</summary>
public enum SlotTint
{
    /// <summary>A resource, a part, a canister: plain grey.</summary>
    Plain,
    /// <summary>A tool (<see cref="ItemCards.IsTool"/>): amber, as a tool's recipe and card are.</summary>
    Tool,
    /// <summary>Worn (<c>ItemSpec.Equip</c>: the jetpack, the battery): the equipment's green.</summary>
    Worn,
    /// <summary>A gadget (<see cref="Spec.Toys"/>, inventor-toys): turquoise, its frame brighter while it is on.</summary>
    Gadget,
    /// <summary>Food (<see cref="Spec.Foods"/>): raspberry.</summary>
    Food,
}

/// <summary>
/// Every item slot's size, and the HUD laid out from it (0058): one value, read from <see cref="Ui.SlotScale"/>,
/// so the hotbar, the inventory, equipment, crates, machines, the Fabricator and the stack in hand agree.
/// </summary>
public static class Slots
{
    /// <summary>The icon's inset from a slot's edge, the same at every size.</summary>
    public const int Inset = 4;

    /// <summary>A slot's corner mark's side (0086, 0097), and its margin from the slot's top and right edges.</summary>
    public const int MarkSide = 14, MarkMargin = 2;

    /// <summary>Where a corner mark's top-left sits in a slot <paramref name="slot"/> wide: its top-right, the top-left being the hotbar's digit.</summary>
    public static (int X, int Y) MarkAt(int slot) => (slot - MarkSide - MarkMargin, MarkMargin);

    /// <summary>Where a fitted tool's badge (0098), its module's tech icon at a mark's size, sits: the bottom-left corner, the count being bottom-right.</summary>
    public static (int X, int Y) BadgeAt(int slot) => (MarkMargin, slot - MarkSide - MarkMargin);

    /// <summary>A station slot's ghost's side (0097), as a module socket's: the slot inside its icon's inset.</summary>
    public static int GhostSide(int slot) => slot - 2 * Inset;

    /// <summary>The gap between slots in a grid.</summary>
    public const int Gap = 4;

    /// <summary>The screen's margin to the hotbar, the gauges, the inventory and the equipment.</summary>
    public const int Margin = 12;

    /// <summary>Between a wrist screen's edge and the slots on it, at its sides: the hotbar's, the bag's, a machine's.</summary>
    public const int ScreenPadding = 4;

    /// <summary>A slot's side in pixels.</summary>
    public static int SizeOf(SlotScale scale) => scale == SlotScale.Large ? 60 : 44;

    /// <summary>
    /// The slot the HUD's own sizes are written for: the vitals, the edge keys, the markers and the hints grow by a slot's side
    /// over it, 1.1 normal and 1.5 large.
    /// </summary>
    public const int Base = 40;

    /// <summary>An item icon's side in pixels, inside the slot's inset; a tool's fills the slot (<see cref="IconBox"/>).</summary>
    public static int IconOf(SlotScale scale) => SizeOf(scale) - 2 * Inset;

    /// <summary>
    /// Where the icon of <paramref name="item"/> lies in a slot <paramref name="slot"/> px wide, its offset from the slot's
    /// top-left and its side: a tool's fills the slot, its margin in the icon (2026-10-27-tool-icons); any other is inset.
    /// </summary>
    public static (int Offset, int Side) IconBox(string item, int slot) => HeldLook.Of(item) != null ? (0, slot) : (Inset, slot - 2 * Inset);

    /// <summary>The top of the open inventory's grid and of the equipment: under the hotbar's panel (a slot and 4 px of padding round it) with 18 px between.</summary>
    public static float InventoryTop(int slot) => Margin + slot + 2 * 4 + 18;

    /// <summary>
    /// The wrist's column (0081): the hotbar's screen, a slot and 4 px of padding round the row, and as wide the bag's
    /// screen. Only the bag's sort key stands out of it, on its right rail.
    /// </summary>
    public static int Column(int slot) => Spec.Inventory.Hotbar * slot + (Spec.Inventory.Hotbar - 1) * Gap + 2 * ScreenPadding;

    /// <summary>How a slot holding <paramref name="item"/> is tinted.</summary>
    public static SlotTint TintOf(string item) =>
        Spec.Toys.Is(item) ? SlotTint.Gadget : ItemCards.IsTool(item) ? SlotTint.Tool : Spec.Items.Get(item).Equip != null ? SlotTint.Worn
        : Spec.Foods.Of(item) != null ? SlotTint.Food : SlotTint.Plain;

    /// <summary>The setting's word in the settings file.</summary>
    public static string NameOf(SlotScale scale) => scale == SlotScale.Large ? "large" : "normal";

    /// <summary>The setting a word in the settings file names; none, or a word this build does not know, is <see cref="SlotScale.Normal"/>.</summary>
    public static SlotScale ScaleNamed(string? name) => name == "large" ? SlotScale.Large : SlotScale.Normal;
}
