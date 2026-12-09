using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// All screen-space UI. Layout: the necromancer's panel top-left (portrait, bars, gold / minions / kills),
/// the minimap and the hunt panel top-right (compass to the Dawnblade, who is hunting you), the boss bar
/// top-centre, the ability bar bottom-centre, the place name bottom-left. Overlays: item choices,
/// inventory, world map, dialogue, death screen.
/// </summary>
public partial class Hud : CanvasLayer
{
    public Main Game;

    static readonly Color Ink = Ui.Ink, Text = Ui.Text, Muted = Ui.Muted, GoldText = Ui.Gold;

    ColorRect _hpFill, _manaFill, _xpFill, _miniPlayer, _miniChampion, _bossFill;
    Label _hpText, _manaText, _levelText, _pointsText, _gold, _minions, _kills, _areaLabel, _banner, _prompt, _dialogue;
    Label _compassText, _huntName, _huntTime, _bossName, _deathText, _deathTitle, _choiceTitle;
    TextureRect _pointsIcon, _maskIcon, _minimap;
    Panel _dialoguePanel;
    Control _minimapBox, _bossBar, _choicePanel, _deathPanel;
    CompassArrow _compass;
    readonly List<Button> _choiceButtons = new();
    readonly List<ChoiceCard> _cards = new();
    readonly List<Item> _shownChoices = new();

    /// <summary>The parts of one chest choice card.</summary>
    class ChoiceCard
    {
        public StyleBoxTexture Normal, Hover;
        public TextureRect Icon;
        public Label Key, Name, Kind, Body, Flavor;
    }

    /// <summary>For tests: the icon shown on a chest card (null when hidden).</summary>
    public Texture2D ChoiceIcon(int i) => i < _cards.Count && _choiceButtons[i].Visible ? _cards[i].Icon.Texture : null;
    readonly List<(Control slot, ColorRect cooldown, TextureRect icon, Label note)> _abilities = new();
    readonly List<(Panel box, TextureRect pic, Label count, Label key)> _souls = new();
    Panel _potionSlot;
    TextureRect _potionIcon;
    Label _potionCount;
    const int SoulSlots = 6;
    float _bannerTime, _shake, _miniTimer, _areaTime;
    public LegionScreen Legion;
    public bool LegionOpen => Legion.Visible;
    const int MiniW = 112, MiniH = 84;

    public InventoryScreen Inventory;
    public MapScreen Map;
    public bool InventoryOpen => Inventory.Visible;
    public bool MapOpen => Map.Visible;
    public bool DialogueOpen => _dialoguePanel.Visible;
    public bool ChoiceOpen => _choicePanel.Visible;
    public bool DeathOpen => _deathPanel.Visible;
    public string LastBanner { get; private set; } = "";
    public string LastDialogue { get; private set; } = "";
    public string CompassText => _compassText.Text;
    public string DeathText => _deathTitle.Text + "\n\n" + _deathText.Text;

    Panel AddPanel(Vector2 pos, Vector2 size, Skin skin = Skin.Panel) => Ui.Panel(this, pos, size, skin);

    Label AddLabel(Vector2 pos, Color color, Node parent = null, int size = 8)
    {
        var l = Art.MakeLabel(size, color);
        l.Position = pos;
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        (parent ?? this).AddChild(l);
        return l;
    }

    static AtlasTexture Icon(int i) => new() { Atlas = Art.Tex("hud_icons"), Region = new Rect2(i * 12, 0, 12, 12) };

    TextureRect AddIcon(int i, Vector2 pos, Node parent = null)
    {
        var t = new TextureRect { Texture = Icon(i), Position = pos, Size = new Vector2(12, 12), MouseFilter = Control.MouseFilterEnum.Ignore };
        (parent ?? this).AddChild(t);
        return t;
    }

