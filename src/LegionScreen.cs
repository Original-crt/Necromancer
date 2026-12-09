using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// The legion menu (L): your roster of shades on the left (scroll with the wheel), and a formation grid with the
/// necromancer in the middle on the right. Click a shade that is out to dismiss it;
/// right-click it twice to release it for good. Drag a shade onto the grid to give its kind a place (tanks in
/// front, archers behind); drag a placed slot to move it, off the grid or right-click to remove it. Three presets;
/// the active one is what F summons and where shades stand. When storage is full and a new shade was reaped, the
/// screen opens in release mode: release one to make room, or Esc to let the new one go.
/// </summary>
public partial class LegionScreen : Control
{
    public Main Game;

    const int Cols = 11, Rows = 9, Cell = 20;
    static readonly Vector2 PanelPos = new(84, 18), PanelSize = new(472, 328);
    // Two bordered sections: the roster on the left, the formation on the right.
    static readonly Rect2 RosterBox = new(96, 56, 198, 246), FormBox = new(300, 56, 244, 246);
    static readonly Vector2 GridPos = new(312, 86);
    const float ListX = 102, ListY = 80, RowH = 21, ListW = 178;
    const int VisibleRows = 10;
    static readonly Rect2[] Tabs = { new(396, 32, 44, 18), new(442, 32, 44, 18), new(488, 32, 44, 18) };
    static readonly Rect2 ClearButton = new(472, 277, 64, 18);
    static readonly Color Text = Ui.Text, Muted = Ui.Muted, Accent = Ui.Violet, Gold = Ui.Gold,
        Shadow = new(0.72f, 0.58f, 1f), GridLine = new(0.94f, 0.78f, 0.38f, 0.07f);

    // Drag state: a shade picked from the roster, or an existing slot being moved.
    EnemyKind? _dragKind;
    Shade _pressed;            // roster row the left button went down on
    Vector2 _pressAt;
    FormationSlot _dragSlot;
    Vector2 _mouse;
    int _scroll;
    Shade _releaseArmed;       // right-clicked once: a second right-click releases it

    /// <summary>A freshly reaped shade waiting for room in a full storage.</summary>
    public Shade PendingShade;

    RunState Run => Game.Run;
    List<FormationSlot> Formation => Run.Formation;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(640, 360);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    public void Open()
    {
        Visible = true;
        _dragKind = null;
        _dragSlot = null;
        _pressed = null;
        _releaseArmed = null;
        _scroll = Mathf.Clamp(_scroll, 0, MaxScroll);
        QueueRedraw();
    }

    public void Close()
    {
        Visible = false;
        Game.Current?.ReassignSlots();
    }

    public void SelectPreset(int i)
    {
        Run.ActivePreset = Mathf.Clamp(i, 0, RunState.PresetCount - 1);
        Game.Current?.ReassignSlots();
        QueueRedraw();
    }

    public static Vector2I Center => new(Cols / 2, Rows / 2);

    /// <summary>Puts a soul kind at a cell (relative to the necromancer). False if the cell is taken or the legion is full.</summary>
    public bool Place(EnemyKind kind, Vector2I cell)
    {
        if (!InGrid(cell) || cell == Vector2I.Zero || Formation.Any(s => s.Cell == cell)) return false;
        if (Formation.Count >= Run.ActiveCap) { Game.Hud.Banner("The formation is as large as your legion", 1.2f); return false; }
        Formation.Add(new FormationSlot(kind, cell));
        return true;
    }

    public bool Move(FormationSlot slot, Vector2I cell)
    {
        if (!InGrid(cell) || cell == Vector2I.Zero || Formation.Any(s => s != slot && s.Cell == cell)) return false;
        int i = Formation.IndexOf(slot);
        if (i < 0) return false;
        var moved = slot with { Cell = cell };
        Formation[i] = moved;
        foreach (var m in Game.Current?.Minions ?? new List<Minion>())
            if (m.Slot == slot) m.Slot = moved;
        return true;
    }

