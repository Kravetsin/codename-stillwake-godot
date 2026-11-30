using System.Collections.Generic;
using System.Globalization;
using Godot;
using Stillwake.Game.Render;
using static Stillwake.Game.I18n.En;

namespace Stillwake.Game.Shared;

/// <summary>
/// An <see cref="ItemCard"/> in Control nodes, by what the item is (the item card mockup), each a little screen of the
/// wrist computer: dark, a faint sheen across its top, a shadow inside its edge. A tool's (layout A) edged amber, its picture
/// enlarged in a window across its top (<see cref="ToolPicture"/>, 2026-11-14-tool-card-pictures): its name and kind, its numbers as rows with icons under
/// their groups (2026-11-07-tool-card-rows), its key and hint. A worn item's, food's and a liquid's, the medium card, edged green, coral or cyan: its
/// picture (<see cref="WornPicture"/>) beside its name and kind, its rows under both (2026-11-14-food-and-gear-cards), its key.
/// Anything else's, the compact card: its name and kind on one line. Under any of them what the open station does with it, by
/// its slot's mark, with what it makes there; a violet band while unknown; a station's block at the bottom.
/// </summary>
public static class ItemCardView
{
    /// <summary>The old card's inside, wide enough for a station's block, and its padding.</summary>
    private const int Inside = 228, Pad = 10;
    /// <summary>A tool's card and a worn item's, edges included, as the mockup draws them.</summary>
    private const int ToolWidth = 234, WornWidth = 284;
    /// <summary>A tool's colour: its first tile, its card's edge and kind, its recipe's tile.</summary>
    public static readonly Color Amber = new("f2b84b");
    /// <summary>Charge's green: the meter's words and its bar (the charge mockup), a worn item's kind.</summary>
    public static readonly Color Green = new(Charges.Green);
    private static readonly Color Ground = new("0f1729"), Rule = new("1b2538"), Hint = new("8a97ab");
    private static readonly Color ToolEdge = new("a58b58"), WornEdge = new("65a36a");
    /// <summary>Food's raspberry, its slot's (picked 2026-11-30): its card's edge and its kind.</summary>
    private static readonly Color FoodEdge = new("a8648f"), FoodKind = SlotLooks.Raspberry;
    /// <summary>A gadget's turquoise, its slot's (inventor-toys): its card's edge and its kind.</summary>
    private static readonly Color GadgetEdge = new("4f9f95"), GadgetKind = SlotLooks.Turquoise;
    /// <summary>A canister's or a bottle's cyan, its rows' sign's: its card's edge and its kind.</summary>
    private static readonly Color LiquidEdge = new("4f8aa3"), LiquidKind = new("68c3e6");

    // The screen's sheen, the mockup's linear-gradient(162deg, rgba(200,225,255,.055), transparent 38%).
    private static readonly GradientTexture2D Sheen = new()
    {
        Width = 64,
        Height = 64,
        FillFrom = new Vector2(0.35f, 0),
        FillTo = new Vector2(0.65f, 1),
        Gradient = new Gradient { Offsets = [0f, 0.38f], Colors = [new Color(200 / 255f, 225 / 255f, 1, 0.055f), new Color(200 / 255f, 225 / 255f, 1, 0)] },
    };

