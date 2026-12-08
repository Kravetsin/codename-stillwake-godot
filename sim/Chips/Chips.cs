using Stillwake.Content;
using C = Stillwake.Content.Chips;

namespace Stillwake.Sim.Chips;

/// <summary>The sender gives <c>N</c> of the processor's cores to player branch <c>Branch</c>, from the spare ones or back to them.</summary>
public sealed record SetCores(Branch Branch, int N) : Command;

/// <summary>
/// The sender seats chip <c>Chip</c> from storage at board position (<c>X</c>, <c>Y</c>): on a pin of its branch's side with
/// <c>Host</c> null, else on a free tip of chip <c>Host</c>. The client picks the place, the nearest free one to the drop.
/// </summary>
public sealed record Install(int Chip, int? Host, int X, int Y) : Command;

/// <summary>The sender takes seated chip <c>Chip</c> back to storage, with every chip on its tips.</summary>
public sealed record Remove(int Chip) : Command;

/// <summary>The sender lays living chip <c>Chip</c>, from storage or the board, at board position (<c>X</c>, <c>Y</c>).</summary>
public sealed record Plant(int Chip, int X, int Y) : Command;

/// <summary>The sender takes living chip <c>Chip</c> off the board back to storage.</summary>
public sealed record Uproot(int Chip) : Command;

/// <summary>
/// The sender merges four chips of its storage, <c>A</c> to <c>D</c>, into one new chip (chips.md §5): its branch that of one of
/// the four, drawn alike; its tier their average, a half rounding down, then half the time one up. Living chips only with
/// living chips, into a living family. Keystones never merge.
/// </summary>
public sealed record Merge(int A, int B, int C, int D) : Command;

/// <summary>
/// The sender seats keystone <c>Chip</c> from storage in its processor's one socket (keystone-socket), or with null takes the seated one
/// back to storage. Any time, whatever the hero is doing.
/// </summary>
public sealed record SetKeystone(int? Chip) : Command;

/// <summary>What the hero is doing, as Crew sees it: what a living chip's condition reads, and hunger, which puts them to sleep.</summary>
public readonly record struct Situation(bool Running, bool Vacuum, bool Planet, bool LowAir, bool Hungry);

/// <summary>
/// What a hero's board does now: the sums of its fed chips and seals once the living chips have acted, and which organs are fed.
/// <c>Hunger</c> counts the living chips' appetite too.
/// </summary>
public readonly record struct Totals(int Air, int Run, int Hunger, int Regen, bool Lungs, bool Battery, bool Stomach);

/// <summary>A fed chip's pluses and minuses as they work now, and whether an amplifier or a muffler changed them.</summary>
public sealed record Working(int Chip, IReadOnlyList<Effect> Now, bool Amplified, bool Muffled);

/// <summary>What any module or the client may read of the boards.</summary>
public interface IChipsQueries
{
    /// <summary>Peer <paramref name="peer"/>'s board; the starting board, not yet written, for one with none.</summary>
    Board BoardOf(int peer);
    /// <summary>What peer <paramref name="peer"/>'s board does in <paramref name="situation"/>.</summary>
    Totals TotalsOf(int peer, Situation situation);
    /// <summary>Whether peer <paramref name="peer"/>'s <paramref name="organ"/> is seated and fed.</summary>
    bool On(int peer, Organ organ);
    /// <summary>Each fed chip of peer <paramref name="peer"/>'s board, the seals too, as it works in <paramref name="situation"/>.</summary>
    IReadOnlyList<Working> WorkingOf(int peer, Situation situation);
    /// <summary>Whether living chip <paramref name="chip"/> of peer <paramref name="peer"/>'s board acts in <paramref name="situation"/>.</summary>
    bool Acts(int peer, int chip, Situation situation);
    /// <summary>
    /// The family of the keystone seated in peer <paramref name="peer"/>'s socket, null with none (keystone-socket): the module whose rule it
    /// bends reads it.
    /// </summary>
    string? KeystoneOf(int peer);
}

/// <summary>How another module may change the boards.</summary>
public interface IChipsOps
{
    /// <summary>
    /// Peer <paramref name="peer"/> broke a piece of <paramref name="item"/> with <paramref name="hp"/> hit points in <paramref name="layer"/>
    /// of space (null on a surface without layers): a chip may drop into its storage, from the layer's pool, in
    /// <c>Keystones.Layer</c> now and then a keystone it has none of. No breaker
    /// (<c>FloorStack.Nobody</c>, -1) or no pool: nothing drawn from the world's Rng.
    /// </summary>
    void Drop(int peer, string item, int hp, string? layer);
}

