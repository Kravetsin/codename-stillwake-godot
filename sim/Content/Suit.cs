namespace Stillwake.Content;

/// <summary>
/// Suits (2026-10-27-suits-are-worn): a helmet and a body, each an item worn in its own equipment slot, mixed as the
/// player likes. They give only temperature (chip-board): each adds its degrees to how cold and how hot its wearer withstands;
/// without a body, each breath where the air is not aired costs <see cref="Crew.BareCold"/> more. Air is the lungs' and the chips'.
/// The basic helmet and body are free at the pod; later ones are rows of <see cref="Items"/>.
/// </summary>
public static class Suit
{
    // Not consts: every constant of this table is a whole number (ContentTests).
    /// <summary>The basic body, made for nothing at the lifepod.</summary>
    public static readonly string Basic = "suit";

    /// <summary>The kind of equipment slot a body is worn in, of <see cref="Inventory.Equipment"/>.</summary>
    public static readonly string Slot = "suit";

    /// <summary>The heat suit (2026-11-14-heat-limits): made at the workbench, it withstands heat ten degrees past the basic.</summary>
    public static readonly string Heat = "heatSuit";
}

/// <summary>A suit's helmet (<see cref="Suit"/>): its degrees, cold and heat.</summary>
public static class Helmet
{
    // Not consts: every constant of this table is a whole number (ContentTests).
    /// <summary>The basic helmet, made for nothing at the lifepod.</summary>
    public static readonly string Basic = "helmet";

    /// <summary>The heated helmet (gear-roles): copper coils keep the cold out; made at the workbench in space.</summary>
    public static readonly string Heated = "heatedHelmet";

    /// <summary>The heat helmet (gear-roles): the heat suit's pair, its ceramic tiles keeping the heat out; made at the workbench on the planet.</summary>
    public static readonly string HeatProof = "heatHelmet";

    /// <summary>The kind of equipment slot a helmet is worn in: the head.</summary>
    public static readonly string Slot = "head";
}
