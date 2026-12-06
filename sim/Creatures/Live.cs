using Stillwake.Content;
using Stillwake.Sim.Debris;
using Stillwake.Sim.Grid;
using Spec = Stillwake.Content.Creatures;

namespace Stillwake.Sim.Creatures;

/// <summary>
/// The creatures' system (0102): the killed swept out; each creature, in id order, kept or gone by where the heroes are, then
/// its body freed, its drive or act's clock and its body's steering and move; then, on the beat, a spawn round each hero that
/// has room. The drives, acts and bodies are rules (2026-10-26-creatures-are-composed); this is what they share.
/// </summary>
public sealed partial class CreaturesModule
{
    /// <summary>Where each hero is this tick, by its reported spot, on the grid or past it, in id order; refilled every tick.</summary>
    private readonly List<(int X, int Y)> _heroes = [];

    /// <summary>Whether each hero of <see cref="_heroes"/> is awake, not passed out.</summary>
    private readonly List<bool> _awake = [];

    /// <summary>The peer of each hero of <see cref="_heroes"/>.</summary>
    private readonly List<int> _peers = [];

    /// <summary>The habitats of this surface's type: none aboard, on a drawn map, or on a lifeless type.</summary>
    private IReadOnlyList<Spec.Habitat> Habitats => Rules is PlanetType type ? type.Creatures : [];

    /// <summary>The world's random numbers, for the rules.</summary>
    internal Rng Rand => Random;

    internal int GridWidth => _grid.Width;

    /// <summary>
    /// The cells a body may cover (space-layers): within <c>Space.Reach</c> of the grid every way where the plane past it is open, the
    /// grid's answer for outside (the ship's), else the grid. Paths are searched in it, and what nothing stops is held in it.
    /// </summary>
    internal Box Plane => _grid.Solid(new Spot(-1, -1))
        ? new Box(0, 0, _grid.Width - 1, _grid.Height - 1)
        : new Box(-Content.Space.Reach, -Content.Space.Reach, _grid.Width - 1 + Content.Space.Reach, _grid.Height - 1 + Content.Space.Reach);

    /// <summary>A body of <paramref name="s"/>'s bottom middle at <paramref name="x"/>, <paramref name="y"/> held so the whole of it is in the <see cref="Plane"/>.</summary>
    internal (int X, int Y) Held(Spec.Shape s, int x, int y)
    {
        var plane = Plane;
        return (Math.Clamp(x, plane.Left * Unit + s.Width * Unit / 2, (plane.Right + 1) * Unit - s.Width * Unit / 2),
            Math.Clamp(y, plane.Top * Unit + s.Height * Unit, (plane.Bottom + 1) * Unit));
    }

    /// <summary>Where <paramref name="cell"/>, on the grid, is in the plane: what a release (dev) is placed by.</summary>
    internal Spot SpotOf(int cell) => _grid.SpotOf(cell);

    /// <summary>Ticks this module has run: what a rule stamps what it did with.</summary>
    internal int Clock => State.Clock;

    /// <summary>The debris, for the rules of a creature that clings to a piece.</summary>
    internal IDebrisQueries Debris => _debris;

    internal IDebrisOps DebrisOps => _debrisOps;

    /// <summary>Calls peer <paramref name="peer"/>'s hunt off (tracker-catchers): its wanted meter emptied.</summary>
    internal void CallOff(int peer) => _crewOps.CallOff(peer);

    /// <summary>The path search hunters share (catcher-paths): its memory reused, never saved.</summary>
    internal readonly PathFinder Paths = new();

    /// <summary>The one hunter whose path is searched this tick, by id: the one due longest, then the least id; -1 for none.</summary>
    internal int Searcher { get; private set; } = -1;

    /// <summary>Picks <see cref="Searcher"/> before the creatures run, so at most one search a tick.</summary>
    private void PickSearcher()
    {
        Searcher = -1;
        int best = int.MaxValue;
        foreach (var c in State.Creatures)
            if (!c.Dead && Spec.Get(c.Species).Lifetime == Spec.Lifetime.Hunter && HuntDrive.DueAt(this, c) is int due && due < best)
                (best, Searcher) = (due, c.Id);
    }

