using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>Root node: owns the run, the player, the HUD and area switching.</summary>
public partial class Main : Node2D
{
    public RunState Run;
    public Player Player;
    public Hud Hud;
    public Area Current;
    Structure _lastStructure;
    public Enemy ActiveHunter;

    List<Item> _choices = new();
    readonly Queue<(string title, List<Item> items)> _choiceQueue = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Balance.Load();
        SetupInput();
        Art.InstallFont();
        Hud = new Hud { Game = this };
        AddChild(Hud);
        Menu = new MenuScreen { Game = this };
        AddChild(Menu);

        var args = OS.GetCmdlineUserArgs();
        if (args.FirstOrDefault(a => a.StartsWith("--dump-balance=")) is string dump)
        {
            System.IO.File.WriteAllText(dump.Substring(15), Balance.ToJson(new Balance()));
            GetTree().Quit();
            return;
        }
        int seed = (int)(Time.GetUnixTimeFromSystem() % 1000000);
        bool seeded = false;
        foreach (var a in args)
            if (a.StartsWith("--seed=")) { seed = int.Parse(a.Substring(7)); seeded = true; }
        if (args.Contains("--autotest"))
        {
            SaveGame.FilePath = "user://autotest_save.json"; // never touch the player's save...
            Meta.Reset("user://autotest_meta.json");        // ...or their banked gold and upgrades
        }
        else Meta.Load();
        if (seeded || args.Contains("--autotest")) StartRun(seed);
        else ShowMenu();

