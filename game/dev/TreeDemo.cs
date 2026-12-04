using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Godot;
using Stillwake.Game.Features.Research;
using Stillwake.Sim;

namespace Stillwake.Game.Dev;

/// <summary>
/// <c>-- --tree</c>: the wreck with credits to spend, and a script through the black market's terminal on the tablet: M taking it out, the bag's row
/// picked and bought twice from the bill, the belt too short of plates, the sale of iron by ten, a blueprint's bill, M putting it away, the bag. Played
/// through Godot's own input, for recordings with <c>--write-movie</c>; each step is printed with its time.
/// </summary>
public partial class TreeDemo(Func<Registry> m) : Node
{
    /// <summary>What the world starts with: a few first slots' worth.</summary>
    private const int Credits = 1500;

    /// <summary><paramref name="world"/> with <see cref="Credits"/> in its save, scrap and iron in the bag.</summary>
    public static World Seed(World world, Func<IReadOnlyList<Module>> modules)
    {
        var root = JsonNode.Parse(world.Save())!;
        root["slices"]!["knowledge"]!["credits"] = Credits;
        // Enough of the furnace's parts: a note on the board.
        root["slices"]!["knowledge"]!["obtained"] = new JsonArray(new JsonObject { ["item"] = "scrapChunk", ["count"] = 10 }, new JsonObject { ["item"] = "hullPlate", ["count"] = 5 });
        var slots = new JsonArray();
        for (int i = 0; i < Content.Inventory.Total; i++) slots.Add(null);
        slots[0] = new JsonObject { ["item"] = "scrap", ["count"] = 12 };
        slots[1] = new JsonObject { ["item"] = "iron", ["count"] = 30 };
        root["slices"]!["items"]!["inventories"] = new JsonArray(new JsonObject { ["id"] = 0, ["slots"] = slots });
        return World.Load(root.ToJsonString(), modules());
    }

    private double _t;
    private int _step;
    private TabletHands _hands = null!;
    private ResearchTablet _tree = null!;

    public override void _Process(double delta)
    {
        _t += delta;
        _hands ??= new TabletHands(this);
        _tree ??= GetParent().GetChildren().OfType<ResearchTablet>().First();
        (double At, string What, Action Do)[] script =
        [
            (1.0, "M takes it out on the market: the terminal, the wallet in its head", () => TabletHands.Press(Key.M)),
            (2.0, "point at the inventory slot's row", () => _hands.Point(_tree.ScreenOf("bag"))),
            (2.4, "click it: its bill, nothing bought", () => _hands.Mouse(_tree.ScreenOf("bag"), MouseButton.Left, true)),
            (2.45, "let go", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (3.0, "press the bill's button", () => _hands.Mouse(_tree.ScreenOf("bill"), MouseButton.Left, true)),
            (3.05, "let go: the first bought, the row asks for the second", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (3.6, "press it again", () => _hands.Mouse(_tree.ScreenOf("bill"), MouseButton.Left, true)),
            (3.65, "let go: two bought", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (4.4, "click the belt slot, short of plates: the bill says so in red", () => _hands.Mouse(_tree.ScreenOf("belt"), MouseButton.Left, true)),
            (4.45, "let go", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (5.4, "the sell tab: the bag's iron and scrap by their worth", () => _hands.Mouse(_tree.ScreenOf("sell"), MouseButton.Left, true)),
            (5.45, "let go", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (6.0, "click the iron", () => _hands.Mouse(_tree.ScreenOf("iron"), MouseButton.Left, true)),
            (6.05, "let go", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (6.6, "sell ten: the wallet rises at once", () => _hands.Mouse(_tree.ScreenOf("sell10"), MouseButton.Left, true)),
            (6.65, "let go", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (7.4, "back to the buy tab", () => _hands.Mouse(_tree.ScreenOf("buy"), MouseButton.Left, true)),
            (7.45, "let go", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (8.0, "click the solar panel: a blueprint's bill on its grid", () => _hands.Mouse(_tree.ScreenOf("solarPanel"), MouseButton.Left, true)),
            (8.05, "let go", () => _hands.Mouse(_hands.Last, MouseButton.Left, false)),
            (9.6, "M puts it away", () => TabletHands.Press(Key.M)),
            (10.1, "Tab: the bag", () => TabletHands.Press(Key.Tab)),
        ];
        while (_step < script.Length && _t >= script[_step].At)
        {
            GD.Print($"{script[_step].At}s: {script[_step].What}; {m().Research.Credits} credits");
            script[_step++].Do();
        }
    }
}