    /// <summary>
    /// <paramref name="c"/> held still for a move: at once, but a flyer where things float sheds a quarter of its speed a tick, toward
    /// none, so it eases to rest rather than stopping dead (catcher-motion).
    /// </summary>
    internal void Slow(Creature c, Spec.Species spec)
    {
        if (!Drifts(spec))
        {
            (c.VX, c.VY) = (0, 0);
            return;
        }
        (c.VX, c.VY) = (Shed(c.VX), Shed(c.VY));
        static int Shed(int v) => Math.Abs(v) < SlowLeast ? 0 : v - v / 4;
    }

    /// <summary>Whether a body of <paramref name="spec"/>'s drifts on where it is not driven: a flyer where things float.</summary>
    internal bool Drifts(Spec.Species spec) => Rules.Floats && spec.Body is Spec.Flyer;

    /// <summary>The speed, thousandths of a cell a tick, under which a slowing flyer is at rest.</summary>
    private const int SlowLeast = 8;

    /// <summary>Whether a body of <paramref name="s"/> standing on cell (<paramref name="x"/>, <paramref name="y"/>) has something solid under its feet.</summary>
    internal bool Grounded(Spec.Shape s, int x, int y)
    {
        int half = s.Width * Unit / 2;
        for (int column = Spot.Down(Middle(x) - half, Unit); column <= Spot.Down(Middle(x) + half - 1, Unit); column++)
            if (Solid(column, y + 1)) return true;
        return false;
    }

    /// <summary>Whether a body of <paramref name="s"/> moved straight from (<paramref name="x0"/>, <paramref name="y0"/>) to (<paramref name="x1"/>, <paramref name="y1"/>), in steps of half a cell, meets nothing solid.</summary>
    internal bool Clear(Spec.Shape s, int x0, int y0, int x1, int y1)
    {
        long dx = (long)x1 - x0, dy = (long)y1 - y0;
        int steps = (int)Math.Max(1, (Math.Max(Math.Abs(dx), Math.Abs(dy)) + Unit / 2 - 1) / (Unit / 2));
        int from = 1, to = steps;
        // Where the plane past the grid is open (space-layers), only the grid and the reach stop a body: both ends' bodies in the
        // plane, so is every one between, and only the steps whose body may touch the grid are walked, however far the way.
        if (Plane.Left < 0 && InPlane(s, x0, y0))
        {
            if (!InPlane(s, x1, y1)) return false;
            long half = s.Width * Unit / 2, height = s.Height * Unit;
            if (Crossing(x0, y0, dx, dy, -half - Unit, -Unit, (long)_grid.Width * Unit + half + Unit, (long)_grid.Height * Unit + height + Unit)
                is not var (lo, hi)) return true;
            (from, to) = ((int)Math.Max(1, lo * steps / Along - 1), (int)Math.Min(steps, hi * steps / Along + 1));
        }
        for (int i = from; i <= to; i++)
            if (Overlaps(s, x0 + (int)(dx * i / steps), y0 + (int)(dy * i / steps))) return false;
        return true;
    }

    /// <summary>Whether a body of <paramref name="s"/> with its bottom middle at (<paramref name="x"/>, <paramref name="y"/>) lies wholly in the <see cref="Plane"/>.</summary>
    private bool InPlane(Spec.Shape s, int x, int y)
    {
        int half = s.Width * Unit / 2;
        var plane = Plane;
        return plane.Contains(Spot.Down(x - half, Unit), Spot.Down(y - s.Height * Unit, Unit)) && plane.Contains(Spot.Down(x + half - 1, Unit), Spot.Down(y - 1, Unit));
    }

    /// <summary>The fractions of a way that <see cref="Crossing"/> counts in: a way is <c>Along</c> long.</summary>
    private const long Along = 1 << 20;

