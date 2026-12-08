using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Stillwake.Content;
using Stillwake.Game.Shared;
using Stillwake.Sim;
using Stillwake.Sim.Chips;
using Stillwake.Sim.Crew;
using static Stillwake.Game.I18n.En;
using C = Stillwake.Content.Chips;

namespace Stillwake.Game.Features.Chips;

/// <summary>What the chip board reads of the world: the boards, the hero's doings, and whose board it is.</summary>
public readonly record struct ChipsWorld(IChipsQueries Chips, ICrewQueries Crew, int Peer);

/// <summary>
/// The chip board (chip-board), on V: the hero's processor «under glass», a die of cores. Each fed chip lights its trace, routed
/// like a circuit board's (45° bends, a hop where it dives under another, now and then a meander). Three branches are the
/// player's, their cores set by − and +; the fourth, on top, the overseers', fixed. Chips come from the tray below onto their
/// branch's side; one comes out only when pulled far enough, and an overseer's shocks the hand that grabs it. Living chips lie
/// anywhere and grip the nearest chip. What the board holds and does is the sim's (<see cref="ChipsModule"/>): this draws it,
/// lays its traces out, seeded by chip id, and sends commands.
/// </summary>
public partial class ChipsWindow(Func<ChipsWorld?> world, Action<Command> send, Func<bool> mayOpen) : CanvasLayer
{
    // ---- Numbers to tune ----
    /// <summary>How fast load flows into a chip's trace or out of it, in traces a second.</summary>
    private const double Flow = 1.2;
    /// <summary>The install: the signal's run to the module, then the light, then its legs and components, in seconds.</summary>
    private const float SignalRun = 0.7f, LightUp = 0.3f, Sprout = 0.9f;
    /// <summary>How fast a signal runs along a trace, in pixels a second, and the pause between two.</summary>
    private const float PulseSpeed = 170, PulseGap = 1.4f;
    /// <summary>The zoom's limits.</summary>
    private const float LeastZoom = 0.35f, MostZoom = 1.6f;
    /// <summary>The traces' widths: the processor's, a module's tip's, a plus's or minus's leg.</summary>
    private const float MainWidth = 2.6f, TipWidth = 2.0f, LegWidth = 1.4f;
    /// <summary>Half the gap a trace leaves where it dives under another through two vias.</summary>
    private const float Hop = 5.5f;
    /// <summary>How close a trace may run alongside another; how many shapes a new trace tries.</summary>
    private const float Clear = 9;
    private const int RouteTries = 60;
    /// <summary>Where a trace passes under another: how far either side it darkens, how wide a gap it leaves for the one above.</summary>
    private const float Dive = 9, Gap = 3.5f;
    /// <summary>How often a trace gets a meander on its longest run.</summary>
    private const double MeanderChance = 0.4;
    /// <summary>How far a module must be pulled to come out, in board pixels; how far it gives before that.</summary>
    private const float YankDistance = 70, YankGive = 0.45f;
    /// <summary>How long a shock and a module torn out show, in seconds.</summary>
    private const float ShockTime = 1.1f, PopTime = 0.4f;
    /// <summary>How far along the tear an overseer's chip shocks (of <see cref="YankDistance"/>), and how far the pointer is flung, in px.</summary>
    private const float ShockAt = 0.5f, Fling = 90;
    /// <summary>How often the board is read from the sim, in seconds; how long a chip sent is kept off the tray or the board.</summary>
    private const float ReadEvery = 0.2f, SentFor = 2;

    /// <summary>What a living chip's root does to the chip it grips: multiplies its numbers, or takes its minuses away.</summary>
    private enum Link { None, Amp, Mute }

    /// <summary>What a twig shows instead of words: the player learns them from the name under the pointer.</summary>
    private enum Icon { None, Air, AirVac, LowAir, Run, Charge, Bolt, Food, Lungs, Gadget, Battery, Eye, Beacon, Always, Vacuum, Planet, Mute }

    private static readonly Icon[] WhenIcons = [Icon.Always, Icon.Run, Icon.Vacuum, Icon.Planet, Icon.LowAir];

    /// <summary>One plus or minus of a chip: its words as a twig reads them, a stat and amount for a number; <paramref name="Real"/> false: words only.</summary>
    private sealed record Effect(string Text, bool Good, ChipStat? Stat = null, int Amount = 0, bool Real = true, Icon Icon = Icon.None);

    /// <summary>A chip as the board shows it, made from the sim's: its words, branch, places and what it does; a keystone sits only in
    /// the processor's socket.</summary>
    private sealed record Mod(int Id, string Name, string Mark, int Kind, int Tips, bool Body, Effect[] Effects, bool Overseers = false,
        Link Link = Link.None, int Tier = 0, When When = When.Always, float By = 1, int Hunger = 0, bool Keystone = false);

    private static string Sign(int v) => v > 0 ? "+" : "−";

    /// <summary>A plus or minus in numbers, its unit's words after it, its icon the unit's.</summary>
    private static Effect Num(ChipStat stat, int amount) =>
        new(Says(stat, amount), !C.IsMinus(stat, amount), stat, amount, Icon: stat switch
        {
            ChipStat.Air => Icon.Air,
            ChipStat.Run => Icon.Run,
            ChipStat.Hunger => Icon.Food,
            _ => Icon.AirVac,
        });

    /// <summary>An amount of a stat in words, its sign first: "+12 air".</summary>
    private static string Says(ChipStat stat, int amount) =>
        T($"chips.num.{char.ToLowerInvariant(stat.ToString()[0])}{stat.ToString()[1..]}", ("n", $"{Sign(amount)}{Math.Abs(amount)}"));

    /// <summary>A plus or minus in words only: an organ's work, an overseer's say.</summary>
    private static Effect Words(string key, bool good, Icon icon) => new(T(key), good, Real: good, Icon: icon);

    private static readonly string[] Roman = ["", "I", "II", "III", "IV", "V", "VI", "VII", "VIII"];

    private static string FamilyName(string family) => T($"chips.family.{family}");

    private static string WhenSays(When when) => T($"chips.when.{char.ToLowerInvariant(when.ToString()[0])}{when.ToString()[1..]}");

    private static string BranchName(int kind) => T($"chips.branch.{((Branch)kind).ToString().ToLowerInvariant()}");

    /// <summary>A chip of the hero's board as it is shown.</summary>
    private static Mod ModOf(Chip chip)
    {
        var family = chip.Kind;
        int kind = (int)family.Branch;
        // A keystone (keystone-socket) says what it guarantees and what it costs; its mark is drawn, its rule is the sim's.
        if (family.Keystone)
            return new Mod(chip.Id, FamilyName(family.Id), "", kind, 0, false,
                [new(T($"chips.does.{family.Id}"), true), new(T($"chips.costs.{family.Id}"), false)], Keystone: true);
        string mark = T($"chips.mark.{family.Id}");
        if (family.Living != Living.None)
        {
            bool amp = family.Living == Living.Amplifier;
            float by = amp ? C.Amplify[Math.Clamp(chip.Tier, 1, C.Tiers) - 1] / 1000f : 1;
            string name = amp ? $"{FamilyName(family.Id)} ×{by.ToString("0.##", CultureInfo.InvariantCulture)}" : FamilyName(family.Id);
            return new Mod(chip.Id, name, mark, kind, 0, false, [], Link: amp ? Link.Amp : Link.Mute, Tier: chip.Tier, When: chip.When, By: by,
                Hunger: ChipsModule.AppetiteOf(chip));
        }
        if (family.Organ != Organ.None)
            return new Mod(chip.Id, FamilyName(family.Id), mark, kind, chip.Tips, true, [family.Organ switch
            {
                Organ.Lungs => Words("chips.does.lungs", true, Icon.Lungs),
                Organ.Battery => Words("chips.does.battery", true, Icon.Battery),
                _ => Words("chips.does.stomach", true, Icon.Food),
            }]);
        return new Mod(chip.Id, $"{FamilyName(family.Id)} {Roman[Math.Clamp(chip.Tier, 0, Roman.Length - 1)]}", mark, kind, chip.Tips, false,
            [.. chip.Effects.Select(e => Num(e.Stat, e.Amount))], Tier: chip.Tier);
    }

    /// <summary>An overseer's chip: a keeper by what it does, a seal by its debuff.</summary>
    private static Mod OverseerOf(Overseer o)
    {
        Effect Say(string says) => Words($"chips.says.{says}", false, says switch
        {
            "watches" => Icon.Eye,
            "shocks" => Icon.Bolt,
            "beacon" => Icon.Beacon,
            "hungrier" => Icon.Food,
            "gadgetsWeaker" => Icon.Gadget,
            _ => Icon.Charge,
        });
        if (o.Family == C.Keeper)
            return new Mod(o.Id, T($"chips.keeper.{o.Says}"), T($"chips.mark.{o.Says}"), 3, C.Of(C.Keeper).TipsLeast, true, [Say(o.Says!)], Overseers: true);
        Effect[] effects = o.Effects.Count > 0 ? [.. o.Effects.Select(e => Num(e.Stat, e.Amount))] : [Say(o.Says!)];
        return new Mod(o.Id, FamilyName(C.Seal), T($"chips.mark.{C.Seal}"), 3, 0, false, effects, Overseers: true);
    }

    /// <summary>How far a living chip's root reaches, middle to middle; its body's radius; how far it keeps from a trace.</summary>
    private const float LiveReach = C.Reach, LiveR = 14, LiveClear = LiveR + 8;
    private const float RootGrow = 0.8f;
    /// <summary>A twig's display, board px: a digit's width, height, gap and stroke; the package's height round them. Bigger than
    /// on the pick page, to read at the board's usual zoom.</summary>
    private const float SegW = 8, SegH = 14, SegGap = 3, SegT = 2, PackH = SegH + 6;
    /// <summary>The words of a display with no number, in its window; a number's unit beside its window.</summary>
    private const int TwigFont = 11, UnitFont = 12;
    /// <summary>How long a twig's colours take to change; how long its number takes to count to a new value, seconds.</summary>
    private const float TwigEase = 0.35f, TwigRoll = 0.6f;

    /// <summary>A copper trace: its corners, its length at each, and where it dives under older traces.</summary>
    private sealed class Trace
    {
        public required Vector2[] Pts;
        public required float[] Along;
        public (float Mine, float Theirs, Trace Other)[] Hops = [];
        /// <summary>How much of it is drawn this frame: a hop shows only where the other trace is there to dive under.</summary>
        public float Drawn;
        public float Length => Along[^1];
    }

    /// <summary>A plus or minus: a short leg from a module's pin to a tiny display chip, its number in segments, its unit beside.</summary>
    private sealed class Twig
    {
        public required Effect Effect;
        public required Trace Line;
        public required Vector2 Out;
        /// <summary>Which way its display and words run from its end; the box of both, kept off traces.</summary>
        public required HorizontalAlignment Align;
        public required Rect2 Box;
        /// <summary>How the display looks now, eased toward what the chip says: colours, how awake and muted, the number rolling
        /// from <see cref="From"/> to <see cref="To"/>; its window and unit as last drawn, for the wash.</summary>
        public Color Tone, Word;
        public float Awake, Mute, EasedAt, Since = 99;
        public int From, To;
        public bool Started;
        public Rect2 Pack, Unit;
        /// <summary>An icon in its window instead of words, or beside its number instead of a unit; its name under the pointer;
        /// its own colour (a living chip's link) instead of a plus's or a minus's.</summary>
        public Icon Inside, After;
        public string Say = "";
        public Color? Tint;
    }

    /// <summary>A seated chip: where it sits, the trace that feeds it, and its twigs.</summary>
    private sealed class Slot
    {
        public required int Kind;
        public required Vector2 At;
        public required Trace Root;
        /// <summary>The whole way from the processor to this tip, which a signal runs.</summary>
        public required Vector2[] Path;
        public required float[] PathAlong;
        public Slot? Host;
        public Mod? Mod;
        /// <summary>How much of a tip's worth of load it has, 0 to 1, eased toward <see cref="Feeds"/>, the sim's.</summary>
        public double Fed;
        public bool Feeds;
        /// <summary>A module's tip grows in grey after the install, fed or not; the processor's own show only when fed.</summary>
        public double Shown;
        /// <summary>Seconds on the board's clock: when its module went in.</summary>
        public float SetAt = -99;
        public float Phase;
        public readonly List<Slot> Tips = [];
        public Twig[] Twigs = [];
        /// <summary>The module's pins that already lead somewhere.</summary>
        public readonly List<Vector2> Used = [];
        public bool Awake => Mod != null && Fed >= 1;
        public bool Visible => Host != null ? Shown > 0 : Fed > 0 || Mod != null;
    }

    /// <summary>A living chip: where it sits, the chip its root grips and since when.</summary>
    private sealed class Live
    {
        public required Mod Mod;
        public required Vector2 At;
        public Slot? Grip;
        public float GripAt, SetAt, Phase;
        /// <summary>Whether it acts now, as the sim says.</summary>
        public bool Acting;
        /// <summary>Eased: how much it acts and eats, how fed the hero is to it, how far its tentacles have drifted.</summary>
        public float Act, Sated = 1, Drift, EasedAt;
        /// <summary>Its twigs: what it does and when, and what it eats.</summary>
        public Twig[] Twigs = [];
    }

    private static readonly Vector2 Core = Vector2.Zero;
    /// <summary>The processor's half size, how far its gold pads stand out; a module's half size, its legs' length.</summary>
    private const float CoreHalf = 50, PinLength = 3, ModHalf = 17, ModLeg = 14;
    /// <summary>How far round a chip a trace leaves its run to step onto a lead; the step across, one pin apart.</summary>
    private const float PinStep = 14, Stub = 18, PadHalf = 3.4f;
    /// <summary>The smallest step a trace may take sideways: a smaller one reads as a kink, not a bend.</summary>
    private const float MinJog = 10;
    private static readonly Vector2[] Out = [Vector2.Left, Vector2.Right, Vector2.Down, Vector2.Up];
    private static readonly Vector2[] Four = [Vector2.Up, Vector2.Right, Vector2.Down, Vector2.Left];
    private static readonly Vector2[] Eight = [.. Enumerable.Range(0, 8).Select(i => Vector2.FromAngle(i * Mathf.Pi / 4))];
    /// <summary>The processor's pins on a side, from the middle out, so a branch's first traces leave from its centre.</summary>
    private static readonly int[] PinOrder = [3, 2, 4, 1, 5, 0, 6];
    private static readonly float[] ModPins = [-PinStep, 0, PinStep];
    private static readonly Color[] Colours = [new("4F86C0"), new("D9962B"), new("7A9A45"), new("8F5BB5")];
    private static readonly Color Red = new("C9433C"), Bud = new("EDE6D0"), Text = new(0.9f, 0.88f, 0.84f), Dim = new(0.5f, 0.49f, 0.47f);
    private static readonly Color Asleep = new(0.33f, 0.32f, 0.31f), Bg = new(0.085f, 0.08f, 0.075f), Silk = new(0.42f, 0.4f, 0.37f);
    private static readonly Color Tin = new(0.75f, 0.74f, 0.7f), Unfed = new(0.33f, 0.31f, 0.29f);
    private static readonly Color Gold = new(0.73f, 0.58f, 0.27f), Spark = new(0.93f, 0.88f, 1f);
    private const float CardGap = 6;
    /// <summary>The stash's top on the canvas, under the board: two rows of cards.</summary>
    private float StashTop => _canvas.Size.Y - ((Rows * (TrayCell + CardGap)) + 16 + TabH);
    private int Rows => Math.Clamp((_stash.Count + PerRow - 1) / PerRow, 1, 2);
    private const float TabH = 26;
    /// <summary>The tray's filter (-1 all, a branch, 3 living chips) and how many rows it is scrolled down.</summary>
    private int _filter = -1, _scroll;
    private bool Passes(Mod m) => Fits(m, _filter);
    /// <summary>Whether tab <paramref name="filter"/> shows <paramref name="m"/>: a keystone only under "all".</summary>
    private static bool Fits(Mod m, int filter) =>
        filter == -1 || (!m.Keystone && (filter == 3 ? m.Link != Link.None : m.Link == Link.None && m.Kind == filter));
    private List<int> InTray() => [.. Enumerable.Range(0, _stash.Count).Where(i => Passes(_stash[i]))];
    private int MostScroll => Math.Max(0, ((InTray().Count + PerRow - 1) / PerRow) - Rows);

    /// <summary>The tray's tabs: their rects, words and filters.</summary>
    private List<(Rect2 Box, string Say, int Filter)> Tabs()
    {
        var tabs = new List<(Rect2, string, int)>();
        float x = 10;
        for (int f = -1; f <= 3; f++)
        {
            int filter = f;
            int n = _stash.Count(m => Fits(m, filter));
            string say = T(f == -1 ? "chips.tab.all" : f == 3 ? "chips.tab.living" : "chips.tab.branch", ("n", n),
                ("branch", f is >= 0 and < 3 ? BranchName(f) : ""));
            float w = _font.GetStringSize(say, HorizontalAlignment.Left, -1, 13).X + 18;
            tabs.Add((new Rect2(x, StashTop - 2, w, TabH - 6), say, f));
            x += w + 4;
        }
        return tabs;
    }
    private int PerRow => Math.Max(1, (int)((MergeLeft - 26) / (TrayCell + CardGap)));
    /// <summary>A chip's cell in the tray.</summary>
    private const float TrayCell = 70;

    /// <summary>
    /// The merge place, right of the tray: the chips picked for it, the client's own until the button sends them; the four sent
    /// and until when, so the chip that comes of them shows here as the merge's (<see cref="_merged"/>), with no odds before.
    /// </summary>
    private readonly Mod?[] _merge = new Mod?[ChipBoard.MergeSlots];
    private (int[] Ids, float Until)? _merging;
    private (Mod Mod, float At)? _merged;
    private const float MergeButtonW = 96;
    private float MergeLeft => _canvas.Size.X - 20 - MergeButtonW - (ChipBoard.MergeSlots * (TrayCell + CardGap));
    private Rect2 MergeRect(int i) => new(MergeLeft + (i * (TrayCell + CardGap)), StashTop + TabH, TrayCell, TrayCell);
    private Rect2 MergeButton => new(MergeLeft + (ChipBoard.MergeSlots * (TrayCell + CardGap)) + 4, StashTop + TabH, MergeButtonW, TrayCell);
    private bool MergeFull => _merge.All(m => m != null);
    private bool OnMerge(Vector2 p) => p.Y >= StashTop - 6 && p.X >= MergeLeft - 10;
    private int MergeSlotAt(Vector2 p)
    {
        for (int i = 0; i < _merge.Length; i++)
            if (MergeRect(i).HasPoint(p)) return i;
        return -1;
    }
    private bool FitsMerge(Mod m) => ChipBoard.FitsMerge(m.Link != Link.None, m.Body || m.Keystone, [.. _merge.OfType<Mod>().Select(p => p.Link != Link.None)]);

