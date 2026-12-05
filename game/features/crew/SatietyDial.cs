using System;
using Godot;
using Stillwake.Game.Render;
using Stillwake.Game.Shared;
using Diet = Stillwake.Content.Diet;

namespace Stillwake.Game.Features.Crew;

/// <summary>
/// The hero's satiety, the vitals' third dial (satiety, the pick «Кольцо» A): a ring that fills clockwise from its top by the kcal
/// held of the capacity, in a warm wheat light over a dark-brown track, as the charge dial's does; hunger's sign inside, the kcal
/// under it (<see cref="SatietyTips"/>). While a surplus slows the drain, a thin cream arc outside the ring, as long as its time left of
/// <c>Diet.SurplusMost</c>, shrinking as it runs out. Eaten, the dish asked for pops in over the sign and the ring flashes; refused, red
/// light and a jolt. Hungry, the ring empty and breathing ochre, the sign lit, the number ochre and pulsing. By the pointer the kcal of
/// the capacity and, hungry, hunger's costs. Reads the sim four times a second.
/// </summary>
public partial class SatietyDial : CanvasLayer
{
    private const double RefreshS = 0.25, EatS = 0.6, DishS = 0.95, HungerS = 2.6;
    private const float R = Vitals.RingRadius, Light = Vitals.RingLight;
    // The surplus's arc: outside the ring, thinner than it.
    private const float OuterR = 22.6f, OuterLight = 1.6f;
    private const float Top = -Mathf.Pi / 2, Turn = 3 * Mathf.Pi / 2;
    private static readonly Vector2 Half = new(Vitals.Dial / 2, Vitals.Dial / 2);

    private readonly Func<(int Satiety, int Surplus, bool Hungry)?> _read;
    private readonly Control _row = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Face _face;
    private readonly AddedLayer _light;
    private readonly TipSpots _tips;
    private readonly Ui _ui;
    private double _sinceRead = RefreshS, _clock;