    /// <summary>
    /// The part of the way from (<paramref name="x"/>, <paramref name="y"/>) by (<paramref name="run"/>, <paramref name="rise"/>) that may
    /// lie within the box, open at its sides, as fractions of <see cref="Along"/>, widened a little either way; null for none.
    /// </summary>
    private static (long Lo, long Hi)? Crossing(long x, long y, long run, long rise, long left, long top, long right, long bottom)
    {
        long lo = 0, hi = Along;
        foreach (var (from, by, min, max) in (ReadOnlySpan<(long, long, long, long)>)[(x, run, left, right), (y, rise, top, bottom)])
        {
            if (by == 0)
            {
                if (from <= min || from >= max) return null;
                continue;
            }
            long a = Floor((min - from) * Along, by), b = Floor((max - from) * Along, by);
            lo = Math.Max(lo, Math.Min(a, b) - 1);
            hi = Math.Min(hi, Math.Max(a, b) + 2);
        }
        return lo <= hi ? (Math.Max(0, lo), Math.Min(Along, hi)) : null;
    }

    /// <summary><paramref name="a"/> over <paramref name="b"/>, rounded down.</summary>
    private static long Floor(long a, long b) => a / b - (a % b != 0 && (a < 0) != (b < 0) ? 1 : 0);

    /// <summary>Peer <paramref name="peer"/>'s hero's reported spot as a column and row, on the grid or past it; null for none.</summary>
    internal (int X, int Y)? HeroAt(int peer, bool awake = false) =>
        _crew.HeroOf(peer) is { } hero && (!awake || hero.Out == 0) ? (hero.At.X, hero.At.Y) : null;

    private void Live()
    {
        var s = State;
        Linger();
        // Those killed by this tick's commands go first, as if gone the moment they died.
        s.Creatures.RemoveAll(c => c.Dead);
        if ((Rules.Guards.Count > 0 || Rules.Nests.Count > 0) && _debris.Pieces.Count > 0 && _debris.Pieces[^1].Id > s.Watermark) GuardNewPieces();
        // A surface with no life, none let out or asleep and no patch left runs nothing and draws nothing: aboard, only a guarded or
        // nested kind drifting in draws.
        if (s.Creatures.Count == 0 && s.Patches.Count == 0 && s.Nests.Count == 0 && Habitats.Count == 0 && _built.Posts.Count == 0 && !AnyHunted()) return;
        s.Clock += 1;
        FindHeroes();
        Fume();
        PickSearcher();
        var all = s.Creatures;
        int kept = 0;
        for (int i = 0; i < all.Count; i++)
        {
            var creature = all[i];
            var spec = Spec.Get(creature.Species);
            // A vessel's guard is never swept: a vessel is wider than a keep box.
            bool gone = spec.Lifetime switch { Spec.Lifetime.Hunter => Gone(creature, spec), Spec.Lifetime.Aboard => false, _ => !Kept(creature) };
            if (gone) continue;
            // Gone here, never by the Dead mark, which is not saved and rolls a drop.
            if (spec.Lifetime == Spec.Lifetime.Posted && StoodDown(creature, spec)) continue;
            Behave(creature, spec);
            // Dead by its own step, its wreck gone: the mark is not saved, so kept it would load alive and die again.
            if (!creature.Dead) all[kept++] = creature;
        }
        all.RemoveRange(kept, all.Count - kept);
        WakeNests();
        if (s.Clock % Spec.Beat != 0) return;
        Posted();
        if (Habitats.Count > 0) Spawn();
        Bounty();
    }

    /// <summary>Whether <paramref name="c"/>, posted, goes with nothing given: its post or its relic gone, or its drive calmed.</summary>
    private bool StoodDown(Creature c, Spec.Species spec)
    {
        if (_built.PostAt(c.Recall(PostKey)) == null) return true;
        int relic = c.Recall(RelicKey);
        foreach (var r in _built.Relics)
            if (r.Cell == relic && r.Taken) return true;
        return spec.Brain[c.Drive] is Spec.Ward ward && WardDrive.Calmed(this, c, ward);
    }