/// <summary>
/// The hero's chip board (chip-board, docs/plans/board.md), one per peer, world-wide: the processor's cores fed to the air, charge and
/// satiety branches, the slot chips seated on them, the living chips that grip them, the keystone's socket, and the storage where
/// dropped chips land.
/// Crew and Items read what it does; it reads nothing.
/// </summary>
public sealed partial class ChipsModule : Module<ChipsState>, IChipsQueries, IChipsOps, IWorldWide
{
    public override string Id => "chips";

    /// <summary>The cores the player's three branches share.</summary>
    private const int PlayerCores = C.Cores - C.OverseerCores;

    /// <summary>The starting board read by peers with none, made once; never changed (only a written board is).</summary>
    private readonly Dictionary<int, Board> _unwritten = [];

    public ChipsModule()
    {
        Handles<SetCores>(CoresProblem, c =>
        {
            var board = Write(c.From);
            board.CoresList[(int)c.Branch] = c.N;
            Changed(board);
        });
        Handles<Install>(InstallProblem, c =>
        {
            var board = Write(c.From);
            var chip = board.StorageList.Find(s => s.Id == c.Chip)!;
            board.StorageList.Remove(chip);
            (chip.Host, chip.X, chip.Y) = (c.Host, c.X, c.Y);
            board.SeatedList.Add(chip);
            Changed(board);
        });
        Handles<Remove>(RemoveProblem, c =>
        {
            var board = Write(c.From);
            var gone = new List<int> { c.Chip };
            // Install order puts a host before its children: one pass gathers the subtree.
            foreach (var s in board.SeatedList)
                if (s.Host is int host && gone.Contains(host)) gone.Add(s.Id);
            foreach (var s in board.SeatedList.Where(s => gone.Contains(s.Id)).ToList())
            {
                board.SeatedList.Remove(s);
                Stored(board, s);
            }
            Changed(board);
        });
        Handles<Plant>(PlantProblem, c =>
        {
            var board = Write(c.From);
            var chip = board.LivingList.Find(l => l.Id == c.Chip);
            if (chip == null)
            {
                chip = board.StorageList.Find(s => s.Id == c.Chip)!;
                board.StorageList.Remove(chip);
                board.LivingList.Add(chip);
            }
            (chip.X, chip.Y) = (c.X, c.Y);
            Changed(board);
        });
        Handles<Merge>(MergeProblem, c =>
        {
            var board = Write(c.From);
            var four = new List<Chip>();
            foreach (int id in (int[])[c.A, c.B, c.C, c.D])
            {
                var chip = board.StorageList.Find(s => s.Id == id)!;
                board.StorageList.Remove(chip);
                four.Add(chip);
            }
            bool living = four[0].Kind.Living != Living.None;
            // Each of the four a quarter of the chance for its branch; living chips have a pool of their own.
            var branch = living ? four[0].Kind.Branch : four[(int)Random.Below(4)].Kind.Branch;
            int tier = Math.Min(C.Tiers, (four.Sum(x => x.Tier) + 1) / 4 + (int)Random.Below(2));
            var pool = C.MergePoolOf(branch, living);
            Stored(board, Made(C.Of(pool[(int)Random.Below((ulong)pool.Count)]), tier));
            Changed(board);
        });
        Handles<Uproot>(c => BoardOf(c.From).Living.Any(l => l.Id == c.Chip) ? null : "chips.gone", c =>
        {
            var board = Write(c.From);
            var chip = board.LivingList.Find(l => l.Id == c.Chip)!;
            board.LivingList.Remove(chip);
            Stored(board, chip);
            Changed(board);
        });
        Handles<SetKeystone>(KeystoneProblem, c =>
        {
            var board = Write(c.From);
            if (c.Chip is int id)
            {
                var chip = board.StorageList.Find(s => s.Id == id)!;
                board.StorageList.Remove(chip);
                board.Keystone = chip;
            }
            else
            {
                Stored(board, board.Keystone!);
                board.Keystone = null;
            }
            Changed(board);
        });
    }

    protected override ChipsState Init(Layout layout) => new();

    public override void Rebuild()
    {
        foreach (var board in State.Boards) Derive(board);
    }

    // Commands.

    private string? CoresProblem(SetCores c)
    {
        var board = BoardOf(c.From);
        if (c.N < 0 || c.Branch is < Branch.Air or > Branch.Satiety) return "chips.noFreeCore";
        int others = board.Cores.Sum() - board.Cores[(int)c.Branch];
        return others + c.N > PlayerCores ? "chips.noFreeCore" : null;
    }

