using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Sim.Creatures;
using Stillwake.Sim.Items;
using Spec = Stillwake.Content;

namespace Stillwake.Sim.Tests;

/// <summary>
/// What shots must always keep (shots-are-the-sims), over random walls on the test strip's gravity and in open space, fired any
/// way from anywhere a few at a tick: every shot on the grid, its flight within its reach, ids growing, and none flown through
/// a cell left solid after its tick: one it broke it may pierce (2026-10-27-shots-pierce), and the railgun's one it passed; and a
/// shot of the railgun, which passes all it takes, hits no cell twice in its life (2026-10-27-the-railgun).
/// </summary>
public class ShotsInvariantTests
{
    private const int Unit = CreaturesModule.Unit, Width = 64, Height = 32;

    /// <summary>A run: the seed of its walls and shots, whether on the strip or in space, the gun fired, and its ticks.</summary>
    public sealed record Run(int Seed, bool Strip, bool Rail, int Ticks);

    private static Gen<Run> Runs() =>
        from seed in Gen.Choose(0, int.MaxValue)
        from strip in Gen.Elements(true, false)
        from rail in Gen.Elements(true, false)
        from ticks in Gen.Choose(20, 200)
        select new Run(seed, strip, rail, ticks);

    /// <summary>
    /// Walls a cell each, about one cell in six, and a border: for the railgun of soil or stone, which its shot breaks or passes;
    /// for the nailer of the default, weak enough for its nails to break and pierce.
    /// </summary>
    private static Layout Walls(Rng rng, bool strip, bool rail)
    {
        var rows = Enumerable.Range(0, Height).Select(y => new string([.. Enumerable.Range(0, Width).Select(x =>
            x == 0 || y == 0 || x == Width - 1 || y == Height - 1 || rng.Below(6) == 0 ? '#' : '.')])).ToArray();
        var layout = Layout.Parse(string.Join('\n', rows));
        if (rail) layout = layout.WithMaterials(string.Join('\n', rows.Select(r => new string([.. r.Select(c => c == '#' ? (rng.Below(2) == 0 ? 's' : 't') : '.')]))));
        return strip ? layout with { Kind = Spec.Surfaces.TestStrip.Id } : layout;
    }

    private static string? Broken(Scenario w, bool closed, Dictionary<int, (int X, int Y)> was, HashSet<(int Shot, int Cell)> hit)
    {
        foreach (var h in w.M.Creatures.Hits)
            if (h.What == ShotTarget.Solid && h.Damage > 0 && Spec.Shots.GunOf(h.Gun)?.Pierces == Spec.Pierce.All && !hit.Add((h.Shot, w.M.Grid.CellOf(h.At)!.Value)))
                return $"shot {h.Shot} hit cell {h.At} twice";
        var shots = w.M.Creatures.Shots;
        for (int i = 0; i < shots.Count; i++)
        {
            var s = shots[i];
            var gun = Spec.Shots.GunOf(s.Gun)!;
            int most = gun.Reach * Unit / gun.Speed;
            if (i > 0 && shots[i - 1].Id >= s.Id) return $"ids {shots[i - 1].Id} then {s.Id}";
            // A closed grid holds every shot; on the ship one flies on into open space, never past the reach (space-layers).
            var under = Spot.Under(s.X, s.Y);
            if (closed ? s.X < 0 || s.Y < 0 || s.X >= Width * Unit || s.Y >= Height * Unit : under.Reached(Width, Height) != under)
                return $"shot {s.Id} off the grid at ({s.X}, {s.Y})";
            if (s.Left <= 0 || s.Left > most) return $"shot {s.Id} with {s.Left} ticks left";
            if (!was.TryGetValue(s.Id, out var from)) continue;
            int solid = -1;
            Rays.Walk(from.X, from.Y, s.X - from.X, s.Y - from.Y, at =>
            {
                if (w.M.Grid.CellOf(at) is int cell && w.M.Grid.Solid(cell) && !s.Passed.Contains(new ShotPass(ShotTarget.Solid, w.M.Building.ShotKey(cell)))) solid = cell;
                return solid >= 0;
            });
            if (solid >= 0) return $"shot {s.Id} flew through solid cell {solid}";
        }
        return null;
    }

    [Property(MaxTest = 60)]
    public Property NoShotLeavesAClosedGridOrSpaceOutrunsItsReachOrFliesThroughASolidCell() => Prop.ForAll(Runs().ToArbitrary(), run =>
    {
        var rng = new Rng(new RngState { S = (uint)run.Seed });
        string gun = (run.Rail ? Spec.Shots.Railgun : Spec.Shots.Nailer).Item;
        var w = new Scenario(Walls(rng, run.Strip, run.Rail)).GiveItems(0, (gun, 1));
        w.Do(new SetCreative(true)).Run();
        var hit = new HashSet<(int, int)>();
        for (int t = 0; t < run.Ticks; t++)
        {
            var was = w.M.Creatures.Shots.ToDictionary(s => s.Id, s => (s.X, s.Y));
            for (int k = (int)rng.Below(3); k > 0; k--)
                w.Do(new Fire(gun, (int)rng.Below(Width * Unit), (int)rng.Below(Height * Unit), (int)rng.Below(Spec.Headings.Turn)));
            w.Run();
            if (Broken(w, run.Strip, was, hit) is { } broken) return false.Label($"tick {t}: {broken}");
        }
        return true.ToProperty();
    });
}
