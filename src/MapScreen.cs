using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// The world map (M): an aged parchment chart of the land around you with every village, dungeon (coloured by how
/// dangerous it is for you, with its level) and Sunspire marked, plus where the Dawnblade is.
/// The sheet, border, ribbon and legend are painted once; the chart itself is repainted each time the map opens,
/// into the same image and texture.
/// </summary>
public partial class MapScreen : Control
{
    public Main Game;
    const int W = 568, H = 262;
    /// <summary>Zoom levels, in tiles per map pixel.</summary>
    public static readonly int[] Zooms = { 1, 2, 3, 5 };
    public const int DefaultZoom = 1;
    public int Zoom { get; private set; } = DefaultZoom;
    int Step => Zooms[Zoom];
    static readonly Vector2I MapPos = new(36, 30);
    static readonly Rect2I Sheet = new(20, 4, 600, 352);
    static readonly Color InkText = new("3a2818"), MutedText = new("6e5638"), PlayerColor = new("b57cff"), DawnColor = new("ffd75a"), BossColor = new("e04848");

    TextureRect _map, _ring;
    Label _title, _where, _zoomLabel;
    MapCanvas _canvas;
    Image _img;
    ImageTexture _tex;
    readonly List<Label> _tags = new();
    double _time;

    /// <summary>How many places were marked the last time the map was drawn.</summary>
    public int IconCount;

    static Label InkLabel(string text, Color c)
    {
        var l = Art.MakeLabel(8, c);
        l.Text = text;
        l.AddThemeConstantOverride("outline_size", 0);
        l.MouseFilter = MouseFilterEnum.Ignore;
        return l;
    }

    static float TextWidth(string text) => Art.UiFont?.GetStringSize(text, HorizontalAlignment.Left, -1, 8).X ?? text.Length * 5.2f;

    public override void _Ready()
    {
        Size = new Vector2(640, 360);
        Visible = false;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(new ColorRect { Size = Size, Color = new Color(0.02f, 0.01f, 0.03f, 0.72f), MouseFilter = MouseFilterEnum.Stop });

        // the sheet: parchment, chart border, the map's frame, the title ribbon and the legend icons
        var sheet = new MapCanvas(640, 360);
        MapArt.PaintSheet(sheet, Sheet);
        MapArt.Rect(sheet, MapPos.X - 2, MapPos.Y - 2, W + 4, H + 4, MapArt.Ink);
        MapArt.Rect(sheet, MapPos.X - 1, MapPos.Y - 1, W + 2, H + 2, MapArt.PaperDark.Darkened(0.2f));
        MapArt.PaintRibbon(sheet, 320, 5, 60, 19);

        var labels = new List<Label>();
        float x = MapPos.X + 4;
        int row1 = MapPos.Y + H + 12, rowNew = row1 + 14, row2 = rowNew + 14;
        var neutral = new Color("e6dfc8");
        foreach (var (icon, c, text) in new (MapIcon, Color, string)[]
        {
            (MapIcon.Player, PlayerColor, "You"), (MapIcon.Village, new Color("ffd75a"), "Village"),
            (MapIcon.Catacomb, neutral, "Catacomb"), (MapIcon.Cave, neutral, "Cave"), (MapIcon.Ruins, neutral, "Ruins"),
            (MapIcon.Citadel, new Color("fff2a8"), "Sunspire"), (MapIcon.Sun, DawnColor, "The Dawnblade"), (MapIcon.Skull, BossColor, "World boss"),
        })
        {
            MapIcons.Draw(sheet, new Vector2I((int)x + 4, row1), icon, c, true);
            var l = InkLabel(text, InkText);
            l.Position = new Vector2(x + 11, row1 - 6);
            labels.Add(l);
            x += 22 + TextWidth(text);
        }
        // The newer kinds of dungeon and fortresses each have their own mark.
        x = MapPos.X + 4;
        foreach (var (icon, text) in new (MapIcon, string)[]
        {
            (MapIcon.IceCave, "Ice cave"), (MapIcon.Pyramid, "Pyramid"), (MapIcon.Forge, "Magma forge"), (MapIcon.Fungal, "Fungal grotto"),
            (MapIcon.Clockwork, "Clockwork vault"), (MapIcon.Abbey, "Haunted abbey"), (MapIcon.Fortress, "Fortress"),
        })
        {
            MapIcons.Draw(sheet, new Vector2I((int)x + 4, rowNew), icon, icon == MapIcon.Fortress ? new Color("e0705a") : neutral, true);
            var l = InkLabel(text, InkText);
            l.Position = new Vector2(x + 11, rowNew - 6);
            labels.Add(l);
            x += 20 + TextWidth(text);
        }
        x = MapPos.X + 4;
        var lvl = InkLabel("Dungeon level:", MutedText);
        lvl.Position = new Vector2(x, row2 - 6);
        labels.Add(lvl);
        x += TextWidth(lvl.Text) + 8;
        foreach (var (c, text) in new[]
        {
            (DungeonSign.DifficultyColor(3), "deadly"), (DungeonSign.DifficultyColor(1), "hard"),
            (DungeonSign.DifficultyColor(0), "fair"), (DungeonSign.DifficultyColor(-3), "easy or cleared"),
        })
        {
            MapArt.FillRect(sheet, (int)x, row2 - 3, 7, 7, MapArt.Ink);
            MapArt.FillRect(sheet, (int)x + 1, row2 - 2, 5, 5, c);
            var l = InkLabel(text, InkText);
            l.Position = new Vector2(x + 10, row2 - 6);
            labels.Add(l);
            x += 18 + TextWidth(text);
        }
        var hint = InkLabel("Wheel / + -  zoom    M / Esc  close", MutedText);
        hint.Position = new Vector2(MapPos.X + W - 4 - TextWidth(hint.Text), row2 - 6);
        labels.Add(hint);

        AddChild(new TextureRect { Texture = ImageTexture.CreateFromImage(sheet.ToImage()), Size = Size, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore });
        foreach (var l in labels) AddChild(l);

        _title = Art.MakeLabel(16, MapArt.Title);
        _title.Text = "The World";
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.Position = new Vector2(260, 4);
        _title.Size = new Vector2(120, 18);
        AddChild(_title);
        _where = InkLabel("", MutedText);
        _where.Position = new Vector2(MapPos.X, 14);
        AddChild(_where);
        _zoomLabel = InkLabel("", MutedText);
        _zoomLabel.Position = new Vector2(MapPos.X + W - 50, 14);
        AddChild(_zoomLabel);

        _canvas = new MapCanvas(W, H);
        _map = new TextureRect
        {
            Position = MapPos, Size = new Vector2(W, H), StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_map);

        // A pulsing ring on the ground under the player's pin.
        var ring = new MapCanvas(15, 7);
        for (int y = 0; y < 7; y++)
            for (int rx = 0; rx < 15; rx++)
            {
                float dx = (rx - 7) / 7f, dy = (y - 3) / 3f, d = dx * dx + dy * dy;
                if (d <= 1.15f && d >= 0.45f) ring.Set(rx, y, d > 0.8f ? MapArt.Ink : PlayerColor);
            }
        _ring = new TextureRect { Texture = ImageTexture.CreateFromImage(ring.ToImage()), Size = new Vector2(15, 7), TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore };
        _ring.Position = MapPos + new Vector2(W / 2 - 7, H / 2 - 3);
        AddChild(_ring);
    }