    private string? InstallProblem(Install c)
    {
        var board = BoardOf(c.From);
        if (board.Storage.FirstOrDefault(s => s.Id == c.Chip) is not { } chip || chip.Kind.Living != Living.None || chip.Kind.Keystone) return "chips.gone";
        var branch = chip.Kind.Branch;
        if (c.Host is int hostId)
        {
            if (C.Overseers.Any(o => o.Id == hostId)) return "chips.wrongBranch";
            if (board.Seated.FirstOrDefault(s => s.Id == hostId) is not { } host) return "chips.gone";
            if (host.Kind.Branch != branch) return "chips.wrongBranch";
            return board.Seated.Count(s => s.Host == hostId) >= host.Tips ? "chips.noPlace" : null;
        }
        return board.Seated.Count(s => s.Host == null && s.Kind.Branch == branch) >= C.Pins ? "chips.noPlace" : null;
    }

    private string? RemoveProblem(Remove c)
    {
        if (C.Overseers.Any(o => o.Id == c.Chip)) return "chips.sealed";
        return BoardOf(c.From).Seated.Any(s => s.Id == c.Chip) ? null : "chips.gone";
    }

    private string? PlantProblem(Plant c)
    {
        var board = BoardOf(c.From);
        if (board.Living.Any(l => l.Id == c.Chip)) return null;
        return board.Storage.FirstOrDefault(s => s.Id == c.Chip) is { Kind.Living: not Living.None } ? null : "chips.gone";
    }

    private string? MergeProblem(Merge c)
    {
        var board = BoardOf(c.From);
        int[] ids = [c.A, c.B, c.C, c.D];
        if (ids.Distinct().Count() < ids.Length) return "chips.gone";
        var four = new List<Chip>();
        foreach (int id in ids)
        {
            if (board.Storage.FirstOrDefault(s => s.Id == id) is not { } chip) return "chips.gone";
            four.Add(chip);
        }
        // An organ is the body's, never material; living chips merge only with living chips (user, 2026-12-06).
        if (four.Any(x => x.Kind.Organ != Organ.None || x.Kind.Keystone)) return "chips.cannotMerge";
        bool living = four[0].Kind.Living != Living.None;
        return four.All(x => (x.Kind.Living != Living.None) == living) ? null : "chips.cannotMerge";
    }

    private string? KeystoneProblem(SetKeystone c)
    {
        var board = BoardOf(c.From);
        if (c.Chip is not int id) return board.Keystone == null ? "chips.gone" : null;
        // One socket: a swap ships with the second family.
        if (board.Keystone != null) return "chips.gone";
        return board.Storage.FirstOrDefault(s => s.Id == id) is { Kind.Keystone: true } ? null : "chips.gone";
    }

    // The board.

    public Board BoardOf(int peer)
    {
        int at = IndexOf(peer);
        if (at >= 0) return State.Boards[at];
        if (!_unwritten.TryGetValue(peer, out var board))
        {
            board = Starting(peer);
            Derive(board);
            _unwritten[peer] = board;
        }
        return board;
    }

