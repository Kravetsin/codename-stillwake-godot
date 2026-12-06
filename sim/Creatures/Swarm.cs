using Spec = Stillwake.Content.Creatures;

namespace Stillwake.Sim.Creatures;

/// <summary>
/// The swarm (the breakers, companion-fights): a pack's one drive. It flies at the nearest hero out in space, to its own place of a
/// ring round it, and pounces at it when the pack's gate is open; knocked, it drifts till slow, then steers again. With no hero out
/// it keeps watch, roaming about where it lost them. What it keeps: when it last began a pounce (the clock plus one) and at whom
/// (the peer plus one); on watch, where it lost them and the point it flies to, till when.
/// </summary>
internal sealed class SwarmDrive : DriveRule
{
    internal const string BeganAt = "beganAt", BeganFor = "beganFor";
    private const string HomeX = "homeX", HomeY = "homeY", WayX = "wayX", WayY = "wayY", WayTill = "wayTill";

    /// <summary>Its step while it drifts from a knock.</summary>
    internal const int Thrown = 1;

    /// <summary>The ring's eight places in thousandths of its radius, taken by id: opposite ones first, so a small pack surrounds.</summary>
    private static readonly (int X, int Y)[] Places =
        [(1000, 0), (-1000, 0), (0, -1000), (0, 1000), (707, -707), (-707, 707), (-707, -707), (707, 707)];

    internal override Type Serves => typeof(Spec.Swarm);

    internal override bool Wants(Creature c, Spec.Drive d) => true;

    internal override bool Menaces => true;

    internal override bool Next(CreaturesModule m, Creature c, Spec.Species spec, Spec.Drive d) => true;

    internal override Gait GaitOf(Creature c) => Gait.Still;

    internal override bool Run(CreaturesModule m, Creature c, Spec.Species spec, Spec.Drive d)
    {
        var swarm = (Spec.Swarm)d;
        if (c.Step == Thrown)
        {
            m.Slow(c, spec);
            if (Math.Max(Math.Abs(c.VX), Math.Abs(c.VY)) <= swarm.Speed / 4) c.Step = 0;
            return true;
        }
        const int unit = CreaturesModule.Unit;
        int x = c.X, y = c.Y - spec.Body.Height * unit / 2;
        if (m.NearestOut(Spot.Down(c.X, unit), Spot.Down(c.Y - 1, unit)) is not var (peer, at, distance))
        {
            Patrol(m, c, spec, swarm);
            return true;
        }
        Forget(c);
        if (distance <= swarm.Strike && m.MayPounce(peer, swarm.Every) && m.InLine(c, spec, at))
        {
            c.Target = Ref.Hero(peer);
            c.Keep(BeganAt, m.Clock + 1);
            c.Keep(BeganFor, peer + 1);
            RuleBook.Move(spec.Moves[0]).Begin(m, c, spec, 0);
            return true;
        }
        var place = Places[c.Id % Places.Length];
        Steer(c, swarm, m.Middle(at.X) + place.X * swarm.Ring - x, m.Middle(at.Y) + place.Y * swarm.Ring - y, swarm.Speed);
        return true;
    }

    /// <summary>
    /// No hero out: it keeps watch round where it lost them, flying to a point drawn within its roam and drawing the next when its
    /// time there is up. Where nothing floats it simply stops.
    /// </summary>
    private static void Patrol(CreaturesModule m, Creature c, Spec.Species spec, Spec.Swarm swarm)
    {
        if (!m.Drifts(spec))
        {
            m.Slow(c, spec);
            return;
        }
        const int unit = CreaturesModule.Unit;
        // Its way's clock is past 0 once drawn, so 0 means no home yet: a body's middle may be at 0 past the grid (space-layers).
        if (c.Recall(WayTill) == 0)
        {
            c.Keep(HomeX, c.X);
            c.Keep(HomeY, c.Y);
        }
        if (c.Recall(WayTill) == 0 || m.Clock >= c.Recall(WayTill))
        {
            int roam = swarm.Roam * unit, s = spec.Body.Width * unit;
            int wx = c.Recall(HomeX) - roam + (int)m.Rand.Below((uint)(2 * roam + 1));
            int wy = c.Recall(HomeY) - roam + (int)m.Rand.Below((uint)(2 * roam + 1));
            var plane = m.Plane;
            c.Keep(WayX, Math.Clamp(wx, plane.Left * unit + s, (plane.Right + 1) * unit - s));
            c.Keep(WayY, Math.Clamp(wy, plane.Top * unit + spec.Body.Height * unit + unit, (plane.Bottom + 1) * unit - unit));
            c.Keep(WayTill, m.Clock + swarm.RoamLeast + (int)m.Rand.Below((uint)(swarm.RoamMost - swarm.RoamLeast + 1)));
        }
        Steer(c, swarm, c.Recall(WayX) - c.X, c.Recall(WayY) - c.Y, swarm.RoamSpeed);
    }

    /// <summary>Turns its velocity toward (dx, dy) away, up to <paramref name="top"/>, slower over the last of its way.</summary>
    private static void Steer(Creature c, Spec.Swarm swarm, long dx, long dy, int top)
    {
        long far = Math.Max(Math.Abs(dx), Math.Abs(dy));
        // Slower over the last of its way, so it rests on its place rather than shaking about it; toward none.
        long speed = Math.Min(top, far / 4);
        int wantX = far == 0 ? 0 : (int)(dx * speed / far), wantY = far == 0 ? 0 : (int)(dy * speed / far);
        c.VX += Math.Clamp(wantX - c.VX, -swarm.Accel, swarm.Accel);
        c.VY += Math.Clamp(wantY - c.VY, -swarm.Accel, swarm.Accel);
    }

    /// <summary>A hero out again: its watch is over, and the next begins where it loses them next.</summary>
    private static void Forget(Creature c)
    {
        if (c.Recall(WayTill) == 0) return;
        foreach (var key in (ReadOnlySpan<string>)[HomeX, HomeY, WayX, WayY, WayTill]) c.Keep(key, 0);
    }

    internal override bool Hurt(CreaturesModule m, Creature c, Spec.Species spec, Spec.Drive d, int at, in Hit hit)
    {
        c.Target = Ref.None;
        if (m.Drifts(spec)) c.Step = Thrown;
        return true;
    }

    /// <summary>Its pounce over: off the hero it struck it drifts back the way it came, at half the dart, toward none.</summary>
    internal override void Ended(CreaturesModule m, Creature c, Spec.Species spec, Spec.Drive d, int way, bool hop)
    {
        c.Target = Ref.None;
        if (!hop) return;
        (c.VX, c.VY) = (-c.VX / 2, -c.VY / 2);
        c.Step = Thrown;
    }
}

public sealed partial class CreaturesModule
{
    /// <summary>
    /// Whether one of a pack may begin a pounce at peer <paramref name="peer"/>'s hero: none living began its last at it under
    /// <paramref name="every"/> ticks ago. One killed frees the next sooner.
    /// </summary>
    internal bool MayPounce(int peer, int every)
    {
        foreach (var c in State.Creatures)
            if (!c.Dead && c.Recall(SwarmDrive.BeganFor) == peer + 1 && Clock + 1 - c.Recall(SwarmDrive.BeganAt) < every) return false;
        return true;
    }
}
