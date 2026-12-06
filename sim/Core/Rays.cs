using Stillwake.Content;

namespace Stillwake.Sim;

/// <summary>
/// A tool's fan of rays walked over the plane in whole numbers (the fan of rays, space-layers): from a point in thousandths of a
/// cell, each ray visits the spots it crosses in order, on the grid or past it, until the visitor says it stops there or its
/// range runs out: whether a place past the grid stops it is the visitor's word. A ray through a cell's exact corner visits both
/// spots beside it, the x one first, and stops if either stops it, so two cells touching at a corner close the gap between them.
/// The same walk for the sim and for the client's preview.
/// </summary>
public static class Rays
{
    /// <summary>Thousandths of a cell: what a point and a speed are in.</summary>
    public const int Cell = 1000;

    /// <summary>The direction of <paramref name="heading"/> (<see cref="Headings"/>) in thousandths: 0 along +x, 64 along +y (down).</summary>
    public static (int X, int Y) Direction(int heading) => (Sine(heading + Headings.Turn / 4), Sine(heading));

    /// <summary>Fine headings to the full turn (<see cref="Headings.Fine"/> to a step): what a slowly turning aim is kept in.</summary>
    public const int FineTurn = Headings.Turn * Headings.Fine;

    /// <summary>
    /// The direction of fine heading <paramref name="fine"/> in thousandths: its step's and the next's, mixed by how far it is
    /// between them, rounded toward zero.
    /// </summary>
    public static (int X, int Y) FineDirection(int fine)
    {
        int f = fine & (FineTurn - 1), step = f / Headings.Fine, part = f % Headings.Fine;
        var (ax, ay) = Direction(step);
        var (bx, by) = Direction(step + 1);
        return (ax + (bx - ax) * part / Headings.Fine, ay + (by - ay) * part / Headings.Fine);
    }

    /// <summary>
    /// The fine heading nearest the way (<paramref name="dx"/>, <paramref name="dy"/>): the step its direction leans most along, then
    /// the fine heading within two steps of it whose direction it crosses least, the lowest at a tie; 0 for no way.
    /// </summary>
    public static int FineHeadingTo(long dx, long dy)
    {
        if (dx == 0 && dy == 0) return 0;
        int step = 0;
        long most = long.MinValue;
        for (int h = 0; h < Headings.Turn; h++)
        {
            var (x, y) = Direction(h);
            long dot = x * dx + y * dy;
            if (dot > most) (most, step) = (dot, h);
        }
        int pick = step * Headings.Fine;
        long least = long.MaxValue;
        // The table rounded to thousandths may lean the step one off: the fine ones two steps either side are weighed.
        for (int f = (step - 2) * Headings.Fine; f <= (step + 2) * Headings.Fine; f++)
        {
            var (x, y) = FineDirection(f);
            long cross = Math.Abs(x * dy - y * dx);
            if (x * dx + y * dy > 0 && cross < least) (least, pick) = (cross, f);
        }
        return pick & (FineTurn - 1);
    }

    /// <summary>How far fine heading <paramref name="to"/> lies from <paramref name="from"/> the short way round: clockwise positive, half a turn positive.</summary>
    public static int FineApart(int from, int to)
    {
        int d = (to - from) & (FineTurn - 1);
        return d > FineTurn / 2 ? d - FineTurn : d;
    }

    /// <summary>The sine of <paramref name="heading"/> in thousandths, the quarter table mirrored to the whole turn.</summary>
    private static int Sine(int heading)
    {
        const int quarter = Headings.Turn / 4;
        int h = heading & (Headings.Turn - 1), step = h % quarter;
        return (h / quarter) switch
        {
            0 => Headings.Sines[step],
            1 => Headings.Sines[quarter - step],
            2 => -Headings.Sines[step],
            _ => -Headings.Sines[quarter - step],
        };
    }

    /// <summary>
    /// The heading of ray <paramref name="index"/> of <paramref name="weapon"/>'s fan aimed at <paramref name="heading"/>: its rays
    /// spread evenly over its arc, the first on the anticlockwise edge, each offset truncated toward zero; one ray goes straight.
    /// </summary>
    public static int HeadingOf(Weapon weapon, int heading, int index)
    {
        int n = weapon.Rays;
        int offset = n == 1 ? 0 : weapon.Arc * (2 * index - (n - 1)) / (2 * (n - 1));
        return (heading + offset) & (Headings.Turn - 1);
    }

    /// <summary>
    /// Walks every ray of <paramref name="weapon"/>'s fan from (<paramref name="x"/>, <paramref name="y"/>), in thousandths of a
    /// cell, aimed at <paramref name="heading"/>, in ray order (<see cref="Cast"/>); a spot met by several rays is visited by each.
    /// </summary>
    public static void Fan(int x, int y, int heading, Weapon weapon, Func<Spot, bool> stops)
    {
        for (int i = 0; i < weapon.Rays; i++) Cast(x, y, HeadingOf(weapon, heading, i), weapon.Range, stops);
    }

    /// <summary>
    /// Walks one ray from (<paramref name="x"/>, <paramref name="y"/>), in thousandths of a cell, along <paramref name="heading"/>
    /// for <paramref name="range"/> thousandths, its end truncated toward its start: <paramref name="stops"/> is asked of each spot
    /// it crosses, its start's first, but one it only touches at its end, and the ray ends at the first that answers true.
    /// </summary>
    public static void Cast(int x, int y, int heading, int range, Func<Spot, bool> stops)
    {
        var (dx, dy) = Direction(heading);
        Walk(x, y, (long)dx * range / Cell, (long)dy * range / Cell, stops);
    }

