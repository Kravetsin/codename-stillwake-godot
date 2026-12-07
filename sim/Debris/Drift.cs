using Stillwake.Content;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Knowledge;
using Stillwake.Sim.Sky;

namespace Stillwake.Sim.Debris;

/// <summary>
/// The debris module's system: pieces drift and are gone, and each zone of <c>Debris.Zones</c> spawns on
/// its beat, the stream by the hull, the far field round every hero (0052) and the asteroid band (0054).
/// </summary>
public sealed partial class DebrisModule
{
    /// <summary>The columns and rows the hull spans, every cell with a structure in it but a vessel's (generated-vessels); null for none.</summary>
    private (int Left, int Right, int Top, int Bottom)? _hull;
    /// <summary>The grid's <c>Version</c> <see cref="_hull"/> was found at: found again only when it moves.</summary>
    private int _hullAt = int.MinValue;
    /// <summary>Where each hero is this tick, by its reported spot, on the grid or off it, in id order; refilled every tick.</summary>
    private readonly List<(int X, int Y)> _heroes = [];

    /// <summary>How many of the last catches <see cref="_caught"/> keeps: more than four heroes each emptying a full net on one tick.</summary>
    public const int CaughtKept = 64;
    /// <summary>
    /// The last catches, oldest first: each piece, its catcher and what it put into the inventory, by a grab or a collect of a
    /// net's entry. Never saved nor hashed, read by nothing in the sim; only the client asks it (<see cref="CaughtFrom"/>), for
    /// its own grabs and collects just run.
    /// </summary>
    private readonly List<(int Piece, int By, IReadOnlyList<(string Item, int Count)> Gave)> _caught = [];

    /// <summary>
    /// The hull is found again after a create and a load, and the nets looked at again: the grid's version starts over then. The
    /// catches before are forgotten.
    /// </summary>
    public override void Rebuild()
    {
        _hullAt = int.MinValue;
        _heldAt = int.MinValue;
        _caught.Clear();
        RebuildLines();
    }

    internal (int Left, int Right, int Top, int Bottom)? Hull()
    {
        if (_grid.Version == _hullAt) return _hull;
        // Followed by the grid's log (0051): only a structure cell emptied on the box's edge makes it look again, and then at that edge's lines.
        var changes = _hullAt == int.MinValue ? null : _grid.ChangedSince(_hullAt);
        _hull = changes == null ? HullOf() : Follow(_hull, changes);
        _hullAt = _grid.Version;
        return _hull;
    }

    /// <summary>Whether <paramref name="cell"/> holds a structure: the ship's hull, which the stream passes by.</summary>
    private bool IsHull(int cell) => _grid.StructureLayer[cell] != Structure.Empty;

    /// <summary><paramref name="hull"/> after <paramref name="changes"/>: grown over every structure come, its edges moved in past lines left empty.</summary>
    private (int Left, int Right, int Top, int Bottom)? Follow((int Left, int Right, int Top, int Bottom)? hull, IReadOnlyList<CellChange> changes)
    {
        int width = _grid.Width;
        bool edge = false;
        foreach (var change in changes)
        {
            if ((change.Layers & GridLayers.Structure) == 0) continue;
            int x = change.Cell % width, y = change.Cell / width;
            if (IsHull(change.Cell))
                hull = hull is { } h ? (Math.Min(h.Left, x), Math.Max(h.Right, x), Math.Min(h.Top, y), Math.Max(h.Bottom, y)) : (x, x, y, y);
            else if (hull is { } h && (x == h.Left || x == h.Right || y == h.Top || y == h.Bottom))
                edge = true;
        }
        return edge && hull is { } box ? Tighten(box) : hull;
    }

    /// <summary><paramref name="box"/> with each edge moved in past every line of it holding no structure; null when none is left.</summary>
    private (int Left, int Right, int Top, int Bottom)? Tighten((int Left, int Right, int Top, int Bottom) box)
    {
        int width = _grid.Width;
        var (left, right, top, bottom) = box;
        while (top <= bottom && !Any(top * width + left, 1, right - left + 1)) top++;
        while (bottom >= top && !Any(bottom * width + left, 1, right - left + 1)) bottom--;
        if (top > bottom) return null;
        while (!Any(top * width + left, width, bottom - top + 1)) left++;
        while (!Any(top * width + right, width, bottom - top + 1)) right--;
        return (left, right, top, bottom);
    }

