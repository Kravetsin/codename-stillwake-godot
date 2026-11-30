namespace Stillwake.Content;

/// <summary>
/// The inventor's toys (docs/plans/inventor-toys.md): items made at the workbench that a hero switches on from the bag, each drawing
/// its <c>Draw</c> from the belt every tick it is on, beside the tool in hand. Their order here is their order everywhere: the drain,
/// the dial's arcs.
/// </summary>
public static class Toys
{
    // Not consts: every constant of this table is a whole number (ContentTests).
    /// <summary>The lamp drone: a small drone by the head carrying the head lamp, its beam where its hero looks.</summary>
    public static readonly string Lamp = "lightDrone";

    /// <summary>The helmet scanner (2026-11-07-the-scanner): a wreck's hit points under the pointer, its crest on the helmet.</summary>
    public static readonly string Scanner = "scanner";

    /// <summary>The throw reel (companion-fights): while on, a weapon with a throw is thrown on the right button and hauled home on its thread.</summary>
    public static readonly string Reel = "throwReel";

    /// <summary>Every toy, in Content order.</summary>
    public static readonly IReadOnlyList<string> All = [Lamp, Scanner, Reel];

    /// <summary>Whether <paramref name="item"/> is a toy.</summary>
    public static bool Is(string? item) => item != null && IndexOf(item) >= 0;

    /// <summary>Where <paramref name="item"/> stands in <see cref="All"/>; -1 for an item that is no toy.</summary>
    public static int IndexOf(string item)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i] == item) return i;
        return -1;
    }
}