    /// <summary>Whether an awake hero's reported cell is in the arena of <paramref name="c"/>'s post; false with its post gone.</summary>
    internal bool HeroInArena(Creature c)
    {
        if (_built.PostAt(c.Recall(PostKey)) is not { } post) return false;
        var arena = ArenaOf(post);
        for (int i = 0; i < _heroes.Count; i++)
            if (_awake[i] && arena.Contains(_heroes[i].X, _heroes[i].Y)) return true;
        return false;
    }

    /// <summary>Every hero's reported spot, in id order, as a column and row, on the grid or past it (space-layers).</summary>
    private void FindHeroes()
    {
        _heroes.Clear();
        _awake.Clear();
        _peers.Clear();
        var heroes = _crew.Heroes;
        for (int i = 0; i < heroes.Count; i++)
        {
            var at = heroes[i].At;
            _heroes.Add((at.X, at.Y));
            _awake.Add(heroes[i].Out == 0);
            _peers.Add(heroes[i].Id);
        }
    }

    /// <summary>
    /// Peer <paramref name="peer"/>'s hero's reported spot while it is out (companion-fights): awake, in open space, past the grid
    /// too. A room with no back wall, afloat as it is, is not out.
    /// </summary>
    internal (int X, int Y)? OutAt(int peer) => HeroAt(peer, awake: true) is { } at && InOpen(at) ? at : null;

    private bool InOpen((int X, int Y) at) => _rooms.RoomAt(new Spot(at.X, at.Y)) == Stillwake.Sim.Rooms.RoomsModule.Space;

    /// <summary>The hero out (<see cref="OutAt"/>) nearest cell (<paramref name="x"/>, <paramref name="y"/>) by box distance, the first in id order at a tie; null for none.</summary>
    internal (int Peer, (int X, int Y) At, int Distance)? NearestOut(int x, int y)
    {
        (int Peer, (int X, int Y) At, int Distance)? nearest = null;
        for (int i = 0; i < _heroes.Count; i++)
        {
            var at = _heroes[i];
            if (!_awake[i] || !InOpen(at)) continue;
            int d = Math.Max(Math.Abs(x - at.X), Math.Abs(y - at.Y));
            if (nearest is { } best && d >= best.Distance) continue;
            nearest = (_peers[i], at, d);
        }
        return nearest;
    }

    private static bool Within(int x, int y, (int X, int Y) at, HalfBox box) => Math.Abs(x - at.X) <= box.X && Math.Abs(y - at.Y) <= box.Y;

    /// <summary>
    /// Whether <paramref name="c"/> stays, by the cell under its middle: in some hero's keep box, seen there this tick; else within
    /// some hero's hard box and seen less than <c>Creatures.Linger</c> ago. With no hero on the surface, none stays.
    /// </summary>
    private bool Kept(Creature c)
    {
        int x = Spot.Down(c.X, Unit), y = Spot.Down(c.Y - 1, Unit);
        bool near = false;
        foreach (var at in _heroes)
        {
            if (Within(x, y, at, Spec.Keep))
            {
                c.SeenAt = State.Clock;
                return true;
            }
            near |= Within(x, y, at, Spec.Hard);
        }
        return near && State.Clock - c.SeenAt < Spec.Linger;
    }

