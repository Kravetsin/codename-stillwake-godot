using Stillwake.Content;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Items;

namespace Stillwake.Sim.Building;

/// <summary>What becomes of what a burst breaks (unified-damage).</summary>
public enum Spoils
{
    /// <summary>
    /// Thrown out of the burst's cell for anyone, gathered into a few pieces, crushed where its material says (the blasting charge,
    /// 2026-11-16-loot-pieces); back walls stand.
    /// </summary>
    Drop,
    /// <summary>
    /// Lost (a meteor): nothing of a wall, piece or machine's cost is left, though what a machine held still spills; and the back
    /// wall behind each cell entered breaks where what is left there pays for it.
    /// </summary>
    Lost,
}

/// <summary>
/// A burst Building was asked for (<see cref="BuildingModule.Bursts"/>): from <paramref name="At"/>, on the grid or past it, of
/// <paramref name="Power"/>, pushing debris within <paramref name="Push"/> cells; <paramref name="Serial"/> counts every burst since the
/// world was made or loaded, from 1.
/// </summary>
public sealed record RecentBurst(int Serial, Spot At, int Power, int Push);

/// <summary>
/// Bursts (unified-damage, damage-scale): the one rule for what a charge or a meteor breaks, as a tool's or a shot's hit, in every
/// direction through the shared <see cref="Wave"/>. A step costs <see cref="Damage.Step"/>, a cell what is left of its strength; a
/// player's own burst aboard their ship that over <see cref="Damage.OwnShipTakes"/>, so a charge thrown aboard only cracks it.
/// </summary>
public sealed partial class BuildingModule
{
    private readonly Wave _wave = new();
    private readonly List<int> _burstBroken = [], _burstPaid = [], _burstBacks = [];
    private readonly List<(int Key, int Left)> _burstCracked = [];
    private readonly List<(string Item, int Count)> _burstSpoils = [];
    private int _burstPeer;

    /// <summary>How many of the last bursts <see cref="Bursts"/> keeps: more than go off between two frames of any client.</summary>
    public const int BurstsKept = 32;

    private readonly List<RecentBurst> _recent = [];
    private int _burstSerial;

    /// <summary>
    /// The last <see cref="BurstsKept"/> bursts asked for in the grid, oldest first, whatever stopped them (debris-bursts): what the host
    /// player's bodies are pushed by. Derived, never saved or hashed: empty after a load, its serials begun again, so a reader seeing the
    /// last serial go back starts over.
    /// </summary>
    public IReadOnlyList<RecentBurst> Bursts => _recent;

