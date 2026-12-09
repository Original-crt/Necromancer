using System.Collections.Generic;
using Godot;

namespace Necromancer;

public static class Art
{
    static readonly Dictionary<string, Texture2D> Cache = new();

    public static Texture2D Tex(string name)
    {
        if (!Cache.TryGetValue(name, out var t))
        {
            t = GD.Load<Texture2D>($"res://assets/sprites/{name}.png");
            Cache[name] = t;
        }
        return t;
    }

    /// <summary>Animation frames in a horizontal strip of square frames.</summary>
    public static int Frames(string name)
    {
        var t = Tex(name);
        return System.Math.Max(1, t.GetWidth() / t.GetHeight());
    }

    static readonly Dictionary<string, Texture2D> DeadCache = new();

    /// <summary>
    /// The dead version of a creature's sprite: people fall over on their side, beasts end up belly-up,
    /// slimes go flat. Rotations are by whole quarter turns, so pixels stay crisp.
    /// </summary>
    public static Texture2D DeadTexture(string name)
    {
        if (DeadCache.TryGetValue(name, out var t)) return t;
        var src = Tex(name).GetImage();
        src.Decompress();
        int h = src.GetHeight();
        bool flat = name == "slime";
        int frames = src.GetWidth() / h;
        var img = src.GetRegion(new Rect2I(flat ? (frames >= 4 ? 2 : frames >= 2 ? 1 : 0) * h : 0, 0, h, h));   // slimes: their flattest frame
        img.Convert(Image.Format.Rgba8);
        bool beast = name is "wolf" or "spider" or "bat" or "boss_spider";
        if (beast) img.FlipY();
        else if (!flat) img.Rotate90(ClockDirection.Counterclockwise);
        // Drained of colour, a little blood.
        for (int y = 0; y < img.GetHeight(); y++)
            for (int x = 0; x < img.GetWidth(); x++)
            {
                var c = img.GetPixel(x, y);
                if (c.A < 0.5f) continue;
                float g = (c.R + c.G + c.B) / 3f;
                img.SetPixel(x, y, new Color(Mathf.Lerp(c.R, g, 0.45f) * 0.72f, Mathf.Lerp(c.G, g, 0.45f) * 0.62f, Mathf.Lerp(c.B, g, 0.45f) * 0.66f, 1));
            }
        t = ImageTexture.CreateFromImage(img);
        DeadCache[name] = t;
        return t;
    }

    /// <summary>A sprite whose bottom edge sits on the node origin (feet), for y-sorting.</summary>
    public static Sprite2D Sprite(string name, int frames = 1, float footOffset = 2)
    {
        var tex = Tex(name);
        var s = new Sprite2D { Texture = tex, Hframes = frames };
        float h = tex.GetHeight();
        s.Offset = new Vector2(0, -h / 2 + footOffset);
        return s;
    }

    /// <summary>Pixel font for all UI (Silkscreen, OFL; crisp at 8 and 16 px), rendered without smoothing.</summary>
    public static Font UiFont { get; private set; }

    public static void InstallFont()
    {
        var f = GD.Load<FontFile>("res://assets/fonts/Silkscreen-Regular.ttf");
        UiFont = f;
        f.Antialiasing = TextServer.FontAntialiasing.None;
        f.Hinting = TextServer.Hinting.None;
        f.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
        ThemeDB.FallbackFont = f;
        ((SceneTree)Engine.GetMainLoop()).Root.Theme = new Theme { DefaultFont = f, DefaultFontSize = 8 };
    }

    static GradientTexture2D _light;

    /// <summary>Soft radial falloff used by every light in the game.</summary>
    public static GradientTexture2D LightTexture
    {
        get
        {
            if (_light != null) return _light;
            var grad = new Gradient();
            grad.SetColor(0, Colors.White);
            grad.SetColor(1, new Color(1, 1, 1, 0));
            grad.AddPoint(0.45f, new Color(1, 1, 1, 0.45f));
            _light = new GradientTexture2D
            {
                Gradient = grad, Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 256, Height = 256,
            };
            return _light;
        }
    }

    /// <summary>Soft oval shadow under a character's feet.</summary>
    public static Sprite2D Shadow(bool big = false) =>
        new() { Texture = Tex(big ? "shadow_big" : "shadow"), Modulate = new Color(1, 1, 1, 0.9f) };

    static ShaderMaterial _shadow;

    /// <summary>Turns any sprite into a dark, translucent violet "shadow". Used for raised minions.</summary>
    public static ShaderMaterial ShadowMaterial => _shadow ??= new ShaderMaterial
    {
        Shader = new Shader
        {
            Code = @"
shader_type canvas_item;
uniform vec4 body_dark : source_color = vec4(0.22, 0.12, 0.38, 0.88);
uniform vec4 body_light : source_color = vec4(0.62, 0.45, 0.86, 0.88);
uniform vec4 outline : source_color = vec4(0.1, 0.05, 0.16, 1.0);
uniform vec4 eyes : source_color = vec4(0.86, 0.8, 1.0, 1.0);
varying vec4 tint; // node modulate (fragment COLOR already includes the texture)
void vertex() { tint = COLOR; }
void fragment() {
    vec4 c = texture(TEXTURE, UV);
    vec4 o = vec4(0.0);
    if (c.a > 0.5) {
        float lum = dot(c.rgb, vec3(0.3, 0.59, 0.11));
        float pulse = 0.85 + 0.15 * sin(TIME * 4.0);
        if (lum < 0.16) o = vec4(outline.rgb, 1.0);                     // a dark violet outline
        else if (lum > 0.85) o = vec4(eyes.rgb * pulse, 1.0);           // eyes and highlights burn pale
        else o = mix(body_dark, body_light, smoothstep(0.15, 0.8, lum)); // body in shades of violet
    }
    COLOR = o * tint;
}",
        },
    };

