using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Necromancer;

/// <summary>
/// Scripted smoke test of the whole vertical slice. Run with:
///   godot --headless --path . -- --autotest
/// Add --shots=DIR (without --headless, e.g. under xvfb) to save screenshots along the way.
/// Exits with code 0 when every check passes.
/// </summary>
public partial class AutoTest
{
    readonly Main _g;
    readonly string _shots;
    int _fails, _checks;

    public AutoTest(Main game, string shotsDir)
    {
        _g = game;
        _shots = shotsDir;
    }

    void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) _fails++;
        GD.Print($"[autotest] {(ok ? "ok  " : "FAIL")} {what}");
        if (_g?.Player != null && _g.Player.Dead && !_wasDead) GD.Print($"[autotest] note: the necromancer is dead");
        _wasDead = _g?.Player?.Dead ?? false;
    }
    bool _wasDead;

    async Task Wait(double s) => await _g.ToSignal(_g.GetTree().CreateTimer(s, processAlways: true), SceneTreeTimer.SignalName.Timeout);

    /// <summary>The main menu, banking gold, the Bone Market's upgrades and starting items.</summary>
    async Task MetaChecks()
    {
        // The menu saves the run in progress and continues it.
        int lvl = _g.Run.Level, gold = _g.Run.Gold;
        _g.ShowMenu();
        await Wait(0.3);
        Check(_g.Menu.Open && _g.Run == null && _g.Current == null && SaveGame.Exists, "the main menu saves the run and closes the world");
        Meta.D.Gold = 640;
        _g.Menu.ShowMain();
        await Shot("00_menu");
        _g.ContinueFromMenu();
        await Wait(0.3);
        Check(!_g.Menu.Open && _g.Run.Level == lvl && _g.Run.Gold == gold && _g.Player != null, "Continue picks the saved run back up");
        _g.Player.God = true;

        // Upgrades.
        float hp0 = _g.Run.MaxHp, mana0 = _g.Run.MaxMana, regen0 = _g.Run.ManaRegen;
        int active0 = _g.Run.ActiveCap;
        Meta.D.Gold = 5000;
        Check(Meta.Buy(Upgrade.Vitality) && Meta.Level(Upgrade.Vitality) == 1 && Meta.D.Gold == 4960 && _g.Run.MaxHp == hp0 + 3,
            "Vitality costs 40 gold and gives +3 max HP");
        Check(Meta.Cost(Upgrade.Vitality) == 80, "each rank costs more (80 for the second)");
        Check(Meta.Buy(Upgrade.DeepReserves) && _g.Run.MaxMana == mana0 + 10 && Meta.Buy(Upgrade.Clarity) && Mathf.Abs(_g.Run.ManaRegen - (regen0 + 0.05f + 0.1f)) < 0.001f,
            "Deep Reserves and Clarity raise mana and regen (+0.1 per Clarity rank)");
        Meta.Buy(Upgrade.Clarity); Meta.Buy(Upgrade.Clarity);
        float regen3 = _g.Run.ManaRegen;
        int gold3 = Meta.D.Gold;
        bool text3 = Meta.EffectText(Upgrade.Clarity) == "1.5x your base mana regeneration" && Meta.Def(Upgrade.Clarity).Effect == "+0.1 mana per second";
        Check(text3 && Meta.Cost(Upgrade.Clarity) == 600 && Meta.Buy(Upgrade.Clarity) && Meta.D.Gold == gold3 - 600 && Mathf.Abs(_g.Run.ManaRegen - (regen3 + Balance.C.ManaRegenBase * 0.5f)) < 0.001f,
            $"Clarity's last rank costs 600 gold, reads '1.5x your base mana regeneration' and multiplies only the base regen, not stat points ({regen3:0.00} -> {_g.Run.ManaRegen:0.00}/s)");
        Check(Meta.Buy(Upgrade.Scholar) && Mathf.Abs(Meta.XpMult - 1.05f) < 0.001f, "Scholar of Death: +5% XP per rank");
        Check(Meta.Buy(Upgrade.LegionBanner) && _g.Run.ActiveCap == active0 + 1, "Legion Banner: +1 shadow out");
        Check(Meta.Buy(Upgrade.EarlyRiser) && _g.Run.AriseLevel == 7 && !Meta.Buy(Upgrade.EarlyRiser), "Early Riser unlocks Arise at level 7 instead of 10, and can only be bought once");
        foreach (var u in new[] { Upgrade.GraveRobber, Upgrade.Tutor, Upgrade.SecondWind, Upgrade.LongNight, Upgrade.BonePurse }) Meta.Buy(u);
        Meta.D.Gold = 10;
        Check(!Meta.Buy(Upgrade.Hardened) && Meta.Level(Upgrade.Hardened) == 0, "you can't buy what you can't afford");

        // Starting items.
        Meta.D.Gold = 500;
        Check(Meta.D.Stock.Count == Meta.StockSize && Meta.D.Stock.Distinct().Count() == Meta.StockSize && Meta.D.Stock.All(id => ItemCatalog.Get(id).Rarity == Rarity.Common),
            "the market offers 4 different common items");
        var bought = Meta.D.Stock[0];
        Check(Meta.BuyStock(0) && Meta.D.Stash.Contains(bought) && Meta.D.Gold == 475 && !Meta.D.Stock.Contains(bought), "a common item costs 25 gold and waits for the next run");
        var myst = Meta.BuyMystery(new Random(3));
        Check(myst != null && Meta.D.Stash.Count == 2 && Meta.D.Gold == 395, $"a mystery item costs 80 gold ({myst?.Name}, {myst?.Rarity})");
        Check(Meta.BuyPotion("health") && Meta.BuyPotion("mana") && Meta.D.Gold == 335 && !Meta.BuyPotion("health") && Meta.D.Potions.Count == 2,
            "a health and a mana potion cost 30 gold each, and you can carry only 2");
        _g.ShowMenu();
        _g.Menu.ShowMarket();
        await Shot("19_market_upgrades");
        _g.Menu.ShowTab(false);
        await Shot("20_market_items");
        _g.Menu.ShowMain();

        // A new run with all of it.
        SaveGame.Delete();
        _g.NewRunFromMenu();
        await Wait(0.3);
        var run = _g.Run;
        Check(run.Gold == 0 && run.Shades.Count == 1 && run.Shades[0].Kind == EnemyKind.Wolf && run.BasicPoints == 1
              && Mathf.Abs(run.HuntTimer - (Balance.C.HuntFirst + 60)) < 1 && run.SecondWind,
            "a new run starts with 0 gold, Grave Robber's wolf, Dark Tutor's point, Long Night's delay and Second Wind");
        Check(run.Potions.Count == 2 && Meta.D.Potions.Count == 0 && run.SelectedPotion == "health", "the potions come along into the new run");
        run.Hp = run.MaxHp * 0.25f;
        run.Mana = 0;
        await Wait(0.3);
        await Shot("20b_potion_slot");
        float hpBefore = run.Hp;
        Check(_g.Player.DrinkPotion() && Mathf.Abs(run.Hp - (hpBefore + run.MaxHp * 0.5f)) < 0.01f && run.SelectedPotion == "mana", $"G drinks the health potion (+50% HP) and the slot moves on to mana ({run.SelectedPotion})");
        float manaBefore = run.Mana;
        Check(_g.Player.DrinkPotion() && Mathf.Abs(run.Mana - (manaBefore + run.MaxMana * 0.5f)) < 0.5f && run.Potions.Count == 0 && !_g.Player.DrinkPotion(), "the mana potion restores 50% mana; then there are none left");
        run.Potions.AddRange(new[] { "health", "mana" });
        run.PotionIndex = 0;
        run.CyclePotion();
        Check(run.SelectedPotion == "mana" && SaveGame.Save(_g), "T switches to the other potion");
        run.Potions.Clear();
        run.Hp = run.MaxHp;
        var allItems = run.Bag.Concat(run.Equipped.Values).Select(i => i.DefId).ToList();
        Check(allItems.Contains(bought) && allItems.Contains(myst.Id) && run.Equipped.ContainsKey(ItemCatalog.Get(bought).Slot) && Meta.D.Stash.Count == 0,
            "the bought items start in your bag, worn where the slot was free");
        Check(Mathf.Abs(run.Hp - run.MaxHp) < 0.01f && run.MaxHp >= 33, "you start at full health with the upgrades counted");
        _g.Player.God = false;
        _g.Player.Hurt(99999);
        Check(!_g.Player.Dead && Mathf.Abs(run.Hp - run.MaxHp * 0.3f) < 0.5f && !run.SecondWind, "Second Wind turns the first killing blow into 30% HP");
        _g.Player.God = true;
        int coins = run.Gold;
        _g.Current.SpawnPickup(PickupKind.Coin, _g.Player.Position, 10);
        await Wait(0.6);
        Check(run.Gold == coins + 12, $"Bone Purse: +20% gold ({run.Gold - coins} from a 10 gold coin)");

        await Wait(1.6);   // Second Wind's grace period ends
        await CareerResetChecks();
        // Clean slate for the rest of the test.
        Meta.Reset("user://autotest_meta.json");
    }

    /// <summary>The main menu's New career button wipes everything, but only once CONFIRM is typed.</summary>
    async Task CareerResetChecks()
    {
        _g.ShowMenu();
        await Wait(0.3);
        string saved = Godot.FileAccess.GetFileAsString(SaveGame.FilePath);
        Meta.D.Gold = 777;
        _g.Menu.ShowMain();
        _g.Menu.ShowCareerReset();
        _g.Menu.TypeCareer("confirm");
        await Wait(0.1);
        _g.Menu.ConfirmCareerReset();
        Check(_g.Menu.CareerDialogOpen && Meta.D.Gold == 777 && Meta.Level(Upgrade.Vitality) > 0 && SaveGame.Exists, "New career: nothing happens until CONFIRM is typed exactly");
        _g.Menu.TypeCareer("CONFIRM");
        await Wait(0.1);
        await Shot("00b_new_career");
        _g.Menu.ConfirmCareerReset();
        await Wait(0.1);
        Check(!_g.Menu.CareerDialogOpen && Meta.D.Gold == 0 && Meta.D.Levels.Count == 0 && Meta.D.Runs == 0 && Meta.D.Stock.Count == Meta.StockSize && !SaveGame.Exists,
            "typing CONFIRM wipes banked gold, upgrades, stats and the saved run");
        // Put the test's run back and carry on.
        using (var f = Godot.FileAccess.Open(SaveGame.FilePath, Godot.FileAccess.ModeFlags.Write)) f.StoreString(saved);
        _g.ContinueFromMenu();
        await Wait(0.3);
        _g.Player.God = true;
    }

    /// <summary>The item catalogue, rarity odds, GOD powers and the GOD chest.</summary>
    async Task ItemChecks(Area w)
    {
        var all = ItemCatalog.All;
        Check(all.Length >= 60 && all.Select(d => d.Id).Distinct().Count() == all.Length && all.Select(d => d.Icon).Distinct().Count() == all.Length,
            $"{all.Length} catalogue items, each with its own id and icon");
        Check(Enum.GetValues<Rarity>().All(r => all.Count(d => d.Rarity == r) >= 4) && Enum.GetValues<ItemSlot>().All(s => all.Count(d => d.Slot == s) >= 12),
            "at least 4 items of every rarity and 12 of every slot");
        int Budget(ItemDef d) => d.Stats.Sum(s => s.value);
        Check(all.Where(d => d.Rarity == Rarity.Common).All(d => Budget(d) <= 2 && d.Powers.Length == 0)
              && all.Where(d => d.Rarity == Rarity.God).All(d => Budget(d) >= 12 && d.Powers.Length >= 3),
            "commons are weak (2 points at most, no powers); GOD items carry 12+ points and 3+ powers");
        var rng = new Random(11);
        var counts = new int[6];
        for (int i = 0; i < 50000; i++) counts[(int)ItemGen.RollRarity(rng, 1)]++;
        Check(counts[0] > counts[1] && counts[1] > counts[2] && counts[2] > counts[3] && counts[3] > counts[4] && counts[4] > counts[5] && counts[5] > 100 && counts[5] < 600,
            $"rarer is rarer: {string.Join(" / ", counts)} per 50000 rolls (GOD about 0.6%)");
        var choices = _g.RollChoices(1, null, 1);
        Check(choices.Select(c => c.DefId).Distinct().Count() == 3 && choices.All(c => c.DefId != "living_mask"), "a chest offers three different items");
        Check(Enumerable.Range(0, 200).All(_ => ItemGen.Roll(rng, 1, Rarity.Rare).Rarity >= Rarity.Rare), "boss hoards never roll below Rare");
        var low = new int[6];
        for (int i = 0; i < 20; i++) foreach (var it in _g.RollChoices(1 + 5 / 3f, null, 5, low: true)) low[(int)it.Rarity]++;
        var lowHoard = new int[6];
        for (int i = 0; i < 20; i++) foreach (var it in _g.RollChoices(0, Rarity.Uncommon, 5, low: true, lowBonus: 2)) lowHoard[(int)it.Rarity]++;
        Check(ItemGen.IsLowDungeon(5) && !ItemGen.IsLowDungeon(6) && low.Skip(4).Sum() == 0 && lowHoard.Skip(4).Sum() == 0 && lowHoard[0] == 0
              && low[3] < low[1] && low[3] < low[0] && lowHoard[3] < lowHoard[2],
            $"dungeons up to level 5 give Rare at most, and seldom: chests {string.Join("/", low.Take(4))}, hoards {string.Join("/", lowHoard.Take(4))} (common/uncommon/rare/epic of 60)");
        var (hl, hp) = Main.HunterScale(3, 2);
        var (hl2, hp2) = Main.HunterScale(3, 8);
        var (hl3, hp3) = Main.HunterScale(3, 30);
        Check(hl == 3 && hp == 1 && hl2 == 8 && hp2 == 1 && hl3 == 30 && hp3 == 1,
            $"a hunter you have outranked comes at your level, no stronger (rank 3 vs you at 8: level {hl2}, x{hp2})");
        var gen = _g.Current.Gen;
        int villages = 0, forts = 0, crypts = 0;
        for (int y = -9; y <= 9; y++) for (int x = -9; x <= 9; x++)
            switch (gen.StructureForRegion(new Vector2I(x, y))?.Kind)
            {
                case StructureKind.Village: villages++; break;
                case StructureKind.Fortress: forts++; break;
                case StructureKind.Crypt: crypts++; break;
            }
        Check(villages < crypts && forts < villages && villages > 0, $"villages and fortresses are rarer than dungeons ({villages} villages, {forts} fortresses, {crypts} crypts near spawn)");
        Check(Area.BankGold(new Structure { Level = 5 }) == 40 && AreaFortressGold(5) == 80, $"banks and treasuries hold less gold (a level 5 bank {Area.BankGold(new Structure { Level = 5 })}, treasury {AreaFortressGold(5)})");

        // The GOD hoard.
        var run = _g.Run;
        var host = ItemGen.Create(ItemCatalog.Get("thousandfold_host"));
        var gods = new List<Item> { host, ItemGen.Create(ItemCatalog.Get("worldender")), ItemGen.Create(ItemCatalog.Get("dead_god_visage")) };
        while (run.Bag.Count > 5) run.Bag.RemoveAt(0);
        _g.OfferItems("A hoard fit for a god. Choose one", gods);
        Check(_g.Hud.ChoiceOpen && _g.Hud.ChoiceIcon(1) != null, "a GOD hoard shows its icons");
        await Wait(0.4);
        await Shot("07c_god_hoard");
        int active0 = run.ActiveCap, storage0 = run.StorageCap;
        var oldRobe = run.Equipped.GetValueOrDefault(ItemSlot.Robe);
        _g.PickItem(0);
        Check(!_g.Hud.ChoiceOpen && run.Bag.Contains(host), "the chosen GOD item goes into the bag");
        run.Equip(host);
        Check(run.ActiveCap == active0 + 50 && run.StorageCap == storage0 + 60, $"the Raiment of the Thousandfold Host: +50 shadows out, +60 stored ({run.ActiveCap}, {run.StorageCap})");
        if (oldRobe != null) run.Equip(oldRobe); else run.Unequip(ItemSlot.Robe);
        run.Bag.Remove(host);

        var visage = gods[2];
        int lvl = run.Level;
        run.Level = 1;
        bool locked = !run.VeilUnlocked;
        run.Take(visage);
        run.Equip(visage);
        Check(locked && run.VeilUnlocked && run.VeilCost == 0, "the Visage of the Dead God opens the Veil at level 1, at no mana cost");
        run.Unequip(ItemSlot.Mask);
        run.Bag.Remove(visage);
        run.Level = lvl;
    }

    async Task Shot(string name)
    {
        if (_shots == null || DisplayServer.GetName() == "headless") return;
        await _g.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        DirAccess.MakeDirRecursiveAbsolute(_shots);
        _g.GetViewport().GetTexture().GetImage().SavePng($"{_shots}/{name}.png");
        GD.Print($"[autotest] shot {name}");
    }

    void PickAll(int i = 0)
    {
        int guard = 0;
        while (_g.Hud.ChoiceOpen && guard++ < 50) _g.PickItem(i);
    }

    void ClearEnemiesNear(Area w, float r, DmgSource src = DmgSource.Player)
    {
        foreach (var e in w.Enemies.Where(e => e.Position.DistanceTo(_g.Player.Position) < r).ToList()) w.DamageEnemy(e, 99999, src);
        PickAll();
    }

    public async Task Run()
    {
        try
        {
            var mode = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--repro="))?.Substring(8);
            if (mode != null) await Repro(mode);
            else await Steps();
        }
        catch (Exception e)
        {
            GD.PrintErr($"[autotest] EXCEPTION {e}");
            _fails++;
        }
        GD.Print($"[autotest] {_checks - _fails}/{_checks} checks passed");
        GD.Print(_fails == 0 ? "AUTOTEST PASS" : "AUTOTEST FAIL");
        _g.QuitGame(_fails == 0 ? 0 : 1);
    }

    /// <summary>Every dungeon boss has its own stats and uses its own moves (and its enraged one below half health).</summary>
    async Task BossTests(Area w, bool shots = false)
    {
        _g.Player.God = true;
        _g.Run.HuntTimer = 9999;
        ClearLegion(w);
        var report = new System.Collections.Generic.List<string>();
        bool allOk = true;
        var hps = new System.Collections.Generic.HashSet<int>();
        foreach (var style in System.Enum.GetValues<DungeonStyle>())
        {
            _g.Teleport(FindOpenField(w, Area.ToTile(_g.Player.Position) + new Vector2I(30, 0), 10));
            await Wait(0.3);
            foreach (var e in w.Enemies.Where(e => e.Position.DistanceTo(_g.Player.Position) < 300).ToList()) { w.Enemies.Remove(e); e.QueueFree(); }
            var home = new Structure { Kind = StructureKind.Crypt, Style = style, Level = 6, Name = "test" };
            var boss = w.SpawnEnemy(EnemyKind.Boss, _g.Player.Position + new Vector2(70, 0), 6, home);
            hps.Add((int)boss.MaxHp);
            boss.Alert(_g.Player, _g.Player.Position);
            bool raged = false;
            for (int i = 0; i < 450 && boss.BossMovesUsed.Count < 4; i++)
            {
                _g.Run.Mana = _g.Run.MaxMana;
                if (!raged) boss.Hp = boss.MaxHp;   // nothing may kill it before it shows its moves
                else boss.Hp = Mathf.Max(boss.Hp, boss.MaxHp * 0.3f);
                if (!raged && boss.BossMovesUsed.Count >= 3) { raged = true; boss.Hp = boss.MaxHp * 0.4f; }
                if (shots && i == 30) await Shot($"boss_{style.ToString().ToLower()}");
                await Wait(0.1);
            }
            bool ok = boss.BossMovesUsed.Count >= 4 && boss.DisplayName == Bosses.Of(style).Name;
            allOk &= ok;
            report.Add($"{boss.DisplayName}: {boss.MaxHp:0} HP, {boss.Damage:0.0} dmg, {string.Join("/", boss.BossMovesUsed)}");
            foreach (var e in home.Spawned.OfType<Enemy>().Append(boss).Where(GodotObject.IsInstanceValid).ToList()) { w.Enemies.Remove(e); e.QueueFree(); }
            await Wait(0.2);
        }
        Check(allOk && hps.Count >= 7, "each dungeon boss has its own stats and all four of its moves: " + string.Join("; ", report));

        // A boss's shadow uses that boss's own moves.
        report.Clear();
        allOk = true;
        foreach (var style in System.Enum.GetValues<DungeonStyle>())
        {
            _g.Teleport(FindOpenField(w, Area.ToTile(_g.Player.Position) + new Vector2I(30, 0), 10));
            await Wait(0.3);
            foreach (var e in w.Enemies.Where(e => e.Position.DistanceTo(_g.Player.Position) < 300).ToList()) { w.Enemies.Remove(e); e.QueueFree(); }
            var shade = _g.Run.NewShade(EnemyKind.Boss, 6);
            shade.Name = Bosses.Of(style).Name;
            _g.Run.AddShade(shade);
            var m = w.SpawnMinion(_g.Player.Position + new Vector2(20, 0), shade);
            var foes = new List<Enemy>();
            for (int i = 0; i < 3; i++)
            {
                var e = w.SpawnEnemy(EnemyKind.Wolf, _g.Player.Position + new Vector2(80, -24 + i * 24), 3);
                e.Hp = e.MaxHp = 99999;
                foes.Add(e);
            }
            int want = 4;
            for (int i = 0; i < 400 && m.BossMovesUsed.Count < want; i++)
            {
                _g.Run.Mana = _g.Run.MaxMana;
                m.Hp = m.BossMovesUsed.Count >= 3 ? m.MaxHp * 0.4f : m.MaxHp;   // the Mycelium Mother regrows only when hurt
                foreach (var e in foes) e.Hp = e.MaxHp;
                await Wait(0.1);
            }
            bool ok = m.BossMovesUsed.Count >= want && m.Variant.Style == style;
            allOk &= ok;
            report.Add($"{m.Called}: {string.Join("/", m.BossMovesUsed)}");
            w.RecallAll(quiet: true);
            foreach (var e in w.Minions.Where(x => x.Summoner == m).ToList()) e.Hurt(99999);
            _g.Run.Shades.Clear();
            foreach (var e in foes.Where(GodotObject.IsInstanceValid).ToList()) { w.Enemies.Remove(e); e.QueueFree(); }
            await Wait(0.2);
        }
        Check(allOk, "each boss's shadow fights with that boss's own moves: " + string.Join("; ", report));
    }

    static int AreaFortressGold(int level) => Area.FortressGold(new Structure { Level = level });

    static int XpAt(int level) => new RunState(1) { Level = level }.XpToNext;

    /// <summary>Calls every shade back and empties the roster (between test sections).</summary>
    void ClearLegion(Area w)
    {
        w.RecallAll(quiet: true);
        _g.Run.Shades.Clear();
    }

    /// <summary>Reaping, storage, recall, levels and ranks, the stat formula, the Veil, and saving.</summary>
    /// <summary>Shades keep their creature's moves: the warden's shadow summons allied skeletons, and others use their specials.</summary>
    async Task ShadowMoveTests(Area w)
    {
        var warden = w.Minions.First(m => m.ShadowOf == EnemyKind.Boss);
        float wardenHp = warden.MaxHp;
        warden.Hp = warden.MaxHp = 99999;
        var foes = new List<Enemy>();
        for (int i = 0; i < 3; i++)
        {
            var e = w.SpawnEnemy(EnemyKind.Swordsman, w.RandomWalkableNear(warden.Position, 40, 70), 3);
            e.Hp = e.MaxHp = 99999;
            e.Alert(_g.Player, _g.Player.Position);
            foes.Add(e);
        }
        List<Minion> allies = new();
        for (int i = 0; i < 40 && allies.Count == 0; i++)
        {
            _g.Run.Mana = _g.Run.MaxMana;   // upkeep would send shades home otherwise
            await Wait(0.1);
            allies = w.Minions.Where(m => m.Summoner == warden).ToList();
        }
        Check(allies.Count == 2 && allies.All(m => m.ShadowOf == EnemyKind.Skeleton && m.Shade.Risen && m.Lifetime > 0) && !_g.Run.Shades.Contains(allies[0].Shade)
              && w.LegionOut == w.Minions.Count(m => !m.Shade.Risen),
            $"the warden's shadow summons allied skeletons ({allies.Count}), which take no place in the legion");
        await Wait(0.5);
        await Shot("21_warden_summons");
        foreach (var a in allies) a.Lifetime = 0.05f;
        await Wait(0.3);
        Check(allies.All(a => !GodotObject.IsInstanceValid(a) || a.Dead) && !w.Minions.Any(m => m.Summoner == warden), "summoned allies fade when their time runs out");
        foreach (var f in foes) if (GodotObject.IsInstanceValid(f) && !f.Dead) w.DamageEnemy(f, 99999, DmgSource.Player);

        // Every kind with a move uses it on your enemies.
        var kinds = new[] { EnemyKind.Wolf, EnemyKind.Skeleton, EnemyKind.Archer, EnemyKind.Bandit, EnemyKind.Slime };
        var shades = kinds.Select((k, i) => w.SpawnMinion(_g.Player.Position + new Vector2(-20 + i * 10, 0), k, 3)).ToList();
        foreach (var m in shades) m.Hp = m.MaxHp = 99999;
        for (int i = 0; i < 4; i++)
        {
            var e = w.SpawnEnemy(EnemyKind.Swordsman, w.RandomWalkableNear(_g.Player.Position, 40, 70), 3);
            e.Hp = e.MaxHp = 99999;
            e.Alert(_g.Player, _g.Player.Position);
            foes.Add(e);
        }
        for (int i = 0; i < 80 && shades.Any(m => m.AbilityUses == 0); i++) { _g.Run.Mana = _g.Run.MaxMana; await Wait(0.1); }
        var idle = shades.Where(m => m.AbilityUses == 0).Select(m => m.ShadowOf.ToString()).ToList();
        Check(idle.Count == 0, $"shades keep their moves: pounce, chop, arrow fan, knives and leap all used ({(idle.Count == 0 ? "all" : "idle: " + string.Join(", ", idle))})");
        foreach (var f in foes) if (GodotObject.IsInstanceValid(f) && !f.Dead) w.DamageEnemy(f, 99999, DmgSource.Player);
        foreach (var m in shades) { if (GodotObject.IsInstanceValid(m)) w.Dismiss(m); _g.Run.Shades.Remove(m.Shade); }

        // Hero shadows fight with the hero's own moves (the Paladin's and Duelist's charges among them),
        // without the gold warning markers.
        var heroes = new[] { EnemyKind.Paladin, EnemyKind.Duelist, EnemyKind.Ranger, EnemyKind.Champion }
            .Select((k, i) => w.SpawnMinion(_g.Player.Position + new Vector2(-15 + i * 10, 0), k, 5)).ToList();
        foreach (var m in heroes) m.Hp = m.MaxHp = 99999;
        foes.Clear();
        for (int i = 0; i < 4; i++)
        {
            var e = w.SpawnEnemy(EnemyKind.Shieldbearer, w.RandomWalkableNear(_g.Player.Position, 70, 110), 3);
            e.Hp = e.MaxHp = 99999;
            e.Alert(_g.Player, _g.Player.Position);
            foes.Add(e);
        }
        int marks = 0;
        for (int i = 0; i < 260 && heroes.Any(m => m.AbilityUses < 3 || (m.ShadowOf is EnemyKind.Paladin or EnemyKind.Duelist && m.Charges == 0)); i++)
        {
            _g.Run.Mana = _g.Run.MaxMana;
            await Wait(0.1);
            marks = Math.Max(marks, w.Entities.GetChildren().OfType<Telegraph>().Count());
            if (i == 30) await Shot("21b_hero_shadows");
        }
        Check(heroes.All(m => m.AbilityUses >= 3) && heroes.Where(m => m.ShadowOf is EnemyKind.Paladin or EnemyKind.Duelist).All(m => m.Charges > 0) && marks == 0,
            $"hero shadows use their hero moves without warning markers ({string.Join(", ", heroes.Select(m => $"{m.ShadowOf} {m.AbilityUses} moves {m.Charges} charges"))}; {marks} markers)");
        foreach (var f in foes) if (GodotObject.IsInstanceValid(f) && !f.Dead) w.DamageEnemy(f, 99999, DmgSource.Player);
        foreach (var m in heroes) { if (GodotObject.IsInstanceValid(m)) w.Dismiss(m); _g.Run.Shades.Remove(m.Shade); }
        foreach (var m in w.Minions.Where(m => m.Lifetime > 0).ToList()) w.Unsummon(m);
        _g.Run.Mana = _g.Run.MaxMana;
        warden.Hp = warden.MaxHp = wardenHp;
        await Wait(0.2);
    }

    async Task ShadowArmyTests(Area w, Corpse starter)
    {
        var run = _g.Run;
        var B = Balance.C;
        Check(run.ActiveCap == 5 && run.StorageCap == 13 && Mathf.Abs(run.ManaRegen - 0.5f) < 0.001f, $"5 shadows out and 13 stored at level 1; mana returns at one every two seconds ({run.ActiveCap}, {run.StorageCap}, {run.ManaRegen}/s)");
        Check(w.TryAbsorb(starter.Position) && run.SoulCount(EnemyKind.Wolf) == 1 && !w.Corpses.Contains(starter), "right-clicking the dead wolf reaps its shadow");
        float mana0 = run.Mana;
        Check(w.TrySummon(EnemyKind.Wolf, _g.Player.Position) && w.Minions.Count == 1 && run.SoulCount(EnemyKind.Wolf) == 0 && run.Mana <= mana0 - 11.9f,
            $"its shadow is summoned for mana ({mana0:0} -> {run.Mana:0})");
        var wolf = run.Shades[0];
        int corpses0 = w.Corpses.Count;
        w.KillMinion(w.Minions[0], false);
        await Wait(0.1);
        Check(w.Minions.Count == 0 && run.Shades.Contains(wolf) && wolf.Ready && w.Corpses.Count == corpses0,
            "a slain shadow is not lost: it is back in storage at once, with no cooldown");
        run.Mana = 13;
        Check(w.TrySummon(EnemyKind.Wolf, _g.Player.Position, quiet: true) && run.Mana < 1.1f, "it can be summoned again right away: mana is the only limit");
        Check(!w.TrySummon(EnemyKind.Wolf, _g.Player.Position, quiet: true), "...and with no mana left, nothing rises");
        w.Dismiss(w.Minions[0]);
        run.Mana = run.MaxMana;

        // Upkeep: every shade out costs mana per second, more for stronger sources.
        Check(Mathf.Abs(run.NewShade(EnemyKind.Slime, 1).Upkeep(run) - 0.2f) < 0.001f && Mathf.Abs(run.NewShade(EnemyKind.Villager, 1).Upkeep(run) - 0.2f) < 0.001f
              && Mathf.Abs(wolf.Upkeep(run) - 0.3f) < 0.001f && Mathf.Abs(run.NewShade(EnemyKind.Paladin, 1).Upkeep(run) - 0.875f) < 0.001f
              && Mathf.Abs(run.NewShade(EnemyKind.Champion, 1).Upkeep(run) - 1.75f) < 0.001f,
            "upkeep: slime 0.2/s, wolf 0.3/s, hero 0.875/s, Aurelion 1.75/s");
        var bigWolf = run.NewShade(EnemyKind.Wolf, 12);
        bigWolf.Rank = Shade.RankFor(12);
        Check(bigWolf.Upkeep(run) > wolf.Upkeep(run) * 1.2f, $"higher ranks cost more upkeep ({bigWolf.Upkeep(run):0.00}/s at {bigWolf.RankName})");
        run.Mana = 40;
        var up = w.SummonShade(wolf, _g.Player.Position + new Vector2(10, 0));
        float before = run.Mana;
        await Wait(1.0);
        float upDrain = before - run.Mana + run.ManaRegen * 1.0f;
        Check(upDrain > 0.2f && upDrain < 0.45f, $"a wolf out drains about 0.3 mana per second ({upDrain:0.00} in a second, before regen)");
        Check(Mathf.Abs(w.Upkeep - 0.3f) < 0.001f, "the HUD knows the legion's upkeep");
        run.Mana = 0.001f;
        await Wait(0.3);
        Check(!w.Minions.Contains(up) && wolf.Ready, "when mana runs dry, a shadow slips back into storage");

        // Out of combat, hurt shades heal with your mana.
        run.Mana = run.MaxMana;
        var hurt = w.SummonShade(wolf, _g.Player.Position + new Vector2(10, 0));
        hurt.Hurt(hurt.MaxHp * 0.5f);
        float hp0 = hurt.Hp, manaH = run.Mana;
        await Wait(1.5);
        Check(Mathf.Abs(hurt.Hp - hp0) < 0.01f, "no healing right after taking a hit");
        await Wait(3.0);
        Check(hurt.Hp > hp0 + 1 && run.Mana < manaH, $"after a few calm seconds it heals, paid in mana ({hp0:0.0} -> {hurt.Hp:0.0} HP)");
        w.Dismiss(hurt);
        run.Mana = run.MaxMana;

        // F with no formation, X recall, the active cap.
        run.Mana = 999;
        for (int i = 0; i < 3; i++) run.AddSoul(EnemyKind.Wolf, 1);
        Check(w.SummonFormation() == 4 && w.Minions.Count == 4, "F with no formation raises every ready shadow");
        Check(w.RecallAll(quiet: true) == 4 && w.Minions.Count == 0 && run.Shades.All(s => s.Ready), "X calls the whole legion back, ready to rise again");
        for (int i = 0; i < 6; i++) run.AddSoul(EnemyKind.Wolf, 1);
        int summoned = 0;
        for (int i = 0; i < 12; i++) { run.Mana = 999; if (w.TrySummon(EnemyKind.Wolf, _g.Player.Position, quiet: true)) summoned++; }
        Check(summoned == 5 && w.Minions.Count == 5, $"never more than 5 shadows out at once ({summoned})");
        w.RecallAll(quiet: true);
        run.Mana = 5;
        Check(!w.TrySummon(EnemyKind.Wolf, _g.Player.Position, quiet: true) && run.SoulCount(EnemyKind.Wolf) == 10, "no summon without the mana for it");
        run.Alloc[Stat.Legion] = 1;
        Check(run.ActiveCap == 7 && run.StorageCap == 17, "a Legion point gives +2 active and +4 storage");
        run.Alloc.Remove(Stat.Legion);

        // Reap odds.
        var at = _g.Player.Position + new Vector2(30, 0);
        var c1 = w.SpawnCorpse(at, EnemyKind.Bandit, 1);
        Check(Mathf.Abs(w.ReapChance(c1) - 0.55f) < 0.001f, $"a fresh same-level bandit: 70% - 15% will = 55% ({w.ReapChance(c1):0.000})");
        c1.Age = 15;
        Check(Mathf.Abs(w.ReapChance(c1) - 0.4625f) < 0.001f, $"halfway through the window the chance drops by 35% x 0.5^2 ({w.ReapChance(c1):0.000})");
        c1.Age = 0;
        c1.Level = 30;
        Check(Mathf.Abs(w.ReapChance(c1) - 0.01f) < 0.0001f, "the chance never goes below 1%");
        c1.Level = 1;
        run.Level = 40;
        Check(Mathf.Abs(w.ReapChance(c1) - 0.95f) < 0.0001f, "or above 95%");
        run.Level = 1;
        Check(!w.TryReap(c1, 0.999f) && !w.TryReap(c1, 0.999f) && !w.TryReap(c1, 0.999f) && !c1.Reapable && !w.TryReap(c1, 0f), "three failed tries and the soul escapes");
        var c2 = w.SpawnCorpse(at, EnemyKind.Bandit, 1);
        c2.Age = 31;
        Check(!c2.Reapable && !w.TryReap(c2, 0f), "after 30 seconds a body can't be reaped");
        var c3 = w.SpawnCorpse(at, EnemyKind.Villager, 1);
        Check(!c3.Reapable, "villagers can't be reaped (the unreapable list)");
        var c4 = w.SpawnCorpse(at, EnemyKind.Bandit, 1);
        int n0 = run.Shades.Count;
        Check(w.TryReap(c4, 0f) && run.Shades.Count == n0 + 1 && !w.Corpses.Contains(c4), "a successful reap adds the shadow");

        // Storage full: release one or skip the new shade.
        while (!run.StorageFull) run.AddSoul(EnemyKind.Slime, 1);
        var c5 = w.SpawnCorpse(at, EnemyKind.Spider, 1);
        Check(w.TryReap(c5, 0f) && _g.Hud.Legion.PendingShade?.Kind == EnemyKind.Spider && _g.GetTree().Paused && _g.Hud.LegionOpen && run.Shades.Count == run.StorageCap,
            "storage full: the roster opens to release a shadow or skip the new one");
        await Shot("05c_release");
        var victim = run.Shades.First(s => s.Kind == EnemyKind.Slime);
        _g.Hud.Legion.ReleaseShade(victim);
        Check(!run.Shades.Contains(victim) && run.Shades.Any(s => s.Kind == EnemyKind.Spider) && !_g.GetTree().Paused && _g.Hud.Legion.PendingShade == null,
            "releasing one keeps the new shadow");
        var c6 = w.SpawnCorpse(at, EnemyKind.Bat, 1);
        w.TryReap(c6, 0f);
        _g.CloseLegion();
        Check(!run.Shades.Any(s => s.Kind == EnemyKind.Bat) && !_g.GetTree().Paused, "Esc lets the new shadow go");

        // No one-by-one summoning; the roster is sorted by name then level; releasing closes the menu.
        Check(!InputMap.HasAction("summon") && !InputMap.HasAction("soul1") && !InputMap.HasAction("soul_next"), "there is no key to summon shadows one by one (F raises the legion)");
        run.Shades.Clear();
        var wB = run.AddSoul(EnemyKind.Wolf, 1);
        var wA = run.AddSoul(EnemyKind.Wolf, 1);
        wA.Level = 1;
        run.Level = 3;
        wB.Level = 3;
        run.AddSoul(EnemyKind.Bat, 1);
        var named2 = run.NewShade(EnemyKind.Paladin, 1, "Brannoc the Hollow");
        run.AddShade(named2);
        _g.OpenLegion();
        var order = _g.Hud.Legion.Roster.Select(x => $"{x.Title}:{x.Level}").ToList();
        Check(string.Join(",", order) == "Bat:1,Brannoc the Hollow:1,Wolf:3,Wolf:1", $"the roster is sorted by name, then level ({string.Join(", ", order)})");
        _g.Hud.Legion.Activate(wA);
        Check(wA.Ready && w.Minions.Count == 0, "clicking a stored shadow doesn't summon it");
        _g.Hud.Legion.ReleaseShade(wA);
        _g.Hud.Legion.ReleaseShade(wB);
        Check(!run.Shades.Contains(wA) && !run.Shades.Contains(wB) && _g.Hud.LegionOpen, "releasing shadows keeps the roster open, so several can go in a row");
        _g.CloseLegion();
        run.Level = 1;

        // Arise: from level 10 (7 with Early Riser), 50 mana raises every body in the ring round you for 5 seconds.
        ClearLegion(w);
        foreach (var c in w.Corpses.Where(c => !c.Permanent).ToList()) { w.Corpses.Remove(c); c.QueueFree(); }
        var body = w.SpawnCorpse(_g.Player.Position + new Vector2(30, 0), EnemyKind.Guard, 4);
        var ring = new System.Collections.Generic.List<Corpse> { body };
        for (int i = 0; i < 6; i++) ring.Add(w.SpawnCorpse(_g.Player.Position + Vector2.FromAngle(i * 1.05f) * 60, EnemyKind.Wolf, 2));
        var far2 = w.SpawnCorpse(_g.Player.Position + new Vector2(400, 0), EnemyKind.Wolf, 1);
        run.AriseCooldown = 0;
        run.Mana = 100;
        Check(!w.CastArise() && w.Corpses.Contains(body) && run.Mana == 100 && B.AriseLevel == 10, "Arise is locked before level 10");
        run.Level = 10;
        int stored0 = run.Shades.Count;
        Check(w.CastArise() && ring.All(c => !w.Corpses.Contains(c)) && w.Corpses.Contains(far2) && Mathf.Abs(run.Mana - 50) < 0.01f && B.AriseCost == 50
              && w.Minions.Count == ring.Count && w.Minions.All(m => m.Shade.Risen && Mathf.Abs(m.Lifetime - 5) < 0.01f) && run.Shades.Count == stored0,
            $"Arise raises all {ring.Count} bodies in the ring for 50 mana and 5 seconds; the one 400 px out stays down, nothing joins the roster");
        var risen = w.Minions.First(m => m.Shade.Kind == EnemyKind.Guard);
        var guardDef = Enemy.DefOf(EnemyKind.Guard);
        float livingHp = guardDef.Hp * (1 + 0.2f * 3);
        Check(Mathf.Abs(risen.MaxHp / livingHp - 0.30f) < 0.01f && risen.Shade.Upkeep(run) == 0 && w.Upkeep == 0,
            $"a risen shadow has 30% of the living guard's power ({risen.MaxHp:0} of {livingHp:0} HP) and costs no upkeep");
        Check(w.LegionOut == 0, $"the risen don't take places in the legion ({w.LegionOut} counted)");
        run.Mana = 100;
        var late = w.SpawnCorpse(_g.Player.Position + new Vector2(20, 0), EnemyKind.Wolf, 2);
        Check(!w.CastArise() && w.Corpses.Contains(late) && run.Mana == 100 && Mathf.Abs(run.AriseCooldown - 60) < 0.5f, $"then it rests for 60 seconds ({run.AriseCooldown:0}s left)");
        await Wait(5.3);
        Check(w.Minions.Count == 0, $"after 5 seconds the risen fall again ({w.Minions.Count} left)");
        run.AriseCooldown = 0;
        run.Mana = 40;
        Check(!w.CastArise() && w.Corpses.Contains(late), "it won't cast without 50 mana");
        w.Corpses.Remove(late); late.QueueFree();
        w.Corpses.Remove(far2); far2.QueueFree();
        Check(run.Shades.Count == stored0, "nothing the risen did added to the roster");
        run.Level = 1;

        // Levels and ranks.
        run.Shades.Clear();
        var sh = run.AddSoul(EnemyKind.Wolf, 1);
        Check(sh.XpToNext == 41 && sh.RankName == "Thrall", $"a new shadow is a level 1 Thrall, 41 XP to level 2 ({sh.XpToNext})");
        sh.GainXp(1000, 3);
        Check(sh.Level == 3, $"a shadow can't outgrow the necromancer's level ({sh.Level})");
        run.Level = 10;
        var msg = sh.GainXp(100000, 10);
        Check(sh.Level == 10 && sh.Rank == 2 && msg != null && msg.Contains("Wight"), $"it rises in rank at level thresholds ({msg})");
        var def = Enemy.DefOf(EnemyKind.Wolf);
        float expect = def.Hp * 0.5f * 1.7f * (1 + 0.2f * 9) * run.MinionHpMult + 0.05f * run.MaxHp;
        Check(Mathf.Abs(sh.MaxHp(run) - expect) < 0.01f, $"stats: base x 0.5 x rank x level + 5% of yours ({sh.MaxHp(run):0.0} HP)");
        float dmg0 = sh.Damage(run), hp0s = sh.MaxHp(run);
        run.Alloc[Stat.Power] = 5;
        run.Alloc[Stat.Legion] = 3;
        Check(sh.Damage(run) <= dmg0 + B.PlayerDmgShare * B.BoltPerPower * 5 + 0.001f && Mathf.Abs(sh.MaxHp(run) - hp0s) < 0.001f,
            $"stat points don't make shadows stronger (only a share of your bolt) ({dmg0:0.00} -> {sh.Damage(run):0.00})");
        run.Alloc.Remove(Stat.Power);
        run.Alloc.Remove(Stat.Legion);
        run.Shades.Clear();
        run.Level = 5;
        var killer = w.SpawnMinion(_g.Player.Position, EnemyKind.Wolf, 1);
        var prey = w.SpawnEnemy(EnemyKind.Slime, _g.Player.Position + new Vector2(0, 30), 1);
        w.DamageEnemy(prey, 99999, DmgSource.Minion, killer);
        Check(killer.Shade.Xp > 0 || killer.Shade.Level > 1, "the shadow that lands the kill gains XP");

        // The Veil of Night: locked until level 20, then 100 mana for 5 seconds of +20% damage and armor on every shade.
        run.Alloc[Stat.Mana] = 6;
        run.Mana = run.MaxMana;
        killer.Position = _g.Player.Position + new Vector2(300, 0);   // the Veil reaches shades anywhere
        Check(!w.CastVeil() && !run.VeilOn, "the Veil of Night is locked before level 20");
        run.Level = 20;
        run.Mana = run.MaxMana;
        float outside = killer.Damage;
        float hpBefore = killer.Hp;
        Check(w.CastVeil() && run.VeilOn && w.InVeil(killer.Position) && Mathf.Abs(run.MaxMana - 100 - run.Mana) < 0.01f, $"at level 20, V casts the Veil of Night for 100 mana ({run.Mana:0}/{run.MaxMana:0} left)");
        Check(Mathf.Abs(killer.Damage / outside - (1 + B.VeilDamage)) < 0.01f && B.VeilDamage == 0.2f, "every shade deals +20% damage in the Veil, even far from you");
        killer.Hurt(10);
        Check(Mathf.Abs(hpBefore - killer.Hp - 10 * (1 - B.VeilGuard)) < 0.6f && B.VeilGuard == 0.2f, $"and takes 20% less damage ({hpBefore - killer.Hp:0.0} of 10)");
        await Shot("06b_veil");
        Check(!w.CastVeil() && run.VeilOn, "V again does nothing while it lasts");
        await Wait(5.2);
        Check(!run.VeilOn && run.VeilCooldown > 0, $"after 5 seconds it ends ({run.VeilCooldown:0}s until the next)");
        run.VeilCooldown = 0;
        run.Mana = 99;
        Check(!w.CastVeil() && !run.VeilOn, "it won't cast without 100 mana");
        run.Alloc.Remove(Stat.Mana);
        run.Level = 1;

        // Save and load.
        w.RecallAll(quiet: true);
        var named = run.NewShade(EnemyKind.Paladin, 1, "Brannoc the Hollow");
        run.AddShade(named);
        named.Xp = 7;
        run.Presets[2].Add(new FormationSlot(EnemyKind.Wolf, new Vector2I(0, -2)));
        var savedGod = ItemGen.Create(ItemCatalog.Get("dead_god_visage"));
        run.Take(savedGod);
        Check(SaveGame.Save(_g) && SaveGame.Exists, "the game saves");
        var data = SaveGame.Read();
        var r2 = new RunState(data.Seed);
        SaveGame.ApplyRun(r2, data);
        var n2 = r2.Shades.FirstOrDefault(s => s.Name == "Brannoc the Hollow");
        Check(n2 != null && n2.Kind == EnemyKind.Paladin && n2.Unique && n2.Xp == 7 && n2.State == ShadeState.Stored
              && r2.Shades.Count == run.Shades.Count && r2.Shades.All(s => run.Shades.Any(o => o.Id == s.Id && o.Level == s.Level && o.Rank == s.Rank && o.Kind == s.Kind))
              && r2.Presets[2].Count == 1 && r2.Seed == run.Seed && r2.Level == run.Level,
            "loading brings back every shadow (kind, name, level, XP, rank, state) and the formations");
        var loadedGod = r2.Bag.FirstOrDefault(i => i.DefId == "dead_god_visage");
        Check(loadedGod != null && loadedGod.Rarity == Rarity.God && loadedGod.Icon == savedGod.Icon && loadedGod.Flavor == savedGod.Flavor
              && loadedGod.PowerOf(ItemPower.MinionDamage) == 300, "items come back from a save with their icon, flavour and powers");
        run.Bag.Remove(savedGod);
        SaveGame.Delete();
        Check(!SaveGame.Exists, "the save can be deleted");
        run.Presets[2].Clear();
        ClearLegion(w);
        run.Mana = run.MaxMana;
        foreach (var c in w.Corpses.ToList()) { w.Corpses.Remove(c); c.QueueFree(); }
    }

    /// <summary>--repro=tour: a quick look at every kind of place, for judging the art (tour_*.png).</summary>
    async Task Tour(Area w)
    {
        _g.Run.HuntTimer = 9999;
        var spawn = w.PlayerStart;
        _g.Teleport(spawn);
        w.SpawnMinion(_g.Player.Position + new Vector2(-16, 8), EnemyKind.Wolf, 2);
        w.SpawnMinion(_g.Player.Position + new Vector2(-22, -6), EnemyKind.Skeleton, 2);
        w.SpawnEnemy(EnemyKind.Slime, _g.Player.Position + new Vector2(70, 10));
        w.SpawnEnemy(EnemyKind.Bat, _g.Player.Position + new Vector2(90, -30));
        await Wait(0.6);
        _g.Player.FireBolt(_g.Player.Position + new Vector2(80, 0));
        await Wait(0.12);
        _g.Hud.Banner("", 0.01f);
        await Wait(0.05);
        await Shot("tour_spawn");
        ClearEnemiesNear(w, 400, DmgSource.Minion);
        ClearLegion(w);
        var tiles = Enumerable.Range(0, 160 * 160).Select(i => spawn + new Vector2I(i % 160 - 80, i / 160 - 80)).ToList();
        var forest = tiles.Where(t => w.TileAt(t) == Tile.Tree && w.Walkable(t + Vector2I.Down * 3)).OrderBy(t => ((Vector2)(t - spawn)).Length()).FirstOrDefault();
        _g.Teleport(forest + Vector2I.Down * 3);
        ClearEnemiesNear(w, 300);
        await Wait(0.8);
        _g.Hud.Banner("", 0.01f);
        await Wait(0.05);
        await Shot("tour_forest");
        var coast = tiles.Where(t => w.TileAt(t) == Tile.Sand && w.Walkable(t) && w.TileAt(t + new Vector2I(0, 3)) is Tile.Water or Tile.DeepWater)
            .OrderBy(t => ((Vector2)(t - spawn)).Length()).FirstOrDefault();
        _g.Teleport(coast);
        ClearEnemiesNear(w, 300);
        await Wait(0.8);
        _g.Hud.Banner("", 0.01f);
        await Wait(0.05);
        await Shot("tour_coast");
        var village = w.NearestVillage(spawn);
        _g.Teleport(village.ElderPos + new Vector2I(0, 3));
        await Wait(0.8);
        village.Alarmed = false;
        foreach (var e in w.Enemies.Where(e => e.Owner == village)) e.Calm();
        await Wait(0.4);
        _g.Hud.Banner("", 0.01f);
        await Wait(0.05);
        await Shot("tour_village");
        var crypt = w.NearestCrypt(spawn, uncleared: true);
        _g.Teleport(crypt.Entrance);
        await Wait(0.5);
        _g.Hud.Banner("", 0.01f);
        await Wait(0.05);
        await Shot("tour_entrance");
        var door = w.Interactables.FirstOrDefault(i => i.Prompt.StartsWith("Enter"));
        door?.OnUse(door);
        await Wait(1.2);
        foreach (var e in w.Enemies.Where(e => e.Position.DistanceTo(_g.Player.Position) < 60).ToList()) w.DamageEnemy(e, 99999, DmgSource.Minion);
        await Wait(0.3);
        _g.Hud.Banner("", 0.01f);
        await Wait(0.05);
        await Shot("tour_crypt");
        Check(true, "tour");
    }

    /// <summary>Small scenarios for chasing engine-level problems in exported builds.</summary>
    async Task Repro(string mode)
    {
        _g.StartRun(1234);
        await Wait(0.5);
        var w = _g.Current;
        _g.Player.God = true;
        if (mode.Contains("minion")) w.SpawnMinion(_g.Player.Position + new Vector2(8, 0), EnemyKind.Wolf, 1);
        if (mode.Contains("restart")) { _g.StartRun(1234); await Wait(0.5); w = _g.Current; }
        if (mode.Contains("save"))
        {
            Check(SaveGame.Save(_g), "saved");
            if (mode.Contains("load")) { _g.StartRun(1234, SaveGame.Read()); await Wait(0.5); }
            SaveGame.Delete();
        }
        if (mode.Contains("veil")) { _g.Run.Level = Math.Max(_g.Run.Level, 20); _g.Run.Alloc[Stat.Mana] = 6; _g.Run.Mana = _g.Run.MaxMana; _g.Current.CastVeil(); await Wait(0.5); }
        if (mode == "v29") { await V29Checks(w); return; }
        if (mode == "tactics")
            for (int k = 0; k < 3; k++) { _g.Teleport(Area.ToTile(_g.Player.Position) + new Vector2I(60, 20 * k)); await Wait(0.3); await TacticsTests(w); }
        if (mode == "soldiers")
            for (int k = 0; k < 6; k++) { _g.Teleport(Area.ToTile(_g.Player.Position) + new Vector2I(60, 20 * k)); await Wait(0.3); await SoldierTests(w); }
        if (mode == "v22")
        {
            // The career dialog.
            _g.ShowMenu(); await Wait(0.3);
            _g.Menu.ShowCareerReset(); _g.Menu.TypeCareer("CONFIRM"); await Wait(0.2); await Shot("v22_career");
            _g.Menu.HideCareerReset(); await Wait(0.1); await Shot("v22_menu");
            _g.ContinueFromMenu(); await Wait(0.4);
            w = _g.Current;
            _g.Player.God = true;
            // The boss exit, sealed then open.
            var crypt = w.NearestCrypt(Area.ToTile(_g.Player.Position), true);
            _g.EnterDungeon(crypt);
            await Wait(0.4);
            var inside = crypt.Interior;
            foreach (var e in w.Enemies.Where(e => e.Owner == inside && e.Kind != EnemyKind.Boss).ToList()) w.DamageEnemy(e, 99999, DmgSource.Explosion);
            var boss = w.Enemies.First(e => e.Kind == EnemyKind.Boss && e.Owner == inside);
            boss.Calm();
            _g.Player.Position = Area.ToWorld(inside.BossExit) + new Vector2(30, 30);
            await Wait(1.0);
            await Shot("v22_exit_sealed");
            w.DamageEnemy(boss, 99999, DmgSource.Player);
            PickAll();
            await Wait(4.5);
            _g.Player.Position = Area.ToWorld(inside.BossExit) + new Vector2(30, 30);
            await Wait(0.8);
            await Shot("v22_exit_open");
            _g.LeaveDungeon(inside);
            await Wait(0.4);
            // The three soldiers.
            _g.Teleport(FindOpenField(w, Area.ToTile(_g.Player.Position) + new Vector2I(40, 0), 9));
            await Wait(0.4);
            var p = _g.Player.Position;
            var sh = w.SpawnEnemy(EnemyKind.Shieldbearer, p + new Vector2(70, -30), 5);
            var sp = w.SpawnEnemy(EnemyKind.Guard, p + new Vector2(95, 10), 5);
            var sw = w.SpawnEnemy(EnemyKind.Swordsman, p + new Vector2(80, 40), 5);
            var ar = w.SpawnEnemy(EnemyKind.Archer, p + new Vector2(130, -20), 5);
            foreach (var e in new[] { sh, sp, sw, ar }) e.Alert(_g.Player, p);
            for (int i = 0; i < 40 && !w.Entities.GetChildren().OfType<Telegraph>().Any(t => t.Line != Vector2.Zero); i++) await Wait(0.05);
            await Wait(0.2);
            await Shot("v22_soldiers");
        }
        if (mode.Contains("ui"))
        {
            // The reworked screens and the decluttered HUD, one shot each.
            await Wait(0.6);
            await Shot("ui_hud");
            while (_g.Run.Level < 10) _g.GainXp(_g.Run.XpToNext);
            PickAll();
            var shown = new[] { "codex_infinitum", "worldender", "lich_king_crown", "gospel_of_rot", "plague_beak" }
                .Select(id => ItemCatalog.Get(id)).Where(d => d != null).Select(d => ItemGen.Create(d)).ToList();
            foreach (var it in shown) _g.Run.Take(it);
            _g.Run.Take(ItemGen.Roll(new Random(5), 5, Rarity.Rare));
            _g.Run.Equip(shown[2]);
            _g.OpenInventory(); await Wait(0.2); await Shot("ui_inventory_empty");
            _g.Hud.Inventory.Inspect(shown[0]); await Wait(0.2); await Shot("ui_inventory");
            _g.Hud.Inventory.Inspect(_g.Run.Bag.Last()); await Wait(0.2); await Shot("ui_inventory_rare");
            _g.CloseInventory();
            foreach (var k in new[] { EnemyKind.Wolf, EnemyKind.Wolf, EnemyKind.Archer, EnemyKind.Skeleton, EnemyKind.Bandit, EnemyKind.Guard }) _g.Run.AddSoul(k, 3);
            _g.OpenLegion();
            _g.Hud.Legion.SelectPreset(0);
            _g.Hud.Legion.Place(EnemyKind.Wolf, new Vector2I(-1, -2)); _g.Hud.Legion.Place(EnemyKind.Archer, new Vector2I(0, 2));
            await Wait(0.3); await Shot("ui_legion");
            _g.CloseLegion();
            Meta.D.Gold = 640;
            _g.ShowMenu(); await Wait(0.3);
            _g.Menu.ShowMarket(); await Wait(0.2); await Shot("ui_market");
            _g.Menu.ShowTab(false); await Wait(0.2); await Shot("ui_market_items");
            _g.ContinueFromMenu(); await Wait(0.3);
            Check(true, "repro ui");
            return;
        }
        if (mode.Contains("legion")) { _g.OpenLegion(); await Wait(0.3); _g.CloseLegion(); }
        if (mode.Contains("menu"))
        {
            Meta.D.Gold = 640; Meta.D.Runs = 3; Meta.D.BestLevel = 14; Meta.D.LastBanked = 212;
            Meta.Buy(Upgrade.Vitality); Meta.Buy(Upgrade.Scholar); Meta.Buy(Upgrade.EarlyRiser);
            Meta.BuyStock(1);
            _g.ShowMenu(); await Wait(0.4); await Shot("menu_main");
            _g.Menu.ShowMarket(); await Wait(0.2); await Shot("menu_upgrades");
            _g.Menu.ShowTab(false); await Wait(0.2); await Shot("menu_items");
            _g.ContinueFromMenu(); await Wait(0.3);
        }
        if (mode.Contains("arise"))
        {
            _g.Run.Level = 10;
            w.SpawnMinion(_g.Player.Position + new Vector2(-14, 6), EnemyKind.Wolf, 3);
            int i = 0;
            foreach (var k in new[] { EnemyKind.Guard, EnemyKind.Bandit, EnemyKind.Archer, EnemyKind.Wolf, EnemyKind.Guard })
                w.SpawnCorpse(_g.Player.Position + Vector2.FromAngle(i++ * 1.25f) * 40, k, 3);
            _g.Run.Mana = 50;
            w.CastArise();
            await Wait(0.8);
        }
        if (mode.Contains("fortress")) { await FortressTests(w, Area.ToTile(_g.Player.Position)); return; }
        if (mode.Contains("aurelion"))
        {
            var cit = w.Gen.StructureForRegion(w.Gen.CitadelRegion);
            _g.Teleport(cit.Entrance + new Vector2I(0, -4));
            await Wait(0.5);
            var ch = w.Enemies.First(e => e.Kind == EnemyKind.Champion);
            foreach (var e in w.Enemies.Where(e => Enemy.IsGuardKind(e.Kind)).ToList()) w.DamageEnemy(e, 99999, DmgSource.Minion);
            _g.Player.Position = ch.Position + new Vector2(0, 80);
            ch.Alert(_g.Player, _g.Player.Position);
            var knot = new System.Collections.Generic.List<Minion>();
            for (int i = 0; i < 5; i++) { var m = w.SpawnMinion(ch.Position + new Vector2(-30 + 6 * i, 24), EnemyKind.Wolf, 5); knot.Add(m); }
            for (int i = 0; i < 300; i++)
            {
                foreach (var m in knot) m.Hp = m.MaxHp = 999999;
                _g.Run.Mana = _g.Run.MaxMana;
                if (i % 10 == 0) GD.Print($"[aurelion] t{i / 10} moves {string.Join(",", ch.HeroMovesUsed)} out {knot.Count(m => w.Minions.Contains(m))} spread {knot.Max(a => knot.Max(b => a.Position.DistanceTo(b.Position))):0} d {knot.Average(m => m.Position.DistanceTo(ch.Position)):0}");
                if (i == 60 || i == 120 || i == 180) await Shot($"aurelion_{i / 10}");
                await Wait(0.1);
            }
            return;
        }
        if (mode.Contains("tour")) { await Tour(w); return; }
        if (mode.Contains("terrain")) { await Terrain(w); return; }
        if (mode.Contains("dungeons")) { await DungeonTour(w); return; }
        if (mode.Contains("bosses")) { await BossTests(w, true); return; }
        if (mode.Contains("summons")) { await SummonRepro(w); return; }
        if (mode.Contains("dstats"))
        {
            for (int seed = 1; seed <= 8; seed++)
            {
                var a = new Area();
                a.Init(_g, seed);
                var sp = a.Gen.Spawn;
                var all = a.Gen.StructuresNear(sp, 7).Where(x => x.Kind == StructureKind.Crypt).ToList();
                GD.Print($"[autotest] seed {seed}: " + string.Join(", ", System.Enum.GetValues<DungeonStyle>().Select(st =>
                {
                    var d = all.Where(x => x.Style == st).Select(x => ((Vector2)(x.Center - sp)).Length()).DefaultIfEmpty(-1).Min();
                    return $"{st} {d:0}";
                })) + $" | crypts {all.Count}, fortress {a.Gen.StructuresNear(sp, 7).Where(x => x.Kind == StructureKind.Fortress).Select(x => ((Vector2)(x.Center - sp)).Length()).DefaultIfEmpty(-1).Min():0}");
                a.Free();
            }
            Check(true, "dstats");
            return;
        }
        await Wait(1.0);
        await Shot("repro_" + mode);
        Check(true, "repro " + mode);
    }

    /// <summary>The blacksmith and bank open only to a conqueror; the inn takes a conqueror or a disguise.</summary>
    async Task VillageShopTests(Area w, Vector2I spawn, Structure first)
    {
        var villages = w.Gen.StructuresNear(spawn, 8).Where(x => x.Kind == StructureKind.Village).ToList();
        int Shops(Structure x) => (x.HasSmith ? 1 : 0) + (x.HasBank ? 1 : 0) + (x.HasInn ? 1 : 0);
        Check(villages.All(x => Shops(x) >= 1) && villages.Select(Shops).Distinct().Count() >= 2,
            $"every village has at least one of the blacksmith, bank and inn, in different mixes ({string.Join(" ", villages.Select(Shops))})");
        var v = villages.Where(x => x != first && x.VillagersKilled + x.GuardsKilled == 0 && Shops(x) == 3)
            .OrderBy(x => ((Vector2)(x.Center - spawn)).Length()).FirstOrDefault();
        if (v == null) { Check(false, "a second village for the shop tests"); return; }
        ClearLegion(w);
        while (_g.Run.Bag.Count > RunState.BagSize - 3) _g.Run.Bag.RemoveAt(0);   // room for the mask and the smith's item
        var mask = ItemGen.LivingMask(_g.Run.Level);
        _g.Run.Take(mask);
        _g.Run.Equip(mask);   // masked before they can see you
        _g.Teleport(Outside(w, v, spawn));
        await Wait(0.5);
        Interactable Shop(Vector2I at) => w.Interactables.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Position == Area.ToWorld(at));
        var smith = Shop(v.BlacksmithPos);
        var bank = Shop(v.BankPos);
        var inn = Shop(v.InnPos);
        Check(smith != null && bank != null && inn != null && v.Props.Any(p => p.obj == Obj.Blacksmith) && v.Props.Any(p => p.obj == Obj.Bank) && v.Props.Any(p => p.obj == Obj.Inn),
            $"{v.Name} has a blacksmith, a bank and an inn");
        if (smith == null || bank == null || inn == null) return;

        // Disguised and unseen: the inn will take your gold. The smith and the bank stay shut.
        _g.Player.God = true;
        _g.Teleport(v.InnPos + new Vector2I(0, 1));
        await Wait(0.4);
        _g.Run.Gold = 200;
        _g.Run.Hp = 5;
        inn.OnUse(inn);
        Check(_g.Run.Hp == _g.Run.MaxHp && _g.Run.Gold == 200 - Area.InnCost(v), $"disguised, the inn heals you for {Area.InnCost(v)} gold (disguised {_g.Run.Disguised}, alarmed {v.Alarmed})");
        smith.OnUse(smith);
        bank.OnUse(bank);
        Check(!_g.Hud.ChoiceOpen && _g.Run.Gold == 200 - Area.InnCost(v) && !v.SmithLooted && !v.BankLooted && smith.Text.Contains("barred") && bank.Text.Contains("bolted"),
            $"the blacksmith and bank stay shut while {Area.HumansLeft(v)} humans live");
        _g.Teleport(v.BlacksmithPos + new Vector2I(0, 1));
        await Wait(0.3);
        await Shot("12b_blacksmith");
        _g.Teleport(v.InnPos + new Vector2I(0, 1));
        _g.Run.Unequip(ItemSlot.Mask);
        await Wait(0.3);
        _g.Run.Hp = 5;
        inn.OnUse(inn);
        Check(_g.Run.Hp == 5 && inn.Text.Contains("closed"), "without the mask the innkeeper turns you away");

        // Kill every human: the village is yours.
        for (int round = 0; round < 6 && !Area.Conquered(v); round++)
        {
            foreach (var e in w.Enemies.Where(e => e.Owner == v).ToList()) w.DamageEnemy(e, 99999, DmgSource.Player);
            PickAll();
            await Wait(0.2);
        }
        Check(Area.Conquered(v), $"every human in {v.Name} is dead ({Area.HumansLeft(v)} left)");
        int bagBefore = _g.Run.Bag.Count, goldBefore = _g.Run.Gold;
        smith.OnUse(smith);
        bool offered = _g.Hud.ChoiceOpen;
        PickAll();
        Check(offered && v.SmithLooted && _g.Run.Bag.Count == bagBefore + 1, $"the conquered blacksmith gives up an item ({_g.Run.Bag.LastOrDefault()?.Name})");
        bank.OnUse(bank);
        Check(_g.Run.Gold == goldBefore + Area.BankGold(v) && v.BankLooted, $"raiding the bank pays {Area.BankGold(v)} gold");
        smith.OnUse(smith);
        bank.OnUse(bank);
        PickAll();
        Check(_g.Run.Gold == goldBefore + Area.BankGold(v) && _g.Run.Bag.Count == bagBefore + 1, "each can be looted only once");
        _g.Run.Hp = 5;
        inn.OnUse(inn);
        Check(_g.Run.Hp == _g.Run.MaxHp, "the conquered inn lets you rest without a disguise");
        _g.Teleport(v.BankPos + new Vector2I(0, 1));
        await Wait(0.4);
        await Shot("12c_bank");
        _g.Player.God = false;
        _g.Run.Hp = _g.Run.MaxHp;
        _g.Hud.HideDialogue();
    }

    /// <summary>Swordsmen cut wide then stand winded; spearmen charge down a narrow lane; shieldbearers raise their shields.</summary>
    async Task SoldierTests(Area w)
    {
        ClearLegion(w);
        var back = Area.ToTile(_g.Player.Position);
        _g.Teleport(FindOpenField(w, back + new Vector2I(30, 0), 9));
        await Wait(0.4);
        var at = _g.Player.Position;

        // Swordsman: one wide cut catches two shades side by side, then he stands still for a second.
        var sw = w.SpawnEnemy(EnemyKind.Swordsman, at + new Vector2(40, 0), 3);
        var m1 = w.SpawnMinion(at + new Vector2(24, -7), EnemyKind.Skeleton, 30);
        var m2 = w.SpawnMinion(at + new Vector2(24, 7), EnemyKind.Skeleton, 30);
        sw.Alert(m1, m1.Position);
        bool both = false, stood = false;
        for (int i = 0; i < 60 && !(both && stood); i++)
        {
            await Wait(0.05);
            if (m1.Hp < m1.MaxHp && m2.Hp < m2.MaxHp) both = true;
            if (sw.Winded && !stood)
            {
                var p0 = sw.Position;
                await Wait(0.6);
                stood = sw.Winded && sw.Position.DistanceTo(p0) < 2;
            }
        }
        Check(both && stood && Enemy.DefOf(EnemyKind.Swordsman).Speed > Enemy.DefOf(EnemyKind.Guard).Speed,
            $"a swordsman's wide cut hits two shades ({m1.Hp:0}/{m1.MaxHp:0}, {m2.Hp:0}/{m2.MaxHp:0}) and he stands winded after it ({stood})");
        w.DamageEnemy(sw, 99999, DmgSource.Player, pierce: true);
        ClearLegion(w);

        // Spearman: from range he marks a narrow lane, then charges down it.
        var sp = w.SpawnEnemy(EnemyKind.Guard, at + new Vector2(90, 0), 3);
        sp.Alert(_g.Player, _g.Player.Position);
        float lane = 99;
        for (int i = 0; i < 60 && sp.Charges < 1; i++)
        {
            await Wait(0.05);
            foreach (var t in w.Entities.GetChildren().OfType<Telegraph>().Where(t => t.Line != Vector2.Zero && t.Position.DistanceTo(sp.Position) < 12))
                lane = Math.Min(lane, t.Radius);
        }
        Check(sp.Charges >= 1 && lane <= 3 && sp.DisplayName == "Spearman", $"the spearman charges down a narrow lane ({sp.Charges} charge, lane {lane} px wide each side)"
            + (sp.Charges < 1 ? $" {sp.DebugState} dead {_g.Player.Dead} disguised {_g.Run.Disguised}" : ""));
        w.DamageEnemy(sp, 99999, DmgSource.Player, pierce: true);

        // Shieldbearer: out of reach he raises his shield; frontal blows do a quarter, piercing shots and blows from behind go through.
        var sh = w.SpawnEnemy(EnemyKind.Shieldbearer, at + new Vector2(110, 0), 3);
        sh.Alert(_g.Player, _g.Player.Position);
        for (int i = 0; i < 20 && !sh.ShieldUp; i++) await Wait(0.05);
        float hp0 = sh.Hp;
        w.DamageEnemy(sh, 40, DmgSource.Player, from: _g.Player.Position);
        float front = hp0 - sh.Hp;
        hp0 = sh.Hp;
        w.DamageEnemy(sh, 40, DmgSource.Player, pierce: true, from: _g.Player.Position);
        float pierced = hp0 - sh.Hp;
        hp0 = sh.Hp;
        w.DamageEnemy(sh, 40, DmgSource.Minion, from: sh.Position + (sh.Position - _g.Player.Position).Normalized() * 20);
        float behind = hp0 - sh.Hp;
        Check(sh.ShieldUp && sh.Pose == 4 && sh.Blocks == 1 && Mathf.Abs(front - pierced * 0.25f) < 0.1f && Mathf.Abs(behind - pierced) < 0.1f,
            $"a raised shield turns frontal blows ({front:0.0} of {pierced:0.0}); piercing shots and blows from behind go through ({behind:0.0})");
        await Shot("22b_shieldbearer");
        sh.Position = _g.Player.Position + new Vector2(14, 0);
        for (int i = 0; i < 20 && sh.ShieldUp; i++) await Wait(0.05);
        Check(!sh.ShieldUp, "in reach, he lowers the shield to fight");
        w.DamageEnemy(sh, 99999, DmgSource.Player, pierce: true);
        PickAll();
        _g.Teleport(back);
        await Wait(0.4);
    }

    /// <summary>Packs surround you, the hurt fall back to their friends, shades focus fire and fall back to you.</summary>
    async Task TacticsTests(Area w)
    {
        ClearLegion(w);
        var back = Area.ToTile(_g.Player.Position);
        _g.Teleport(FindOpenField(w, back + new Vector2I(-30, 10), 10));
        await Wait(0.4);
        var at = _g.Player.Position;

        // A pack of skeletons fans out around you instead of queueing on one side.
        var pack = new System.Collections.Generic.List<Enemy>();
        for (int i = 0; i < 4; i++)
        {
            var e = w.SpawnEnemy(EnemyKind.Skeleton, at + new Vector2(90, -12 + 8 * i), 3);
            e.Hp = e.MaxHp = 99999;
            e.Alert(_g.Player, at);
            pack.Add(e);
        }
        float span = 0;
        for (int i = 0; i < 40; i++)
        {
            await Wait(0.1);
            _g.Player.Position = at;
            var angles = pack.Where(e => e.Position.DistanceTo(at) < 40).Select(e => (e.Position - at).Angle()).OrderBy(a => a).ToList();
            if (angles.Count >= 3) span = Math.Max(span, Mathf.RadToDeg(angles.Last() - angles.First()));
        }
        Check(span > 60, $"a pack spreads round its target instead of lining up ({span:0} degrees between the outermost)");
        await Shot("23_flanking");
        foreach (var e in pack) w.DamageEnemy(e, 999999, DmgSource.Explosion);
        PickAll();

        // A badly hurt bandit breaks off and calls its friends in.
        var bandit = w.SpawnEnemy(EnemyKind.Bandit, at + new Vector2(30, 0), 3);
        var friend = w.SpawnEnemy(EnemyKind.Skeleton, at + new Vector2(150, 30), 3);
        bandit.Alert(_g.Player, at);
        await Wait(0.3);
        w.DamageEnemy(bandit, bandit.MaxHp * 0.75f, DmgSource.Explosion);
        bool fell = false;
        float d0 = bandit.Position.DistanceTo(_g.Player.Position), d1 = d0;
        for (int i = 0; i < 12 && !fell; i++) { await Wait(0.1); fell = bandit.Regrouping; }
        await Wait(0.8);
        d1 = bandit.Position.DistanceTo(_g.Player.Position);
        Check(fell && d1 > d0 && friend.Aggro, $"a badly hurt bandit falls back ({d0:0} to {d1:0} px away) and its friend joins in ({friend.Aggro})");
        w.DamageEnemy(bandit, 99999, DmgSource.Explosion);
        w.DamageEnemy(friend, 99999, DmgSource.Explosion);
        PickAll();

        // Shades go for the foe that's nearly dead, and a badly hurt shade falls back to you.
        // (skeletons: they neither lunge nor run, so only the shades' choice is tested)
        var fresh = w.SpawnEnemy(EnemyKind.Skeleton, at + new Vector2(60, -20), 3);
        var hurt = w.SpawnEnemy(EnemyKind.Skeleton, at + new Vector2(60, 20), 3);
        fresh.Hp = fresh.MaxHp = hurt.MaxHp = 9999;
        hurt.Hp = 1500;
        fresh.Alert(_g.Player, at);   // both after you: "protect the master" weighs them the same
        hurt.Alert(_g.Player, at);
        var squad = Enumerable.Range(0, 3).Select(i => w.SpawnMinion(at + new Vector2(20, -8 + 8 * i), EnemyKind.Skeleton, 20)).ToList();
        foreach (var m in squad) m.Hp = m.MaxHp = 99999;
        await Wait(0.8);
        int onHurt = squad.Count(m => m.Foe == hurt);
        var wounded = squad[0];
        wounded.Hp = wounded.MaxHp * 0.2f;
        bool retreated = false;
        for (int i = 0; i < 10 && !retreated; i++) { await Wait(0.1); retreated = wounded.FallingBack; }
        await Wait(0.8);
        Check(onHurt >= 2 && retreated && wounded.Position.DistanceTo(_g.Player.Position) < 40,
            $"shades focus the wounded foe ({onHurt} of 3) and a badly hurt shade falls back to you ({retreated})");
        w.DamageEnemy(fresh, 99999, DmgSource.Explosion);
        w.DamageEnemy(hurt, 99999, DmgSource.Explosion);
        PickAll();
        ClearLegion(w);
        _g.Teleport(back);
        await Wait(0.4);
    }

    /// <summary>Fortresses. Walls keep you out; a disguise walks you in; a boss's shadow smashes a way in.</summary>
    async Task FortressTests(Area w, Vector2I spawn)
    {
        var f = w.Gen.StructuresNear(spawn, 9).Where(x => x.Kind == StructureKind.Fortress)
            .OrderBy(x => ((Vector2)(x.Center - spawn)).Length()).FirstOrDefault();
        if (f == null) { Check(false, "a fortress exists near spawn"); return; }
        float dist = ((Vector2)(f.Center - w.Gen.Spawn)).Length();
        int land = WorldGen.LevelAt(dist);
        Check(f.Level > land && w.Walkable(f.Entrance) && !w.Walkable(f.Door + Vector2I.Up) && !w.PathExists(f.Entrance, f.Arrival, 60),
            $"{f.Name} is walled shut, level {f.Level} where villages are level {land}");

        ClearLegion(w);
        _g.Player.God = true;
        _g.Run.HuntTimer = 9999;
        while (_g.Run.Bag.Count > RunState.BagSize - 3) _g.Run.Bag.RemoveAt(0);
        var mask = ItemGen.LivingMask(_g.Run.Level);
        _g.Run.Take(mask);
        _g.Run.Equip(mask);
        _g.Teleport(f.Entrance + new Vector2I(0, 2));
        await Wait(0.8);
        await Shot("18_fortress_gate");
        var knights = w.Enemies.Count(e => e.Owner == f && e.Kind == EnemyKind.Knight);
        var posted = w.Enemies.Count(e => e.Owner == f && e.Kind == EnemyKind.Archer && e.Stationed);
        Check(knights >= 4 && posted == 4, $"the garrison: {knights} knights, {posted} archers in the towers, {w.Enemies.Count(e => e.Owner == f && Enemy.IsGuardKind(e.Kind))} guards");
        var gate = w.Interactables.First(i => i.Position == Area.ToWorld(f.Door));
        gate.OnUse(gate);
        await Wait(1.2);
        bool Within() => f.Contains(Area.ToTile(_g.Player.Position)) && Area.ToTile(_g.Player.Position).Y < f.Door.Y - 1;
        Check(Within() && !f.Alarmed && !w.Enemies.Any(e => e.Owner == f && e.Aggro), $"disguised, the sentries let you in ({gate.Text})");
        await Shot("18b_fortress_inside");
        var armory = w.Interactables.First(i => i.Position == Area.ToWorld(f.BlacksmithPos));
        armory.OnUse(armory);
        Check(!f.SmithLooted && !_g.Hud.ChoiceOpen && armory.Text.Contains("locked"), "the armory stays locked while the garrison lives");
        var leave = w.Interactables.First(i => i.Prompt.StartsWith("Leave through"));
        leave.OnUse(leave);
        await Wait(0.4);
        _g.Run.Unequip(ItemSlot.Mask);
        gate.OnUse(gate);
        await Wait(0.4);
        Check(!Within(), "without the mask the gate stays shut");

        // A dungeon boss's shadow smashes through a weak section of wall.
        var (wall, outside) = f.Breaches[0];
        _g.Teleport(outside + new Vector2I(-2, 0));
        await Wait(0.4);
        var weak = w.Interactables.First(i => i.Position == Area.ToWorld(outside));
        weak.OnUse(weak);
        Check(f.Breached == 0 && weak.Text == "Cracked wall", "a cracked wall needs a boss to break it");
        var risenBoss = w.RaiseRisen(EnemyKind.Boss, 5, _g.Player.Position + new Vector2(-16, 0));
        await Wait(0.1);
        Check(weak.Text == "Cracked wall" && w.WallBreaker == null, "a risen boss body can't smash the wall: it takes a reaped and summoned boss shadow");
        w.KillMinion(risenBoss, false);
        await Wait(0.1);
        _g.Run.Mana = _g.Run.MaxMana;
        w.SpawnMinion(_g.Player.Position + new Vector2(-16, 0), EnemyKind.Boss, 5);
        await Wait(0.2);
        string order = weak.Text;
        Check(Enumerable.Range(0, f.Breaches.Count).All(i => w.CracksOn(f, i) != null), "every weak wall section shows its cracks");
        await Shot("18bb_fortress_cracks");
        weak.OnUse(weak);
        await Wait(1.0);
        _g.Run.Mana = _g.Run.MaxMana;
        Check((f.Breached & 1) != 0 && w.TileAt(wall.Position) == Tile.Dirt && w.PathExists(outside, f.Arrival, 60) && f.Alarmed && w.CracksOn(f, 0) == null,
            $"'{order}': the wall comes down and the garrison takes up arms");
        await Wait(1.5);
        await Shot("18c_fortress_breach");
        var archers = w.Enemies.Where(e => e.Owner == f && e.Stationed).ToList();
        Check(archers.Count > 0 && archers.All(a => a.Position.DistanceTo(a.Home) < 16), "tower archers hold their posts");

        // Walls stop shots and sight; the towers' battlements don't, so tower archers can be shot down,
        // and only shades that shoot go after them.
        var yard = Area.ToWorld(f.ElderPos);
        var outsideGate = Area.ToWorld(f.Entrance + new Vector2I(0, 2));
        Check(Tiles.BlocksShots(Tile.Rampart) && Tiles.BlocksShots(Tile.Gate) && !Tiles.BlocksShots(Tile.Battlement)
              && !Nav.Sight(w, outsideGate, yard) && Nav.CrossesFortressWall(w, outsideGate, yard), "fortress walls and the gate stop shots and sight");
        ClearLegion(w);
        var tower = archers.OrderBy(a => a.Position.DistanceTo(_g.Player.Position)).First();
        var corner = Area.ToWorld(f.Origin + new Vector2I(f.Size.X / 2, f.Size.Y / 2));
        var awayDir = (tower.Position - corner).Normalized();
        var standAt = tower.Position + awayDir * 64;
        for (float dd = 48; dd <= 110; dd += 4)   // open ground to shoot from (not a rock)
        {
            var p = tower.Position + awayDir * dd;
            if (w.Walkable(Area.ToTile(p)) && !w.BlocksShot(p + new Vector2(0, 4))) { standAt = p; break; }
        }
        _g.Player.Position = standAt;
        float towerHp = tower.Hp;
        bool shot = false;
        for (int i = 0; i < 4 && !shot; i++)   // an archer may sidestep one
        {
            w.SpawnProjectile(standAt, (tower.Position - standAt).Normalized() * 220, 5, true);
            await Wait(0.5);
            shot = tower.Dead || tower.Hp < towerHp;
        }
        // Only the tower archer is left near the shades, so whatever they pick is down to the rule.
        foreach (var e in w.Enemies.ToList())
            if (!e.Stationed && !e.Dead && (e.Owner == f || e.Position.DistanceTo(standAt) < 300)) w.DamageEnemy(e, 99999, DmgSource.Player);
        PickAll();
        await Wait(0.1);
        var melee = w.SpawnMinion(standAt + new Vector2(8, 0), EnemyKind.Skeleton, 20);
        var shooter = w.SpawnMinion(standAt + new Vector2(-8, 0), EnemyKind.Archer, 20);
        melee.Hp = melee.MaxHp = shooter.Hp = shooter.MaxHp = 99999;
        await Wait(1.0);
        Check(shot && melee.Foe?.Stationed != true && (tower.Dead || shooter.Foe?.Stationed == true),
            $"a bolt over the battlements hits the tower archer ({towerHp:0} to {tower.Hp:0}); the skeleton leaves it alone ({melee.Foe?.Kind}), the archer shade shoots at it ({shooter.Foe?.Kind}, stationed {shooter.Foe?.Stationed}, {shooter.Foe?.Position.DistanceTo(shooter.Position):0} px)");
        await Shot("18e_tower_archer");
        ClearLegion(w);
        _g.Player.Position = Area.ToWorld(outside + new Vector2I(-2, 0));

        // Kill the garrison; the armory and treasury open.
        for (int round = 0; round < 6 && !Area.Conquered(f); round++)
        {
            foreach (var e in w.Enemies.Where(e => e.Owner == f).ToList()) w.DamageEnemy(e, 99999, DmgSource.Player);
            PickAll();
            await Wait(0.2);
        }
        Check(Area.Conquered(f), $"the garrison of {f.Name} is dead ({Area.HumansLeft(f)} left)");
        int bag = _g.Run.Bag.Count, gold = _g.Run.Gold;
        armory.OnUse(armory);
        bool offered = _g.Hud.ChoiceOpen;
        PickAll();
        var treasury = w.Interactables.First(i => i.Position == Area.ToWorld(f.BankPos));
        treasury.OnUse(treasury);
        Check(offered && _g.Run.Bag.Count == bag + 1 && _g.Run.Bag.Last().Rarity >= Rarity.Rare && _g.Run.Gold == gold + Area.FortressGold(f),
            $"the armory gives a {_g.Run.Bag.LastOrDefault()?.Rarity} item and the treasury {Area.FortressGold(f)} gold");
        _g.Teleport(f.Arrival);
        await Wait(0.5);
        await Shot("18d_fortress_taken");

        // Leaving and coming back: the breach is still there.
        _g.Teleport(f.Entrance + new Vector2I(400, 0));
        await Wait(0.4);
        _g.Teleport(f.Entrance);
        await Wait(0.4);
        Check(w.TileAt(wall.Position) == Tile.Dirt && f.Active, "the breach stays open");
        ClearLegion(w);
        _g.Player.God = false;
        _g.Run.Hp = _g.Run.MaxHp;
        _g.Hud.HideDialogue();
    }

    /// <summary>--repro=summons: a warden's shadow calls skeletons; do they fight?</summary>
    async Task SummonRepro(Area w)
    {
        _g.Player.God = true;
        _g.Run.HuntTimer = 9999;
        var at = FindOpenField(w, w.PlayerStart + new Vector2I(-40, 30), 9);
        _g.Teleport(at);
        await Wait(0.3);
        ClearEnemiesNear(w, 600);
        var warden = w.SpawnMinion(_g.Player.Position + new Vector2(10, 0), EnemyKind.Boss, 5);
        var foes = new System.Collections.Generic.List<Enemy>();
        for (int i = 0; i < 4; i++)
        {
            var e = w.SpawnEnemy(EnemyKind.Wolf, _g.Player.Position + new Vector2(70, -30 + i * 20), 1);
            e.MaxHp = e.Hp = 99999;
            foes.Add(e);
        }
        for (int t = 0; t < 100; t++)
        {
            _g.Run.Mana = _g.Run.MaxMana;
            await Wait(0.1);
            if (t % 10 == 0)
                GD.Print($"[autotest] t{t / 10}: " + string.Join("; ", w.Minions.Where(m => m.Summoner != null).Select(m => $"hp {m.Hp:0}/{m.MaxHp:0} dealt {m.DamageDealt:0} d {m.Position.DistanceTo(foes[0].Position):0} foe {m.DebugFoe}")) + $" | warden uses {warden.AbilityUses}");
        }
        foreach (var m in w.Minions)
            GD.Print($"[autotest] minion {m.ShadowOf} summoned {m.Summoner != null} dealt {m.DamageDealt:0} pos {m.Position - _g.Player.Position} life {m.Lifetime:0.0}");
        await Shot("repro_summons");
        Check(w.Minions.Where(m => m.Summoner != null).Any(m => m.DamageDealt > 0), "summoned skeletons fight");
    }

    /// <summary>--repro=dungeons: the entrance, a hall and the boss room of each of the six newer dungeon kinds.</summary>
    async Task DungeonTour(Area w)
    {
        _g.Player.God = true;
        _g.Run.HuntTimer = 9999;
        var spawn = w.PlayerStart;
        foreach (var style in System.Enum.GetValues<DungeonStyle>().Where(st => st >= DungeonStyle.IceCave))
        {
            var d = w.Gen.StructuresNear(spawn, 8).Where(x => x.Kind == StructureKind.Crypt && x.Style == style).OrderBy(x => x.Entrance.DistanceSquaredTo(spawn)).FirstOrDefault();
            if (d == null) continue;
            _g.Teleport(d.Entrance);
            await Wait(0.6);
            await Shot($"dt_{style.ToString().ToLower()}_a");
            _g.EnterDungeon(d);
            await Wait(0.4);
            _g.Player.Position = Area.ToWorld(d.Interior.SpawnPoints[d.Interior.SpawnPoints.Count / 2]);
            await Wait(1.2);
            await Shot($"dt_{style.ToString().ToLower()}_b");
            _g.Player.Position = Area.ToWorld(d.Interior.BossPos) + new Vector2(0, 40);
            foreach (var e in w.Enemies.Where(e => e.Kind != EnemyKind.Boss).ToList()) w.DamageEnemy(e, 99999, DmgSource.Explosion);
            await Wait(1.8);
            await Shot($"dt_{style.ToString().ToLower()}_c");
            _g.LeaveDungeon(d.Interior);
            await Wait(0.3);
        }
        Check(true, "dungeon tour");
    }

    /// <summary>--repro=terrain: a 1px-per-tile map around spawn (terrain_map.png) and how long each chunk row takes to stream in.</summary>
    async Task Terrain(Area w)
    {
        const int R = 200;
        var img = Image.CreateEmpty(R * 2, R * 2, false, Image.Format.Rgb8);
        var spawn = w.PlayerStart;
        for (int y = -R; y < R; y++)
            for (int x = -R; x < R; x++)
                img.SetPixel(x + R, y + R, TerrainColour(w.TileAt(spawn + new Vector2I(x, y))));
        if (_shots != null) { DirAccess.MakeDirRecursiveAbsolute(_shots); img.SavePng($"{_shots}/terrain_map.png"); }
        double worst = 0, total = 0; int steps = 0;
        var start = _g.Player.Position;
        for (int i = 1; i <= 24; i++)
        {
            _g.Player.Position = start + new Vector2(i * Area.Chunk * Tiles.Size * 0.5f, 0);
            ulong t0 = Time.GetTicksUsec();
            w.Stream();
            double ms = (Time.GetTicksUsec() - t0) / 1000.0;
            worst = Mathf.Max((float)worst, (float)ms); total += ms; steps++;
            await _g.ToSignal(_g.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        GD.Print($"[autotest] terrain stream: worst {worst:F1} ms, mean {total / steps:F1} ms per step");
        await Wait(0.5);
        await Shot("repro_terrain");
        Check(true, "repro terrain");
    }

    static Color TerrainColour(Tile t) => t switch
    {
        Tile.Grass => new Color("4c7a34"), Tile.Grass2 => new Color("5a8a3c"), Tile.TallGrass => new Color("7a9a40"),
        Tile.Tree => new Color("1e4a22"), Tile.Forest => new Color("2c5a2a"), Tile.Water => new Color("3a6aa8"),
        Tile.DeepWater => new Color("1e3a78"), Tile.Sand => new Color("d8c080"), Tile.Rock => new Color("7a7470"),
        Tile.Dirt => new Color("8a6a40"), _ => new Color("c040c0"),
    };

    async Task Steps()
    {
        GenerationSweep();

        _g.StartRun(1234);
        var w = _g.Current;
        _g.Player.God = true;
        _g.Run.HuntTimer = 9999; // the hunt is tested on its own below
        await Wait(0.5);
        var spawn = w.PlayerStart;
        var starter = w.Corpses.FirstOrDefault(c => c.Permanent);
        Check(Mathf.Abs(new RunState(1).HuntTimer - 360) < 0.01f, "the first hero comes after 6 minutes (2 more than before)");
        Check(starter != null && starter.Position.DistanceTo(_g.Player.Position) < 64, "a dead wolf waits next to you at the start");
        await ShadowArmyTests(w, starter);
        Check(Mathf.Abs(_g.Run.BoltDamage - 2.5f) < 0.01f, $"the bone bolt is a weak sidearm, a bit stronger than before ({_g.Run.BoltDamage} damage)");
        _g.Run.Alloc[Stat.Power] = 3;
        Check(Mathf.Abs(_g.Run.BoltDamage - 4f) < 0.01f, $"each Power point adds a flat 0.5 bolt damage ({_g.Run.BoltDamage} with 3)");
        _g.Run.Alloc.Remove(Stat.Power);
        Check(w.Walkable(spawn), "spawn tile is walkable");
        int trees = w.ObjectsLayer.GetUsedCells().Count(c => w.ObjectsLayer.GetCellAtlasCoords(c).Y == 0);
        int treeTiles = 0;
        for (int y = -64; y < 64; y++) for (int x = -64; x < 64; x++) if (w.TileAt(spawn + new Vector2I(x, y)) == Tile.Tree) treeTiles++;
        Check(trees > 0, $"trees stand in the world ({trees} placed, {treeTiles} tree tiles near spawn)");
        var forest = Enumerable.Range(0, 128 * 128).Select(i => spawn + new Vector2I(i % 128 - 64, i / 128 - 64))
            .Where(t => w.TileAt(t) == Tile.Tree && Objects.HasCanopy(Objects.For(Tile.Tree, t.X, t.Y, w.Gen.Seed)) && w.Walkable(t + Vector2I.Down * 2)).OrderBy(t => ((Vector2)(t - spawn)).Length()).FirstOrDefault();
        Check(w.Walkable(forest) && w.Map.GetCellSourceId(forest) == -1, "trees don't block you: forests are walkable");
        _g.Teleport(forest + Vector2I.Down * 2);
        ClearEnemiesNear(w, 300);
        await Wait(0.3);
        Check(w.UnderCanopy(forest), "every leafy tree has its crown on the canopy layer, above the characters");
        await Wait(0.3);
        await Shot("00_forest");
        _g.Teleport(forest);
        await Wait(1.0);
        await Shot("00b_under_trees");
        _g.Teleport(spawn);
        await Wait(0.3);
        var village = w.NearestVillage(spawn);
        var crypt = w.NearestCrypt(spawn, uncleared: true);
        float villageDist = ((Vector2)(village.Center - spawn)).Length();
        Check(w.Gen.StructureForRegion(Vector2I.Zero) == null && villageDist > 150, $"spawn is open wilderness; the nearest village '{village?.Name}' is {villageDist:0} tiles out");
        Check(crypt != null && crypt.Level == 1 && ((Vector2)(crypt.Center - spawn)).Length() < 160, $"an easy crypt is nearby: {crypt?.Name} (level {crypt?.Level})");
        Check(w.PathExists(spawn, crypt.Entrance, 200), "can walk from spawn to the crypt entrance");
        var nearWild = w.Enemies.Where(e => e.Owner == null && e.Position.DistanceTo(_g.Player.Position) < 1600).ToList();
        Check(nearWild.Count > 0 && nearWild.All(e => e.Level <= 3 && e.Kind is EnemyKind.Slime or EnemyKind.Wolf or EnemyKind.Bat or EnemyKind.Spider),
            $"only weak roaming monsters around spawn ({nearWild.Count}, levels {string.Join(",", nearWild.Select(e => e.Level).Distinct())})");
        Check(WorldGen.LevelAt(80) < WorldGen.LevelAt(250) && WorldGen.LevelAt(250) < WorldGen.LevelAt(450) && WorldGen.LevelAt(450) < WorldGen.LevelAt(800),
            $"the world gets harder with distance (levels {WorldGen.LevelAt(80)}, {WorldGen.LevelAt(250)}, {WorldGen.LevelAt(450)}, {WorldGen.LevelAt(800)})");
        await Shot("01_spawn");
        _g.Teleport(Outside(w, village, spawn));
        await Wait(0.3);
        Check(w.PathExists(Area.ToTile(_g.Player.Position), village.ElderPos + Vector2I.Down, 120), "can walk into the village (no doors)");
        Check(village.Active, "village is populated as soon as you are near it");
        _g.OpenMap();
        await Wait(0.2);
        Check(_g.Hud.MapOpen && _g.GetTree().Paused && _g.Hud.Map.IconCount >= 3, $"M opens the world map with village and dungeon icons ({_g.Hud.Map.IconCount} icons)");
        await Shot("01b_world_map");
        // The map opens zoomed in a step and zooms with the wheel or + / -.
        var map = _g.Hud.Map;
        Check(map.Zoom == MapScreen.DefaultZoom && MapScreen.Zooms[map.Zoom] == 2, $"the map opens zoomed in (2 tiles per pixel, was 3)");
        int nearIcons = map.IconCount;
        map.ZoomBy(9);
        int farIcons = map.IconCount;
        await Wait(0.1);
        await Shot("01c_world_map_far");
        map.ZoomBy(-9);
        int closeIcons = map.IconCount;
        await Wait(0.1);
        await Shot("01d_world_map_close");
        Check(map.Zoom == 0 && farIcons > nearIcons && closeIcons <= nearIcons, $"zooming out shows more places, zooming in fewer ({closeIcons} / {nearIcons} / {farIcons})");
        map.ZoomBy(MapScreen.DefaultZoom);
        _g.CloseMap();
        Check(!_g.Hud.MapOpen && !_g.GetTree().Paused, "the map closes again");
        _g.Teleport(spawn);
        await Wait(0.3);

        // Random encounter and shadow raising.
        _g.Teleport(spawn + new Vector2I(0, 4));
        ClearEnemiesNear(w, 400);
        int before = w.Enemies.Count;
        w.TriggerEncounter();
        Check(w.Enemies.Count > before, $"encounter spawned enemies ('{_g.Hud.LastBanner}')");
        var here = Area.ToTile(_g.Player.Position);
        var saved = SaveGame.Capture(_g).AmbushSpots;
        Check(w.AmbushedNear(here) && w.AmbushedNear(here + new Vector2I(20, 0)) && !w.AmbushedNear(here + new Vector2I(Area.AmbushSpotRadius + 5, 0))
              && saved.Count >= 2 && saved[^2] == here.X && saved[^1] == here.Y,
            "an ambush never happens again near where one already did (and the save remembers the spot)");
        await Wait(0.8);
        await Shot("02_ambush");
        int kills0 = _g.Run.Kills;
        for (int i = 0; i < 160 && _g.Run.Kills == kills0; i++)
        {
            var target = w.NearestEnemy(_g.Player.Position, 400);
            if (target == null) break;
            _g.Player.FireBolt(target.Position + new Vector2(0, -6));
            await Wait(0.15);
        }
        Check(_g.Run.Kills > kills0, "bone bolts killed an enemy");
        var corpse = w.Corpses.OrderBy(c => c.Position.DistanceTo(_g.Player.Position)).FirstOrDefault();
        Check(corpse != null, "kill left a corpse");
        Check(corpse.SpriteName == Enemy.DefOf(corpse.Kind).Sprite, $"the corpse is a dead {corpse.SpriteName}");
        Check(!w.Pickups.Any(p => p.Item != null), "kills drop no items (only dungeon chests do)");
        _g.Player.FireBolt(_g.Player.Position + new Vector2(40, 0));
        await Wait(0.05);
        Check(_g.Player.AnimFrame == 6, "the necromancer has a casting pose");
        _g.Run.Mana = _g.Run.MaxMana;
        var kind = corpse.Kind;
        int souls0 = _g.Run.SoulCount(kind);
        Check(corpse.Reapable && w.TryReap(corpse, 0f) && _g.Run.SoulCount(kind) == souls0 + 1 && !w.Corpses.Contains(corpse), $"reaping the {kind}'s body gives its shadow");
        Check(w.TrySummon(kind, _g.Player.Position) && w.Minions.Count == 1 && w.Minions[0].ShadowOf == kind, $"summoned the shadow of the {kind}");
        var firstShadow = w.Minions[0];
        float living = Enemy.DefOf(kind).Hp * (1 + 0.2f * (firstShadow.Level - 1));
        Check(firstShadow.MaxHp <= living * 0.5f + 0.05f * _g.Run.MaxHp + 0.01f, $"a fresh shadow keeps 50% of the living {kind} plus 5% of your HP ({firstShadow.MaxHp:0} vs {living:0} HP)");
        _g.Run.Alloc[Stat.Legion] = 2;
        var stronger = w.SpawnMinion(_g.Player.Position, kind, firstShadow.Level);
        Check(Mathf.Abs(stronger.MaxHp - firstShadow.MaxHp) < 0.01f, $"Legion points add room, not power ({firstShadow.MaxHp:0} -> {stronger.MaxHp:0} HP)");
        w.KillMinion(stronger, false);
        _g.Run.Alloc.Remove(Stat.Legion);
        await Wait(2.0);
        await Shot("03_shadow_minion");

        // Shadows of every enemy type behave.
        foreach (EnemyKind k in Enum.GetValues(typeof(EnemyKind)))
            if (k != EnemyKind.Boss && k != EnemyKind.Champion && !Enemy.IsWorldBossKind(k)) w.SpawnMinion(_g.Player.Position + new Vector2(20, 0), k);
        var legionBook = new Item { Name = "Test Codex", Slot = ItemSlot.Spellbook, Rarity = Rarity.Legendary };
        legionBook.Powers.Add((ItemPower.MinionSlots, 8));
        _g.Run.Take(legionBook);
        _g.Run.Equip(legionBook);
        w.TriggerEncounter();
        await Wait(2.5);
        Check(w.Minions.Any(m => m.ShadowOf == EnemyKind.Bandit) || _g.Run.Kills > kills0 + 1, "shadow army fights");
        await Shot("04_shadow_army");
        ClearEnemiesNear(w, 500, DmgSource.Minion);

        // Level up: stat points, no perk cards.
        int pts0 = _g.Run.BasicPoints;
        _g.GainXp(_g.Run.XpToNext * 4);
        Check(!_g.Hud.ChoiceOpen && _g.Run.BasicPoints > pts0, $"level up grants stat points, no perk choice ({_g.Run.BasicPoints} points)");

        // Enemy tactics: bandits dodge bolts.
        ClearEnemiesNear(w, 600, DmgSource.Minion);
        ClearLegion(w);
        var duelist = w.SpawnEnemy(EnemyKind.Bandit, _g.Player.Position + new Vector2(170, 0));
        for (int i = 0; i < 30 && GodotObject.IsInstanceValid(duelist) && !duelist.Dead && (i < 14 || duelist.Dashes == 0); i++)   // a dash can take a while to roll
        {
            _g.Player.FireBolt(duelist.Position + new Vector2(0, -6));
            await Wait(0.3);
        }
        Check(duelist.Dodges > 0, $"bandits sidestep bolts ({duelist.Dodges} dodges)");
        Check(duelist.Dashes > 0 || duelist.Dead, $"bandits dash in and slash ({duelist.Dashes} dashes)");
        ClearEnemiesNear(w, 600, DmgSource.Minion);

        // Village, walked into directly.
        _g.Teleport(village.ElderPos + new Vector2I(0, 2));
        await Wait(0.4);
        village.Alarmed = false;
        foreach (var e in w.Enemies.Where(e => e.Owner == village)) e.Calm();
        Check(w.CurrentStructure == village, "standing inside the village in the same world");
        Check(!w.Interactables.Any(i => GodotObject.IsInstanceValid(i) && (i.Prompt.Contains("Elder") || i.Prompt.Contains("Shrine"))) && !village.Layout.Cast<Tile?>().Any(t => t == Tile.Shrine),
            "villages have no elder or bone shrine any more");
        await Shot("06_village");
        int lights = w.Entities.GetChildren().OfType<PointLight2D>().Count(l => l.Position.DistanceTo(_g.Player.Position) < 400);
        Check(lights >= 4, $"village lamps and windows are lit ({lights} lights nearby)");
        var monsters = new[] { "slime", "wolf", "bandit", "bat", "villager", "elder", "guard", "archer", "skeleton_warrior", "skeleton_archer", "spider" };
        var bosses = Bosses.All.Select(b => b.Sprite).ToArray();
        Check(monsters.All(m => Art.Frames(m) == 4) && bosses.All(b => Art.Frames(b) == 9 && Art.Tex(b).GetHeight() == 64) && Art.Frames("necro_anim") == 8,
            "every monster walks in 4 frames, bosses have 4 walk, 2 wind-up and 3 strike frames at 64 px, the necromancer has 8");
        _g.Hud.HideDialogue();
        ClearLegion(w);

        // Dungeons: the overworld has only the way in; the inside is its own place.
        _g.Teleport(crypt.Entrance);
        await Wait(0.4);
        var door = w.Interactables.FirstOrDefault(i => i.Prompt.StartsWith("Enter"));
        Check(crypt.Active && door != null && door.Prompt.Contains($"recommended level {crypt.Level}"), $"dungeon entrance shows its level: '{door?.Prompt}'");
        await Shot("07a_entrance");
        Check(!w.Enemies.Any(e => e.Kind == EnemyKind.Boss && e.Owner?.Parent == crypt), "no monsters stand around outside, they are all inside");
        door.OnUse(door);
        await Wait(0.6);
        var inside = crypt.Interior;
        Check(w.CurrentStructure == inside && WorldGen.IsPocket(Area.ToTile(_g.Player.Position)), $"walked through the entrance into {inside.Name}");
        Check(w.InCrypt, "inside the dungeon it gets dark");
        int dwellers = w.Enemies.Count(e => e.Owner == inside);
        Check(dwellers >= 12 && w.Enemies.Where(e => e.Owner == inside).All(e => e.Level == inside.Level), $"the dungeon teems with level {inside.Level} monsters ({dwellers})");
        Check(inside.Spawned.OfType<Trap>().Count() >= 4, $"the dungeon is trapped ({inside.Spawned.OfType<Trap>().Count()} traps)");
        Check(!w.Corpses.Any(), "no bone piles or old skeleton bodies lie around in dungeons");
        int stuck = StuckSpots(w, inside.Arrival, out int probed);
        Check(stuck == 0, $"the necromancer can't get wedged against dungeon walls ({stuck} stuck of {probed} wall spots probed)");
        Check(w.PathExists(inside.Arrival, inside.BossPos, 120) && w.PathExists(inside.Arrival, inside.ChestPos, 120), "boss and chest can be reached from the way in");
        await Shot("07_crypt");
        foreach (var e in w.Enemies.Where(e => e.Owner == inside && e.Kind != EnemyKind.Boss).ToList()) w.DamageEnemy(e, 99999, DmgSource.Minion);
        PickAll();
        var chest = w.Interactables.First(i => i.Prompt == "Open chest");
        _g.Player.Position = chest.Position + new Vector2(0, 12);
        chest.OnUse(chest);
        Check(_g.Hud.ChoiceOpen, "chest offers a choice of items");
        Check(w.Pickups.Any(p => p.Item?.Has(ItemPower.Disguise) == true) && _g.Run.GotLivingMask, "first dungeon chest drops the Mask of the Living");
        Check(_g.Hud.ChoiceIcon(0) != null && _g.Hud.ChoiceIcon(2) != null, "every chest card shows the item's icon");
        await Shot("07b_chest");
        PickAll(2);
        Check(!chest.Enabled && inside.ChestOpened, "chest can only be opened once");
        await ItemChecks(w);

        var boss = w.Enemies.First(e => e.Kind == EnemyKind.Boss && e.Owner == inside);
        Check(boss.MaxHp >= 300 && boss.MaxHp < 400, $"a level 1 warden is a fair first boss ({boss.MaxHp:0} HP, 650 x 0.65 x 0.75)");
        Check(_g.Run.Level >= 1 && new RunState(1).XpToNext == 8 && XpAt(5) == 38 && XpAt(8) == 77 && Math.Abs(XpAt(10) - 143) <= 1 && Math.Abs(XpAt(20) - 1022) <= 1,
            $"the first 8 levels come fast, then each needs 15% more per level past 8: 8 XP for level 2, 77 at 8, {XpAt(10)} at 10, {XpAt(20)} at 20");
        _g.Teleport(Area.ToTile(boss.Position) + new Vector2I(0, 3));
        await Wait(2.5);
        await Shot("08_boss");
        PickAll();
        var exitGate = w.Interactables.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Position == Area.ToWorld(inside.BossExit));
        string sealedText = exitGate?.Text ?? "";
        if (GodotObject.IsInstanceValid(boss) && !boss.Dead) w.DamageEnemy(boss, 99999, DmgSource.Player);
        PickAll();
        Check(sealedText.StartsWith("Sealed") && exitGate.Text.StartsWith("Leave"), $"the warden's room has a sealed exit gate that opens when he dies ('{sealedText}' then '{exitGate?.Text}')");
        _g.Player.Position = exitGate.Position + new Vector2(0, 12);
        await Wait(1.0);
        await Shot("08b_boss_exit_open");
        Check(crypt.Cleared && inside.Cleared && _g.Run.CryptsCleared == 1 && !_g.Hud.DeathOpen, "warden defeated, dungeon cleared, the run goes on");
        var bossCorpse = w.Corpses.FirstOrDefault(c => c.Kind == EnemyKind.Boss);
        Check(bossCorpse != null, "warden left a corpse");
        Check(inside.Spawned.OfType<Interactable>().Any(i => i.Prompt.Contains("hoard")), "the warden guards a treasure hoard");
        _g.Run.Mana = _g.Run.MaxMana;
        ClearLegion(w);
        _g.Player.Position = bossCorpse.Position + new Vector2(0, 16);
        bossCorpse.Age = 0;
        Check(w.TryReap(bossCorpse, 0f) && _g.Run.SoulCount(EnemyKind.Boss) >= 1 && w.TrySummon(EnemyKind.Boss, _g.Player.Position) && w.Minions.Any(m => m.Mega && m.ShadowOf == EnemyKind.Boss), "summoned the warden's shadow from its soul");
        await Wait(1.0);
        PickAll();
        await Shot("09_warden_shadow");
        await ShadowMoveTests(w);

        // Traps hurt whoever stands on them.
        var spikes = inside.Spawned.OfType<Trap>().FirstOrDefault(t => t.Kind == TrapKind.Spikes);
        if (spikes != null)
        {
            var victimMinion = w.Minions.First();
            _g.Player.Position = spikes.Position + new Vector2(30, 0);
            float hpBefore = victimMinion.Hp;
            for (int i = 0; i < 40 && victimMinion.Hp >= hpBefore && !victimMinion.Dead; i++)
            {
                victimMinion.Position = spikes.Position;
                await Wait(0.1);
            }
            Check(victimMinion.Dead || victimMinion.Hp < hpBefore, "spike traps hurt what stands on them");
        }
        else Check(inside.Traps.Any(t => t.kind != TrapKind.Spikes), "dungeon has traps of other kinds");
        PickAll();

        // The new themed traps all bite.
        foreach (var tk in new[] { TrapKind.Icicle, TrapKind.FlameJet, TrapKind.SporePuff, TrapKind.SawBlade, TrapKind.CurseRune, TrapKind.Quicksand })
        {
            var tv = w.Minions.FirstOrDefault(m => !m.Dead);
            if (tv == null) break;
            tv.Hp = tv.MaxHp;
            var at = _g.Player.Position + new Vector2(0, 30);
            var trap = new Trap { Area = w, Kind = tk, Dir = new Vector2I(1, 0), Level = 5, Position = at };
            w.Entities.AddChild(trap);
            bool bit = false;
            _g.Player.God = true;
            for (int i = 0; i < 60 && !bit; i++)
            {
                if (tk == TrapKind.Quicksand) { _g.Player.Position = trap.Position; bit = _g.Player.Slowed; }
                else
                {
                    _g.Player.Position = tk is TrapKind.Icicle or TrapKind.SporePuff ? at : at + new Vector2(-24, 0);   // these wake when you step close
                    tv.Position = tk == TrapKind.FlameJet ? at + new Vector2(20, 0) : trap.Position;
                    bit = tv.Dead || tv.Hp < tv.MaxHp;
                }
                _g.Run.Mana = _g.Run.MaxMana;
                await Wait(0.1);
            }
            _g.Player.God = false;
            Check(bit, $"{tk} traps hurt or hinder");
            if (tk == TrapKind.FlameJet) await Shot("09c_flame_jet");
            trap.QueueFree();
        }
        _g.Player.Position = Area.ToWorld(inside.Arrival);
        await Wait(0.2);
        PickAll();

        // Back out through the stairs.
        var exit = w.Interactables.First(i => i.Prompt.StartsWith("Leave"));
        exit.OnUse(exit);
        await Wait(0.4);
        Check(!WorldGen.IsPocket(Area.ToTile(_g.Player.Position)) && Area.ToTile(_g.Player.Position) == crypt.Entrance, "the stairs lead back out to the entrance");
        _g.Player.Position = Area.ToWorld(crypt.Entrance) + new Vector2(0, 30);
        await Wait(0.2);
        await Shot("09b_cleared_sign");

        // A look inside the other kinds of dungeon.
        _g.Player.God = true;   // a level 1 necromancer would not live through a tour of level 20 dungeons
        foreach (var style in System.Enum.GetValues<DungeonStyle>().Where(st => st != DungeonStyle.Catacomb))
        {
            var other = w.Gen.StructuresNear(spawn, 8).Where(d => d.Kind == StructureKind.Crypt && d.Style == style).OrderBy(d => d.Entrance.DistanceSquaredTo(spawn)).FirstOrDefault(d => d.Kind == StructureKind.Crypt && d.Style == style);
            if (other == null) { Check(false, $"a {style} dungeon exists near spawn"); continue; }
            _g.Teleport(other.Entrance);
            await Wait(0.4);
            await Shot($"07c_{style.ToString().ToLower()}_entrance");
            _g.EnterDungeon(other);
            await Wait(0.3);
            foreach (var e in w.Enemies.Where(e => e.Position.DistanceTo(_g.Player.Position) < 140).ToList()) w.DamageEnemy(e, 99999, DmgSource.Minion);
            _g.Player.Position = Area.ToWorld(other.Interior.SpawnPoints[0]) + new Vector2(0, 50);
            await Wait(1.2);
            Check(w.CurrentStructure == other.Interior && w.Enemies.Any(e => e.Owner == other.Interior), $"inside {other.Name}, a level {other.Level} {style} (in {w.CurrentStructure?.Name}, {w.Enemies.Count(e => e.Owner == other.Interior)} of {w.Enemies.Count} foes, dead {_g.Player.Dead})");
            if (style is not (DungeonStyle.Cave or DungeonStyle.Ruins))
            {
                var tb = w.Enemies.FirstOrDefault(e => e.Kind == EnemyKind.Boss && e.Owner == other.Interior);
                var kinds = string.Join(",", w.Enemies.Where(e => e.Owner == other.Interior && e.Kind != EnemyKind.Boss).Select(e => e.Kind).Distinct());
                bool themed = w.Enemies.Any(e => e.Owner == other.Interior && e.Kind >= EnemyKind.Yeti && e.Kind != EnemyKind.Knight);
                Check(themed && tb != null && tb.DisplayName == Bosses.Of(style).Name && other.Interior.Traps.Count > 0,
                    $"the {WorldGen.StyleName(style)} has its own monsters ({kinds}), traps ({other.Interior.Traps.Count}) and boss ({tb?.DisplayName})");
            }
            await Shot($"07d_{style.ToString().ToLower()}");
            if (style is not (DungeonStyle.Cave or DungeonStyle.Ruins))
            {
                _g.Player.Position = Area.ToWorld(other.Interior.BossPos) + new Vector2(0, 40);
                foreach (var e in w.Enemies.Where(e => e.Kind != EnemyKind.Boss).ToList()) w.DamageEnemy(e, 99999, DmgSource.Explosion);
                await Wait(1.5);
                await Shot($"07e_{style.ToString().ToLower()}_boss");
                // The rune gate by the boss stays sealed until the boss falls, then takes you straight out.
                var inner = other.Interior;
                var gate = w.Interactables.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Position == Area.ToWorld(inner.BossExit));
                bool sealedOk = gate != null && gate.Text.StartsWith("Sealed") && inner.BossExit != inner.BossPos && w.PathExists(inner.BossPos, inner.BossExit, 12);
                gate?.OnUse(gate);
                await Wait(0.1);
                sealedOk &= w.CurrentStructure == inner;
                _g.Hud.HideDialogue();
                var tbk = w.Enemies.FirstOrDefault(e => e.Kind == EnemyKind.Boss && e.Owner == inner);
                if (tbk != null) w.DamageEnemy(tbk, 99999, DmgSource.Player);
                PickAll();
                string openText = gate?.Text ?? "";
                if (gate != null && style == DungeonStyle.IceCave)
                {
                    _g.Player.Position = gate.Position + new Vector2(0, 10);
                    gate.OnUse(gate);
                    await Wait(0.3);
                    sealedOk &= w.CurrentStructure != inner && Area.ToTile(_g.Player.Position).DistanceTo(other.Entrance) < 3;
                }
                Check(sealedOk && openText.StartsWith("Leave"), $"the {WorldGen.StyleName(style)} boss room has an exit gate, sealed until the boss dies ('{openText}')");
                if (style == DungeonStyle.IceCave) { await Wait(0.2); PickAll(); continue; }
            }
            _g.LeaveDungeon(other.Interior);
            await Wait(0.3);
            PickAll();
        }
        // A cleared dungeon stays empty when you go back in.
        var cleared = w.Gen.StructuresNear(Area.ToTile(_g.Player.Position), 8).FirstOrDefault(x => x.Kind == StructureKind.Crypt && x.Interior != null && x.Interior.Cleared);
        int refilled = -1;
        if (cleared != null)
        {
            _g.EnterDungeon(cleared);
            await Wait(0.6);
            refilled = w.Enemies.Count(e => e.Owner == cleared.Interior && !e.Dead);
            _g.LeaveDungeon(cleared.Interior);
            await Wait(0.3);
        }
        Check(refilled == 0, $"a cleared dungeon has no monsters when you go back in ({refilled})");
        await BossTests(w);
        _g.Player.God = false;
        ClearLegion(w);

        // The deepest pocket: a dungeon at the far north edge of the world must be just as solid.
        Structure deep = null;
        for (int ry = -(WorldGen.WorldRadius - 1); ry < -20 && deep == null; ry++)
            for (int rx = -6; rx <= 6 && deep == null; rx++)
                if (w.Gen.StructureForRegion(new Vector2I(rx, ry)) is { Kind: StructureKind.Crypt } d) deep = d;
        _g.Teleport(deep.Interior.Arrival);
        await Wait(0.3);
        int deepStuck = StuckSpots(w, deep.Interior.Arrival, out int deepProbed);
        Check(deepStuck == 0, $"no wedging in the furthest dungeon either ({deepStuck} of {deepProbed}, at y {_g.Player.Position.Y:0})");
        _g.Teleport(spawn);
        await Wait(0.3);
        ClearLegion(w);

        // Sacrifice.
        var ritual = new Item { Name = "Test Grimoire", Slot = ItemSlot.Spellbook, Rarity = Rarity.Legendary };
        ritual.Powers.Add((ItemPower.Sacrifice, 1));
        ritual.Powers.Add((ItemPower.DeathNova, 14));
        ritual.Powers.Add((ItemPower.MinionSlots, 8));
        _g.Run.Take(ritual);
        _g.Run.Equip(ritual);
        w.SpawnMinion(_g.Player.Position + new Vector2(10, 0), EnemyKind.Wolf);
        w.SpawnMinion(_g.Player.Position + new Vector2(-10, 0), EnemyKind.Wolf);
        _g.Run.Mana = _g.Run.MaxMana;
        w.Sacrifice();
        Check(w.Minions.Count == 0 && _g.Run.Shades.Count(s => s.Kind == EnemyKind.Wolf && s.Ready) >= 2, "Ritual of Sacrifice detonates the legion (the shadows return to storage)");

        // The legion menu: a formation puts tanks in front and archers behind; they fight and come back.
        _g.Teleport(FindOpenField(w, spawn + new Vector2I(60, -40), 9));
        ClearEnemiesNear(w, 600, DmgSource.Minion);
        ClearLegion(w);
        _g.Run.AddSoul(EnemyKind.Wolf, 3);
        _g.Run.AddSoul(EnemyKind.Wolf, 3);
        _g.Run.AddSoul(EnemyKind.Archer, 3);
        _g.OpenLegion();
        var legion = _g.Hud.Legion;
        legion.SelectPreset(0);
        Check(legion.Place(EnemyKind.Wolf, new Vector2I(-1, -2)) && legion.Place(EnemyKind.Wolf, new Vector2I(1, -2)) && legion.Place(EnemyKind.Archer, new Vector2I(0, 2))
              && !legion.Place(EnemyKind.Wolf, new Vector2I(1, -2)), "the legion menu places souls on the formation grid");
        legion.SelectPreset(1);
        legion.Place(EnemyKind.Archer, new Vector2I(0, -2));
        legion.SelectPreset(0);
        Check(_g.Hud.LegionOpen && _g.GetTree().Paused && _g.Run.Presets[0].Count == 3 && _g.Run.Presets[1].Count == 1, "presets keep separate formations");
        await Shot("05_legion_menu");
        _g.CloseLegion();
        _g.Run.Mana = _g.Run.MaxMana;
        Check(w.SummonFormation() == 3 && w.Minions.All(m => m.Slot != null), "F shadows the whole formation");
        await Wait(2.5);
        bool InPlace() => w.Minions.All(m => m.Position.DistanceTo(m.SlotPosition()) < 14);
        var facing = _g.Player.Facing;
        bool front = w.Minions.Where(m => m.ShadowOf == EnemyKind.Wolf).All(m => (m.Position - _g.Player.Position).Dot(facing) > 8);
        bool back = w.Minions.Where(m => m.ShadowOf == EnemyKind.Archer).All(m => (m.Position - _g.Player.Position).Dot(facing) < -8);
        Check(InPlace() && front && back, "shadows hold their places: wolves in front, the archer behind");
        await Shot("05b_formation");
        var bait = w.SpawnEnemy(EnemyKind.Slime, _g.Player.Position + facing * 70, 1);
        bait.Alert(_g.Player, _g.Player.Position);
        for (int i = 0; i < 80 && !bait.Dead; i++) await Wait(0.1);
        await Wait(2.5);
        Check(bait.Dead && InPlace(), "they charge out to kill and return to their places");
        ClearLegion(w);
        _g.Run.Presets[0].Clear();
        _g.Run.Presets[1].Clear();

        // Items and stats.
        float hp0 = _g.Run.MaxHp;
        int minions0 = _g.Run.MaxMinions;
        var robe = new Item { Name = "Test Robe", Slot = ItemSlot.Robe, Rarity = Rarity.Epic };
        robe.Powers.Add((ItemPower.MinionSlots, 5));
        robe.Stats[Stat.Health] = 2;
        _g.Run.Bag.Clear();
        Check(_g.Run.Take(robe), "items go into the bag");
        _g.Run.Equip(robe);
        Check(_g.Run.Equipped[ItemSlot.Robe] == robe && _g.Run.MaxMinions == minions0 + 5 && _g.Run.MaxHp == hp0 + 6,
            $"equipped robe gives +5 minion slots and +2 Health ({minions0} -> {_g.Run.MaxMinions}, {hp0} -> {_g.Run.MaxHp})");
        int lvl0 = _g.Run.Level;
        while (_g.Run.Level < 10) _g.GainXp(_g.Run.XpToNext);
        PickAll();
        Check(_g.Run.BasicPoints >= 2 * (10 - lvl0) && _g.Run.SpecialPoints >= 1, $"level ups grant stat points ({_g.Run.BasicPoints} basic, {_g.Run.SpecialPoints} special)");
        float hp1 = _g.Run.MaxHp;
        int legion0 = _g.Run.MaxMinions;
        Check(_g.Run.Spend(Stat.Health) && _g.Run.MaxHp == hp1 + 3 && _g.Run.Spend(Stat.Legion) && _g.Run.MaxMinions == legion0 + 2,
            "spending points raises Health and the special Legion stat");
        var book = ItemGen.Roll(new Random(5), 5, Rarity.Rare);
        _g.Run.Take(book);
        var shown = new[] { "codex_infinitum", "worldender", "lich_king_crown", "gospel_of_rot", "plague_beak" }
            .Select(id => ItemCatalog.Get(id)).Where(d => d != null).Select(d => ItemGen.Create(d)).ToList();
        foreach (var it in shown) _g.Run.Take(it);
        _g.OpenInventory();
        Check(_g.Hud.InventoryOpen && _g.GetTree().Paused, "inventory opens and pauses the game");
        if (shown.Count > 0) _g.Hud.Inventory.Inspect(shown[0]);
        await Wait(0.3);
        await Shot("11_inventory");
        _g.CloseInventory();
        foreach (var it in shown) _g.Run.Bag.Remove(it);

        // Streaming: walk far away and back.
        var far = spawn + new Vector2I(1500, -900);
        _g.Teleport(far);
        await Wait(0.5);
        PickAll();

        // Line of sight and pathfinding: a wolf behind a wall can't see you, but once alerted it walks around.
        ClearLegion(w);
        var open = FindOpenField(w, far, 9);
        _g.Teleport(open);
        ClearEnemiesNear(w, 600);
        for (int dy = -4; dy <= 4; dy++) w.SetTile(open + new Vector2I(3, dy), Tile.Rock);
        var wolf = w.SpawnEnemy(EnemyKind.Wolf, Area.ToWorld(open + new Vector2I(5, 0)));
        await Wait(1.2);
        Check(!wolf.Aggro, "an enemy behind a wall does not notice you");
        _g.Run.Hp = _g.Run.MaxHp;
        _g.Player.God = true;   // this checks the wolf's pathing, not whether you survive it
        wolf.Alert(_g.Player, _g.Player.Position);
        float closest = 999;
        for (int i = 0; i < 40; i++)
        {
            await Wait(0.1);
            if (!GodotObject.IsInstanceValid(wolf)) break;
            closest = Mathf.Min(closest, wolf.Position.DistanceTo(_g.Player.Position));
        }
        _g.Player.God = false;
        Check(closest < 24, $"alerted wolf paths around the wall to reach you (closest {closest:0}px)");
        ClearEnemiesNear(w, 600);
        Check(w.LoadedChunkCount <= 49, $"only nearby chunks are loaded ({w.LoadedChunkCount})");
        var home = _g.Player.Position;
        _g.Player.Position = home + new Vector2(Area.Chunk * Tiles.Size * 3, 0);   // walk into unloaded land
        w.Stream();
        int queued = w.PendingChunkCount;
        ulong f0 = Engine.GetPhysicsFrames();
        for (int i = 0; i < 20 && w.PendingChunkCount > 0; i++) await Wait(0.1);
        GD.Print($"[autotest] streaming took {Engine.GetPhysicsFrames() - f0} physics frames, fps {Engine.GetFramesPerSecond()}, pending {w.PendingChunkCount}, player in entities {_g.Player.GetParent() == w.Entities}, dead {_g.Player.Dead}");
        Check(queued > 0 && w.PendingChunkCount == 0, $"new land streams in over several frames, not in one stall ({queued} chunks queued, all loaded)");
        _g.Player.Position = home;
        w.Stream();
        await Wait(0.2);
        Check(!village.Active && !crypt.Active, "distant structures unloaded");
        Check(w.Gen.StructuresNear(far, 2).Any(), "the world keeps generating structures far away");
        _g.Teleport(Outside(w, village, spawn));
        await Wait(0.5);
        Check(village.Active, "returning restores the village");
        await Wait(1.0);
        PickAll();

        // Hostile villages and the disguise.
        // (The shadow army may have slain the first visit's guards; start from a fresh village.)
        _g.Teleport(spawn + new Vector2I(1500, 0));
        await Wait(0.3);
        village.GuardsKilled = village.ArchersKilled = village.VillagersKilled = 0;
        village.Alarmed = false;
        ClearLegion(w);
        _g.Teleport(Outside(w, village, spawn));
        await Wait(0.4);
        int guardsNow = w.Enemies.Count(e => e.Owner == village && Enemy.IsGuardKind(e.Kind));
        Check(guardsNow > 0 && guardsNow + village.GuardsKilled >= 3, $"village is defended by guards ({guardsNow} standing, {village.GuardsKilled} fallen)");
        _g.Run.Take(ItemGen.LivingMask(_g.Run.Level));
        _g.Run.Equip(_g.Run.Bag.Last());
        village.Alarmed = false; // being spotted before putting the mask on is fair; start the disguise test clean
        foreach (var e in w.Enemies.Where(e => e.Owner == village)) e.Calm();
        _g.Teleport(village.ElderPos + new Vector2I(1, 2));
        await Wait(1.5);
        Check(_g.Run.Disguised && !village.Alarmed && !w.Enemies.Any(e => e.Owner == village && e.Aggro), "disguised, the village leaves you alone");
        await Shot("12_disguised");
        var victim = w.Enemies.First(e => e.Owner == village && e.Kind == EnemyKind.Villager);
        w.DamageEnemy(victim, 1, DmgSource.Player);
        _g.Player.God = true;   // the guards are only being checked for noticing you
        await Wait(0.6);
        Check(village.Alarmed && w.Enemies.Any(e => e.Owner == village && Enemy.IsGuardKind(e.Kind) && e.Aggro), "attacking a villager blows the disguise and the guards attack");
        await Wait(1.0);
        await Shot("13_alarm");
        _g.Run.Unequip(ItemSlot.Mask);
        _g.Teleport(spawn + new Vector2I(1500, 0));
        await Wait(0.4);
        _g.Teleport(Outside(w, village, spawn));
        await Wait(0.4);
        _g.Teleport(village.ElderPos + new Vector2I(1, 2));
        await Wait(1.5);
        Check(w.Enemies.Any(e => e.Owner == village && Enemy.IsGuardKind(e.Kind) && e.Aggro), "without a disguise the guards attack on sight");
        // The village's soldiers come in three kinds, and its archers keep behind them.
        var soldierKinds = w.Enemies.Where(e => e.Owner == village && Enemy.IsGuardKind(e.Kind)).Select(e => e.Kind).Distinct().Count();
        bool sheltered = false;
        for (int i = 0; i < 40 && !sheltered; i++) { await Wait(0.1); sheltered = w.Enemies.Any(e => e.Owner == village && e.Kind == EnemyKind.Archer && e.Sheltering); }
        Check(soldierKinds == 3 && sheltered, $"{village.Name}: {soldierKinds} kinds of soldier, and an archer shelters behind them ({sheltered})");
        await Shot("22_village_soldiers");
        _g.Player.God = false;
        _g.Run.Hp = _g.Run.MaxHp;
        PickAll();
        await VillageShopTests(w, spawn, village);
        await FortressTests(w, spawn);

        // The hunt: a named hero tracks you down when the timer runs out, and the next one is stronger.
        ClearLegion(w);
        _g.Teleport(FindOpenField(w, spawn + new Vector2I(-300, 200), 9));
        ClearEnemiesNear(w, 600);
        Check(_g.Hud.LastBanner != null && _g.Run.NextHunter != null && _g.Run.NextHunter.Level >= 3, $"the hunt is on: {_g.Run.NextHunter?.Name} (level {_g.Run.NextHunter?.Level})");
        _g.Run.HuntTimer = 0.05f;
        await Wait(0.4);
        var hunter = _g.ActiveHunter;
        Check(hunter != null && hunter.IsHero && hunter.HeroName == _g.Run.NextHunter.Name && hunter.Aggro, $"{hunter?.DisplayName} found you when the timer ran out");
        for (int i = 0; i < 60 && hunter.HeroMoves < 2; i++) await Wait(0.1);
        Check(hunter.HeroMoves >= 2, $"the hunter fights with a move set ({hunter.HeroMoves} moves)");
        await Shot("14_hunter");
        int nextLevel0 = _g.Run.NextHunter.Level;
        w.DamageEnemy(hunter, 99999, DmgSource.Player);
        PickAll();
        Check(_g.Run.HuntsDone == 1 && _g.Run.NextHunter.Level > nextLevel0 && Mathf.Abs(_g.Run.HuntTimer - 320) < 1, $"killing a hunter brings a stronger one later (next: level {_g.Run.NextHunter.Level})");
        var heroCorpse = w.Corpses.FirstOrDefault(c => c.Kind is EnemyKind.Paladin or EnemyKind.Ranger or EnemyKind.Duelist);
        _g.Run.Mana = _g.Run.MaxMana;
        if (heroCorpse != null) heroCorpse.Age = 0;
        _g.Run.Mana = _g.Run.MaxMana;
        Check(heroCorpse != null && heroCorpse.ShadeName != null && w.TryReap(heroCorpse, 0f) && w.TrySummon(heroCorpse.Kind, _g.Player.Position)
              && w.Minions.Any(m => m.ShadowOf == heroCorpse.Kind && m.Shade.Unique && m.Shade.Name == heroCorpse.ShadeName),
            $"a slain hero rises as a named shadow ({heroCorpse?.ShadeName})");
        ClearLegion(w);
        _g.Player.God = true;   // these check the enemies' patterns, not the necromancer's survival
        foreach (var k in new[] { EnemyKind.Paladin, EnemyKind.Ranger, EnemyKind.Duelist })
        {
            var h = w.SpawnEnemy(k, _g.Player.Position + new Vector2(90, 0), 6);
            h.Alert(_g.Player, _g.Player.Position);
            for (int i = 0; i < 60 && h.HeroMoves < 3; i++) await Wait(0.1);
            Check(h.HeroMoves >= 3, $"{k} uses its attack patterns ({h.HeroMoves} moves)");
            w.DamageEnemy(h, 99999, DmgSource.Minion);
            PickAll();
        }
        // Common monsters and humans have simple attack patterns of their own.
        foreach (var (k, d) in new[] { (EnemyKind.Slime, 50f), (EnemyKind.Skeleton, 14f), (EnemyKind.Archer, 100f), (EnemyKind.Bandit, 150f), (EnemyKind.Swordsman, 14f), (EnemyKind.Shieldbearer, 14f) })
        {
            var e = w.SpawnEnemy(k, _g.Player.Position + new Vector2(d, 0), 3);
            e.Alert(_g.Player, _g.Player.Position);
            for (int i = 0; i < 90 && e.SpecialMoves < 1; i++) await Wait(0.1);
            Check(e.SpecialMoves >= 1, $"{k} uses its attack pattern ({e.SpecialMoves})" + (e.SpecialMoves < 1 ? " " + e.DebugState : ""));
            w.DamageEnemy(e, 99999, DmgSource.Minion);
            PickAll();
        }
        await SoldierTests(w);
        await TacticsTests(w);
        _g.Player.God = false;
        _g.Run.Hp = _g.Run.MaxHp;
        _g.Run.HuntTimer = 200;

        // The Dawnblade: always on the compass, far away, and killing him ends the run.
        var citadel = w.Gen.StructureForRegion(w.Gen.CitadelRegion);
        float citadelDist = ((Vector2)(citadel.Center - spawn)).Length();
        Check(citadel.Kind == StructureKind.Citadel && citadelDist > 450, $"Sunspire stands far from spawn ({citadelDist:0} tiles)");
        await Wait(0.1);
        Check(_g.Hud.CompassText.Contains("Aurelion"), $"the compass points to him: '{_g.Hud.CompassText}'");
        ClearLegion(w);
        _g.Teleport(citadel.Entrance + new Vector2I(0, -4));
        await Wait(0.5);
        var champ = w.Enemies.FirstOrDefault(e => e.Kind == EnemyKind.Champion);
        var champDef = Enemy.DefOf(EnemyKind.Champion);
        Check(champ != null && Mathf.Abs(champ.MaxHp - champDef.Hp * 5) < 1 && Mathf.Abs(champ.Damage - champDef.Damage * 5) < 0.01f && champ.Def.Cooldown < champDef.Cooldown,
            $"Aurelion waits in his citadel, five times as strong as before ({champ?.MaxHp:0} HP, {champ?.Damage:0} damage a blow) and quicker to strike");
        foreach (var e in w.Enemies.Where(e => Enemy.IsGuardKind(e.Kind)).ToList()) w.DamageEnemy(e, 99999, DmgSource.Minion);
        _g.Player.Position = champ.Position + new Vector2(0, 50);
        _g.Player.God = true;   // his patterns are under test here, not whether a test character survives them
        champ.Alert(_g.Player, _g.Player.Position);
        for (int i = 0; i < 80 && champ.HeroMoves < 4; i++) await Wait(0.1);
        Check(champ.HeroMoves >= 4, $"the Dawnblade has attack patterns ({champ.HeroMoves} moves)");
        await Shot("15_dawnblade");
        w.DamageEnemy(champ, (champ.Hp - champ.MaxHp * 0.45f) / (1 - champ.Armor), DmgSource.Player);
        for (int i = 0; i < 40 && !champ.HeroPhase2; i++) await Wait(0.1);
        Check(champ.HeroPhase2, "at half health he enters his second phase");
        await Wait(1.6);
        await Shot("16_dawnblade_phase2");
        // A knot of (unkillable) shades near him: he should purge them, whirl through them and blink at you.
        _g.Player.Position = champ.Position + new Vector2(0, 80);
        var knot = new System.Collections.Generic.List<Minion>();
        for (int i = 0; i < 5; i++)
        {
            var m = w.SpawnMinion(champ.Position + new Vector2(-30 + 6 * i, 24), EnemyKind.Wolf, 5);
            m.Hp = m.MaxHp = 999999;
            knot.Add(m);
        }
        bool sawPurge = false;
        for (int i = 0; i < 500 && !(champ.HeroMovesUsed.Contains("Purge") && champ.HeroMovesUsed.Contains("Whirl") && champ.HeroMovesUsed.Contains("Blink")); i++)
        {
            foreach (var m in knot) m.Hp = m.MaxHp;
            _g.Run.Mana = _g.Run.MaxMana;   // upkeep would send the shades home
            if (!sawPurge && champ.HeroMovesUsed.Contains("Purge")) { sawPurge = true; await Shot("16b_dawnblade_purge"); }
            await Wait(0.1);
        }
        Check(champ.HeroMovesUsed.Contains("Purge") && champ.HeroMovesUsed.Contains("Whirl") && champ.HeroMovesUsed.Contains("Blink"),
            $"against a crowd of shades he purges, whirls and blinks ({string.Join(", ", champ.HeroMovesUsed)}; {knot.Count(m => GodotObject.IsInstanceValid(m) && w.Minions.Contains(m))} shades still out)");
        foreach (var m in knot) if (GodotObject.IsInstanceValid(m) && !m.Dead) w.KillMinion(m, false);
        w.DamageEnemy(champ, 99999, DmgSource.Player);
        Check(_g.Hud.DeathOpen && _g.Hud.DeathText.Contains("VICTORY"), "killing the Dawnblade wins the run");
        await Shot("17_victory");
        _g.StartRun(4321);
        await Wait(0.3);
        w = _g.Current;
        _g.Player.God = true;

        // Continue: quit and come back to the same world, legion and dungeons.
        var keptCrypt = w.NearestCrypt(Area.ToTile(_g.Player.Position), true);
        keptCrypt.Cleared = true;
        _g.Run.Level = 4;
        _g.Run.Gold = 77;
        w.SpawnMinion(_g.Player.Position + new Vector2(8, 0), EnemyKind.Wolf, 3);
        w.RaiseRisen(EnemyKind.Bandit, 2, _g.Player.Position + new Vector2(-8, 0));
        var savedTile = Area.ToTile(_g.Player.Position);
        Check(SaveGame.Save(_g), "saved mid-run");
        _g.StartRun(_g.Run.Seed, SaveGame.Read());
        await Wait(0.3);
        w = _g.Current;
        _g.Player.God = true;
        Check(Area.ToTile(_g.Player.Position) == savedTile && _g.Run.Level == 4 && _g.Run.Gold == 77 && w.Minions.Count(m => !m.Shade.Risen) == 1 && w.Minions.First(m => !m.Shade.Risen).Shade.Level == 3
              && w.Minions.Count(m => m.Shade.Risen && m.ShadowOf == EnemyKind.Bandit) == 1
              && w.Gen.StructureAt(keptCrypt.Origin)?.Cleared == true,
            "continuing puts you back where you were, with your legion (and risen shadows) out and cleared dungeons still cleared");

        await V29Checks(_g.Current);
        await MetaChecks();

        // Death and restart.
        _g.Run.Gold = 77;
        int bank0 = Meta.D.Gold;
        _g.Player.God = false;
        _g.Player.Hurt(99999);
        Check(_g.Hud.DeathOpen && _g.GetTree().Paused && !SaveGame.Exists, "death screen shows and pauses, and the save is gone");
        Check(Meta.D.Gold == bank0 + 77 && _g.Run.Gold == 0 && Meta.D.LastBanked == 77, "dying banks the run's gold for the Bone Market");
        await Shot("10_death");
        _g.StartRun(999);
        await Wait(0.3);
        Check(_g.Run.Level == 1 && _g.Run.Equipped.Count == 0 && _g.Run.Bag.Count == 0 && !_g.Hud.DeathOpen, "new run starts clean");
    }

    static Vector2I FindOpenField(Area w, Vector2I near, int r)
    {
        for (int ring = 0; ring < 200; ring += 3)
            for (int k = 0; k < 16; k++)
            {
                var c = near + new Vector2I((int)(Math.Cos(k * 0.39) * ring), (int)(Math.Sin(k * 0.39) * ring));
                bool ok = true;
                for (int dy = -r / 2 - 1; dy <= r / 2 + 1 && ok; dy++)
                    for (int dx = -2; dx <= r; dx++)
                        if (!w.Walkable(c + new Vector2I(dx, dy)) || w.Gen.StructureAt(c + new Vector2I(dx, dy)) != null) { ok = false; break; }
                if (ok) return c;
            }
        return near;
    }

    /// <summary>
    /// Pushes the necromancer into every wall corner near a spot and checks they can always walk away again
    /// (a body that counts walls as floors and ceilings can wedge itself in a corner).
    /// </summary>
    int StuckSpots(Area w, Vector2I from, out int probed)
    {
        if (OS.GetCmdlineUserArgs().Contains("--nostuck")) { probed = 0; return 0; }
        var p = _g.Player;
        var start = p.Position;
        var seen = new System.Collections.Generic.HashSet<Vector2I> { from };
        var queue = new System.Collections.Generic.Queue<Vector2I>();
        queue.Enqueue(from);
        int stuck = 0;
        probed = 0;
        var dirs8 = Enumerable.Range(0, 8).Select(i => Vector2.FromAngle(i * Mathf.Pi / 4)).ToArray();
        while (queue.Count > 0 && seen.Count < 900)
        {
            var t = queue.Dequeue();
            foreach (var d in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                if (w.Walkable(t + d) && seen.Add(t + d)) queue.Enqueue(t + d);
            if (!dirs8.Any(d => !w.Walkable(t + (Vector2I)d.Round()))) continue;
            foreach (var push in dirs8)
            {
                // Walk into the wall for a moment, then try to leave in every direction.
                p.Position = Area.ToWorld(t);
                for (int i = 0; i < 8; i++) { p.Velocity = push * 260; p.MoveAndSlide(); }
                probed++;
                var wedged = p.Position;
                bool free = false;
                foreach (var d in dirs8)
                {
                    p.Position = wedged;
                    for (int i = 0; i < 4; i++) { p.Velocity = d * 90; p.MoveAndSlide(); }
                    if (p.Position.DistanceTo(wedged) > 2) { free = true; break; }
                }
                if (!free) { stuck++; if (stuck <= 3) GD.Print($"[autotest] wedged at {wedged} (tile {t}) pushing {push}"); }
            }
        }
        p.Position = start;
        p.Velocity = Vector2.Zero;
        return stuck;
    }

    /// <summary>A walkable tile just outside a structure, on the side facing the given point.</summary>
    static Vector2I Outside(Area w, Structure s, Vector2I toward)
    {
        var dir = ((Vector2)(toward - s.Center)).Normalized();
        for (int k = 18; k < 80; k++)
        {
            var t = s.Center + (Vector2I)(dir * k).Round();
            if (w.Walkable(t) && w.Gen.StructureAt(t) == null && w.Walkable(t + Vector2I.Down)) return t;
        }
        return s.ElderPos + Vector2I.Down * 2;
    }

    void GenerationSweep()
    {
        // Smooth terrain: almost no ground tile differs from all four of its neighbours (lone trees are on purpose).
        var gen = new WorldGen(1234);
        int lone = 0, land = 0;
        static int Kind(Tile t) => t switch { Tile.Grass or Tile.Grass2 or Tile.TallGrass => 0, Tile.Forest or Tile.Tree => 1, Tile.Water or Tile.DeepWater => 2, Tile.Sand => 3, Tile.Rock => 4, _ => 5 };
        for (int y = 0; y < 160; y++)
            for (int x = 0; x < 160; x++)
            {
                var t = gen.Base(x, y);
                if (t == Tile.Tree) continue;
                land++;
                int k = Kind(t);
                if (Kind(gen.Base(x + 1, y)) != k && Kind(gen.Base(x - 1, y)) != k && Kind(gen.Base(x, y + 1)) != k && Kind(gen.Base(x, y - 1)) != k) lone++;
            }
        Check(lone * 800 < land, $"terrain is smooth: {lone} of {land} tiles stand alone in another biome");

        int ok = 0, n = 12;
        for (int seed = 1; seed <= n; seed++)
        {
            var w = new Area();
            w.Init(_g, seed);
            var spawn = w.PlayerStart;
            var v = w.NearestVillage(spawn);
            var c = w.NearestCrypt(spawn, true);
            bool good = w.Walkable(spawn) && c != null && v != null && w.PathExists(Outside(w, v, spawn), v.ElderPos + Vector2I.Down, 120) && w.PathExists(spawn, c.Entrance, 200);
            if (good) ok++;
            else GD.Print($"[autotest] seed {seed}: starting village or crypt unreachable");
            w.Free();
        }
        Check(ok == n, $"village and crypt reachable from spawn across {n} seeds ({ok}/{n})");

        // Every kind of dungeon interior is connected, and they get harder further out.
        var probe = new Area();
        probe.Init(_g, 7);
        var dungeons = new System.Collections.Generic.List<Structure>();
        for (int ry = -5; ry <= 5; ry++)
            for (int rx = -5; rx <= 5; rx++)
                if (probe.Gen.StructureForRegion(new Vector2I(rx, ry)) is { Kind: StructureKind.Crypt } d) dungeons.Add(d);
        foreach (var d in dungeons.Where(d => !(probe.PathExists(d.Interior.Arrival, d.Interior.BossPos, 120) && probe.PathExists(d.Interior.Arrival, d.Interior.ChestPos, 120))))
            GD.Print($"[autotest] unreachable: {d.Name} {d.Style} boss {probe.PathExists(d.Interior.Arrival, d.Interior.BossPos, 120)} chest {probe.TileAt(d.Interior.ChestPos)}");
        int linked = dungeons.Count(d => probe.PathExists(d.Interior.Arrival, d.Interior.BossPos, 120) && probe.PathExists(d.Interior.Arrival, d.Interior.ChestPos, 120)
                                         && probe.TileAt(d.Interior.ExitPos) == Tile.Stairs);
        var styles = dungeons.Select(d => d.Style).Distinct().Count();
        Check(dungeons.Count > 5 && linked == dungeons.Count, $"dungeon interiors are fully connected ({linked}/{dungeons.Count})");
        Check(styles == 9, $"all nine kinds of dungeon appear ({styles} styles)");
        var near = dungeons.OrderBy(d => ((Vector2)d.Region).Length()).First();
        var farD = dungeons.OrderByDescending(d => ((Vector2)d.Region).Length()).First();
        Check(farD.Level > near.Level + 3, $"dungeons further out are higher level ({near.Level} near, {farD.Level} far)");
        probe.Free();
    }
}
