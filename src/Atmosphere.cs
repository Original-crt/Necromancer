using Godot;

namespace Necromancer;

/// <summary>
/// The look of the world on top of the art: the colour grade (bloom, split toning, drifting cloud shadows,
/// vignette), ambient particles (fireflies, falling leaves, ground fog, crypt dust) and small one-shot
/// particle bursts for hits, deaths and summons. Every texture and material here is built once and shared.
/// </summary>
public static class Atmosphere
{
    static ShaderMaterial _grade;

    public static ShaderMaterial Grade => _grade ??= new ShaderMaterial { Shader = new Shader { Code = GradeCode } };

    /// <summary>Tells the grade where the camera is (cloud shadows stay put on the ground) and how far underground we are.</summary>
    public static void UpdateGrade(Vector2 topLeft, float indoor)
    {
        Grade.SetShaderParameter("cam", topLeft);
        Grade.SetShaderParameter("indoor", indoor);
    }

    const string GradeCode = @"
shader_type canvas_item;
uniform sampler2D screen : hint_screen_texture, filter_nearest;
uniform vec2 cam;
uniform float indoor = 0.0;

float h21(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}
float vnoise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(h21(i), h21(i + vec2(1, 0)), f.x), mix(h21(i + vec2(0, 1)), h21(i + vec2(1, 1)), f.x), f.y);
}
float fbm(vec2 p) { return vnoise(p) * 0.55 + vnoise(p * 2.03 + 7.1) * 0.3 + vnoise(p * 4.1 + 3.7) * 0.15; }
vec3 bright(vec2 uv) {
    vec3 c = texture(screen, uv).rgb;
    float l = max(c.r, max(c.g, c.b));
    return c * smoothstep(0.62, 0.95, l);
}