    /// <summary>
    /// A tick of <paramref name="c"/>: freed by its body, else its act's clock, or the drives above the one in charge asked — one that
    /// takes over starts its clock next tick — and its drive's clock, under an act made on the move too; then its body's steering and move.
    /// </summary>
    private void Behave(Creature c, Spec.Species spec)
    {
        var body = RuleBook.Body(spec.Body);
        if (body.Unstick(this, c, spec.Body)) return;
        bool grounded = body.Grounded(this, c, spec.Body);
        for (int i = 0; i < spec.Brain.Count; i++) RuleBook.Drive(spec.Brain[i]).Reflex(this, c, spec, spec.Brain[i]);
        bool drives = true;
        if (c.Act is { } act)
        {
            var mv = spec.Moves[act.Move];
            RuleBook.Move(mv).Count(this, c, spec, mv, grounded);
            // A move made on the move leaves its drive steering, the tick it ends too.
            drives = RuleBook.Drive(spec.Brain[c.Drive]).Afoot(mv) && (c.Act == null || c.Act == act);
        }
        if (drives)
        {
            var now = spec.Brain[c.Drive];
            if (FirstWanting(c, spec, below: c.Drive) is int over and >= 0) TakeOver(c, spec, over);
            else if (!RuleBook.Drive(now).Run(this, c, spec, now)) TakeOver(c, spec, Fallback(spec, c));
            // Its drive may have begun an act this tick: the act's clock starts next tick.
            else if (c.Act == null)
            {
                if (c.DriveLeft > 0) c.DriveLeft -= 1;
                var d = spec.Brain[c.Drive];
                if (c.DriveLeft == 0 && !RuleBook.Drive(d).Next(this, c, spec, d)) TakeOver(c, spec, Fallback(spec, c));
            }
        }
        body.Step(this, c, spec, grounded);
    }

    /// <summary>The first drive from the top of <paramref name="spec"/>'s brain, above <paramref name="below"/>, that wants <paramref name="c"/>; -1 for none.</summary>
    internal static int FirstWanting(Creature c, Spec.Species spec, int below)
    {
        for (int i = 0; i < below; i++)
            if (RuleBook.Drive(spec.Brain[i]).Wants(c, spec.Brain[i])) return i;
        return -1;
    }

    /// <summary>The drive that takes <paramref name="c"/> when the one in charge yields, or when it is born: the first that wants it.</summary>
    internal static int Fallback(Spec.Species spec, Creature c) =>
        FirstWanting(c, spec, spec.Brain.Count) is int at and >= 0 ? at : throw new InvalidOperationException($"creatures: nothing in {spec.Id}'s brain wants it");

    private void TakeOver(Creature c, Spec.Species spec, int at)
    {
        (c.Drive, c.Step) = (at, 0);
        RuleBook.Drive(spec.Brain[at]).Enter(this, c, spec.Brain[at]);
    }

    /// <summary>Drive <paramref name="at"/> claims <paramref name="c"/> for <paramref name="left"/> ticks.</summary>
    internal void Claim(Creature c, int at, int left) => (c.Drive, c.Step, c.DriveLeft) = (at, 0, left);

    /// <summary><paramref name="c"/> bolting <paramref name="away"/> at its run, or faster if the knock already sends it so.</summary>
    internal void Bolt(Creature c, Spec.Species spec, int away) => c.VX = away * Math.Max(Math.Abs(c.VX), ((Spec.Walker)spec.Body).Run);

    /// <summary>
    /// <paramref name="c"/>'s act ended: the drive that began it is told, <paramref name="c"/> to go <paramref name="way"/>,
    /// hopping back when <paramref name="hop"/>.
    /// </summary>
    internal void EndAct(Creature c, Spec.Species spec, int way, bool hop)
    {
        c.Act = null;
        var d = spec.Brain[c.Drive];
        RuleBook.Drive(d).Ended(this, c, spec, d, way, hop);
    }

    /// <summary>
    /// <paramref name="c"/> escaping <paramref name="way"/> at its run, its move spent (0103), hopping when <paramref name="hop"/>:
    /// recoiling off the hero it struck.
    /// </summary>
    internal void Escape(Creature c, Spec.Species spec, int way, bool hop)
    {
        int at = IndexOf<Spec.Escape>(spec);
        Claim(c, at, ((Spec.Escape)spec.Brain[at]).Ticks);
        c.VX = way * ((Spec.Walker)spec.Body).Run;
        if (hop && c.VY >= 0) c.VY = -spec.Life.Hop;
    }

