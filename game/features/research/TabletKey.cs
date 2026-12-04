using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Stillwake.Game.Shared;
using Stillwake.Sim;

namespace Stillwake.Game.Features.Research;

/// <summary>
/// What the research and market keys on the tablet's edge tell (hologram-keys), read for themselves on a timer, for the tablet reads nothing while away: the
/// research key shows from the first thing known, amber while a batch of finds is unread, the batches waiting on it less those whose record has not reached it; the market's
/// always shows, for its terminal sells from the first minute (terminal-market), amber while anything on it can be bought, and the credits are read for the readout
/// beside it. It tells the drone's scan what is new.
/// </summary>
public partial class TabletKey : Node
{
    private const double RefreshS = 0.25;

    private readonly Func<Registry?> _world;
    private readonly Func<World?> _surfaces;
    private readonly Func<uint> _worldId;
    private readonly Func<int> _me;
    private readonly BoardKeep _keep;
    private readonly FindScan _scan;
    private int _unread;
    private string? _readAt;
    private double _sinceRead = RefreshS;

    /// <param name="world">The world the hero stands in; null with none played.</param>
    /// <param name="surfaces">The world played, all its surfaces; null with none.</param>
    /// <param name="worldId">Which world is played: what the board is kept under.</param>
    /// <param name="me">The peer playing here: whose board is read (own-knowledge), and whose creative mode marks the market done.</param>
    /// <param name="keep">What is kept of the board, shared with the page.</param>
    /// <param name="scan">The drone's scan of each find, told what is new.</param>
    /// <param name="press">Takes the tablet out on the board or puts it away.</param>
    /// <param name="boardOut">Whether the board is out.</param>
    public TabletKey(Func<Registry?> world, Func<World?> surfaces, Func<uint> worldId, Func<int> me, BoardKeep keep, FindScan scan, Action press, Func<bool> boardOut)
    {
        (_world, _surfaces, _worldId, _me, _keep, _scan) = (world, surfaces, worldId, me, keep, scan);
        Cap = new EdgeKey("research", press, boardOut, () => _keep.Seen.Lit,
            () => _unread - _scan.Holding is var waiting and > 0 ? waiting : null);
    }

    /// <summary>The research key itself, for the edge to set in place.</summary>
    public EdgeKey Cap { get; }

    /// <summary>Whether the research key shows: anything on the board is known.</summary>
    public bool Shows => _keep.Seen.Any;

    /// <summary>Whether anything on the market can be bought now: the market's key glows amber.</summary>
    public bool Affordable { get; private set; }

    /// <summary>The crew's credits as last read, for the readout beside the keys.</summary>
    public int Credits { get; private set; }

    public override void _Process(double delta)
    {
        _sinceRead += delta;
        if (_sinceRead < RefreshS) return;
        _sinceRead = 0;
        var m = _world();
        if (m == null || _surfaces() is not { } world) return;
        _keep.Of(_worldId());
        int me = _me();
        string at = BoardRead.KeyOf(world, me);
        if (_readAt != at)
        {
            _readAt = at;
            _keep.Seen.Read(BoardRead.Of(world, me));
        }
        Credits = m.Research.Credits;
        Affordable = Content.Research.Nodes.Any(n => m.Research.BuyProblem(n, me) == null);
        _unread = _keep.Seen.UnreadBatches;
        _scan.Read(_keep.Seen, _keep.Seen.Batches, _keep.Seen.Open);
    }
}
