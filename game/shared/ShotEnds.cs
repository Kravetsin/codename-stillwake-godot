using Godot;
using Stillwake.Game.Features.Effects;
using Stillwake.Game.Render;
using Stillwake.Sim;
using Stillwake.Sim.Creatures;
using Stillwake.Sim.Items;
using S = Stillwake.Game.Sound;

namespace Stillwake.Game.Shared;

/// <summary>
/// A shot's hit (shots-are-the-sims, 2026-10-27-shots-pierce), heard and shown as what it met: the ground's chips, a wreck's; a
/// creature's is its own.
/// </summary>
public static class ShotEnds
{
    /// <summary>
    /// <paramref name="hit"/>, heard on <paramref name="voices"/>: on a wall, a built piece or a machine thrown off the face turned toward
    /// where the shot came from, its share by what the hit took, chips only while something stands there; on a wreck, off its
    /// side, unless it broke, its breaking showing itself. Drawn by what the sim met, not the grid now, where what broke is gone;
    /// a planet's fog, solid to a shot but standing empty, is not heard.
    /// </summary>
    public static void Show(Registry m, Voices voices, ShotHit hit)
    {
        var grid = m.Grid;
        (double X, double Y) from = (hit.From.X / 1000.0, hit.From.Y / 1000.0);
        switch (hit.What)
        {
            // What is built stands on the grid alone.
            case ShotTarget.Solid or ShotTarget.Machine when grid.CellOf(hit.At) is int cell:
                if (!hit.Broke && !grid.Solid(cell) && grid.MachineAt(cell) == null) return;
                var at = Impacts.On(grid, cell, from.X, from.Y);
                var point = new Vector2((float)(at.X * Camera.Cell), (float)(at.Y * Camera.Cell));
                voices.Play(S.NailHit, point);
                if (Impacts.At(grid, m.Building, cell) is { } impact)
                    Stages.Of(Layers.Effects).Hits.Throw(HitLooks.Of[impact], point.X, point.Y, at.Nx, at.Ny,
                        Impacts.ShareAt(m.Building, cell, hit.Projectile, hit.Damage, hit.By is { Kind: RefKind.Hero, Id: var peer } ? peer : FloorStack.Nobody),
                        Impacts.FloorUnder(grid, at) * Camera.Cell);
                return;
            case ShotTarget.Wreck:
                var middle = new Vector2((float)((hit.At.X + 0.5) * Camera.Cell), (float)((hit.At.Y + 0.5) * Camera.Cell));
                voices.Play(S.NailHit, middle);
                if (!hit.Broke)
                    Stages.Of(Layers.Effects).Hits.Throw(HitLooks.Of[Impact.Wreck], middle.X, middle.Y, from.X < hit.At.X ? -1 : 1, 0, 1);
                return;
        }
    }
}