    private static readonly Font BoldMono = new FontVariation { BaseFont = Style.Mono, VariationEmbolden = 0.9f };
    private static readonly Font Spaced = new FontVariation { BaseFont = Style.Mono, SpacingGlyph = 1 };
    private static readonly LabelSettings NameText = Style.Text(Style.Bold, 14, Style.Slate100);
    private static readonly LabelSettings LabelName = Style.Text(Style.Bold, 13, Style.Slate100);
    private static readonly LabelSettings KindText = Style.Text(Style.Mono, 11, Style.Slate400);
    private static readonly LabelSettings ToolKindText = Style.Text(Style.Mono, 11, Amber);
    private static readonly LabelSettings WornKindText = Style.Text(Style.Mono, 11, Green);
    private static readonly LabelSettings FoodKindText = Style.Text(Style.Mono, 11, FoodKind);
    private static readonly LabelSettings LiquidKindText = Style.Text(Style.Mono, 11, LiquidKind);
    private static readonly LabelSettings GadgetKindText = Style.Text(Style.Mono, 11, GadgetKind);
    private static readonly LabelSettings HintText = Style.Text(Style.Mono, 11, Hint);
    private static readonly LabelSettings DotText = Style.Text(Style.Mono, 11, Style.Slate500);
    private static readonly LabelSettings KeyText = Style.Text(BoldMono, 10, Style.Slate300);
    /// <summary>A sale price's number, the coin a little larger (<see cref="CreditLine"/>).</summary>
    private const int PriceSize = 12;
    private static readonly LabelSettings FireText = Style.Text(Style.Mono, 11, Style.Orange400);
    private static readonly LabelSettings SmeltText = Style.Text(Style.Mono, 11, Style.Amber400);
    private static readonly LabelSettings GrowText = Style.Text(Style.Mono, 11, Style.Green400);
    private static readonly LabelSettings TechText = Style.Text(Style.Mono, 11, new Color(ItemCards.ModuleColour));
    private static readonly LabelSettings YieldText = Style.Text(Style.Mono, 11, Style.Slate300);
    private static readonly LabelSettings TimeDim = Style.Text(Style.Mono, 11, Style.Slate500);
    private static readonly LabelSettings CraftText = Style.Text(new FontVariation { BaseFont = BoldMono, SpacingGlyph = 1 }, 10, Style.Slate400);
    private static readonly LabelSettings TimeText = Style.Text(Style.Mono, 10, Style.Slate300);
    private static readonly LabelSettings CostText = Style.Text(Style.Mono, 12, Style.Slate300);
    private static readonly LabelSettings HaveText = Style.Text(Style.Mono, 11, Style.Slate500);
    private static readonly LabelSettings EnoughText = Style.Text(Style.Mono, 12, Style.Green400);
    private static readonly LabelSettings ShortText = Style.Text(Style.Mono, 12, Style.Red300);
    private static readonly LabelSettings FromText = Style.Text(Style.Mono, 10, Style.Slate500);
    private static readonly LabelSettings ChargeText = Style.Text(BoldMono, 10, Green);
    private static readonly LabelSettings StoredText = Style.Text(Style.Mono, 10, Style.Slate300);
    private static readonly LabelSettings UnitText = Style.Text(Spaced, 9, Style.Slate500);
    private static readonly LabelSettings DetailText = Style.Text(Style.Mono, 10, Hint);

    /// <summary>The card of <paramref name="card"/>, sized to its content.</summary>
    public static Control Build(ItemCard card) => card.Tool ? ToolCard(card) : card.Worn || card.Food || card.Liquid || card.Gadget ? WornCard(card) : Compact(card);

