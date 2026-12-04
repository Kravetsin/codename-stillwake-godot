using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Stillwake.Game.Render;
using Stillwake.Game.Shared;
using Stillwake.Sim;
using Stillwake.Sim.Research;
using static Stillwake.Game.I18n.En;

namespace Stillwake.Game.Features.Research;

/// <summary>
/// The black market as a terminal (terminal-market): the wallet in its head, two tabs. BUY is a table of every lot, its price in credits and
/// resources, beside the picked one's bill: what it gives, what it costs against what is held in the bag and the crates, and the button.
/// SELL lists everything priced in the bag and the crates by its worth, sold at once by ×1, ×10 or all. One control draws it all and repaints
/// only when what it says has changed; the strip below is not shown with it.
/// </summary>
public sealed class MarketPage : ITabletPage
{
    private static readonly Color Back = new("0e0f10"), Amber = new("f0a030"), AmberDim = new("7a5418"), Line = new("3a2c14"),
        Words = new("e6d6b4"), Dim = new("8a8170"), Bad = new("b0603a"), Good = new("8fbf6a"),
        PlanBack = new("13304f"), PlanGrid = new("1f4a75"), PlanEdge = new("5a8fc4"), PlanText = new("8cbcec"),
        RowPick = new("2a1e0c"), RowHover = new("1a1510"), OnAmber = new("1a1206");

    private static readonly Font Plain = Style.Clear, Strong = Style.Bold;
    private const int HeadTall = 30, TabsTall = 30, RowTall = 34, Pad = 12, TableHead = 32;

    private readonly Control _view;
    private readonly StripParts _strip;
    private readonly Action<Command> _send;
    private readonly Action _readSoon;
    private readonly Func<int> _me;
    private readonly IReadOnlyList<MarketGood> _goods = MarketGoods.Of(Content.Research.Nodes);
    private readonly Control _screen = new() { MouseFilter = Control.MouseFilterEnum.Stop, ClipContents = true, Visible = false };

    private IResearchQueries? _research;
    private readonly List<(MarketGood Good, MarketState State)> _buy = [];
    private readonly List<(string Item, int Count, int Price)> _sell = [];
    private readonly Dictionary<string, int> _total = new(StringComparer.Ordinal), _bag = new(StringComparer.Ordinal);
    private readonly List<(Rect2 At, Action Act)> _hits = [];
    private int _credits, _hover = -1;
    private bool _selling;
    private string? _pickBuy, _pickSell;
    private string _shown = "";
    private Rect2 _button;
    private readonly Rect2[] _amounts = new Rect2[3];

    /// <param name="view">The tablet's view, which it draws into.</param>
    /// <param name="strip">The strip's words: what each thing is called.</param>
    /// <param name="send">Sends a command to the session.</param>
    /// <param name="readSoon">Has the tablet read on its next frame.</param>
    /// <param name="me">The peer playing here: whose bag sells and pays.</param>
    public MarketPage(Control view, StripParts strip, Action<Command> send, Action readSoon, Func<int> me)
    {
        (_view, _strip, _send, _readSoon, _me) = (view, strip, send, readSoon, me);
        _strip.Learn();
        _screen.Draw += Paint;
        _screen.GuiInput += Input;
        _screen.MouseExited += () => Hover(-1);
        view.AddChild(_screen);
    }

    /// <summary>What lies behind the terminal, for the tablet to lay over its screen.</summary>
    public ColorRect Body { get; } = new() { Color = Back, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };

    /// <summary>
    /// A row by its good's id or its first lot's, or by the item for sale; <c>buy</c> or <c>sell</c> for a tab, <c>bill</c> for the bill's
    /// button, <c>sell1</c>, <c>sell10</c> and <c>sellAll</c> for the sale's.
    /// </summary>
    public Vector2 ScreenOf(string id)
    {
        var at = id switch
        {
            "buy" => TabRect(0),
            "sell" => TabRect(1),
            "bill" => _button,
            "sell1" => _amounts[0],
            "sell10" => _amounts[1],
            "sellAll" => _amounts[2],
            _ when _selling => RowRect(Math.Max(0, _sell.FindIndex(s => s.Item == id))),
            _ => RowRect(Math.Max(0, _buy.FindIndex(b => b.Good.Id == id || b.Good.Steps[0].Id == id))),
        };
        return _screen.GlobalPosition + at.GetCenter();
    }