    /// <summary>The chart's top-left tile, snapped to whole map pixels so a chart can be reused after a move.</summary>
    Vector2I OriginFor(Vector2I center)
    {
        var o = center - new Vector2I(W / 2, H / 2) * Step;
        return new Vector2I(Mathf.FloorToInt(o.X / (float)Step) * Step, Mathf.FloorToInt(o.Y / (float)Step) * Step);
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            // Quietly chart the land while the map is closed, a millisecond and a half a frame, so M opens at once.
            var area = Game?.Current;
            if (area != null && IsInstanceValid(area) && Game.Player != null && IsInstanceValid(Game.Player) && !GetTree().Paused)
                MapArt.Prefetch(area.Gen, OriginFor(Area.ToTile(area.OverworldPos)), Step, W, H, 1500);
            return;
        }
        _time += delta;
        _ring.Modulate = new Color(1, 1, 1, 0.25f + 0.75f * Mathf.Abs(Mathf.Sin((float)_time * 3f)));
    }

    public void Open()
    {
        Visible = true;
        _time = 0;
        Build();
    }

    public void Close() => Visible = false;

    /// <summary>Zooms the chart in (negative) or out (positive) by whole steps and redraws it.</summary>
    public void ZoomBy(int steps)
    {
        int z = Mathf.Clamp(Zoom + steps, 0, Zooms.Length - 1);
        if (z == Zoom) return;
        Zoom = z;
        if (Visible) Build();
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventMouseButton { Pressed: true } mb && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            ZoomBy(mb.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey { Pressed: true, Echo: false } k && k.Keycode is Key.Equal or Key.Plus or Key.KpAdd or Key.Minus or Key.KpSubtract)
        {
            ZoomBy(k.Keycode is Key.Minus or Key.KpSubtract ? 1 : -1);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>A soft clearing of light paper behind an important marker, so it reads over forest and water.</summary>
    void Halo(Vector2I c, int r)
    {
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y) / r;
                if (d < 1) _canvas.Blend(c.X + x, c.Y + y, MapArt.PaperLight, 0.75f * (1 - d * d));
            }
    }

    Label Tag(int i)
    {
        while (_tags.Count <= i)
        {
            var l = Art.MakeLabel(8, Colors.White);
            l.MouseFilter = MouseFilterEnum.Ignore;
            AddChild(l);
            MoveChild(l, _ring.GetIndex());
            _tags.Add(l);
        }
        _tags[i].Visible = true;
        return _tags[i];
    }

    void Build()
    {
        IconCount = 0;
        var area = Game.Current;
        var run = Game.Run;
        var center = Area.ToTile(area.OverworldPos);
        _where.Text = WorldGen.IsPocket(Area.ToTile(Game.Player.Position)) ? $"You are in {area.CurrentStructure?.Name}" : "";
        var origin = OriginFor(center);
        var me = (center - origin) / Step;
        MapArt.PaintWorld(_canvas, area.Gen, origin, Step);

        int tags = 0;
        _zoomLabel.Text = $"Zoom {Zooms.Length - Zoom}/{Zooms.Length}";
        var structures = area.Gen.StructuresNear(center, 2 + 3 * Step).Where(s => s.Kind != StructureKind.Dungeon).ToList();
        foreach (var s in structures)
        {
            var p = (s.Center - origin) / Step;
            if (p.X < 6 || p.Y < 6 || p.X >= W - 6 || p.Y >= H - 6) continue;
            var col = MapIcons.ColorFor(s, run.Level);
            MapIcons.Draw(_canvas, p, MapIcons.For(s), col, true);
            IconCount++;
            if (s.Kind == StructureKind.Crypt)
            {
                var l = Tag(tags++);
                l.AddThemeColorOverride("font_color", col);
                l.Text = s.Cleared ? "-" : s.Level.ToString();
                l.Position = MapPos + new Vector2(p.X + 6, p.Y - 7);
            }
            else if (s.Kind == StructureKind.Citadel)
            {
                var l = Tag(tags++);
                l.AddThemeColorOverride("font_color", col);
                l.Text = "Sunspire";
                l.Position = MapPos + new Vector2(p.X - TextWidth("Sunspire") / 2, p.Y + 5);
            }
        }
        // The world bosses' lairs (grey once slain).
        foreach (var site in area.BossSites)
        {
            var p = (site.Tile - origin) / Step;
            if (p.X < 6 || p.Y < 6 || p.X >= W - 6 || p.Y >= H - 6) continue;
            bool slain = run.Boss(site.Kind).Slain;
            var col = slain ? new Color("8a8478") : BossColor;
            Halo(p, 6);
            MapIcons.Draw(_canvas, p, MapIcon.Skull, col, true);
            IconCount++;
            var l = Tag(tags++);
            l.AddThemeColorOverride("font_color", col);
            l.Text = slain ? $"{Hud.KindName(site.Kind)} (slain)" : $"{Hud.KindName(site.Kind)} {site.Level}";
            l.Position = MapPos + new Vector2(p.X - TextWidth(l.Text) / 2, p.Y + 5);
        }
        for (int i = tags; i < _tags.Count; i++) _tags[i].Visible = false;

        // The Dawnblade: on the map if he is within it, otherwise at the edge with an arrow pointing to him.
        var champ = (area.ChampionPos / Tiles.Size - (Vector2)origin) / Step;
        var cp = new Vector2I(Mathf.Clamp((int)champ.X, 9, W - 10), Mathf.Clamp((int)champ.Y, 9, H - 10));
        if (cp != new Vector2I((int)champ.X, (int)champ.Y))
        {
            var dir = (champ - (Vector2)cp).Normalized();
            var tip = (Vector2)cp + new Vector2(0.5f, 0.5f) + dir * 9;
            var perp = new Vector2(-dir.Y, dir.X);
            var b = (Vector2)cp + new Vector2(0.5f, 0.5f) + dir * 5;
            MapArt.FillTri(_canvas, tip + dir, b + perp * 3.5f - dir, b - perp * 3.5f - dir, MapArt.Ink);
            MapArt.FillTri(_canvas, tip, b + perp * 2.5f, b - perp * 2.5f, DawnColor);
        }
        Halo(cp, 8);
        MapIcons.Draw(_canvas, cp, MapIcon.Sun, DawnColor, true);
        Halo(me - new Vector2I(0, 3), 9);
        MapIcons.Draw(_canvas, me - new Vector2I(0, 4), MapIcon.Player, PlayerColor, true);
        _ring.Position = MapPos + me - new Vector2I(7, 3);

        if (_img == null)
        {
            _img = _canvas.ToImage();
            _tex = ImageTexture.CreateFromImage(_img);
            _map.Texture = _tex;
        }
        else
        {
            _img.SetData(W, H, false, Image.Format.Rgba8, _canvas.D);
            _tex.Update(_img);
        }
    }
}