    /// <summary>Whether any of <paramref name="count"/> cells from <paramref name="from"/>, <paramref name="step"/> apart, holds a structure of the hull.</summary>
    private bool Any(int from, int step, int count)
    {
        for (int i = 0, cell = from; i < count; i++, cell += step)
            if (IsHull(cell)) return true;
        return false;
    }

    /// <summary>The binary search of <paramref name="id"/> among the pieces, in id order as they spawned; -1 for none.</summary>
    private int IndexOf(int id)
    {
        var pieces = State.Pieces;
        int lo = 0, hi = pieces.Count - 1;
        while (lo <= hi)
        {
            int mid = lo + (hi - lo) / 2, at = pieces[mid].Id;
            if (at == id) return mid;
            if (at < id) lo = mid + 1;
            else hi = mid - 1;
        }
        return -1;
    }

    /// <summary>The zone of that id in <c>Debris.Zones</c>; a piece of no zone there is our bug.</summary>
    private static DebrisZone ZoneOf(string id)
    {
        var zones = Content.Debris.Zones;
        for (int i = 0; i < zones.Count; i++)
            if (zones[i].Id == id) return zones[i];
        throw new InvalidOperationException($"debris: a piece of zone '{id}', which is not in Debris.Zones");
    }

    private void Drift()
    {
        var s = State;
        // Before anything moves or is caught: a net gone this tick lets go of its pieces, and catches nothing more.
        DropGone();
        // A world begins with pieces already on their way, as if the ship had drifted a while.
        if (s.Clock == 0 && s.AtStart > 0 && Rules.Debris && Hull() is { } first)
        {
            var ship = Content.Debris.Ship;
            for (int i = 0; i < Math.Min(s.AtStart, ship.Max); i++) SpawnByHull(ship, (ByHull)ship.Anchor, first, along: true);
        }
        s.Clock += 1;
        FindHeroes();
        // A holder gone, out or reported off into a room lets go before anything moves (debris-physics).
        DropLetGo();
        // Moved by its motion, then gone by its zone's rule (Gone) or caught in a net, in id order; the line on one gone dropped with
        // it. Space has no edge (space-layers): only the reach, which nothing is placed past, ends a piece's way.
        var pieces = s.Pieces;
        bool nets = _grid.MachinesWith(MachineTrait.Catches).Count > 0;
        int kept = 0;
        for (int i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            long x = (long)piece.X + piece.Vx, y = (long)piece.Y + piece.Vy;
            piece.Angle = (piece.Angle + piece.Spin) & 0xFFFF;
            // Past the reach an unlined piece is gone; a towed one is held at it, as a feed is (space-layers).
            var (rx, ry) = Reached(x, y);
            bool gone = (rx, ry) != (x, y) && LineOn(piece.Id) == null;
            if (!gone)
            {
                (piece.X, piece.Y) = (rx, ry);
                gone = Gone(piece);
            }
            if (gone)
            {
                // Past the ship unseen, a delivery is lost with its credits, and its good may be bought again (2026-11-08-mafia-deliveries).
                if (piece.Delivery != 0) _knowledgeOps.Delivered(piece.Delivery, lost: true);
                DropLineOn(piece.Id);
                continue;
            }
            if (nets && CatchInNet(piece))
            {
                DropLineOn(piece.Id);
                continue;
            }
            pieces[kept++] = piece;
        }
        pieces.RemoveRange(kept, pieces.Count - kept);
        // A planet has no debris drifting by (0076): no zone beats there, and no floating loot to let go.
        if (!Rules.Debris) return;
        LetFloatingGo();
        // Before the zones' beats, so ids keep ascending in spawn order.
        SpawnDelivery();
        _running = _sky.Now.Stretch;
        var zones = Content.Debris.Zones;
        for (int i = 0; i < zones.Count; i++)
        {
            // A stretch's zone beats only while it runs, its beat dropped between, so each run's first piece comes a beat after it starts.
            if (zones[i].Stretch is { } stretch && stretch != _running) DropBeat(zones[i]);
            else Beat(zones[i]);
        }
    }

