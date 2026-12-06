using Stillwake.Content;
using Stillwake.Sim.Building;
using Stillwake.Sim.Debris;
using Spec = Stillwake.Content.Creatures;

namespace Stillwake.Sim.Creatures;

/// <summary>
/// Spawning (0102): round each hero, on the beat, out of every hero's view, where a habitat of the surface's type is. Its own ring,
/// drawn as the far field's is (0052), not shared with it: one caller each so far.
/// </summary>
public sealed partial class CreaturesModule
{
    /// <summary>Kept in a posted creature's <c>Mem</c>: the own cells of its post and its relic, set as it appears.</summary>
    internal const string PostKey = "post", RelicKey = "relic";

    /// <summary>
    /// A creature at each standing post, by cell, whose arena's relic stands, with a hero in the keep box of where it stands and none
    /// tied to it yet: no draw. Under a full cap, or with something built where it stands, the post waits for a later beat.
    /// </summary>
    private void Posted()
    {
        var all = State.Creatures;
        foreach (var post in _built.Posts)
        {
            if (all.Count >= Spec.Max) return;
            var to = Flora.Get(post.Kind).Post!;
            var spec = Spec.Get(to.Species);
            var (x, y) = Standing(spec, post.Cell % _grid.Width + to.StandX, post.Cell / _grid.Width + to.StandY);
            if (!AnyHeroKeeps(x, y) || RelicIn(ArenaOf(post)) is not int relic || Overlaps(spec.Body, x, y) || all.Exists(c => c.Recall(PostKey) == post.Cell)) continue;
            var creature = Add(spec, x, y);
            creature.Keep(PostKey, post.Cell);
            creature.Keep(RelicKey, relic);
        }
    }

    /// <summary>The arena of <paramref name="post"/>, in cells.</summary>
    private Box ArenaOf(Plant post)
    {
        var to = Flora.Get(post.Kind).Post!;
        int x = post.Cell % _grid.Width, y = post.Cell / _grid.Width;
        return new Box(x + to.Left, y + to.Top, x + to.Right, y + to.Bottom);
    }

    /// <summary>The own cell of the relic standing in <paramref name="arena"/>; null for none, or one taken.</summary>
    private int? RelicIn(Box arena)
    {
        foreach (var r in _built.Relics)
            if (!r.Taken && arena.Contains(r.Cell % _grid.Width, r.Cell / _grid.Width)) return r.Cell;
        return null;
    }

    /// <summary>Whether a body with its bottom middle at (<paramref name="x"/>, <paramref name="y"/>) is in some hero's keep box.</summary>
    private bool AnyHeroKeeps(int x, int y)
    {
        foreach (var at in _heroes)
            if (Within(Spot.Down(x, Unit), Spot.Down(y - 1, Unit), at, Spec.Keep)) return true;
        return false;
    }

    /// <summary>A herd's places as it is laid out, each its body's left column and bottom row: refilled each herd.</summary>
    private readonly List<(int Left, int Row)> _herd = [];

    /// <summary>
    /// Round each hero in id order whose keep box has room for the least herd, while the surface has (creatures-in-herds): four
    /// draws — the side, the columns out, the habitat of the hero's depth band by weight (none there: no herd, and no more draws), the
    /// herd's size — then each member <c>Creatures.Spacing</c> columns
    /// further out than the last, at the first place down its column, within the hero's keep box, where the habitat's species stands.
    /// The herd comes whole or not at all: not with one member off the grid, without such a place or in any hero's view, nor with
    /// no room for all of it, nor within <c>Creatures.Apart</c> of a creature already there.
    /// </summary>
    private void Spawn()
    {
        var all = State.Creatures;
        var habitats = Habitats;
        foreach (var at in _heroes)
        {
            if (all.Count + Spec.HerdLeast > Spec.Max) return;
            int near = 0;
            foreach (var c in all)
                if (Within(Spot.Down(c.X, Unit), Spot.Down(c.Y - 1, Unit), at, Spec.Keep)) near++;
            if (near + Spec.HerdLeast > Spec.PerKeep) continue;
            bool right = Random.Below(2) == 0;
            int out_ = Spec.RingFrom + (int)Random.Below(Spec.RingTo - Spec.RingFrom + 1);
            // Only the habitats of the hero's own depth band (cave-hostiles): the surface's count as the coldest.
            int band = Terrain.BandOf((PlanetType)Rules, at.Y);
            if (Drawn(habitats, band) is not { } habitat) continue;
            int size = Spec.HerdLeast + (int)Random.Below(Spec.HerdMost - Spec.HerdLeast + 1);
            if (near + size > Spec.PerKeep || all.Count + size > Spec.Max) continue;
            var spec = Spec.Get(habitat.Species);
            if (!LaidOut(habitat, spec, at, right, out_, size)) continue;
            foreach (var (left, row) in _herd)
            {
                var (x, y) = Standing(spec, left, row);
                Add(spec, x, y);
            }
        }
    }

