using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// The main menu (continue, new run, the Bone Market, quit) and the Bone Market itself, where banked gold buys
/// permanent upgrades and items to start the next run with. Lives on its own canvas layer above the HUD.
/// </summary>
public partial class MenuScreen : CanvasLayer
{
    public Main Game;

    Control _main, _market, _upgradesPage, _itemsPage;
    Label _bankMain, _bankMarket, _stats, _note, _marketNote;
    Button _continue, _tabUpgrades, _tabItems;
    readonly List<(Upgrade id, Label effect, Label level, Button buy)> _rows = new();
    readonly Dictionary<Upgrade, PipBar> _pips = new();
    readonly List<(Button card, TextureRect icon, Label name, Label body)> _stock = new();
    readonly List<TextureRect> _stashIcons = new();
    readonly List<TextureRect> _potionIcons = new();
    Button _buyHealth, _buyMana;
    Button _mystery;
    Sprite2D _hero;
    float _t;
    readonly Random _rng = new();

    static readonly Color Bg = new("0d0913"), Gold = Ui.Gold, Muted = Ui.Muted, TextCol = Ui.Text, Purple = Ui.Violet, Dim = Ui.Dim;

    public bool Open => Visible;
    public bool MarketOpen => Visible && _market.Visible;

    public override void _Ready()
    {
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        var root = new Control { Size = new Vector2(640, 360), MouseFilter = Control.MouseFilterEnum.Stop };
        AddChild(root);
        root.AddChild(new ColorRect { Size = new Vector2(640, 360), Color = Bg });
        // A faint violet glow behind the necromancer and drifting souls.
        root.AddChild(new TextureRect
        {
            Texture = Art.LightTexture, Position = new Vector2(-40, 70), Size = new Vector2(320, 320), Modulate = new Color(0.45f, 0.3f, 0.75f, 0.55f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var souls = new SoulDrift { MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(640, 360) };
        root.AddChild(souls);
        var heroHolder = new Node2D { Position = new Vector2(120, 250) };
        root.AddChild(heroHolder);
        _hero = Art.Sprite("necro_anim", 8);
        _hero.Scale = new Vector2(5, 5);
        heroHolder.AddChild(_hero);

        _main = new Control { Size = new Vector2(640, 360), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(_main);
        BuildMain();
        _market = new Control { Size = new Vector2(640, 360), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        root.AddChild(_market);
        BuildMarket();
    }

    static Label L(Control parent, string text, Vector2 pos, int size, Color color, float width = 0, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = Art.MakeLabel(size, color);
        l.Text = text;
        l.Position = pos;
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        if (width > 0) { l.Size = new Vector2(width, size + 4); l.HorizontalAlignment = align; }
        parent.AddChild(l);
        return l;
    }

    static Button B(Control parent, string text, Vector2 pos, Vector2 size, Action onPress, int font = 10)
    {
        var b = new Button { Text = text, Position = pos, Size = size, FocusMode = Control.FocusModeEnum.None };
        Ui.StyleButton(b, 2);
        b.AddThemeFontSizeOverride("font_size", font);
        if (Art.UiFont != null) b.AddThemeFontOverride("font", Art.UiFont);
        b.Pressed += onPress;
        parent.AddChild(b);
        return b;
    }

    void BuildMain()
    {
        var title = L(_main, "NECROMANCER", new Vector2(230, 40), 32, Gold, 410, HorizontalAlignment.Center);
        title.AddThemeFontSizeOverride("font_size", 32);   // a multiple of 8, so the pixel font stays crisp
        title.Size = new Vector2(410, 40);
        title.AddThemeColorOverride("font_shadow_color", new Color("3a1660"));
        title.AddThemeConstantOverride("shadow_offset_x", 2);
        title.AddThemeConstantOverride("shadow_offset_y", 2);
        Ui.Divider(_main, new Vector2(290, 80), 290);
        L(_main, "raise the dead. outlast the living.", new Vector2(250, 92), 8, Muted, 370, HorizontalAlignment.Center);
        float x = 340, y = 124, w = 170;
        Ui.Panel(_main, new Vector2(x - 16, y - 16), new Vector2(w + 32, 162));
        Ui.Gem(_main, new Vector2(x + w / 2, y - 15));
        _continue = B(_main, "Continue", new Vector2(x, y), new Vector2(w, 26), () => Game.ContinueFromMenu());
        B(_main, "New run", new Vector2(x, y + 34), new Vector2(w, 26), () => Game.NewRunFromMenu());
        B(_main, "Bone Market", new Vector2(x, y + 68), new Vector2(w, 26), () => ShowMarket(), 10);
        B(_main, "Quit", new Vector2(x, y + 102), new Vector2(w, 26), () => Game.QuitGame());
        _note = L(_main, "", new Vector2(250, 274), 8, Muted, 350, HorizontalAlignment.Center);
        _bankMain = L(_main, "", new Vector2(250, 290), 16, Gold, 350, HorizontalAlignment.Center);
        _stats = L(_main, "", new Vector2(250, 314), 8, Muted, 350, HorizontalAlignment.Center);
        L(_main, "F11 fullscreen", new Vector2(8, 346), 8, new Color(1, 1, 1, 0.3f));
        _careerButton = B(_main, "New career", new Vector2(528, 334), new Vector2(104, 18), ShowCareerReset, 8);
        _careerButton.AddThemeColorOverride("font_color", Muted);
        _careerButton.Size = new Vector2(104, 18);   // the font override can grow it; pin it back inside the screen
        BuildCareerReset();
    }

    Control _careerDlg;
    LineEdit _careerInput;
    Button _careerConfirm, _careerButton;
    Label _careerHint;
    public bool CareerDialogOpen => Visible && _careerDlg.Visible;

    void BuildCareerReset()
    {
        _careerDlg = new Control { Size = new Vector2(640, 360), MouseFilter = Control.MouseFilterEnum.Stop, Visible = false };
        _main.AddChild(_careerDlg);
        _careerDlg.AddChild(new ColorRect { Size = new Vector2(640, 360), Color = new Color(0.03f, 0.02f, 0.05f, 0.8f) });
        float x = 170, y = 96, w = 300, h = 168;
        Ui.Panel(_careerDlg, new Vector2(x, y), new Vector2(w, h));
        Ui.Gem(_careerDlg, new Vector2(x + w / 2, y + 1));
        Ui.Banner(_careerDlg, new Vector2(x + 60, y - 10), new Vector2(w - 120, 24));
        L(_careerDlg, "NEW CAREER", new Vector2(x + 60, y - 6), 16, Gold, w - 120, HorizontalAlignment.Center);
        var warn = L(_careerDlg, "This wipes everything: banked gold, Bone Market\nupgrades, starting items, your stats and the\nrun in progress. It cannot be undone.",
            new Vector2(x + 16, y + 22), 8, TextCol, w - 32, HorizontalAlignment.Center);
        warn.Size = new Vector2(w - 32, 40);
        L(_careerDlg, "Type CONFIRM to start over:", new Vector2(x + 20, y + 70), 8, Muted, w - 40, HorizontalAlignment.Center);
        _careerInput = new LineEdit
        {
            Position = new Vector2(x + 70, y + 84), Size = new Vector2(w - 140, 22), PlaceholderText = "CONFIRM", MaxLength = 12,
            Alignment = HorizontalAlignment.Center, ContextMenuEnabled = false,
        };
        _careerInput.AddThemeStyleboxOverride("normal", Ui.Box(Skin.Slot, 4));
        _careerInput.AddThemeStyleboxOverride("focus", Ui.Box(Skin.SlotHot, 4));
        _careerInput.AddThemeColorOverride("font_color", Gold);
        _careerInput.AddThemeColorOverride("font_placeholder_color", new Color(Muted, 0.35f));
        _careerInput.AddThemeColorOverride("caret_color", Gold);
        _careerInput.AddThemeFontSizeOverride("font_size", 16);
        if (Art.UiFont != null) _careerInput.AddThemeFontOverride("font", Art.UiFont);
        _careerInput.TextChanged += _ => UpdateCareerDialog();
        _careerInput.TextSubmitted += _ => { if (!_careerConfirm.Disabled) ConfirmCareerReset(); };
        _careerDlg.AddChild(_careerInput);
        _careerHint = L(_careerDlg, "", new Vector2(x + 20, y + 110), 8, Muted, w - 40, HorizontalAlignment.Center);
        _careerConfirm = B(_careerDlg, "Reset everything", new Vector2(x + 24, y + 130), new Vector2(136, 22), ConfirmCareerReset, 8);
        B(_careerDlg, "Cancel", new Vector2(x + w - 24 - 100, y + 130), new Vector2(100, 22), HideCareerReset, 8);
    }

    public void ShowCareerReset()
    {
        _careerInput.Text = "";
        _careerDlg.Visible = true;
        UpdateCareerDialog();
        _careerInput.GrabFocus();
    }

    public void HideCareerReset()
    {
        _careerInput.ReleaseFocus();
        _careerDlg.Visible = false;
    }

    /// <summary>For the tests and the dialog: what has been typed so far.</summary>
    public void TypeCareer(string text)
    {
        _careerInput.Text = text;
        UpdateCareerDialog();
    }

    void UpdateCareerDialog()
    {
        bool ok = _careerInput.Text.Trim() == "CONFIRM";
        _careerConfirm.Disabled = !ok;
        _careerConfirm.AddThemeColorOverride("font_color", ok ? new Color("ff7a6a") : Ui.Dim);
        _careerHint.Text = ok ? "Press Reset to begin a new career." : _careerInput.Text.Length > 0 ? "Type it exactly, in capitals." : "";
    }

    public void ConfirmCareerReset()
    {
        if (_careerInput.Text.Trim() != "CONFIRM") return;
        Meta.ResetCareer();
        HideCareerReset();
        Refresh();
        _note.Text = "A new career begins. Everything was wiped.";
    }

    void BuildMarket()
    {
        _market.AddChild(new ColorRect { Size = new Vector2(640, 360), Color = new Color(0.05f, 0.035f, 0.07f, 0.92f), MouseFilter = Control.MouseFilterEnum.Ignore });
        Ui.Panel(_market, new Vector2(4, 4), new Vector2(632, 352));
        Ui.Banner(_market, new Vector2(10, 6), new Vector2(204, 26));
        L(_market, "THE BONE MARKET", new Vector2(10, 10), 16, Gold, 204, HorizontalAlignment.Center);
        _bankMarket = L(_market, "", new Vector2(376, 14), 16, Gold, 244, HorizontalAlignment.Right);
        _tabUpgrades = B(_market, "Upgrades", new Vector2(16, 34), new Vector2(100, 20), () => ShowTab(true), 8);
        _tabItems = B(_market, "Starting items", new Vector2(122, 34), new Vector2(150, 20), () => ShowTab(false), 8);
        B(_market, "Back", new Vector2(560, 34), new Vector2(64, 20), () => ShowMain(), 8);
        _marketNote = L(_market, "", new Vector2(18, 326), 8, Muted, 600);

        // Upgrades: one bordered list, rows striped, the unique perks under their own rule.
        _upgradesPage = new Control { Size = new Vector2(640, 360), MouseFilter = Control.MouseFilterEnum.Ignore };
        _market.AddChild(_upgradesPage);
        Ui.Section(_upgradesPage, new Vector2(12, 58), new Vector2(616, 282), "UPGRADES");
        L(_upgradesPage, "Permanent: they apply to every run from now on", new Vector2(76, 63), 8, Dim);
        float y = 79;
        int row = 0;
        bool uniqueHeader = false;
        foreach (var d in Meta.Upgrades)
        {
            if (d.Unique && !uniqueHeader)
            {
                uniqueHeader = true;
                y += 2;
                _upgradesPage.AddChild(new ColorRect { Position = new Vector2(18, y), Size = new Vector2(604, 1), Color = new Color(Ui.GoldDeep, 0.8f), MouseFilter = Control.MouseFilterEnum.Ignore });
                L(_upgradesPage, "UNIQUE", new Vector2(24, y + 3), 8, Purple);
                L(_upgradesPage, "one of a kind, bought once", new Vector2(76, y + 3), 8, Dim);
                y += 15;
                row = 0;
            }
            var id = d.Id;
            Ui.Stripe(_upgradesPage, new Vector2(18, y), new Vector2(604, 15), row++ % 2 == 0);
            L(_upgradesPage, d.Name, new Vector2(24, y + 3), 8, d.Unique ? Purple : TextCol);
            var effect = L(_upgradesPage, d.Effect, new Vector2(136, y + 3), 8, Muted);
            var lvl = L(_upgradesPage, "", new Vector2(470, y + 3), 8, Gold, 70, HorizontalAlignment.Center);
            var pips = new PipBar { Position = new Vector2(472, y + 4), Size = new Vector2(70, 9), Max = d.MaxLevel, MouseFilter = Control.MouseFilterEnum.Ignore };
            _upgradesPage.AddChild(pips);
            _pips[id] = pips;
            var buy = B(_upgradesPage, "", new Vector2(548, y + 1), new Vector2(70, 13), () => { if (Meta.Buy(id)) Refresh(); }, 8);
            _rows.Add((id, effect, lvl, buy));
            y += 15;
        }

        // Starting items: the stock in one box, what you've bought for the next run in another.
        _itemsPage = new Control { Size = new Vector2(640, 360), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _market.AddChild(_itemsPage);
        Ui.Section(_itemsPage, new Vector2(12, 58), new Vector2(616, 186), "FOR SALE");
        L(_itemsPage, "Bought items start your next new run in the bag, worn if the slot is free", new Vector2(76, 63), 8, Dim);
        for (int i = 0; i < Meta.StockSize; i++)
        {
            int idx = i;
            var card = B(_itemsPage, "", new Vector2(22 + i * 122, 84), new Vector2(114, 152), () => { if (Meta.BuyStock(idx)) Refresh(); }, 8);
            var icon = new TextureRect { Position = new Vector2(25, 8), Size = new Vector2(64, 64), StretchMode = TextureRect.StretchModeEnum.Scale,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
            card.AddChild(icon);
            var name = L(card, "", new Vector2(4, 76), 8, new Color("b6aec6"), 106, HorizontalAlignment.Center);
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            name.Size = new Vector2(106, 22);
            var body = L(card, "", new Vector2(4, 100), 8, TextCol, 106, HorizontalAlignment.Center);
            body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            body.Size = new Vector2(106, 46);
            _stock.Add((card, icon, name, body));
        }
        _mystery = B(_itemsPage, "", new Vector2(510, 84), new Vector2(110, 152), BuyMystery, 8);
        // A dark silhouette of a GOD item behind a big question mark.
        var sil = new TextureRect { Texture = Art.ItemIcon(ItemCatalog.Get("worldender").Icon), Position = new Vector2(23, 8), Size = new Vector2(64, 64),
            StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(0.16f, 0.12f, 0.22f, 1f) };
        _mystery.AddChild(sil);
        var q = L(_mystery, "?", new Vector2(0, 8), 16, Gold, 110, HorizontalAlignment.Center);
        q.AddThemeFontSizeOverride("font_size", 64);
        q.AddThemeConstantOverride("outline_size", 6);
        q.Size = new Vector2(110, 64);
        L(_mystery, "MYSTERY ITEM", new Vector2(0, 76), 8, Gold, 110, HorizontalAlignment.Center);
        var mb = L(_mystery, $"any rarity\neven GOD\n{Meta.MysteryPrice} gold", new Vector2(4, 100), 8, TextCol, 102, HorizontalAlignment.Center);
        mb.Size = new Vector2(102, 40);
        Ui.Section(_itemsPage, new Vector2(12, 250), new Vector2(616, 70), $"NEXT RUN  ({Meta.StashSize} max)");
        for (int i = 0; i < Meta.StashSize; i++)
        {
            var slot = Ui.Panel(_itemsPage, new Vector2(22 + i * 46, 273), new Vector2(40, 40), Skin.Slot);
            var ic = new TextureRect { Position = new Vector2(4, 4), Size = new Vector2(32, 32), StretchMode = TextureRect.StretchModeEnum.Scale,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
            slot.AddChild(ic);
            _stashIcons.Add(ic);
        }
        // Potions, carried into the next run (G drinks one, T switches kind).
        float px = 22 + Meta.StashSize * 46 + 18;
        _itemsPage.AddChild(new ColorRect { Position = new Vector2(px - 9, 266), Size = new Vector2(1, 50), Color = new Color(Ui.GoldDeep, 0.8f), MouseFilter = Control.MouseFilterEnum.Ignore });
        for (int i = 0; i < Meta.PotionCap; i++)
        {
            var slot = Ui.Panel(_itemsPage, new Vector2(px + i * 46, 273), new Vector2(40, 40), Skin.Slot);
            var ic = new TextureRect { Position = new Vector2(4, 4), Size = new Vector2(32, 32), StretchMode = TextureRect.StretchModeEnum.Scale,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
            slot.AddChild(ic);
            _potionIcons.Add(ic);
        }
        float bx = px + Meta.PotionCap * 46 + 6;
        _buyHealth = B(_itemsPage, $"Health {Meta.PotionPrice}g", new Vector2(bx, 268), new Vector2(112, 22), () => { if (Meta.BuyPotion("health")) Refresh(); }, 8);
        _buyMana = B(_itemsPage, $"Mana {Meta.PotionPrice}g", new Vector2(bx, 293), new Vector2(112, 22), () => { if (Meta.BuyPotion("mana")) Refresh(); }, 8);
        L(_itemsPage, $"POTIONS ({Meta.PotionCap} max)", new Vector2(bx + 122, 272), 8, Gold, 170);
        L(_itemsPage, $"G drinks: +{Balance.C.PotionHeal * 100:0}% HP or mana", new Vector2(bx + 122, 285), 8, Muted, 170);
        L(_itemsPage, "T switches the potion", new Vector2(bx + 122, 298), 8, Muted, 170);
    }

    void BuyMystery()
    {
        var d = Meta.BuyMystery(_rng);
        if (d == null) return;
        Refresh();
        _marketNote.Text = $"The mystery bundle holds: {d.Name} ({ItemGen.RarityName(d.Rarity)})";
        _marketNote.AddThemeColorOverride("font_color", ItemGen.RarityColor(d.Rarity));
    }

    public void ShowMain()
    {
        Visible = true;
        _main.Visible = true;
        _market.Visible = false;
        Refresh();
    }

    public void ShowMarket()
    {
        Visible = true;
        _main.Visible = false;
        _market.Visible = true;
        _marketNote.Text = "";
        ShowTab(true);
    }

    public void ShowTab(bool upgrades)
    {
        _upgradesPage.Visible = upgrades;
        _itemsPage.Visible = !upgrades;
        _tabUpgrades.AddThemeColorOverride("font_color", upgrades ? Gold : Muted);
        _tabItems.AddThemeColorOverride("font_color", upgrades ? Muted : Gold);
        _tabUpgrades.AddThemeStyleboxOverride("normal", Ui.Box(upgrades ? Skin.ButtonHover : Skin.Button, 2));
        _tabItems.AddThemeStyleboxOverride("normal", Ui.Box(upgrades ? Skin.Button : Skin.ButtonHover, 2));
        Refresh();
    }

    public void SetNote(string text) => _note.Text = text;

    public void Refresh()
    {
        var d = Meta.D;
        bool hasSave = SaveGame.Exists;
        _continue.Disabled = !hasSave;
        _note.Text = d.LastBanked > 0 ? $"Your last run banked {d.LastBanked} gold." : hasSave ? "A run is waiting for you." : "Gold you find is banked when a run ends.";
        _bankMain.Text = $"{d.Gold} gold";
        _stats.Text = d.Runs > 0 ? $"{d.Runs} run{(d.Runs == 1 ? "" : "s")}   best level {d.BestLevel}" : "";
        _bankMarket.Text = $"{d.Gold} gold";
        foreach (var (id, effect, level, buy) in _rows)
        {
            var def = Meta.Def(id);
            int lv = Meta.Level(id);
            effect.Text = Meta.EffectText(id);
            level.Text = def.MaxLevel == 1 ? (lv > 0 ? "owned" : "") : "";
            _pips[id].Visible = def.MaxLevel > 1;
            _pips[id].Value = lv;
            _pips[id].QueueRedraw();
            buy.Text = Meta.Maxed(id) ? "max" : $"{Meta.Cost(id)} gold";
            buy.Disabled = Meta.Maxed(id) || d.Gold < Meta.Cost(id);
        }
        bool stashFull = d.Stash.Count >= Meta.StashSize;
        for (int i = 0; i < _stock.Count; i++)
        {
            var (card, icon, name, body) = _stock[i];
            var def = i < d.Stock.Count ? ItemCatalog.Get(d.Stock[i]) : null;
            card.Visible = def != null;
            if (def == null) continue;
            var item = ItemGen.Create(def);
            icon.Texture = Art.ItemIcon(def.Icon);
            name.Text = def.Name;
            body.Text = string.Join("  ", item.StatLines()) + $"\n{Meta.CommonPrice} gold";
            card.Disabled = stashFull || d.Gold < Meta.CommonPrice;
        }
        _mystery.Disabled = stashFull || d.Gold < Meta.MysteryPrice;
        for (int i = 0; i < _stashIcons.Count; i++)
        {
            var def = i < d.Stash.Count ? ItemCatalog.Get(d.Stash[i]) : null;
            _stashIcons[i].Texture = def != null ? Art.ItemIcon(def.Icon) : null;
            _stashIcons[i].Material = def?.Rarity == Rarity.God ? Art.RainbowMaterial : null;
        }
        var pots = d.Potions ?? new List<string>();
        for (int i = 0; i < _potionIcons.Count; i++) _potionIcons[i].Texture = i < pots.Count ? Art.PotionIcon(pots[i]) : null;
        bool potsFull = pots.Count >= Meta.PotionCap || d.Gold < Meta.PotionPrice;
        _buyHealth.Disabled = potsFull;
        _buyMana.Disabled = potsFull;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _t += (float)delta;
        _hero.Frame = (int)(_t * 6) % 8;
        _hero.Position = new Vector2(0, Mathf.Sin(_t * 1.6f) * 3);
    }

    /// <summary>Rank pips for an upgrade: filled squares for ranks owned, hollow for the rest.</summary>
    partial class PipBar : Control
    {
        public int Max, Value;

        public override void _Draw()
        {
            float w = 7, gap = 3, total = Max * w + (Max - 1) * gap, x0 = (Size.X - total) / 2;
            for (int i = 0; i < Max; i++)
            {
                // Gold pips with a lit top edge for ranks owned, sunken violet sockets for the rest.
                var r = new Rect2(x0 + i * (w + gap), 1, w, 7);
                DrawRect(r, Ui.Ink);
                var inner = r.Grow(-1);
                if (i < Value)
                {
                    DrawRect(inner, Ui.GoldMid);
                    DrawRect(new Rect2(inner.Position, new Vector2(inner.Size.X, 1)), new Color("fff2b8"));
                    DrawRect(new Rect2(inner.Position + new Vector2(0, inner.Size.Y - 1), new Vector2(inner.Size.X, 1)), Ui.GoldDeep);
                }
                else DrawRect(inner, new Color("2a1840"));
            }
        }
    }

    /// <summary>Souls rising slowly through the menu background.</summary>
    partial class SoulDrift : Control
    {
        readonly Vector2[] _p = new Vector2[18];
        readonly float[] _s = new float[18];
        readonly Random _r = new(7);

        public override void _Ready()
        {
            for (int i = 0; i < _p.Length; i++) { _p[i] = new Vector2(_r.Next(0, 640), _r.Next(0, 360)); _s[i] = 6 + (float)_r.NextDouble() * 10; }
        }

        public override void _Process(double delta)
        {
            if (!IsVisibleInTree()) return;
            for (int i = 0; i < _p.Length; i++)
            {
                _p[i].Y -= _s[i] * (float)delta;
                _p[i].X += Mathf.Sin(_p[i].Y * 0.05f + i) * 0.2f;
                if (_p[i].Y < -4) _p[i] = new Vector2(_r.Next(0, 640), 364);
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            for (int i = 0; i < _p.Length; i++)
            {
                var p = _p[i].Round();
                DrawCircle(p, 2.5f, new Color(0.6f, 0.45f, 1f, 0.12f));
                DrawRect(new Rect2(p, Vector2.One), new Color(0.85f, 0.75f, 1f, 0.6f));
            }
        }
    }
}