    /// <summary>The stretch running this tick, as the zones' beats found it (<c>ISkyQueries.Now</c>); null for none.</summary>
    private string? _running;

    /// <summary>Forgets <paramref name="zone"/>'s beat, if it has one.</summary>
    private void DropBeat(DebrisZone zone)
    {
        var beats = State.Beats;
        for (int i = 0; i < beats.Count; i++)
            if (beats[i].Zone == zone.Id)
            {
                beats.RemoveAt(i);
                return;
            }
    }

    /// <summary>Every hero's reported spot, on the grid or off it, in id order, as a column and row.</summary>
    private void FindHeroes()
    {
        _heroes.Clear();
        var heroes = _crew.Heroes;
        for (int i = 0; i < heroes.Count; i++) _heroes.Add((heroes[i].At.X, heroes[i].At.Y));
    }

    private static bool Within(int x, int y, (int X, int Y) at, HalfBox box) => Math.Abs(x - at.X) <= box.X && Math.Abs(y - at.Y) <= box.Y;

    /// <summary>
    /// The point (<paramref name="x"/>, <paramref name="y"/>), in thousandths of a cell, clamped to within <c>Space.Reach</c> of the
    /// grid (space-layers), so every position stays an <c>int</c>.
    /// </summary>
    private (int X, int Y) Reached(long x, long y)
    {
        const long reach = (long)Content.Space.Reach * Unit;
        return ((int)Math.Clamp(x, -reach, (long)_grid.Width * Unit + reach - 1), (int)Math.Clamp(y, -reach, (long)_grid.Height * Unit + reach - 1));
    }

    /// <summary>
    /// Whether <paramref name="piece"/>, just moved, goes (space-layers): never on a line, towed wherever it is; round the heroes by
    /// <see cref="Kept"/>; by the hull, the stream's only once no hero sees it outside the stream's box (<see cref="OutOfStream"/>),
    /// never on its way in; a delivery's and the band's once past their end unseen.
    /// </summary>
    private bool Gone(Piece piece)
    {
        bool far = piece.Zone != Content.Debris.DeliveryZone && ZoneOf(piece.Zone).Anchor is AroundHeroes;
        if (LineOn(piece.Id) != null)
        {
            if (far) piece.SeenAt = State.Clock;
            return false;
        }
        var at = Spot.Under(piece.X, piece.Y);
        if (piece.Zone == Content.Debris.DeliveryZone) return piece.X < piece.End && !InView(at.X, at.Y);
        return ZoneOf(piece.Zone).Anchor switch
        {
            AroundHeroes around => !Kept(piece, at, around),
            ByHull stream => !InView(at.X, at.Y) && (Hull() is { } hull ? OutOfStream(at, hull, stream) : piece.X < piece.End),
            _ => piece.X < piece.End && !InView(at.X, at.Y),
        };
    }

    /// <summary>
    /// Whether <paramref name="at"/> is out of <paramref name="stream"/>'s box by <paramref name="hull"/> on the side a piece leaves it by:
    /// left of it, or above or below it once level with it or past it. Right of it a piece is still on its way in.
    /// </summary>
    private static bool OutOfStream(Spot at, (int Left, int Right, int Top, int Bottom) hull, ByHull stream) =>
        at.X < hull.Left - stream.Lead
        || at.X <= hull.Right + stream.Lead && (at.Y < hull.Top - stream.Margin || at.Y > hull.Bottom + stream.Margin);

    /// <summary>
    /// Whether a piece round the heroes at <paramref name="at"/> stays: in some hero's keep box, seen there this tick; else within
    /// some hero's hard box and seen less than its linger ago.
    /// </summary>
    private bool Kept(Piece piece, Spot at, AroundHeroes around)
    {
        if (Seen(at, around, out bool hard))
        {
            piece.SeenAt = State.Clock;
            return true;
        }
        return hard && State.Clock - piece.SeenAt < around.Linger;
    }

    /// <summary>Whether some hero's keep box of <paramref name="around"/> holds <paramref name="at"/>; <paramref name="hard"/>, whether some hero's hard box does.</summary>
    private bool Seen(Spot at, AroundHeroes around, out bool hard)
    {
        hard = false;
        foreach (var hero in _heroes)
        {
            if (Within(at.X, at.Y, hero, around.Keep))
            {
                hard = true;
                return true;
            }
            hard |= Within(at.X, at.Y, hero, around.Hard);
        }
        return false;
    }