    /// <summary>The place in <paramref name="spec"/>'s brain of its first drive of kind <typeparamref name="D"/>.</summary>
    internal static int IndexOf<D>(Spec.Species spec) where D : Spec.Drive
    {
        for (int i = 0; i < spec.Brain.Count; i++)
            if (spec.Brain[i] is D) return i;
        throw new InvalidOperationException($"creatures: {spec.Id} has no {typeof(D).Name}");
    }

    /// <summary>
    /// Whether <paramref name="c"/>, turning from <paramref name="way"/>, is cornered (0103): the nearest hero within
    /// <paramref name="reach"/> cells by box distance, and on the side it would turn to.
    /// </summary>
    internal bool Cornered(Creature c, int way, int reach) =>
        Nearest(c) is ({ } hero, int d) && d <= reach && Math.Sign(Middle(hero.X) - c.X) == -way;

    /// <summary>The middle of column <paramref name="x"/>, in thousandths of a cell.</summary>
    internal int Middle(int x) => x * Unit + Unit / 2;

    /// <summary>The hero nearest <paramref name="c"/> by box distance in cells, the first in id order at a tie, and how far; none with none on the grid.</summary>
    internal ((int X, int Y)? Hero, int Distance) Nearest(Creature c, bool awake = false)
    {
        int x = Spot.Down(c.X, Unit), y = Spot.Down(c.Y - 1, Unit);
        (int X, int Y)? nearest = null;
        int best = int.MaxValue;
        for (int i = 0; i < _heroes.Count; i++)
        {
            var at = _heroes[i];
            if (awake && !_awake[i]) continue;
            int d = Math.Max(Math.Abs(x - at.X), Math.Abs(y - at.Y));
            if (d >= best) continue;
            (best, nearest) = (d, at);
        }
        return (nearest, best);
    }

    /// <summary>
    /// Whether nothing solid lies on the straight line from <paramref name="c"/>'s middle to the middle of cell <paramref name="at"/>,
    /// walked as a shot's step is (<see cref="Rays.Walk"/>): what a lurker on the ground sees by (cave-hostiles).
    /// </summary>
    internal bool InLine(Creature c, Spec.Species spec, (int X, int Y) at) => Sees(c.X, c.Y - spec.Body.Height * Unit / 2, at);

    /// <summary>Whether nothing solid lies on the straight line from (<paramref name="x"/>, <paramref name="y"/>), in thousandths of a cell, to the middle of cell <paramref name="at"/>.</summary>
    internal bool Sees(int x, int y, (int X, int Y) at) => FirstSolid(x, y, Middle(at.X), Middle(at.Y)) == null;

    /// <summary>
    /// The first spot that stops a line (<see cref="Stops"/>) on the straight line from (<paramref name="x0"/>, <paramref name="y0"/>) to
    /// (<paramref name="x1"/>, <paramref name="y1"/>), walked as a shot's step is (<see cref="Rays.Walk"/>); null for none.
    /// </summary>
    internal Spot? FirstSolid(int x0, int y0, int x1, int y1)
    {
        long run = (long)x1 - x0, rise = (long)y1 - y0;
        // Where the plane past the grid is open (space-layers), nothing past it stops a line: only its part over the grid is walked.
        if (Plane.Left < 0)
        {
            if (Crossing(x0, y0, run, rise, -2 * Unit, -2 * Unit, (_grid.Width + 2L) * Unit, (_grid.Height + 2L) * Unit) is not var (lo, hi)) return null;
            long skipX = run * lo / Along, skipY = rise * lo / Along;
            (x0, y0, run, rise) = (x0 + (int)skipX, y0 + (int)skipY, run * hi / Along - skipX, rise * hi / Along - skipY);
        }
        Spot? first = null;
        Rays.Walk(x0, y0, run, rise, at =>
        {
            if (!Stops(at)) return false;
            first = at;
            return true;
        });
        return first;
    }

