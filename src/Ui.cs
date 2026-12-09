using System.Collections.Generic;
using Godot;

namespace Necromancer;

/// <summary>The kinds of frame in the UI skin (assets/sprites/ui.png, drawn by tools/gen_ui.py).</summary>
public enum Skin { Panel, Tooltip, Slot, SlotHot, Rim, Badge, Button, ButtonHover, ButtonPressed, ButtonDisabled, Bar, Banner, Line }

/// <summary>
/// The gold-and-purple UI skin: nine-slice frames forged in gold with violet gems, plus the palette every
/// screen shares. Frames are StyleBoxTextures built once and reused (styles created per frame pile up and
/// trip the engine at exit). Item slots use a grey rim tinted by rarity.
/// </summary>
public static class Ui
{
    public static readonly Color Gold = new("f0c860"), GoldMid = new("c8902e"), GoldDeep = new("8a5a1c"),
        Violet = new("b48cf0"), VioletDeep = new("4a2c78"), Text = new("ece2c8"), Muted = new("a596bd"),
        Dim = new("6e6284"), Ink = new("0d0714"), Mana = new("8aa0ff"), Good = new("8dff7a");

    static (Rect2 r, int l, int t, int rr, int b) Cell(Skin s) => s switch
    {
        Skin.Panel => (new Rect2(0, 0, 32, 32), 12, 12, 12, 12),
        Skin.Tooltip => (new Rect2(32, 0, 24, 24), 7, 7, 7, 7),
        Skin.Slot => (new Rect2(56, 0, 16, 16), 5, 5, 5, 5),
        Skin.SlotHot => (new Rect2(72, 0, 16, 16), 5, 5, 5, 5),
        Skin.Rim => (new Rect2(88, 0, 16, 16), 5, 5, 5, 5),
        Skin.Badge => (new Rect2(104, 0, 16, 12), 4, 4, 4, 4),
        Skin.Button => (new Rect2(0, 32, 24, 16), 6, 6, 6, 6),
        Skin.ButtonHover => (new Rect2(24, 32, 24, 16), 6, 6, 6, 6),
        Skin.ButtonPressed => (new Rect2(48, 32, 24, 16), 6, 6, 6, 6),
        Skin.ButtonDisabled => (new Rect2(72, 32, 24, 16), 6, 6, 6, 6),
        Skin.Bar => (new Rect2(96, 32, 12, 8), 3, 3, 3, 3),
        Skin.Banner => (new Rect2(0, 48, 48, 16), 12, 4, 12, 4),
        _ => (new Rect2(48, 48, 48, 5), 20, 0, 20, 0),
    };

    static readonly Dictionary<(Skin, int), StyleBoxTexture> Boxes = new();

    /// <summary>A shared frame. content: padding inside it (-1 uses the frame's own border width).</summary>
    public static StyleBoxTexture Box(Skin s, int content = -1)
    {
        if (Boxes.TryGetValue((s, content), out var box)) return box;
        return Boxes[(s, content)] = Make(s, content);
    }

    /// <summary>A frame of its own (for styles that get recoloured, like rarity rims and GOD borders).</summary>
    public static StyleBoxTexture Make(Skin s, int content = -1)
    {
        var (r, l, t, rr, b) = Cell(s);
        var box = new StyleBoxTexture
        {
            Texture = Art.Tex("ui"), RegionRect = r,
            TextureMarginLeft = l, TextureMarginTop = t, TextureMarginRight = rr, TextureMarginBottom = b,
        };
        box.SetContentMarginAll(content >= 0 ? content : System.Math.Max(l, t) - 1);
        return box;
    }

    static readonly Dictionary<Color, StyleBoxTexture> Rims = new();

    /// <summary>An item slot rimmed in a rarity colour (shared per colour).</summary>
    public static StyleBoxTexture Rim(Color c)
    {
        if (Rims.TryGetValue(c, out var box)) return box;
        box = Make(Skin.Rim, 4);
        box.ModulateColor = c;
        return Rims[c] = box;
    }