    public void Show(bool shown)
    {
        _screen.Visible = Body.Visible = shown;
        _hover = -1;
        _shown = "";
    }

    public void Step(double delta)
    {
        if (_screen.Size == _view.Size) return;
        _screen.Size = _view.Size;
        _screen.QueueRedraw();
    }

    /// <summary>Reads what the sim says now: the wallet, every lot's state, what is held and where; repaints only when it changed.</summary>
    public void Read(Registry m)
    {
        _research = m.Research;
        int me = _me();
        _credits = m.Research.Credits;
        _buy.Clear();
        foreach (var good in _goods) _buy.Add((good, MarketGoods.StateOf(good, n => m.Research.Done(me, n), n => m.Research.BuyProblem(n, me))));
        _sell.Clear();
        _total.Clear();
        foreach (var (item, count) in m.Items.StockTotals(me))
        {
            _total[item] = count;
            if (count > 0 && Content.Market.PriceOf(item) is int price) _sell.Add((item, count, price));
        }
        _sell.Sort((a, b) => ((long)b.Price * b.Count).CompareTo((long)a.Price * a.Count));
        _bag.Clear();
        var inventory = m.Items.Inventory(me);
        for (int slot = 0; slot < inventory.Count && slot < Content.Inventory.Slots; slot++)
            if (inventory[slot] is { } stack) _bag[stack.Item] = _bag.GetValueOrDefault(stack.Item) + stack.Count;
        string now = _credits + "|" + string.Join(',', _buy.Select(b => $"{b.State.Tile}{b.State.Next?.Id}{b.State.Bought}"))
            + "|" + string.Join(',', _sell.Select(s => s.Item + s.Count)) + "|" + string.Join(',', _bag.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + t.Value))
            + "|" + string.Join(',', _total.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + t.Value));
        if (now == _shown) return;
        _shown = now;
        _screen.QueueRedraw();
    }

    public void Pointer(InputEvent e) { }

    public void Zoom(InputEvent e, Control over) { }

    public void Fill() { }

    public void LetGo() { }

    private void Input(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            Hover(RowAt(motion.Position));
            return;
        }
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press) return;
        _screen.AcceptEvent();
        foreach (var (at, act) in _hits)
            if (at.HasPoint(press.Position))
            {
                act();
                _screen.QueueRedraw();
                return;
            }
    }

    private void Hover(int row)
    {
        if (row == _hover) return;
        _hover = row;
        _screen.QueueRedraw();
    }

    private Rect2 TableRect => new(0, HeadTall + TabsTall + 10, Mathf.Round(_screen.Size.X * 0.6f), _screen.Size.Y - HeadTall - TabsTall - 10);

    private Rect2 PanelRect
    {
        get
        {
            var table = TableRect;
            return new(table.End.X + Pad, table.Position.Y, _screen.Size.X - table.End.X - Pad, table.Size.Y);
        }
    }

    private Rect2 RowRect(int i)
    {
        var table = TableRect;
        return new Rect2(table.Position.X + 1, table.Position.Y + TableHead + i * RowTall, table.Size.X - 2, RowTall);
    }

    private static Rect2 TabRect(int i)
    {
        float x = 0;
        for (int j = 0; j < i; j++) x += TabWide(j) + 6;
        return new Rect2(x, HeadTall + 6, TabWide(i), TabsTall - 4);
    }

    private static float TabWide(int i) => Width(Strong, T(i == 0 ? "research.terminal.buyTab" : "research.terminal.sellTab"), 13) + 28;

    /// <summary>The table row under <paramref name="at"/>, or -1.</summary>
    private int RowAt(Vector2 at)
    {
        var table = TableRect;
        float top = table.Position.Y + TableHead;
        if (!table.HasPoint(at) || at.Y < top) return -1;
        int row = (int)((at.Y - top) / RowTall);
        return row < (_selling ? _sell.Count : _buy.Count) ? row : -1;
    }

    private void Paint()
    {
        _hits.Clear();
        _button = default;
        var size = _screen.Size;
        _screen.DrawRect(new Rect2(Vector2.Zero, size), Back);
        Say(T("research.terminal.title"), 4, 20, 14, Amber, Strong);
        string wallet = T("research.terminal.wallet", ("n", Money(_credits)));
        Say(wallet, size.X - Width(Strong, wallet, 14) - 4, 20, 14, Amber, Strong);
        _screen.DrawLine(new Vector2(0, HeadTall), new Vector2(size.X, HeadTall), Line, 1);
        for (int i = 0; i < 2; i++)
        {
            var at = TabRect(i);
            bool on = (i == 1) == _selling;
            _screen.DrawRect(at, on ? Amber : Back);
            _screen.DrawRect(at, on ? Amber : Line, false, 1);
            Say(T(i == 0 ? "research.terminal.buyTab" : "research.terminal.sellTab"), at.Position.X + 14, at.Position.Y + 18, 13, on ? OnAmber : Amber, Strong);
            bool selling = i == 1;
            _hits.Add((at, () =>
            {
                _selling = selling;
                _hover = -1;
            }
            ));
        }
        if (_selling) PaintSell();
        else PaintBuy();
    }

    private void Frame(Rect2 at, string title)
    {
        _screen.DrawRect(at, Line, false, 1);
        Say(title, at.Position.X + 10, at.Position.Y + 20, 12, Amber, Strong);
        _screen.DrawLine(new Vector2(at.Position.X, at.Position.Y + 30), new Vector2(at.End.X, at.Position.Y + 30), Line, 1);
    }

    private void PaintBuy()
    {
        var table = TableRect;
        Frame(table, T("research.terminal.goods", ("n", _buy.Count)));
        float priceLeft = table.End.X - Mathf.Round(table.Size.X * 0.36f);
        Say(T("research.terminal.price"), priceLeft, table.Position.Y + 20, 11, AmberDim, Strong);
        int picked = Math.Max(0, _buy.FindIndex(b => b.Good.Id == _pickBuy));
        string tag = T("research.terminal.blueprint");
        for (int i = 0; i < _buy.Count; i++)
        {
            var (good, state) = _buy[i];
            var row = RowRect(i);
            if (row.End.Y > table.End.Y) break;
            if (i == picked) _screen.DrawRect(row, RowPick);
            else if (i == _hover) _screen.DrawRect(row, RowHover);
            float y = row.Position.Y + RowTall / 2f + 5;
            Say($"{i + 1:00}", row.Position.X + 8, y, 12, AmberDim, Strong);
            string id = good.Steps[0].Id;
            bool blueprint = MarketGoods.IsBlueprint(good);
            Picture(id, new Rect2(row.Position.X + 34, row.Position.Y + 3, 28, 28), blueprint);
            bool owned = state.Tile == MarketTile.Owned;
            string name = _strip.NameOf(id) + (good.Shelf == MarketShelf.Upgrades ? $"  {state.Bought}/{state.Steps}" : "");
            float tagWide = blueprint ? Width(Strong, tag, 10) + 10 : 0, nameRoom = priceLeft - row.Position.X - 68 - 12 - (blueprint ? tagWide + 8 : 0);
            name = Fit(name, Plain, 13, nameRoom);
            Say(name, row.Position.X + 68, y, 13, owned ? Dim : Words, Plain);
            if (blueprint)
            {
                var at = new Rect2(row.Position.X + 68 + Width(Plain, name, 13) + 8, row.Position.Y + RowTall / 2f - 8, tagWide, 16);
                _screen.DrawRect(at, PlanBack);
                _screen.DrawRect(at, PlanEdge, false, 1);
                Say(tag, at.Position.X + 5, at.Position.Y + 12, 10, PlanText, Strong);
            }
            if (owned) Say(T("research.terminal.bought"), priceLeft, y, 12, Dim, Plain);
            else
            {
                var colour = state.Tile == MarketTile.Affordable ? Amber : Bad;
                string price = $"{Money(Prices.Of(state.Next!))} CR";
                Say(price, priceLeft, y, 13, colour, Strong);
                Pay(state.Next!, priceLeft + Width(Strong, price, 13) + 10, row.Position.Y + RowTall / 2f, 13, colour);
            }
            string pick = good.Id;
            _hits.Add((row, () => _pickBuy = pick));
        }
        if (_buy.Count > 0) PaintBill(_buy[picked].Good, _buy[picked].State);
    }

    /// <summary>A lot's resources, each a plus, its picture and its count, from <paramref name="x"/>.</summary>
    private void Pay(Content.TechNode lot, float x, float middle, int size, Color colour)
    {
        foreach (var (item, count) in lot.Pay)
        {
            Say("+", x, middle + 5, size, colour, Strong);
            x += Width(Strong, "+", size) + 6;
            Picture(item, new Rect2(x, middle - 10, 20, 20));
            x += 23;
            Say($"×{count}", x, middle + 5, size, colour, Strong);
            x += Width(Strong, $"×{count}", size) + 14;
        }
    }

    /// <summary>The picked lot as a bill: what it gives, what it costs against what is held and where, and the button.</summary>
    private void PaintBill(MarketGood good, MarketState state)
    {
        var panel = PanelRect;
        Frame(panel, T("research.terminal.bill"));
        string first = good.Steps[0].Id;
        float x = panel.Position.X + 16, right = panel.End.X - 16, y = panel.Position.Y + 44;
        bool blueprint = MarketGoods.IsBlueprint(good);
        Picture(first, new Rect2(x, y, 72, 72), blueprint);
        float textAt = x + 86;
        Say(Fit(_strip.NameOf(first), Strong, 17, right - textAt), textAt, y + 18, 17, Words, Strong);
        Say(Fit(T(KindOf(good)), Strong, 12, right - textAt), textAt, y + 36, 12, blueprint ? PlanText : AmberDim, Strong);
        _screen.DrawMultilineString(Plain, new Vector2(textAt, y + 54), AboutOf(first), HorizontalAlignment.Left, right - textAt, 12, 2, Dim);
        y += 94;
        bool owned = state.Tile == MarketTile.Owned;
        var button = new Rect2(x, panel.End.Y - 60, panel.Size.X - 32, 44);
        float floor = button.Position.Y - 8;
        var gains = Gains(good, state);
        if (gains.Count > 0)
        {
            y = Caption(T("research.terminal.gives"), "", x, right, y);
            foreach (var (label, value) in gains)
            {
                if (y + 20 > floor) break;
                Entry(label, value, Words, x, right, y);
                y += 20;
            }
            y += 8;
        }
        if (!owned && y + 48 <= floor)
        {
            y = Caption(T("research.terminal.costs"), T("research.terminal.haveNeed"), x, right, y);
            int price = Prices.Of(state.Next!);
            Entry(T("research.terminal.credits"), $"{Money(_credits)} / {Money(price)}", _credits >= price ? Good : Bad, x, right, y);
            y += 22;
            foreach (var (item, count) in state.Next!.Pay)
            {
                if (y + 22 > floor) break;
                int all = _total.GetValueOrDefault(item), bag = _bag.GetValueOrDefault(item);
                Picture(item, new Rect2(x, y, 18, 18));
                string where = T("research.terminal.where", ("what", _strip.NameOf(item)), ("bag", bag), ("crates", Math.Max(0, all - bag)));
                Entry($"     {where}", $"{all} / {count}", all >= count ? Good : Bad, x, right, y);
                y += 22;
            }
        }
        _button = button;
        if (owned)
        {
            _screen.DrawRect(button, Line, false, 1);
            SayMiddle(T("research.terminal.owned"), button, 15, Dim);
            return;
        }
        string? why = _research?.BuyProblem(state.Next!, _me());
        _screen.DrawRect(button, why == null ? Amber : Back);
        _screen.DrawRect(button, why == null ? Amber : Line, false, 1);
        string words = why == null ? T(blueprint ? "research.terminal.buyBlueprint" : "research.terminal.buy") : T(why);
        SayMiddle(Fit(words, Strong, why == null ? 16 : 13, button.Size.X - 16), button, why == null ? 16 : 13, why == null ? OnAmber : Bad);
        if (why != null) return;
        string lot = state.Next!.Id;
        _hits.Add((button, () =>
        {
            _send(new BuyBlock(lot));
            _readSoon();
        }
        ));
    }

    /// <summary>What buying gives: a slot upgrade its slots now and after; a blueprint the right to build or make it; an item its card's numbers.</summary>
    private static List<(string Label, string Value)> Gains(MarketGood good, MarketState state)
    {
        string id = state.Next?.Id ?? good.Steps[0].Id;
        if (Content.Upgrades.Of(id) is { } upgrade)
        {
            (string label, int start) = upgrade.Kind == Content.Upgrades.Belt
                ? (T("research.terminal.beltSlots"), Content.Inventory.BeltStart)
                : (T("research.terminal.bagSlots"), Content.Inventory.Start);
            int now = start + state.Bought;
            return [(label, state.Tile == MarketTile.Owned ? $"{now}" : $"{now} → {now + 1}")];
        }
        var gains = new List<(string Label, string Value)>();
        if (MarketGoods.IsBlueprint(good))
            gains.Add((T(Blueprints.All.Any(b => b.Id == id) ? "research.terminal.build" : "research.terminal.craft"), T("research.terminal.any")));
        if (Content.Items.All.Any(i => i.Id == id))
        {
            var card = ItemCards.Of(id);
            gains.AddRange((card.Tiles ?? card.Rows).Select(t => (t.Label, t.Value)));
        }
        return gains;
    }

    /// <summary>The key of what kind of good it is: an upgrade, the seized lot, gear sold a piece at a time, or a blueprint.</summary>
    private static string KindOf(MarketGood good) =>
        good.Shelf == MarketShelf.Upgrades ? "research.market.kind.upgrade"
        : good.Steps[0].Id == Content.Research.Confiscated ? "research.market.kind.lot"
        : ResearchModule.Repeats(good.Steps[0].Id) ? "research.market.kind.gear" : "research.market.kind.blueprint";

    /// <summary>The words about a good: an upgrade's, a tool's or an item's kind; none where nothing says.</summary>
    private static string AboutOf(string id) =>
        Content.Upgrades.Of(id) is { } upgrade ? T($"upgrade.{upgrade.Kind}.about")
        : Table.ContainsKey($"tool.{id}.about") ? T($"tool.{id}.about")
        : Table.ContainsKey($"item.{id}.kind") ? T($"item.{id}.kind") : "";

    private void PaintSell()
    {
        var table = TableRect;
        Frame(table, T("research.terminal.forSale", ("n", _sell.Count)));
        float top = table.Position.Y + TableHead, countRight = table.End.X - Mathf.Round(table.Size.X * 0.36f), totalRight = table.End.X - 12;
        string have = T("research.terminal.have"), forAll = T("research.terminal.forAll");
        Say(have, countRight - Width(Strong, have, 11), table.Position.Y + 20, 11, AmberDim, Strong);
        Say(forAll, totalRight - Width(Strong, forAll, 11), table.Position.Y + 20, 11, AmberDim, Strong);
        if (_sell.Count == 0) Say(T("research.terminal.nothing"), table.Position.X + 12, top + 24, 13, Dim, Plain);
        int picked = Math.Max(0, _sell.FindIndex(s => s.Item == _pickSell));
        for (int i = 0; i < _sell.Count; i++)
        {
            var (item, count, price) = _sell[i];
            var row = RowRect(i);
            if (row.End.Y > table.End.Y) break;
            if (i == picked) _screen.DrawRect(row, RowPick);
            else if (i == _hover) _screen.DrawRect(row, RowHover);
            float y = row.Position.Y + RowTall / 2f + 5, nameRoom = countRight - 140 - row.Position.X;
            Picture(item, new Rect2(row.Position.X + 10, row.Position.Y + 5, 24, 24));
            string name = _strip.NameOf(item);
            Say(Fit(name, Plain, 13, nameRoom), row.Position.X + 44, y, 13, Words, Plain);
            Say(T("research.terminal.each", ("n", Money(price))), row.Position.X + 44 + Mathf.Min(Width(Plain, name, 13), nameRoom) + 14, y, 11, Dim, Plain);
            Say($"×{count}", countRight - Width(Strong, $"×{count}", 13), y, 13, Words, Strong);
            string total = $"{Money((long)price * count)} CR";
            Say(total, totalRight - Width(Strong, total, 13), y, 13, Amber, Strong);
            string pick = item;
            _hits.Add((row, () => _pickSell = pick));
        }
        if (_sell.Count > 0) PaintSelling(_sell[picked]);
    }

    /// <summary>The picked item for sale: its price and what is held, and ×1, ×10 and all, each sending what was held at the last read at most.</summary>
    private void PaintSelling((string Item, int Count, int Price) lot)
    {
        var panel = PanelRect;
        Frame(panel, T("research.terminal.sell"));
        float x = panel.Position.X + 16, y = panel.Position.Y + 46;
        Picture(lot.Item, new Rect2(x, y, 96, 96));
        float textAt = x + 112;
        Say(Fit(_strip.NameOf(lot.Item), Strong, 18, panel.End.X - textAt - 12), textAt, y + 24, 18, Words, Strong);
        Say(T("research.terminal.apiece", ("n", Money(lot.Price))), textAt, y + 52, 14, Amber, Strong);
        Say(T("research.terminal.held", ("n", lot.Count)), textAt, y + 76, 14, Dim, Plain);
        int[] amounts = [1, 10, lot.Count];
        float wide = (panel.Size.X - 32 - 2 * 8) / 3;
        for (int i = 0; i < amounts.Length; i++)
        {
            int n = Math.Min(amounts[i], lot.Count);
            var button = _amounts[i] = new Rect2(x + i * (wide + 8), panel.End.Y - 60, wide, 44);
            bool all = i == amounts.Length - 1;
            _screen.DrawRect(button, all ? Amber : Back);
            _screen.DrawRect(button, Amber, false, 1);
            string total = Money((long)lot.Price * n);
            string word = all ? T("research.terminal.all", ("total", total)) : T("research.terminal.some", ("n", n), ("total", total));
            SayMiddle(Fit(word, Strong, 13, wide - 8), button, 13, all ? OnAmber : Amber);
            string item = lot.Item;
            _hits.Add((button, () =>
            {
                _send(new SellStock(item, n));
                _readSoon();
            }
            ));
        }
    }

    /// <summary>A good's picture whole in <paramref name="box"/>, never squashed; a blueprint's on a blueprint's grid.</summary>
    private void Picture(string id, Rect2 box, bool blueprint = false)
    {
        if (blueprint)
        {
            _screen.DrawRect(box, PlanBack);
            float step = box.Size.X / 4;
            for (int i = 1; i < 4; i++)
            {
                _screen.DrawLine(new Vector2(box.Position.X + i * step, box.Position.Y), new Vector2(box.Position.X + i * step, box.End.Y), PlanGrid, 1);
                _screen.DrawLine(new Vector2(box.Position.X, box.Position.Y + i * step), new Vector2(box.End.X, box.Position.Y + i * step), PlanGrid, 1);
            }
            _screen.DrawRect(box, PlanEdge, false, 1);
            box = box.Grow(-Mathf.Max(2, box.Size.X * 0.1f));
        }
        var picture = GoodIcons.Of(id, (int)box.Size.X);
        _screen.DrawTextureRect(picture, GoodIcons.Fitted(picture, box), false);
    }

    private float Caption(string left, string right, float x, float end, float y)
    {
        Say(left, x, y + 12, 11, AmberDim, Strong);
        if (right.Length > 0) Say(right, end - Width(Strong, right, 11), y + 12, 11, AmberDim, Strong);
        _screen.DrawLine(new Vector2(x, y + 18), new Vector2(end, y + 18), Line, 1);
        return y + 26;
    }

    private void Entry(string label, string value, Color colour, float x, float end, float y)
    {
        float valueWide = Width(Strong, value, 13);
        Say(Fit(label, Plain, 12, end - x - valueWide - 12), x, y + 14, 12, Dim, Plain);
        Say(value, end - valueWide, y + 14, 13, colour, Strong);
    }

    private static string Money(long credits) => credits.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');

    private void Say(string text, float x, float y, int size, Color colour, Font font) =>
        _screen.DrawString(font, new Vector2(Mathf.Round(x), Mathf.Round(y)), text, HorizontalAlignment.Left, -1, size, colour);

    private void SayMiddle(string text, Rect2 at, int size, Color colour) =>
        Say(text, at.Position.X + (at.Size.X - Width(Strong, text, size)) / 2, at.Position.Y + at.Size.Y / 2 + size * 0.36f, size, colour, Strong);

    private static float Width(Font font, string text, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    private static string Fit(string text, Font font, int size, float wide)
    {
        if (Width(font, text, size) <= wide) return text;
        while (text.Length > 1 && Width(font, text + "…", size) > wide) text = text[..^1];
        return text + "…";
    }
}