    private readonly PanelContainer _window = new() { Visible = false };
    private readonly Control _canvas = new()
    {
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        MouseFilter = Control.MouseFilterEnum.Stop,
        ClipContents = true,
        // The project samples canvas textures nearest; scaled lines and glyphs want smoothing here.
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
    };
    /// <summary>
    /// The board in three layers, so a frame costs what moves: the still board (wash, traces, chips, tray) drawn into a picture
    /// only when something on it changes; over it what moves on the board (signals, living chips, hover), clipped above the
    /// tray; over all, the screen's own (the list, the hand, the card).
    /// </summary>
    private readonly SubViewport _boardView = new() { Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
    private readonly Control _still = new() { MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
    private readonly TextureRect _boardShown = new() { MouseFilter = Control.MouseFilterEnum.Ignore, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
    private readonly Control _moving = new() { MouseFilter = Control.MouseFilterEnum.Ignore, ClipContents = true, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
    /// <summary>The layer now drawing.</summary>
    private CanvasItem _c = null!;
    /// <summary>Until when the still board redraws every frame, as what changed settles; the view it was last drawn at; the
    /// wash's last strokes; frames left for the pictures to take a redraw.</summary>
    private float _stillUntil;
    private Vector2 _drawnPan;
    private float _drawnZoom;
    private int _washSign, _boardFrames;
    private float _movingAt;
    private const float MovingStep = 1 / 60f;
    private bool _wasShown;
    /// <summary>How long the board keeps moving after a change: a signal's run, the light, twigs sprouting and settling.</summary>
    private const float StillFor = SignalRun + LightUp + Sprout + (TwigEase * 3) + TwigRoll + 0.3f;

    private readonly Control _stage = new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
    /// <summary>
    /// The lit traces painted soft into two masks, each branch adding into a channel of its own, so the shader lets one
    /// branch win at each point and never mixes them: air, charge, satiety in the first; overseers and minuses in the second.
    /// </summary>
    private readonly SubViewport[] _washViews = [WashView(), WashView()];
    private readonly Node2D[] _washMasks = [new(), new()];
    /// <summary>This frame's strokes: which mask, the points (one for a blot), the width or radius, the channel and strength.</summary>
    private readonly List<(int Mask, Vector2[] Pts, float Width, Color Tone)> _strokes = [];
    private readonly TextureRect _wash = new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.Scale,
    };
    /// <summary>Per trace, how far its paint has crept along it and how far it has spread out, 0 to 1.</summary>
    private readonly Dictionary<Trace, (float Front, float Wet)> _paint = [];
    private float _washAt;
    /// <summary>The wash's look, «по мокрому · зерно» of the shader's styles: the one played and kept.</summary>
    private const int WashStyle = 0;
    /// <summary>How fast paint creeps after a growing trace (board px a second), and how many seconds it takes to spread and to dry.</summary>
    private const float WashCreep = 260, WashSpread = 0.9f, WashDry = 4;
    /// <summary>The mask's passes round a trace, inner to outer: so its paint fades out, the outer ones lagging behind its front.</summary>
    private static readonly float[] WashWidths = [8, 22, 40, 64, 92], WashAlphas = [0.45f, 0.3f, 0.2f, 0.12f, 0.08f];
    private Font _font = null!;
    /// <summary>Whether the board has been centred on the canvas, once its size is known.</summary>
    private bool _framed;
    private readonly Label _title = new(), _pressure = new();
    private readonly Label[] _names = [new(), new(), new(), new()];
    private readonly Label[] _counts = [new(), new(), new(), new()];
    /// <summary>Each branch's seated chips in install order, a host before the chips on its tips.</summary>
    private readonly List<Slot>[] _line = [[], [], [], []];
    /// <summary>The seated chips by id, the overseers' included.</summary>
    private readonly Dictionary<int, Slot> _slots = [];
    private readonly List<Live> _live = [];
    /// <summary>The chips in storage, as the tray shows them: the sim's, but the ones just sent onto the board.</summary>
    private List<Mod> _stash = [];
    /// <summary>The cores of the player's branches as last read, and as the knobs have asked since; the overseers' fixed.</summary>
    private readonly int[] _given = [C.StartingCores, C.StartingCores, C.StartingCores, C.OverseerCores];
    /// <summary>The world, board and version last read; the hero's situation; whether its lungs are fed; what each fed chip does now.</summary>
    private IChipsQueries? _read;
    private int _peer = -1;
    private Board? _board, _laidBoard;
    private int _version = -1, _laidVersion = -1;
    private bool _laid, _lungsOn = true;
    private Situation _situation;
    private float _readAt = -99;
    private Dictionary<Slot, Acting[]> _fx = [];
    /// <summary>Chips sent onto the board, kept off the tray until the sim seats them; chips torn off, kept off the board until it
    /// takes them, at the place they were torn from; each until when (a chip in the hand: for good).</summary>
    private readonly Dictionary<int, float> _entering = [];
    private readonly Dictionary<int, (Vector2 At, float Until)> _leaving = [];
    /// <summary>A chip let go before it tore out: a hint over it for a moment.</summary>
    private (Slot Slot, float At)? _nudge;
    /// <summary>The build's list: its lines' rects and the chips behind each, as last drawn.</summary>
    private readonly List<(Rect2 Box, List<Vector2> From)> _propRects = [];
    private static readonly Dictionary<Link, Color> LinkColours = new()
    {
        [Link.Amp] = new("F0D9A0"),
        [Link.Mute] = new("7F93B5"),
    };
    /// <summary>An amplified minus's words; a display's package and window; a living chip's bell, a muffler's dark drops and the
    /// cold it sinks its chip in.</summary>
    private static readonly Color AmpMinus = new("F0703F"), PackBody = new("1E1C1B"), PackWindow = new("090909"), BellTone = new("A8BAAA"),
        DropTone = new("0F1523"), Sunk = new("0A0F1A");
    private Random _rng = new(7);
    private readonly Random _sparks = new(11);
    /// <summary>Chips found lately, shown by the screen's edge while the board is shut: what and when.</summary>
    private readonly ChipNews _news = new();
    private readonly List<(Mod Mod, float At)> _found = [];
    private readonly Control _newsLayer = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private const float NewsFor = 4;
    /// <summary>The chip in the hand: from the tray, or torn off the board (<see cref="_torn"/>) and not yet let go.</summary>
    private Mod? _carried;
    private bool _torn;
    private bool Carrying => _carried != null;
    /// <summary>A refusal from the sim, by the pointer for a moment.</summary>
    private (string Say, float At)? _refused;
    private const float RefusedFor = 2.5f;
    private float _now, _zoom = 0.75f;
    private Vector2 _pan = new(600, 290), _hover, _pressedAt;
    private bool _pressed, _panning;
    /// <summary>The module being pulled and where the pointer is; one let go springs back from its offset.</summary>
    private Slot? _pull;
    private Vector2 _pullTo;
    private (Slot Slot, Vector2 From, float At)? _snap;
    private (Slot Slot, Vector2 To, float At)? _shock;
    private (Vector2 At, Color Colour, float When)? _pop;
    /// <summary>A living chip being pulled off; one let go before it tore, springing back, and when.</summary>
    private Live? _livePull;
    private (Live L, Vector2 From, float At)? _liveSnap;
    private (Live L, float At)? _liveNudge;
    /// <summary>How far the hand pulls a living chip before its tentacles tear.</summary>
    private const float LiveYank = 60;
    /// <summary>
    /// The keystone socket (keystone-socket, «Тень на лёгких»): the keystone the sim seats; one dropped on it, till the sim seats it or the
    /// wait runs out; till when one torn out is kept off it; whether one waits in storage; the hand pulling it; how it all moves.
    /// </summary>
    private Mod? _keystone;
    private (Mod Mod, float Until)? _seating;
    private float _keyOutUntil = -99;
    private bool _keyStored, _keyPull, _socketRead;
    private readonly KeystoneSocket _socket = new();
    private static readonly Vector2 SocketAt = Core + new Vector2(KeystoneSocket.X, KeystoneSocket.Y);
    /// <summary>One breath's light: its exhale stroke, the socket's glow, the run under the glass.</summary>
    private static readonly Color KeyLight = Color.Color8(92, 196, 246);
    /// <summary>The keystone the socket shows: one dropped on it, else the sim's unless just torn out.</summary>
    private Mod? ShownKey => _seating is { } s ? s.Mod : _now < _keyOutUntil ? null : _keystone;
    /// <summary>How dark the lungs have gone under the seated keystone.</summary>
    private float Dark => KeystoneSocket.Dark(_socket.Seat);

    public override void _Ready()
    {
        Layer = 90;
        _window.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _font = _canvas.GetThemeDefaultFont();
        _window.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = Bg with { A = 0.98f },
            BorderColor = new Color(0.3f, 0.28f, 0.25f),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        });
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(_title);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
        for (int k = 0; k < 4; k++)
        {
            int kind = k;
            _names[k].Modulate = Colours[k].Lightened(0.25f);
            row.AddChild(_names[k]);
            if (k < 3) row.AddChild(Knob("−", () => Give(kind, -1)));
            _counts[k].CustomMinimumSize = new Vector2(18, 0);
            _counts[k].HorizontalAlignment = HorizontalAlignment.Center;
            row.AddChild(_counts[k]);
            if (k < 3) row.AddChild(Knob("+", () => Give(kind, 1)));
            row.AddChild(new Control { CustomMinimumSize = new Vector2(10, 0) });
        }
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _pressure.CustomMinimumSize = new Vector2(170, 0);
        _pressure.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(_pressure);
        box.AddChild(row);
        _wash.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _still.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _boardView.AddChild(_wash);
        _boardView.AddChild(_still);
        _boardShown.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _boardShown.Texture = _boardView.GetTexture();
        _canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _stage.AddChild(_boardShown);
        _stage.AddChild(_moving);
        _stage.AddChild(_canvas);
        box.AddChild(_stage);
        _window.AddChild(box);
        AddChild(_window);
        _newsLayer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _newsLayer.Draw += DrawNews;
        AddChild(_newsLayer);
        var wash = new ShaderMaterial { Shader = new Shader { Code = WashShader } };
        for (int i = 0; i < _washViews.Length; i++)
        {
            int mask = i;
            _washMasks[i].Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
            _washMasks[i].Draw += () => DrawMask(mask);
            _washViews[i].AddChild(_washMasks[i]);
            AddChild(_washViews[i]);
        }
        // After the masks: they render first, the board that reads them after.
        AddChild(_boardView);
        _wash.Texture = _washViews[0].GetTexture();
        wash.SetShaderParameter("first", _washViews[0].GetTexture());
        wash.SetShaderParameter("second", _washViews[1].GetTexture());
        for (int k = 0; k < 4; k++) wash.SetShaderParameter($"hue{k}", Colours[k]);
        wash.SetShaderParameter("minus", Red);
        wash.SetShaderParameter("plus", new Color("D9CDAE"));
        wash.SetShaderParameter("style", WashStyle);
        _wash.Material = wash;
        _stage.Resized += () =>
        {
            foreach (var v in _washViews) v.Size = new Vector2I(Math.Max(1, (int)_stage.Size.X), Math.Max(1, (int)_stage.Size.Y));
            _boardView.Size = new Vector2I(Math.Max(1, (int)_stage.Size.X), Math.Max(1, (int)_stage.Size.Y));
            _stillUntil = _now + StillFor;
        };
        _canvas.Draw += DrawScreen;
        _moving.Draw += DrawMoving;
        _still.Draw += DrawStill;
        _canvas.Resized += () => _framed = false;
        _canvas.GuiInput += Input;
        Labels();
    }

    private static Button Knob(string text, Action pressed)
    {
        var b = new Button { Text = $" {text} ", FocusMode = Control.FocusModeEnum.None };
        b.Pressed += pressed;
        return b;
    }

    private int Spare => C.Cores - _given.Sum();

    /// <summary>A core given to a player branch, or taken back: sent; the count shown as asked until the board says otherwise.</summary>
    private void Give(int kind, int by)
    {
        int n = _given[kind] + by;
        if (n < 0 || (by > 0 && Spare < 1)) return;
        _given[kind] = n;
        send(new SetCores((Branch)kind, n));
        Labels();
    }

    private void Labels()
    {
        _title.Text = T("chips.title");
        for (int k = 0; k < 4; k++) (_names[k].Text, _counts[k].Text) = (BranchName(k), $"{_given[k]}");
        _pressure.Text = T("chips.cores", ("n", C.Cores), ("free", Spare));
    }

    /// <summary>A refusal of a command this player sent, shown by the pointer.</summary>
    public void Refuse(string reason)
    {
        _refused = (T(reason), _now);
        _entering.Clear();
        _seating = null;
    }

    public override void _Process(double delta)
    {
        _now += (float)delta;
        bool moved = false;
        if (_now - _readAt >= ReadEvery)
        {
            _readAt = _now;
            moved = Read();
        }
        _found.RemoveAll(f => _now - f.At > NewsFor);
        if (_found.Count > 0 || _newsShown) _newsLayer.QueueRedraw();
        _newsShown = _found.Count > 0;
        double step = Flow * delta;
        foreach (var line in _line)
            foreach (var s in line)
            {
                double want = s.Feeds ? 1 : 0;
                if (s.Fed == want) continue;
                s.Fed = Math.Abs(want - s.Fed) <= step ? want : s.Fed + (Math.Sign(want - s.Fed) * step);
                moved = true;
            }
        _socket.Step((float)delta, ShownKey != null, _keyPull, _keyStored);
        // The lungs going dark and the strikes are drawn on the still board: it redraws while they move.
        if (!_socket.Settled) moved = true;
        if (moved) _stillUntil = _now + StillFor;
        bool shown = _window.Visible;
        if (shown && !_wasShown) _stillUntil = _now + StillFor;
        _wasShown = shown;
        var masks = SubViewport.UpdateMode.Disabled;
        if (shown)
        {
            if (!_framed && _canvas.Size.Y > 200)
            {
                // The board fills the screen: zoom by its height, the processor a little above the middle.
                _zoom = Math.Clamp(StashTop / 1000f, 0.55f, 1.2f);
                _pan = new Vector2(_canvas.Size.X / 2, StashTop * 0.55f);
                _framed = true;
            }
            _moving.Position = Vector2.Zero;
            _moving.Size = new Vector2(_stage.Size.X, Math.Max(0, StashTop - 6));
            _canvas.QueueRedraw();
            // What moves on the board moves slowly: 60 times a second is enough, but the hand's work follows the mouse.
            if (_now - _movingAt >= MovingStep || _pull != null || _livePull != null || Carrying)
            {
                _moving.QueueRedraw();
                _movingAt = _now;
            }
            bool view = _pan != _drawnPan || _zoom != _drawnZoom;
            (_drawnPan, _drawnZoom) = (_pan, _zoom);
            GatherWash();
            var sign = new HashCode();
            foreach (var (mask, pts, width, tone) in _strokes)
            {
                sign.Add(mask);
                sign.Add(width);
                sign.Add(tone);
                foreach (var p in pts) sign.Add(p);
            }
            int washSign = sign.ToHashCode();
            if (view || washSign != _washSign)
            {
                _washSign = washSign;
                foreach (var m in _washMasks) m.QueueRedraw();
                masks = SubViewport.UpdateMode.Once;
                var wash = (ShaderMaterial)_wash.Material;
                wash.SetShaderParameter("pan", _pan);
                wash.SetShaderParameter("zoom", _zoom);
                _boardFrames = Math.Max(_boardFrames, 2);
            }
            if (view || _now < _stillUntil || _pull != null || _snap != null || Zap > 0)
            {
                _still.QueueRedraw();
                _boardFrames = Math.Max(_boardFrames, 2);
            }
        }
        foreach (var v in _washViews) v.RenderTargetUpdateMode = masks;
        // A redraw shows in the picture only once it is rendered: two frames, so its order against the masks never matters.
        _boardView.RenderTargetUpdateMode = shown && _boardFrames > 0 ? SubViewport.UpdateMode.Once : SubViewport.UpdateMode.Disabled;
        if (_boardFrames > 0) _boardFrames--;
    }

    /// <summary>
    /// The sim read on a timer: the drop toast's news whether shown or not; while shown, the board laid out again where it changed,
    /// the hero's situation, what each chip does. True when what is drawn changed.
    /// </summary>
    private bool Read()
    {
        if (world() is not { } w)
        {
            if (_window.Visible) Close();
            return false;
        }
        if (!ReferenceEquals(w.Chips, _read) || w.Peer != _peer) Forget(w);
        var board = w.Chips.BoardOf(w.Peer);
        // A keystone taken out of the socket is no news, as a chip taken off the board is none.
        var seen = board.Seated.Concat(board.Living).Select(c => c.Id).Concat(board.Keystone is { } stone ? [stone.Id] : Array.Empty<int>());
        foreach (int id in _news.Read(w.Chips, board.Storage.Select(c => c.Id), seen))
            if (board.Storage.FirstOrDefault(c => c.Id == id) is { } dropped)
            {
                // A chip that comes once the four sent have gone is the merge's: shown by the merge place while the board is out.
                bool merged = _merging is { } sent && !board.Storage.Any(c => sent.Ids.Contains(c.Id));
                if (merged) _merging = null;
                if (merged && _window.Visible) _merged = (ModOf(dropped), _now);
                else _found.Add((ModOf(dropped), _now));
            }
        if (_merging is { } waiting && waiting.Until < _now) _merging = null;
        bool pruned = false;
        for (int i = 0; i < _merge.Length; i++)
            if (_merge[i] is { } picked && !board.Storage.Any(c => c.Id == picked.Id)) (_merge[i], pruned) = (null, true);
        foreach (var (id, until) in _entering.ToList())
            if (until < _now || !board.Storage.Any(c => c.Id == id)) _entering.Remove(id);
        foreach (var (id, (at, until)) in _leaving.ToList())
            if (until < _now || !board.Seated.Concat(board.Living).Any(c => c.Id == id && c.X == (int)at.X && c.Y == (int)at.Y)) _leaving.Remove(id);
        bool changed = !ReferenceEquals(board, _board) || board.Version != _version || pruned;
        if (changed)
        {
            (_board, _version) = (board, board.Version);
            for (int k = 0; k < 3; k++) _given[k] = board.Cores[k];
            Labels();
            _keystone = board.Keystone is { } seated ? ModOf(seated) : null;
            _keyStored = board.Storage.Any(c => c.Kind.Keystone);
        }
        if (board.Keystone == null) _keyOutUntil = -99;
        if (_seating is { } seating && (board.Keystone?.Id == seating.Mod.Id || seating.Until < _now)) _seating = null;
        if (!_socketRead)
        {
            _socket.Settle(board.Keystone != null, _keyStored);
            _socketRead = true;
        }
        var stash = board.Storage.Where(c => !_entering.ContainsKey(c.Id) && !_merge.Any(m => m?.Id == c.Id)).ToList();
        if (changed || stash.Count != _stash.Count || stash.Select(c => c.Id).Except(_stash.Select(m => m.Id)).Any())
        {
            _stash = [.. stash.Select(ModOf)];
            changed = true;
        }
        if (!_window.Visible) return false;
        var situation = w.Crew.SituationOf(w.Peer);
        bool first = !_laid, stale = !ReferenceEquals(board, _laidBoard) || board.Version != _laidVersion;
        bool laidOut = (first || stale || _leaving.Count > 0) && Lay(board, quiet: first);
        (_laidBoard, _laidVersion) = (board, board.Version);
        if (!first && !stale && !laidOut && !changed && situation == _situation) return false;
        _situation = situation;
        _lungsOn = w.Chips.On(w.Peer, Organ.Lungs);
        Work(w);
        return true;
    }

    /// <summary>Another world or hero: the board laid out anew from the overseers on, quietly, when next shown.</summary>
    private void Forget(ChipsWorld w)
    {
        (_read, _peer, _board, _version, _laidBoard, _laidVersion, _laid) = (w.Chips, w.Peer, null, -1, null, -1, false);
        foreach (var line in _line) line.Clear();
        _slots.Clear();
        _live.Clear();
        _paint.Clear();
        _entering.Clear();
        _leaving.Clear();
        Array.Clear(_merge);
        (_merging, _merged) = (null, null);
        (_carried, _pull, _livePull, _fx) = (null, null, null, []);
        (_keystone, _seating, _keyOutUntil, _keyStored, _keyPull, _socketRead) = (null, null, -99, false, false, false);
    }

    /// <summary>A chip's own random, so its traces and twigs come out the same whenever it is laid out.</summary>
    private void Reseed(int id) => _rng = new Random(unchecked((id * 7919) + 104729));

    /// <summary>
    /// The board laid out as the sim holds it: chips gone or moved off it, then the new ones on in install order, each from its host's
    /// tip or a processor pin, and the living chips with their grips. The overseers first, the first time. Quiet: nothing animates.
    /// </summary>
    private bool Lay(Board board, bool quiet)
    {
        bool changed = !_laid;
        if (!_laid)
        {
            foreach (var o in C.Overseers)
            {
                Reseed(o.Id);
                var slot = Plant(3, new Vector2(o.X, o.Y), o.Host is int h ? _slots[h] : null);
                Install(slot, OverseerOf(o), quiet: true);
                (slot.Fed, slot.Feeds, slot.Shown) = (1, true, 1);
            }
            _laid = true;
        }
        foreach (var slot in _line.Take(3).SelectMany(l => l).ToList())
        {
            if (slot.Mod is not { } m || !_slots.ContainsKey(m.Id)) continue;
            var chip = board.Seated.FirstOrDefault(c => c.Id == m.Id);
            if (chip == null || _leaving.ContainsKey(m.Id) || chip.X != (int)slot.At.X || chip.Y != (int)slot.At.Y || chip.Host != slot.Host?.Mod?.Id)
            {
                Remove(slot);
                changed = true;
            }
        }
        foreach (var chip in board.Seated)
        {
            if (_slots.TryGetValue(chip.Id, out var had))
            {
                (had.Feeds, changed) = (chip.Fed, changed || had.Feeds != chip.Fed);
                continue;
            }
            if (_leaving.ContainsKey(chip.Id) || (chip.Host is int h && !_slots.ContainsKey(h))) continue;
            Reseed(chip.Id);
            var slot = Plant((int)chip.Kind.Branch, new Vector2(chip.X, chip.Y), chip.Host is int host ? _slots[host] : null);
            Install(slot, ModOf(chip), quiet);
            (slot.Feeds, changed) = (chip.Fed, true);
            if (quiet) (slot.Fed, slot.Shown) = (chip.Fed ? 1 : 0, 1);
        }
        if (_live.RemoveAll(l => board.Living.FirstOrDefault(c => c.Id == l.Mod.Id) is not { } chip || _leaving.ContainsKey(chip.Id)
            || chip.X != (int)l.At.X || chip.Y != (int)l.At.Y) > 0) changed = true;
        foreach (var chip in board.Living)
        {
            if (_leaving.ContainsKey(chip.Id)) continue;
            var grip = chip.Grip is int g ? _slots.GetValueOrDefault(g) : null;
            if (_live.FirstOrDefault(l => l.Mod.Id == chip.Id) is { } had)
            {
                if (had.Grip != grip) (had.Grip, had.GripAt, changed) = (grip, _now, true);
                continue;
            }
            Reseed(chip.Id);
            var at = new Vector2(chip.X, chip.Y);
            var mod = ModOf(chip);
            _live.Add(new Live { Mod = mod, At = at, Grip = grip, SetAt = quiet ? -99 : _now, GripAt = quiet ? -99 : _now, Phase = (float)_rng.NextDouble() * 3, Twigs = LiveTwigs(at, mod, grip) });
            changed = true;
        }
        return changed;
    }

    /// <summary>What every fed chip does now, as the sim says, once the living chips have acted; and which living chips act.</summary>
    private void Work(ChipsWorld w)
    {
        _fx = [];
        foreach (var on in w.Chips.WorkingOf(w.Peer, _situation))
        {
            if (!_slots.TryGetValue(on.Chip, out var s) || s.Mod is not { } m) continue;
            _fx[s] = [.. m.Effects.Select((e, i) =>
            {
                if (e.Stat is not { } stat || i >= on.Now.Count) return new Acting(e, e, Link.None);
                var now = on.Now[i];
                if (on.Muffled && C.IsMinus(stat, e.Amount)) return new Acting(e, now.Amount == 0 ? null : Num(now.Stat, now.Amount), Link.Mute);
                return on.Amplified && now.Amount != e.Amount ? new Acting(e, Num(now.Stat, now.Amount), Link.Amp) : new Acting(e, e, Link.None);
            })];
        }
        foreach (var o in C.Overseers)
            if (_slots.TryGetValue(o.Id, out var s) && !_fx.ContainsKey(s)) _fx[s] = [.. s.Mod!.Effects.Select(e => new Acting(e, e, Link.None))];
        foreach (var l in _live) l.Acting = w.Chips.Acts(w.Peer, l.Mod.Id, _situation);
    }

    /// <summary>Whether the board is out.</summary>
    public bool Shown => _window.Visible;

    /// <summary>Puts the board away; a chip torn off and still in the hand goes to storage.</summary>
    public void Close()
    {
        if (_carried is { } m && _torn) LetGo(m, null);
        (_window.Visible, _carried, _torn, _pull, _livePull, _keyPull) = (false, null, false, null, null, false);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key || !key.Is(Bind.Chips)) return;
        if (_window.Visible) Close();
        else if (world() != null && mayOpen())
        {
            _window.Visible = true;
            _readAt = -99;
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    private Vector2 World(Vector2 screen) => (screen - _pan) / _zoom;

    private Slot? ChipAt(Vector2 p) =>
        All().FirstOrDefault(s => s.Mod != null && Math.Abs(s.At.X - p.X) <= ModHalf + ModLeg && Math.Abs(s.At.Y - p.Y) <= ModHalf + ModLeg);

    /// <summary>
    /// The carried chip let go at board point <paramref name="at"/>, null off the board: seated or laid there if it may go, else
    /// to storage. One torn off the board is taken off first; a living one is moved in one command.
    /// </summary>
    private void LetGo(Mod m, Vector2? at)
    {
        bool living = m.Link != Link.None;
        string? problem = at is not { } p ? "" : living ? LiveProblem(p, m) : DropProblem(p, m);
        if (_torn)
        {
            if (_leaving.TryGetValue(m.Id, out var left)) _leaving[m.Id] = (left.At, _now + SentFor);
            if (!living) send(new Sim.Chips.Remove(m.Id));
            else if (problem != null) send(new Uproot(m.Id));
        }
        if (problem != null || at is not { } to) return;
        int x = (int)Math.Round(to.X), y = (int)Math.Round(to.Y);
        if (!_torn) _entering[m.Id] = _now + SentFor;
        if (living) send(new Plant(m.Id, x, y));
        else if (Source(m.Kind, to, out var host)) send(new Install(m.Id, host?.Mod?.Id, x, y));
    }

    /// <summary>A stored chip let go on the merge place: into <paramref name="slot"/> if free, else the first free one; one that
    /// does not fit is refused with the sim's words, and stays in the tray.</summary>
    private void Pick(Mod m, int slot)
    {
        if (MergeFull) return;
        if (!FitsMerge(m))
        {
            _refused = (T("chips.cannotMerge"), _now);
            return;
        }
        if (slot < 0 || _merge[slot] != null) slot = Array.IndexOf(_merge, null);
        _merge[slot] = m;
    }

    /// <summary>A keystone let go at screen point <paramref name="screen"/>: seated if on the empty socket, else it stays in storage.
    /// A full socket is never offered (one socket, no swap): let go there, it stays in storage too.</summary>
    private void Seat(Mod m, Vector2 screen)
    {
        if (screen.Y >= StashTop - 6 || !OnSocket(World(screen)) || ShownKey != null) return;
        send(new SetKeystone(m.Id));
        _entering[m.Id] = _now + SentFor;
        (_seating, _keyOutUntil) = ((m, _now + SentFor), -99);
    }

    /// <summary>Whether board point <paramref name="p"/> is on the socket.</summary>
    private static bool OnSocket(Vector2 p) => Math.Abs(p.X - SocketAt.X) + Math.Abs(p.Y - SocketAt.Y) <= KeystoneSocket.Catch;

    /// <summary>How far the pulled keystone has given toward the hand once out of its socket, trembling as it nears tearing out.</summary>
    private Vector2 KeyPulled()
    {
        if (!_keyPull || _socket.Seat > 0) return Vector2.Zero;
        var d = _pullTo - SocketAt;
        float tension = Math.Min(1, d.Length() / YankDistance);
        var shake = new Vector2(Mathf.Sin(_now * 53), Mathf.Cos(_now * 47)) * 1.3f * tension * tension;
        return (d.LimitLength(YankDistance) * YankGive) + shake;
    }

    /// <summary>The four picked sent to merge, kept off the tray until the sim takes them; the slots empty at once.</summary>
    private void SendMerge()
    {
        if (!MergeFull) return;
        int[] ids = [.. _merge.Select(m => m!.Id)];
        send(new Sim.Chips.Merge(ids[0], ids[1], ids[2], ids[3]));
        foreach (int id in ids) _entering[id] = _now + SentFor;
        (_merging, _readAt) = ((ids, _now + SentFor), -99);
        Array.Clear(_merge);
    }

    private void Input(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton when (_stillUntil = Math.Max(_stillUntil, _now + StillFor)) < 0:
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } t when t.Position.Y >= StashTop - 6:
                _scroll = Math.Clamp(_scroll + (t.ButtonIndex == MouseButton.WheelDown ? 1 : -1), 0, MostScroll);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } w when w.Position.Y < StashTop - 6:
                var before = World(w.Position);
                _zoom = Math.Clamp(_zoom * (w.ButtonIndex == MouseButton.WheelUp ? 1.12f : 1 / 1.12f), LeastZoom, MostZoom);
                _pan = w.Position - (before * _zoom);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle } b:
                if (b.Pressed)
                {
                    int card = CardAt(b.Position);
                    if (b.ButtonIndex == MouseButton.Left && card >= 0)
                    {
                        (_carried, _torn) = (_stash[card], false);
                        return;
                    }
                    if (b.ButtonIndex == MouseButton.Left && MergeSlotAt(b.Position) is >= 0 and var slot && _merge[slot] is { } picked)
                    {
                        (_carried, _torn, _merge[slot], _readAt) = (picked, false, null, -99);
                        return;
                    }
                    if (b.ButtonIndex == MouseButton.Left && MergeButton.HasPoint(b.Position))
                    {
                        SendMerge();
                        return;
                    }
                    if (b.ButtonIndex == MouseButton.Left && Tabs().FirstOrDefault(t => t.Box.HasPoint(b.Position)) is { Say: not null } tab)
                    {
                        (_filter, _scroll) = (tab.Filter, 0);
                        return;
                    }
                    if (b.Position.Y >= StashTop - 6) return;
                    if (b.ButtonIndex == MouseButton.Left && ShownKey != null && OnSocket(World(b.Position)))
                    {
                        // The keystone comes up out of its socket first, then gives after the hand until it tears out.
                        (_keyPull, _pullTo) = (true, World(b.Position));
                        return;
                    }
                    if (b.ButtonIndex == MouseButton.Left && LiveAt(World(b.Position)) is { } live)
                    {
                        // A living chip holds on with its tentacles: pulled until they tear.
                        (_livePull, _pullTo) = (live, World(b.Position));
                        return;
                    }
                    if (b.ButtonIndex == MouseButton.Left && ChipAt(World(b.Position)) is { } chip)
                    {
                        // Every chip is pulled until it tears out; an overseer's shocks the hand halfway.
                        (_pull, _pullTo) = (chip, World(b.Position));
                        return;
                    }
                    (_pressed, _panning, _pressedAt) = (true, b.ButtonIndex != MouseButton.Left, b.Position);
                }
                else
                {
                    if (_carried is { } carried && b.ButtonIndex == MouseButton.Left)
                    {
                        if (!_torn && OnMerge(b.Position)) Pick(carried, MergeSlotAt(b.Position));
                        else if (carried.Keystone) Seat(carried, b.Position);
                        else LetGo(carried, b.Position.Y < StashTop - 6 ? World(b.Position) : null);
                        (_carried, _torn) = (null, false);
                        _readAt = -99;
                        return;
                    }
                    if (_keyPull)
                    {
                        _keyPull = false;
                        return;
                    }
                    if (_livePull != null)
                    {
                        (_liveSnap, _liveNudge) = ((_livePull, LivePulled(_livePull), _now), (_livePull, _now));
                        _livePull = null;
                        return;
                    }
                    if (_pull != null)
                    {
                        if (!_pull.Mod!.Overseers) _nudge = (_pull, _now);
                        _snap = (_pull, Pulled(_pull), _now);
                        _pull = null;
                        return;
                    }
                    _pressed = _panning = false;
                }
                break;
            case InputEventMouseMotion m:
                _hover = m.Position;
                if (_keyPull)
                {
                    _pullTo = World(m.Position);
                    if (_socket.Seat <= 0 && _pullTo.DistanceTo(SocketAt) > YankDistance && ShownKey is { } key)
                    {
                        // Torn out, it is in the hand and the sim takes it back to storage: let go on the socket to seat it again.
                        _pop = (SocketAt + KeyPulled(), KeyLight, _now);
                        send(new SetKeystone(null));
                        (_carried, _torn, _keyPull, _keyOutUntil, _readAt) = (key, false, false, _now + SentFor, -99);
                    }
                    return;
                }
                if (_livePull != null)
                {
                    _pullTo = World(m.Position);
                    if (_pullTo.DistanceTo(_livePull.At) > LiveYank)
                    {
                        // Torn off, it stays in the hand: let go on the board to move it there, anywhere else to put it away.
                        var torn = _livePull;
                        _pop = (BellAt(torn), LinkColours[torn.Mod.Link], _now);
                        _livePull = null;
                        _live.Remove(torn);
                        _leaving[torn.Mod.Id] = (torn.At, float.MaxValue);
                        (_carried, _torn) = (torn.Mod, true);
                        _stillUntil = _now + StillFor;
                    }
                    return;
                }
                if (_pull != null)
                {
                    _pullTo = World(m.Position);
                    if (_pull.Mod!.Overseers && _pullTo.DistanceTo(_pull.At) > YankDistance * ShockAt)
                    {
                        // The hand is thrown off the chip: it snaps back and the pointer is flung away from it.
                        _shock = (_pull, _pullTo, _now);
                        _snap = (_pull, Pulled(_pull) * 2.5f, _now);
                        var away = (m.Position - ((_pull.At * _zoom) + _pan)).Normalized();
                        _pull = null;
                        _canvas.WarpMouse(m.Position + (away * Fling));
                        return;
                    }
                    if (_pullTo.DistanceTo(_pull.At) > YankDistance)
                    {
                        // Torn out, it stays in the hand: let go in the tray, or straight onto the board again.
                        _pop = (_pull.At + Pulled(_pull), Colours[_pull.Kind], _now);
                        _leaving[_pull.Mod.Id] = (_pull.At, float.MaxValue);
                        (_carried, _torn) = (_pull.Mod, true);
                        Remove(_pull);
                        _pull = null;
                        _stillUntil = _now + StillFor;
                    }
                    return;
                }
                if (_pressed && !_panning && m.Position.DistanceTo(_pressedAt) > 5) _panning = true;
                if (_pressed && _panning) _pan += m.Relative;
                break;
        }
    }

    /// <summary>How far a pulled module has given toward the pointer, trembling as it nears tearing out.</summary>
    private Vector2 Pulled(Slot s)
    {
        if (s == _pull)
        {
            var d = _pullTo - s.At;
            float tension = Math.Min(1, d.Length() / YankDistance);
            var shake = new Vector2(Mathf.Sin(_now * 53), Mathf.Cos(_now * 47)) * 1.3f * tension * tension;
            return (d.LimitLength(YankDistance) * YankGive) + shake;
        }
        if (_snap is { } snap && snap.Slot == s)
        {
            float t = _now - snap.At;
            if (t < 0.4f) return snap.From * Mathf.Exp(-t * 11) * Mathf.Cos(t * 32);
        }
        return Vector2.Zero;
    }

    private static IEnumerable<Slot> Tree(Slot s) => s.Tips.SelectMany(Tree).Prepend(s);

    private IEnumerable<Slot> All() => _line.SelectMany(l => l).Where(s => s.Host == null).SelectMany(Tree);

    /// <summary>Every trace on the board: a new trace hops over each it crosses.</summary>
    private List<Trace> Others() => [.. All().SelectMany(s => s.Twigs.Select(t => t.Line).Prepend(s.Root))];

    private static float PinAt(int i) => -36 + (i * 12);

    /// <summary>A place at <paramref name="at"/>: its trace from a free pin of <paramref name="host"/>, or of the processor.</summary>
    private Slot Plant(int kind, Vector2 at, Slot? host)
    {
        if (host != null)
        {
            var (hostPin, hostSide) = Pin(host, at - host.At);
            var hostRoot = Route(hostPin, hostSide, (float)(18 + (_rng.NextDouble() * 8)), at);
            var path = host.Path.Concat(hostRoot.Pts).ToArray();
            var tip = new Slot { Kind = kind, Host = host, At = at, Root = hostRoot, Path = path, PathAlong = Lengths(path), Phase = (float)_rng.NextDouble() * 3, Shown = 1 };
            tip.Used.Add(hostRoot.Pts[^1]);
            host.Tips.Add(tip);
            _line[kind].Add(tip);
            return tip;
        }
        var side = Out[kind];
        var across = new Vector2(-side.Y, side.X);
        int own = _line[kind].Count(s => s.Host == null);
        // The pin keeps the traces in the order of where they go, so none crosses another by the processor; the nearer a
        // pin to the side its trace turns to, the sooner it turns, and the turns run side by side like a fan.
        float target = (at - Core).Dot(across);
        var taken = _line[kind].Where(s => s.Host == null)
            .Select(s => (Pin: (s.Root.Pts[0] - Core).Dot(across), Goes: (s.At - Core).Dot(across))).ToList();
        int pin = Enumerable.Range(0, PinOrder.Length).Where(i => taken.All(t => Math.Abs(t.Pin - PinAt(i)) > 1))
            .OrderBy(i => taken.Count(t => Math.Sign(PinAt(i) - t.Pin) != Math.Sign(target - t.Goes)))
            .ThenBy(i => Math.Abs(PinAt(i) - Math.Clamp(target * 0.3f, -36, 36)))
            .DefaultIfEmpty(PinOrder[own % PinOrder.Length]).First();
        var from = Core + (side * (CoreHalf + PinLength)) + (across * PinAt(pin));
        int toward = target < PinAt(pin) ? pin : PinOrder.Length - 1 - pin;
        var root = Route(from, side, 12 + (toward * 6), at);
        var born = new Slot { Kind = kind, At = at, Root = root, Path = root.Pts, PathAlong = root.Along, Phase = (float)_rng.NextDouble() * 3 };
        born.Used.Add(root.Pts[^1]);
        _line[kind].Add(born);
        return born;
    }

    /// <summary>The player's branch whose side of the board <paramref name="p"/> is on: air left, charge right, satiety below; 3 above.</summary>
    private static int SideOf(Vector2 p)
    {
        var d = p - Core;
        return Math.Abs(d.X) > Math.Abs(d.Y) ? (d.X < 0 ? 0 : 1) : (d.Y > 0 ? 2 : 3);
    }

    /// <summary>The processor's pins on a branch's side no trace leaves yet.</summary>
    private int FreePins(int kind) => PinOrder.Length - _line[kind].Count(s => s.Host == null);

    /// <summary>A module's places no chip takes yet.</summary>
    private static int FreeTips(Slot s) => s.Mod is { } m && s.Kind < 3 ? Math.Max(0, m.Tips - s.Tips.Count) : 0;

    /// <summary>Cores a branch has with no chip to feed.</summary>
    private int FreeCores(int kind) => Math.Max(0, _given[kind] - _line[kind].Count);

    /// <summary>Where a chip dropped at <paramref name="p"/> gets its trace from: the nearest of the processor and the branch's
    /// modules with a free place (<see cref="ChipBoard.Source"/>). False when the branch has none.</summary>
    private bool Source(int kind, Vector2 p, out Slot? host)
    {
        var hosts = _line[kind].Where(s => FreeTips(s) > 0 && s.Mod != null).ToList();
        bool found = ChipBoard.Source(p.X, p.Y, FreePins(kind) > 0, CoreHalf, hosts.Select(s => (s.Mod!.Id, (double)s.At.X, (double)s.At.Y)), ModHalf, out int? id);
        host = id is int h ? hosts.First(s => s.Mod!.Id == h) : null;
        return found;
    }

    /// <summary>Why a chip cannot be dropped at <paramref name="p"/>; null when it can.</summary>
    private string? DropProblem(Vector2 p, Mod m)
    {
        if (SideOf(p) != m.Kind) return T("chips.drop.branch", ("branch", BranchName(SideOf(p)).ToLowerInvariant()));
        if (Boxes(except: null).Any(b => b.Grow(ModHalf + ModLeg - 4).HasPoint(p))) return T("chips.drop.chip");
        if (Others().SelectMany(t => Samples(t, 4)).Any(q => q.DistanceTo(p) < ModHalf + ModLeg + 8)) return T("chips.drop.trace");
        if (Words().Any(b => b.Grow(ModHalf).HasPoint(p))) return T("chips.drop.words");
        if (!Source(m.Kind, p, out _)) return T("chips.noPlace");
        return null;
    }

    /// <summary>The seated chip a living chip at <paramref name="at"/> roots into, as the sim picks it: the nearest of the player's
    /// within its reach.</summary>
    private Slot? Nearest(Vector2 at) =>
        All().Where(o => o.Mod is { Overseers: false } && o.At.DistanceTo(at) <= LiveReach).OrderBy(o => o.At.DistanceSquaredTo(at)).ThenBy(o => o.Mod!.Id).FirstOrDefault();

    /// <summary>Whether a living chip acts now, as the sim says.</summary>
    private static bool Acts(Live l) => l.Acting;

    /// <summary>The living chips acting on this chip now.</summary>
    private IEnumerable<Live> Holders(Slot s) => _live.Where(l => l.Grip == s && Acts(l));

    /// <summary>One plus or minus as it works now: what the chip says, what is left of it (none: muted), and the link that changed it.</summary>
    private readonly record struct Acting(Effect Base, Effect? Now, Link By);

    /// <summary>Why a living chip cannot sit at <paramref name="p"/>; null when it can.</summary>
    private string? LiveProblem(Vector2 p, Mod m)
    {
        if (Boxes(except: null).Any(b => b.Grow(LiveR - 6).HasPoint(p))) return T("chips.drop.chip");
        var samples = Others().SelectMany(t => Samples(t, 4)).ToList();
        if (samples.Any(q => q.DistanceTo(p) < LiveClear)) return T("chips.drop.trace");
        if (Words().Any(b => b.Grow(LiveR).HasPoint(p))) return T("chips.drop.words");
        if (Nearest(p) == null) return T("chips.drop.noChipNear");
        return null;
    }

    /// <summary>A living chip's two twigs, each the way it crosses the least: what it does and when, then what it eats. They keep
    /// off the side its tentacles go.</summary>
    private Twig[] LiveTwigs(Vector2 at, Mod m, Slot? gripped)
    {
        var grip = gripped?.At ?? Nearest(at)?.At ?? (at + Vector2.Down);
        var toGrip = (grip - at).Normalized();
        var when = WhenIcons[(int)m.When];
        string by = m.By.ToString("0.0#", CultureInfo.InvariantCulture), whenSays = WhenSays(m.When);
        var specs = new List<(Effect E, Icon Inside, Icon After, string Say, Color? Tint)>
        {
            m.Link == Link.Amp
                ? (new Effect($"×{by}", true), Icon.None, when, T("chips.twig.amplifies", ("by", by), ("when", whenSays)), LinkColours[Link.Amp])
                : (new Effect("", true), Icon.Mute, when, T("chips.twig.muffles", ("when", whenSays)), LinkColours[Link.Mute]),
            (new Effect($"+{m.Hunger}", false), Icon.None, Icon.Food, T("chips.twig.hunger", ("n", m.Hunger)), null),
        };
        var traces = Segments(Others());
        var boxes = Boxes(except: null).Where(b => !b.HasPoint(at)).ToList();
        var labels = Words();
        var made = new List<Twig>();
        foreach (var spec in specs)
        {
            Twig? best = null;
            (int Bad, float Good) score = (int.MaxValue, float.MinValue);
            foreach (var dir in Eight)
                foreach (float length in (float[])[26, 38, 52])
                {
                    var from = at + (dir * (LiveR + 2));
                    var twig = Leg(spec.E, [from, from + (dir * length)], spec.Inside, spec.After, spec.Say, spec.Tint);
                    var leg = (from, from + (dir * length));
                    var words = labels.Concat(made.Select(t => t.Box)).ToList();
                    int bad = (traces.Any(g => Hits(g, twig.Box)) ? 4 : 0) + (boxes.Any(b => b.Intersects(twig.Box)) ? 4 : 0)
                        + (words.Any(b => b.Intersects(twig.Box)) ? 4 : 0) + (dir.Dot(toGrip) > 0.5f ? 3 : 0)
                        + (words.Any(b => Hits(leg, b)) || boxes.Any(b => Hits(leg, b)) ? 1 : 0);
                    float good = -length - (dir.Dot(toGrip) * 20) + (Math.Abs(dir.X) > 0.9f ? 8 : 0);
                    if (bad < score.Bad || (bad == score.Bad && good > score.Good)) (best, score) = (twig, (bad, good));
                }
            made.Add(best!);
        }
        return [.. made];
    }

    private Live? LiveAt(Vector2 p) => _live.LastOrDefault(l => l.At.DistanceTo(p) <= LiveR + 4);

    private void Install(Slot slot, Mod mod, bool quiet = false)
    {
        slot.Mod = mod;
        slot.SetAt = quiet ? -99 : _now;
        _slots[mod.Id] = slot;
        // Each plus or minus tries every way and length; the first rule is that its words cross no trace, chip or other words,
        // then that its leg crosses no words or chips, then that it keeps clear of everything.
        var twigs = new List<Twig>();
        foreach (var effect in mod.Effects)
        {
            var traces = Segments(Others());
            var boxes = Boxes(except: null);
            var labels = Words();
            var points = traces.SelectMany(g => new[] { g.A, g.B, (g.A + g.B) / 2 }).Concat(All().Select(s => s.At)).ToList();
            Twig? best = null;
            (int Bad, float Room) score = (int.MaxValue, 0);
            foreach (var dir in Eight.OrderBy(_ => _rng.Next()))
                foreach (float length in (float[])[70, 86, 104])
                {
                    var (from, side) = Pin(slot, dir, take: false);
                    var end = slot.At + (dir * length);
                    var lead = from + (side * 10);
                    end = Snap(lead, end);
                    var pts = Chamfer(Clean([from, lead, .. Octi(lead, end)]));
                    var twig = Leg(effect, pts);
                    var own = pts.Zip(pts.Skip(1), (a, b) => (A: a, B: b)).ToList();
                    int bad = (traces.Any(g => Hits(g, twig.Box)) ? 4 : 0) + (Jaggy(pts) ? 4 : 0) + (boxes.Any(b => b.Intersects(twig.Box)) ? 4 : 0)
                        + (labels.Any(b => b.Intersects(twig.Box)) ? 4 : 0)
                        + own.Count(g => labels.Any(b => Hits(g, b)) || boxes.Any(b => b.GetCenter().DistanceTo(slot.At) > 1 && Hits(g, b)));
                    float room = points.Where(p => p.DistanceTo(slot.At) > ModHalf + 8)
                        .Select(p => Math.Min(p.DistanceTo(end), p.DistanceTo(twig.Box.GetCenter()))).DefaultIfEmpty(999).Min();
                    if (bad < score.Bad || (bad == score.Bad && room > score.Room)) (best, score) = (twig, (bad, room));
                }
            Pin(slot, best!.Line.Pts[0] - slot.At, take: true, exact: best.Line.Pts[0]);
            twigs.Add(best);
            slot.Twigs = [.. twigs];
        }
    }

    /// <summary>A plus or minus on these corners: its display at the end, its unit beyond it, away from the chip.</summary>
    private Twig Leg(Effect effect, List<Vector2> pts, Icon? inside = null, Icon? after = null, string? say = null, Color? tint = null)
    {
        var u = (pts[^1] - pts[^2]).Normalized();
        var align = u.X > 0.3f ? HorizontalAlignment.Left : u.X < -0.3f ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        var (digits, _, unit) = Reading(effect.Text);
        var inIcon = inside ?? (digits == null ? effect.Icon : Icon.None);
        var afterIcon = after ?? (digits != null ? effect.Icon : Icon.None);
        // Room for one more digit: an amplified number may grow longer.
        float w = digits == null ? (inIcon != Icon.None ? IconW + 8 : Measure(effect.Text, TwigFont, 1) + 8) : PackWidth(digits.Length + (digits[0] == '×' ? 0 : 1));
        var pack = PackAt(pts[^1], u, align, w, out _);
        var box = pack.Expand(pts[^1]);
        if (afterIcon != Icon.None || (digits != null && unit.Length > 0)) box = box.Merge(UnitBox(pack, align, afterIcon, unit, 1));
        return new Twig { Effect = effect, Line = Made(pts), Out = u, Align = align, Box = box.Grow(1), Inside = inIcon, After = afterIcon, Say = say ?? "", Tint = tint };
    }

    /// <summary>A twig's words as its display shows them: the sign and number in segments, the unit beside; no digits: words only.</summary>
    private static (string? Digits, int Number, string Unit) Reading(string text)
    {
        // A factor shows as it is and never counts.
        if (text.Length >= 2 && text[0] == '×') return (text, 0, "");
        if (text.Length < 2 || (text[0] != '+' && text[0] != '−') || !char.IsAsciiDigit(text[1])) return (null, 0, text);
        int i = 1;
        while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
        int n = int.Parse(text[1..i], CultureInfo.InvariantCulture);
        return (text[..i], text[0] == '−' ? -n : n, text[i..].Trim());
    }

    private static float PackWidth(int chars) => (chars * SegW) + ((chars - 1) * SegGap) + 7;

    /// <summary>A display's package at a twig's end: beside it for a twig running sideways, under or over one running down or up;
    /// <paramref name="lead"/> is where the twig's last stub meets it.</summary>
    private static Rect2 PackAt(Vector2 end, Vector2 u, HorizontalAlignment align, float w, out Vector2 lead)
    {
        bool down = u.Y >= 0;
        float x = align switch { HorizontalAlignment.Left => end.X + 6, HorizontalAlignment.Right => end.X - 6 - w, _ => end.X - (w / 2) };
        float y = align != HorizontalAlignment.Center ? end.Y - (PackH / 2) : down ? end.Y + 6 : end.Y - 6 - PackH;
        lead = align switch
        {
            HorizontalAlignment.Left => new Vector2(x, end.Y),
            HorizontalAlignment.Right => new Vector2(x + w, end.Y),
            _ => new Vector2(end.X, down ? y : y + PackH),
        };
        return new Rect2(x, y, w, PackH);
    }

    /// <summary>A unit read the other way round, for words left of their display: «% бег» becomes «бег %».</summary>
    private static string UnitText(string unit, HorizontalAlignment align) =>
        align == HorizontalAlignment.Right && unit.StartsWith('%') ? $"{unit[1..].Trim()} %" : unit;

    /// <summary>Where a display's unit stands: after its window, or before it on a twig running left.</summary>
    private Rect2 UnitBox(Rect2 pack, HorizontalAlignment align, Icon icon, string unit, float zoom)
    {
        float w = icon != Icon.None ? IconW : Measure(UnitText(unit, align), UnitFont, zoom), h = PackH - 2;
        float x = align == HorizontalAlignment.Right ? pack.Position.X - 4 - w : pack.End.X + 4;
        return new Rect2(x, pack.GetCenter().Y - (h / 2), w, h);
    }

    /// <summary>How wide words are on the board when <see cref="Write"/> draws them at this zoom, its smallest screen font included.</summary>
    private float Measure(string text, int size, float zoom) => _font.GetStringSize(text, HorizontalAlignment.Left, -1, WritePx(size, zoom)).X / zoom;

    private static int WritePx(int size, float zoom) => Math.Max(9, (int)Math.Round(size * zoom * 1.1f));

    /// <summary>The box of words at <paramref name="at"/>, by the length of the text, with a little air round it.</summary>
    private static Rect2 LabelBox(Vector2 at, string text, HorizontalAlignment align)
    {
        float w = (text.Length * 6.6f) + 6, h = 16;
        float x = align switch { HorizontalAlignment.Left => at.X - 3, HorizontalAlignment.Right => at.X - w + 3, _ => at.X - (w / 2) };
        return new Rect2(x, at.Y - (h / 2), w, h);
    }

    private static List<(Vector2 A, Vector2 B)> Segments(IEnumerable<Trace> traces) =>
        [.. traces.SelectMany(t => t.Pts.Zip(t.Pts.Skip(1), (a, b) => (a, b)))];

    /// <summary>The words already on the board: the legs' and the modules' names.</summary>
    private List<Rect2> Words() => [.. All().SelectMany(s => s.Twigs.Select(t => t.Box)).Concat(_live.SelectMany(l => l.Twigs.Select(t => t.Box)))];

    /// <summary>The chips on the board and the processor, but the ones holding <paramref name="except"/>.</summary>
    private List<Rect2> Boxes(Vector2[]? except)
    {
        var half = new Vector2(ModHalf + ModLeg + 6, ModHalf + ModLeg + 6);
        return [.. All().Select(s => new Rect2(s.At - half, half * 2))
            .Concat(_live.Select(l => new Rect2(l.At - (Vector2.One * (LiveR + 8)), Vector2.One * (LiveR + 8) * 2)))
            .Append(new Rect2(Core - (Vector2.One * (CoreHalf + 10)), Vector2.One * (CoreHalf + 10) * 2))
            .Where(b => except == null || !except.Any(b.HasPoint))];
    }

    /// <summary>Whether a segment touches a box, by points every 3 px.</summary>
    private static bool Hits((Vector2 A, Vector2 B) g, Rect2 box)
    {
        int n = Math.Max(1, (int)(g.A.DistanceTo(g.B) / 3));
        for (int i = 0; i <= n; i++)
            if (box.HasPoint(g.A.Lerp(g.B, i / (float)n))) return true;
        return false;
    }

    /// <summary>A free pin of the module on the side facing <paramref name="toward"/>, the one nearest that way first; taken unless asked not to.</summary>
    private static (Vector2 From, Vector2 Side) Pin(Slot slot, Vector2 toward, bool take = true, Vector2? exact = null)
    {
        var side = Math.Abs(toward.X) >= Math.Abs(toward.Y) ? new Vector2(Math.Sign(toward.X), 0) : new Vector2(0, Math.Sign(toward.Y));
        var across = new Vector2(-side.Y, side.X);
        float lean = toward.Normalized().Dot(across);
        if (exact is { } pin)
        {
            slot.Used.Add(pin);
            return (pin, side);
        }
        foreach (var p in ModPins.OrderBy(p => Math.Abs((p / PinStep) - lean)))
        {
            var at = slot.At + (side * (ModHalf + ModLeg)) + (across * p);
            if (slot.Used.Any(u => u.DistanceTo(at) < 1)) continue;
            if (take) slot.Used.Add(at);
            return (at, side);
        }
        return (slot.At + (side * (ModHalf + ModLeg)), side);
    }

    /// <summary>A chip off the layout, every chip on its tips with it: as the sim has taken it, or torn off by the hand.</summary>
    private void Remove(Slot slot)
    {
        foreach (var s in Tree(slot).ToList())
        {
            // Traces that are gone leave nothing for a newer one to hop over.
            foreach (var t in s.Twigs) t.Line.Drawn = 0;
            s.Root.Drawn = 0;
            if (s.Mod != null) _slots.Remove(s.Mod.Id);
            _line[s.Kind].Remove(s);
        }
        slot.Mod = null;
        slot.Tips.Clear();
        slot.Twigs = [];
        if (slot.Host is { } host)
        {
            host.Tips.Remove(slot);
            host.Used.RemoveAll(u => u.DistanceTo(slot.Root.Pts[0]) < 1);
        }
        foreach (var l in _live.Where(l => l.Grip != null && !_slots.ContainsKey(l.Grip.Mod?.Id ?? int.MinValue))) l.Grip = null;
        _fx = _fx.Where(p => p.Key.Mod != null).ToDictionary(p => p.Key, p => p.Value);
    }

    // ---- Routing: the rules of a circuit board ----

    /// <summary>
    /// A trace from a pin, straight out along <paramref name="lead"/> for <paramref name="stub"/>, then through a few loose
    /// waypoints to the footprint at <paramref name="to"/>: every run horizontal, vertical or diagonal, no turn sharper than a
    /// right angle, right angles cut to two 45° bends, never across the processor; now and then a meander on its longest run.
    /// </summary>
    private Trace Route(Vector2 from, Vector2 lead, float stub, Vector2 to)
    {
        var start = from + (lead * stub);
        var main = (to - start).Normalized();
        var across = new Vector2(-main.Y, main.X);
        float dist = start.DistanceTo(to);
        // Of many random shapes the cheapest wins: one through words or chips almost never, then one running along another
        // trace, then one crossing many, then a long one.
        var avoid = Words().Concat(Boxes(except: [from, to])).ToList();
        var others = Segments(Others());
        List<Vector2>? best = null;
        float cheapest = float.MaxValue;
        for (int tries = 0; tries < RouteTries; tries++)
        {
            bool last = tries == RouteTries - 1;
            int bends = !last ? _rng.Next(tries < 20 ? 3 : 4) : 0;
            float swing = tries < 14 ? 0.3f : 0.45f;
            var way = new List<Vector2> { start };
            for (int j = 1; j <= bends; j++)
            {
                float t = (j + (((float)_rng.NextDouble() - 0.5f) * 0.5f)) / (bends + 1);
                way.Add(start.Lerp(to, t) + (across * (float)((_rng.NextDouble() * 2) - 1) * dist * swing));
            }
            way.Add(to);
            way.RemoveAt(way.Count - 1);
            // A waypoint by the chip leaves no room for the last runs: the trace aims at the lead from the one before.
            while (way.Count > 1 && Math.Max(Math.Abs(way[^1].X - to.X), Math.Abs(way[^1].Y - to.Y)) < ModHalf + ModLeg + Stub + PinStep) way.RemoveAt(way.Count - 1);
            var pts = new List<Vector2> { from, start };
            var at = start;
            for (int j = 1; j < way.Count; j++)
            {
                var w = Snap(at, way[j]);
                pts.AddRange(Octi(at, w, slantFirst: j == 1));
                at = w;
            }
            // It aims at a lead, not the chip's middle: the last run ends before the lead and goes straight in.
            var (before, contact) = Aim(at, to);
            pts.AddRange(Octi(at, before));
            pts.Add(contact);
            pts = Chamfer(Clean(pts));
            var own = new Rect2(to - (Vector2.One * (ModHalf + ModLeg + 2)), Vector2.One * (ModHalf + ModLeg + 2) * 2);
            bool through = pts.Zip(pts.Skip(1), (a, b) => (A: a, B: b)).SkipLast(1).Any(g => Hits(g, own));
            if ((!Fits(pts, main) || through || Jaggy(pts)) && !(last && best == null)) continue;
            pts = Meander(pts);
            float cost = RouteCost(pts, avoid, others);
            if (cost < cheapest) (best, cheapest) = (pts, cost);
        }
        return Made(best!);
    }

    /// <summary>What a shape of trace costs: every run through words or a chip, every 3 px closer than <see cref="Clear"/>
    /// alongside another trace, every crossing, and its length.</summary>
    private static float RouteCost(List<Vector2> pts, List<Rect2> avoid, List<(Vector2 A, Vector2 B)> others)
    {
        var own = pts.Zip(pts.Skip(1), (a, b) => (A: a, B: b)).ToList();
        int boxes = own.Count(g => avoid.Any(box => Hits(g, box)));
        int crossings = own.Sum(g => others.Count(o => Cross(g.A, g.B, o.A, o.B, out _, out _)));
        int alongside = 0;
        float length = 0;
        foreach (var g in own)
        {
            float l = g.A.DistanceTo(g.B);
            length += l;
            if (l < 0.1f) continue;
            var u = (g.B - g.A) / l;
            for (float d = 0; d <= l; d += 3)
            {
                var p = g.A + (u * d);
                // Its two ends sit on pins beside other pins: those few pixels are the footprint's, not a run alongside.
                if (p.DistanceTo(pts[0]) < 10 || p.DistanceTo(pts[^1]) < 10) continue;
                foreach (var o in others)
                {
                    var v = o.B - o.A;
                    float ol = v.Length();
                    if (ol < 0.1f || Math.Abs(u.Dot(v / ol)) < 0.9f) continue;
                    if (p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, o.A, o.B)) < Clear)
                    {
                        alongside++;
                        break;
                    }
                }
            }
        }
        return (boxes * 1000) + (alongside * 30) + (crossings * 60) + (length / 50);
    }

    /// <summary>The lead a trace coming from <paramref name="at"/> lands on, on the side of the chip facing it: the point
    /// <see cref="Stub"/> before it and the lead's outer end. Of the leads, the nearest whose last runs have no step too small to read.</summary>
    private static (Vector2 Before, Vector2 Contact) Aim(Vector2 at, Vector2 to)
    {
        var d0 = at - to;
        var side = Math.Abs(d0.X) >= Math.Abs(d0.Y) ? new Vector2(Math.Sign(d0.X), 0) : new Vector2(0, Math.Sign(d0.Y));
        var across = new Vector2(-side.Y, side.X);
        float a = d0.Dot(across), along = d0.Dot(side) - (ModHalf + ModLeg + Stub);
        bool Tiny(float v) => Math.Abs(v) > 0.5f && Math.Abs(v) < MinJog;
        float p = ModPins.OrderBy(p => Tiny(a - p) || Tiny(along) || Tiny(Math.Abs(along) - Math.Abs(a - p)) ? 1 : 0).ThenBy(p => Math.Abs(p - a)).First();
        return (to + (side * (ModHalf + ModLeg + Stub)) + (across * p), to + (side * (ModHalf + ModLeg)) + (across * p));
    }

    /// <summary>Whether a run shorter than <see cref="MinJog"/> sits between two parallel ones: a step that reads as a kink.</summary>
    private static bool Jaggy(List<Vector2> pts)
    {
        for (int i = 1; i + 2 < pts.Count; i++)
            if (pts[i].DistanceTo(pts[i + 1]) < MinJog && (pts[i] - pts[i - 1]).Normalized().Dot((pts[i + 2] - pts[i + 1]).Normalized()) > 0.99f) return true;
        return false;
    }

    /// <summary>A free waypoint moved so the run to it from <paramref name="p"/> has no step too small to read: a diagonal of a
    /// few pixels becomes none, a straight of a few pixels before a diagonal becomes none.</summary>
    private static Vector2 Snap(Vector2 p, Vector2 w)
    {
        var d = w - p;
        float ax = Math.Abs(d.X), ay = Math.Abs(d.Y);
        if (Math.Min(ax, ay) < MinJog) return ax < ay ? new Vector2(p.X, w.Y) : new Vector2(w.X, p.Y);
        if (Math.Abs(ax - ay) < MinJog) return p + new Vector2(Math.Sign(d.X) * Math.Max(ax, ay), Math.Sign(d.Y) * Math.Max(ax, ay));
        return w;
    }

    /// <summary>From <paramref name="p"/> to <paramref name="q"/> in one straight run and one diagonal, in either order.</summary>
    private Vector2[] Octi(Vector2 p, Vector2 q, bool slantFirst = false)
    {
        var d = q - p;
        float diag = Math.Min(Math.Abs(d.X), Math.Abs(d.Y));
        var slant = new Vector2(Math.Sign(d.X) * diag, Math.Sign(d.Y) * diag);
        return [p + (slantFirst || _rng.Next(2) == 0 ? slant : d - slant), q];
    }

    /// <summary>No point twice, no corner on a straight line.</summary>
    private static List<Vector2> Clean(List<Vector2> pts)
    {
        var o = new List<Vector2>();
        foreach (var p in pts)
        {
            if (o.Count > 0 && o[^1].DistanceTo(p) < 0.5f) continue;
            if (o.Count >= 2 && (o[^1] - o[^2]).Normalized().Dot((p - o[^1]).Normalized()) > 0.999f)
            {
                o[^1] = p;
                continue;
            }
            o.Add(p);
        }
        return o;
    }

    /// <summary>Every turn at most a right angle, every run heading on, none across the processor.</summary>
    private static bool Fits(List<Vector2> pts, Vector2 main)
    {
        var guard = new Rect2(Core - (Vector2.One * (CoreHalf + 4)), Vector2.One * (CoreHalf + 4) * 2);
        for (int i = 2; i < pts.Count; i++)
        {
            var u = (pts[i] - pts[i - 1]).Normalized();
            if (u.Dot(main) < -0.2f || u.Dot((pts[i - 1] - pts[i - 2]).Normalized()) < -0.01f) return false;
            for (float t = 0; t <= 1; t += 0.1f)
                if (guard.HasPoint(pts[i - 1].Lerp(pts[i], t))) return false;
        }
        return true;
    }

    /// <summary>A right angle cut into two 45° bends.</summary>
    private static List<Vector2> Chamfer(List<Vector2> pts)
    {
        var o = new List<Vector2> { pts[0] };
        for (int i = 1; i < pts.Count - 1; i++)
        {
            Vector2 u = pts[i] - pts[i - 1], v = pts[i + 1] - pts[i];
            float lu = u.Length(), lv = v.Length();
            if (Math.Abs(u.Dot(v) / (lu * lv)) < 0.2f)
            {
                float cut = Math.Min(9, Math.Min(lu, lv) * 0.45f);
                o.Add(pts[i] - (u / lu * cut));
                o.Add(pts[i] + (v / lv * cut));
            }
            else o.Add(pts[i]);
        }
        o.Add(pts[^1]);
        return o;
    }

    /// <summary>Now and then an accordion of 45° teeth on the longest run, as a board evens out its traces' lengths.</summary>
    private List<Vector2> Meander(List<Vector2> pts)
    {
        if (_rng.NextDouble() > MeanderChance) return pts;
        const float flat = 3, rise = 6;
        const int teeth = 4;
        const float span = teeth * ((2 * flat) + (2 * rise));
        int best = -1;
        float most = 0;
        for (int i = 2; i < pts.Count; i++)
        {
            // Only a straight run across or along the board: on a diagonal the teeth read as a staircase.
            var run = pts[i] - pts[i - 1];
            float l = run.Length();
            if (Math.Abs(run.X) > 0.01f && Math.Abs(run.Y) > 0.01f) continue;
            if (l > most) (best, most) = (i, l);
        }
        if (best < 0 || most < span + 50) return pts;
        var a = pts[best - 1];
        var u = (pts[best] - a) / most;
        var n = new Vector2(-u.Y, u.X) * (_rng.Next(2) == 0 ? 1 : -1);
        var p = a + (u * ((most - span) / 2));
        var add = new List<Vector2> { p };
        for (int k = 0; k < teeth; k++)
        {
            add.Add(p += u * flat);
            add.Add(p += (u + n) * rise);
            add.Add(p += u * flat);
            add.Add(p += (u - n) * rise);
        }
        pts.InsertRange(best, add);
        return pts;
    }

    /// <summary>A trace on these corners, hopping over every older trace it crosses.</summary>
    private Trace Made(List<Vector2> pts)
    {
        var t = new Trace { Pts = [.. pts], Along = Lengths(pts) };
        var hops = new List<(float, float, Trace)>();
        foreach (var o in Others())
            for (int i = 1; i < t.Pts.Length; i++)
                for (int j = 1; j < o.Pts.Length; j++)
                {
                    if (!Cross(t.Pts[i - 1], t.Pts[i], o.Pts[j - 1], o.Pts[j], out float a, out float b)) continue;
                    float mine = t.Along[i - 1] + (a * (t.Along[i] - t.Along[i - 1]));
                    float theirs = o.Along[j - 1] + (b * (o.Along[j] - o.Along[j - 1]));
                    if (mine > Hop * 2 && mine < t.Length - (Hop * 2) && hops.All(h => Math.Abs(h.Item1 - mine) > Hop * 2.5f)) hops.Add((mine, theirs, o));
                }
        t.Hops = [.. hops];
        return t;
    }

    private static bool Cross(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2, out float t, out float u)
    {
        Vector2 r = p2 - p, s = q2 - q, qp = q - p;
        float den = r.Cross(s);
        (t, u) = (0, 0);
        if (Math.Abs(den) < 1e-6f) return false;
        (t, u) = (qp.Cross(s) / den, qp.Cross(r) / den);
        return t > 0.001f && t < 0.999f && u > 0.001f && u < 0.999f;
    }

    private static IEnumerable<Vector2> Samples(Trace t, float step = 16) =>
        Enumerable.Range(0, (int)(t.Length / step) + 1).Select(i => PointAt(t.Pts, t.Along, i * step));

    private static float[] Lengths(IReadOnlyList<Vector2> pts)
    {
        var along = new float[pts.Count];
        for (int i = 1; i < pts.Count; i++) along[i] = along[i - 1] + pts[i - 1].DistanceTo(pts[i]);
        return along;
    }

    private int CardAt(Vector2 p)
    {
        for (int i = 0; i < _stash.Count; i++)
            if (CardRect(i).HasPoint(p)) return i;
        return -1;
    }

    private Rect2 CardRect(int i)
    {
        int at = InTray().IndexOf(i) - (_scroll * PerRow);
        if (at < 0 || at >= Rows * PerRow) return new Rect2(-9999, -9999, 0, 0);
        return new(10 + (at % PerRow * (TrayCell + CardGap)), StashTop + TabH + (at / PerRow * (TrayCell + CardGap)), TrayCell, TrayCell);
    }

    // ---- Drawing ----

    private float Sprouted(Slot s) => s.SetAt < 0 ? 1 : Math.Clamp((_now - s.SetAt - SignalRun - LightUp) / Sprout, 0, 1);

    /// <summary>How bright the wardens' traces flash after a shock, 0 to 1.</summary>
    private float Zap => _shock is { } z && _now - z.At < ShockTime ? 1 - ((_now - z.At) / ShockTime) : 0;

    private static SubViewport WashView() =>
        new() { TransparentBg = true, Disable3D = true, UseHdr2D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };

    /// <summary>Which mask a branch paints into, and its channel there; minuses paint the second mask's green.</summary>
    private static (int Mask, Color Channel) Ink(int kind) => kind switch
    {
        0 => (0, new Color(1, 0, 0)),
        1 => (0, new Color(0, 1, 0)),
        2 => (0, new Color(0, 0, 1)),
        _ => (1, new Color(1, 0, 0)),
    };

    /// <summary>
    /// This frame's strokes under the board: every lit trace of a branch painted soft into its channel, a blot round an awake
    /// module, a small red blot under a minus's resistor. The paint creeps after a growing trace, spreads wider for a few
    /// seconds and dries where it lay when the trace goes dark.
    /// </summary>
    private void GatherWash()
    {
        float dt = Math.Clamp(_now - _washAt, 0, 0.1f);
        _washAt = _now;
        _strokes.Clear();
        foreach (var s in All().Where(s => s.Visible))
        {
            bool lit = (s.Host == null ? (s.Mod == null ? s.Fed > 0 : s.Awake) : s.Fed > 0 && (s.Mod == null || s.Awake)) && !(IsLungs(s) && Dark >= 0.5f);
            float reach = s.Host == null ? s.Root.Drawn : (float)s.Fed * s.Root.Length;
            var ink = Ink(s.Kind);
            float wet = Paint(s.Root, lit ? reach : 0, ink, dt);
            if (s.Mod != null && wet > 0)
                for (int k = 0; k < 3; k++)
                    _strokes.Add((ink.Mask, [s.At], (ModHalf + 8 + (k * 20)) * (0.5f + (0.5f * wet)), ink.Channel with { A = WashAlphas[k + 1] * wet }));
            foreach (var t in s.Twigs) WashTwig(t, lit && s.Awake ? t.Line.Drawn : 0, dt);
        }
        foreach (var l in _live)
            foreach (var t in l.Twigs) WashTwig(t, Acts(l) ? t.Line.Length * There(l) : 0, dt);
    }

    /// <summary>A twig's paint: its leg, its display's window light, a faint wash under its unit.</summary>
    private void WashTwig(Twig t, float reach, float dt)
    {
        var tint = t.Effect.Good ? new Color(0, 0, 1) : new Color(0, 1, 0);
        float tw = Paint(t.Line, reach, (1, tint), dt, 0.45f);
        if (tw <= 0 || _paint.GetValueOrDefault(t.Line).Front < t.Line.Length - 1 || t.Pack.Size.X <= 0) return;
        // The display's window light spread on the board, half as strong while muted; a faint wash under its unit.
        var pack = t.Pack;
        _strokes.Add((1, [new Vector2(pack.Position.X + 2, pack.GetCenter().Y), new Vector2(pack.End.X - 2, pack.GetCenter().Y)],
            PackH + (14 * (0.6f + (0.4f * tw))), tint with { A = 0.55f * tw * (1 - (0.5f * t.Mute)) }));
        if (t.Unit.Size.X > 0)
            _strokes.Add((1, [new Vector2(t.Unit.Position.X, t.Unit.GetCenter().Y), new Vector2(t.Unit.End.X, t.Unit.GetCenter().Y)],
                t.Unit.Size.Y + 6, tint with { A = 0.16f * tw }));
    }

    /// <summary>Moves a trace's paint on by a frame: its front creeps after <paramref name="reach"/>, it spreads while lit, dries after.</summary>
    private (float Front, float Wet) Wet(Trace t, float reach, float dt)
    {
        var (front, wet) = _paint.GetValueOrDefault(t);
        if (reach > 0) front = reach < front ? reach : Math.Min(reach, front + (WashCreep * dt));
        wet = reach > 0 ? Math.Min(1, wet + (dt / WashSpread)) : Math.Max(0, wet - (dt / WashDry));
        if (wet <= 0) _paint.Remove(t);
        else _paint[t] = (front, wet);
        return (front, wet);
    }

    /// <summary>Paints one trace into its branch's channel, in passes ever wider and further behind its front; returns how wet it is.</summary>
    private float Paint(Trace t, float reach, (int Mask, Color Channel) ink, float dt, float scale = 1)
    {
        var (front, wet) = Wet(t, reach, dt);
        if (wet <= 0) return 0;
        float body = 0.35f + (0.65f * wet), fade = reach > 0 ? 1 : wet;
        for (int k = 0; k < WashWidths.Length; k++)
        {
            float upTo = front - (k * 14);
            if (upTo <= 0) break;
            var pts = new List<Vector2> { t.Pts[0] };
            for (int i = 1; i < t.Pts.Length && t.Along[i] < upTo; i++) pts.Add(t.Pts[i]);
            pts.Add(PointAt(t.Pts, t.Along, upTo));
            _strokes.Add((ink.Mask, [.. pts], WashWidths[k] * body * scale, ink.Channel with { A = WashAlphas[k] * fade }));
        }
        return wet;
    }

    private readonly Dictionary<int, Vector2[][]> _outlines = [];

    private void DrawMask(int mask)
    {
        var m = _washMasks[mask];
        m.DrawSetTransform(_pan, 0, new Vector2(_zoom, _zoom));
        // One outline per stroke, round at its joins and both ends: the masks add up, so pieces that overlap would leave
        // bright knots at the bends and a flat cut where a stroke starts.
        foreach (var (_, pts, width, tone) in _strokes.Where(s => s.Mask == mask))
        {
            if (pts.Length < 2 || pts[0].DistanceTo(pts[^1]) < 0.5f)
            {
                m.DrawCircle(pts[^1], pts.Length > 1 ? width / 2 : width, tone);
                continue;
            }
            var key = new HashCode();
            foreach (var p in pts) key.Add(p);
            key.Add(width);
            int hash = key.ToHashCode();
            if (!_outlines.TryGetValue(hash, out var shapes))
            {
                if (_outlines.Count > 4000) _outlines.Clear();
                shapes = [.. Geometry2D.OffsetPolyline(pts, width / 2, Geometry2D.PolyJoinType.Round, Geometry2D.PolyEndType.Round).Where(sh => sh.Length >= 3)];
                _outlines[hash] = shapes;
            }
            foreach (var shape in shapes) m.DrawColoredPolygon(shape, tone);
        }
    }

    /// <summary>The wash «По мокрому»: the masks warped by noise fixed to the board into a feathered edge; a light texture in three styles.</summary>
    private const string WashShader = """
        shader_type canvas_item;
        uniform vec2 pan;
        uniform float zoom = 1.0;
        uniform float time;
        uniform int style;
        uniform sampler2D first : filter_linear;
        uniform sampler2D second : filter_linear;
        uniform vec4 hue0 : source_color;
        uniform vec4 hue1 : source_color;
        uniform vec4 hue2 : source_color;
        uniform vec4 hue3 : source_color;
        uniform vec4 minus : source_color;
        uniform vec4 plus : source_color;
        uniform vec3 ground = vec3(0.085, 0.08, 0.075);

        // A hash with no sin: sin loses its precision on large arguments and tears the noise into stripes.
        float h(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
        float n(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(h(i), h(i + vec2(1.0, 0.0)), f.x), mix(h(i + vec2(0.0, 1.0)), h(i + vec2(1.0, 1.0)), f.x), f.y);
        }
        float fb(vec2 p) {
            float s = 0.0, a = 0.5;
            for (int i = 0; i < 5; i++) { s += a * n(p); p = p * 2.03 + 17.0; a *= 0.5; }
            return s;
        }
        // The mask in two rings of taps: its passes' steps melt into one smooth fall.
        vec3 smooth_mask(sampler2D t, vec2 uv, vec2 px) {
            vec3 s = texture(t, uv).rgb * 0.12;
            for (int i = 0; i < 8; i++) {
                float a = float(i) * 0.785 + 0.39;
                vec2 d = vec2(cos(a), sin(a));
                s += texture(t, uv + d * px * 6.0).rgb * 0.05 + texture(t, uv + d * px * 15.0).rgb * 0.06;
            }
            return s;
        }

        // An fbm turned between octaves, so no octave lines up with the axes.
        float fr(vec2 p, int oct) {
            float s = 0.0, a = 0.5, t = 0.0;
            for (int i = 0; i < 6; i++) {
                if (i >= oct) break;
                s += a * n(p); t += a;
                p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + vec2(3.1, 7.7); a *= 0.5;
            }
            return s / t;
        }

        void fragment() {
            vec2 local = UV / TEXTURE_PIXEL_SIZE;
            vec2 bp = (local - pan) / zoom;
            vec2 q = bp / 140.0;
            vec3 c = ground + (fb(q * 0.6) - 0.5) * 0.03 + (n(local / 2.0) - 0.5) * 0.015;
            // Wet into wet: the field warped twice by noise fixed to the board, a feathered edge of tongues.
            vec2 qw = bp / 110.0;
            vec2 w1v = vec2(fr(qw, 4), fr(qw + 5.2, 4));
            vec2 w2v = vec2(fr(qw * 2.0 + w1v * 2.2 + 1.7, 4), fr(qw * 2.0 + w1v * 2.2 + 9.2, 4));
            vec2 px = zoom * TEXTURE_PIXEL_SIZE;
            vec2 off = (w2v - 0.5) * 26.0 * px;
            vec3 m1 = smooth_mask(first, UV + off, px);
            vec3 m2 = smooth_mask(second, UV + off, px);
            // Neighbours' colours run into each other wide and soft; a minus's red the same way.
            vec4 w = pow(max(vec4(m1, m2.r), vec4(0.0)), vec4(0.8));
            float wr = pow(max(m2.g, 0.0), 0.8) * 1.4;
            float wp = pow(max(m2.b, 0.0), 0.8) * 1.2;
            float total = w.x + w.y + w.z + w.w + wr + wp + 0.0001;
            vec3 pig = (w.x * hue0.rgb + w.y * hue1.rgb + w.z * hue2.rgb + w.w * hue3.rgb + wr * minus.rgb + wp * plus.rgb) / total;
            float top = max(max(max(m1.r, m1.g), max(m1.b, m2.r)), max(m2.g, m2.b));
            float a = min(1.0, top + 0.3 * (m1.r + m1.g + m1.b + m2.r + m2.g + m2.b - top));
            float feather = fr(bp / 18.0 + w2v * 3.0, 4);
            float e = a * (0.55 + 0.9 * feather);
            float amount = smoothstep(0.02, 0.45, e) * (0.12 + 0.2 * smoothstep(0.2, 0.9, a)) * (0.85 + 0.3 * fr(qw * 3.0 + 2.0, 3));
            vec3 tint = pig;
            if (style < 3) {
                // Granulation: pigment settles into the paper's tooth, a fine speckle fixed to the board.
                float tooth = n(bp / 2.2) * 0.6 + n(bp / 5.5 + 7.0) * 0.4;
                amount *= 0.7 + 0.6 * tooth;
            }
            if (style == 1) {
                // Pools where the water stood longer, and the pigment it carried to the drying edge.
                amount *= 0.65 + 0.7 * fr(bp / 38.0 + 13.0, 3);
                float edge = smoothstep(0.03, 0.1, e) * (1.0 - smoothstep(0.1, 0.24, e));
                amount += edge * 0.07;
                tint = mix(pig, pig * 0.8, edge * 0.6);
            }
            if (style == 2) {
                // The paper's fibres: short strands at two angles that hold a little more pigment.
                vec2 r1 = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * bp, r2 = mat2(vec2(0.3, -0.95), vec2(0.95, 0.3)) * bp;
                float fib = pow(max(n(r1 * vec2(0.07, 0.8)), n(r2 * vec2(0.07, 0.8) + 3.0)), 5.0);
                amount *= 0.82 + 0.55 * fib;
            }
            c = mix(c, tint * 0.75 + c * 0.2, clamp(amount, 0.0, 1.0));
            COLOR = vec4(c, 1.0);
        }
        """;

    /// <summary>A processor's trace: its branch's colour while it grows or its module is awake, grey while that sleeps.</summary>
    private Color RootColour(Slot s)
    {
        var fed = Colours[s.Kind].Lerp(Spark, s.Kind == 3 ? Zap * 0.7f : 0);
        var colour = s.Mod == null ? fed.Lerp(Bg, 0.15f) : s.Awake ? fed : Asleep;
        return IsLungs(s) ? colour.Lerp(Asleep, Dark) : colour;
    }

    /// <summary>Whether a seated chip is the lungs: what One breath darkens while it sits.</summary>
    private static bool IsLungs(Slot s) => s.Mod is { Body: true, Effects: [{ Icon: Icon.Lungs }] };

    /// <summary>The colour a slot's own trace is drawn in at its ends, where it meets its pads.</summary>
    private Color TraceTone(Slot s)
    {
        if (s.Host == null) return RootColour(s);
        var fed = Colours[s.Kind].Lerp(Spark, s.Kind == 3 ? Zap * 0.7f : 0);
        return s.Fed >= 1 && !(s.Mod != null && !s.Awake) ? fed : Asleep;
    }

    /// <summary>A teardrop where a trace meets a pad: from the pad's width at <paramref name="p"/> to the trace's own,
    /// <paramref name="length"/> along <paramref name="toward"/>, so trace and pad are one piece of copper.</summary>
    private void Drop(Vector2 p, Vector2 toward, float width, float length, Color colour)
    {
        var u = toward.Normalized();
        var n = new Vector2(-u.Y, u.X);
        float w = width / 2;
        Vector2 P(float along, float off) => p + (u * along) + (n * off);
        var poly = new List<Vector2>();
        Quad(poly, P(-0.3f, PadHalf), P(length * 0.4f, w + 0.5f), P(length, w));
        Quad(poly, P(length, -w), P(length * 0.4f, -w - 0.5f), P(-0.3f, -PadHalf));
        _c.DrawColoredPolygon([.. poly], colour);
        _c.DrawPolyline([.. poly, poly[0]], colour, 0.7f, true);
    }

    private static void Quad(List<Vector2> into, Vector2 a, Vector2 k, Vector2 b)
    {
        for (int i = 0; i <= 6; i++)
        {
            float t = i / 6f;
            into.Add((a * (1 - t) * (1 - t)) + (k * 2 * (1 - t) * t) + (b * t * t));
        }
    }

    /// <summary>A square with rounded corners round <paramref name="at"/>, as a polygon.</summary>
    private static Vector2[] RoundBox(Vector2 at, float half, float r)
    {
        Vector2[] corners = [new(half - r, half - r), new(-half + r, half - r), new(-half + r, -half + r), new(half - r, -half + r)];
        var pts = new Vector2[20];
        for (int k = 0; k < 4; k++)
            for (int i = 0; i < 5; i++) pts[(k * 5) + i] = at + corners[k] + (Vector2.FromAngle((k + (i / 4f)) * Mathf.Pi / 2) * r);
        return pts;
    }

    /// <summary>A strip along a chip's side at pin <paramref name="p"/>, from <paramref name="a0"/> to <paramref name="a1"/> out, <paramref name="half"/> either way across.</summary>
    private static Rect2 Strip(Vector2 at, Vector2 side, float p, float a0, float a1, float half)
    {
        var across = new Vector2(-side.Y, side.X);
        Vector2 a = at + (side * a0) + (across * (p - half)), b = at + (side * a1) + (across * (p + half));
        var lo = new Vector2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
        return new Rect2(lo, new Vector2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)) - lo);
    }

    /// <summary>What a pad carries: the trace landing on it or leaving it, a plus's or minus's leg, else bare unfed copper.</summary>
    private Color PadTone(Slot s, Vector2 contact)
    {
        if (s.Root.Pts.Length > 1 && s.Root.Pts[^1].DistanceTo(contact) < 2) return TraceTone(s);
        foreach (var tip in s.Tips)
            if (tip.Root.Pts[0].DistanceTo(contact) < 2) return tip.Root.Drawn > 0 ? TraceTone(tip) : Unfed;
        foreach (var t in s.Twigs)
            if (t.Line.Pts[0].DistanceTo(contact) < 2 && t.Line.Drawn > 0) return TwigTone(t, s.Awake).Lerp(Bg, 0.35f);
        return Unfed;
    }

    private static Color TwigTone(Twig t, bool awake)
    {
        var tone = !awake ? Asleep : t.Effect.Good ? Bud : Red;
        return !t.Effect.Real && awake ? tone.Lerp(Bg, 0.5f) : tone;
    }

    /// <summary>The still board: its grid, traces, chips with their twigs, the processor, and the tray.</summary>
    private void DrawStill()
    {
        _c = _still;
        var c = _c;
        c.DrawSetTransform(_pan, 0, new Vector2(_zoom, _zoom));
        DrawGrid();
        var all = All().ToList();
        foreach (var s in all)
        {
            s.Root.Drawn = !s.Visible ? 0 : (float)(s.Host != null ? s.Shown : s.Mod == null ? s.Fed : 1) * s.Root.Length;
            float sprout = Sprouted(s);
            foreach (var t in s.Twigs) t.Line.Drawn = sprout * t.Line.Length;
        }
        float zap = Zap;
        foreach (var s in all.Where(s => s.Visible))
        {
            var fed = Colours[s.Kind].Lerp(Spark, s.Kind == 3 ? zap * 0.7f : 0);
            if (s.Host != null)
            {
                // A module's tip: grey as it grows in, the branch's colour flowing into it as it is fed.
                DrawTrace(s.Root, s.Root.Drawn, Asleep, TipWidth);
                if (s.Fed > 0) DrawTrace(s.Root, (float)s.Fed * s.Root.Length, s.Mod != null && !s.Awake ? Asleep : fed, TipWidth);
                if (s.Root.Drawn > 0) Drop(s.Root.Pts[0], s.Root.Pts[1] - s.Root.Pts[0], TipWidth, 9, TraceTone(s));
            }
            else DrawTrace(s.Root, s.Root.Drawn, RootColour(s), MainWidth);
            if (s.Root.Drawn >= s.Root.Length - 0.01f) Drop(s.Root.Pts[^1], s.Root.Pts[^2] - s.Root.Pts[^1], s.Host != null ? TipWidth : MainWidth, 9, TraceTone(s));
        }
        foreach (var s in all.Where(s => s.Visible || s.Mod != null)) DrawFootprint(s);
        var fx = _fx;
        foreach (var s in all.Where(s => s.Mod != null)) DrawModule(s, fx);
        foreach (var l in _live)
        {
            bool acts = Acts(l);
            foreach (var t in l.Twigs) DrawTwig(t, acts, There(l));
        }
        DrawCore(all);
        if (!_lungsOn && _keystone == null) Write(Core + new Vector2(CoreHalf + 70, -CoreHalf - 10), T("chips.suffocating"), 14, Red);
        c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        DrawStash();
    }

    /// <summary>What moves on the board, 60 times a second: signals, living chips, what the hand points at or carries.</summary>
    private void DrawMoving()
    {
        _c = _moving;
        var c = _c;
        c.DrawSetTransform(_pan, 0, new Vector2(_zoom, _zoom));
        DrawZone();
        Stir();
        var all = All().ToList();
        DrawSocket(all);
        _batching = true;
        DrawPulses(all);
        float reach = ModHalf + ModLeg;
        foreach (var s in all.Where(s => s.Mod != null))
        {
            var box = new Rect2(s.At - new Vector2(reach, reach), new Vector2(reach * 2, reach * 2));
            if (s.At.DistanceTo(World(_hover)) < reach && _pull == null && !Carrying) c.DrawRect(box.Grow(5), Text with { A = 0.5f }, false, 1);
            if (_nudge is { } nd && nd.Slot == s && _now - nd.At < 2)
            {
                float a = Math.Min(1, (2 - (_now - nd.At)) * 2);
                var at = s.At + new Vector2(0, -reach - 18);
                string say = T("chips.pullFurther");
                c.DrawRect(LabelBox(at, say, HorizontalAlignment.Center).Grow(3), Bg with { A = 0.9f * a });
                Write(at, say, 12, Text with { A = a });
            }
        }
        // A living chip floats over the board: what it does to its chip, then its tentacles laid on the chip, then its bell.
        foreach (var l in _live.Where(l => l.Grip != null)) DrawHalo(l);
        foreach (var l in _live.Where(l => l.Grip != null)) DrawRoot(l);
        foreach (var l in _live) DrawLive(l);
        Flush();
        _batching = false;
        foreach (var l in _live) DrawLiveWords(l);
        DrawSources();
        DrawPreview();
        DrawShock();
        DrawPop();
        if (!_lungsOn && _keystone == null && world() is { } w && w.Crew.HeroOf(w.Peer)?.Gasp is int g and > 0)
            Write(Core + new Vector2(CoreHalf + 70, -CoreHalf + 6), T("chips.seconds", ("n", (int)Math.Ceiling(g / (double)Sim.World.TicksPerSecond))), 14, Red);
        c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>A twig's name by the pointer.</summary>
    private void DrawTip(string text)
    {
        const int px = 13;
        var size = _font.GetStringSize(text, HorizontalAlignment.Left, -1, px);
        var box = new Rect2(_hover + new Vector2(16, -size.Y - 18), size + new Vector2(14, 8));
        if (box.End.X > _canvas.Size.X - 4) box.Position -= new Vector2(box.Size.X + 32, 0);
        _c.DrawRect(box, new Color(0.075f, 0.07f, 0.065f, 0.94f));
        _c.DrawRect(box, new Color(0.3f, 0.28f, 0.25f), false, 1);
        _c.DrawString(_font, box.Position + new Vector2(7, 4 + _font.GetAscent(px)), text, HorizontalAlignment.Left, -1, px, Text);
    }

    private bool _newsShown;

    /// <summary>Chips just found, by the right edge above the bottom bar: the chip, its name, fading out.</summary>
    private void DrawNews()
    {
        if (_window.Visible) return;
        _c = _newsLayer;
        var size = _newsLayer.Size;
        for (int i = 0; i < Math.Min(_found.Count, 5); i++)
        {
            var (mod, at) = _found[_found.Count - 1 - i];
            float age = _now - at, a = Math.Clamp(Math.Min(age * 6, (NewsFor - age) * 2), 0, 1);
            float slide = Mathf.Pow(1 - Math.Min(1, age * 5), 2) * 40;
            DrawFound(new Rect2(new Vector2(size.X - 250 + slide, size.Y - 150 - (i * 62)), new Vector2(230, 54)), mod, a, T("chips.newChip"));
        }
    }

    /// <summary>A found chip's toast: the chip, its name and <paramref name="say"/> under it, at <paramref name="a"/> of full.</summary>
    private void DrawFound(Rect2 box, Mod mod, float a, string say)
    {
        _c.DrawRect(box, new Color(0.075f, 0.07f, 0.065f, 0.9f * a));
        _c.DrawRect(new Rect2(box.Position, new Vector2(3, box.Size.Y)), Stripe(mod) with { A = a });
        DrawLooseChip(box.Position + new Vector2(32, 27), mod, 0.75f, false);
        _c.DrawString(_font, box.Position + new Vector2(64, 23), mod.Name, HorizontalAlignment.Left, 160, 14, Text with { A = a });
        _c.DrawString(_font, box.Position + new Vector2(64, 42), say, HorizontalAlignment.Left, 160, 12, Dim with { A = a });
    }

    /// <summary>The merge's chip, over the merge place for a moment, as the drop toast shows a find.</summary>
    private void DrawMerged()
    {
        if (_merged is not { } merged) return;
        float age = _now - merged.At;
        if (age > NewsFor)
        {
            _merged = null;
            return;
        }
        float a = Math.Clamp(Math.Min(age * 6, (NewsFor - age) * 2), 0, 1);
        float rise = Mathf.Pow(1 - Math.Min(1, age * 5), 2) * 30;
        DrawFound(new Rect2(new Vector2(MergeLeft, StashTop - 70 + rise), new Vector2(230, 54)), merged.Mod, a, T("chips.merge.done"));
    }

    /// <summary>The screen's own, over the board: the build's list, the tray's hover, the hand and the card.</summary>
    private void DrawScreen()
    {
        _c = _canvas;
        DrawProperties(_fx);
        if (!Carrying && _pull == null && _hover.Y < StashTop - 6)
        {
            var p = World(_hover);
            var twig = All().SelectMany(s => s.Twigs).Concat(_live.SelectMany(l => l.Twigs)).FirstOrDefault(t => t.Pack.Size.X > 0 && t.Box.HasPoint(p));
            if (twig != null) DrawTip(twig.Say);
        }
        int card = CardAt(_hover);
        if (card >= 0 && !Carrying) _c.DrawRect(CardRect(card), Text with { A = 0.35f }, false, 1.5f);
        int slot = MergeSlotAt(_hover);
        if (slot >= 0 && !Carrying && _merge[slot] != null) _c.DrawRect(MergeRect(slot), Text with { A = 0.35f }, false, 1.5f);
        if (Carrying && !_torn && OnMerge(_hover) && !MergeFull)
        {
            int to = slot >= 0 && _merge[slot] == null ? slot : Array.IndexOf(_merge, null);
            _c.DrawRect(MergeRect(to), (FitsMerge(_carried!) ? Text : Red) with { A = 0.5f }, false, 1.5f);
        }
        if (!Carrying && MergeFull && MergeButton.HasPoint(_hover)) _c.DrawRect(MergeButton, Text with { A = 0.35f }, false, 1.5f);
        DrawMerged();
        DrawCarried();
        DrawInfo();
        if (_refused is { } no && _now - no.At < RefusedFor)
        {
            float a = Math.Min(1, (RefusedFor - (_now - no.At)) * 2);
            var at = _hover + new Vector2(18, -26);
            var size = _font.GetStringSize(no.Say, HorizontalAlignment.Left, -1, 13);
            _c.DrawRect(new Rect2(at - new Vector2(6, 4), size + new Vector2(12, 8)), Bg with { A = 0.92f * a });
            _c.DrawString(_font, at + new Vector2(0, _font.GetAscent(13)), no.Say, HorizontalAlignment.Left, -1, 13, Red with { A = a });
        }
    }

    /// <summary>The board's faint grid of dots, as many as the view holds.</summary>
    private void DrawGrid()
    {
        Vector2 from = World(Vector2.Zero), to = World(new Vector2(_canvas.Size.X, StashTop));
        float step = 24;
        while ((to.X - from.X) / step * ((to.Y - from.Y) / step) > 2500) step *= 2;
        float size = 1.5f / _zoom;
        var dot = new Color(1, 1, 1, 0.05f);
        for (float x = Mathf.Floor(from.X / step) * step; x <= to.X; x += step)
            for (float y = Mathf.Floor(from.Y / step) * step; y <= to.Y; y += step)
                _c.DrawRect(new Rect2(x - (size / 2), y - (size / 2), size, size), dot);
    }

    /// <summary>A trace drawn <paramref name="upTo"/> of its length, broken by a pair of vias where it dives under another.</summary>
    private void DrawTrace(Trace t, float upTo, Color colour, float width)
    {
        if (upTo <= 0) return;
        upTo = Math.Min(upTo, t.Length);
        var hops = t.Hops.Where(h => h.Mine - Dive < upTo && h.Other.Drawn > h.Theirs).Select(h => h.Mine).Order().ToList();
        var under = colour.Lerp(Bg, 0.5f);
        float from = 0;
        foreach (var h in hops)
        {
            Span(t, from, Math.Min(upTo, h - Dive), colour, width);
            Span(t, Math.Max(from, h - Dive), Math.Min(upTo, h - Gap), under, width);
            Span(t, h + Gap, Math.Min(upTo, h + Dive), under, width);
            from = h + Dive;
        }
        Span(t, from, upTo, colour, width);
    }

    private readonly Dictionary<int, (Vector2[] Shape, Vector2[] Ring)[]> _spans = [];

    private void Span(Trace t, float from, float to, Color colour, float width)
    {
        if (to <= from + 0.1f) return;
        var pts = new List<Vector2> { PointAt(t.Pts, t.Along, from) };
        for (int i = 0; i < t.Pts.Length; i++)
            if (t.Along[i] > from && t.Along[i] < to) pts.Add(t.Pts[i]);
        pts.Add(PointAt(t.Pts, t.Along, to));
        // One outline with round joins, filled, its edge softened by a hairline of the same colour: a polyline's pieces
        // and the dots at its corners each smooth their edges differently, which showed as kinks at every bend.
        var key = new HashCode();
        foreach (var p in pts) key.Add(p);
        key.Add(width);
        int hash = key.ToHashCode();
        if (!_spans.TryGetValue(hash, out var shapes))
        {
            // Built once while the span stays the same: a frame redraws every trace, and the outline is the dear part.
            if (_spans.Count > 6000) _spans.Clear();
            shapes = [.. Geometry2D.OffsetPolyline([.. pts], width / 2, Geometry2D.PolyJoinType.Round, Geometry2D.PolyEndType.Butt)
                .Where(sh => sh.Length >= 3).Select(sh => (sh, (Vector2[])[.. sh, sh[0]]))];
            _spans[hash] = shapes;
        }
        foreach (var (shape, ring) in shapes)
        {
            _c.DrawColoredPolygon(shape, colour);
            _c.DrawPolyline(ring, colour, 0.8f / _zoom, true);
        }
    }


    /// <summary>
    /// The processor «under glass»: a ceramic package with castellated gold pads, a gold-sealed window, gold bond wires and a
    /// die of sixteen cores, each lit in the colour of the branch it is given to; a pad carrying a fed trace takes its colour.
    /// </summary>
    private void DrawCore(List<Slot> all)
    {
        var c = _c;
        const float h = CoreHalf, w = 31, d = 21;
        var box = new Rect2(Core - new Vector2(h, h), new Vector2(h * 2, h * 2));
        Corners(box.Grow(10), 10, Silk, 1.1f);
        Write(box.Position + new Vector2(-10, (h * 2) + 22), "U1", 11, Silk, HorizontalAlignment.Left);
        c.DrawRect(box, new Color(0.26f, 0.24f, 0.22f));
        foreach (var side in Four)
        {
            var across = new Vector2(-side.Y, side.X);
            var half = (side.Abs() * 4) + (across.Abs() * 2.5f);
            for (int i = 0; i < PinOrder.Length; i++)
            {
                var mid = Core + (side * (h - 1)) + (across * PinAt(i));
                c.DrawRect(new Rect2(mid - half, half * 2), Gold);
            }
        }
        // A branch's free cores light its free pins: as many chips as are lit can go in and start at once.
        for (int k = 0; k < 3; k++)
        {
            var side = Out[k];
            var across = new Vector2(-side.Y, side.X);
            var half = (side.Abs() * 4) + (across.Abs() * 2.5f);
            var used = _line[k].Where(s => s.Host == null).Select(s => (s.Root.Pts[0] - Core).Dot(across)).ToList();
            int lit = FreeCores(k);
            const float beat = 0.85f;
            foreach (int i in PinOrder)
            {
                if (lit <= 0) break;
                if (used.Any(u => Math.Abs(u - PinAt(i)) < 1)) continue;
                var mid = Core + (side * (h - 1)) + (across * PinAt(i));
                c.DrawCircle(mid + (side * 7), 11, Colours[k] with { A = 0.22f * beat });
                c.DrawCircle(mid + (side * 5), 6, Colours[k].Lightened(0.3f) with { A = 0.45f * beat });
                c.DrawRect(new Rect2(mid - half, half * 2), Colours[k].Lightened(0.45f + (0.3f * beat)));
                lit--;
            }
            // And as many empty sockets out from that side, each a dashed chip with a plus: a place a chip starts in at once.
            int free = FreeCores(k);
            for (int i = 0; i < free; i++)
            {
                var ghost = Core + (side * (h + 34)) + (across * ((i - ((free - 1) / 2f)) * 32));
                var tone = Colours[k].Lightened(0.35f) with { A = 0.55f + (0.35f * beat) };
                c.DrawRect(new Rect2(ghost - (Vector2.One * 13), Vector2.One * 26), Bg with { A = 0.7f });
                Dashed(ghost, 13, tone);
                c.DrawLine(ghost - new Vector2(5, 0), ghost + new Vector2(5, 0), tone, 2);
                c.DrawLine(ghost - new Vector2(0, 5), ghost + new Vector2(0, 5), tone, 2);
            }
        }
        foreach (var s in all.Where(s => s.Host == null && s.Root.Drawn > 0))
        {
            // The pad takes the trace's own colour, and a teardrop narrows it into the trace: no step where they meet.
            var side = Out[s.Kind];
            var across = new Vector2(-side.Y, side.X);
            var half = (side.Abs() * 4) + (across.Abs() * 2.5f);
            var colour = RootColour(s);
            var mid = s.Root.Pts[0] - (side * (PinLength + 1));
            c.DrawRect(new Rect2(mid - half, half * 2), colour);
            // Its narrow end sinks inside the trace, and a soft outline matches the trace's soft edges: no shoulder where they meet.
            var b = s.Root.Pts[0] - side;
            float reach = Math.Min(10, s.Root.Drawn + 1), thin = MainWidth * 0.35f;
            Vector2[] drop = [b + (across * 2.5f), b + (side * reach) + (across * thin), b + (side * reach) - (across * thin), b - (across * 2.5f)];
            c.DrawColoredPolygon(drop, colour);
            c.DrawPolyline([.. drop, drop[0]], colour, 0.7f, true);
        }
        c.DrawRect(box, new Color(0.16f, 0.145f, 0.13f), false, 1);
        // The window and its gold seal; bond wires from the die's pads to the rim.
        var window = new Rect2(Core - new Vector2(w, w), new Vector2(w * 2, w * 2));
        c.DrawRect(window, new Color(0.067f, 0.07f, 0.082f));
        c.DrawRect(window.Grow(1), Gold with { A = 0.9f }, false, 2.2f);
        var wire = Gold.Lightened(0.15f) with { A = 0.8f };
        foreach (var side in Four)
        {
            var across = new Vector2(-side.Y, side.X);
            for (int i = 0; i < 6; i++)
            {
                float o = (i - 2.5f) * 7;
                Vector2 p = Core + (side * (d - 1)) + (across * o * 0.8f), q = Core + (side * (w - 2.5f)) + (across * o);
                var m = ((p + q) / 2) + new Vector2(0, -3);
                var curve = new Vector2[6];
                for (int k = 0; k < curve.Length; k++)
                {
                    float t = k / 5f;
                    curve[k] = (p * (1 - t) * (1 - t)) + (m * 2 * (1 - t) * t) + (q * t * t);
                }
                c.DrawPolyline(curve, wire, 0.6f, true);
                c.DrawRect(new Rect2(q - Vector2.One, Vector2.One * 2), Gold);
            }
        }
        // The die: the cores, given ones grouped by branch in its colour, spare ones grey; each with its cache stripe.
        c.DrawRect(new Rect2(Core - new Vector2(d, d), new Vector2(d * 2, d * 2)), new Color(0.17f, 0.18f, 0.2f));
        const float cell = 8.5f, gap = 1.5f, span = (4 * cell) + (3 * gap);
        var origin = Core - new Vector2(span / 2, span / 2);
        var order = Enumerable.Range(0, 4).SelectMany(k => Enumerable.Repeat(k, _given[k])).ToList();
        for (int i = 0; i < C.Cores; i++)
        {
            var at = origin + new Vector2(i % 4 * (cell + gap), i / 4 * (cell + gap));
            c.DrawRect(new Rect2(at, new Vector2(cell, cell)), new Color(0.22f, 0.23f, 0.26f));
            c.DrawRect(new Rect2(at + new Vector2(0, cell * 0.66f), new Vector2(cell, cell * 0.34f)), new Color(0.27f, 0.29f, 0.32f));
            var top = new Rect2(at + new Vector2(0.8f, 0.8f), new Vector2(cell - 1.6f, cell * 0.58f));
            if (i < order.Count)
            {
                var colour = Colours[order[i]];
                const float beat = 0.95f;
                if (order[i] == 3) colour = colour.Lerp(Spark, Zap * 0.8f);
                // The air's first core is the lungs': dark with them under One breath.
                float dark = i == 0 && order[i] == 0 ? Dark : 0;
                colour = colour.Lerp(new Color(0.44f, 0.43f, 0.41f), dark);
                c.DrawCircle(top.GetCenter(), 7, colour with { A = 0.13f * beat * (1 - dark) });
                c.DrawRect(top, colour with { A = Mathf.Lerp(0.9f * beat, 0.7f, dark) });
            }
            else c.DrawRect(top, new Color(0.44f, 0.43f, 0.41f, 0.7f));
        }
        // The glass's sheen: a faint diagonal band across the window.
        for (float k = -26; k <= -8; k += 1.5f)
        {
            float x0 = Math.Max(-w, k - w), x1 = Math.Min(w, k + w);
            c.DrawLine(Core + new Vector2(x0, k - x0), Core + new Vector2(x1, k - x1), new Color(1, 0.98f, 0.94f, 0.025f), 1.5f);
        }
    }

    /// <summary>An empty place for a chip: a dashed square.</summary>
    private void Dashed(Vector2 at, float half, Color colour)
    {
        Vector2 a = at - (Vector2.One * half), b = at + new Vector2(half, -half), d = at + (Vector2.One * half), e = at + new Vector2(-half, half);
        foreach (var (p, q) in new[] { (a, b), (b, d), (d, e), (e, a) }) _c.DrawDashedLine(p, q, colour, 1.3f, 3f, true, true);
    }

    /// <summary>While a chip is carried, its branch's side of the board: tinted, its borders dashed.</summary>
    private void DrawZone()
    {
        if (_carried is not { } m) return;
        if (m.Link != Link.None || m.Kind > 2 || m.Keystone) return;
        var side = Out[m.Kind];
        var across = new Vector2(-side.Y, side.X);
        const float far = 4000;
        _c.DrawColoredPolygon([Core, Core + ((side + across) * far), Core + ((side - across) * far)], Colours[m.Kind] with { A = 0.06f });
        foreach (var edge in new[] { side + across, side - across })
            _c.DrawDashedLine(Core + (edge * CoreHalf), Core + (edge * far), Colours[m.Kind] with { A = 0.45f }, 1.5f, 10, true, true);
    }

    /// <summary>Signals running from the processor along every fed trace; a fresh install's runs bright and once.</summary>
    private void DrawPulses(List<Slot> all)
    {
        foreach (var s in all)
        {
            if (s.Fed < 1) continue;
            bool fresh = _now - s.SetAt < SignalRun;
            float total = s.PathAlong[^1];
            float at = fresh ? (_now - s.SetAt) / SignalRun * total : ((_now + s.Phase) * PulseSpeed) % (total + (PulseGap * PulseSpeed));
            if (at > total) continue;
            var colour = Colours[s.Kind].Lightened(0.55f);
            float a0 = IsLungs(s) ? 1 - Dark : 1;
            for (int t = 0; t < 4; t++)
                Disc(PointAt(s.Path, s.PathAlong, at - (t * 5)), (fresh ? 3.2f : 2.0f) - (t * 0.4f), colour with { A = a0 * (fresh ? 1 : 0.75f) * (1 - (t * 0.22f)) }, 10);
        }
        if (!_batching) Flush();
    }

    /// <summary>A module seated in its footprint: a small chip with legs on four sides, its mark printed on it.</summary>
    private void DrawModule(Slot s, Dictionary<Slot, Acting[]> fx)
    {
        var c = _c;
        float since = _now - s.SetAt;
        float light = s.Fed >= 1 ? Math.Clamp((since - SignalRun) / LightUp, 0, 1) : 0;
        // Under One breath the lungs go dark (keystone-socket): their chip, its glow and its twig, though the sim still feeds them.
        float dark = IsLungs(s) ? Dark : 0;
        var colour = (s.Awake ? Colours[s.Kind] : Asleep).Lerp(Asleep, dark);
        if (s.Kind == 3 && _shock is { } z && z.Slot == s) colour = colour.Lerp(Spark, Zap);
        var lit = colour.Lerp(Asleep, 1 - light);
        var acting = fx.GetValueOrDefault(s);
        for (int i = 0; i < s.Twigs.Length; i++)
            DrawTwig(s.Twigs[i], s.Awake && dark < 0.5f, Sprouted(s), acting != null && i < acting.Length ? acting[i] : null,
                s.Twigs[i].Effect.Stat == ChipStat.Air ? _socket.Strike : 0);
        var off = Pulled(s);
        var tin = (s.Awake ? Tin.Lerp(colour.Lerp(Colors.White, 0.4f), 0.3f * light) : Tin.Lerp(Asleep, 0.45f)).Lerp(Tin.Lerp(Asleep, 0.45f), dark);
        if (off != Vector2.Zero)
        {
            // Pulled up: its pads show beneath, a thread of solder stretches thin from each pad to its lead.
            float tension = Math.Min(1, off.Length() / (YankDistance * YankGive));
            foreach (var side in Four)
            {
                var across = new Vector2(-side.Y, side.X);
                foreach (var p in ModPins)
                {
                    var pad = s.At + (side * (ModHalf + ModLeg)) + (across * p);
                    c.DrawLine(pad, pad + off, tin with { A = 0.5f + (0.4f * tension) }, 2 - tension, true);
                }
            }
            c.DrawSetTransform(_pan + (off * _zoom), 0, new Vector2(_zoom, _zoom));
        }
        float reach = ModHalf + ModLeg;
        var box = new Rect2(s.At - new Vector2(reach, reach), new Vector2(reach * 2, reach * 2));
        if (s.Awake && light > 0 && dark < 1)
            c.DrawColoredPolygon(RoundBox(s.At, ModHalf + 4 + (10 * (1 - light)), 6), colour with { A = (0.1f + (0.25f * (1 - light))) * (1 - dark) });
        DrawChip(s.At, s.Mod!, colour, lit, tin, s.Awake ? light * (1 - dark) : 0);

        Write(s.At, s.Mod!.Mark, 17, s.Awake ? Text.Lerp(Dim, Math.Max(1 - light, dark)) : Dim, offset: off);
        // A module's free places: small rings by its corner, lit while the branch has a core to spare.
        bool placing = _carried is { Link: Link.None, Keystone: false } held && held.Kind == s.Kind;
        for (int i = 0; placing && i < FreeTips(s); i++)
        {
            var ring = s.At + new Vector2(reach + 9, -reach - 9) + new Vector2(0, i * 15);
            bool spare = FreeCores(s.Kind) > 0;
            var tone = spare ? Colours[s.Kind].Lightened(0.35f) with { A = 0.8f } : Asleep;
            c.DrawRect(new Rect2(ring - (Vector2.One * 6), Vector2.One * 12), Bg with { A = 0.7f });
            Dashed(ring, 6, tone);
            c.DrawLine(ring - new Vector2(2.5f, 0), ring + new Vector2(2.5f, 0), tone, 1.2f);
            c.DrawLine(ring - new Vector2(0, 2.5f), ring + new Vector2(0, 2.5f), tone, 1.2f);
        }
        if (off != Vector2.Zero) c.DrawSetTransform(_pan, 0, new Vector2(_zoom, _zoom));
    }

    /// <summary>The chip «Выводы QFP» at <paramref name="at"/>: gull-wing leads on their pads, a thin half-clear epoxy body
    /// that glows inside in its branch's colour by <paramref name="glow"/>; its mark is written by the caller.</summary>
    private void DrawChip(Vector2 at, Mod m, Color colour, Color lit, Color tin, float glow)
    {
        var c = _c;
        float reach = ModHalf + ModLeg;
        c.DrawColoredPolygon(RoundBox(at, ModHalf + 3.6f, 5.4f), new Color(0, 0, 0, 0.16f));
        _legIn.Clear();
        _legOut.Clear();
        _legShine.Clear();
        foreach (var side in Four)
            foreach (var p in ModPins)
            {
                var across = new Vector2(-side.Y, side.X);
                Vector2 Pt(float along, float off) => at + (side * along) + (across * off);
                _legIn.AddRange([Pt(ModHalf - 0.4f, p), Pt(ModHalf + 5.7f, p)]);
                _legOut.AddRange([Pt(ModHalf + 5.3f, p), Pt(reach - 0.4f, p)]);
                _legShine.AddRange([Pt(ModHalf + 6.4f, p - 0.7f), Pt(reach - 1.5f, p - 0.7f)]);
            }
        c.DrawMultiline([.. _legIn], tin.Lerp(Bg, 0.4f), 3.2f);
        c.DrawMultiline([.. _legOut], tin, 4);
        c.DrawMultiline([.. _legShine], new Color(1, 1, 1, 0.35f), 0.9f);
        var body = RoundBox(at, ModHalf + 0.1f, 2.2f);
        c.DrawColoredPolygon(body, new Color(0.11f, 0.106f, 0.114f, 0.55f));
        if (glow > 0) c.DrawColoredPolygon(body, colour with { A = 0.2f * glow });
        c.DrawPolyline([.. body, body[0]], lit.Lerp(Bg, 0.25f) with { A = 0.9f }, m.Body ? 2.4f : 1.6f, true);
        var inner = RoundBox(at, ModHalf - 2.6f, 1.4f);
        c.DrawPolyline([.. inner, inner[0]], new Color(1, 1, 1, 0.07f), 1, true);
        c.DrawCircle(at - new Vector2(ModHalf - 5.8f, ModHalf - 5.8f), 2, lit.Lerp(Bg, 0.4f));
    }

    private readonly List<Vector2> _legIn = [], _legOut = [], _legShine = [];

    /// <summary>A chip off the board, in screen space: in the tray, or in the hand at the board's scale.</summary>
    private void DrawLooseChip(Vector2 screen, Mod m, float scale, bool lifted)
    {
        var c = _c;
        if (m.Keystone)
        {
            if (lifted)
            {
                c.DrawSetTransform(screen + new Vector2(3, 5), 0, Vector2.One * scale * 1.15f);
                c.DrawColoredPolygon(Rhomb(Vector2.Zero, KeystoneSocket.Key + 1), new Color(0, 0, 0, 0.35f));
            }
            c.DrawSetTransform(screen, 0, Vector2.One * scale);
            DrawKey(0);
            c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            return;
        }
        var colour = Colours[m.Kind];
        if (lifted) c.DrawSetTransform(screen + new Vector2(3, 5), 0, Vector2.One * scale);
        if (lifted && m.Link != Link.None) c.DrawCircle(Vector2.Zero, LiveR + 4, new Color(0, 0, 0, 0.3f));
        else if (lifted) c.DrawColoredPolygon(RoundBox(Vector2.Zero, ModHalf + 8, 8), new Color(0, 0, 0, 0.35f));
        c.DrawSetTransform(screen, 0, Vector2.One * scale);
        if (m.Link != Link.None) DrawBell(Vector2.Zero, LinkColours[m.Link].Lerp(Asleep, 0.55f), 0, 1, 1, 0);
        else DrawChip(Vector2.Zero, m, colour, colour, Tin.Lerp(Asleep, 0.3f), 0.35f);
        c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        int px = Math.Max(10, (int)Math.Round(17 * scale * 1.1f));
        c.DrawString(_font, screen + new Vector2(-60, px * 0.36f), m.Mark, HorizontalAlignment.Center, 120, px, Text);
    }

    /// <summary>A twig ends in a tiny display chip: its number lit in segments, its unit in words beside, its window's light the wash.
    /// Amplified, the number counts to its new value in gold or orange; muted, the segments dim and a slash crosses the window.</summary>
    private void DrawTwig(Twig t, bool awake, float sprout, Acting? now = null, float strike = 0)
    {
        var c = _c;
        var effect = t.Effect;
        var by = awake ? now?.By ?? Link.None : Link.None;
        bool muted = by == Link.Mute;
        var tone = !awake ? Asleep : t.Tint ?? (muted ? LinkColours[Link.Mute].Darkened(0.3f) : effect.Good ? Bud : Red);
        var word = !awake ? Asleep : t.Tint ?? (by == Link.Amp ? (effect.Good ? LinkColours[Link.Amp] : AmpMinus) : muted ? LinkColours[Link.Mute] : tone);
        if (!effect.Real && awake) (tone, word) = (tone.Lerp(Bg, 0.5f), word.Lerp(Bg, 0.5f));
        string text = now?.Now?.Text ?? effect.Text;
        var (digits, number, unit) = Reading(text);
        if (t.Say.Length == 0 || t.Tint == null) t.Say = muted ? T("chips.twig.muffled", ("text", text)) : text;
        float dt = Math.Clamp(_now - t.EasedAt, 0, 0.1f);
        t.EasedAt = _now;
        if (!t.Started) (t.Tone, t.Word, t.Awake, t.Mute, t.From, t.To, t.Started) = (tone, word, awake ? 1 : 0, muted ? 1 : 0, number, number, true);
        float ease = 1 - Mathf.Exp(-dt * 3 / TwigEase);
        (t.Tone, t.Word) = (t.Tone.Lerp(tone, ease), t.Word.Lerp(word, ease));
        t.Awake = Mathf.MoveToward(t.Awake, awake ? 1 : 0, dt / TwigEase);
        t.Mute = Mathf.MoveToward(t.Mute, muted ? 1 : 0, dt / TwigEase);
        if (number != t.To) (t.From, t.To, t.Since) = (Rolled(t), number, 0);
        else t.Since += dt;

        var lineTone = t.Tone.Lerp(Bg, 0.35f);
        DrawTrace(t.Line, sprout * t.Line.Length, lineTone, LegWidth);
        if (sprout > 0.05f) Drop(t.Line.Pts[0], t.Line.Pts[1] - t.Line.Pts[0], LegWidth, 7, lineTone);
        if (sprout < 1)
        {
            (t.Pack, t.Unit) = (default, default);
            return;
        }
        var end = t.Line.Pts[^1];
        string shown = digits == null ? text : digits[0] == '×' ? digits : $"{digits[0]}{Math.Abs(Rolled(t))}";
        float w = digits == null ? (t.Inside != Icon.None ? IconW + 8 : Measure(text, TwigFont, _zoom) + 8) : PackWidth(shown.Length);
        var pack = PackAt(end, t.Out, t.Align, w, out var lead);
        c.DrawLine(end, lead, lineTone, LegWidth, true);
        // The package: dark, a rim in the twig's tone, a black window.
        c.DrawRect(new Rect2(pack.Position + new Vector2(1, 1.5f), pack.Size), new Color(0, 0, 0, 0.3f));
        c.DrawRect(pack, PackBody);
        c.DrawRect(pack.Grow(-0.5f), t.Tone.Lerp(Bg, 0.3f), false, 1);
        c.DrawRect(pack.Grow(-1.5f), PackWindow);
        bool rolling = t.From != t.To && t.Since < TwigRoll;
        float lit = (1 - (0.5f * t.Mute)) * (rolling ? (Mathf.Sin(_now * 70) > 0 ? 1 : 0.7f) : 1) * (0.25f + (0.75f * t.Awake)) * (1 - (0.45f * strike));
        t.Pack = pack;
        t.Unit = default;
        if (digits != null)
        {
            _segOn.Clear();
            _segGhost.Clear();
            for (int i = 0; i < shown.Length; i++)
                Segments(pack.Position.X + 3.5f + (i * (SegW + SegGap)), pack.Position.Y + 3, shown[i], _segOn, _segGhost);
            c.DrawMultiline([.. _segGhost], t.Word with { A = 0.07f }, SegT);
            if (_segOn.Count > 0) c.DrawMultiline([.. _segOn], t.Word with { A = lit }, SegT);
        }
        else if (t.Inside != Icon.None) DrawIcon(t.Inside, pack.GetCenter(), t.Word with { A = lit });
        else Write(pack.GetCenter(), text, TwigFont, t.Word with { A = lit }, HorizontalAlignment.Center);
        if (t.After != Icon.None || (digits != null && unit.Length > 0))
        {
            t.Unit = UnitBox(pack, t.Align, t.After, unit, _zoom);
            var unitAt = new Vector2(t.Align == HorizontalAlignment.Right ? t.Unit.End.X : t.Unit.Position.X, t.Unit.GetCenter().Y);
            var unitTone = t.Word with { A = t.Word.A * (1 - (0.45f * strike)) };
            if (t.After != Icon.None) DrawIcon(t.After, t.Unit.GetCenter(), unitTone);
            else Write(unitAt, UnitText(unit, t.Align), UnitFont, unitTone, t.Align == HorizontalAlignment.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left);
        }
        if (strike > 0)
        {
            // An air number under One breath no longer counts: a line drawn through its display and unit.
            float x0 = Math.Min(pack.Position.X, t.Unit.Size.X > 0 ? t.Unit.Position.X : pack.Position.X) - 2;
            float x1 = Math.Max(pack.End.X, t.Unit.Size.X > 0 ? t.Unit.End.X : pack.End.X) + 2, y = pack.GetCenter().Y;
            c.DrawLine(new Vector2(x0, y), new Vector2(Mathf.Lerp(x0, x1, strike), y), t.Tone.Lightened(0.2f), 1.3f, true);
        }
        if (t.Mute <= 0.01f) return;
        var from = new Vector2(pack.Position.X + 1, pack.End.Y - 1);
        c.DrawLine(from, from.Lerp(new Vector2(pack.End.X - 1, pack.Position.Y + 1), t.Mute), t.Word, 1.2f, true);
        if (t.Unit.Size.X > 0)
        {
            float y = t.Unit.GetCenter().Y;
            c.DrawLine(new Vector2(t.Unit.Position.X, y), new Vector2(t.Unit.Position.X + (t.Unit.Size.X * t.Mute), y), t.Word, 1.2f, true);
        }
    }

    private const float IconW = 14;

    /// <summary>An icon about 12 px across round <paramref name="p"/>, in lines.</summary>
    private void DrawIcon(Icon k, Vector2 p, Color col)
    {
        var c = _c;
        const float w = 1.4f;
        void L(params Vector2[] pts) => c.DrawPolyline([.. pts.Select(q => p + q)], col, w, true);
        void Ring(Vector2 at, float r) => c.DrawArc(p + at, r, 0, Mathf.Tau, 20, col, w, true);
        void Dashes(float r)
        {
            for (int i = 0; i < 8; i++) c.DrawArc(p, r, i * Mathf.Tau / 8, (i + 0.55f) * Mathf.Tau / 8, 4, col, w, true);
        }
        switch (k)
        {
            case Icon.Air:
                Ring(Vector2.Zero, 5);
                c.DrawArc(p, 2.8f, Mathf.Pi * 1.05f, Mathf.Pi * 1.5f, 6, col, 1.1f, true);
                break;
            case Icon.AirVac:
                Dashes(5.5f);
                c.DrawCircle(p, 1.6f, col);
                break;
            case Icon.LowAir:
                Ring(Vector2.Zero, 5);
                c.DrawColoredPolygon([.. Enumerable.Range(0, 9).Select(i => p + (Vector2.FromAngle(0.45f + ((Mathf.Pi - 0.9f) * i / 8)) * 5))], col);
                break;
            case Icon.Run:
                L(new(-5, -4), new(-1, 0), new(-5, 4));
                L(new(0, -4), new(4, 0), new(0, 4));
                break;
            case Icon.Charge or Icon.Bolt:
                L(new(2, -6), new(-3, 1), new(1, 1), new(-2, 6));
                break;
            case Icon.Food:
                c.DrawArc(p + new Vector2(0, 0), 5.2f, 0, Mathf.Pi, 10, col, w, true);
                L(new(-6, 0), new(6, 0));
                L(new(-2, -2.5f), new(-1, -4.5f), new(-2, -6.5f));
                L(new(2, -2.5f), new(3, -4.5f), new(2, -6.5f));
                break;
            case Icon.Lungs:
                L(new(0, -6), new(0, -1));
                L(new(-1, -1), new(-3, 0), new(-5, 3), new(-5, 5), new(-3, 6), new(-1, 4), new(-1, -1));
                L(new(1, -1), new(3, 0), new(5, 3), new(5, 5), new(3, 6), new(1, 4), new(1, -1));
                break;
            case Icon.Gadget:
                Ring(Vector2.Zero, 3);
                for (int i = 0; i < 6; i++)
                {
                    var d = Vector2.FromAngle(i * Mathf.Tau / 6);
                    c.DrawLine(p + (d * 3.6f), p + (d * 5.8f), col, 2, true);
                }
                break;
            case Icon.Battery:
                c.DrawRect(new Rect2(p + new Vector2(-6, -3.5f), new Vector2(10, 7)), col, false, w);
                c.DrawRect(new Rect2(p + new Vector2(4, -1.5f), new Vector2(2, 3)), col);
                c.DrawRect(new Rect2(p + new Vector2(-4.5f, -2), new Vector2(5, 4)), col);
                break;
            case Icon.Eye:
                c.DrawArc(p + new Vector2(0, 5), 7.8f, -Mathf.Pi * 0.82f, -Mathf.Pi * 0.18f, 10, col, w, true);
                c.DrawArc(p + new Vector2(0, -5), 7.8f, Mathf.Pi * 0.18f, Mathf.Pi * 0.82f, 10, col, w, true);
                c.DrawCircle(p, 1.9f, col);
                break;
            case Icon.Beacon:
                c.DrawCircle(p, 1.6f, col);
                foreach (float r in (float[])[3.8f, 6.2f])
                {
                    c.DrawArc(p, r, -0.7f, 0.7f, 6, col, w, true);
                    c.DrawArc(p, r, Mathf.Pi - 0.7f, Mathf.Pi + 0.7f, 6, col, w, true);
                }
                break;
            case Icon.Always:
                Ring(new Vector2(-3, 0), 2.9f);
                Ring(new Vector2(3, 0), 2.9f);
                break;
            case Icon.Vacuum:
                Dashes(5.5f);
                break;
            case Icon.Planet:
                Ring(Vector2.Zero, 4);
                L(new(-7, 2.5f), new(-3.6f, 1.4f));
                L(new(3.6f, -1.4f), new(7, -2.5f));
                break;
            case Icon.Mute:
                L(new(-5, 0), new(5, 0));
                L(new(-3.5f, 5), new(3.5f, -5));
                break;
        }
    }

    /// <summary>The number a twig's display shows now, counting from its last value to its new one.</summary>
    private static int Rolled(Twig t)
    {
        float k = Math.Clamp(t.Since / TwigRoll, 0, 1);
        return (int)Math.Round(Mathf.Lerp(t.From, t.To, k * k * (3 - (2 * k))));
    }

    /// <summary>Which of a digit's seven segments light, a to g clockwise from the top, g the middle; a plus adds a vertical bar.</summary>
    private static readonly Dictionary<char, string> Lit = new()
    {
        ['0'] = "abcdef",
        ['1'] = "bc",
        ['2'] = "abged",
        ['3'] = "abgcd",
        ['4'] = "fgbc",
        ['5'] = "afgcd",
        ['6'] = "afgedc",
        ['7'] = "abc",
        ['8'] = "abcdefg",
        ['9'] = "abcdfg",
        ['−'] = "g",
        ['+'] = "g|",
    };

    private readonly List<Vector2> _segOn = [], _segGhost = [];

    /// <summary>One character's segments as line ends, its lit ones and all seven as a ghost behind; drawn by the caller in two calls.</summary>
    private static void Segments(float x, float y, char ch, List<Vector2> on, List<Vector2> ghost)
    {
        if (ch == '×')
        {
            on.AddRange([new(x + 1.5f, y + 3.5f), new(x + SegW - 1.5f, y + SegH - 3.5f), new(x + SegW - 1.5f, y + 3.5f), new(x + 1.5f, y + SegH - 3.5f)]);
            return;
        }
        if (ch == '.')
        {
            on.AddRange([new(x + (SegW / 2) - 1, y + SegH - 1), new(x + (SegW / 2) + 1, y + SegH - 1)]);
            return;
        }
        foreach (char k in "abcdefg") Line(k, ghost);
        foreach (char k in Lit.GetValueOrDefault(ch, "")) Line(k, on);
        void Line(char k, List<Vector2> into)
        {
            // A segment's rect as a line through its middle, as thick as the rect is narrow.
            var r = Seg(k);
            if (r.Size.X >= r.Size.Y) into.AddRange([new Vector2(r.Position.X, r.GetCenter().Y), new Vector2(r.End.X, r.GetCenter().Y)]);
            else into.AddRange([new Vector2(r.GetCenter().X, r.Position.Y), new Vector2(r.GetCenter().X, r.End.Y)]);
        }
        Rect2 Seg(char k) => SegRect(x, y, k);
    }

    private static Rect2 SegRect(float x, float y, char k)
    {
        const float h2 = SegH / 2;
        Rect2 Seg(char k) => k switch
        {
            'a' => new(x + 1, y, SegW - 2, SegT),
            'g' => new(x + 1, y + h2 - (SegT / 2), SegW - 2, SegT),
            'd' => new(x + 1, y + SegH - SegT, SegW - 2, SegT),
            'f' => new(x, y + 1, SegT, h2 - 1.5f),
            'b' => new(x + SegW - SegT, y + 1, SegT, h2 - 1.5f),
            'e' => new(x, y + h2 + 0.5f, SegT, h2 - 1.5f),
            'c' => new(x + SegW - SegT, y + h2 + 0.5f, SegT, h2 - 1.5f),
            _ => new(x + (SegW / 2) - (SegT / 2), y + h2 - 3, SegT, 6),
        };
        return Seg(k);
    }

    /// <summary>A soft light: discs ever smaller, so it is brightest in the middle.</summary>
    private void Glow(Vector2 at, float r, Color colour, float a)
    {
        if (a <= 0.005f) return;
        for (int i = 0; i < 3; i++) Disc(at, r * (1 - (i * 0.3f)), colour with { A = a * 0.3f }, 20);
        if (!_batching) Flush();
    }

    /// <summary>
    /// Triangles gathered and drawn in one call: every Draw call from C# costs a few microseconds, and the living chips and
    /// signals made hundreds a frame. Drawn in the order added; a function using them flushes at its end unless the caller batches.
    /// </summary>
    private readonly List<Vector2> _triP = [];
    private readonly List<Color> _triC = [];
    private bool _batching;

    private void Tri(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
    {
        _triP.Add(a);
        _triP.Add(b);
        _triP.Add(c);
        _triC.Add(ca);
        _triC.Add(cb);
        _triC.Add(cc);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ab, Color cd)
    {
        Tri(a, b, c, ab, ab, cd);
        Tri(a, c, d, ab, cd, cd);
    }

    private void Disc(Vector2 at, float r, Color colour, int seg = 12)
    {
        if (colour.A <= 0.003f || r <= 0) return;
        var prev = at + new Vector2(r, 0);
        for (int i = 1; i <= seg; i++)
        {
            var next = at + (Vector2.FromAngle(Mathf.Tau * i / seg) * r);
            Tri(at, prev, next, colour, colour, colour);
            prev = next;
        }
    }

    /// <summary>A line through <paramref name="pts"/> as one strip with a soft edge, joined at its bends.</summary>
    private void Ribbon(ReadOnlySpan<Vector2> pts, Color colour, float width, bool closed = false, bool soft = false)
    {
        int n = pts.Length;
        if (n < 2 || colour.A <= 0.003f) return;
        // A thin or soft line fades from its middle: half the triangles of a solid core with soft edges.
        bool fade = soft || width <= 1.6f;
        if (fade && !soft) colour.A = Math.Min(1, colour.A * 1.25f);
        float h = fade ? 0 : width / 2, f = soft ? width / 2 : (width / 2) + 0.8f;
        var clear = colour with { A = 0 };
        var n0 = RibbonNormal(pts, 0, closed);
        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            int j = (i + 1) % n;
            var n1 = RibbonNormal(pts, j, closed);
            Vector2 a = pts[i], b = pts[j];
            if (!fade) Quad(a - (n0 * h), a + (n0 * h), b + (n1 * h), b - (n1 * h), colour, colour);
            Tri(a + (n0 * h), a + (n0 * f), b + (n1 * f), colour, clear, clear);
            Tri(a + (n0 * h), b + (n1 * f), b + (n1 * h), colour, clear, colour);
            Tri(a - (n0 * h), a - (n0 * f), b - (n1 * f), colour, clear, clear);
            Tri(a - (n0 * h), b - (n1 * f), b - (n1 * h), colour, clear, colour);
            n0 = n1;
        }
    }

    private static Vector2 RibbonNormal(ReadOnlySpan<Vector2> pts, int i, bool closed)
    {
        int n = pts.Length;
        Vector2 d = closed ? pts[(i + 1) % n] - pts[(i + n - 1) % n] : i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i - 1];
        return new Vector2(-d.Y, d.X).Normalized();
    }

    /// <summary>An arc as a ribbon, from <paramref name="from"/> to <paramref name="to"/> radians.</summary>
    private void ArcRibbon(Vector2 at, float r, float from, float to, int seg, Color colour, float width)
    {
        Span<Vector2> pts = stackalloc Vector2[seg + 1];
        for (int i = 0; i <= seg; i++) pts[i] = at + (Vector2.FromAngle(from + ((to - from) * i / seg)) * r);
        Ribbon(pts, colour, width);
    }

    private void Flush()
    {
        if (_triP.Count == 0) return;
        RenderingServer.CanvasItemAddTriangleArray(_c.GetCanvasItem(), [], [.. _triP], [.. _triC]);
        _triP.Clear();
        _triC.Clear();
    }

    /// <summary>A footprint's pads round a square, the first <paramref name="count"/> of twelve, clockwise from the top.</summary>
    private void Pads(Slot s, int count)
    {
        int drawn = 0;
        foreach (var side in Four)
        {
            var across = new Vector2(-side.Y, side.X);
            foreach (var p in ModPins)
            {
                if (drawn++ >= count) return;
                var contact = s.At + (side * (ModHalf + ModLeg)) + (across * p);
                _c.DrawRect(Strip(s.At, side, p, ModHalf + 2.8f, ModHalf + ModLeg + 1.8f, PadHalf), PadTone(s, contact));
            }
        }
    }

    /// <summary>An empty tip: a footprint whose pads appear one by one round a square; grey until it is fed.</summary>
    private void DrawFootprint(Slot s)
    {
        var c = _c;
        float form = s.Mod != null ? 1 : (float)Math.Clamp(((s.Host != null ? s.Shown : s.Fed) - 0.7) / 0.3, 0, 1);
        if (form <= 0) return;
        Pads(s, (int)Math.Ceiling(12 * form));
        float reach = ModHalf + ModLeg;
        var box = new Rect2(s.At - new Vector2(reach, reach), new Vector2(reach * 2, reach * 2));
        Corners(box.Grow(7), 9 * form, Silk with { A = 0.5f * form }, 1);
        c.DrawCircle(s.At - new Vector2(reach - 2, reach - 2), 2.2f, Silk with { A = form });
    }

    /// <summary>A hand on a warden's chip: lightning from the chip to the pointer, the wardens' traces flash, the word by the chip.</summary>
    private void DrawShock()
    {
        if (_shock is not { } z) return;
        float q = (_now - z.At) / ShockTime;
        if (q >= 1) return;
        var c = _c;
        float fade = 1 - q;
        var tone = Spark with { A = fade };
        var glow = Colours[3].Lerp(Spark, 0.4f) with { A = 0.55f * fade };
        // The whole board blinks first, so the hand feels it before the eye finds the chip.
        if (q < 0.25f)
        {
            c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            c.DrawRect(new Rect2(Vector2.Zero, _canvas.Size), Colours[3].Lerp(Spark, 0.6f) with { A = 0.45f * (1 - (q / 0.25f)) });
            c.DrawSetTransform(_pan, 0, new Vector2(_zoom, _zoom));
        }
        // Bolts leap from the chip to where the hand was, and the current runs down the chip's trace from the processor.
        for (int bolt = 0; bolt < 4; bolt++)
            Bolt([z.Slot.At, z.To + new Vector2((float)(_sparks.NextDouble() - 0.5) * 40, (float)(_sparks.NextDouble() - 0.5) * 40)], 22, glow, tone);
        if (q < 0.6f) Bolt(z.Slot.Path, 5, glow, tone);
        c.DrawArc(z.Slot.At, ModHalf + 6 + (24 * q), 0, Mathf.Tau, 32, tone, 2, true);
        c.DrawArc(z.Slot.At, ModHalf + 6 + (44 * q), 0, Mathf.Tau, 32, glow, 1.4f, true);
        Write(z.Slot.At + new Vector2(0, -ModHalf - 22 - (14 * q)), T("chips.shock"), 17, Spark with { A = 1 - (q * q) });

        void Bolt(IReadOnlyList<Vector2> along, float jag, Color under, Color over)
        {
            var pts = new List<Vector2>();
            for (int k = 1; k < along.Count; k++)
            {
                var a = along[k - 1];
                var b = along[k];
                var n = (b - a).Normalized().Orthogonal();
                int steps = Math.Max(2, (int)(a.DistanceTo(b) / 9));
                for (int i = k == 1 ? 0 : 1; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float edge = along.Count == 2 ? Mathf.Sin(t * Mathf.Pi) : 1;
                    pts.Add(a.Lerp(b, t) + (n * (float)((_sparks.NextDouble() - 0.5) * jag * edge)));
                }
            }
            c.DrawPolyline([.. pts], under, 7, true);
            c.DrawPolyline([.. pts], over, 2.2f, true);
        }
    }

    /// <summary>A module torn out: a ring and sparks where it stood.</summary>
    private void DrawPop()
    {
        if (_pop is not { } p) return;
        float q = (_now - p.When) / PopTime;
        if (q >= 1) return;
        var tone = p.Colour.Lightened(0.4f) with { A = 1 - q };
        _c.DrawArc(p.At, 10 + (30 * q), 0, Mathf.Tau, 32, tone, 1.5f, true);
        for (int i = 0; i < 6; i++)
        {
            var dir = Vector2.FromAngle(i * Mathf.Tau / 6);
            _c.DrawLine(p.At + (dir * (8 + (26 * q))), p.At + (dir * (14 + (30 * q))), tone, 1.4f, true);
        }
    }

    /// <summary>A chip's stripe on its card and toast: its branch's colour, a keystone's own light.</summary>
    private static Color Stripe(Mod m) => m.Keystone ? KeyLight : Colours[m.Kind];

    private static Vector2[] Rhomb(Vector2 at, float d) => [at + new Vector2(0, -d), at + new Vector2(d, 0), at + new Vector2(0, d), at + new Vector2(-d, 0)];

    private void DashedRhomb(Vector2 at, float d, Color colour)
    {
        var r = Rhomb(at, d);
        for (int i = 0; i < 4; i++) _c.DrawDashedLine(r[i], r[(i + 1) % 4], colour, 1.3f, 3f, true, true);
    }

    /// <summary>A soft round light: <paramref name="colour"/> at <paramref name="a"/> in its middle, fading out to its rim.</summary>
    private void Halo(Vector2 at, float r, Color colour, float a)
    {
        if (a <= 0.005f) return;
        const int seg = 20;
        var pts = new Vector2[seg * 3];
        var cols = new Color[seg * 3];
        Color mid = colour with { A = a }, rim = colour with { A = 0 };
        for (int i = 0; i < seg; i++)
        {
            (pts[i * 3], pts[(i * 3) + 1], pts[(i * 3) + 2]) = (at, at + (Vector2.FromAngle(Mathf.Tau * i / seg) * r), at + (Vector2.FromAngle(Mathf.Tau * (i + 1) / seg) * r));
            (cols[i * 3], cols[(i * 3) + 1], cols[(i * 3) + 2]) = (mid, rim, rim);
        }
        RenderingServer.CanvasItemAddTriangleArray(_c.GetCanvasItem(), [], pts, cols);
    }

    /// <summary>
    /// The keystone socket on the package's free corner (keystone-socket, «Тень на лёгких»): a dotted diamond with gold pads, glowing blue
    /// while a keystone waits in storage, a second dashed diamond round it while one is in the hand and it is empty. One seated sinks
    /// in, and its light runs under the glass to the lungs' pin and pulses along it. Drawn with what moves: it breathes.
    /// </summary>
    private void DrawSocket(List<Slot> all)
    {
        var c = _c;
        const float d = KeystoneSocket.Diamond;
        float breath = KeystoneSocket.Breath(_now), seat = _socket.Seat;
        var key = ShownKey;
        bool target = _carried is { Keystone: true } && key == null;
        float glow = _socket.Glow * (target ? 1 : 0.55f) * breath;
        var at = SocketAt;
        Corners(new Rect2(at - new Vector2(30, 30), new Vector2(60, 60)), 6, Silk with { A = 0.55f }, 1);
        c.DrawColoredPolygon(Rhomb(at, d - 2), Color.Color8(12, 12, 14));
        DashedRhomb(at, d, Silk with { A = 0.8f });
        foreach (var side in Four) c.DrawRect(new Rect2(at + (side * (d - 6)) - new Vector2(1.2f, 1.2f), new Vector2(2.4f, 2.4f)), Gold.Lerp(Bg, 0.4f));
        if (glow > 0)
        {
            var r = Rhomb(at, d);
            c.DrawPolyline([.. r, r[0]], KeyLight with { A = 0.55f * glow }, 1.3f, true);
            Halo(at, 30, KeyLight, 0.1f * glow);
        }
        if (target) DashedRhomb(at, d + 5, KeyLight with { A = 0.45f * breath });
        if (key == null) return;
        if (KeystoneSocket.Run(seat) is var run and > 0) DrawRun(all, run);
        c.DrawSetTransform(_pan + ((at + KeyPulled()) * _zoom), 0, Vector2.One * (_zoom * KeystoneSocket.Sink(seat)));
        DrawKey(KeystoneSocket.Lit(seat));
        c.DrawSetTransform(_pan, 0, new Vector2(_zoom, _zoom));
    }

    /// <summary>The seated keystone's light under the glass, <paramref name="run"/> of the way to the lungs' pin: its head glowing as it
    /// runs, then a light pulsing along it.</summary>
    private void DrawRun(List<Slot> all, float run)
    {
        float pinY = all.FirstOrDefault(IsLungs)?.Path[0].Y ?? 0;
        var pts = KeystoneSocket.Path(pinY).Select(p => Core + new Vector2(p.X, p.Y)).ToArray();
        var along = Lengths(pts);
        float upTo = run * along[^1];
        var shown = new List<Vector2> { pts[0] };
        for (int i = 1; i < pts.Length && along[i] < upTo; i++) shown.Add(pts[i]);
        shown.Add(PointAt(pts, along, upTo));
        _c.DrawPolyline([.. shown], KeyLight with { A = 0.22f }, 3.2f, true);
        _c.DrawPolyline([.. shown], KeyLight with { A = 0.7f }, 1.1f, true);
        var head = KeyLight.Lightened(0.4f);
        if (run < 1) Halo(shown[^1], 8, head, 0.8f);
        else if ((_now * KeystoneSocket.RunSpeed) % (along[^1] + KeystoneSocket.RunGap) is var pulse && pulse < along[^1]) Halo(PointAt(pts, along, pulse), 5, head, 0.6f);
    }

    /// <summary>
    /// The keystone One breath at the current transform's origin (keystone-socket, «Тень на лёгких»): a diamond of black glass with a faint
    /// sheen and one exhale stroke, a ring and a breath, lit blue by <paramref name="lit"/>; no tier marks.
    /// </summary>
    private void DrawKey(float lit)
    {
        var c = _c;
        const float k = KeystoneSocket.Key;
        var body = Rhomb(Vector2.Zero, k);
        // The glass darkens from its upper left to its lower right.
        Color light = Color.Color8(30, 34, 44), deep = Color.Color8(6, 8, 12);
        Color near = light.Lerp(deep, 0.25f), far = light.Lerp(deep, 0.75f);
        c.DrawPolygon(body, [near, far, far, near]);
        c.DrawPolyline([.. body, body[0]], Color.Color8(150, 170, 190, 128), 1, true);
        var inner = Rhomb(Vector2.Zero, 15);
        c.DrawPolyline([.. inner, inner[0]], new Color(1, 1, 1, 0.06f), 0.8f, true);
        c.DrawColoredPolygon([new(-k, 0), new(0, -k), new(4, -17), new(-17, 4)], new Color(1, 1, 1, 0.035f));
        Halo(Vector2.Zero, 16, KeyLight, 0.3f * lit);
        var mark = Color.Color8(80, 90, 104).Lerp(KeyLight, lit) with { A = 0.6f + (0.4f * lit) };
        c.DrawArc(new Vector2(-8, 0), 2.3f, 0, Mathf.Tau, 16, mark, 1.2f, true);
        c.DrawColoredPolygon([new(-5.4f, -0.8f), new(9.5f, 0), new(-5.4f, 0.8f)], mark);
    }

    /// <summary>The chip in the hand, riding the pointer.</summary>
    private void DrawCarried()
    {
        if (_carried is not { } m) return;
        bool board = _hover.Y < StashTop - 6;
        DrawLooseChip(_hover, m, board ? _zoom * 1.08f : 1.05f, true);
    }

    /// <summary>A card by the pointer with all a chip says: its branch, whether it works, what it grows, its pluses and minuses.</summary>
    private void DrawInfo()
    {
        if (Carrying || _pull != null || _keyPull) return;
        Mod? m = null;
        Slot? on = null;
        Live? live = null;
        Rect2? over = null;
        int card = CardAt(_hover);
        if (card >= 0) (m, over) = (_stash[card], CardRect(card));
        else if (MergeSlotAt(_hover) is >= 0 and var slot) (m, over) = (_merge[slot], MergeRect(slot));
        else if (_hover.Y < StashTop - 6 && ShownKey is { } key && OnSocket(World(_hover))) m = key;
        else if (_hover.Y < StashTop - 6 && LiveAt(World(_hover)) is { } lv) (m, live) = (lv.Mod, lv);
        else if (_hover.Y < StashTop - 6 && ChipAt(World(_hover)) is { } s) (m, on) = (s.Mod, s);
        if (m == null) return;
        if (m.Keystone)
        {
            // What it guarantees and what it costs, nothing else (keystone-socket).
            DrawCard([(m.Name, 16, Text), (T("chips.card.keystone"), 12, KeyLight), (m.Effects[0].Text, 13, Bud), (m.Effects[1].Text, 13, Red),
                (over == null ? T("chips.card.pullOut") : T("chips.card.toSocket"), 11, Dim)], over, m);
            return;
        }
        string kind = m.Link != Link.None ? T("chips.card.living")
            : BranchName(m.Kind) + (m.Body ? T("chips.card.body") : "") + (m.Overseers ? T("chips.card.overseer") : "");
        var lines = new List<(string Text, int Size, Color Colour)> { (m.Name, 16, Text), (kind, 12, Colours[m.Kind].Lightened(0.2f)) };
        if (m.Link != Link.None)
        {
            var tone = LinkColours[m.Link];
            lines.Add((m.Link == Link.Amp ? T("chips.card.amplifies", ("by", m.By.ToString("0.##", CultureInfo.InvariantCulture))) : T("chips.card.muffles"), 13, tone));
            lines.Add((T("chips.card.when", ("when", WhenSays(m.When))), 13, Text));
            lines.Add((T("chips.card.hunger", ("n", m.Hunger)), 13, Red));
            if (live != null)
                lines.Add(_situation.Hungry ? (T("chips.card.hungry"), 12, Dim)
                    : live.Grip == null ? (T("chips.card.noneNear"), 12, Dim)
                    : Acts(live) ? (T("chips.card.worksOn", ("name", live.Grip.Mod!.Name)), 12, tone)
                    : (T("chips.card.waits", ("when", WhenSays(m.When)), ("name", live.Grip.Mod!.Name)), 12, Dim));
            else lines.Add((T("chips.card.rootReaches"), 12, Dim));
            lines.Add((live != null ? T("chips.card.pullOut") : T("chips.card.placeLiving"), 11, Dim));
            DrawCard(lines, over, m);
            return;
        }
        if (on != null) lines.Add(on.Awake ? (T("chips.card.works"), 12, Bud) : (T("chips.card.noCore"), 12, Dim));
        if (on != null)
            foreach (var l in Holders(on))
                lines.Add((T("chips.card.gripped", ("name", l.Mod.Name)), 12, LinkColours[l.Mod.Link]));
        if (m.Tips > 0)
            lines.Add((on != null && on.Kind < 3 ? T("chips.card.placesFree", ("n", m.Tips), ("free", FreeTips(on))) : T("chips.card.places", ("n", m.Tips)), 12, Text));
        var shown = on != null && _fx.TryGetValue(on, out var now) ? now : [.. m.Effects.Select(e => new Acting(e, e, Link.None))];
        foreach (var v in shown)
        {
            var e = v.Now ?? v.Base;
            string tail = v.By == Link.Mute ? T("chips.card.muffled") : v.By == Link.Amp ? T("chips.card.was", ("was", v.Base.Text)) : e.Real ? "" : T("chips.card.wordsOnly");
            var tone = v.By == Link.Mute ? LinkColours[Link.Mute] : (e.Good ? Bud : Red) with { A = e.Real ? 1 : 0.55f };
            lines.Add((("+-−".Contains(e.Text[0]) ? "" : e.Good ? "+ " : "− ") + e.Text + tail, 13, tone));
        }
        string hint = on == null ? T("chips.card.dragOn") : m.Overseers ? T("chips.card.shocks") : T("chips.card.pullOut");
        lines.Add((hint, 11, Dim));
        DrawCard(lines, over, m);
    }

    private void DrawCard(List<(string Text, int Size, Color Colour)> lines, Rect2? over, Mod m)
    {
        const float w = 270, pad = 10;
        float h = pad * 2;
        foreach (var l in lines) h += l.Size + 6;
        var at = _hover + new Vector2(18, 18);
        if (over is { } r) at = new Vector2(r.Position.X, StashTop - 10 - h);
        at = new Vector2(Math.Clamp(at.X, 6, _canvas.Size.X - w - 6), Math.Clamp(at.Y, 6, _canvas.Size.Y - h - 6));
        var box = new Rect2(at, new Vector2(w, h));
        _c.DrawRect(box, new Color(0.075f, 0.07f, 0.065f, 0.96f));
        _c.DrawRect(new Rect2(at, new Vector2(3, h)), Stripe(m));
        _c.DrawRect(box, new Color(0.3f, 0.28f, 0.25f), false, 1);
        float y = at.Y + pad;
        foreach (var l in lines)
        {
            y += l.Size + 2;
            _c.DrawString(_font, new Vector2(at.X + pad + 4, y), l.Text, HorizontalAlignment.Left, w - (pad * 2) - 4, l.Size, l.Colour);
            y += 4;
        }
    }

    /// <summary>A root from <paramref name="a"/> to <paramref name="b"/>: one soft bend to a side chosen by <paramref name="seed"/>, a
    /// slight wave along it, leaving the living chip at its rim and entering the chip at its body's edge.</summary>
    private static Vector2[] RootCurve(Vector2 a, Vector2 b, float seed) => RootCurve(a, b, seed, LiveR + 1, ModHalf + 3, 0.22f, 3, seed);

    /// <summary>A root or tentacle: starting <paramref name="ca"/> and ending <paramref name="cb"/> in from its ends toward the bend,
    /// bent by <paramref name="bend"/> of its length, waving <paramref name="wave"/> px at phase <paramref name="wph"/>.</summary>
    private static Vector2[] RootCurve(Vector2 a, Vector2 b, float seed, float ca, float cb, float bend, float wave, float wph, int count = 25)
    {
        var d = b - a;
        var n = new Vector2(-d.Y, d.X).Normalized();
        var k = ((a + b) / 2) + (n * d.Length() * bend * (Mathf.Sin(seed * 12.9898f) > 0 ? 1 : -1));
        a += (k - a).Normalized() * ca;
        b += (k - b).Normalized() * cb;
        var pts = new Vector2[count];
        for (int i = 0; i < pts.Length; i++)
        {
            float t = i / (count - 1f);
            var p = (a * (1 - t) * (1 - t)) + (k * 2 * (1 - t) * t) + (b * t * t);
            pts[i] = p + (n * Mathf.Sin((t * Mathf.Pi * 3) + wph) * wave * Mathf.Sin(t * Mathf.Pi));
        }
        return pts;
    }

    private static Vector2 Along(Vector2[] pts, float t)
    {
        float x = Math.Clamp(t, 0, 1) * (pts.Length - 1);
        int i = Math.Min((int)x, pts.Length - 2);
        return pts[i].Lerp(pts[i + 1], x - i);
    }

    /// <summary>Eases every living chip toward what it does now: acting and eating, the hero fed, its tentacles drifting faster
    /// while it acts and still while the hero is hungry.</summary>
    private void Stir()
    {
        foreach (var l in _live)
        {
            float dt = Math.Clamp(_now - l.EasedAt, 0, 0.1f), e = 1 - Mathf.Exp(-dt * 9);
            l.EasedAt = _now;
            l.Act += ((Acts(l) ? 1 : 0) - l.Act) * e;
            l.Sated += ((_situation.Hungry ? 0 : 1) - l.Sated) * e;
            l.Drift += dt * Mathf.Lerp(0.5f, 2.4f, l.Act) * l.Sated;
        }
    }

    /// <summary>How far a living chip has appeared since it was laid down, 0 to 1.</summary>
    private float There(Live l)
    {
        float k = Math.Clamp((_now - l.SetAt) / 0.35f, 0, 1);
        return k * k * (3 - (2 * k));
    }

    /// <summary>A living chip's bell, bobbing a little over the board.</summary>
    private Vector2 BellAt(Live l) => l.At + new Vector2(0, Mathf.Sin((_now * 1.1f) + l.Phase) * 1.4f) + LivePulled(l);

    /// <summary>How far a pulled living chip's bell has given toward the hand, trembling as its tentacles near tearing; a spring after.</summary>
    private Vector2 LivePulled(Live l)
    {
        if (l == _livePull)
        {
            var d = _pullTo - l.At;
            float tension = Math.Min(1, d.Length() / LiveYank);
            var shake = new Vector2(Mathf.Sin(_now * 49), Mathf.Cos(_now * 43)) * 1.2f * tension * tension;
            return (d.LimitLength(LiveYank) * 0.55f) + shake;
        }
        if (_liveSnap is { } snap && snap.L == l && _now - snap.At < 0.45f)
        {
            float t = _now - snap.At;
            return snap.From * Mathf.Exp(-t * 10) * Mathf.Cos(t * 30);
        }
        return Vector2.Zero;
    }

    /// <summary>The bell's beat: only while it acts and the hero is fed.</summary>
    private float Beat(Live l) => l.Act * l.Sated * Mathf.Pow(Math.Max(0, Mathf.Sin(_now * 3.2f)), 2);

    /// <summary>Its rim: its link's colour while it acts, faded toward grey while it waits, grey while the hero is hungry.</summary>
    private static Color Rim(Live l)
    {
        var link = LinkColours[l.Mod.Link];
        return Asleep.Lerp(link.Lerp(Asleep, 0.55f).Lerp(link, l.Act), l.Sated);
    }

    /// <summary>Four tentacles from the bell's near side, laid side by side on the face of the gripped chip that looks at it.</summary>
    private Vector2[][] Tentacles(Live l)
    {
        var at = BellAt(l);
        var prey = l.Grip!.At;
        var d = l.At - prey;
        var side = Math.Abs(d.X) > Math.Abs(d.Y) ? new Vector2(Math.Sign(d.X), 0) : new Vector2(0, Math.Sign(d.Y));
        var lat = new Vector2(-side.Y, side.X);
        float ang = (prey - at).Angle(), r = 13 * (0.5f + (0.5f * There(l)));
        float wave = Mathf.Lerp(3.2f, 1.8f, l.Act) * Mathf.Lerp(0.35f, 1, l.Sated);
        var all = new Vector2[4][];
        for (int i = 0; i < 4; i++)
        {
            float o = i - 1.5f, a = ang + (o * 0.32f);
            var start = at + (Vector2.FromAngle(a) * r * 0.85f);
            var end = prey + (side * (ModHalf + 0.5f)) + (lat * o * 7);
            all[i] = RootCurve(start, end, l.Phase + (i * 1.3f), 0, 0, 0.05f + (0.03f * o), wave, l.Phase + (i * 1.3f) + (l.Drift * (1 + (0.2f * i))), 14);
        }
        return all;
    }

    /// <summary>A living chip's root: four tentacles growing out to its chip; while it acts light runs down an amplifier's, dark
    /// drops ringed in steel down a muffler's. Faded while it waits, grey while the hero is hungry.</summary>
    private void DrawRoot(Live l)
    {
        var c = _c;
        float grown = Math.Min(Math.Clamp((_now - l.GripAt) / RootGrow, 0, 1), There(l));
        var rim = Rim(l);
        var tentacles = Tentacles(l);
        bool whole = true;
        foreach (var pts in tentacles)
        {
            int n = (int)(grown * (pts.Length - 1));
            whole &= n == pts.Length - 1;
            if (n < 1) continue;
            var drawn = pts.AsSpan(0, n + 1);
            Ribbon(drawn, rim with { A = 0.2f }, 4, soft: true);
            Ribbon(drawn, rim with { A = 0.8f }, 0.9f);
        }
        // Pulses run only along tentacles drawn whole.
        if (!Acts(l) || !whole)
        {
            if (!_batching) Flush();
            return;
        }
        for (int i = 0; i < tentacles.Length; i++)
        {
            var p = Along(tentacles[i], ((_now * 0.55f) + (i * 0.27f)) % 1);
            if (l.Mod.Link == Link.Amp)
            {
                Glow(p, 6, LinkColours[Link.Amp], 0.5f * l.Act);
                Disc(p, 1.7f, LinkColours[Link.Amp].Lerp(Colors.White, 0.3f) with { A = l.Act }, 8);
            }
            else
            {
                Disc(p, 2, DropTone with { A = 0.95f * l.Act }, 8);
                ArcRibbon(p, 2, 0, Mathf.Tau, 10, LinkColours[Link.Mute] with { A = 0.8f * 0.95f * l.Act }, 0.7f);
            }
        }
        if (!_batching) Flush();
    }

    /// <summary>What an acting living chip does to its chip, over it: an amplifier's light swells with each beat, a muffler sinks
    /// the chip in cold and a ring spreads from it.</summary>
    private void DrawHalo(Live l)
    {
        var c = _c;
        float a = l.Act * There(l);
        if (a <= 0.01f) return;
        var prey = l.Grip!.At;
        if (l.Mod.Link == Link.Amp)
        {
            Glow(prey, 46, LinkColours[Link.Amp], (0.1f + (0.18f * Beat(l))) * a);
            return;
        }
        var sunk = RoundBox(prey, ModHalf, 2.2f);
        var tone = Sunk with { A = 0.42f * a };
        for (int i = 0; i < sunk.Length; i++) Tri(prey, sunk[i], sunk[(i + 1) % sunk.Length], tone, tone, tone);
        float rw = 20 + (_now * 14 % 18);
        ArcRibbon(prey, rw, 0, Mathf.Tau, 40, LinkColours[Link.Mute] with { A = 0.4f * a * (1 - ((rw - 20) / 18)) }, 1.2f);
        if (!_batching) Flush();
    }

    /// <summary>A living chip's body, «Медуза»: a see-through ribbed bell, four horseshoes inside lit green while it eats, beating
    /// then; still and dim while it waits; sunk wider and grey while the hero is hungry.</summary>
    private void DrawBell(Vector2 at, Color rim, float act, float sated, float there, float beat)
    {
        var c = _c;
        float eat = act * sated;
        float r = 13 * (0.5f + (0.5f * there)) * (1 - (0.14f * beat)) * Mathf.Lerp(1.12f, 1, sated);
        var bell = Asleep.Lerp(BellTone, sated);
        Disc(at + new Vector2(4, 7), r, new Color(0, 0, 0, 0.22f), 20);
        var edge = new Vector2[BellEdge];
        var fan = new Vector2[BellEdge + 1];
        var tones = new Color[BellEdge + 1];
        Color mid = bell with { A = Mathf.Lerp(0.22f, 0.34f, sated) }, rimFill = bell with { A = 0.1f };
        (fan[0], tones[0]) = (at, mid);
        for (int i = 0; i < edge.Length; i++)
        {
            float a = Mathf.Tau * i / edge.Length;
            edge[i] = at + (Vector2.FromAngle(a) * r * (1 + (0.05f * Mathf.Cos(18 * a))));
            (fan[i + 1], tones[i + 1]) = (edge[i], rimFill);
        }
        for (int i = 0; i < BellEdge; i++) Tri(fan[0], fan[i + 1], fan[((i + 1) % BellEdge) + 1], tones[0], tones[i + 1], tones[((i + 1) % BellEdge) + 1]);
        for (int i = 0; i < 8; i++)
        {
            var dir = Vector2.FromAngle((Mathf.Tau * i / 8) + 0.2f);
            Ribbon([at + (dir * r * 0.25f), at + (dir * r * 0.9f)], rim with { A = 0.35f }, 0.6f);
        }
        if (eat > 0.01f) Glow(at, r * 1.1f, Colours[2], 0.3f * eat);
        var shoe = bell.Darkened(0.2f).Lerp(Colours[2].Lerp(Colors.White, 0.2f), eat) with { A = 0.14f + (0.72f * eat * (0.6f + (0.4f * beat))) };
        for (int q = 0; q < 4; q++)
        {
            float a = (q * Mathf.Tau / 4) + 0.4f + (_now * 0.05f);
            ArcRibbon(at + (Vector2.FromAngle(a) * r * 0.38f), r * 0.17f, a + 0.6f, a + Mathf.Tau - 0.6f, 10, shoe, 1.6f);
        }
        Ribbon(edge, rim, 1.3f, closed: true);
        Disc(at, r * 0.13f, bell.Lerp(Colors.White, 0.3f) with { A = 0.5f }, 10);
        if (!_batching) Flush();
    }

    private const int BellEdge = 54;

    /// <summary>A living chip on the board: its bell over its mark; its name and condition under it, then its hunger.</summary>
    private void DrawLive(Live l)
    {
        DrawBell(BellAt(l), Rim(l), l.Act, l.Sated, There(l), Beat(l));
    }

    /// <summary>A living chip's words, over the batch: its mark on the bell, a hover ring, the pull's hint and its lines.</summary>
    private void DrawLiveWords(Live l)
    {
        if (_liveNudge is { } nd && nd.L == l && _now - nd.At < 2)
        {
            float a = Math.Min(1, (2 - (_now - nd.At)) * 2);
            var at = l.At + new Vector2(0, -LiveR - 18);
            string say = T("chips.pullFurtherLiving");
            _c.DrawRect(LabelBox(at, say, HorizontalAlignment.Center).Grow(3), Bg with { A = 0.9f * a });
            Write(at, say, 12, Text with { A = a });
        }
        Write(l.At, l.Mod.Mark, 12, Dim.Lerp(Text, l.Sated));
        if (l.At.DistanceTo(World(_hover)) <= LiveR + 4 && !Carrying) _c.DrawArc(l.At, LiveR + 6, 0, Mathf.Tau, 32, Text with { A = 0.5f }, 1, true);
    }

    /// <summary>The chips behind the line of the build's list under the pointer, ringed.</summary>
    private void DrawSources()
    {
        var hovered = _propRects.FirstOrDefault(r => r.Box.HasPoint(_hover));
        if (hovered.From == null) return;
        float beat = 0.6f + (0.3f * Mathf.Sin(_now * 6));
        foreach (var p in hovered.From) _c.DrawArc(p, ModHalf + ModLeg + 12, 0, Mathf.Tau, 40, Spark with { A = beat }, 2.5f, true);
    }

    /// <summary>The build in one list at the top right: what acts on the hero now, summed by stat; words grouped.</summary>
    private void DrawProperties(Dictionary<Slot, Acting[]> fx)
    {
        _propRects.Clear();
        var rows = new List<(string Text, Color Colour, List<Vector2> From)>();
        var all = fx.SelectMany(p => p.Value.Where(v => v.Now != null).Select(v => (Slot: p.Key, Now: v.Now!, v.By))).ToList();
        var eating = _live.Where(Acts).ToList();
        foreach (var stat in Enum.GetValues<ChipStat>())
        {
            var from = all.Where(x => x.Now.Real && x.Now.Stat == stat).ToList();
            int total = from.Sum(x => x.Now.Amount);
            var spots = from.Select(x => x.Slot.At).ToList();
            if (stat == ChipStat.Hunger)
            {
                total += eating.Sum(l => l.Mod.Hunger);
                spots.AddRange(eating.Select(l => l.At));
            }
            if (total != 0) rows.Add((Says(stat, total), C.IsMinus(stat, total) ? Red : Bud, spots));
        }
        foreach (var g in all.Where(x => !x.Now.Real || x.Now.Stat == null).GroupBy(x => x.Now.Text))
            rows.Add((g.Key, (g.First().Now.Good ? Bud : Red) with { A = g.First().Now.Real ? 1 : 0.6f }, [.. g.Select(x => x.Slot.At)]));
        const float w = 250, row = 18, pad = 8;
        var at = new Vector2(_canvas.Size.X - w - 10, 10);
        float h = (pad * 2) + 20 + (rows.Count * row);
        _c.DrawRect(new Rect2(at, new Vector2(w, h)), new Color(0.075f, 0.07f, 0.065f, 0.88f));
        _c.DrawRect(new Rect2(at, new Vector2(w, h)), new Color(0.3f, 0.28f, 0.25f), false, 1);
        _c.DrawString(_font, at + new Vector2(pad, pad + 12), T("chips.acting"), HorizontalAlignment.Left, w - (pad * 2), 12, Dim);
        for (int i = 0; i < rows.Count; i++)
        {
            var box = new Rect2(at + new Vector2(2, pad + 20 + (i * row)), new Vector2(w - 4, row));
            if (box.HasPoint(_hover)) _c.DrawRect(box, new Color(1, 1, 1, 0.06f));
            _c.DrawString(_font, box.Position + new Vector2(pad - 2, 13), rows[i].Text, HorizontalAlignment.Left, w - (pad * 2), 12, rows[i].Colour);
            _propRects.Add((box, rows[i].From));
        }
    }

    /// <summary>While a living chip is in the hand: how far it reaches, a dashed root to the chip it would grip with the verb,
    /// or why it cannot sit here.</summary>
    private void DrawPreview()
    {
        // A keystone has one place, which its socket marks.
        if (_carried is not { } m || _hover.Y >= StashTop - 6 || m.Keystone) return;
        var from = World(_hover);
        if (m.Link == Link.None)
        {
            // A chip of a branch: a dashed line from where its trace would leave, or why it cannot go here.
            if (DropProblem(from, m) is { } no)
            {
                Write(from + new Vector2(0, -ModHalf - ModLeg - 14), no, 12, Red);
                return;
            }
            Source(m.Kind, from, out var host);
            var start = host?.At ?? Core + (Out[m.Kind] * CoreHalf);
            var tone = Colours[m.Kind].Lightened(0.2f);
            float len = start.DistanceTo(from);
            for (float d = 0; d < len; d += 12) _c.DrawLine(start.Lerp(from, d / len), start.Lerp(from, Math.Min(1, (d + 6) / len)), tone, 2, true);
            _c.DrawRect(new Rect2(from - (Vector2.One * (ModHalf + ModLeg)), Vector2.One * (ModHalf + ModLeg) * 2), tone with { A = 0.6f }, false, 1.5f);
            bool fed = FreeCores(m.Kind) > 0;
            Write(from + new Vector2(0, -ModHalf - ModLeg - 14), fed ? T("chips.drop.startsAtOnce") : T("chips.drop.noCore"), 12, fed ? tone : Dim);
            return;
        }
        var colour = LinkColours[m.Link];
        for (int i = 0; i < 48; i += 2)
            _c.DrawArc(from, LiveReach, i * Mathf.Tau / 48, (i + 1) * Mathf.Tau / 48, 4, colour with { A = 0.25f }, 1.2f, true);
        if (LiveProblem(from, m) is { } why)
        {
            Write(from + new Vector2(0, -LiveR - 16), why, 12, Red);
            return;
        }
        var to = Nearest(from)!;
        var ghost = new Live { Mod = m, At = from, Grip = to, SetAt = -99, Phase = 0.7f, Act = 0, Sated = 1, Drift = _now * 0.8f };
        var arms = Tentacles(ghost);
        for (int i = 0; i < arms.Length; i++)
        {
            float reach = 0.3f + (0.18f * (0.5f + (0.5f * Mathf.Sin((_now * 3.4f) + (i * 1.7f)))));
            int n = Math.Max(1, (int)(reach * (arms[i].Length - 1)));
            var part = arms[i].AsSpan(0, n + 1);
            Ribbon(part, colour with { A = 0.2f }, 4, soft: true);
            Ribbon(part, colour with { A = 0.7f }, 0.9f);
        }
        Flush();
        string says = T(m.Link == Link.Amp ? "chips.drop.willAmplify" : "chips.drop.willMuffle", ("name", to.Mod!.Name));
        Write(to.At + new Vector2(0, -ModHalf - ModLeg - 12), says, 12, colour);
    }

    /// <summary>Silkscreen corner marks round a part.</summary>
    private void Corners(Rect2 r, float length, Color colour, float width)
    {
        Vector2[] corners = [r.Position, r.Position + new Vector2(r.Size.X, 0), r.End, r.Position + new Vector2(0, r.Size.Y)];
        var centre = r.GetCenter();
        foreach (var p in corners)
        {
            _c.DrawLine(p, p + new Vector2(Math.Sign(centre.X - p.X) * length, 0), colour, width);
            _c.DrawLine(p, p + new Vector2(0, Math.Sign(centre.Y - p.Y) * length), colour, width);
        }
    }

    private void DrawStash()
    {
        var c = _c;
        float w = _canvas.Size.X;
        c.DrawRect(new Rect2(0, StashTop - 6, w, _canvas.Size.Y), Bg);
        c.DrawLine(new Vector2(0, StashTop - 6), new Vector2(w, StashTop - 6), new Color(0.24f, 0.22f, 0.2f), 1);
        _scroll = Math.Clamp(_scroll, 0, MostScroll);
        foreach (var (box, say, filter) in Tabs())
        {
            bool on = filter == _filter;
            var tone = filter is >= 0 and < 3 ? Colours[filter].Lightened(0.25f) : filter == 3 ? LinkColours[Link.Amp] : Text;
            c.DrawRect(box, on ? new Color(0.17f, 0.16f, 0.15f) : new Color(0.1f, 0.095f, 0.09f));
            if (on) c.DrawRect(new Rect2(box.Position + new Vector2(0, box.Size.Y - 2), new Vector2(box.Size.X, 2)), tone);
            c.DrawString(_font, box.Position + new Vector2(9, 15), say, HorizontalAlignment.Left, -1, 13, on ? tone : tone.Lerp(Dim, 0.5f));
        }
        int shown = InTray().Count, rows = (shown + PerRow - 1) / PerRow;
        if (rows > Rows)
            c.DrawString(_font, new Vector2(MergeLeft - 20, StashTop + 13), T("chips.tray.rows", ("from", _scroll + 1), ("to", _scroll + Rows), ("n", rows)), HorizontalAlignment.Right, -1, 12, Dim);
        for (int i = 0; i < _stash.Count; i++)
        {
            var m = _stash[i];
            var r = CardRect(i);
            if (r.Size.X <= 0) continue;
            c.DrawRect(r, new Color(0.11f, 0.105f, 0.1f));
            c.DrawRect(new Rect2(r.Position + new Vector2(0, r.Size.Y - 3), new Vector2(r.Size.X, 3)), Stripe(m) with { A = 0.8f });
            if (_carried is { } held && _stash[i].Id == held.Id)
            {
                c.DrawRect(r.Grow(m.Keystone ? -1.5f : -1), Stripe(m) with { A = 0.5f }, false, 1);
                continue;
            }
            // A keystone's card has a frame of its light no other chip has, and no tier marks.
            if (m.Keystone) c.DrawRect(r.Grow(-0.5f), KeyLight with { A = 0.3f }, false, 1);
            DrawLooseChip(r.GetCenter() - new Vector2(0, 1), m, 0.95f, false);
        }
        if (_stash.Count == 0) c.DrawString(_font, new Vector2(14, StashTop + TabH + 30), T("chips.tray.empty"), HorizontalAlignment.Left, -1, 13, Dim);
        else if (shown == 0) c.DrawString(_font, new Vector2(14, StashTop + TabH + 30), T("chips.tray.none"), HorizontalAlignment.Left, -1, 13, Dim);
        DrawMergePlace();
    }

    /// <summary>The merge place right of the tray: four slots, empty ones marked by silkscreen corners, and the button.</summary>
    private void DrawMergePlace()
    {
        var c = _c;
        float left = MergeLeft;
        c.DrawLine(new Vector2(left - 10, StashTop), new Vector2(left - 10, _canvas.Size.Y - 6), new Color(0.24f, 0.22f, 0.2f), 1);
        c.DrawString(_font, new Vector2(left, StashTop + 13), T("chips.merge.title"), HorizontalAlignment.Left, -1, 13, Dim);
        for (int i = 0; i < _merge.Length; i++)
        {
            var r = MergeRect(i);
            if (_merge[i] is not { } m)
            {
                c.DrawRect(r, new Color(0.075f, 0.07f, 0.065f));
                Corners(r.Grow(-8), 9, Silk with { A = 0.6f }, 1);
                continue;
            }
            c.DrawRect(r, new Color(0.11f, 0.105f, 0.1f));
            c.DrawRect(new Rect2(r.Position + new Vector2(0, r.Size.Y - 3), new Vector2(r.Size.X, 3)), Colours[m.Kind] with { A = 0.8f });
            DrawLooseChip(r.GetCenter() - new Vector2(0, 1), m, 0.95f, false);
        }
        var button = MergeButton;
        bool ready = MergeFull;
        int n = _merge.Count(m => m != null);
        c.DrawRect(button, ready ? new Color(0.17f, 0.16f, 0.15f) : new Color(0.1f, 0.095f, 0.09f));
        if (ready) c.DrawRect(new Rect2(button.Position + new Vector2(0, button.Size.Y - 2), new Vector2(button.Size.X, 2)), Gold);
        var middle = button.GetCenter();
        c.DrawString(_font, new Vector2(button.Position.X, middle.Y - 2), T("chips.merge.button"), HorizontalAlignment.Center, button.Size.X, 14, ready ? Text : Dim);
        c.DrawString(_font, new Vector2(button.Position.X, middle.Y + 16), $"{n}/{ChipBoard.MergeSlots}", HorizontalAlignment.Center, button.Size.X, 12, ready ? Gold : Dim);
    }

    private static Vector2 PointAt(Vector2[] pts, float[] along, float at)
    {
        if (at <= 0) return pts[0];
        int i = Array.BinarySearch(along, at);
        if (i >= 0) return pts[i];
        i = ~i;
        if (i >= pts.Length) return pts[^1];
        return pts[i - 1].Lerp(pts[i], (at - along[i - 1]) / Math.Max(0.001f, along[i] - along[i - 1]));
    }

    /// <summary>
    /// Words at a board point, drawn on the screen at the zoomed size so the glyphs are rasterised sharp, never a scaled
    /// bitmap; <paramref name="offset"/> is a board offset (a module being pulled).
    /// </summary>
    private void Write(Vector2 at, string text, int size, Color colour, HorizontalAlignment align = HorizontalAlignment.Center, Vector2 offset = default)
    {
        var screen = _pan + ((at + offset) * _zoom);
        int px = WritePx(size, _zoom);
        float width = 240 * Math.Max(1, _zoom);
        var from = align switch
        {
            HorizontalAlignment.Left => screen,
            HorizontalAlignment.Right => screen - new Vector2(width, 0),
            _ => screen - new Vector2(width / 2, 0),
        };
        _c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        _c.DrawString(_font, from + new Vector2(0, px * 0.36f), text, align, width, px, colour);
        _c.DrawSetTransform(_pan + (offset * _zoom), 0, new Vector2(_zoom, _zoom));
    }
}