    /// <summary>
    /// Walks from (<paramref name="x"/>, <paramref name="y"/>) by (<paramref name="run"/>, <paramref name="rise"/>), all in
    /// thousandths of a cell, as <see cref="Cast"/> walks a ray: a shot's step (<see cref="ShotFlight"/>).
    /// </summary>
    public static void Walk(int x, int y, long run, long rise, Func<Spot, bool> stops) => Walk(x, y, run, rise, stops, null);

    /// <summary>
    /// <see cref="Walk(int, int, long, long, Func{Spot, bool})"/> for a visitor stopped nowhere outside <paramref name="within"/>: the same
    /// line and the same spots in it, in the same order, but the spots before the ray may first be in it go unvisited, and it ends once
    /// past it, so a ray from or to far off costs only its part over the box (space-layers). Null walks it all.
    /// </summary>
    public static void Walk(int x, int y, long run, long rise, Func<Spot, bool> stops, Box? within)
    {
        int sx = Math.Sign(run), sy = Math.Sign(rise);
        long ax = Math.Abs(run), ay = Math.Abs(rise);
        int cx = Spot.Down(x, Cell), cy = Spot.Down(y, Cell);
        // How far along each axis the ray goes to its next column and row line: compared across, as fractions of the ray.
        long nx = sx > 0 ? (cx + 1L) * Cell - x : (long)x - (long)cx * Cell;
        long ny = sy > 0 ? (cy + 1L) * Cell - y : (long)y - (long)cy * Cell;
        bool Stops(int cellX, int cellY) => stops(new Spot(cellX, cellY));

        if (within is { } box && !Skip(box, sx, sy, ax, ay, ref cx, ref cy, ref nx, ref ny)) return;
        if (Stops(cx, cy)) return;
        while (true)
        {
            bool alongX = sx != 0 && nx < ax, alongY = sy != 0 && ny < ay;
            if (!alongX && !alongY) return;
            int order = !alongX ? 1 : !alongY ? -1 : (nx * ay).CompareTo(ny * ax);
            if (order < 0)
            {
                cx += sx;
                nx += Cell;
            }
            else if (order > 0)
            {
                cy += sy;
                ny += Cell;
            }
            else
            {
                bool side = Stops(cx + sx, cy), below = Stops(cx, cy + sy);
                if (side || below) return;
                cx += sx;
                cy += sy;
                nx += Cell;
                ny += Cell;
            }
            if (within is { } past && Past(past, sx, sy, cx, cy)) return;
            if (Stops(cx, cy)) return;
        }
    }

    /// <summary>Whether a ray in the spot (<paramref name="cx"/>, <paramref name="cy"/>) going (<paramref name="sx"/>, <paramref name="sy"/>) never comes into <paramref name="box"/>.</summary>
    private static bool Past(Box box, int sx, int sy, int cx, int cy) =>
        sx >= 0 && cx > box.Right || sx <= 0 && cx < box.Left || sy >= 0 && cy > box.Bottom || sy <= 0 && cy < box.Top;

    /// <summary>
    /// Moves a walk's spot and its ways to the next lines on as the walk would have them once past every line it crosses before the
    /// first one that may bring it into <paramref name="box"/>: on each axis, the lines crossed sooner along the ray, compared across as
    /// the walk compares them. False where it never comes in before its end.
    /// </summary>
    private static bool Skip(Box box, int sx, int sy, long ax, long ay, ref int cx, ref int cy, ref long nx, ref long ny)
    {
        // How far along each axis, over its whole length, the ray goes till it is in the box's columns, and its rows: 0/1 already in.
        if (Entry(box.Left, box.Right, sx, ax, cx, nx) is not var (dx, lx) || Entry(box.Top, box.Bottom, sy, ay, cy, ny) is not var (dy, ly)) return false;
        // The later of the two, as a fraction of the ray; at its end or past, the walk never comes in.
        (Int128 at, Int128 of) = (Int128)dx * ly >= (Int128)dy * lx ? (dx, lx) : (dy, ly);
        if (at >= of) return false;
        long kx = Crossed(at, of, nx, ax), ky = Crossed(at, of, ny, ay);
        (cx, nx, cy, ny) = (cx + (int)(sx * kx), nx + kx * Cell, cy + (int)(sy * ky), ny + ky * Cell);
        return true;
    }

    /// <summary>
    /// How far along an axis a ray from spot <paramref name="c"/>, its next line <paramref name="n"/> on, goes till it is between
    /// <paramref name="lo"/> and <paramref name="hi"/>, over <paramref name="length"/>: none for never.
    /// </summary>
    private static (long Far, long Of)? Entry(int lo, int hi, int s, long length, int c, long n) =>
        c >= lo && c <= hi ? (0, 1)
        : s > 0 && c < lo ? (n + (lo - 1L - c) * Cell, length)
        : s < 0 && c > hi ? (n + (c - 1L - hi) * Cell, length)
        : null;

    /// <summary>How many lines an axis whose next is <paramref name="n"/> on, of <paramref name="length"/>, crosses before <paramref name="at"/> over <paramref name="of"/> of the ray.</summary>
    private static long Crossed(Int128 at, Int128 of, long n, long length)
    {
        if (length == 0) return 0;
        Int128 over = at * length - (Int128)n * of;
        return over <= 0 ? 0 : (long)((over - 1) / (Cell * of)) + 1;
    }
}