    /// <summary>The far field's rule, which floating loot goes by too (space-layers).</summary>
    private static AroundHeroes FarRule => (AroundHeroes)Content.Debris.Far.Anchor;

    /// <summary>
    /// The box round the ship where floating loot counts as seen (space-layers): the build zone grown by the far field's keep box, so a
    /// stack thrown out of the airlock drifts past the ship as it always has.
    /// </summary>
    internal Box NearShip
    {
        get
        {
            var (zone, keep) = (_grid.Zone, FarRule.Keep);
            return new Box(zone.Left - keep.X, zone.Top - keep.Y, zone.Right + keep.X, zone.Bottom + keep.Y);
        }
    }

    /// <summary>Scratch for <see cref="LetFloatingGo"/>: the next tick's <c>StacksSeen</c>, swapped in, so no list is made a tick.</summary>
    private List<StackSeen> _seenNext = [];

    /// <summary>
    /// Floating loot's rule, owned here as it needs the heroes (space-layers): each floor stack in id order, a body's passed over (its
    /// <c>BodyLasts</c> stands), one near the ship (<see cref="NearShip"/>) seen always. Any other is seen while in some hero's keep
    /// box; one out of every hard box, or unseen for the far field's linger, is lost through <see cref="IItemsOps.Lose"/>, in id order.
    /// </summary>
    private void LetFloatingGo()
    {
        var floor = _held.Floor;
        var seen = State.StacksSeen;
        if (floor.Count == 0 && seen.Count == 0) return;
        var (near, rule, clock) = (NearShip, FarRule, State.Clock);
        var next = _seenNext;
        List<int>? lost = null;
        int j = 0;
        for (int i = 0; i < floor.Count; i++)
        {
            var stack = floor[i];
            while (j < seen.Count && seen[j].Stack < stack.Id) j++;
            var at = stack.Spot;
            if (stack.Body != null || near.Contains(at.X, at.Y)) continue;
            // Newly far: seen the tick before, when it was near the ship or came to be.
            var entry = j < seen.Count && seen[j].Stack == stack.Id ? seen[j] : new StackSeen { Stack = stack.Id, At = clock - 1 };
            if (Seen(at, rule, out bool hard)) entry.At = clock;
            if (!hard || clock - entry.At >= rule.Linger)
            {
                (lost ??= []).Add(stack.Id);
                continue;
            }
            next.Add(entry);
        }
        (State.StacksSeen, _seenNext) = (next, seen);
        seen.Clear();
        if (lost != null)
            foreach (int id in lost) _items.Lose(id);
    }

    /// <summary>
    /// On the zone's beat, its next beat set, then a piece by the hull, or one round each hero that may
    /// have one; a zone with no beat yet, new since the world was saved, is given one first.
    /// </summary>
    private void Beat(DebrisZone zone)
    {
        var s = State;
        Beat? beat = null;
        foreach (var b in s.Beats)
            if (b.Zone == zone.Id) beat = b;
        if (beat == null) s.Beats.Add(beat = new Beat { Zone = zone.Id, Next = s.Clock + zone.Every });
        if (s.Clock < beat.Next) return;
        // A stretch running thins the stream always by the hull (Stretch.Thins).
        int thins = zone.Stretch == null && zone.Anchor is ByHull && _running != null ? Rules.StretchOf(_running)!.Thins : 1;
        // No jitter, no draw: a beat that spawns nothing takes nothing from the world's Rng.
        beat.Next = s.Clock + thins * (zone.Every + (zone.Jitter > 0 ? (int)Random.Below((uint)zone.Jitter + 1) : 0));
        switch (zone.Anchor)
        {
            case ByHull byHull:
                // Found again on every beat, so a ship grown taller gets a taller stream.
                if (CountOf(zone) < zone.Max && Hull() is { } hull) SpawnByHull(zone, byHull, hull, along: false);
                break;
            case AroundHeroes around:
                if (Hull() is { } from) SpawnAround(zone, around, from);
                break;
            case HullBand band:
                if (CountOf(zone) < zone.Max && Hull() is { } by) SpawnInBand(zone, band, by);
                break;
        }
    }

