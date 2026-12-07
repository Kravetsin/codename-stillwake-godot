namespace Stillwake.Content;

/// <summary>
/// The keystones (docs/plans/keystones.md): chips that bend a rule of the body, one seated in the processor's one socket. Their families
/// are in <see cref="Chips.Families"/>, flagged <see cref="ChipFamily.Keystone"/>.
/// </summary>
public static class Keystones
{
    /// <summary>The layer of space where keystones drop, and no other (the user).</summary>
    public const string Layer = SpaceLayers.Frost;

    /// <summary>The chance a chip dropped in <see cref="Layer"/> is a keystone, in thousandths: one in twenty [mine].</summary>
    public const int PerDrop = 50;

    /// <summary>The air a hero holds under One breath, in units, whatever its lungs and chips: never drained, never filled.</summary>
    public const int OneBreathAir = 1;
}
