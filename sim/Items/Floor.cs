using Stillwake.Content;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Rooms;
using Tune = Stillwake.Content.Floor;

namespace Stillwake.Sim.Items;

/// <summary>Stacks on the floor (packages/sim/src/modules/items/floor.ts): laid down, moved a tick, merged.</summary>
internal static class FloorRules
{
    /// <summary>Thousandths of a cell: a stack's position and speed, as the hero's and debris's are.</summary>
    public const int Unit = 1000;

    /// <summary>
    /// Built up: anything solid, a wall, a floor or a shut doorway. A stack rests on one and is pushed out of one. A machine is not:
    /// a stack falls through it to the floor it stands on, where a hero finds it.
    /// </summary>
    private static bool Built(IGridQueries grid, int cell) =>
        Structures.Solid(grid.StructureAt(cell));

    /// <summary>Built, or off the grid where its edge is closed (<see cref="IGridQueries.Solid(Spot)"/>): what stops a stack. Open space off the ship's grid stops none.</summary>
    private static bool Blocks(IGridQueries grid, int x, int y) =>
        grid.CellOf(new Spot(x, y)) is int cell ? Built(grid, cell) : grid.Solid(new Spot(x, y));

    /// <summary>Whether the point (<paramref name="x"/>, <paramref name="y"/>), in thousandths, is in what stops a stack: a closed edge, or a built cell.</summary>
    private static bool InSolid(IGridQueries grid, int x, int y) => Blocks(grid, Spot.Down(x, Unit), Spot.Down(y, Unit));

    /// <summary>The bottom middle point of <paramref name="at"/>: where a stack laid on it lies.</summary>
    private static (int X, int Y) BottomMiddle(Spot at) => (at.X * Unit + Unit / 2, (at.Y + 1) * Unit);

    /// <summary>
    /// Lays <paramref name="stack"/> on spot <paramref name="at"/>, on the grid or off it, dropped by peer <paramref name="by"/>
    /// and thrown at <paramref name="vx"/>: as new stacks of at most the stack limit each, every one holding
    /// what its item holds of its own, from the spot's bottom middle, rising a little as they go (<paramref name="vy"/>
    /// given, at that); each part of <paramref name="body"/> when a hero left it where it died.
    /// </summary>
    public static void LayDown(ItemsState state, Stack stack, Spot at, int vx, IGridQueries grid, int by, Body? body = null, int? vy = null)
    {
        var (x, y) = BottomMiddle(at);
        int? cell = grid.CellOf(at);
        int limit = Content.Items.Get(stack.Item).Stack;
        for (int left = stack.Count; left > 0;)
        {
            int n = Math.Min(left, limit);
            state.Floor.Add(new FloorStack
            {
                Id = state.NextFloorId++,
                Item = stack.Item,
                Count = n,
                Charge = stack.Charge,
                Module = stack.Module,
                Cell = cell,
                X = x,
                Y = y,
                Vx = vx,
                Vy = vy ?? (vx == 0 ? 0 : -Tune.ThrowLift),
                By = by,
                At = state.Ticks,
                Body = body,
            });
            left -= n;
        }
    }

    /// <summary>
    /// Where a stack inside something built at <paramref name="from"/> is pushed out to: breadth-first
    /// through built cells, up to <see cref="Tune.PushReach"/> steps, the nearest open cell in a room;
    /// with none, the nearest open cell (space); ties by cell index. Null when nothing open is in reach.
    /// </summary>
    private static int? PushedTo(int from, IGridQueries grid, IRoomsQueries rooms)
    {
        int width = grid.Width, size = width * grid.Height;
        var seen = new List<int> { from };
        var layer = new List<int> { from };
        int? open = null;
        for (int step = 1; step <= Tune.PushReach && layer.Count > 0; step++)
        {
            var next = new List<int>();
            int? room = null, space = null;
            foreach (int c in layer)
            {
                int x = c % width;
                foreach (int n in new[] { c - width, x > 0 ? c - 1 : -1, x < width - 1 ? c + 1 : -1, c + width })
                {
                    if (n < 0 || n >= size || seen.Contains(n)) continue;
                    seen.Add(n);
                    if (Built(grid, n)) next.Add(n);
                    else if (rooms.RoomAt(n) >= 0) room = Math.Min(room ?? n, n);
                    else space = Math.Min(space ?? n, n);
                }
            }
            if (room != null) return room;
            open ??= space;
            layer = next;
        }
        return open;
    }