        if (args.Contains("--autotest"))
        {
            string shots = args.FirstOrDefault(a => a.StartsWith("--shots="))?.Substring(8);
            _ = new AutoTest(this, shots).Run();
        }
    }

    static void SetupInput()
    {
        void Keys(string action, params Key[] keys)
        {
            if (!InputMap.HasAction(action)) InputMap.AddAction(action);
            foreach (var k in keys) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = k });
        }
        void Mouse(string action, MouseButton b)
        {
            if (!InputMap.HasAction(action)) InputMap.AddAction(action);
            InputMap.ActionAddEvent(action, new InputEventMouseButton { ButtonIndex = b });
        }
        Keys("move_left", Key.A, Key.Left);
        Keys("move_right", Key.D, Key.Right);
        Keys("move_up", Key.W, Key.Up);
        Keys("move_down", Key.S, Key.Down);
        Keys("attack", Key.Space);
        Mouse("attack", MouseButton.Left);
        Keys("summon_legion", Key.F);
        Keys("legion", Key.L);
        Mouse("absorb", MouseButton.Right);
        Keys("dash", Key.Shift);
        Keys("sacrifice", Key.C);
        Keys("recall", Key.X);
        Keys("veil", Key.V);
        Keys("arise", Key.Q);
        Keys("save", Key.F5);
        Keys("interact", Key.E);
        Keys("restart", Key.R);
        Keys("minimap", Key.M);
        Keys("pick1", Key.Key1);
        Keys("pick2", Key.Key2);
        Keys("pick3", Key.Key3);
        Keys("fullscreen", Key.F11);
        Keys("pause", Key.Escape);
        Keys("menu_accept", Key.Enter, Key.KpEnter);
        Keys("inventory", Key.I, Key.Tab);
        Keys("potion", Key.G);
        Keys("potion_next", Key.T);
    }

    /// <summary>Starts a new run, or continues a saved one when given its data.</summary>
    public void StartRun(int seed, SaveGame.Data save = null)
    {
        GetTree().Paused = false;
        Menu.Visible = false;
        Hud.Visible = true;
        _abandonArmed = false;
        if (Current != null && IsInstanceValid(Current)) Current.QueueFree();
        _choiceQueue.Clear();
        _lastStructure = null;
        ActiveHunter = null;
        ActiveParty = null;
        ActiveRival = null;
        Hud.HideChoices();
        Hud.HideDeath();
        Hud.HideDialogue();
        Hud.Inventory.Close();
        Hud.Legion.Visible = false;

        Run = new RunState(seed);
        if (save != null) SaveGame.ApplyRun(Run, save);
        else
        {
            SaveGame.Delete();
            Meta.ApplyToNewRun(Run);   // Bone Market upgrades and the items bought for this run
        }
        _autosave = AutosaveEvery;
        Current = new Area();
        Current.Init(this, seed);
        if (save != null) SaveGame.ApplyWorld(Current.Gen, save);
        AddChild(Current);
        MoveChild(Hud, -1);
        var start = save != null ? Area.ToWorld(new Vector2I(save.TileX, save.TileY)) : Area.ToWorld(Current.PlayerStart);
        Player = new Player { Game = this, Name = "Player", Area = Current, Position = start };
        Current.Entities.AddChild(Player);
        Current.Stream(force: true);
        Player.SnapCamera();
        if (save != null)
        {
            // Shades that were out when you saved rise again beside you.
            foreach (var s in Run.Shades.Where(s => s.State == ShadeState.Active).ToList())
            {
                s.State = ShadeState.Stored;
                if (Current.LegionOut < Run.ActiveCap) Current.SummonShade(s, Player.Position + new Vector2(Current.Rng.Next(-12, 12), Current.Rng.Next(-12, 12)));
            }
            foreach (var r in save.Risen)
                Current.RaiseRisen(Enum.Parse<EnemyKind>(r.Kind), r.Level, Player.Position + new Vector2(Current.Rng.Next(-14, 14), Current.Rng.Next(-14, 14)));
            Current.ReassignSlots();
            Run.EnsureNextHunter();
            if (Run.Shades.Count == 0) StarterCorpse();
            Hud.Banner($"Welcome back. Level {Run.Level}, {Run.Shades.Count} shadows in your legion  (F5 saves)", 3.5f);
            return;
        }
        StarterCorpse();
        Run.EnsureNextHunter();
    }

    /// <summary>A fresh kill to start with (also on a continued save with no shades): reap the dead wolf, then raise it.</summary>
    void StarterCorpse()
    {
        // Below the start banner so it can be seen, on a clear tile (no bush or rock on top of it).
        var at = Player.Position + new Vector2(0, 14);
        foreach (var off in new[] { new Vector2(30, 44), new Vector2(-30, 44), new Vector2(0, 48), new Vector2(40, 30), new Vector2(-40, 30) })
        {
            var t = Area.ToTile(Player.Position + off);
            if (Current.Walkable(t) && Enumerable.Range(-1, 3).All(dy => Current.ObjectsLayer.GetCellSourceId(t + new Vector2I(0, dy)) == -1)) { at = Player.Position + off; break; }
        }
        var first = Current.SpawnCorpse(at, EnemyKind.Wolf, 1);
        first.Permanent = true;
        Hud.Banner("A dead wolf lies beside you. Right-click it to reap its shadow, then press F to raise your legion", 4.5f);
    }

    public void EnterDungeon(Structure entrance)
    {
        Teleport(entrance.Interior.Arrival);
        Hud.Banner($"{entrance.Name}  (level {entrance.Level})", 2.5f);
    }

    public void LeaveDungeon(Structure inside)
    {
        Teleport(inside.Parent.Entrance);
    }

    public void HuntTick(float dt)
    {
        if (Player.Dead) return;
        if (ActiveHunter != null)
        {
            if (IsInstanceValid(ActiveHunter) && !ActiveHunter.Dead) return;
            // A party hunts on while any of them still stands.
            if (ActiveParty?.Alive.FirstOrDefault() is Enemy next) { ActiveHunter = next; return; }
            ActiveParty = null;
            // Despawned without dying (you outran them or went somewhere else): they pick up the trail again soon.
            ActiveHunter = null;
            Run.HuntTimer = 25;
            Hud.Banner($"{Run.EnsureNextHunter().Name} lost your trail. For now", 2.5f);
            return;
        }
        Run.HuntTimer -= dt;
        if (Run.HuntTimer <= 0) SpawnHunter();
    }

    public Enemy SpawnHunter()
    {
        var info = Run.EnsureNextHunter();
        var w = Current;
        var pt = Area.ToTile(Player.Position);
        var at = Vector2.Zero;
        for (int i = 0; i < 30 && at == Vector2.Zero; i++)
        {
            var c = w.RandomWalkableNear(Player.Position, 190, 250);
            if (c != Player.Position && w.PathExists(Area.ToTile(c), pt, 40)) at = c;
        }
        if (at == Vector2.Zero) at = w.RandomWalkableNear(Player.Position, 90, 160);
        // A hunter you have already outranked comes at your level, so rushing through the ranks does not make the hunts trivial.
        var (level, power) = HunterScale(info.Level, Run.Level);
        var h = w.SpawnEnemy(info.Kind, at, level);
        if (power > 1) h.Soften(power, power);
        h.HeroName = info.Name;
        h.Alert(Player, Player.Position);
        ActiveHunter = h;
        Run.HuntTimer = 0;
        if (Run.PartyDue)
        {
            var party = SpawnCompanions(h, info, level);
            Hud.Banner($"A hero party has found you! {string.Join(", ", party.Members.Select(m => m.HeroName))}", 3.5f);
            return h;
        }
        Hud.Banner(level > info.Level ? $"{info.Name} (level {level}, matching yours) has found you!" : $"{info.Name} (level {level}) has found you!", 3f);
        return h;
    }

    /// <summary>A hunter whose rank you have passed simply comes at your level (no extra margin or power).</summary>
    public static (int level, float power) HunterScale(int rank, int playerLevel) =>
        playerLevel <= rank ? (rank, 1f) : (playerLevel, 1f);

    public void OnHeroEngaged(Enemy e)
    {
        if (e.Kind == EnemyKind.Champion) Hud.Banner("Aurelion: So the grave-robber comes to me at last. Kneel.", 3f);
    }

    public void OnHunterSlain(Enemy e)
    {
        if (e.Party != null)
        {
            var left = e.Party.Alive.Where(m => m != e).ToList();
            if (left.Count > 0)
            {
                ActiveHunter = left[0];
                Hud.Banner($"{e.DisplayName} falls! {left.Count} of the party still hunt{(left.Count == 1 ? "s" : "")} you", 3f);
                return;
            }
            ActiveParty = null;
        }
        Run.HuntsDone++;
        Run.NextHunter = null;
        Run.HuntTimer = Balance.C.HuntBetween;
        ActiveHunter = null;
        Run.EnsureNextHunter();
        Hud.Banner($"{e.DisplayName} is dead. Reap them quickly, and beware: the next one will be stronger", 3.5f);
    }

    public void OnChampionSlain()
    {
        SaveGame.Delete();
        GetTree().Paused = true;
        int gold = Meta.BankRun(Run);
        Hud.ShowDeath($"VICTORY\n\nAurelion the Dawnblade falls, and the last hope of the living with him.\n\n{RunSummary()}\n\n{BankLine(gold)}\n\n[R] start a new run     [Enter] main menu");
    }

    static string BankLine(int gold) => $"+{gold} gold banked  ({Meta.D.Gold} in the Bone Market)";

    public MenuScreen Menu;
    bool _abandonArmed;

    /// <summary>Opens the main menu. A run in progress is saved first and can be continued from the menu.</summary>
    public void ShowMenu()
    {
        if (Run != null && Player != null && !Player.Dead && !Hud.DeathOpen && Current != null) SaveGame.Save(this);
        if (Current != null && IsInstanceValid(Current)) Current.QueueFree();
        Current = null;
        Player = null;
        Run = null;
        ActiveHunter = null;
        ActiveParty = null;
        ActiveRival = null;
        _choiceQueue.Clear();
        Hud.HideChoices();
        Hud.HideDeath();
        Hud.HideDialogue();
        Hud.Inventory.Close();
        Hud.Legion.Visible = false;
        Hud.Banner("", 0.01f);
        Hud.Visible = false;
        GetTree().Paused = false;
        _abandonArmed = false;
        Menu.ShowMain();
    }

    public void ContinueFromMenu()
    {
        var save = SaveGame.Read();
        if (save == null) return;
        Hud.Visible = true;
        StartRun(save.Seed, save);
    }

    /// <summary>Starts over. A saved run is abandoned (after a second click), and its gold is banked.</summary>
    public void NewRunFromMenu()
    {
        if (SaveGame.Exists)
        {
            if (!_abandonArmed)
            {
                _abandonArmed = true;
                Menu.SetNote("A new run abandons your saved one (its gold is banked). Click New run again to confirm.");
                return;
            }
            var old = SaveGame.Read();
            if (old != null)
            {
                var r = new RunState(old.Seed);
                SaveGame.ApplyRun(r, old);
                Meta.BankRun(r);
            }
            SaveGame.Delete();
        }
        Hud.Visible = true;
        StartRun((int)(Time.GetUnixTimeFromSystem() % 1000000));
    }

    /// <summary>Moves the necromancer (and their minions) to a tile. Used by the autotest and debug tools.</summary>
    public void Teleport(Vector2I tile)
    {
        Player.Position = Area.ToWorld(tile);
        foreach (var m in Current.Minions) m.Position = Player.Position + new Vector2(Current.Rng.Next(-12, 12), Current.Rng.Next(-12, 12));
        Current.Stream(force: true);
        Player.SnapCamera();
    }

    public void OnBossDefeated(Structure dungeon, string name)
    {
        Run.CryptsCleared++;
        Hud.Banner($"{name} falls! Reap it before its soul slips away. ({Run.CryptsCleared} dungeons cleared)", 4f);
    }

    public void OnPlayerDied()
    {
        SaveGame.Delete();
        GetTree().Paused = true;
        int gold = Meta.BankRun(Run);
        Hud.ShowDeath($"YOU HAVE PERISHED\n\n{RunSummary()}\n\n{BankLine(gold)}\n\n[R] rise again in a new world     [Enter] main menu");
    }

    string RunSummary()
    {
        var t = TimeSpan.FromSeconds(Run.TimeAlive);
        return $"Level {Run.Level}  -  {Run.Kills} kills  -  {Run.CryptsCleared} dungeons  -  {Run.HuntsDone} heroes slain  -  {(int)t.TotalMinutes}m {t.Seconds}s  -  seed {Run.Seed}\n\nBuild: {Run.BuildSummary()}";
    }

    public void GainXp(int amount)
    {
        int levels = Run.GainXp(amount);
        for (int i = 0; i < levels; i++)
        {
            int lvl = Run.Level - levels + i + 1;
            Run.Hp = Mathf.Min(Run.MaxHp, Run.Hp + Run.MaxHp * 0.3f);
            Hud.Banner(lvl % 5 == 0 ? $"Level {lvl}! A special stat point. Press I to spend it" : $"Level {lvl}! Press I to spend your stat points", 3f);
        }
    }

    /// <summary>Opens a "pick one of these items" choice (chests, the shrine). Choices queue up if several arrive at once.</summary>
    public void OfferItems(string title, List<Item> items)
    {
        _choiceQueue.Enqueue((title, items));
        if (!Hud.ChoiceOpen) ShowNextChoice();
    }

    void ShowNextChoice()
    {
        if (_choiceQueue.Count > 0)
        {
            var (title, items) = _choiceQueue.Dequeue();
            _choices = items;
            Hud.ShowChoices(title, _choices);
            GetTree().Paused = true;
            return;
        }
        Hud.HideChoices();
        if (!Hud.DeathOpen) GetTree().Paused = false;
    }

    public void PickItem(int index)
    {
        if (!Hud.ChoiceOpen || index < 0 || index >= _choices.Count) return;
        var item = _choices[index];
        if (Run.Take(item)) Hud.Banner($"{item.Name} is in your bag. Press I to equip it", 2.5f);
        else
        {
            Current.SpawnItem(Player.Position + new Vector2(0, 10), item);
            Hud.Banner($"Your bag is full. {item.Name} lies at your feet", 2.5f);
        }
        Hud.HideChoices();
        ShowNextChoice();
    }

    public void OpenInventory()
    {
        Hud.Inventory.Open();
        GetTree().Paused = true;
    }

    public void OpenLegion()
    {
        Hud.Legion.Open();
        GetTree().Paused = true;
    }

    public void CloseLegion()
    {
        if (Hud.Legion.PendingShade != null)
        {
            Hud.Banner($"You let {Hud.Legion.PendingShade.Title} go", 1.5f);
            Hud.Legion.PendingShade = null;
        }
        Hud.Legion.Close();
        GetTree().Paused = false;
    }

    /// <summary>Storage is full and a new shade was reaped: open the roster so a shade can be released for it (Esc skips it).</summary>
    public void OfferRelease(Shade pending)
    {
        Hud.Legion.PendingShade = pending;
        if (!Hud.Legion.Visible) Hud.Legion.Open();
        GetTree().Paused = true;
    }

    public void OpenMap()
    {
        Hud.Map.Open();
        GetTree().Paused = true;
    }

    public void CloseMap()
    {
        Hud.Map.Close();
        GetTree().Paused = false;
    }

    public void CloseInventory()
    {
        Hud.Inventory.Close();
        GetTree().Paused = false;
    }

    /// <summary>Three different items to choose from; luck pushes the rarity up. low: a shallow dungeon's
    /// table (Rare at most, and seldom), with lowBonus multiplying its Rare chance.</summary>
    public List<Item> RollChoices(float luck, Rarity? min = null, int level = 0, bool low = false, float lowBonus = 1)
    {
        var list = new List<Item>();
        var seen = new HashSet<string>();
        for (int i = 0; i < 3; i++)
        {
            Rarity? exact = null;
            if (low)
            {
                var r = ItemGen.RollLowRarity(Run.Rng, lowBonus);
                exact = min is Rarity m && r < m ? m : r;
            }
            var it = ItemGen.Roll(Run.Rng, Math.Max(level, Run.Level), min, luck + Meta.ChestLuck, exact, seen);
            seen.Add(it.DefId);
            list.Add(it);
        }
        return list;
    }

    public int ShrineCost => 15 + 10 * Run.ShrinePurchases;

    /// <summary>The Bone Shrine mends flesh and refills mana, for gold (items only come from dungeon chests).</summary>
    public void UseShrine()
    {
        if (Run.Gold < ShrineCost)
        {
            Hud.ShowDialogue($"The Bone Shrine hums. It wants {ShrineCost} gold to mend you. You have {Run.Gold}.");
            return;
        }
        Run.Gold -= ShrineCost;
        Run.ShrinePurchases++;
        Run.Hp = Run.MaxHp;
        Run.Mana = Run.MaxMana;
        foreach (var m in Current.Minions) m.Hp = m.MaxHp;
        Current.SpawnEffect(Player.Position, 1.2f);
        Hud.Banner("The shrine mends you and your servants", 2f);
    }

    const float AutosaveEvery = 60;
    float _autosave = AutosaveEvery;

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest) return;
        if (!OS.GetCmdlineUserArgs().Contains("--autotest") && Run != null && Player != null && !Player.Dead && !Hud.DeathOpen) SaveGame.Save(this);
        FlushGarbage();
    }

    /// <summary>
    /// Runs pending C# finalizers while the engine is still alive. Left for shutdown, finalizers of dropped Godot
    /// objects can race the engine's teardown and crash it on exit.
    /// </summary>
    public static void FlushGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    public void QuitGame(int code = 0)
    {
        FlushGarbage();
        GetTree().Quit(code);
    }

    public override void _Process(double delta)
    {
        if (Menu.Visible || Run == null)
        {
            if (Input.IsActionJustPressed("pause") && Menu.CareerDialogOpen) Menu.HideCareerReset();
            else if (Input.IsActionJustPressed("pause") && Menu.MarketOpen) Menu.ShowMain();
            return;
        }
        if (!GetTree().Paused && !Hud.DeathOpen && Player != null && !Player.Dead && (_autosave -= (float)delta) <= 0)
        {
            _autosave = AutosaveEvery;
            SaveGame.Save(this);
        }
        if (Input.IsActionJustPressed("save") && !Hud.DeathOpen && SaveGame.Save(this)) Hud.Banner("Game saved", 1.2f);
        if (Input.IsActionJustPressed("fullscreen"))
        {
            var mode = DisplayServer.WindowGetMode();
            DisplayServer.WindowSetMode(mode == DisplayServer.WindowMode.Fullscreen ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
        if (Hud.DeathOpen)
        {
            if (Input.IsActionJustPressed("restart")) StartRun((int)(Time.GetUnixTimeFromSystem() % 1000000));
            else if (Input.IsActionJustPressed("menu_accept")) ShowMenu();
            return;
        }
        if (Hud.ChoiceOpen)
        {
            if (Input.IsActionJustPressed("pick1")) PickItem(0);
            else if (Input.IsActionJustPressed("pick2")) PickItem(1);
            else if (Input.IsActionJustPressed("pick3")) PickItem(2);
            return;
        }
        if (Hud.LegionOpen)
        {
            if (Input.IsActionJustPressed("legion") || Input.IsActionJustPressed("pause")) CloseLegion();
            return;
        }
        if (Input.IsActionJustPressed("legion") && !GetTree().Paused && Current != null)
        {
            OpenLegion();
            return;
        }
        if (Hud.MapOpen)
        {
            if (Input.IsActionJustPressed("minimap") || Input.IsActionJustPressed("pause")) CloseMap();
            return;
        }
        if (Input.IsActionJustPressed("minimap") && !GetTree().Paused && Current != null)
        {
            OpenMap();
            return;
        }
        if (Hud.InventoryOpen)
        {
            if (Input.IsActionJustPressed("inventory") || Input.IsActionJustPressed("pause")) CloseInventory();
            return;
        }
        if (Input.IsActionJustPressed("inventory") && !GetTree().Paused)
        {
            OpenInventory();
            return;
        }
        if (Input.IsActionJustPressed("pause"))
        {
            GetTree().Paused = !GetTree().Paused;
            Hud.Banner(GetTree().Paused ? "Paused (Esc to resume, Enter for the main menu)" : "", GetTree().Paused ? 99999 : 0.01f);
        }
        if (GetTree().Paused && Input.IsActionJustPressed("menu_accept") && !Hud.ChoiceOpen && !Hud.LegionOpen) { ShowMenu(); return; }
        if (GetTree().Paused || Current == null) return;
        if (Current.CurrentStructure != _lastStructure)
        {
            _lastStructure = Current.CurrentStructure;
            if (_lastStructure != null) Hud.Banner(Current.Title, 2f);
        }
        if (Input.IsActionJustPressed("interact"))
        {
            if (Hud.DialogueOpen)
            {
                var accept = Hud.TakeConfirm();   // E on an offer (the rival's alliance) accepts it
                Hud.HideDialogue();
                accept?.Invoke();
            }
            else Current?.NearestInteractable()?.OnUse?.Invoke(Current.NearestInteractable());
        }
        if (Hud.DialogueOpen && Current != null && Player.Position.DistanceTo(Current.NearestInteractable()?.Position ?? new Vector2(-9999, -9999)) > 40)
            Hud.HideDialogue();
    }
}