    public void Remove(FormationSlot slot)
    {
        Formation.Remove(slot);
        foreach (var m in Game.Current?.Minions ?? new List<Minion>())
            if (m.Slot == slot) m.Slot = null;
    }

    static bool InGrid(Vector2I cell) => Mathf.Abs(cell.X) <= Cols / 2 && Mathf.Abs(cell.Y) <= Rows / 2;

    static Rect2 CellRect(Vector2I cell) =>
        new(GridPos + new Vector2((cell.X + Cols / 2) * Cell, (cell.Y + Rows / 2) * Cell), new Vector2(Cell, Cell));

    static Vector2I? CellAt(Vector2 p)
    {
        var local = p - GridPos;
        if (local.X < 0 || local.Y < 0 || local.X >= Cols * Cell || local.Y >= Rows * Cell) return null;
        return new Vector2I((int)(local.X / Cell) - Cols / 2, (int)(local.Y / Cell) - Rows / 2);
    }

    /// <summary>The roster in display order: by name, then highest level first.</summary>
    public List<Shade> Roster => Run.Shades.OrderBy(s => s.Title, System.StringComparer.OrdinalIgnoreCase)
        .ThenByDescending(s => s.Level).ThenByDescending(s => s.Xp).ThenBy(s => s.Id).ToList();

    int MaxScroll => Mathf.Max(0, Run.Shades.Count - VisibleRows);

    Shade ShadeAtList(Vector2 p)
    {
        var list = Roster;
        if (p.X < ListX || p.X > ListX + ListW || p.Y < ListY) return null;
        int i = (int)((p.Y - ListY) / RowH);
        if (i >= VisibleRows) return null;
        i += _scroll;
        return i >= 0 && i < list.Count ? list[i] : null;
    }

    /// <summary>Clicking a shade: dismiss it if out (F raises the legion; there is no one-by-one summoning).</summary>
    public void Activate(Shade s)
    {
        var area = Game.Current;
        if (area == null) return;
        if (s.State != ShadeState.Active) return;
        var m = area.Minions.FirstOrDefault(m => m.Shade == s);
        if (m != null) area.Dismiss(m);
        else s.State = ShadeState.Stored;
    }

    /// <summary>Releases a shade for good; in release mode, the waiting shade takes its place.</summary>
    public void ReleaseShade(Shade s)
    {
        Game.Current?.Release(s);
        _releaseArmed = null;
        if (PendingShade != null && !Run.StorageFull)
        {
            var kept = PendingShade;
            PendingShade = null;
            Run.AddShade(kept);
            Game.Hud.Banner($"{s.Title} released. {kept.Title} joins your legion", 2f);
            Game.CloseLegion();
            return;
        }
        Game.Hud.Banner($"{s.Title} is released", 1.2f);
        _scroll = Mathf.Clamp(_scroll, 0, MaxScroll);   // the roster stays open, so a bunch can be released in a row
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseMotion mm)
        {
            _mouse = mm.Position;
            if (_dragKind != null || _dragSlot != null) QueueRedraw();
        }
        else if (ev is InputEventMouseButton mb)
        {
            _mouse = mb.Position;
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                for (int i = 0; i < Tabs.Length; i++)
                    if (Tabs[i].HasPoint(_mouse)) { SelectPreset(i); return; }
                if (ClearButton.HasPoint(_mouse))
                {
                    foreach (var s in Formation.ToList()) Remove(s);
                    QueueRedraw();
                    return;
                }
                if (CellAt(_mouse) is Vector2I c && Formation.FirstOrDefault(s => s.Cell == c) is { } slot) _dragSlot = slot;
                else if (ShadeAtList(_mouse) is { } sh)
                {
                    _pressed = sh;
                    _pressAt = _mouse;
                    _dragKind = sh.Kind;
                }
                _releaseArmed = null;
            }
            else if (mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
            {
                var cell = CellAt(_mouse);
                if (_dragSlot != null)
                {
                    if (cell is Vector2I c) Move(_dragSlot, c);
                    else Remove(_dragSlot); // dropped off the grid
                }
                else if (_dragKind is EnemyKind k && cell is Vector2I c2) Place(k, c2);
                else if (_pressed != null && _mouse.DistanceTo(_pressAt) < 4 && ShadeAtList(_mouse) == _pressed) Activate(_pressed);
                _dragKind = null;
                _dragSlot = null;
                _pressed = null;
            }
            else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                if (CellAt(_mouse) is Vector2I rc && Formation.FirstOrDefault(s => s.Cell == rc) is { } victim) Remove(victim);
                else if (ShadeAtList(_mouse) is { } sh)
                {
                    if (_releaseArmed == sh) ReleaseShade(sh);
                    else _releaseArmed = sh;
                }
            }
            else if (mb.Pressed && (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
                _scroll = Mathf.Clamp(_scroll + (mb.ButtonIndex == MouseButton.WheelDown ? 1 : -1), 0, MaxScroll);
            QueueRedraw();
            AcceptEvent();
        }
    }