    /// <summary>
    /// The first delivery on its way with no piece out, spawned on the ship's lane (2026-11-08-mafia-deliveries): at the stream's start, on
    /// the row of the lifepod's hatch (terminal-market), drifting as the slowest of the stream and gone at its end; once no delivery piece
    /// lies within <c>DeliveryGap</c> of that start, so a row of purchases spaces itself. No draw: the crew's own purchase, so not pushed
    /// out of a hero's view. With no hull, deliveries wait.
    /// </summary>
    private void SpawnDelivery()
    {
        var deliveries = _knowledge.Deliveries;
        if (deliveries.Count == 0 || Rules.Id != Content.Surfaces.Ship.Id) return;
        if (Hull() is not { } hull) return;
        int row = _crew.Spawn / _grid.Width;
        var s = State;
        int start = (hull.Right + Content.Debris.Lead) * Unit + Unit / 2;
        foreach (var piece in s.Pieces)
            if (piece.Delivery != 0 && Math.Abs(start - piece.X) < Content.Debris.DeliveryGap * Unit) return;
        // A handful at most: the scan is cheaper than an index kept in step.
        var next = deliveries.FirstOrDefault(d => !s.Pieces.Exists(p => p.Delivery == d.Id));
        if (next == null) return;
        Spawned(new Piece
        {
            Id = s.NextId,
            Zone = Content.Debris.DeliveryZone,
            Item = KindOf(next.Good),
            X = start,
            Y = row * Unit + Unit / 2,
            Speed = Content.Debris.Ship.DriftMin,
            Start = start,
            End = (hull.Left - Content.Debris.Lead) * Unit,
            Delivery = next.Id,
        });
        s.NextId += 1;
    }

    /// <summary>The piece a purchase of <paramref name="good"/> comes as: an upgrade a parcel, the confiscated container itself, anything else a crate.</summary>
    internal static string KindOf(string good) =>
        Content.Upgrades.Of(good) != null ? Content.Debris.Parcel
        : good == Content.Research.Confiscated ? Content.Research.Confiscated
        : Content.Debris.DeliveryCrate;

    /// <summary><paramref name="piece"/> put out, last in id order, moving at its own drift, turned and tumbling as its id says (<see cref="TumbleOf"/>).</summary>
    private void Spawned(Piece piece)
    {
        (piece.Vx, piece.Vy) = (-piece.Speed, 0);
        (piece.Angle, piece.Spin) = TumbleOf(piece.Id, piece.Item);
        State.Pieces.Add(piece);
    }

    private int CountOf(DebrisZone zone)
    {
        int n = 0;
        foreach (var piece in State.Pieces)
            if (piece.Zone == zone.Id) n++;
        return n;
    }

    /// <summary>
    /// A piece by the hull, drawn by the world's Rng: its row, kind and speed, then, <paramref name="along"/>,
    /// how far along its way it already is; otherwise at its start, pushed out of every hero's view (<see cref="Upstream"/>).
    /// </summary>
    private void SpawnByHull(DebrisZone zone, ByHull byHull, (int Left, int Right, int Top, int Bottom) hull, bool along)
    {
        var s = State;
        var (left, right, top, bottom) = hull;
        int from = top - byHull.Margin, to = bottom + byHull.Margin;
        int row = from + (int)Random.Below((uint)(to - from + 1));
        int column = right + byHull.Lead;
        var item = KindOf(zone, column, row, hull);
        int speed = zone.DriftMin + (int)Random.Below((uint)(zone.DriftMax - zone.DriftMin + 1));
        // Those a world begins with are out already, seen or not.
        int start = (along ? column : Upstream(column, row)) * Unit + Unit / 2;
        int end = (left - byHull.Lead) * Unit;
        Spawned(new Piece
        {
            Id = s.NextId,
            Zone = zone.Id,
            Item = item,
            X = along ? end + (int)Random.Below((uint)(start - end + 1)) : start,
            Y = row * Unit + Unit / 2,
            Speed = speed,
            Start = start,
            End = end,
        });
        s.NextId += 1;
    }

