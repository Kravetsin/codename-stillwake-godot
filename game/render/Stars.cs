using Godot;
using Stillwake.Game.Features.Backdrop;

namespace Stillwake.Game.Render;

/// <summary>
/// Space behind the ship (the stars of features/debris in TypeScript): a tile of stars over the whole
/// screen, a screen pixel a star whatever the zoom, moving a little with the camera so they read as far
/// away and streaming slowly by as the ship moves. Unlit, on a canvas layer of its own behind the world.
/// They glide a fraction of a pixel a frame: the tile is filtered, as Pixi filtered the TypeScript tile,
/// and read where the camera is this frame, once it has followed the hero. Over them, nearer, the far
/// wrecks and the dust (<see cref="FarWrecks"/>, <see cref="Dust"/>), still under the world. In the warp of a flight between
/// planets (<see cref="Warp"/>) the stars rush by, drawn out into streaks, and the wrecks and dust are left behind.
/// </summary>
public partial class Stars : CanvasLayer
{
    /// <summary>The star tile, in screen pixels, and how many stars it holds.</summary>
    private const int Tile = 512, Count = 420;
    /// <summary>How fast the stars stream by, in screen pixels a second.</summary>
    public const float Speed = 8;
    /// <summary>How many times faster the stars stream at full warp.</summary>
    private const float WarpSpeed = 60;
    /// <summary>The streaks of full warp, and the longest, in screen pixels.</summary>
    private const int StreakCount = 90;
    private const float StreakLength = 220;
    /// <summary>How much of the camera's movement the stars follow.</summary>
    private const float Parallax = 0.08f;
    private static readonly Color Star = new(Backdrop.StarColour.R, Backdrop.StarColour.G, Backdrop.StarColour.B);

