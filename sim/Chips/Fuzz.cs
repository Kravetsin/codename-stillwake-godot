using Stillwake.Content;

namespace Stillwake.Sim.Chips;

public sealed partial class ChipsModule
{
    /// <summary>
    /// Edits the sender's board: cores moved, now and then below none, past the spare ones or to the overseers, so
    /// <c>chips.noFreeCore</c> is drawn; a chip in storage seated on a pin or a seated chip's tip, a host on another branch or full
    /// now and then; a seated chip or an overseer's removed (<c>chips.sealed</c>); a chip planted or uprooted; four stored chips merged, often the same twice or a mix (<c>chips.cannotMerge</c>);
    /// a stored chip seated in the keystone's socket, or the socket emptied. One time in eight the
    /// chip is any id, so <c>chips.gone</c> is drawn. Organs leave and come back, so feeding moves with no drop.
    /// </summary>
    public override Command? Fuzz(Rng rng, int from)
    {
        var board = BoardOf(from);
        int Any() => (int)rng.Below(24) - 12;
        int Of(IReadOnlyList<Chip> chips) => chips.Count == 0 || rng.Below(8) == 0 ? Any() : chips[(int)rng.Below((ulong)chips.Count)].Id;
        int At() => (int)rng.Below(1201) - 600;
        switch (rng.Below(7))
        {
            case 0: return new SetCores((Branch)rng.Below(4), (int)rng.Below(6) - 1) { From = from };
            case 1:
                int? host = rng.Below(2) == 0 ? null : Of(board.Seated);
                return new Install(Of(board.Storage), host, At(), At()) { From = from };
            case 2: return new Remove(Of(board.Seated)) { From = from };
            case 3: return new Plant(Of(board.Storage), At(), At()) { From = from };
            case 4: return new Uproot(Of(board.Living)) { From = from };
            case 5: return new SetKeystone(rng.Below(3) == 0 ? null : Of(board.Storage)) { From = from };
            default: return new Merge(Of(board.Storage), Of(board.Storage), Of(board.Storage), Of(board.Storage)) { From = from };
        }
    }
}