    ColorRect Bar(Vector2 pos, Vector2 size, Color color, Color highlight, out Label text)
    {
        AddPanel(pos - new Vector2(2, 2), size + new Vector2(4, 4), Skin.Bar);
        AddChild(new ColorRect { Position = pos, Size = size, Color = new Color("1a1024") });
        var fill = new ColorRect { Position = pos, Size = size, Color = color, ClipContents = true };
        fill.AddChild(new ColorRect { Size = new Vector2(4096, 2), Color = highlight });
        fill.AddChild(new ColorRect { Position = new Vector2(0, size.Y - 1), Size = new Vector2(4096, 1), Color = color.Darkened(0.35f) });
        AddChild(fill);
        text = AddLabel(pos + new Vector2(0, (size.Y - 10) / 2f - 1), Text);
        text.HorizontalAlignment = HorizontalAlignment.Right;
        text.Size = new Vector2(size.X - 3, 10);
        return fill;
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 10;

        // The colour grade under the HUD: bloom, cloud shadows, split toning and a vignette (see Atmosphere).
        var grade = new CanvasLayer { Layer = 5 };
        grade.AddChild(new ColorRect
        {
            Size = new Vector2(640, 360), MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = Atmosphere.Grade,
        });
        AddChild(grade);

        // the necromancer: portrait, level, bars, resources
        AddPanel(new Vector2(2, 2), new Vector2(194, 62));
        AddPanel(new Vector2(9, 9), new Vector2(36, 36), Skin.SlotHot);
        AddChild(new TextureRect
        {
            Texture = new AtlasTexture { Atlas = Art.Tex("necro_anim"), Region = new Rect2(0, 0, 16, 16) },
            Position = new Vector2(11, 11), Size = new Vector2(32, 32), StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        AddPanel(new Vector2(29, 36), new Vector2(20, 12), Skin.Badge);
        _levelText = AddLabel(new Vector2(29, 37), GoldText);
        _levelText.HorizontalAlignment = HorizontalAlignment.Center;
        _levelText.Size = new Vector2(20, 10);

        _hpFill = Bar(new Vector2(52, 11), new Vector2(122, 10), new Color("c8455a"), new Color("e8798a"), out _hpText);
        _manaFill = Bar(new Vector2(52, 25), new Vector2(122, 8), new Color("4f6be0"), new Color("8aa0ff"), out _manaText);
        AddChild(new ColorRect { Position = new Vector2(51, 37), Size = new Vector2(124, 4), Color = Ink });
        _xpFill = new ColorRect { Position = new Vector2(52, 38), Size = new Vector2(0, 2), Color = Ui.Gold };
        AddChild(_xpFill);
        _pointsIcon = AddIcon(7, new Vector2(176, 9));
        _pointsText = AddLabel(new Vector2(177, 20), GoldText);

        AddIcon(0, new Vector2(52, 44));
        _gold = AddLabel(new Vector2(66, 44), GoldText);
        AddIcon(2, new Vector2(98, 44));
        _minions = AddLabel(new Vector2(112, 44), new Color("c9b8ff"));
        AddIcon(1, new Vector2(144, 44));
        _kills = AddLabel(new Vector2(158, 44), Text);
        _maskIcon = AddIcon(9, new Vector2(10, 47));

        // minimap and the hunt, top right
        _minimapBox = new Control { Position = new Vector2(640 - 8 - MiniW, 8), Size = new Vector2(MiniW, MiniH) };
        // One frame holds the minimap and, under it, the compass to Aurelion and the hunt timer.
        Ui.Panel(_minimapBox, new Vector2(-6, -6), new Vector2(MiniW + 12, MiniH + 38));
        _minimapBox.AddChild(new ColorRect { Position = new Vector2(0, MiniH + 2), Size = new Vector2(MiniW, 1), Color = new Color(Ui.GoldDeep, 0.8f), MouseFilter = Control.MouseFilterEnum.Ignore });
        _minimap = new TextureRect { Size = new Vector2(MiniW, MiniH), StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        _minimapBox.AddChild(_minimap);
        _miniPlayer = new ColorRect { Size = new Vector2(3, 3), Color = Colors.White };
        _minimapBox.AddChild(_miniPlayer);
        _miniChampion = new ColorRect { Size = new Vector2(3, 3), Color = GoldText };
        _minimapBox.AddChild(_miniChampion);
        AddChild(_minimapBox);
        Ui.Gem(_minimapBox, new Vector2(MiniW / 2, -5));

        _compass = new CompassArrow { Position = new Vector2(-1, MiniH + 4), Size = new Vector2(13, 13), MouseFilter = Control.MouseFilterEnum.Ignore };
        _minimapBox.AddChild(_compass);
        _compassText = AddLabel(new Vector2(15, MiniH + 6), GoldText, _minimapBox);
        _minimapBox.AddChild(new TextureRect { Texture = Icon(8), Position = new Vector2(0, MiniH + 17), Size = new Vector2(12, 12), MouseFilter = Control.MouseFilterEnum.Ignore });
        _huntName = AddLabel(new Vector2(15, MiniH + 18), Text, _minimapBox);
        _huntName.ClipText = true;
        _huntName.Size = new Vector2(MiniW - 40, 10);
        _huntTime = AddLabel(new Vector2(MiniW - 34, MiniH + 18), Muted, _minimapBox);
        _huntTime.HorizontalAlignment = HorizontalAlignment.Right;
        _huntTime.Size = new Vector2(34, 10);

        // boss bar, top centre
        _bossBar = new Control { Position = new Vector2(190, 8), Size = new Vector2(260, 24), Visible = false };
        Ui.Panel(_bossBar, new Vector2(-6, -4), new Vector2(272, 32));
        Ui.Gem(_bossBar, new Vector2(130, -3));
        _bossName = Art.MakeLabel(8, GoldText);
        _bossName.HorizontalAlignment = HorizontalAlignment.Center;
        _bossName.Size = new Vector2(260, 10);
        _bossName.Position = new Vector2(0, 2);
        _bossBar.AddChild(_bossName);
        Ui.Panel(_bossBar, new Vector2(5, 13), new Vector2(250, 8), Skin.Bar);
        _bossFill = new ColorRect { Position = new Vector2(7, 15), Size = new Vector2(246, 4), Color = new Color("d04040") };
        _bossBar.AddChild(_bossFill);
        AddChild(_bossBar);

        // ability bar, bottom centre
        var abilities = new (int icon, string key)[] { (3, "LMB"), (4, "RMB"), (5, "Shift"), (13, "F"), (16, "Q"), (14, "X"), (15, "V"), (6, "C") };   // I, L and M are keys only, listed in the help
        float x0 = 640 - 8 - abilities.Length * 26;
        for (int i = 0; i < abilities.Length; i++)
        {
            var slot = AddPanel(new Vector2(x0 + i * 26, 318), new Vector2(22, 22), Skin.Slot);
            var icon = new TextureRect { Texture = Icon(abilities[i].icon), Position = new Vector2(5, 5), Size = new Vector2(12, 12), MouseFilter = Control.MouseFilterEnum.Ignore };
            slot.AddChild(icon);
            var cd = new ColorRect { Position = new Vector2(3, 3), Size = new Vector2(16, 0), Color = new Color(0, 0, 0, 0.6f), MouseFilter = Control.MouseFilterEnum.Ignore };
            slot.AddChild(cd);
            var key = AddLabel(new Vector2(slot.Position.X - 6, 341), Muted);
            key.Text = abilities[i].key;
            key.HorizontalAlignment = HorizontalAlignment.Center;
            key.Size = new Vector2(34, 10);
            var note = AddLabel(new Vector2(slot.Position.X - 6, 306), Ui.Violet);
            note.HorizontalAlignment = HorizontalAlignment.Center;
            note.Size = new Vector2(34, 10);
            _abilities.Add((slot, cd, icon, note));
        }

        // the potion slot, left of the ability bar: G drinks, T switches between health and mana
        _potionSlot = AddPanel(new Vector2(x0 - 32, 318), new Vector2(22, 22), Skin.Slot);
        _potionIcon = new TextureRect { Position = new Vector2(1, 1), Size = new Vector2(20, 20), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore };
        _potionSlot.AddChild(_potionIcon);
        _potionCount = AddLabel(new Vector2(x0 - 38, 306), Text);
        _potionCount.HorizontalAlignment = HorizontalAlignment.Center;
        _potionCount.Size = new Vector2(34, 10);
        var potionKey = AddLabel(new Vector2(x0 - 38, 341), Muted);
        potionKey.Text = "G  T";
        potionKey.HorizontalAlignment = HorizontalAlignment.Center;
        potionKey.Size = new Vector2(34, 10);

        // soul collection, bottom left: what you can summon (1-6 or the mouse wheel picks, RMB summons)
        for (int i = 0; i < SoulSlots; i++)
        {
            var box = AddPanel(new Vector2(8 + i * 24, 318), new Vector2(22, 22), Skin.Slot);
            var pic = new TextureRect { Position = new Vector2(3, 3), Size = new Vector2(16, 16), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore, Material = Art.ShadowMaterial };
            box.AddChild(pic);
            var count = AddLabel(new Vector2(0, 12), Text, box);
            count.HorizontalAlignment = HorizontalAlignment.Right;
            count.Size = new Vector2(21, 10);
            var key = AddLabel(new Vector2(box.Position.X, 308), Muted);
            key.Text = (i + 1).ToString();
            key.HorizontalAlignment = HorizontalAlignment.Center;
            key.Size = new Vector2(22, 10);
            _souls.Add((box, pic, count, key));
        }

        _areaLabel = AddLabel(new Vector2(8, 344), new Color("c9b8ff"));

        _banner = Art.MakeLabel(8, Text);
        _banner.AddThemeConstantOverride("outline_size", 4);
        _banner.HorizontalAlignment = HorizontalAlignment.Center;
        // Kept between the status panel and the hunt panel; long lines wrap instead of running under them.
        _banner.Position = new Vector2(200, 70);
        _banner.Size = new Vector2(240, 40);
        _banner.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(_banner);

        _prompt = Art.MakeLabel(8, GoldText);
        _prompt.HorizontalAlignment = HorizontalAlignment.Center;
        _prompt.Position = new Vector2(0, 250);
        _prompt.Size = new Vector2(640, 14);
        AddChild(_prompt);

        // Dialogue.
        _dialoguePanel = AddPanel(new Vector2(76, 230), new Vector2(488, 64));
        _dialoguePanel.Visible = false;
        _dialogue = Art.MakeLabel(10);
        _dialogue.Position = new Vector2(14, 12);
        _dialogue.Size = new Vector2(460, 44);
        _dialogue.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _dialoguePanel.AddChild(_dialogue);

        // Item choice (chests).
        _choicePanel = new Control { Size = new Vector2(640, 360), Visible = false };
        _choicePanel.AddChild(new ColorRect { Size = new Vector2(640, 360), Color = new Color(0, 0, 0, 0.6f) });
        Ui.Banner(_choicePanel, new Vector2(60, 58), new Vector2(520, 20));
        _choiceTitle = Art.MakeLabel(14, GoldText);
        _choiceTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _choiceTitle.Position = new Vector2(0, 61);
        _choiceTitle.Size = new Vector2(640, 24);
        _choicePanel.AddChild(_choiceTitle);
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var b = new Button { Position = new Vector2(23 + i * 202, 84), Size = new Vector2(190, 252), ClipText = false };
            // Each card owns its styles and recolours them per item (GOD borders cycle every frame).
            var normal = Ui.Make(Skin.Panel);
            var hover = Ui.Make(Skin.Panel);
            b.AddThemeStyleboxOverride("normal", normal);
            b.AddThemeStyleboxOverride("hover", hover);
            b.AddThemeStyleboxOverride("pressed", Ui.Box(Skin.Panel));
            b.AddThemeStyleboxOverride("focus", hover);
            b.Pressed += () => Game.PickItem(idx);
            var card = new ChoiceCard { Normal = normal, Hover = hover };
            card.Icon = new TextureRect
            {
                Position = new Vector2(63, 8), Size = new Vector2(64, 64), StretchMode = TextureRect.StretchModeEnum.Scale,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            b.AddChild(card.Icon);
            // Text stacks under the icon and wraps, so long GOD items never spill out of the card.
            var stack = new VBoxContainer { Position = new Vector2(6, 76), Size = new Vector2(178, 170), MouseFilter = Control.MouseFilterEnum.Ignore };
            stack.AddThemeConstantOverride("separation", 3);
            b.AddChild(stack);
            Label CardLabel(int size)
            {
                var l = Art.MakeLabel(size);
                l.MouseFilter = Control.MouseFilterEnum.Ignore;
                l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                l.HorizontalAlignment = HorizontalAlignment.Center;
                l.CustomMinimumSize = new Vector2(178, 0);
                stack.AddChild(l);
                return l;
            }
            card.Key = Art.MakeLabel(8, new Color(1, 1, 1, 0.45f));
            card.Key.Position = new Vector2(6, 4);
            card.Key.MouseFilter = Control.MouseFilterEnum.Ignore;
            card.Key.Text = $"[{i + 1}]";
            b.AddChild(card.Key);
            card.Name = CardLabel(10);
            card.Kind = CardLabel(8);
            card.Body = CardLabel(8);
            card.Body.AddThemeColorOverride("font_color", new Color("e6dfc8"));
            card.Flavor = CardLabel(8);
            card.Flavor.AddThemeColorOverride("font_color", new Color("8a80a0"));
            _choicePanel.AddChild(b);
            _choiceButtons.Add(b);
            _cards.Add(card);
        }
        AddChild(_choicePanel);

        Inventory = new InventoryScreen { Game = Game };
        AddChild(Inventory);
        Map = new MapScreen { Game = Game };
        AddChild(Map);
        Legion = new LegionScreen { Game = Game };
        AddChild(Legion);

        // Death (and victory) screen.
        _deathPanel = new Control { Size = new Vector2(640, 360), Visible = false };
        _deathPanel.AddChild(new ColorRect { Size = new Vector2(640, 360), Color = new Color(0.05f, 0, 0.05f, 0.8f) });
        Ui.Panel(_deathPanel, new Vector2(30, 70), new Vector2(580, 220));
        Ui.Gem(_deathPanel, new Vector2(320, 71));
        Ui.Banner(_deathPanel, new Vector2(200, 84), new Vector2(240, 28));
        _deathTitle = Art.MakeLabel(16, Ui.Gold);
        _deathTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _deathTitle.Position = new Vector2(200, 89);
        _deathTitle.Size = new Vector2(240, 20);
        _deathTitle.AddThemeColorOverride("font_shadow_color", new Color("2a1048"));
        _deathTitle.AddThemeConstantOverride("shadow_offset_x", 1);
        _deathTitle.AddThemeConstantOverride("shadow_offset_y", 1);
        _deathPanel.AddChild(_deathTitle);
        Ui.Divider(_deathPanel, new Vector2(60, 250), 520);
        _deathText = Art.MakeLabel(10, Ui.Text);
        _deathText.HorizontalAlignment = HorizontalAlignment.Center;
        _deathText.Position = new Vector2(40, 124);
        _deathText.Size = new Vector2(560, 120);
        _deathText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _deathPanel.AddChild(_deathText);
        AddChild(_deathPanel);
    }



    public void Banner(string text, float seconds = 2f)
    {
        _banner.Text = text;
        _banner.Modulate = Colors.White;
        _bannerTime = seconds;
        LastBanner = text;
    }

    public void SetPrompt(string text) => _prompt.Text = text;

    /// <summary>Shows a line of dialogue. With onConfirm, pressing E while it is open accepts the offer.</summary>
    public void ShowDialogue(string text, System.Action onConfirm = null)
    {
        _dialogue.Text = text + "\n";
        _dialoguePanel.Visible = true;
        LastDialogue = text;
        _confirm = onConfirm;
    }

    System.Action _confirm;

    /// <summary>The offer in the open dialogue, if any (taken: it can only be accepted once).</summary>
    public System.Action TakeConfirm()
    {
        var c = _confirm;
        _confirm = null;
        return c;
    }

    public void HideDialogue()
    {
        _dialoguePanel.Visible = false;
        _confirm = null;
    }

    public void Shake() => _shake = 0.15f;

    public void ShowChoices(string title, List<Item> options)
    {
        _choiceTitle.Text = title;
        _choiceTitle.AddThemeFontSizeOverride("font_size", title.Length > 44 ? 10 : 14);
        _shownChoices.Clear();
        _shownChoices.AddRange(options);
        for (int i = 0; i < _choiceButtons.Count; i++)
        {
            var b = _choiceButtons[i];
            if (i < options.Count)
            {
                var it = options[i];
                var c = _cards[i];
                bool god = it.Rarity == Rarity.God;
                c.Icon.Texture = Art.ItemIcon(it.Icon);
                c.Icon.Material = god ? Art.RainbowMaterial : null;
                c.Name.Text = it.Name;
                c.Kind.Text = $"{it.RarityName} {it.Slot}";
                c.Body.Text = string.Join("  ", it.StatLines()) + (it.Powers.Count > 0 ? "\n" + string.Join("\n", it.PowerLines()) : "");
                c.Flavor.Text = it.Flavor.Length > 0 ? $"\"{it.Flavor}\"" : "";
                foreach (var l in new[] { c.Name, c.Kind }) l.AddThemeColorOverride("font_color", it.Color);
                // The gold frame takes on the item's colour: faintly for commons, fully for the rare stuff.
                c.Normal.ModulateColor = Colors.White.Lerp(it.Color, it.Rarity >= Rarity.Epic ? 0.7f : 0.35f);
                c.Hover.ModulateColor = Colors.White.Lerp(it.Color, it.Rarity >= Rarity.Epic ? 0.4f : 0.15f).Lightened(0.15f);
                b.Visible = true;
            }
            else b.Visible = false;
        }
        _choicePanel.Visible = true;
    }

    public void HideChoices() => _choicePanel.Visible = false;

    public void ShowDeath(string text)
    {
        int cut = text.IndexOf("\n\n");
        _deathTitle.Text = cut < 0 ? text : text[..cut];
        _deathText.Text = cut < 0 ? "" : text[(cut + 2)..];
        _deathPanel.Visible = true;
    }

    public void HideDeath() => _deathPanel.Visible = false;

    /// <summary>GOD cards: the name, rarity line and border cycle through the rainbow.</summary>
    void AnimateChoices()
    {
        if (!_choicePanel.Visible) return;
        for (int i = 0; i < _cards.Count && i < _shownChoices.Count; i++)
        {
            if (_shownChoices[i].Rarity != Rarity.God) continue;
            var c = _cards[i];
            c.Normal.ModulateColor = ItemGen.Rainbow();
            c.Hover.ModulateColor = ItemGen.Rainbow(0.5f);
            c.Name.AddThemeColorOverride("font_color", ItemGen.Rainbow(0.15f));
            c.Kind.AddThemeColorOverride("font_color", ItemGen.Rainbow(0.3f));
        }
    }

    public override void _Process(double delta)
    {
        AnimateChoices();
        float dt = (float)delta;
        var run = Game.Run;
        if (run == null) return;
        var area = Game.Current;
        var player = Game.Player;

        _hpFill.Size = new Vector2(122 * Mathf.Clamp(run.Hp / run.MaxHp, 0, 1), 10);
        _manaFill.Size = new Vector2(122 * Mathf.Clamp(run.Mana / run.MaxMana, 0, 1), 8);
        _xpFill.Size = new Vector2(122f * run.Xp / run.XpToNext, 2);
        _hpText.Text = $"{Mathf.CeilToInt(run.Hp)}/{run.MaxHp}";
        float net = run.ManaRegen - (area != null ? area.Upkeep + area.HealDrain : 0);
        _manaText.Text = $"{Mathf.FloorToInt(run.Mana)}/{run.MaxMana}  {(net >= 0 ? "+" : "")}{net:0.0}/s";
        _manaText.AddThemeColorOverride("font_color", net < 0 ? new Color("ffb0b0") : Colors.White);
        _levelText.Text = run.Level.ToString();
        int points = run.BasicPoints + run.SpecialPoints;
        _pointsIcon.Visible = _pointsText.Visible = points > 0;
        _pointsIcon.Modulate = new Color(1, 1, 1, 0.65f + 0.35f * Mathf.Sin((float)Time.GetTicksMsec() / 180f));
        _pointsText.Text = points.ToString();
        _gold.Text = run.Gold.ToString();
        int allies = area?.Minions.Count(m => m.Shade.Summoned || m.Lifetime > 0) ?? 0;   // the brief risen and summoned allies don't take a place
        _minions.Text = $"{area?.LegionOut ?? 0}/{run.MaxMinions}" + (allies > 0 ? $" +{allies}" : "");
        _kills.Text = run.Kills.ToString();
        bool blown = area?.CurrentStructure is { Living: true, Alarmed: true };
        _maskIcon.Visible = run.Disguised;
        _maskIcon.Modulate = blown ? new Color(1, 0.4f, 0.4f) : Colors.White;
        // The region's name shows for a few seconds on arrival, then fades.
        string title = area?.Title ?? "";
        if (title != _areaLabel.Text) { _areaLabel.Text = title; _areaTime = 4f; }
        _areaTime -= dt;
        _areaLabel.Modulate = new Color(1, 1, 1, Mathf.Clamp(_areaTime, 0, 1));

        // Ability bar: cooldowns, costs, what is unavailable.
        if (player != null)
        {
            SetAbility(0, player.BoltCooldownLeft, true, "");
            SetAbility(1, 0, area != null && area.Corpses.Any(c => c.Reapable), "");
            SetAbility(2, player.DashCooldownLeft, true, "");
            var B = Balance.C;
            SetAbility(3, 0, run.Shades.Any(s => s.Ready), run.Formation.Count > 0 ? $"{run.ActivePreset + 1}" : "");
            int outCount = area?.LegionOut ?? 0;
            bool ariseLocked = run.Level < run.AriseLevel;
            SetAbility(4, run.AriseCooldown / Mathf.Max(0.01f, B.AriseCooldown),
                !ariseLocked && run.AriseCooldown <= 0 && run.Mana >= B.AriseCost && area != null && area.Corpses.Any(c => !c.Permanent && c.Position.DistanceTo(player.Position) <= B.AriseRange),
                ariseLocked ? $"Lv{run.AriseLevel}" : run.AriseCooldown > 0 ? $"{Mathf.CeilToInt(run.AriseCooldown)}s" : ((int)B.AriseCost).ToString());
            SetAbility(5, 0, outCount > 0, outCount > 0 ? outCount.ToString() : "");
            bool veilLocked = !run.VeilUnlocked;
            SetAbility(6, B.VeilToggle || run.VeilOn ? 0 : run.VeilCooldown / Mathf.Max(0.01f, B.VeilCooldown),
                !veilLocked && (run.VeilOn || (run.VeilCooldown <= 0 && run.Mana >= Mathf.Max(run.VeilCost, B.VeilToggle ? run.VeilDrain : 0))),
                veilLocked ? $"Lv{B.VeilUnlockLevel}" : run.VeilOn && !B.VeilToggle ? $"{Mathf.CeilToInt(run.VeilLeft)}s" : run.VeilOn ? "on"
                : B.VeilToggle ? (run.VeilDrain <= 0 ? "free" : $"{(int)run.VeilDrain}/s") : (run.VeilCost <= 0 ? "free" : ((int)run.VeilCost).ToString()));
            SetAbility(7, 0, run.HasSacrifice && run.Mana >= 10, run.HasSacrifice ? "10" : "");
            var potion = run.SelectedPotion;
            _potionIcon.Texture = potion != null ? Art.PotionIcon(potion) : null;
            _potionCount.Text = potion != null ? $"x{run.PotionCount(potion)}" : "";
            _potionSlot.Modulate = potion != null ? Colors.White : new Color(1, 1, 1, 0.5f);
            UpdateSouls(run);
        }

        if (_bannerTime > 0)
        {
            _bannerTime -= dt;
            if (_bannerTime < 0.5f) _banner.Modulate = new Color(1, 1, 1, Mathf.Max(0, _bannerTime * 2));
            if (_bannerTime <= 0) _banner.Text = "";
        }

        UpdateHeroUi(area, run);

        _minimapBox.Visible = area != null;
        _miniPlayer.Position = new Vector2(MiniW / 2 - 1, MiniH / 2 - 1);
        _miniPlayer.Visible = (int)(Time.GetTicksMsec() / 250) % 2 == 0;
        _miniTimer -= dt;
        if (area != null && player != null && _miniTimer <= 0)
        {
            _miniTimer = 0.5f;
            _minimap.Texture = area.BuildMinimap(Area.ToTile(player.Position), MiniW, MiniH);
        }

        if (_shake > 0 && player != null)
        {
            _shake -= dt;
            player.Camera.Offset = _shake > 0 ? new Vector2(GD.RandRange(-2, 2), GD.RandRange(-2, 2)) : Vector2.Zero;
        }
    }

    public static string KindName(EnemyKind k) => k switch
    {
        EnemyKind.SkelArcher => "Skel. archer",
        EnemyKind.Skeleton => "Skeleton",
        EnemyKind.Boss => "Dungeon boss",
        EnemyKind.Champion => "Dawnblade",
        EnemyKind.FrostImp => "Frost imp",
        EnemyKind.FireImp => "Fire imp",
        EnemyKind.MagmaGolem => "Magma golem",
        EnemyKind.Guard => "Spearman",
        EnemyKind.Shieldbearer => "Shield",
        EnemyKind.BoneDragon => "Bone dragon",
        EnemyKind.Treant => "Treant",
        EnemyKind.Kraken => "Kraken",
        _ => k.ToString(),
    };

    // Built once and reused: making textures or styles every frame piles up objects the engine trips over at exit.
    readonly Dictionary<EnemyKind, Texture2D> _soulPics = new();
    AtlasTexture _summonIcon;

    /// <summary>The first frame of a creature's sprite, for soul slots.</summary>
    public Texture2D SoulPicture(EnemyKind k)
    {
        if (_soulPics.TryGetValue(k, out var t)) return t;
        var name = Enemy.DefOf(k).Sprite;
        var tex = Art.Tex(name);
        int w = tex.GetWidth() / Art.Frames(name);
        t = new AtlasTexture { Atlas = tex, Region = new Rect2(0, 0, w, tex.GetHeight()) };
        _soulPics[k] = t;
        return t;
    }

    void UpdateSouls(RunState run)
    {
        int i = 0;
        foreach (var k in run.SoulKinds)
        {
            if (i >= SoulSlots) break;
            var (box, pic, count, key) = _souls[i++];
            box.Visible = true;
            key.Visible = false;
            pic.Texture = SoulPicture(k);
            int ready = run.SoulCount(k), total = run.Shades.Count(s => s.Kind == k);
            count.Text = ready == total ? total.ToString() : $"{ready}/{total}";
            pic.Modulate = run.Mana >= run.SummonCost(k) ? Colors.White : new Color(0.6f, 0.6f, 0.7f, 0.8f);
        }
        for (; i < SoulSlots; i++)
        {
            var (box, pic, count, key) = _souls[i];
            box.Visible = false;   // no empty slots on screen
            key.Visible = false;
            pic.Texture = null;
            count.Text = "";
        }
    }

    void SetAbility(int i, float cooldown, bool usable, string note)
    {
        var (_, cd, icon, label) = _abilities[i];
        cd.Size = new Vector2(16, Mathf.Round(16 * Mathf.Clamp(cooldown, 0, 1)));
        icon.Modulate = usable ? Colors.White : new Color(0.45f, 0.42f, 0.5f);
        label.Text = note;
    }

    /// <summary>Compass to the Dawnblade, the hunt countdown, and the boss bar.</summary>
    void UpdateHeroUi(Area area, RunState run)
    {
        if (area == null || Game.Player == null) return;
        var d = area.ChampionPos - area.OverworldPos;
        _compass.Angle = d.Angle();
        int paces = (int)(d.Length() / Tiles.Size);
        _compassText.Text = $"Aurelion  {CompassShort(d)} {paces}";
        var mini = d / Tiles.Size / 2f;
        _miniChampion.Position = new Vector2(Mathf.Clamp(MiniW / 2 + mini.X, 0, MiniW - 3), Mathf.Clamp(MiniH / 2 + mini.Y, 0, MiniH - 3)) - new Vector2(1, 1);
        _miniChampion.Visible = (int)(Time.GetTicksMsec() / 300) % 2 == 0;

        var hunter = Game.ActiveHunter;
        if (hunter != null && IsInstanceValid(hunter) && !hunter.Dead)
        {
            _huntName.Text = ShortName(hunter.DisplayName);
            _huntTime.Text = "hunting!";
            _huntTime.AddThemeColorOverride("font_color", new Color("ff5050"));
        }
        else if (run.NextHunter != null)
        {
            int secs = Mathf.CeilToInt(Mathf.Max(0, run.HuntTimer));
            _huntName.Text = ShortName(run.NextHunter.Name) + (run.PartyDue ? " +party" : "");
            _huntTime.Text = $"{secs / 60}:{secs % 60:00}";
            _huntTime.AddThemeColorOverride("font_color", secs <= 30 ? new Color("ff8060") : Muted);
        }

        // The nearest engaged boss or hero gets a health bar.
        Enemy boss = null;
        float best = 340;
        foreach (var e in area.Enemies)
        {
            if (!e.ShowsBar || !e.Aggro) continue;
            float dist = e.Position.DistanceTo(Game.Player.Position);
            if (dist < best) { best = dist; boss = e; }
        }
        _bossBar.Visible = boss != null;
        if (boss != null)
        {
            _bossName.Text = $"{boss.DisplayName}   Lv {boss.Level}";
            _bossFill.Size = new Vector2(246 * Mathf.Clamp(boss.Hp / boss.MaxHp, 0, 1), 4);
            _bossFill.Color = boss.IsHero ? new Color("e0b040") : boss.Kind == EnemyKind.Rival ? new Color("b04060") : new Color("d04040");
        }
    }

    /// <summary>"Wenna the Ranger" becomes "Wenna", so the hunt line fits under the minimap.</summary>
    static string ShortName(string name)
    {
        int i = name.IndexOf(" the ", System.StringComparison.OrdinalIgnoreCase);
        return i > 0 ? name[..i] : name;
    }

    static string CompassShort(Vector2 d)
    {
        if (d.LengthSquared() < 1) return "";
        string[] names = { "E", "SE", "S", "SW", "W", "NW", "N", "NE" };
        return names[(int)Mathf.PosMod(Mathf.Round(Mathf.RadToDeg(d.Angle()) / 45f), 8)];
    }
}