void fragment() {
    vec2 px = 1.0 / vec2(640.0, 360.0);
    vec2 uv = SCREEN_UV;
    vec3 c = texture(screen, uv).rgb;

    // Bloom: two rings of taps around the pixel pick up lamps, magic and highlights.
    vec3 b = vec3(0.0);
    for (int i = 0; i < 8; i++) {
        float a = float(i) * 0.785398 + 0.39;
        vec2 d = vec2(cos(a), sin(a));
        b += bright(uv + d * px * 2.5) * 0.6;
        b += bright(uv + d * px * 6.0) * 0.4;
    }
    c += b / 8.0 * mix(0.55, 0.8, indoor);

    // Cloud shadows drifting over the land (outdoors only), pinned to world pixels.
    vec2 w = floor(cam + uv * vec2(640.0, 360.0));
    float n = fbm(w / 230.0 + TIME * vec2(0.012, 0.006));
    float cloud = smoothstep(0.48, 0.66, n);
    float sun = 1.0 - smoothstep(0.28, 0.42, n);
    c *= mix(1.0, mix(1.0, 0.8, cloud), 1.0 - indoor);
    c += vec3(0.035, 0.03, 0.01) * sun * (1.0 - indoor);

    // Grade: richer colour, cool violet shadows, warm highlights, a gentle S-curve.
    float l = dot(c, vec3(0.299, 0.587, 0.114));
    c = mix(vec3(l), c, 1.22);
    c += vec3(0.020, 0.004, 0.050) * pow(1.0 - clamp(l, 0.0, 1.0), 3.0);
    c *= mix(vec3(1.0), vec3(1.06, 1.01, 0.92), smoothstep(0.35, 0.9, l));
    c = clamp(c, 0.0, 1.0);
    c = mix(c, c * c * (3.0 - 2.0 * c), 0.28);

    // Vignette, deeper underground.
    vec2 d = uv - 0.5;
    d.x *= 1.5;
    float v = smoothstep(mix(0.42, 0.3, indoor), 0.98, length(d));
    c = mix(c, vec3(0.03, 0.015, 0.06), v * mix(0.55, 0.75, indoor));
    COLOR = vec4(c, 1.0);
}";

    static CanvasItemMaterial _glow, _unlit;

    /// <summary>Additive and unaffected by the darkness: for things that give off light (fireflies, sparks, magic).</summary>
    public static CanvasItemMaterial Glow => _glow ??= new CanvasItemMaterial
    {
        BlendMode = CanvasItemMaterial.BlendModeEnum.Add, LightMode = CanvasItemMaterial.LightModeEnum.Unshaded,
    };

    public static CanvasItemMaterial Unlit => _unlit ??= new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded };

    static Texture2D _dot, _spark, _soft, _fog, _leaf;

    /// <summary>A 2x2 pixel.</summary>
    public static Texture2D Dot => _dot ??= Draw(2, 2, (x, y) => 1f);

    /// <summary>A 3x3 plus.</summary>
    public static Texture2D Spark => _spark ??= Draw(3, 3, (x, y) => x == 1 || y == 1 ? 1f : 0f);

    /// <summary>A 5x5 glowing mote: bright core, soft edge.</summary>
    public static Texture2D Soft => _soft ??= Draw(5, 5, (x, y) =>
    {
        float d = new Vector2(x - 2, y - 2).Length();
        return d < 0.5f ? 1f : d < 1.2f ? 0.75f : d < 2.2f ? 0.22f : 0f;
    });

    /// <summary>A wide, soft wisp of fog.</summary>
    public static Texture2D Fog => _fog ??= Draw(96, 40, (x, y) =>
    {
        float dx = (x - 47.5f) / 48f, dy = (y - 19.5f) / 20f;
        float d = dx * dx + dy * dy;
        return Mathf.Clamp(1 - d, 0, 1) * Mathf.Clamp(1 - d, 0, 1);
    });

    /// <summary>A tiny leaf: two tones.</summary>
    public static Texture2D Leaf => _leaf ??= Draw(3, 2, (x, y) => (x, y) switch { (0, 1) => 0.7f, (1, 0) or (1, 1) or (2, 0) => 1f, _ => 0f }, true);

    static Texture2D Draw(int w, int h, System.Func<int, int, float> alpha, bool shadeByAlpha = false)
    {
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = alpha(x, y);
                img.SetPixel(x, y, shadeByAlpha ? (a > 0 ? new Color(a, a, a, 1) : new Color(0, 0, 0, 0)) : new Color(1, 1, 1, a));
            }
        return ImageTexture.CreateFromImage(img);
    }

    static Gradient _fade, _pulse;

    /// <summary>Full, then fading out.</summary>
    public static Gradient Fade => _fade ??= MakeGradient((0, 1), (0.6f, 0.8f), (1, 0));

    /// <summary>Fades in and out (ambient particles).</summary>
    public static Gradient Pulse => _pulse ??= MakeGradient((0, 0), (0.2f, 1), (0.8f, 1), (1, 0));

    static Gradient MakeGradient(params (float at, float a)[] stops)
    {
        var g = new Gradient();
        g.SetOffset(0, stops[0].at);
        g.SetColor(0, new Color(1, 1, 1, stops[0].a));
        g.SetOffset(1, stops[^1].at);
        g.SetColor(1, new Color(1, 1, 1, stops[^1].a));
        for (int i = 1; i < stops.Length - 1; i++) g.AddPoint(stops[i].at, new Color(1, 1, 1, stops[i].a));
        return g;
    }

    /// <summary>A soft light using the shared falloff.</summary>
    public static PointLight2D Light(Color c, float energy, float scale, Vector2 at) =>
        new() { Texture = Art.LightTexture, Color = c, Energy = energy, TextureScale = scale, Position = at };
}

/// <summary>A one-shot spray of particles that frees itself when done.</summary>
public partial class Burst : CpuParticles2D
{
    float _left;

    /// <param name="up">Sprays upward (souls, embers) instead of all around.</param>
    public static Burst Spawn(Node parent, Vector2 at, Color color, int amount, float speed, float life = 0.45f,
        bool glow = true, bool up = false, float gravity = 0, Texture2D tex = null, float spread = 180)
    {
        var b = new Burst
        {
            Position = at, Amount = Mathf.Max(1, amount), Lifetime = life, OneShot = true, Explosiveness = 0.92f,
            Texture = tex ?? Atmosphere.Dot, Color = color, ColorRamp = Atmosphere.Fade,
            Direction = up ? Vector2.Up : Vector2.Right, Spread = up ? 40 : spread,
            InitialVelocityMin = speed * 0.4f, InitialVelocityMax = speed, Gravity = new Vector2(0, gravity),
            DampingMin = speed * 0.6f, DampingMax = speed * 1.2f, ScaleAmountMin = 0.5f, ScaleAmountMax = 1f,
            EmissionShape = EmissionShapeEnum.Sphere, EmissionSphereRadius = 3, LocalCoords = false,
            Material = glow ? Atmosphere.Glow : null, ZIndex = 20, Emitting = true,
        };
        b._left = life + 0.1f;
        parent.AddChild(b);
        return b;
    }