    static ShaderMaterial _rivalShadow;

    /// <summary>The same shadow look in crimson, for a rival necromancer's legion.</summary>
    public static ShaderMaterial RivalShadowMaterial
    {
        get
        {
            if (_rivalShadow != null) return _rivalShadow;
            _rivalShadow = new ShaderMaterial { Shader = ShadowMaterial.Shader };
            _rivalShadow.SetShaderParameter("body_dark", new Color(0.36f, 0.06f, 0.1f, 0.92f));
            _rivalShadow.SetShaderParameter("body_light", new Color(0.92f, 0.36f, 0.38f, 0.92f));
            _rivalShadow.SetShaderParameter("outline", new Color(0.14f, 0.02f, 0.04f, 1f));
            _rivalShadow.SetShaderParameter("eyes", new Color(1f, 0.82f, 0.55f, 1f));
            return _rivalShadow;
        }
    }

    static ShaderMaterial _rainbow;

    /// <summary>
    /// GOD items: the translucent aura spins through the rainbow and pulses, and a shine sweeps across the item.
    /// Works on 32x32 cells of item_icons.png (atlas regions) and on any texture whose cells are 32 px.
    /// </summary>
    public static ShaderMaterial RainbowMaterial => _rainbow ??= new ShaderMaterial
    {
        Shader = new Shader
        {
            Code = @"
shader_type canvas_item;
varying vec4 tint;
void vertex() { tint = COLOR; }
vec3 rgb2hsv(vec3 c) {
    vec4 K = vec4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    vec4 p = mix(vec4(c.bg, K.wz), vec4(c.gb, K.xy), step(c.b, c.g));
    vec4 q = mix(vec4(p.xyw, c.r), vec4(c.r, p.yzx), step(p.x, c.r));
    float d = q.x - min(q.w, q.y);
    return vec3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-10)), d / (q.x + 1e-10), q.x);
}
vec3 hsv2rgb(vec3 c) {
    vec3 p = abs(fract(c.xxx + vec3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
    return c.z * clamp(p - 1.0, 0.0, 1.0);
}
void fragment() {
    vec4 c = texture(TEXTURE, UV);
    vec2 cell = mod(UV / TEXTURE_PIXEL_SIZE, 32.0) / 32.0;   // 0..1 inside this 32 px icon
    vec3 rgb = c.rgb;
    if (c.a > 0.0 && c.a < 0.98) {
        // the aura rings: rotate their hue and let them breathe
        vec3 hsv = rgb2hsv(rgb);
        hsv.x = fract(hsv.x - TIME * 0.45);
        hsv.y = max(hsv.y, 0.6);
        rgb = hsv2rgb(hsv);
        c.a = min(1.0, c.a * (0.85 + 0.35 * sin(TIME * 3.0 + (cell.x + cell.y) * 9.0)));
    } else if (c.a >= 0.98) {
        // a white shine sweeping diagonally over the item every couple of seconds
        float band = fract((cell.x + cell.y) * 0.5 - TIME * 0.45);
        float shine = smoothstep(0.0, 0.05, band) * (1.0 - smoothstep(0.05, 0.12, band));
        float lum = dot(rgb, vec3(0.3, 0.59, 0.11));
        rgb = mix(rgb, vec3(1.0), shine * 0.55 * step(0.12, lum));
    }
    COLOR = vec4(rgb, c.a) * tint;
}",
        },
    };

    static readonly Dictionary<int, AtlasTexture> _itemIcons = new();

    /// <summary>The 32x32 icon of an item (cached: one AtlasTexture per icon for the whole game).</summary>
    public static AtlasTexture ItemIcon(int index)
    {
        if (_itemIcons.TryGetValue(index, out var t)) return t;
        return _itemIcons[index] = new AtlasTexture { Atlas = Tex("item_icons"), Region = new Rect2(index % 16 * 32, index / 16 * 32, 32, 32) };
    }

    static readonly Dictionary<string, AtlasTexture> _potionIcons = new();

    /// <summary>The 32x32 icon of a potion ("health" or "mana").</summary>
    public static AtlasTexture PotionIcon(string kind)
    {
        if (_potionIcons.TryGetValue(kind, out var t)) return t;
        return _potionIcons[kind] = new AtlasTexture { Atlas = Tex("potion_icons"), Region = new Rect2(kind == "mana" ? 32 : 0, 0, 32, 32) };
    }

    public static Label MakeLabel(int size = 10, Color? color = null)
    {
        var l = new Label();
        if (UiFont != null) l.AddThemeFontOverride("font", UiFont);
        size = size >= 12 ? 16 : 8; // the pixel font is only crisp at multiples of 8
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Colors.White);
        l.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.03f, 0.08f));
        l.AddThemeConstantOverride("outline_size", 2);
        return l;
    }
}