    /// <summary>Gold-and-purple button looks for any Button.</summary>
    public static void StyleButton(Button b, int content = 4)
    {
        b.AddThemeStyleboxOverride("normal", Box(Skin.Button, content));
        b.AddThemeStyleboxOverride("hover", Box(Skin.ButtonHover, content));
        b.AddThemeStyleboxOverride("pressed", Box(Skin.ButtonPressed, content));
        b.AddThemeStyleboxOverride("disabled", Box(Skin.ButtonDisabled, content));
        b.AddThemeStyleboxOverride("focus", Box(Skin.ButtonHover, content));
        b.AddThemeColorOverride("font_color", Text);
        b.AddThemeColorOverride("font_hover_color", Gold);
        b.AddThemeColorOverride("font_pressed_color", Gold);
        b.AddThemeColorOverride("font_focus_color", Gold);
        b.AddThemeColorOverride("font_disabled_color", Dim);
    }

    /// <summary>A panel with the skin, placed absolutely.</summary>
    public static Panel Panel(Node parent, Vector2 pos, Vector2 size, Skin skin = Skin.Panel)
    {
        var p = new Panel { Position = pos, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", Box(skin));
        parent.AddChild(p);
        return p;
    }

    static AtlasTexture _gem;

    /// <summary>The loose violet gem set into panel tops and dividers.</summary>
    public static AtlasTexture GemTexture => _gem ??= new AtlasTexture { Atlas = Art.Tex("ui"), Region = new Rect2(96, 48, 8, 8) };

    /// <summary>A gem centred on a point (crowns a panel's top edge).</summary>
    public static TextureRect Gem(Node parent, Vector2 center)
    {
        var g = new TextureRect { Texture = GemTexture, Position = center - new Vector2(4, 4), Size = new Vector2(8, 8), MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(g);
        return g;
    }

    /// <summary>A gold rule with a gem in the middle.</summary>
    public static Control Divider(Node parent, Vector2 pos, float width)
    {
        var root = new Control { Position = pos, Size = new Vector2(width, 8), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(new NinePatchRect
        {
            Texture = Art.Tex("ui"), RegionRect = Cell(Skin.Line).r, PatchMarginLeft = 20, PatchMarginRight = 20,
            Position = new Vector2(0, 1), Size = new Vector2(width, 5), MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        Gem(root, new Vector2(Mathf.Round(width / 2), 4));
        parent.AddChild(root);
        return root;
    }

    /// <summary>A purple ribbon with gold edges behind a title.</summary>
    public static Panel Banner(Node parent, Vector2 pos, Vector2 size) => Panel(parent, pos, size, Skin.Banner);

    /// <summary>
    /// A bordered section inside a screen: a dark inset frame with a gold title and a rule under it, so
    /// neighbouring groups read as separate boxes. Returns the frame; children go at local coordinates.
    /// </summary>
    public static Panel Section(Node parent, Vector2 pos, Vector2 size, string title = null)
    {
        var p = Panel(parent, pos, size, Skin.Tooltip);
        if (title == null) return p;
        var l = Art.MakeLabel(8, Gold);
        l.Text = title;
        l.Position = new Vector2(8, 5);
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        p.AddChild(l);
        p.AddChild(new ColorRect { Position = new Vector2(6, 17), Size = new Vector2(size.X - 12, 1), Color = new Color(GoldDeep, 0.8f), MouseFilter = Control.MouseFilterEnum.Ignore });
        return p;
    }

    /// <summary>A faint band behind every other row of a list, so long rows stay easy to follow.</summary>
    public static ColorRect Stripe(Node parent, Vector2 pos, Vector2 size, bool odd)
    {
        var r = new ColorRect { Position = pos, Size = size, Color = odd ? new Color(1, 1, 1, 0.055f) : new Color(0, 0, 0, 0.18f), MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(r);
        return r;
    }

    /// <summary>For custom-drawn screens: the Section look (inset frame, gold title, rule).</summary>
    public static void DrawSection(CanvasItem ci, Rect2 r, string title = null)
    {
        Draw(ci, Skin.Tooltip, r);
        if (title == null) return;
        ci.DrawString(Art.UiFont, r.Position + new Vector2(8, 13), title, HorizontalAlignment.Left, -1, 8, Gold);
        ci.DrawRect(new Rect2(r.Position + new Vector2(6, 17), new Vector2(r.Size.X - 12, 1)), new Color(GoldDeep, 0.8f));
    }

    /// <summary>For custom-drawn screens: draws a frame into a rectangle.</summary>
    public static void Draw(CanvasItem ci, Skin s, Rect2 r) => ci.DrawStyleBox(Box(s), r);
}
