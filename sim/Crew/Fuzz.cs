using Stillwake.Sim.Players;

namespace Stillwake.Sim.Crew;

public sealed partial class CrewModule
{
    /// <summary>
    /// Moves heroes about: mostly near the spawn, where the rooms are, one time in four anywhere on the grid or out to
    /// <c>Space.Reach</c> past it every way, or past that to be clamped, so the field, the deep and open space are all breathed in. The desync
    /// fuzz sends from several clients, so several heroes come and go. Now and then a hero picks a suit
    /// colour, one past the last now and then, so taken and missing colours are refused; chooses a look; thrusts or stops,
    /// mostly with no jetpack worn, so <c>crew.noJetpack</c> is drawn; breathes a canister, refused with a
    /// full suit or none carried; switches its suit's mode, refused (<c>crew.noSuitMode</c>) unless the items fuzz spawned and
    /// put on a regen suit; eats a food or a canister, so every refusal of <c>Eat</c> is drawn; brings a hunt near
    /// (<c>Track</c>); and rarely one leaves.
    /// </summary>
    public override Command? Fuzz(Rng rng, int from)
    {
        if (rng.Below(200) == 0) return new Leave { From = from };
        if (rng.Below(6) == 0) return new Exert(rng.Below(2) == 0) { From = from };
        if (rng.Below(8) == 0) return new Thrust(rng.Below(2) == 0) { From = from };
        if (rng.Below(12) == 0) return new Refill { From = from };
        if (rng.Below(12) == 0) return new Eat(Edible[rng.Below((ulong)Edible.Length)]) { From = from };
        if (rng.Below(40) == 0) return new Track((int)rng.Below(400)) { From = from };
        if (rng.Below(60) == 0) return new Succumb { From = from };
        if (rng.Below(10) == 0) return new SuitMode(rng.Below(2) == 0) { From = from };
        if (rng.Below(5) == 0) return new PickColour((int)rng.Below(Content.Crew.Colours + 1)) { From = from };
        if (rng.Below(10) == 0)
        {
            var look = new Look(Pick(), Pick(), Pick(), Pick(), Pick(), Pick());
            // Skins half the time, drawn from the look's own numbers: no draw more, so every other fuzz plays as before.
            return look.Skin % 2 == 0 ? new ChooseLook(look) { From = from }
                : new ChooseSkins(SkinSets[(look.Hair + 2) % SkinSets.Length]) { From = from };
        }
        if (rng.Below(4) != 0)
        {
            var (x, y) = _grid.SpotOf(State.Spawn);
            return new Enter(x + (int)rng.Below(9) - 4, y) { From = from };
        }
        // Half the time on the grid or near it, half anywhere out to past Reach.
        return rng.Below(2) == 0
            ? new Enter((int)rng.Below((ulong)_grid.Width + 100) - 50, (int)rng.Below((ulong)_grid.Height + 100) - 50) { From = from }
            : new Enter(Far(_grid.Width), Far(_grid.Height)) { From = from };

        int Far(int size) => (int)rng.Below(2UL * Content.Space.Reach + (ulong)size + 200) - Content.Space.Reach - 100;

        // Any index, a negative or a large one now and then: the sim takes them as sent.
        int Pick() => (int)rng.Below(12) - 2;
    }

    /// <summary>What a client may send as skins, the sim knowing none: none, one, an unknown id, two of one kind, one of another kind.</summary>
    private static readonly string[][] SkinSets = [[], ["suit_a"], ["nobody's"], ["suit_a", "suit_b"], ["suit_a", "effect_a"]];

    /// <summary>What a hero tries to eat: the foods, a fruit drawing its seed, a seed, a dish and a canister, no food.</summary>
    private static readonly string[] Edible = [Content.Foods.Ration, Content.Foods.CannedMeat, Content.Foods.Fruit, Content.Foods.Seed, Content.Foods.Porridge, Content.Crew.Canister];
}