    private readonly Sprite2D _sky;
    /// <summary>Space's own colour where a layer of space turns it from the clear colour's (space-layers): hidden at today's.</summary>
    private readonly ColorRect _space = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    /// <summary>Frost's pale glare falling from the top of the screen, over the dust (space-layers): hidden while there is none.</summary>
    private readonly ColorRect _glare = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = GlareShader } };
    /// <summary>A stretch of space's far picture, behind the far wrecks (<see cref="StretchLooks"/>): none till one comes.</summary>
    private readonly StretchBackdrop _far = new() { Visible = false };
    /// <summary>A planet's sky behind its ground, drawn over the screen in place of space (0076, 0079); its set's pictures.</summary>
    private PlanetSky? _day;
    private string? _set;
    private readonly FarWrecks _wrecks = new();
    private readonly Dust _dust = new();
    private float _stream;
    private readonly Streaks _streaks = new();

    public Stars()
    {
        Layer = ScreenLayers.Stars;
        // After every node at the default priority, the camera among them: its centre is this frame's.
        ProcessPriority = 1;
        _sky = Sky();
        ((ShaderMaterial)_glare.Material).SetShaderParameter(Noise, NoiseTile);
        AddChild(_space);
        AddChild(_sky);
        AddChild(_far);
        AddChild(_wrecks);
        AddChild(_dust);
        AddChild(_glare);
        AddChild(_streaks);
    }

    /// <summary>How deep in a flight's warp the ship is, 0 to 1 (<c>Features.Landing.Warp</c>): 0 standing.</summary>
    public float Warp { get; set; }

    /// <summary>
    /// The stars over a screen: a sprite of the star tile, repeated, its region set to the screen and moved as they stream by.
    /// The title's scene draws them too (2026-10-25-title-scene), so space there is the game's.
    /// </summary>
    public static Sprite2D Sky() => new()
    {
        Texture = TileOfStars,
        Centered = false,
        RegionEnabled = true,
        TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
        // The project draws nearest: a star would hold still and jump a whole pixel every few frames.
        TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        Material = new ShaderMaterial { Shader = StarShader },
    };

    /// <summary>
    /// The stars in their colour (<c>tint</c>), brightness (<c>bright</c>) and the share of them shown (<c>share</c>), the dimmest gone
    /// first, as the page drew them (space-layers): a star's own brightness is its texel's red over its alpha (<see cref="MakeTile"/>).
    /// </summary>
    private static readonly Shader StarShader = new()
    {
        Code = $$"""
            shader_type canvas_item;
            uniform vec3 tint = vec3({{Num(Star.R)}}, {{Num(Star.G)}}, {{Num(Star.B)}});
            uniform float bright = 1.0;
            uniform float share = 1.0;
            varying vec4 modulated;
            void vertex() { modulated = COLOR; }
            void fragment() {
                vec4 t = texture(TEXTURE, UV);
                float own = t.a > 0.0 ? t.r / t.a : 0.0;
                float rank = 1.0 - clamp((own - 0.2) / 0.55, 0.0, 1.0);
                COLOR = modulated * vec4(tint, min(1.0, t.a * bright) * clamp((share * 1.12 - rank) / 0.12, 0.0, 1.0));
            }
            """,
    };

    /// <summary>
    /// The glare over a screen (space-layers, «Блик»): <c>amount</c> of <c>colour</c> at the top, gone four fifths down, falling as a
    /// power of 1.5, stirred ±15 % by a soft value noise (<see cref="GlareNoise"/>, a tile <see cref="NoiseScale"/> of its pixels a
    /// screen pixel) that drifts with the far plane (<c>drift</c>, screen pixels, wrapped at the tile).
    /// </summary>
    private static readonly Shader GlareShader = new()
    {
        Code = $$"""
            shader_type canvas_item;
            uniform float amount = 0.0;
            uniform vec3 colour = vec3(1.0);
            uniform vec2 drift = vec2(0.0);
            uniform vec2 screen = vec2(1280.0, 720.0);
            uniform sampler2D noise : filter_linear, repeat_enable;
            void fragment() {
                float m = texture(noise, (UV * screen + drift) * {{Num(NoiseScale / GlareNoise.Size)}}).r;
                float v = clamp(1.0 - UV.y / 0.8, 0.0, 1.0);
                COLOR = vec4(colour, amount * pow(v, 1.5) * (0.85 + 0.3 * m));
            }
            """,
    };

    private static string Num(float v) => v.ToString("0.0000000", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The glare's noise pixels a screen pixel, the page's; and the screen pixels its tile repeats after.</summary>
    private const float NoiseScale = 1.7f / 8, NoisePeriod = GlareNoise.Size / NoiseScale;

    private static readonly ImageTexture NoiseTile = MakeNoise();

    private static ImageTexture MakeNoise()
    {
        var values = GlareNoise.Bake();
        var bytes = new byte[values.Length];
        for (int i = 0; i < values.Length; i++) bytes[i] = (byte)System.Math.Round(values[i] * 255);
        return ImageTexture.CreateFromImage(Image.CreateFromData(GlareNoise.Size, GlareNoise.Size, false, Image.Format.L8, bytes));
    }

    private static readonly ImageTexture TileOfStars = MakeTile();

    private static ImageTexture MakeTile()
    {
        var rng = new RandomNumberGenerator { Seed = 7 };
        var image = Image.CreateEmpty(Tile, Tile, false, Image.Format.Rgba8);
        // A texel holds its star's coverage in alpha and its own brightness times that in red: filtered between two pixels, red over
        // alpha is still the star's brightness, which the shader ranks by; its colour is the shader's (StarShader).
        image.Fill(new Color(0, 0, 0, 0));
        for (int i = 0; i < Count; i++)
        {
            int size = rng.Randf() < 0.15f ? 2 : 1;
            float alpha = 0.2f + rng.Randf() * 0.55f;
            var colour = new Color(alpha * alpha, 0, 0, alpha);
            int x = rng.RandiRange(0, Tile - size), y = rng.RandiRange(0, Tile - size);
            image.FillRect(new Rect2I(x, y, size, size), colour);
        }
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    /// A planet's sky behind everything (<see cref="PlanetSky"/>), of backdrop set <paramref name="backdrop"/>
    /// (<see cref="PlanetLooks"/>), and its <paramref name="land"/> in front of it (composed-backdrops), their ground line at the
    /// surface rows <paramref name="tops"/> averaged round the camera (<see cref="GroundLine"/>): space and what drifts in it
    /// hidden. Space, as aboard (0076), for a null set. A set is drawn once, kept while it is shown again; a land replaces the last.
    /// </summary>
    public void Show(string? backdrop, BackdropView? land, int[]? tops)
    {
        if (backdrop != null && backdrop != _set)
        {
            _day?.QueueFree();
            AddChild(_day = new PlanetSky(backdrop) { Modulate = new Color(_tint.R, _tint.G, _tint.B) });
            _day.Weather(_weather.Haze, _weather.Share, _weather.Top, _weather.Blow);
            MoveChild(_day, 0);
            _set = backdrop;
        }
        if (land != _land)
        {
            _land?.QueueFree();
            _land = land;
            if (land != null)
            {
                AddChild(land);
                MoveChild(land, _day != null ? 1 : 0);
                land.Tint = _tint;
                land.Storm(_weather.Haze, _weather.Share);
            }
        }
        _tops = backdrop != null ? tops : null;
        if (_day != null) _day.Visible = _tops != null;
        if (_land != null) _land.Visible = _tops != null;
        _sky.Visible = _wrecks.Visible = _dust.Visible = _tops == null;
    }

    /// <summary>
    /// A stretch of space seen coming, running or easing back (<see cref="StretchShown"/>): its far picture behind the far wrecks,
    /// <paramref name="grow"/> of its warning run and <paramref name="since"/> ticks since it began, gone once <paramref name="melt"/> is
    /// past 0. Space only: a planet's sky is its own.
    /// </summary>
    public void Stretch(StretchLooks.Look? look, float grow, float melt, int since)
    {
        if (_tops == null) _far.Show(look, grow, melt, since);
        else _far.Clear();
    }

    /// <summary>
    /// A planet's weather over its sky and land (docs/plans/surface-storms.md): both turned <paramref name="share"/> of the way toward
    /// <paramref name="haze"/>, the sky from <paramref name="top"/> of it at the screen's top, the land by its layers' depth; the high
    /// cloud drifting <paramref name="blow"/> pixels of art a second faster. A share of 0 is none.
    /// </summary>
    public void Weather((float R, float G, float B) haze, float share, float top, float blow)
    {
        if (_weather == (haze, share, top, blow)) return;
        _weather = (haze, share, top, blow);
        _day?.Weather(haze, share, top, blow);
        _land?.Storm(haze, share);
    }

    private ((float R, float G, float B) Haze, float Share, float Top, float Blow) _weather = ((1, 1, 1), 0, 0, 0);
    private BackdropView? _land;
    private int[]? _tops;

    /// <summary>Whether a planet's sky and land are shown, not space.</summary>
    public bool OnPlanet => _tops != null;

    /// <summary>How far across a planet's sky its sun is (<see cref="Daylight.Sun"/>), null while it is down.</summary>
    public float? Sun { get; set; }
    private (float R, float G, float B) _tint = (1, 1, 1);

    /// <summary>
    /// The daylight of the moment on a planet (<see cref="Daylight.Backdrop"/>, 2026-11-07-night-chills): every layer of its sky
    /// multiplied by it, and its land after its veil.
    /// </summary>
    public (float R, float G, float B) Tint
    {
        set
        {
            // Set each frame, it changes only as the hour does: the same colour set again cost every layer a call a frame.
            if (value == _tint) return;
            _tint = value;
            if (_day != null) _day.Modulate = new Color(value.R, value.G, value.B);
            if (_land != null) _land.Tint = value;
        }
    }

    /// <summary>The world's time, in seconds of ticks, that the far wrecks and the dust have drifted by: every peer's alike.</summary>
    public double Seconds { get; set; }

    private Content.Layering? _layering;
    private Sim.Grid.IGridQueries? _grid;
    private SpaceLook _look = LayerLook.Today;

    /// <summary>
    /// The surface's layers of space and its grid (space-layers): the backdrop takes the look of the camera's altitude
    /// (<see cref="LayerLook"/>); today's with no layers, a planet's or a vessel's.
    /// </summary>
    public void Layers(Content.Layering? layering, Sim.Grid.IGridQueries grid) => (_layering, _grid) = (layering, grid);

    /// <summary>The look at the camera's <paramref name="centre"/>, in pixels of the world: shown once it changes, a few lerps a frame.</summary>
    private void Look(Vector2 centre, Vector2 screen, float zoom)
    {
        var look = _layering is { } layering && _grid is { } grid && _tops == null
            ? LayerLook.At(layering, grid.AltitudeOf(new Sim.Spot(0, 0)) - centre.Y / ShipCamera.Cell)
            : LayerLook.Today;
        var glare = (ShaderMaterial)_glare.Material;
        if (screen != _screen)
        {
            _screen = _space.Size = _glare.Size = screen;
            glare.SetShaderParameter(ScreenSize, screen);
        }
        if (look.Glare > 0.003f)
        {
            // Wrapped at the noise's tile, so the numbers stay small however far the camera and the time have gone.
            var drift = new Vector2(
                (float)Mathf.PosMod(centre.X * zoom * WashParallax + WashDrift * Seconds, NoisePeriod),
                (float)Mathf.PosMod(centre.Y * zoom * WashParallax, NoisePeriod));
            if (drift != _drift) glare.SetShaderParameter(Drift, _drift = drift);
        }
        if (look == _look) return;
        _look = look;
        bool today = look == LayerLook.Today;
        _space.Visible = !today;
        _space.Color = Colour(look.Space);
        var stars = (ShaderMaterial)_sky.Material;
        stars.SetShaderParameter(StarTint, new Vector3(look.Star.R, look.Star.G, look.Star.B));
        stars.SetShaderParameter(Bright, look.StarBright);
        stars.SetShaderParameter(Share, look.StarShare);
        _wrecks.Look(Colour(look.Space), Colour(look.Wreck));
        _dustTint = new Color(look.DustColour.R / Backdrop.DustColour.R, look.DustColour.G / Backdrop.DustColour.G, look.DustColour.B / Backdrop.DustColour.B, look.Dust);
        _glare.Visible = look.Glare > 0.003f;
        glare.SetShaderParameter(Amount, look.Glare);
        glare.SetShaderParameter(GlareColour, new Vector3(look.GlareColour.R, look.GlareColour.G, look.GlareColour.B));
    }

    private Vector2 _screen, _drift;

    /// <summary>The shaders' parameters, named once: a string turned into a name each call costs an allocation a frame.</summary>
    private static readonly StringName Noise = "noise", ScreenSize = "screen", Drift = "drift", StarTint = "tint", Bright = "bright",
        Share = "share", Amount = "amount", GlareColour = "colour";

    /// <summary>The dust's colour and amount by the look, over its own (<see cref="Backdrop.DustColour"/>): white and whole at today's.</summary>
    private Color _dustTint = Colors.White;

    /// <summary>How much of the camera's movement the glare's noise follows, and how fast it drifts, in screen pixels a second: the page's washes'.</summary>
    private const float WashParallax = 0.05f, WashDrift = 2f;

    private static Color Colour((float R, float G, float B) c) => new(c.R, c.G, c.B);

    public override void _Process(double delta)
    {
        _stream = (_stream + (float)delta * Speed * (1 + (WarpSpeed - 1) * Warp)) % Tile;
        var viewport = GetViewport();
        var screen = viewport.GetVisibleRect().Size;
        var camera = viewport.GetCamera2D();
        var centre = camera?.GetScreenCenterPosition() ?? Vector2.Zero;
        float zoom = camera?.Zoom.X ?? 1;
        _sky.RegionRect = new Rect2(centre * zoom * Parallax + new Vector2(_stream, 0), screen);
        if (_tops is { } tops)
        {
            float ground = (float)GroundLine.Mean(tops, centre.X / ShipCamera.Cell, BackdropLooks.First.Reach) * ShipCamera.Cell;
            _day!.Day = Sun;
            _day.Follow(centre, zoom, screen, ground, Seconds);
            _land?.Follow(centre, zoom, screen, ground);
        }
        _far.Follow(centre, zoom, screen, Seconds);
        _wrecks.Follow(centre, zoom, screen, Seconds);
        _dust.Follow(centre, zoom, screen, Seconds);
        Look(centre, screen, zoom);
        // Left behind as the warp builds: they drift with the ship's orbit, not its flight.
        _wrecks.Modulate = new Color(1, 1, 1, 1 - Warp);
        _dust.Modulate = _dustTint with { A = _dustTint.A * (1 - Warp) };
        _streaks.Show(Warp, (float)delta, screen, _sky.Visible);
    }

    /// <summary>The warp's streaks: lines of starlight rushing by, the longer and brighter the deeper the warp; none standing.</summary>
    private sealed partial class Streaks : Node2D
    {
        private readonly (float Y, float X, float Pace, float Length)[] _lines = new (float, float, float, float)[StreakCount];
        private float _depth, _run;
        private Vector2 _screen;

        public Streaks()
        {
            var rng = new RandomNumberGenerator { Seed = 11 };
            for (int i = 0; i < _lines.Length; i++)
                _lines[i] = (rng.Randf(), rng.Randf(), 0.5f + rng.Randf(), 0.3f + 0.7f * rng.Randf());
        }

        public void Show(float depth, float delta, Vector2 screen, bool space)
        {
            depth = space ? depth : 0;
            if (depth <= 0 && _depth <= 0) return;
            _run += delta * depth;
            (_depth, _screen) = (depth, screen);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_depth <= 0.02f) return;
            float wide = _screen.X + StreakLength;
            foreach (var (y, x, pace, length) in _lines)
            {
                float head = Mathf.PosMod(x * wide - _run * pace * 2400, wide) - StreakLength / 2;
                float tail = head + length * StreakLength * _depth;
                var at = y * _screen.Y;
                DrawLine(new Vector2(head, at), new Vector2(tail, at), new Color(Star, 0.55f * _depth * length), 1.5f);
            }
        }
    }
}