    /// <summary>
    /// A piece in the band by the hull, drawn by the world's Rng: its row, of the band's above the hull and
    /// then below it, its kind and its speed, on the grid or off it (space-layers). It drifts from its lead right of the hull, or past
    /// every hero's view, to as far left of it, as the stream does.
    /// </summary>
    private void SpawnInBand(DebrisZone zone, HullBand band, (int Left, int Right, int Top, int Bottom) hull)
    {
        var s = State;
        int rows = band.To - band.From + 1;
        int drawn = (int)Random.Below((uint)(2 * rows));
        int row = drawn < rows ? hull.Top - band.To + drawn : hull.Bottom + band.From + drawn - rows;
        int column = hull.Right + band.Lead;
        var item = KindOf(zone, column, row, hull);
        int speed = zone.DriftMin + (int)Random.Below((uint)(zone.DriftMax - zone.DriftMin + 1));
        int start = Upstream(column, row) * Unit + Unit / 2;
        Spawned(new Piece
        {
            Id = s.NextId,
            Zone = zone.Id,
            Item = item,
            X = start,
            Y = row * Unit + Unit / 2,
            Speed = speed,
            Start = start,
            End = (hull.Left - band.Lead) * Unit,
        });
        s.NextId += 1;
    }

    /// <summary>
    /// Round each hero in id order, out past every stream's box, that has fewer than its share in its keep
    /// box, while the zone is under its cap: a point on the ring round its reported spot, drawn as its
    /// side, the offset along it and the depth across, then a kind by the point's layer of space, in <c>home</c> by the tier
    /// its distance from the hull picks, and a speed; the piece keeps that layer. A point past the reach, in a stream's box or
    /// in any hero's view spawns nothing, its draws taken all the same; off the grid it spawns as on it (space-layers). It goes by <see cref="Kept"/>.
    /// </summary>
    private void SpawnAround(DebrisZone zone, AroundHeroes around, (int Left, int Right, int Top, int Bottom) hull)
    {
        var s = State;
        int count = CountOf(zone);
        foreach (var at in _heroes)
        {
            if (count >= zone.Max) return;
            if (InStream(at.X, at.Y, hull)) continue;
            int near = 0;
            foreach (var piece in s.Pieces)
                if (piece.Zone == zone.Id && Within(Spot.Down(piece.X, Unit), Spot.Down(piece.Y, Unit), at, around.Keep)) near++;
            if (near >= around.PerHero) continue;
            var (from, to) = (around.RingFrom, around.RingTo);
            int side = (int)Random.Below(4);
            bool across = side < 2;
            int span = across ? to.Y : to.X;
            int offset = (int)Random.Below((uint)(2 * span + 1)) - span;
            int depth = across
                ? from.X + (int)Random.Below((uint)(to.X - from.X + 1))
                : from.Y + (int)Random.Below((uint)(to.Y - from.Y + 1));
            int x = at.X + (across ? (side == 0 ? depth : -depth) : offset);
            int y = at.Y + (across ? offset : (side == 2 ? -depth : depth));
            string layer = LayerAt(new Spot(x, y));
            var item = KindOf(zone, x, y, hull, layer);
            int speed = zone.DriftMin + (int)Random.Below((uint)(zone.DriftMax - zone.DriftMin + 1));
            if (new Spot(x, y).Reached(_grid.Width, _grid.Height) != new Spot(x, y) || InStream(x, y, hull) || InView(x, y)) continue;
            int start = x * Unit + Unit / 2;
            Spawned(new Piece
            {
                Id = s.NextId,
                Zone = zone.Id,
                Layer = layer == Content.SpaceLayers.Home ? null : layer,
                Item = item,
                X = start,
                Y = y * Unit + Unit / 2,
                Speed = speed,
                Start = start,
                End = 0,
                SeenAt = s.Clock,
            });
            s.NextId += 1;
            count += 1;
        }
    }

    /// <summary>The id of the layer of space at <paramref name="at"/> by its altitude (space-layers); <c>home</c> on a kind without layers.</summary>
    private string LayerAt(Spot at) => Rules.Layers is { } layers ? Altitudes.LayerAt(layers, _grid.AltitudeOf(at)).Id : Content.SpaceLayers.Home;

    private bool InStream(int x, int y, (int Left, int Right, int Top, int Bottom) hull) => InStream(x, y, hull, Content.Debris.Zones, _running);