    /// <summary>Name and kind on one line, under them its line where it has one; a key where it has one, a drone's charge; then the bands and a station's block.</summary>
    private static Control Compact(ItemCard card)
    {
        var line = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 8);
        line.AddChild(Text(card.Name, LabelName, HorizontalAlignment.Left));
        var kind = Text(card.Kind, KindText, HorizontalAlignment.Left);
        kind.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        line.AddChild(kind);
        var column = Column(0, Padded(line, 9, 5, 9, card.About == null ? 6 : 2));
        // A held item with no numbers, the screwdriver, shows its picture as a tool does (2026-11-14-tool-card-pictures).
        if (HeldLook.Of(card.Item) != null)
        {
            var picture = Padded(new ToolPicture(card.Item), 8, 8, 8, 0);
            column.AddChild(picture);
            column.MoveChild(picture, 0);
        }
        if (card.About is { } about)
        {
            var words = Text(about, DetailText, HorizontalAlignment.Left);
            (words.AutowrapMode, words.CustomMinimumSize) = (TextServer.AutowrapMode.WordSmart, new Vector2(ToolWidth - 2 * Pad, 0));
            column.AddChild(Padded(words, 9, 0, 9, 6));
        }
        // An item used by a key of its own shows it: the one thing its slot cannot say.
        if (card.Use is { } how) column.AddChild(Ruled(UseRow(how, null)));
        if (card.Charge is { } charge) column.AddChild(Meter(charge));
        Bottom(card, column);
        return Screen(column, Style.Slate600, 1, card.Station != null ? Inside + 6 : 0);
    }

    /// <summary>
    /// Layout A: a held tool's picture enlarged in its window on top (2026-11-14-tool-card-pictures); for what is never held (the nail) its icon large there;
    /// the name and kind, the rows of its numbers and its draw, the key and its hint.
    /// </summary>
    private static Control ToolCard(ItemCard card)
    {
        var column = Column(0);
        // A held tool's picture enlarged in its window, as a worn item's is: in a slot its fine drawing does not read (2026-11-14-tool-card-pictures).
        column.AddChild(HeldLook.Of(card.Item) == null ? Padded(Picture(ItemIcons.Icon(card.Item), 64), 5, 8, 7, 0) : Padded(new ToolPicture(card.Item), 8, 8, 8, 0));
        column.AddChild(Padded(Title(card, ToolKindText), 8, 6, 10, 7));
        column.AddChild(Rows(card.Tiles!, card.Draw, card.DrawBoost));
        if (card.Use is { } how) column.AddChild(UseRow(how, ToolWidth));
        Bottom(card, column);
        return Screen(column, ToolEdge, 2, ToolWidth);
    }

    /// <summary>
    /// The medium card, a worn item's, food's or a gadget's (2026-11-14-food-and-gear-cards): the picture in its window beside the name and kind,
    /// a battery's charge under them; then its line or its rows under their groups; the key and its hint; food's price under it.
    /// </summary>
    private static Control WornCard(ItemCard card)
    {
        // Food and a liquid are kept, not worn: their price is under their rows, as on a meal's card.
        bool kept = card.Food || card.Liquid;
        var side = Column(5, Title(card, card.Food ? FoodKindText : card.Liquid ? LiquidKindText : card.Gadget ? GadgetKindText : WornKindText));
        if (card.Charge is { } charge)
        {
            var held = Powered(T("card.stored", ("n", charge.Stored), ("all", charge.Capacity)), DetailText);
            side.AddChild(KeyNumber(T("card.percent", ("n", charge.Percent)), T("card.charge").ToUpperInvariant(), Green, Gauge(charge.Share, 8), held));
        }
        side.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var top = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 10);
        var picture = new WornPicture(card) { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        top.AddChild(picture);
        top.AddChild(side);
        var column = Column(0, Padded(top, 5, 5, 10, 0), Spacer(8));
        if (card.About is { } about)
        {
            var words = Text(about, AboutText, HorizontalAlignment.Left);
            (words.AutowrapMode, words.CustomMinimumSize) = (TextServer.AutowrapMode.WordSmart, new Vector2(WornWidth - 6 - 24, 0));
            var box = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = Rule, BorderWidthTop = 2, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 7, ContentMarginBottom = 9 };
            column.AddChild(Boxed(box, words));
        }
        // A gadget's draw is its row, as an electric tool's is: the battery's sign and how much, never words on where it comes from.
        int? draw = card.Gadget ? card.Draw : null;
        if (card.Rows.Count > 0 || draw != null) column.AddChild(Rows(card.Rows, draw, null));
        if (card.Use is { } how) column.AddChild(Ruled(UseRow(how, WornWidth)));
        else if (card.Rows.Count > 0) column.AddChild(Spacer(kept ? 6 : 2));
        // Food's price under its key, as every price is written: the coin and the number.
        if (kept && card.Price is int price)
        {
            var sells = new CreditLine(PriceSize) { SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
            sells.Set(price);
            column.AddChild(Padded(sells, 12, 0, 12, 8));
        }
        Bottom(kept ? card with { Price = null } : card, column);
        return Screen(column, card.Food ? FoodEdge : card.Liquid ? LiquidEdge : card.Gadget ? GadgetEdge : WornEdge, 2, WornWidth);
    }

    /// <summary>Under any card: what the open station does with it, the band while unknown, a station's block.</summary>
    private static void Bottom(ItemCard card, VBoxContainer column)
    {
        // A module says what it does, its tech's icon before it; the slot's mark says it fits here, no words needed (0086).
        if (card.Tech is { } tech) column.AddChild(TechStrip(tech));
        // A tool names each module fitted into it on its tech's strip (0098); its numbers already show what they do.
        foreach (var module in card.Fitted)
            column.AddChild(TechStrip(new CardTech(Content.Modules.Get(module).Tech, T("card.fitted", ("module", T($"item.{module}"))))));
        if (card.Here is not (SlotMark.None or SlotMark.Fits)) column.AddChild(HereStrip(card.Here, card.Output));
        // What a unit sells for, as every price is written: the coin and the number, no words.
        if (card.Price is int price)
        {
            var sells = new CreditLine(PriceSize) { SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
            sells.Set(price);
            column.AddChild(sells);
        }
        if (card.Station is { } station) column.AddChild(Station(station));
    }

    /// <summary>
    /// The little screen round a card (the mockup's <c>.nc</c>): its edge <paramref name="edge"/>, <paramref name="width"/>
    /// px, round a dark ground with a faint sheen, a black ring and a shadow along its top and left inside; a soft drop
    /// shadow; at least <paramref name="least"/> px wide.
    /// </summary>
    private static Control Screen(Control content, Color edge, int width, int least)
    {
        var outer = Style.Box(Ground, edge, radius: 3);
        outer.SetBorderWidthAll(width);
        (outer.ShadowColor, outer.ShadowSize, outer.ShadowOffset) = (new Color(0, 0, 0, 0.45f), 7, new Vector2(0, 4));
        var ring = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color(0, 0, 0, 0.9f) };
        ring.SetBorderWidthAll(1);
        var inset = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color(0, 0, 0, 0.38f), BorderWidthTop = 2, BorderWidthLeft = 2 };
        var screen = Boxed(outer, Boxed(new StyleBoxTexture { Texture = Sheen }, Boxed(ring, Boxed(inset, content))));
        screen.CustomMinimumSize = new Vector2(least, 0);
        return screen;
    }

    /// <summary>The name over the kind, in the card's colour.</summary>
    private static Control Title(ItemCard card, LabelSettings kind) =>
        Column(1, Text(card.Name, NameText, HorizontalAlignment.Left), Text(card.Kind, kind, HorizontalAlignment.Left));

    /// <summary>A worn item's one number, large in its colour with what it is beside it; under it a bar and a line, where it has them.</summary>
    private static Control KeyNumber(string value, string label, Color colour, Control? bar, Control? under)
    {
        var big = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 5);
        big.AddChild(Text(value, Style.Text(BoldMono, 20, colour), HorizontalAlignment.Left));
        var what = Text(label, UnitText, HorizontalAlignment.Left);
        what.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        big.AddChild(what);
        var column = Column(3, big);
        if (bar != null) column.AddChild(bar);
        if (under != null) column.AddChild(under);
        var box = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = Rule, BorderWidthTop = 2, ContentMarginTop = 6 };
        return Boxed(box, column);
    }

    /// <summary>
    /// The charge mockup's meter, <c>border-t-2 border-slate-800 px-2.5 py-2 gap-1</c>: "CHARGE" and, in green,
    /// the percent of full; under them an 8 px bar of what it holds, and a bolt with what it holds and holds
    /// full in the units machines draw in: a drone's, on its compact card. How long it would run is never said.
    /// </summary>
    private static Control Meter(ChargeMeter charge)
    {
        var box = new StyleBoxFlat
        {
            BgColor = Colors.Transparent,
            BorderColor = Rule,
            BorderWidthTop = 2,
            ContentMarginLeft = 9,
            ContentMarginRight = 9,
            ContentMarginTop = 6,
            ContentMarginBottom = 7,
        };
        var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var name = Text(T("card.charge").ToUpperInvariant(), CraftText, HorizontalAlignment.Left);
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        top.AddChild(name);
        top.AddChild(Text(T("card.percent", ("n", charge.Percent)), ChargeText));
        var held = Powered(T("card.stored", ("n", charge.Stored), ("all", charge.Capacity)), StoredText);
        held.Alignment = BoxContainer.AlignmentMode.End;
        return Boxed(box, Column(4, top, Gauge(charge.Share, 8), held));
    }

    /// <summary>The power bolt before <paramref name="words"/>: a quantity in the units machines draw in.</summary>
    private static HBoxContainer Powered(string words, LabelSettings settings) => PoweredLine(words, settings).Row;

    /// <summary>The power bolt before <paramref name="words"/>, and the words' label, for a panel that changes them: a charging station's store (0100).</summary>
    public static (HBoxContainer Row, Label Words) PoweredLine(string words, LabelSettings settings)
    {
        var row = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 4);
        row.AddChild(new TextureRect
        {
            Texture = Signs.Bolt(false),
            CustomMinimumSize = new Vector2(7, 9),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var label = Text(words, settings, HorizontalAlignment.Left);
        row.AddChild(label);
        return (row, label);
    }

    /// <summary>A bar <paramref name="height"/> px tall, <c>bg-[#0b1220] border border-slate-700</c>, filled in charge's green to <paramref name="share"/>.</summary>
    public static Control Gauge(float share, int height)
    {
        var track = new Panel { CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore };
        track.AddThemeStyleboxOverride("panel", Style.Box(new Color("0b1220"), Style.Slate700, radius: 2));
        var fill = new ColorRect { Color = Green, MouseFilter = Control.MouseFilterEnum.Ignore };
        track.AddChild(fill);
        fill.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        (fill.OffsetLeft, fill.OffsetTop, fill.OffsetBottom) = (1, 1, -1);
        fill.AnchorRight = Mathf.Clamp(share, 0, 1);
        fill.OffsetRight = share >= 1 ? -1 : 0;
        return track;
    }

    /// <summary>The rows' words, the pick's list (2026-11-07-tool-card-rows): soft labels, small hint words, values in bold mono, dim where a tool lacks one.</summary>
    private static readonly Color Soft = new("c3cbd8"), Dim = new("4f5b70"), RowRule = new("161f31");
    private static readonly LabelSettings GroupText = Style.Text(Spaced, 9, Hint);
    private static readonly LabelSettings RowText = Style.Text(Style.Sans, 13, Soft);
    private static readonly LabelSettings SpecialText = Style.Text(Style.Sans, 13, Style.Slate100);
    private static readonly LabelSettings OffRowText = Style.Text(Style.Sans, 13, Dim);
    private static readonly LabelSettings NoteText = Style.Text(Style.Sans, 11, Hint);
    private static readonly LabelSettings OffValueText = Style.Text(Style.Sans, 12, Dim);
    private static readonly LabelSettings ValueText = Style.Text(BoldMono, 15, Style.Slate100);
    /// <summary>A worn item's line on what it does, where it has no rows: the scanner's.</summary>
    private static readonly LabelSettings AboutText = Style.Text(Style.Sans, 12, Soft);

    /// <summary>A row's icon's side, in pixels.</summary>
    private const int SignSide = 18;

    /// <summary>
    /// A tool's numbers as rows under their groups' titles (2026-11-07-tool-card-rows): each its icon in its hue, its label and small
    /// word, its value at the right; rows ruled faintly between, none under a title. An electric tool's draw is the first row of what
    /// is special, a bolt by its number. A number its modules change (0098) is in their tech's colour, its mark beside it.
    /// </summary>
    private static Control Rows(IReadOnlyList<CardTile> tiles, int? draw, CardBoost? drawBoost)
    {
        var rows = new List<(CardGroup Group, Control Row)>();
        foreach (var tile in tiles)
            if (tile.Group != CardGroup.Special) rows.Add((tile.Group, Row(tile)));
        if (draw is int power) rows.Add((CardGroup.Special, DrawRow(power, drawBoost)));
        foreach (var tile in tiles)
            if (tile.Group == CardGroup.Special) rows.Add((tile.Group, Row(tile)));
        var column = Column(0);
        CardGroup? group = null;
        foreach (var (under, row) in rows)
        {
            if (under != group)
            {
                column.AddChild(GroupTitle(under));
                column.AddChild(row);
                group = under;
            }
            else column.AddChild(Boxed(new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = RowRule, BorderWidthTop = 1 }, row));
        }
        var box = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = Rule, BorderWidthTop = 2, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginBottom = 6 };
        return Boxed(box, column);
    }

    /// <summary>A group's title, small, spaced and dim, a rule running on from it to the card's edge.</summary>
    private static Control GroupTitle(CardGroup group)
    {
        var line = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 8);
        line.AddChild(Text(T(CardSigns.TitleKey(group)).ToUpperInvariant(), GroupText, HorizontalAlignment.Left));
        line.AddChild(new ColorRect
        {
            Color = Rule,
            CustomMinimumSize = new Vector2(0, 1),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        return Padded(line, 0, 9, 0, 1);
    }

    /// <summary>One number's row: its icon, its label and small word, its value at the right, in its modules' tech colour where they change it.</summary>
    private static Control Row(CardTile tile)
    {
        LabelSettings value = tile.Boost is { } b ? Style.Text(BoldMono, 15, TechColour(b.Tech))
            : tile.Off ? OffValueText
            : tile.Sign == CardSign.Loot ? Style.Text(BoldMono, 15, new Color(CardSigns.Hue(CardSign.Loot)))
            : ValueText;
        Control number = tile.Bolt ? Powered(tile.Value, value) : Text(tile.Value, value);
        if (tile.Boost != null) number = Boosted(number, tile.Boost);
        var label = tile.Off ? OffRowText : tile.Group == CardGroup.Special ? SpecialText : RowText;
        return SignRow(tile.Sign, tile.Off, tile.Label, tile.Note, label, number);
    }

    /// <summary>An electric tool's draw while it works: the battery's row, a bolt by the number.</summary>
    private static Control DrawRow(int power, CardBoost? boost)
    {
        // Drawn in thousandths of a power-tick (inventor-toys), shown in power units: a toy's a fraction of one.
        var drawn = Powered((power / (double)Stillwake.Content.Charge.Scale).ToString("0.##", CultureInfo.InvariantCulture), boost is { } b ? Style.Text(BoldMono, 15, TechColour(b.Tech)) : ValueText);
        if (boost != null) drawn.AddChild(Mark(boost));
        return SignRow(CardSign.Battery, false, T("card.draw"), null, SpecialText, drawn);
    }

    private static Control SignRow(CardSign sign, bool off, string label, string? note, LabelSettings words, Control value)
    {
        var row = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 10);
        row.AddChild(Picture(CardIcons.Of(sign, SignSide, off), SignSide));
        var named = Style.Gap(new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }, 5);
        var name = Text(label, words, HorizontalAlignment.Left);
        name.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        named.AddChild(name);
        if (note != null)
        {
            var small = Text(note, NoteText, HorizontalAlignment.Left);
            small.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            named.AddChild(small);
        }
        row.AddChild(named);
        value.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(value);
        return Padded(row, 0, 5, 0, 5);
    }

    /// <summary>Technology <paramref name="tech"/>'s colour, its icon's rim: what its modules change on a tool's card is written in it.</summary>
    private static Color TechColour(string tech) => new(TechLooks.Of(tech).Rim << 8 | 0xff);

    /// <summary><paramref name="number"/> with its <paramref name="boost"/>'s mark beside it, centred together.</summary>
    private static Control Boosted(Control number, CardBoost boost)
    {
        var row = Style.Gap(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore }, 3);
        row.AddChild(number);
        row.AddChild(Mark(boost));
        return row;
    }

    /// <summary>A boost's mark, small, in its tech's colour: an arrow up or down over how many times, "×2".</summary>
    private static Control Mark(CardBoost boost)
    {
        var colour = TechColour(boost.Tech);
        var arrow = new Control { CustomMinimumSize = new Vector2(7, 4), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        arrow.AddChild(new Polygon2D { Color = colour, Polygon = boost.Up ? [new(0, 4), new(3.5f, 0), new(7, 4)] : [new(0, 0), new(7, 0), new(3.5f, 4)] });
        var mark = Column(1, arrow, Text(boost.Times, Style.Text(BoldMono, 9, colour)));
        mark.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return mark;
    }

    /// <summary>
    /// The key cap and its hint, if any, centred (the mockup's <c>.use</c>): on a card <paramref name="card"/> px wide the hint
    /// wraps, read from the left, past what the card leaves it; on a compact card it never does.
    /// </summary>
    private static Control UseRow(CardKey how, int? card)
    {
        var row = Style.Gap(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore }, 6);
        var cap = Cap(how.Key);
        cap.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        row.AddChild(cap);
        if (how.Words == "") return Padded(row, Pad, 7, Pad, 8);
        var hint = Text(how.Words, HintText, HorizontalAlignment.Left);
        if (card is int wide)
        {
            // The card's frame, the row's padding, the cap and the gap.
            float room = wide - 6 - 2 * Pad - (BoldMono.GetStringSize(how.Key, fontSize: 10).X + 8) - 6;
            if (Style.Mono.GetStringSize(how.Words, fontSize: 11).X > room)
            {
                hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                hint.CustomMinimumSize = new Vector2(room, 0);
            }
        }
        row.AddChild(hint);
        return Padded(row, Pad, 7, Pad, 8);
    }

    /// <summary>A key cap, <c>border border-b-2 border-slate-600</c>.</summary>
    private static Control Cap(string key)
    {
        var cap = Style.Box(Colors.Transparent, Style.Slate600, radius: 3);
        cap.BorderWidthBottom = 2;
        (cap.ContentMarginLeft, cap.ContentMarginRight, cap.ContentMarginTop, cap.ContentMarginBottom) = (4, 4, 1, 2);
        return Boxed(cap, Text(key, KeyText));
    }

    /// <summary>Key caps, each before what it does, " · " between them, centred: a station's.</summary>
    private static Control Keys(IReadOnlyList<CardKey> keys)
    {
        var row = Style.Gap(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore }, 6);
        for (int i = 0; i < keys.Count; i++)
        {
            if (i > 0) row.AddChild(Text("·", DotText));
            var keyCap = Cap(keys[i].Key);
            keyCap.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(keyCap);
            row.AddChild(Text(keys[i].Words, DotText));
        }
        return row;
    }

    /// <summary>A strip across the card's foot in <paramref name="colour"/>, ruled above (the mockup's <c>.strip</c>).</summary>
    private static Control Strip(Color colour, Control content)
    {
        var box = new StyleBoxFlat
        {
            BgColor = colour with { A = 0.12f },
            BorderColor = colour with { A = 0.35f },
            BorderWidthTop = 1,
            ContentMarginLeft = 9,
            ContentMarginRight = 9,
            ContentMarginTop = 4,
            ContentMarginBottom = 5,
        };
        return Boxed(box, content);
    }

    /// <summary>A strip's icon's side and its gap to the words, in pixels: big enough to read the mark's motion.</summary>
    private const int StripSide = 24, StripGap = 7;

    /// <summary>A strip's icon, lit and moving as the slots' marks do (0086, 0097): a module's tech, a station's mark.</summary>
    private static GlowIcon StripIcon(IconLooks.Look look) => new(look, StripSide, IconShow.Lit)
    {
        SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };

    /// <summary>A module's strip (0086): its technology's icon, then what it does, in the arcs' violet-white.</summary>
    private static Control TechStrip(CardTech tech)
    {
        var row = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, StripGap);
        row.AddChild(StripIcon(TechLooks.Of(tech.Tech)));
        row.AddChild(Text(tech.About, TechText, HorizontalAlignment.Left));
        return Strip(new Color(ItemCards.ModuleColour), Centred(row));
    }

    /// <summary>
    /// What the open station does with the item, in the mark's colour: its slot's mark, then "Smelts here" or the like,
    /// then what it makes there, "×N" it takes, "→" each yield's icon and "×N", each byproduct's with "1 in N" dim, and how
    /// long one takes, dim.
    /// </summary>
    private static Control HereStrip(SlotMark here, CardOutput? output)
    {
        var (colour, text, key) = here switch
        {
            SlotMark.Grows => (Style.Green400, GrowText, "card.growsHere"),
            SlotMark.Burns => (Style.Orange400, FireText, "card.burnsHere"),
            _ => (Style.Amber400, SmeltText, "card.smeltsHere"),
        };
        var row = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, StripGap);
        row.AddChild(StripIcon(MarkLooks.Of(here)));
        row.AddChild(Text(T(key), text));
        if (output != null)
        {
            var made = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 3);
            if (output.Takes > 1) made.AddChild(Text(T("card.many", ("n", output.Takes)), YieldText));
            made.AddChild(Text("→", YieldText));
            foreach (var (item, count) in output.Items)
            {
                made.AddChild(Picture(ItemIcons.Icon(item, 16), 16));
                made.AddChild(Text(T("card.many", ("n", count)), YieldText));
            }
            foreach (var (item, count, oneIn) in output.Chances ?? [])
            {
                made.AddChild(Picture(ItemIcons.Icon(item, 16), 16));
                made.AddChild(Text(T("card.many", ("n", count)), YieldText));
                if (oneIn > 1) made.AddChild(Text(T("card.oneIn", ("n", oneIn)), TimeDim));
            }
            made.AddChild(Text($" · {output.Time}", TimeDim));
            row.AddChild(made);
        }
        return Strip(colour, Centred(row));
    }

    /// <summary>A strip's row with its words and yields on the middle of its icon, not its top.</summary>
    private static Control Centred(HBoxContainer row)
    {
        foreach (var child in row.GetChildren())
            if (child is Control control) control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return row;
    }

    /// <summary>
    /// <c>border-t-2 border-slate-800 bg-slate-900/70 px-2.5 pt-[7px] pb-2 gap-1</c>: "CRAFT" and the seconds;
    /// a row an item of the cost, its icon, name, what is carried dim, ×N green or red; then the keys.
    /// </summary>
    private static Control Station(StationBlock station)
    {
        var box = new StyleBoxFlat
        {
            BgColor = Style.Slate900 with { A = 0.7f },
            BorderColor = Rule,
            BorderWidthTop = 2,
            ContentMarginLeft = Pad,
            ContentMarginRight = Pad,
            ContentMarginTop = 7,
            ContentMarginBottom = 8,
        };
        var column = Column(4);
        if (station.Seconds is { } seconds)
        {
            var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            var craft = Text(T("card.craft").ToUpperInvariant(), CraftText, HorizontalAlignment.Left);
            craft.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            top.AddChild(craft);
            top.AddChild(Text(seconds, TimeText));
            column.AddChild(top);
        }
        foreach (var row in station.Rows)
        {
            column.AddChild(CostRow(row));
            if (row.From is { } from)
            {
                // Under the name, past the icon's column.
                var indent = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                indent.AddThemeConstantOverride("margin_left", 24);
                indent.AddChild(Text(from, FromText, HorizontalAlignment.Left));
                column.AddChild(indent);
            }
        }
        if (station.Keys.Count > 0)
        {
            if (station.Seconds != null) column.AddChild(Spacer(2));
            column.AddChild(Keys(station.Keys));
        }
        return Boxed(box, column);
    }

    /// <summary><c>grid-cols-[18px_1fr_auto] gap-1.5</c>: the icon, the name and "(have)" dim, then ×N.</summary>
    private static Control CostRow(CraftRow row)
    {
        var line = Style.Gap(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 6);
        var icon = new CenterContainer { CustomMinimumSize = new Vector2(18, 16), MouseFilter = Control.MouseFilterEnum.Ignore };
        icon.AddChild(Picture(ItemIcons.Icon(row.Item, 16), 16));
        line.AddChild(icon);
        var name = Style.Gap(new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }, 6);
        name.AddChild(Text(row.Name, CostText));
        var have = Text($"({row.Have})", HaveText);
        have.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        name.AddChild(have);
        line.AddChild(name);
        line.AddChild(Text(T("card.many", ("n", row.Need)), row.Short ? ShortText : EnoughText));
        return line;
    }

    private static TextureRect Picture(Texture2D texture, int size) => new()
    {
        Texture = texture,
        CustomMinimumSize = new Vector2(size, size),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private static VBoxContainer Column(int gap, params Control[] children)
    {
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", gap);
        foreach (var child in children) column.AddChild(child);
        return column;
    }

    private static PanelContainer Boxed(StyleBox box, Control child)
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", box);
        panel.AddChild(child);
        return panel;
    }

    /// <summary><paramref name="child"/> with room round it: left, top, right, bottom.</summary>
    private static Control Padded(Control child, int left, int top, int right, int bottom) =>
        Boxed(new StyleBoxEmpty { ContentMarginLeft = left, ContentMarginTop = top, ContentMarginRight = right, ContentMarginBottom = bottom }, child);

    /// <summary><paramref name="child"/> under a 2 px rule.</summary>
    private static Control Ruled(Control child) =>
        Boxed(new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = Rule, BorderWidthTop = 2 }, child);

    private static Control Spacer(int height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore };

    private static Label Text(string text, LabelSettings settings, HorizontalAlignment align = HorizontalAlignment.Center) => new()
    {
        Text = text,
        LabelSettings = settings,
        HorizontalAlignment = align,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };
}