    /// <summary>
    /// Whether a herd of <paramref name="size"/> of <paramref name="spec"/> stands, its first <paramref name="out_"/> columns from the
    /// hero at <paramref name="at"/> on its <paramref name="right"/> or left, the rest further out, no creature near: its places in
    /// <see cref="_herd"/>.
    /// </summary>
    private bool LaidOut(Spec.Habitat habitat, Spec.Species spec, (int X, int Y) at, bool right, int out_, int size)
    {
        _herd.Clear();
        int width = spec.Body.Width, step = right ? Spec.Spacing : -Spec.Spacing;
        // The first body's left column: on the right its left edge is the ring's, on the left its right edge.
        int first = right ? at.X + out_ : at.X - out_ - width + 1;
        for (int i = 0; i < size; i++)
        {
            int left = first + i * step;
            if (left < 0 || left + width > _grid.Width) return false;
            if (PlaceIn(habitat, spec, left, at.Y) is not int row || Seen(left, row - spec.Body.Height + 1, spec)) return false;
            _herd.Add((left, row));
        }
        int lo = Math.Min(_herd[0].Left, _herd[^1].Left) - Spec.Apart, hi = Math.Max(_herd[0].Left, _herd[^1].Left) + width - 1 + Spec.Apart;
        int top = int.MaxValue, bottom = int.MinValue;
        foreach (var (_, row) in _herd) (top, bottom) = (Math.Min(top, row - spec.Body.Height + 1 - Spec.Apart), Math.Max(bottom, row + Spec.Apart));
        foreach (var c in State.Creatures)
        {
            int x = Spot.Down(c.X, Unit), y = Spot.Down(c.Y - 1, Unit);
            if (x >= lo && x <= hi && y >= top && y <= bottom) return false;
        }
        return true;
    }

    /// <summary>A habitat of depth band <paramref name="band"/> drawn by weight, one draw, walking them in order; null, and no draw, with none there.</summary>
    private Spec.Habitat? Drawn(IReadOnlyList<Spec.Habitat> habitats, int band)
    {
        int total = 0;
        foreach (var h in habitats)
            if (BandOf(h) == band) total += h.Weight;
        if (total == 0) return null;
        int roll = (int)Random.Below((uint)total);
        foreach (var h in habitats)
        {
            if (BandOf(h) != band) continue;
            if (roll < h.Weight) return h;
            roll -= h.Weight;
        }
        throw new InvalidOperationException("creatures: a roll past the total weight");
    }

    /// <summary>The depth band a habitat lives in: a cave's own, the open ground's the coldest.</summary>
    private static int BandOf(Spec.Habitat h) => h.Place == Spec.Place.Surface ? 0 : h.Band;

