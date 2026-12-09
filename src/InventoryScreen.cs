using System;
using System.Collections.Generic;
using Godot;

namespace Necromancer;

/// <summary>
/// The inventory (I or Tab): four equipment slots (robe, staff, spellbook, mask), a bag for finds, and the
/// stat sheet where level-up points are spent. Click a bag item to equip it, click an equipped item to
/// take it off, right-click a bag item to salvage it for gold.
/// </summary>
public partial class InventoryScreen : Control
{
    public Main Game;

    readonly List<Button> _equipButtons = new(), _bagButtons = new();
    readonly List<TextureRect> _equipIcons = new(), _bagIcons = new();
    readonly Dictionary<Stat, Label> _statValues = new();
    readonly Dictionary<Stat, PlusButton> _statPlus = new();
    Label _points, _details, _summary;
    // The hover tooltip: icon, name, rarity, stats, powers and flavour, sized to fit its text.
    PanelContainer _tip;
    TextureRect _tipIcon;
    Label _tipName, _tipKind, _tipStats, _tipPowers, _tipFlavor, _tipNote;
    Item _hover;

    RunState Run => Game.Run;

    // Layout: three bordered sections. GEAR (equipped + bag) top left, ITEM (details of the hovered item)
    // under it, STATS (level-up points) on the right. The item details have their own box, so nothing
    // floats over the stat sheet.
    static readonly Vector2 GearPos = new(36, 22), GearSize = new(290, 170);
    static readonly Vector2 ItemPos = new(36, 196), ItemSize = new(290, 126);
    static readonly Vector2 StatPos = new(332, 22), StatSize = new(272, 300);