    public override void _Process(double delta)
    {
        if ((_left -= (float)delta) <= 0) QueueFree();
    }
}

/// <summary>
/// Ambient particles around the camera: fireflies and ground fog in the wilds, falling leaves near forests,
/// pale dust and violet haze in dungeons. Built once per area; only their strength changes.
/// </summary>
public partial class Ambience : Node2D
{
    CpuParticles2D _flies, _leaves, _fog, _dust;
    float _forest, _indoor, _check;
    public float Forest => _forest;

    public override void _Ready()
    {
        ZIndex = 25;
        var half = new Vector2(380, 220);
        _flies = Make(36, 7f, Atmosphere.Soft, new Color(0.78f, 1f, 0.5f), Atmosphere.Glow, half);
        _flies.InitialVelocityMin = 2; _flies.InitialVelocityMax = 8;
        _flies.TangentialAccelMin = -6; _flies.TangentialAccelMax = 6;
        _flies.ScaleAmountMin = 0.6f; _flies.ScaleAmountMax = 1f;
        _leaves = Make(18, 7f, Atmosphere.Leaf, new Color(0.62f, 0.66f, 0.32f), null, half);
        _leaves.Gravity = new Vector2(7, 10);
        _leaves.InitialVelocityMin = 4; _leaves.InitialVelocityMax = 10;
        _leaves.AngularVelocityMin = -90; _leaves.AngularVelocityMax = 90;
        _leaves.HueVariationMin = -0.06f; _leaves.HueVariationMax = 0.04f;
        _fog = Make(12, 16f, Atmosphere.Fog, new Color(0.72f, 0.76f, 0.95f, 0.07f), null, half + new Vector2(60, 0));
        _fog.Direction = Vector2.Right; _fog.Spread = 10;
        _fog.InitialVelocityMin = 3; _fog.InitialVelocityMax = 7;
        _fog.ScaleAmountMin = 1f; _fog.ScaleAmountMax = 2.2f;
        _fog.ZIndex = -1;
        _dust = Make(46, 8f, Atmosphere.Dot, new Color(0.85f, 0.78f, 1f, 0.55f), Atmosphere.Glow, half);
        _dust.Direction = Vector2.Up; _dust.Spread = 70;
        _dust.InitialVelocityMin = 1; _dust.InitialVelocityMax = 4;
        _dust.ScaleAmountMin = 0.5f; _dust.ScaleAmountMax = 0.5f;
        _dust.Emitting = false;
        _leaves.Emitting = false;
    }

    CpuParticles2D Make(int amount, float life, Texture2D tex, Color c, Material mat, Vector2 half)
    {
        var p = new CpuParticles2D
        {
            Amount = amount, Lifetime = life, Preprocess = life, Texture = tex, Color = c, ColorRamp = Atmosphere.Pulse,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = half, LocalCoords = false,
            Direction = Vector2.Right, Spread = 180, Gravity = Vector2.Zero, Material = mat,
        };
        AddChild(p);
        return p;
    }

    /// <summary>Follows the camera; forest is 0..1 (how wooded it is around you), indoor 0..1.</summary>
    public void Tick(float dt, Vector2 center, float indoor, System.Func<float> forestProbe)
    {
        Position = center.Round();
        if ((_check -= dt) <= 0)
        {
            _check = 0.5f;
            _forest = forestProbe();
        }
        _indoor = indoor;
        bool inside = indoor > 0.5f;
        _flies.Emitting = !inside;
        _fog.Emitting = !inside;
        _leaves.Emitting = !inside && _forest > 0.15f;
        _dust.Emitting = inside;
        _flies.Modulate = new Color(1, 1, 1, Mathf.Clamp(0.35f + _forest, 0, 1) * (1 - indoor));
        _fog.Modulate = new Color(1, 1, 1, 1 - indoor);
        _dust.Modulate = new Color(1, 1, 1, indoor);
    }
}