    /// <inheritdoc/>
    public bool Burst(int peer, Spot from, int power, int reach, int push, Spoils spoils)
    {
        if (_recent.Count == BurstsKept) _recent.RemoveAt(0);
        _recent.Add(new RecentBurst(++_burstSerial, from, power, push));
        // Cleared before the first cell is priced: what the last burst paid for must not make this one's first cell free.
        _burstBroken.Clear();
        _burstPaid.Clear();
        _burstBacks.Clear();
        _burstCracked.Clear();
        _burstSpoils.Clear();
        _burstPeer = peer;
        if (BurstEnter(from) is not int first) return false;
        _wave.Spread(from, first, power, reach, BurstEnter, (spot, cost) =>
        {
            // Past the grid nothing stands to break.
            if (_grid.CellOf(spot) is not int at) return;
            // A wall by its cell; a machine or piece once, by its key, whichever of its cells is paid for first.
            switch (TargetAt(at))
            {
                case { Kind: TargetKind.Wall }:
                    _burstBroken.Add(at);
                    break;
                case { Kind: TargetKind.Machine or TargetKind.Piece } t when !_burstPaid.Contains(t.Key):
                    _burstPaid.Add(t.Key);
                    _burstBroken.Add(t.Key);
                    break;
            }
            if (spoils == Spoils.Lost && BackCost(at) is int back && power - cost >= back) _burstBacks.Add(at);
        }, (spot, left) =>
        {
            if (_grid.CellOf(spot) is not int at) return;
            int crack = CrackOf(_burstPeer, at, left);
            if (TargetAt(at) is { Kind: not TargetKind.Plant } t) _burstCracked.Add((t.Key, crack));
        });
        _burstBroken.Sort();
        bool shocked = false;
        foreach (int at in _burstBroken)
            foreach (var plant in Break(at, spoils))
            {
                // A relic taken from its cradle discharges into whoever threw the burst, wherever they stand, once (0096).
                if (_plantOwn.GetValueOrDefault(plant.Cell) != plant) continue;
                shocked |= plant.Kind == Ruins.Cradle;
                Fell(plant, null);
                if (peer != FloorStack.Nobody && Kinds[plant.Kind].Yields is { Count: > 0 } yields) _crewOps.Loot(peer, yields);
            }
        if (shocked && peer != FloorStack.Nobody) _crewOps.Shock(peer, Ruins.CradleShock, Harm.Shock);
        // All it broke thrown at once from where it burst, a few pieces rather than a stack a cell carpeting the crater; from past
        // the grid, from the lowest cell it broke, as floating loot waits for space-layers A-3.
        if (_burstSpoils.Count > 0) _itemsOps.Spray([.. _burstSpoils], _grid.CellOf(from) ?? _burstBroken[0], 0, Content.Floor.BurstPieces);
        _burstBacks.Sort();
        foreach (int at in _burstBacks)
        {
            if (CrackIndex(at, back: true) is >= 0 and var crack) State.Cracks.RemoveAt(crack);
            _gridOps.Clear(at, "back");
        }
        // A piece two cells of reached cracks once, at its head, by the most either was left.
        _burstCracked.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : b.Left.CompareTo(a.Left));
        for (int i = 0; i < _burstCracked.Count; i++)
        {
            var (key, left) = _burstCracked[i];
            if (left <= 0 || i > 0 && _burstCracked[i - 1].Key == key) continue;
            if (TargetAt(key) is { Strength: int strength } t && t.Key == key) Cracked(key, strength, left);
        }
        return true;
    }

    /// <summary>
    /// What a burst pays to enter <paramref name="at"/> besides its step (<see cref="TargetAt"/>): nothing open or for a plant; a wall,
    /// piece or machine what is left of its strength (a pile's read as tenths), over <see cref="Damage.OwnShipTakes"/> where
    /// the burst's peer's own ship (<see cref="OwnShip"/>), a piece or machine once, nothing more once one cell of it is entered; null where it stops: the fog,
    /// what nothing breaks (bedrock, lava, the lifepod), a structure that is no target (a grate). Past the grid, nothing in open space on
    /// the ship, null on a closed grid's edge (<see cref="Grid.IGridQueries.Solid(Spot)"/>).
    /// </summary>
    private int? BurstEnter(Spot at)
    {
        if (_grid.CellOf(at) is not int cell) return _grid.Solid(at) ? null : 0;
        if (!_grid.Zone.Contains(cell % _grid.Width, cell / _grid.Width)) return null;
        if (TargetAt(cell) is not { } target) return _grid.StructureAt(cell) != Structure.Empty ? null : 0;
        if (target.Kind == TargetKind.Plant) return 0;
        if (target.Strength is not int strength) return null;
        if (target.Kind != TargetKind.Wall && _burstPaid.Contains(target.Key)) return 0;
        return CostOf(_burstPeer, cell, Remaining(target.Key, strength));
    }

    /// <summary>What breaking <paramref name="wall"/> at <paramref name="cell"/> costs a burst in full: what is left of it; null for one that never breaks.</summary>
    private int? Cost(int cell, Material wall, bool back) =>
        wall.Strength == Material.Unbreakable ? null : Remaining(cell, wall.Strength, back);

    /// <summary>What breaking the back wall at <paramref name="cell"/> costs a burst, as a wall; null for none, or one that never breaks.</summary>
    private int? BackCost(int cell) => _grid.BackAt(cell) is { } back ? Cost(cell, back, back: true) : null;

    /// <summary>What a burst paid for at <paramref name="at"/> broken; nothing for a net a wall broken before took with it.</summary>
    private List<Plant> Break(int at, Spoils spoils) => TargetAt(at) switch
    {
        { Kind: TargetKind.Wall } => BreakWall(at, spoils),
        { Kind: TargetKind.Machine } t when t.Key == at => BreakMachine(at, spoils),
        { Kind: TargetKind.Piece } t when t.Key == at => BreakPiece(at, spoils),
        _ => [],
    };

    /// <summary>What is left of <paramref name="strength"/> at <paramref name="key"/> after its crack, in the <paramref name="back"/> layer or the front.</summary>
    private int Remaining(int key, int strength, bool back = false) =>
        strength - (CrackIndex(key, back) is >= 0 and var at ? State.Cracks[at].Damage : 0);

    /// <summary>
    /// <paramref name="cost"/> broken, kept to be thrown when the burst is done, as <paramref name="spoils"/>
    /// says: none when lost. Its worth fills the thrower's wanted meter (catcher-loot).
    /// </summary>
    private void Leave(Spoils spoils, IReadOnlyList<(string Item, int Count)> cost)
    {
        if (spoils != Spoils.Drop) return;
        foreach (var (item, count) in cost)
        {
            int at = _burstSpoils.FindIndex(e => e.Item == item);
            if (at < 0) _burstSpoils.Add((item, count));
            else _burstSpoils[at] = (item, _burstSpoils[at].Count + count);
        }
        if (_burstPeer != FloorStack.Nobody) _crewOps.Loot(_burstPeer, cost);
    }

    /// <summary>
    /// The wall at <paramref name="cell"/> broken by a burst: its crack dropped, what it is made of fallen there or lost, crushed
    /// where its material says; a debris net hung on it goes with it, its cost floating there for anyone (2026-11-03-debris-net). The
    /// growths it held, to be felled.
    /// </summary>
    private List<Plant> BreakWall(int cell, Spoils spoils)
    {
        var wall = _grid.WallAt(cell)!;
        if (CrackIndex(cell) is >= 0 and var at) State.Cracks.RemoveAt(at);
        var held = HeldBy(cell);
        _gridOps.Clear(cell, "structure");
        Leave(spoils, wall.Crushed is { } crushed ? [(crushed, 1)] : wall.Cost);
        int next = cell + 1;
        if (next % _grid.Width != 0 && _grid.MachineAt(next) is { } net && Machines.Is(net.Kind, MachineTrait.Catches)) FreeNet(net);
        return held;
    }

    /// <summary>
    /// The machine at <paramref name="head"/>, its top-left, broken by a burst: what it holds spilled and its queue's refund fallen there
    /// for anyone, its cost too or lost; its cables left on a peg (0110). Gas or water it held goes with it, as when taken apart.
    /// </summary>
    private List<Plant> BreakMachine(int head, Spoils spoils)
    {
        var machine = _grid.MachineAt(head)!;
        if (Machines.Is(machine.Kind, MachineTrait.Catches))
        {
            FreeNet(machine);
            return [];
        }
        Leave(spoils, Unbuild(head));
        return [];
    }

    /// <summary>
    /// The machine at <paramref name="head"/>, its top-left, gone to a hit or a burst: its crack dropped, what it holds spilled and
    /// its queue's refund fallen there for anyone, its cables left on a peg (0110); gas or water it held goes with it. Its cost.
    /// </summary>
    private IReadOnlyList<(string Item, int Count)> Unbuild(int head)
    {
        var machine = _grid.MachineAt(head)!;
        if (CrackIndex(head) is >= 0 and var at) State.Cracks.RemoveAt(at);
        _itemsOps.Spill(machine.Id, head);
        _itemsOps.DropAt(FloorStack.Nobody, _craftingOps.Scrap(machine.Id), head);
        var cost = Costs.BuiltAt(_grid, head, "machine")!.Cost;
        _powerOps.Unplug(machine.Id);
        _gridOps.Clear(head, "machine");
        return cost;
    }

    /// <summary>
    /// A debris net gone to a burst, with its wall or by itself: its cost floating at its cell for anyone, lost to no burst
    /// (2026-11-03-debris-net); what it held floats out by Debris' rule.
    /// </summary>
    private void FreeNet(Machine net)
    {
        if (CrackIndex(net.Cell) is >= 0 and var at) State.Cracks.RemoveAt(at);
        _gridOps.Clear(net.Cell, "machine");
        foreach (var (item, count) in Machines.Get(net.Kind).Cost) _itemsOps.LayDown(new Stack(item, count), net.Cell);
    }

    /// <summary>The built piece kept by <paramref name="head"/> broken by a burst, whole: what it cost fallen there or lost. The growths its cells held, to be felled.</summary>
    private List<Plant> BreakPiece(int head, Spoils spoils)
    {
        if (CrackIndex(head) is >= 0 and var at) State.Cracks.RemoveAt(at);
        var cost = Costs.BuiltAt(_grid, head, "structure")!.Cost;
        var held = new List<Plant>();
        foreach (int cell in _grid.PieceOf(head))
            foreach (var plant in HeldBy(cell))
                if (!held.Contains(plant)) held.Add(plant);
        foreach (int cell in _grid.PieceOf(head)) _gridOps.Clear(cell, "structure");
        Leave(spoils, cost);
        held.Sort(ByCell);
        return held;
    }
}