    /// <summary>
    /// A tick of one stack. Inside something built it is pushed out, still, into the cell
    /// <see cref="PushedTo"/> finds, or rises a cell with nothing open in reach. Afloat in space it flies on as
    /// it was thrown, and out past the hull (no back wall behind it) drifts back past the moving ship. Elsewhere it falls by
    /// <paramref name="gravity"/> a tick, its surface's (0076), bounces off what is built by what it is made of, and slides to a stop on what it lands on. Whether it is
    /// still in the world: on the grid, or off it in open space; past a closed edge (a planet's, a vessel's) it is gone.
    /// </summary>
    private static bool Move(FloorStack s, IGridQueries grid, IRoomsQueries rooms, int gravity)
    {
        int row = Spot.Down(s.Y - 1, Unit);
        var at = s.Spot;
        if (InSolid(grid, s.X, s.Y - 1))
        {
            // Pushed out only on the grid: in a closed edge it is gone below.
            if (s.Cell is int cell && PushedTo(cell, grid, rooms) is int to) (s.X, s.Y) = BottomMiddle(grid.SpotOf(to));
            else if (row > 0) s.Y -= Unit;
            s.Vx = 0;
            s.Vy = 0;
        }
        else if (rooms.Afloat(at))
        {
            // Before a back wall, or in a room, it is inside the ship, moving with it: it drifts only out past the hull.
            bool outside = (s.Cell is not int cell || grid.BackLayer[cell] != Back.Wall) && rooms.RoomAt(at) == Rooms.RoomsModule.Space;
            s.X += s.Vx - (outside ? Tune.SpaceDrift : 0);
            s.Y += s.Vy;
        }
        else
        {
            s.Vy = Math.Min(s.Vy + gravity, Tune.MaxFall);
            int nx = s.X + s.Vx;
            if (!InSolid(grid, nx, s.Y - 1)) s.X = nx;
            else s.Vx = Bounced(-s.Vx, s.Item);
            int x = Spot.Down(s.X, Unit);
            if (s.Vy > 0)
            {
                int to = s.Y + s.Vy;
                bool landed = false;
                for (int r = row + 1; r <= Spot.Down(to - 1, Unit); r++)
                {
                    if (!Blocks(grid, x, r)) continue;
                    s.Y = r * Unit;
                    s.Vy = Bounced(-s.Vy, s.Item);
                    landed = true;
                    break;
                }
                if (!landed) s.Y = to;
            }
            else if (s.Vy < 0)
            {
                int to = s.Y + s.Vy;
                if (InSolid(grid, s.X, to - 1)) s.Vy = 0;
                else s.Y = to;
            }
            // Resting on something: it slides to a stop.
            if (s.Vy == 0 && Blocks(grid, x, Spot.Down(s.Y - 1, Unit) + 1))
                s.Vx = Math.Sign(s.Vx) * Math.Max(0, Math.Abs(s.Vx) - Tune.Friction);
        }
        // Off the grid it floats on where space is open (the ship's); past a closed edge, a planet's or a vessel's, it is gone.
        var now = s.Spot;
        s.Cell = grid.CellOf(now);
        return s.Cell != null || !grid.Solid(now);
    }

    /// <summary>
    /// <paramref name="speed"/>, turned back off what a stack of <paramref name="item"/> hit, cut to the share its make keeps
    /// (<see cref="Tune.BounceOf"/>), rounded toward none; none once below <see cref="Tune.BounceLeast"/>.
    /// </summary>
    private static int Bounced(int speed, string item)
    {
        int kept = speed * Tune.BounceOf(item) / 1000;
        return Math.Abs(kept) < Tune.BounceLeast ? 0 : kept;
    }

    /// <summary>
    /// A tick of the floor: each stack moves, in id order, and one past a closed edge is gone for good; off the ship's grid it
    /// floats on (Debris lets floating loot go, space-layers). A body's stack is gone <see cref="Tune.BodyLasts"/> ticks after its death, wherever it
    /// is, and any other <see cref="Tune.Lasts"/> ticks after it was dropped. Then stacks of one item at rest in a
    /// cell of the grid merge into the oldest, up to its limit, only within one body or outside any; the one merged into lies on
    /// from the later drop.
    /// </summary>
    public static void Settle(ItemsState state, IGridQueries grid, IRoomsQueries rooms, int gravity)
    {
        var kept = new List<FloorStack>();
        foreach (var s in state.Floor)
        {
            if (s.Body is { } body ? state.Ticks - body.Died >= Tune.BodyLasts : state.Ticks - s.At >= Tune.Lasts) continue;
            if (!Move(s, grid, rooms, gravity)) continue;
            bool resting = s.Vx == 0 && s.Vy == 0;
            foreach (var into in kept)
            {
                if (!resting || s.Cell == null || into.Cell != s.Cell || into.Item != s.Item || into.Body != s.Body) continue;
                if (into.Vx != 0 || into.Vy != 0 || !Stacks.Alike(into.AsStack(), s.AsStack())) continue;
                int n = Math.Min(s.Count, Content.Items.Get(s.Item).Stack - into.Count);
                into.Count += n;
                s.Count -= n;
                if (n > 0) into.At = Math.Max(into.At, s.At);
            }
            if (s.Count > 0) kept.Add(s);
        }
        state.Floor = kept;
    }
}