    private int IndexOf(int peer)
    {
        var boards = State.Boards;
        int lo = 0, hi = boards.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (boards[mid].Peer == peer) return mid;
            if (boards[mid].Peer < peer) lo = mid + 1;
            else hi = mid - 1;
        }
        return -1;
    }

    /// <summary>Peer <paramref name="peer"/>'s board, written now if it had none: the starting board.</summary>
    private Board Write(int peer)
    {
        int at = IndexOf(peer);
        if (at >= 0) return State.Boards[at];
        var board = Starting(peer);
        State.Boards.Add(board);
        State.Boards.Sort((a, b) => a.Peer.CompareTo(b.Peer));
        _unwritten.Remove(peer);
        return board;
    }

    /// <summary>A new hero's board: the organs seated and fed, one core each, the spare core free.</summary>
    private static Board Starting(int peer)
    {
        var board = new Board { Peer = peer, CoresList = [C.StartingCores, C.StartingCores, C.StartingCores] };
        foreach (var organ in C.Organs)
            board.SeatedList.Add(new Chip { Id = organ.Id, Family = organ.Family, Tips = C.Of(organ.Family).TipsLeast, X = organ.X, Y = organ.Y });
        return board;
    }

    /// <summary>A chip back in storage, kept in id order, its place forgotten.</summary>
    private static void Stored(Board board, Chip chip)
    {
        (chip.Host, chip.X, chip.Y, chip.Fed, chip.Grip) = (null, 0, 0, false, null);
        int at = board.StorageList.FindIndex(s => s.Id > chip.Id);
        board.StorageList.Insert(at < 0 ? board.StorageList.Count : at, chip);
    }

    private static void Changed(Board board)
    {
        Derive(board);
        board.Version += 1;
    }

    /// <summary>
    /// Which seated chips are fed and what each living chip grips. A branch feeds its organ first, the chips it hangs from before it,
    /// then the rest in install order: a host always before its children, so a child is never fed while its host is dark.
    /// </summary>
    private static void Derive(Board board)
    {
        for (int b = 0; b < board.Cores.Count; b++)
        {
            var branch = (Branch)b;
            var order = new List<Chip>();
            if (board.Seated.FirstOrDefault(s => s.Kind.Branch == branch && s.Kind.Organ != Organ.None) is { } organ)
                for (Chip? up = organ; up != null; up = up.Host is int h ? board.Seated.FirstOrDefault(s => s.Id == h) : null)
                    order.Insert(0, up);
            foreach (var s in board.Seated)
                if (s.Kind.Branch == branch && !order.Contains(s)) order.Add(s);
            for (int i = 0; i < order.Count; i++) order[i].Fed = i < board.Cores[b];
        }
        foreach (var living in board.Living) living.Grip = GripOf(board, living);
    }

    /// <summary>The seated chip nearest <paramref name="living"/> within reach, ties by id; squared distances, no root taken.</summary>
    private static int? GripOf(Board board, Chip living)
    {
        long reach = (long)C.Reach * C.Reach, best = long.MaxValue;
        int? grip = null;
        foreach (var s in board.Seated)
        {
            long dx = s.X - living.X, dy = s.Y - living.Y, d = dx * dx + dy * dy;
            if (d > reach) continue;
            if (d < best || d == best && s.Id < grip) (best, grip) = (d, s.Id);
        }
        return grip;
    }

    // What the board does.

    public string? KeystoneOf(int peer) => BoardOf(peer).Keystone?.Family;

    public bool On(int peer, Organ organ) => BoardOf(peer).Seated.Any(s => s.Fed && s.Kind.Organ == organ);

    public bool Acts(int peer, int chip, Situation situation)
    {
        var board = BoardOf(peer);
        return board.Living.FirstOrDefault(l => l.Id == chip) is { } living && Acts(board, living, situation);
    }

    private static bool Acts(Board board, Chip living, Situation situation) =>
        !situation.Hungry && living.Grip is int grip && board.Seated.Any(s => s.Id == grip && s.Fed) && living.When switch
        {
            When.Running => situation.Running,
            When.Vacuum => situation.Vacuum,
            When.Planet => situation.Planet,
            When.LowAir => situation.LowAir,
            _ => true,
        };

    public IReadOnlyList<Working> WorkingOf(int peer, Situation situation)
    {
        var board = BoardOf(peer);
        var working = new List<Working>();
        foreach (var seal in C.Overseers)
            if (seal.Effects.Count > 0) working.Add(new Working(seal.Id, seal.Effects, false, false));
        foreach (var chip in board.Seated)
        {
            if (!chip.Fed) continue;
            Chip? amp = null, muffler = null;
            foreach (var l in board.Living)
            {
                if (l.Grip != chip.Id || !Acts(board, l, situation)) continue;
                if (l.Kind.Living == Living.Amplifier && (amp == null || Factor(l) > Factor(amp) || Factor(l) == Factor(amp) && l.Id < amp.Id)) amp = l;
                if (l.Kind.Living == Living.Muffler && (muffler == null || l.Id < muffler.Id)) muffler = l;
            }
            var now = new List<Effect>(chip.Effects.Count);
            foreach (var e in chip.Effects)
            {
                int amount = e.Amount;
                // Half away from zero: ×1.5 of 3 is 5 (4.5), of −3 is −5.
                if (amp != null) amount = Math.Sign(amount) * ((Math.Abs(amount) * Factor(amp) + 500) / 1000);
                // The part taken rounds toward zero.
                if (muffler != null && C.IsMinus(e.Stat, amount)) amount -= Math.Sign(amount) * (Math.Abs(amount) * C.Muffle / 1000);
                now.Add(e with { Amount = amount });
            }
            working.Add(new Working(chip.Id, now, amp != null, muffler != null));
        }
        return working;
    }

    public Totals TotalsOf(int peer, Situation situation)
    {
        var board = BoardOf(peer);
        int air = 0, run = 0, hunger = 0, regen = 0;
        foreach (var w in WorkingOf(peer, situation))
            foreach (var e in w.Now)
                switch (e.Stat)
                {
                    case ChipStat.Air: air += e.Amount; break;
                    case ChipStat.Run: run += e.Amount; break;
                    case ChipStat.Hunger: hunger += e.Amount; break;
                    case ChipStat.Regen: regen += e.Amount; break;
                }
        // Every acting living chip eats, an outdone one too.
        foreach (var l in board.Living)
            if (Acts(board, l, situation)) hunger += AppetiteOf(l);
        return new(air, run, hunger, regen, On(peer, Organ.Lungs), On(peer, Organ.Battery), On(peer, Organ.Stomach));
    }

    /// <summary>An amplifier's factor in thousandths, by its tier.</summary>
    private static int Factor(Chip amp) => C.Amplify[Math.Clamp(amp.Tier, 1, C.Tiers) - 1];

    /// <summary>How much faster living chip <paramref name="living"/> makes the hero hungry while it acts, in percent.</summary>
    public static int AppetiteOf(Chip living) =>
        living.Kind.Living == Living.Amplifier ? C.AmplifierHunger + C.AmplifierHungerPerTier * living.Tier : C.MufflerHunger;

    // Drops.

    public void Drop(int peer, string item, int hp, string? layer)
    {
        if (peer < 0 || C.PoolOf(item, layer) is not { Count: > 0 } pool) return;
        if (Random.Below(1000) >= Math.Min(1000, C.DropPerHp * hp)) return;
        int tier = 1;
        for (int i = 1 + hp / C.RollEveryHp + C.RollsIn(layer); i > 0; i--) tier = Math.Max(tier, RollTier());
        var board = Write(peer);
        // A keystone: drawn after the tiers, and only in its layer, so every other layer's stream and a tier roll stay as they were.
        if (string.Equals(layer, Keystones.Layer, StringComparison.Ordinal) && Random.Below(1000) < Keystones.PerDrop && Unfound(board) is { Count: > 0 } unfound)
            Stored(board, new Chip { Id = State.NextChip++, Family = unfound[(int)Random.Below((ulong)unfound.Count)] });
        else Stored(board, Made(C.Of(pool[(int)Random.Below((ulong)pool.Count)]), tier));
        Changed(board);
    }

    /// <summary>The keystone families <paramref name="board"/>'s peer has none of, in storage or the socket, in Content's order.</summary>
    private static List<string> Unfound(Board board) =>
        C.KeystoneFamilies.Where(f => board.Keystone?.Family != f && !board.Storage.Any(s => s.Family == f)).ToList();

    /// <summary>A new chip of <paramref name="family"/> at <paramref name="tier"/>, its numbers, tips and condition rolled, with the next id.</summary>
    private Chip Made(ChipFamily family, int tier)
    {
        var chip = new Chip { Id = State.NextChip++, Family = family.Id, Tier = tier };
        if (family.Living != Living.None) chip.When = (When)Random.Below(5);
        foreach (var roll in family.Rolls)
        {
            int at = roll.PerTier * tier;
            // About the tier's number, a fifth either way, rounded half up, at least one.
            int amount = roll.Fixed ? Math.Abs(at) : Math.Max(1, (Math.Abs(at) * (800 + (int)Random.Below(401)) + 500) / 1000);
            chip.EffectsList.Add(new Effect(roll.Stat, Math.Sign(at) * amount));
        }
        chip.Tips = family.TipsLeast + (int)Random.Below((ulong)(family.TipsMost - family.TipsLeast + 1));
        return chip;
    }

    /// <summary>For tests: <paramref name="chip"/> into peer <paramref name="peer"/>'s storage with the next id, as a drop would put it.</summary>
    internal Chip Give(int peer, Chip chip)
    {
        chip.Id = State.NextChip++;
        var board = Write(peer);
        Stored(board, chip);
        Changed(board);
        return chip;
    }

    /// <summary>The world's next chip id.</summary>
    internal int NextChip => State.NextChip;

    /// <summary>One tier roll: I half the time, IV one in twenty.</summary>
    private int RollTier()
    {
        int roll = (int)Random.Below(100);
        for (int t = 0; t < C.Tiers; t++)
        {
            if (roll < C.TierOdds[t]) return t + 1;
            roll -= C.TierOdds[t];
        }
        return C.Tiers;
    }
}