    /// <param name="read">This player's hero's kcal, its surplus ticks and whether it is hungry; null without a hero, which hides the dial.</param>
    /// <param name="ui">The slots' size the block follows, the one tooltip, the food asked for, and food refused.</param>
    public SatietyDial(Func<(int Satiety, int Surplus, bool Hungry)?> read, Ui ui)
    {
        (_read, _ui) = (read, ui);
        _tips = new TipSpots(ui.Tip);
        Layer = ScreenLayers.Hud;
        AddChild(_row);
        _face = new Face
        {
            Position = new Vector2(Vitals.Column(Vitals.SatietyDial), Vitals.RowY) - Half,
            Size = new Vector2(Vitals.Dial, Vitals.Dial + Vitals.CircleGap),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _row.AddChild(_face);
        _row.AddChild(_light = new AddedLayer(_face.DrawLight));
        _tips.Add(_face, () => SatietyTips.Of(_face.Satiety, _face.Surplus, _face.Hungry));
        ui.Ate += food => _face.Asked = food;
        ui.MealRefused += (_, _) => _face.Blink.Press();
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        var (x, y) = Vitals.Origin(GetViewport().GetVisibleRect().Size.Y, _ui.Slot);
        float scale = Vitals.ScaleOf(_ui.Slot);
        (_row.Position, _row.Scale) = (new Vector2(x, y), new Vector2(scale, scale));
        _sinceRead += delta;
        if (_sinceRead >= RefreshS)
        {
            _sinceRead = 0;
            var read = _read();
            Visible = read != null;
            if (read is var (satiety, surplus, hungry)) _face.Read(satiety, surplus, hungry);
        }
        float breath = 0.45f + 0.35f * (0.5f - 0.5f * Mathf.Cos((float)(_clock * Mathf.Tau / HungerS)));
        _face.Step(delta, breath, Vitals.Pulse(_clock));
        _face.QueueRedraw();
        _light.QueueRedraw();
        _tips.Frame(Visible && !_ui.MenuOpen.Get() ? GetViewport().GetMousePosition() : null);
    }

    private sealed partial class Face : Control
    {
        private static readonly Color Red = new(1, 70 / 255f, 60 / 255f), Eaten = new("ffe0a0");
        private static readonly Color Wheat = new("efd9ac"), Track = new("3d2e1c"), Cream = new("fff4dc");
        private static readonly Color Fed = new(239 / 255f, 226 / 255f, 198 / 255f), Low = new(1, 200 / 255f, 92 / 255f);

        public int Satiety { get; private set; }
        public bool Hungry { get; private set; }
        public FlatBlink Blink { get; } = new();
        /// <summary>The food last asked to be eaten: what pops in once the bar rises.</summary>
        public string? Asked;
        public int Surplus { get; private set; }
        private bool _read;
        private string? _dish;
        private double _eat = -1;
        private float _breath, _pulse = 1;

        /// <summary>A read: more kcal than the last, or a surplus grown, is food eaten: the ring flashes and the dish asked for pops in.</summary>
        public void Read(int satiety, int surplus, bool hungry)
        {
            if (_read && (satiety > Satiety || surplus > Surplus)) (_eat, _dish, Asked) = (0, Asked, null);
            (Satiety, Surplus, Hungry, _read) = (satiety, surplus, hungry, true);
        }

        public void Step(double delta, float breath, float pulse)
        {
            Blink.Step(delta);
            if (_eat >= 0) _eat = _eat + delta < DishS ? _eat + delta : -1;
            (_breath, _pulse) = (breath, pulse);
        }

        /// <summary>How much of its most the surplus still slows the drain for, 0 to 1: the outer arc's length.</summary>
        private float SurplusShare => SatietyTips.SurplusShare(Surplus);

        private float Fresh => _eat >= 0 && _eat < EatS ? 1 - (float)(_eat / EatS) : 0;

        private static void Tinted(CanvasItem on, Vector2 at, float radius, float light, float to, Color colour) =>
            RingLight.Arc(on, LightStrip.Of("white", 0), at, radius, light, Top, to, colour);

        /// <summary>The glow under a tinted arc, on the added layer: the white strip again, wider both ways, in its colour.</summary>
        private static void TintedGlow(CanvasItem on, Vector2 at, float radius, float light, float to, Color colour, float alpha)
        {
            foreach (var (spread, a) in new[] { (5f, 0.12f), (2.5f, 0.2f) })
                Tinted(on, at, radius, light * (10 + 2 * spread) / 10, to, colour with { A = a * alpha });
        }

        public override void _Draw()
        {
            var icon = new Vector2(Vitals.Icon, Vitals.Icon);
            var centre = Half + new Vector2(Blink.Jolt.X * 1.6f, 0);
            if (Blink.Red > 0) RingLight.Spot(this, centre, 16, Red with { A = 0.7f * (float)Blink.Red });
            Tinted(this, centre, R, Light, Turn, Track with { A = 0.9f });
            float share = SatietyTips.Share(Satiety);
            if (share > 0.002f) Tinted(this, centre, R, Light, Top + Mathf.Tau * share, Wheat with { A = 0.9f });
            if (Surplus > 0) Tinted(this, centre, OuterR, OuterLight, Top + Mathf.Tau * SurplusShare, Cream with { A = 0.95f });
            if (Hungry) RingLight.Arc(this, LightStrip.Of("amber", 0), centre, R, Light, Top, Turn, Colors.White with { A = _breath * 0.75f });
            // The dish eaten pops in where the sign is, then gives it back.
            float hide = 0;
            if (_eat >= 0 && _dish != null)
            {
                float p = (float)_eat, pop = 1 + 0.3f * (1 - Mathf.SmoothStep(0, 1, p / 0.35f));
                hide = 1 - Mathf.SmoothStep(0, 1, (p - 0.55f) / 0.4f);
                var side = icon * pop;
                DrawTextureRect(ItemIcons.Icon(_dish), new Rect2(centre - side / 2, side), false, Colors.White with { A = hide });
            }
            float sign = Hungry ? Math.Min(1, 0.35f + 0.8f * _breath) : 0.35f;
            DrawTextureRect(Signs.Hunger(), new Rect2(centre - icon / 2, icon), false, Colors.White with { A = sign * (1 - hide) });
            DialNumber.Draw(this, [SatietyTips.Number(Satiety)], new Vector2(Half.X, Vitals.NumberY - Position.Y), GetParent<Control>().Scale.X,
                Hungry ? Low with { A = _pulse } : Fed);
        }

        /// <summary>The dial's light, added on the row's layer: the glows under its arcs, hunger's breath, the flash of food just eaten.</summary>
        public void DrawLight(CanvasItem on)
        {
            on.DrawSetTransform(Position);
            float share = SatietyTips.Share(Satiety);
            if (share > 0.002f) TintedGlow(on, Half, R, Light, Top + Mathf.Tau * share, Wheat, 0.45f);
            if (Surplus > 0) TintedGlow(on, Half, OuterR, OuterLight, Top + Mathf.Tau * SurplusShare, Cream, 0.6f);
            if (Hungry) RingLight.Glow(on, LightStrip.Of("amber", 0), Half, R, Light, Top, Turn, _breath * 0.5f);
            if (Fresh is var fresh and > 0)
            {
                RingLight.Glow(on, LightStrip.Of("white", 0), Half, R, Light, Top, Turn, 0.9f * fresh);
                RingLight.Spot(on, Half, 14, Eaten with { A = 0.6f * fresh });
            }
            on.DrawSetTransform(Vector2.Zero);
        }
    }
}