    float _redraw;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if ((_redraw -= (float)delta) <= 0) { _redraw = 0.25f; QueueRedraw(); } // mana costs and XP change as you play
        for (int i = 0; i < RunState.PresetCount; i++)
            if (Input.IsActionJustPressed($"pick{i + 1}")) SelectPreset(i);
    }

    void Str(string s, Vector2 pos, Color c, int size = 8, HorizontalAlignment align = HorizontalAlignment.Left, float width = -1) =>
        DrawString(Art.UiFont, pos + new Vector2(0, size), s, align, width, size, c);

    static string Clip(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + ".";

    void DrawSoul(EnemyKind k, Rect2 r, float alpha = 1)
    {
        var tex = Game.Hud.SoulPicture(k);
        var size = tex.GetSize();
        float scale = Mathf.Min(1, Mathf.Min(r.Size.X / size.X, r.Size.Y / size.Y));
        var s = (size * scale).Floor();
        DrawTextureRect(tex, new Rect2((r.Position + (r.Size - s) / 2).Floor(), s), false, new Color(Shadow, alpha));
    }

    public override void _Draw()
    {
        if (Run == null) return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.8f)); // hide the HUD underneath
        DrawRect(new Rect2(PanelPos + new Vector2(2, 3), PanelSize), new Color(0, 0, 0, 0.45f));
        Ui.Draw(this, Skin.Panel, new Rect2(PanelPos, PanelSize));
        DrawTextureRect(Ui.GemTexture, new Rect2(PanelPos + new Vector2(PanelSize.X / 2 - 4, -2), new Vector2(8, 8)), false);

        Ui.Draw(this, Skin.Banner, new Rect2(PanelPos + new Vector2(12, 12), new Vector2(76, 24)));
        Str("LEGION", PanelPos + new Vector2(13, 16), new Color(0.2f, 0.08f, 0.32f), 16, HorizontalAlignment.Center, 76);
        Str("LEGION", PanelPos + new Vector2(12, 15), Gold, 16, HorizontalAlignment.Center, 76);
        int alive = Game.Current?.LegionOut ?? 0;
        Str($"{alive}/{Run.ActiveCap} out      mana {Mathf.FloorToInt(Run.Mana)}",
            PanelPos + new Vector2(96, 21), Muted);
        for (int i = 0; i < Tabs.Length; i++)
        {
            bool on = i == Run.ActivePreset;
            bool hot = Tabs[i].HasPoint(_mouse);
            Ui.Draw(this, on ? Skin.ButtonPressed : hot ? Skin.ButtonHover : Skin.Button, Tabs[i]);
            Str($"{i + 1}  ({Run.Presets[i].Count})", Tabs[i].Position + new Vector2(0, 5), on ? Gold : hot ? Gold : Text, 8, HorizontalAlignment.Center, Tabs[i].Size.X);
        }
        Ui.DrawSection(this, RosterBox, PendingShade == null ? $"SHADOWS  {Run.Shades.Count}/{Run.StorageCap}" : null);
        Ui.DrawSection(this, FormBox, $"FORMATION  {Run.ActivePreset + 1}");

        // The roster.
        if (PendingShade != null)
        {
            var warn = new Rect2(RosterBox.Position + new Vector2(2, 2), new Vector2(RosterBox.Size.X - 4, 22));
            Ui.Draw(this, Skin.Tooltip, warn);
            DrawRect(warn.Grow(-4), new Color(0.4f, 0.06f, 0.12f, 0.6f));
            Str($"Storage full! Keep {PendingShade.Title} (Lv {PendingShade.Level})?", warn.Position + new Vector2(5, 2), Text);
            Str("Release one (right-click twice), or Esc", warn.Position + new Vector2(5, 11), new Color("ffb0b0"));
        }
        else
        {
            Str("RMB twice: release", RosterBox.Position + new Vector2(0, 5), Ui.Dim, 8, HorizontalAlignment.Right, RosterBox.Size.X - 8);
        }
        var list = Roster;
        for (int r = 0; r < VisibleRows && r + _scroll < list.Count; r++)
        {
            var sh = list[r + _scroll];
            float y = ListY + r * RowH;
            var row = new Rect2(ListX - 2, y - 1, ListW + 4, RowH);
            DrawRect(row, r % 2 == 0 ? new Color(1, 1, 1, 0.045f) : new Color(0, 0, 0, 0.2f));
            if (sh == _releaseArmed) DrawRect(row, new Color(0.5f, 0.1f, 0.12f, 0.6f));
            else if (row.HasPoint(_mouse) && _dragSlot == null) DrawRect(row, new Color(0.7f, 0.55f, 0.94f, 0.1f));
            var icon = new Rect2(ListX, y - 1, 20, 20);
            Ui.Draw(this, sh.State == ShadeState.Active ? Skin.SlotHot : Skin.Slot, icon);
            DrawSoul(sh.Kind, icon.Grow(-3), 1f);
            var nameCol = sh.Unique ? Gold : Text;
            Str(Clip(sh.Title, 15), new Vector2(ListX + 24, y + 1), nameCol);
            Str($"Lv {sh.Level}  {sh.RankName}", new Vector2(ListX + 24, y + 10), Muted);
            string state; Color sc;
            if (sh == _releaseArmed) { state = "release?"; sc = new Color("ff7b7b"); }
            else switch (sh.State)
            {
                case ShadeState.Active: state = "out"; sc = Accent; break;
                default: state = $"{(int)sh.SummonCost(Run)} mana"; sc = Ui.Mana; break;
            }
            Str(state, new Vector2(ListX + ListW - 64, y + 1), sc, 8, HorizontalAlignment.Right, 62);
            // XP toward the next level.
            float f = sh.XpToNext > 0 ? Mathf.Clamp((float)sh.Xp / sh.XpToNext, 0, 1) : 0;
            DrawRect(new Rect2(ListX + 24, y + RowH - 3, 90, 1), new Color(1, 1, 1, 0.08f));
            DrawRect(new Rect2(ListX + 24, y + RowH - 3, 90 * f, 1), Gold);
        }
        if (list.Count > VisibleRows)
        {
            float h = VisibleRows * RowH;
            float th = Mathf.Max(10, h * VisibleRows / list.Count);
            float ty = ListY + (h - th) * _scroll / Mathf.Max(1, MaxScroll);
            DrawRect(new Rect2(ListX + ListW + 2, ListY, 3, h), Ui.Ink);
            DrawRect(new Rect2(ListX + ListW + 2, ty, 3, th), Ui.GoldMid);
        }
        if (list.Count == 0)
        {
            Str("No shadows yet.", new Vector2(ListX, ListY + 4), Muted);
            Str("Right-click a fresh body to reap it.", new Vector2(ListX, ListY + 18), Muted);
        }

        // Formation grid, set in a gold frame.
        var gridRect = new Rect2(GridPos, new Vector2(Cols * Cell, Rows * Cell));
        DrawRect(gridRect.Grow(1), new Color(Ui.GoldDeep, 0.9f), false, 1);
        DrawRect(gridRect, new Color(0.04f, 0.025f, 0.07f));
        for (int x = 1; x < Cols; x++) DrawLine(GridPos + new Vector2(x * Cell, 0), GridPos + new Vector2(x * Cell, Rows * Cell), GridLine);
        for (int y = 1; y < Rows; y++) DrawLine(GridPos + new Vector2(0, y * Cell), GridPos + new Vector2(Cols * Cell, y * Cell), GridLine);
        Str("front", GridPos + new Vector2(0, -12), Muted, 8, HorizontalAlignment.Center, Cols * Cell);
        DrawColoredPolygon(new[] { GridPos + new Vector2(Cols * Cell / 2f - 18, -4), GridPos + new Vector2(Cols * Cell / 2f - 12, -4), GridPos + new Vector2(Cols * Cell / 2f - 15, -8) }, Gold);
        DrawColoredPolygon(new[] { GridPos + new Vector2(Cols * Cell / 2f + 12, -4), GridPos + new Vector2(Cols * Cell / 2f + 18, -4), GridPos + new Vector2(Cols * Cell / 2f + 15, -8) }, Gold);

        var me = CellRect(Vector2I.Zero);
        DrawRect(me, new Color(0.94f, 0.78f, 0.38f, 0.16f));
        DrawRect(me, new Color(Gold, 0.6f), false, 1);
        DrawTextureRectRegion(Art.Tex("necro_anim"), new Rect2(me.Position + new Vector2(2, 2), new Vector2(16, 16)), new Rect2(0, 0, 16, 16));
        foreach (var slot in Formation)
        {
            if (slot == _dragSlot) continue;
            var r = CellRect(slot.Cell);
            bool out_ = Game.Current?.Minions.Any(m => m.Slot == slot) ?? false;
            DrawRect(r.Grow(-1), out_ ? new Color(0.71f, 0.55f, 0.94f, 0.26f) : new Color(1, 1, 1, 0.04f));
            DrawSoul(slot.Kind, r.Grow(-2), Run.SoulCount(slot.Kind) > 0 || out_ ? 1 : 0.4f);
        }
        if (CellAt(_mouse) is Vector2I hover && (_dragKind != null || _dragSlot != null))
            DrawRect(CellRect(hover), Gold, false, 1);
        if (_dragKind is EnemyKind dk) DrawSoul(dk, new Rect2(_mouse - new Vector2(9, 9), new Vector2(18, 18)), 0.85f);
        if (_dragSlot != null) DrawSoul(_dragSlot.Kind, new Rect2(_mouse - new Vector2(9, 9), new Vector2(18, 18)), 0.85f);

        Str($"{Formation.Count}/{Run.ActiveCap} places", new Vector2(GridPos.X, ClearButton.Position.Y + 5), Muted);
        bool clearHot = ClearButton.HasPoint(_mouse);
        Ui.Draw(this, clearHot ? Skin.ButtonHover : Skin.Button, ClearButton);
        Str("Clear", ClearButton.Position + new Vector2(0, 5), clearHot ? Gold : Text, 8, HorizontalAlignment.Center, ClearButton.Size.X);

        Str("Drag to place.  RMB: remove.  1-3 preset.  F summon.  X recall.  L close",
            new Vector2(PanelPos.X, PanelPos.Y + PanelSize.Y - 22), Ui.Dim, 8, HorizontalAlignment.Center, PanelSize.X);
    }
}