    /// <summary>
    /// The bottom row of the first place, from the top of a hero at row <paramref name="heroRow"/>'s keep box down, where a body of
    /// <paramref name="spec"/> with its left column at <paramref name="left"/> stands in <paramref name="habitat"/>: every cell of it
    /// open, solid under every one, and each of the habitat's place — no back wall under the open sky, a back wall in its depth band
    /// in a cave. Null for none.
    /// </summary>
    private int? PlaceIn(Spec.Habitat habitat, Spec.Species spec, int left, int heroRow)
    {
        int from = Math.Max(spec.Body.Height - 1, heroRow - Spec.Keep.Y), to = Math.Min(_grid.Height - 2, heroRow + Spec.Keep.Y);
        for (int row = from; row <= to; row++)
            if (Stands(habitat, spec, left, row)) return row;
        return null;
    }

    private bool Stands(Spec.Habitat habitat, Spec.Species spec, int left, int row)
    {
        int width = _grid.Width;
        for (int x = left; x < left + spec.Body.Width; x++)
        {
            if (!Solid(x, row + 1)) return false;
            for (int y = row - spec.Body.Height + 1; y <= row; y++)
            {
                if (Solid(x, y)) return false;
                bool backed = _grid.BackAt(y * width + x) != null;
                if (habitat.Place == Spec.Place.Surface ? backed : !backed || Terrain.BandOf((PlanetType)Rules, y) != habitat.Band) return false;
            }
        }
        return true;
    }

    /// <summary>Whether any hero sees any cell of a body of <paramref name="spec"/> with its top left cell at (<paramref name="left"/>, <paramref name="top"/>).</summary>
    private bool Seen(int left, int top, Spec.Species spec)
    {
        var view = Spec.View;
        foreach (var at in _heroes)
            if (left + spec.Body.Width - 1 >= at.X - view.X && left <= at.X + view.X && top + spec.Body.Height - 1 >= at.Y - view.Y && top <= at.Y + view.Y)
                return true;
        return false;
    }

    /// <summary>
    /// Each debris piece past the watermark on the grid, in id order, of a kind a guard of this surface's comes with (<c>Surfaces.Kind.Guards</c>):
    /// one draw, always taken, and the guard clamped to the middle of its top when it comes and the surface is under its cap; then
    /// whether a pack sleeps on it (<see cref="NestOn"/>). The pieces out when a world first runs this all draw on that tick. The
    /// watermark moves past them all.
    /// </summary>
    private void GuardNewPieces()
    {
        var pieces = _debris.Pieces;
        int from = pieces.Count;
        while (from > 0 && pieces[from - 1].Id > State.Watermark) from--;
        for (int i = from; i < pieces.Count; i++)
        {
            // Creatures stay on the grid till A-4 (space-layers): a piece spawned off it takes no guard or pack, nor their draws.
            if (!OnGrid(pieces[i])) continue;
            foreach (var guard in Rules.Guards)
                foreach (var (item, perMille) in guard.Kinds)
                    if (item == pieces[i].Item) Guard(pieces[i], Spec.Get(guard.Species), perMille);
            NestOn(pieces[i]);
        }
        State.Watermark = pieces[^1].Id;
    }

    /// <summary>
    /// <paramref name="piece"/>, its look with a perch wide enough for <paramref name="spec"/>, takes one with it
    /// <paramref name="perMille"/> times in a thousand, under the cap: one draw, and one more for which perch when it has two or more.
    /// The guard stands in the middle of its perch.
    /// </summary>
    private void Guard(Piece piece, Spec.Species spec, int perMille)
    {
        var perches = Content.Wreckage.PerchesOf(piece.Item, piece.Id);
        var fit = new List<int>();
        for (int p = 0; p < perches.Count; p++)
            if (ClingerBody.Fits(perches[p], spec.Body)) fit.Add(p);
        if (fit.Count == 0 || Random.Below(1000) >= perMille || State.Creatures.Count >= Spec.Max) return;
        int perch = fit[fit.Count == 1 ? 0 : (int)Random.Below((uint)fit.Count)];
        var (lo, hi) = ClingerBody.Span(piece, perches[perch], spec.Body);
        ClingerBody.Mount(this, Add(spec, 0, 0), piece, perch + 1, (lo + hi) / 2);
    }
}