    /// <summary>
    /// Whether (<paramref name="x"/>, <paramref name="y"/>) is in the box of a zone of <paramref name="zones"/> by the hull: the hull grown by
    /// its lead across and its margin up and down; a stretch's zone only while <paramref name="running"/> is its stretch.
    /// </summary>
    internal static bool InStream(int x, int y, (int Left, int Right, int Top, int Bottom) hull, IReadOnlyList<DebrisZone> zones, string? running)
    {
        foreach (var zone in zones)
            if (zone.Anchor is ByHull h && (zone.Stretch == null || zone.Stretch == running)
                && x >= hull.Left - h.Lead && x <= hull.Right + h.Lead && y >= hull.Top - h.Margin && y <= hull.Bottom + h.Margin)
                return true;
        return false;
    }

    /// <summary>Whether some hero sees the spot (<paramref name="x"/>, <paramref name="y"/>) at the farthest zoom, round the spot it reported.</summary>
    private bool InView(int x, int y)
    {
        foreach (var at in _heroes)
            if (Within(x, y, at, Content.Debris.View)) return true;
        return false;
    }

    /// <summary>
    /// The column a piece by the hull starts in on <paramref name="row"/>: <paramref name="column"/>, or
    /// pushed right past every hero's view that holds it, so none sees it appear, on the grid or off it. A push
    /// may land in another hero's view: pushed on, each hero at most once, as the column only grows.
    /// </summary>
    private int Upstream(int column, int row)
    {
        var view = Content.Debris.View;
        for (bool pushed = true; pushed;)
        {
            pushed = false;
            foreach (var at in _heroes)
                if (Within(column, row, at, view))
                {
                    column = at.X + view.X + 1;
                    pushed = true;
                }
        }
        return column;
    }

    /// <summary>
    /// The zone's tier for a piece at (<paramref name="x"/>, <paramref name="y"/>): the last that starts at
    /// or within <c>max(dx, 2В·dy)</c> cells of the hull's box, <c>dx</c> and <c>dy</c> the cells past it.
    /// </summary>
    internal static DebrisTier TierOf(DebrisZone zone, int x, int y, (int Left, int Right, int Top, int Bottom) hull)
    {
        int dx = Math.Max(0, Math.Max(hull.Left - x, x - hull.Right));
        int dy = Math.Max(0, Math.Max(hull.Top - y, y - hull.Bottom));
        int d = Math.Max(dx, 2 * dy);
        var tier = zone.Tiers[0];
        for (int i = 1; i < zone.Tiers.Count; i++)
            if (zone.Tiers[i].From <= d) tier = zone.Tiers[i];
        return tier;
    }

    /// <summary>
    /// A kind drawn by weight, one draw, walking its kinds in order: <paramref name="layer"/>'s if the zone lists it (space-layers),
    /// else <see cref="TierOf"/>'s tier's.
    /// </summary>
    private string KindOf(DebrisZone zone, int x, int y, (int Left, int Right, int Top, int Bottom) hull, string layer = Content.SpaceLayers.Home)
    {
        var kinds = zone.KindsIn(layer) ?? TierOf(zone, x, y, hull).Kinds;
        int total = 0;
        foreach (var (_, weight) in kinds) total += weight;
        int roll = (int)Random.Below((uint)total);
        foreach (var (item, weight) in kinds)
        {
            if (roll < weight) return item;
            roll -= weight;
        }
        throw new InvalidOperationException("debris: a roll past the total weight");
    }

    /// <summary>
    /// The columns and rows the hull spans: every cell with a structure in it. None for no hull. Walked
    /// within the grid's <c>Built</c>, past which nothing stands, so it costs the ship and not the world,
    /// and only when the grid has changed since.
    /// </summary>
    internal (int Left, int Right, int Top, int Bottom)? HullOf()
    {
        int width = _grid.Width;
        var built = _grid.Built;
        (int Left, int Right, int Top, int Bottom)? hull = null;
        for (int y = built.Top; y <= built.Bottom; y++)
            for (int x = built.Left; x <= built.Right; x++)
            {
                if (!IsHull(y * width + x)) continue;
                hull = hull is { } h ? (Math.Min(h.Left, x), Math.Max(h.Right, x), h.Top, y) : (x, x, y, y);
            }
        return hull;
    }
}