    public override void _Ready()
    {
        Size = new Vector2(640, 360);
        Visible = false;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(new ColorRect { Size = Size, Color = new Color(0, 0, 0, 0.6f), MouseFilter = MouseFilterEnum.Stop });
        Ui.Panel(this, new Vector2(26, 10), new Vector2(588, 340));
        Ui.Gem(this, new Vector2(320, 11));

        Ui.Section(this, GearPos, GearSize, "EQUIPPED");
        string[] slotNames = { "Robe", "Staff", "Book", "Mask" };
        float x0 = GearPos.X + (GearSize.X - (4 * 38 + 3 * 22)) / 2;
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var b = Slot(new Vector2(x0 + i * 60, GearPos.Y + 24), out var icon);
            b.Pressed += () => { Run.Unequip((ItemSlot)idx); Refresh(); };
            b.MouseEntered += () => { _hover = Run.Equipped.GetValueOrDefault((ItemSlot)idx); ShowDetails(); };
            _equipButtons.Add(b);
            _equipIcons.Add(icon);
            var l = Text(slotNames[i].ToUpperInvariant(), new Vector2(x0 + i * 60 - 4, GearPos.Y + 64), 8, Ui.Muted);
            l.HorizontalAlignment = HorizontalAlignment.Center;
            l.Size = new Vector2(46, 10);
        }
        AddChild(new ColorRect { Position = GearPos + new Vector2(6, 78), Size = new Vector2(GearSize.X - 12, 1), Color = new Color(Ui.GoldDeep, 0.8f), MouseFilter = MouseFilterEnum.Ignore });
        _bagTitle = Text("BAG", GearPos + new Vector2(8, 82), 8, Ui.Gold);
        for (int i = 0; i < RunState.BagSize; i++)
        {
            int idx = i;
            var b = Slot(new Vector2(x0 + i % 4 * 60, GearPos.Y + 94 + i / 4 * 38), out var icon);
            b.Size = new Vector2(36, 36);
            b.Pressed += () => { if (idx < Run.Bag.Count) Run.Equip(Run.Bag[idx]); Refresh(); };
            b.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && idx < Run.Bag.Count) Salvage(Run.Bag[idx]);
            };
            b.MouseEntered += () => { _hover = idx < Run.Bag.Count ? Run.Bag[idx] : null; ShowDetails(); };
            _bagButtons.Add(b);
            _bagIcons.Add(icon);
        }

        _itemBox = Ui.Section(this, ItemPos, ItemSize, "ITEM");
        _details = Text("", ItemPos + new Vector2(9, 23), 8, Ui.Muted);
        _details.Size = new Vector2(ItemSize.X - 18, 80);
        _details.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        BuildDetails();

        Ui.Section(this, StatPos, StatSize, "STATS");
        _points = Text("", StatPos + new Vector2(60, 5), 8, Ui.Gold);
        _points.HorizontalAlignment = HorizontalAlignment.Right;
        _points.Size = new Vector2(StatSize.X - 68, 10);
        float sx = StatPos.X + 6, sw = StatSize.X - 12;
        float y = StatPos.Y + 22;
        int row = 0;
        foreach (Stat s in Enum.GetValues(typeof(Stat)))
        {
            if (s == Stat.Legion)
            {
                y += 4;
                AddChild(new ColorRect { Position = new Vector2(sx, y), Size = new Vector2(sw, 1), Color = new Color(Ui.GoldDeep, 0.8f), MouseFilter = MouseFilterEnum.Ignore });
                Text("SPECIAL", new Vector2(sx + 4, y + 4), 8, Ui.Violet);
                Text("1 point every 5 levels", new Vector2(sx + 60, y + 4), 8, Ui.Dim);
                y += 18;
                row = 0;
            }
            var stat = s;
            Ui.Stripe(this, new Vector2(sx, y), new Vector2(sw, 18), row++ % 2 == 0);
            Text(RunState.StatName(s), new Vector2(sx + 6, y + 4), 8, RunState.IsSpecial(s) ? Ui.Violet : Ui.Text);
            var value = Text("0", new Vector2(sx + 66, y + 4), 8, Colors.White);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            value.Size = new Vector2(24, 10);
            _statValues[s] = value;
            var plus = new PlusButton { Position = new Vector2(sx + 96, y + 3) };
            plus.Clicked += () => { Run.Spend(stat); Refresh(); };
            AddChild(plus);
            _statPlus[s] = plus;
            Text(RunState.StatHelp(s), new Vector2(sx + 118, y + 4), 8, Ui.Muted);
            y += 18;
        }
        y += 6;
        Ui.Panel(this, new Vector2(sx, y), new Vector2(sw, StatPos.Y + StatSize.Y - 6 - y), Skin.Slot);
        _summary = Text("", new Vector2(sx + 7, y + 6), 8, new Color("d8d0e8"));
        _summary.Size = new Vector2(sw - 14, 40);
        _summary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Text("Click: equip / unequip     Right-click: salvage for gold     I / Tab / Esc: close", new Vector2(40, 327), 8, Ui.Dim);
    }

    Label _bagTitle;
    Panel _itemBox;

    // The details of the hovered item, inside the ITEM section: icon, name, rarity, stats, powers, flavour.
    void BuildDetails()
    {
        _tip = new PanelContainer { Position = ItemPos + new Vector2(6, 21), Visible = false, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        _tip.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _tip.CustomMinimumSize = new Vector2(ItemSize.X - 12, ItemSize.Y - 26);
        _tip.Size = _tip.CustomMinimumSize;
        AddChild(_tip);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 1);
        _tip.AddChild(col);
        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 6);
        col.AddChild(head);
        _tipIcon = new TextureRect
        {
            CustomMinimumSize = new Vector2(24, 24), StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore,
        };
        head.AddChild(_tipIcon);
        var names = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        names.AddThemeConstantOverride("separation", 0);
        head.AddChild(names);
        float w = ItemSize.X - 14;
        Label L(Control parent, Color color, float width)
        {
            var l = Art.MakeLabel(8, color);
            l.MouseFilter = MouseFilterEnum.Ignore;
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.CustomMinimumSize = new Vector2(width, 0);
            parent.AddChild(l);
            return l;
        }
        _tipName = L(names, Colors.White, w - 32);
        _tipKind = L(names, Colors.White, w - 32);
        _tipStats = L(col, new Color("e6dfc8"), w);
        _tipPowers = L(col, new Color("6fb4ff"), w);
        _tipFlavor = L(col, new Color("8a80a0"), w);
        _tipNote = Text("", ItemPos + new Vector2(60, 5), 8, Ui.Gold);
        _tipNote.HorizontalAlignment = HorizontalAlignment.Right;
        _tipNote.Size = new Vector2(ItemSize.X - 68, 10);
    }

    StyleBoxTexture _tipStyle;
    StyleBoxTexture TipStyle => _tipStyle ??= Ui.Make(Skin.Tooltip);

    Label Text(string text, Vector2 pos, int size, Color color)
    {
        var l = Art.MakeLabel(size, color);
        l.Text = text;
        l.Position = pos;
        l.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(l);
        return l;
    }

    Button Slot(Vector2 pos, out TextureRect icon)
    {
        var b = new Button { Position = pos, Size = new Vector2(38, 38), FocusMode = FocusModeEnum.None };
        b.MouseExited += () => { _hover = null; ShowDetails(); };
        AddChild(b);
        icon = new TextureRect
        {
            Position = new Vector2(3, 3), Size = new Vector2(32, 32), StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore,
        };
        b.AddChild(icon);
        return b;
    }

    // Styles and icons are made once and reused: Godot objects dropped on the C# side get finalized late,
    // which can crash the engine at exit.
    // GOD items share one rim whose colour cycles through the rainbow (mutated, never recreated).
    StyleBoxTexture _godBox;
    StyleBoxTexture GodBox => _godBox ??= Ui.Make(Skin.Rim, 4);

    public override void _Process(double delta)
    {
        if (!Visible) return;
        GodBox.ModulateColor = ItemGen.Rainbow();
        if (_tip.Visible && _hover?.Rarity == Rarity.God)
        {
            TipStyle.ModulateColor = ItemGen.Rainbow(0.5f);
            _tipName.AddThemeColorOverride("font_color", ItemGen.Rainbow(0.1f));
            _tipKind.AddThemeColorOverride("font_color", ItemGen.Rainbow(0.25f));
        }
    }

    void StyleSlot(Button b, TextureRect icon, Item item)
    {
        bool god = item?.Rarity == Rarity.God;
        // Empty slots are plain gold; an item rims its slot in its rarity colour.
        b.AddThemeStyleboxOverride("normal", god ? GodBox : item == null ? Ui.Box(Skin.Slot) : Ui.Rim(item.Rarity == Rarity.Common ? Ui.GoldMid : item.Color));
        b.AddThemeStyleboxOverride("hover", Ui.Box(Skin.SlotHot));
        b.AddThemeStyleboxOverride("pressed", Ui.Box(Skin.SlotHot));
        icon.Texture = item != null ? Art.ItemIcon(item.Icon) : null;
        icon.Material = god ? Art.RainbowMaterial : null;
    }

    void Salvage(Item item)
    {
        int gold = Mathf.RoundToInt(Balance.C.SalvageGold * ((int)item.Rarity + 1) * ((int)item.Rarity + 1) * Meta.GoldMult);
        Run.Bag.Remove(item);
        Run.Gold += gold;
        Game.Hud.Banner($"Salvaged {item.Name} for {gold} gold", 1.5f);
        _hover = null;
        Refresh();
    }

    public void Open()
    {
        Visible = true;
        _hover = null;
        Refresh();
    }

    public void Close() => Visible = false;

    /// <summary>Shows an item's details as if hovered (tests and screenshots).</summary>
    public void Inspect(Item item) { _hover = item; ShowDetails(); }

    public void Refresh()
    {
        if (Run == null) return;
        for (int i = 0; i < 4; i++) StyleSlot(_equipButtons[i], _equipIcons[i], Run.Equipped.GetValueOrDefault((ItemSlot)i));
        for (int i = 0; i < RunState.BagSize; i++) StyleSlot(_bagButtons[i], _bagIcons[i], i < Run.Bag.Count ? Run.Bag[i] : null);
        _points.Text = $"POINTS {Run.BasicPoints}    SPECIAL {Run.SpecialPoints}";
        _bagTitle.Text = $"BAG  {Run.Bag.Count}/{RunState.BagSize}";
        foreach (var (s, label) in _statValues)
        {
            int total = Run.StatTotal(s), own = Run.Alloc.GetValueOrDefault(s);
            label.Text = total.ToString();
            label.AddThemeColorOverride("font_color", total > own ? new Color("6fb4ff") : Colors.White);
            _statPlus[s].Disabled = RunState.IsSpecial(s) ? Run.SpecialPoints <= 0 : Run.BasicPoints <= 0;
        }
        _summary.Text = $"HP {Run.MaxHp}    Mana {Run.MaxMana} (+{Run.ManaRegen:0.#}/s)    Speed {Run.MoveSpeed:0}\n" +
                        $"Damage taken {Run.DamageTaken * 100:0}%    Bolt {Run.BoltDamage:0.#} x{Run.BoltCount}    Legion {Run.MaxMinions}" +
                        (Run.Disguised ? "\nDisguised: the living take you for one of their own" : "");
        ShowDetails();
    }

    void ShowDetails()
    {
        _details.Text = "Hover an item to inspect it.\n\nItems come from dungeon chests and boss hoards, in six rarities: " +
                        "Common, Uncommon, Rare, Epic, Legendary and GOD.";
        if (_hover == null || (!Run.Bag.Contains(_hover) && !Run.Equipped.ContainsValue(_hover)))
        {
            _tip.Visible = false;
            _tipNote.Text = "";
            _details.Visible = true;
            _itemBox.AddThemeStyleboxOverride("panel", Ui.Box(Skin.Tooltip));
            return;
        }
        var it = _hover;
        bool god = it.Rarity == Rarity.God;
        _tipIcon.Texture = Art.ItemIcon(it.Icon);
        _tipIcon.Material = god ? Art.RainbowMaterial : null;
        _tipName.Text = it.Name;
        _tipKind.Text = $"{it.RarityName} {it.Slot}";
        foreach (var l in new[] { _tipName, _tipKind }) l.AddThemeColorOverride("font_color", it.Color);
        TipStyle.ModulateColor = god || it.Rarity == Rarity.Common ? Colors.White : Colors.White.Lerp(it.Color, 0.55f);
        _itemBox.AddThemeStyleboxOverride("panel", TipStyle);
        _details.Visible = false;
        _tipStats.Text = string.Join("   ", it.StatLines());
        _tipPowers.Text = string.Join("\n", it.PowerLines());
        _tipPowers.Visible = it.Powers.Count > 0;
        _tipFlavor.Text = $"\"{it.Flavor}\"";
        _tipFlavor.Visible = it.Flavor.Length > 0;
        bool replaces = Run.Bag.Contains(it) && Run.Equipped.ContainsKey(it.Slot);
        _tipNote.Text = replaces ? $"Replaces {Run.Equipped[it.Slot].Name}" : Run.Bag.Contains(it) ? "Click to equip" : "Click to take off";
        _tip.Visible = true;
    }
}
