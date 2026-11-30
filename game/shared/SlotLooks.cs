using Godot;
using Stillwake.Game.Render;

namespace Stillwake.Game.Shared;

/// <summary>
/// How an item slot is painted by what it holds (0058), one definition for the items feature's slots and the
/// Fabricator's recipes: a tool's ground mixed with amber and its edge amber-ish, a worn item's the same in the
/// equipment's green, a gadget's in turquoise, food's in raspberry, anything else plain grey. Under the pointer a tinted slot's edge goes full colour;
/// the chosen hotbar slot is edged 2 px near-white, which reads on amber too.
/// </summary>
public static class SlotLooks
{
    /// <summary>The equipment's and charge's green.</summary>
    public static readonly Color Green = new("7ee36b");

    /// <summary>A gadget's turquoise (inventor-toys, picked 2026-11-30).</summary>
    public static readonly Color Turquoise = new("4fd6c4");

    /// <summary>Food's raspberry (picked 2026-11-30).</summary>
    public static readonly Color Raspberry = new("e46fc0");

    private static readonly Color Ground = Style.Slate800 with { A = 0.9f };
    public static readonly Color ToolFill = Ground.Lerp(ItemCardView.Amber, 0.16f), ToolEdge = Style.Slate700.Lerp(ItemCardView.Amber, 0.6f);
    public static readonly Color WornFill = Ground.Lerp(Green, 0.16f), WornEdge = Style.Slate700.Lerp(Green, 0.6f);
    public static readonly Color GadgetFill = Ground.Lerp(Turquoise, 0.16f), GadgetEdge = Style.Slate700.Lerp(Turquoise, 0.6f);
    public static readonly Color FoodFill = Ground.Lerp(Raspberry, 0.16f), FoodEdge = Style.Slate700.Lerp(Raspberry, 0.6f);

    private const int Radius = 3;
    private static readonly StyleBoxFlat[] Boxes = Made();

    /// <summary>The box of a slot tinted <paramref name="tint"/>, under the pointer or not, the chosen hotbar slot or not.</summary>
    public static StyleBoxFlat Of(SlotTint tint, bool hovered, bool chosen) => Boxes[((int)tint * 2 + (hovered ? 1 : 0)) * 2 + (chosen ? 1 : 0)];

    private static StyleBoxFlat[] Made()
    {
        var boxes = new StyleBoxFlat[5 * 2 * 2];
        foreach (var tint in (SlotTint[])[SlotTint.Plain, SlotTint.Tool, SlotTint.Worn, SlotTint.Gadget, SlotTint.Food])
            foreach (bool hovered in (bool[])[false, true])
                foreach (bool chosen in (bool[])[false, true])
                {
                    var (fill, edge) = (tint, hovered) switch
                    {
                        (SlotTint.Tool, false) => (ToolFill, ToolEdge),
                        (SlotTint.Tool, true) => (ToolFill.Lightened(0.06f), ItemCardView.Amber),
                        (SlotTint.Worn, false) => (WornFill, WornEdge),
                        (SlotTint.Worn, true) => (WornFill.Lightened(0.06f), Green),
                        (SlotTint.Gadget, false) => (GadgetFill, GadgetEdge),
                        (SlotTint.Gadget, true) => (GadgetFill.Lightened(0.06f), Turquoise),
                        (SlotTint.Food, false) => (FoodFill, FoodEdge),
                        (SlotTint.Food, true) => (FoodFill.Lightened(0.06f), Raspberry),
                        (_, false) => (Ground, Style.Slate600),
                        _ => (Style.Slate700, Style.Slate400),
                    };
                    var box = Style.Box(fill, chosen ? Style.Slate100 : edge, radius: Radius);
                    if (chosen) box.SetBorderWidthAll(2);
                    boxes[((int)tint * 2 + (hovered ? 1 : 0)) * 2 + (chosen ? 1 : 0)] = box;
                }
        return boxes;
    }
}