    /// <summary>
    /// Whether <paramref name="at"/> stops a shot or a line of sight: on the grid, what stops a creature (<see cref="Solid(int, int)"/>);
    /// past it, the grid's answer: open space on the ship, solid past a planet's or a vessel's edge (space-layers).
    /// </summary>
    internal bool Stops(Spot at) => _grid.CellOf(at) != null ? Solid(at.X, at.Y) : _grid.Solid(at);

    /// <summary>
    /// Away from the hero nearest <paramref name="c"/> by box distance in cells, the first in id order at a tie; level with it, or
    /// with none, the way it was going.
    /// </summary>
    internal int FleeWay(Creature c)
    {
        if (Nearest(c).Hero is { } hero && c.X != Middle(hero.X)) return Math.Sign(c.X - Middle(hero.X));
        return c.VX >= 0 ? 1 : -1;
    }

    /// <summary>Whether a body of <paramref name="s"/> with its bottom middle at (<paramref name="x"/>, <paramref name="y"/>) is in anything solid (<see cref="Solid(int, int)"/>).</summary>
    internal bool Overlaps(Spec.Shape s, int x, int y)
    {
        int half = s.Width * Unit / 2;
        int left = Spot.Down(x - half, Unit), right = Spot.Down(x + half - 1, Unit);
        int top = Spot.Down(y - s.Height * Unit, Unit), bottom = Spot.Down(y - 1, Unit);
        for (int row = top; row <= bottom; row++)
            for (int column = left; column <= right; column++)
                if (Solid(column, row)) return true;
        return false;
    }

    /// <summary>
    /// Whether a body of <paramref name="s"/> with its bottom middle at (<paramref name="x"/>, <paramref name="y"/>) lies wholly in open
    /// space, in no room and nothing solid (catchers-space), and in the <see cref="Plane"/>: where a catcher may come, or blink to, where
    /// things float. Past the ship's grid, so is all of it (space-layers).
    /// </summary>
    internal bool InSpace(Spec.Shape s, int x, int y)
    {
        int half = s.Width * Unit / 2;
        int left = Spot.Down(x - half, Unit), right = Spot.Down(x + half - 1, Unit);
        int top = Spot.Down(y - s.Height * Unit, Unit), bottom = Spot.Down(y - 1, Unit);
        var plane = Plane;
        if (!plane.Contains(left, top) || !plane.Contains(right, bottom)) return false;
        for (int row = top; row <= bottom; row++)
            for (int column = left; column <= right; column++)
                if (_rooms.RoomAt(new Spot(column, row)) != Stillwake.Sim.Rooms.RoomsModule.Space) return false;
        return true;
    }

    /// <summary>Whether <paramref name="at"/> lies in a room, shut in from open space: a hero aboard, out of a catcher's reach. Never past the grid.</summary>
    internal bool InRoom((int X, int Y) at) => _rooms.RoomAt(new Spot(at.X, at.Y)) is >= 0;

    /// <summary>
    /// What stops a creature: anything solid (a wall, a floor, a shut doorway), as for a stack; past the grid, the grid's answer
    /// (open space on the ship, solid past a planet's or a vessel's edge), and past <c>Space.Reach</c> every way; on a planet, every
    /// column outside the build zone, the fog at its sides (fog-edges), so walking, leaping, a knock or a release never carries one
    /// in. A machine is not, as for a stack.
    /// </summary>
    internal bool Solid(int cell) => Solid(cell % _grid.Width, cell / _grid.Width);

    /// <inheritdoc cref="Solid(int)"/>
    internal bool Solid(int x, int y) =>
        x < -Content.Space.Reach || y < -Content.Space.Reach || x >= _grid.Width + Content.Space.Reach || y >= _grid.Height + Content.Space.Reach
        || Rules is PlanetType && (x < _grid.Zone.Left || x > _grid.Zone.Right)
        || _grid.Solid(new Spot(x, y));
}
