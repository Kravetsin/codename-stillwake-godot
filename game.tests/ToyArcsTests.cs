using Stillwake.Game.Features.Energy;
using Xunit;
using Spec = Stillwake.Content;

namespace Stillwake.Game.Tests;

/// <summary>The toys' ring round the charge dial (inventor-toys): an arc a toy on, its share of a full turn its draw's of every toy's.</summary>
public class ToyArcsTests
{
    private static int DrawOf(string toy) => Spec.Items.Get(toy).Draw!.Value;

    private static readonly int All = DrawOf(Spec.Toys.Lamp) + DrawOf(Spec.Toys.Scanner) + DrawOf(Spec.Toys.Reel);

    /// <summary>Each arc's turn, gaps and all, from where it starts to where the next would.</summary>
    private static float TurnOf((string Item, float From, float To) arc) => arc.To - arc.From + 2 * ToyArcs.Gap;

    [Fact]
    public void EachArcIsItsDrawOverEveryToysOfAFullTurnInContentOrderFromTheTop()
    {
        // Listed in any order, drawn in the toys' own, from the top clockwise.
        var arcs = ToyArcs.Of([Spec.Toys.Reel, Spec.Toys.Lamp]);
        Assert.Equal([Spec.Toys.Lamp, Spec.Toys.Reel], arcs.Select(a => a.Item));
        Assert.Equal(ToyArcs.Top + ToyArcs.Gap, arcs[0].From, 4);
        Assert.Equal(2 * MathF.PI * DrawOf(Spec.Toys.Lamp) / All, TurnOf(arcs[0]), 4);
        Assert.Equal(2 * MathF.PI * DrawOf(Spec.Toys.Reel) / All, TurnOf(arcs[1]), 4);
        // Side by side: the reel's starts where the lamp's turn ends.
        Assert.Equal(arcs[0].To + 2 * ToyArcs.Gap, arcs[1].From, 4);
        // All three make the whole ring, never more; none, no arc.
        var every = ToyArcs.Of(Spec.Toys.All);
        Assert.Equal(2 * MathF.PI, every.Sum(TurnOf), 3);
        Assert.Empty(ToyArcs.Of([]));
    }

    [Fact]
    public void APointOnAnArcIsItsToyAndOneBetweenArcsOrOffThemIsNone()
    {
        var arcs = ToyArcs.Of([Spec.Toys.Lamp, Spec.Toys.Reel]);
        foreach (var (item, from, to) in arcs) Assert.Equal(item, ToyArcs.At(arcs, (from + to) / 2));
        // Wrapped a turn round, the same.
        Assert.Equal(Spec.Toys.Lamp, ToyArcs.At(arcs, (arcs[0].From + arcs[0].To) / 2 + 2 * MathF.PI));
        // Past the reel's end, where the scanner's would be were it on, nothing.
        Assert.Null(ToyArcs.At(arcs, arcs[1].To + 0.5f));
    }

    [Fact]
    public void TheyWentFlatOnlyWhenAllWentOffTogetherAndNoStoreHoldsATickOfThem()
    {
        string[] was = [Spec.Toys.Lamp, Spec.Toys.Scanner];
        int draw = DrawOf(Spec.Toys.Lamp) + DrawOf(Spec.Toys.Scanner);
        Assert.True(ToyArcs.WentFlat(was, [], [(draw - 1, Spec.Charge.Battery), null]));
        // A store that could pay them: switched off or passed out, not flat.
        Assert.False(ToyArcs.WentFlat(was, [], [(draw - 1, Spec.Charge.Battery), (draw, Spec.Charge.Battery)]));
        // One still on, or none on before: nothing went.
        Assert.False(ToyArcs.WentFlat(was, [Spec.Toys.Lamp], [null]));
        Assert.False(ToyArcs.WentFlat([], [], [null]));
    }
}
