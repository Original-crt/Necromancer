using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Necromancer;

/// <summary>
/// Saves and loads a run as JSON (user://save.json): the world seed, where you stand, your stats, items, the hunt,
/// every shade (kind, name, level, XP, rank, state, mending time), the formations, and what happened to each
/// village and dungeon. The world itself is rebuilt from the seed.
/// </summary>
public static class SaveGame
{
    public static string FilePath = "user://save.json";
    static string Full => ProjectSettings.GlobalizePath(FilePath);
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };

    public class ShadeData
    {
        public int Id, Level, Xp, Rank;
        public string Kind, Name, State;
        public bool Unique;
    }

    public class ItemData
    {
        public string Name, Slot, Rarity, Def;
        public Dictionary<string, int> Stats = new();
        public List<KeyValuePair<string, int>> Powers = new();
    }

    public class SlotData { public string Kind; public int X, Y; }

    /// <summary>What became of a world boss (slain, seen, its wounds).</summary>
    public class WorldBossData { public string Kind; public bool Slain, Seen; public float Hp = -1; }

    public class StructureData
    {
        public int X, Y;
        public bool Cleared, ChestOpened, Alarmed;
        public float SavedHp;
        public int Guards, Archers, Villagers;
        public bool Smith, Bank;
        public int Knights, Breached;
    }

    public class Data
    {
        public int Version = 1;
        public int Seed;
        public int TileX, TileY;
        public int Level, Xp, Gold, Kills, CryptsCleared, ShrinePurchases, BasicPoints, SpecialPoints;
        public float Hp, Mana;
        public double TimeAlive;
        public bool GotLivingMask;
        public Dictionary<string, int> Alloc = new();
        public Dictionary<string, ItemData> Equipped = new();
        public List<ItemData> Bag = new();
        public float HuntTimer;
        public int HuntsDone;
        public string HunterKind, HunterName;
        public int HunterLevel;
        public List<ShadeData> Shades = new();
        public List<ShadeData> Risen = new();   // one-life shadows raised with Arise that were out
        public int NextShadeId;
        public float VeilCooldown;
        public bool SecondWind;
        public List<string> Potions = new();
        public List<int> AmbushSpots = new();   // x, y pairs
        public int PotionIndex;
        public int ActivePreset;
        public List<List<SlotData>> Presets = new();
        public List<StructureData> Structures = new();
        public float RivalTimer = -1;            // the rival necromancer
        public int RivalMeets, RivalSlain;
        public string RivalName;
        public List<WorldBossData> WorldBosses = new();
    }

    public static bool Exists => File.Exists(Full);

    public static void Delete()
    {
        try { if (File.Exists(Full)) File.Delete(Full); } catch (Exception e) { GD.PrintErr($"Could not delete save: {e.Message}"); }
    }

    static T Parse<T>(string s) where T : struct, Enum => Enum.Parse<T>(s);

    static ItemData ToData(Item it) => new()
    {
        Name = it.Name, Slot = it.Slot.ToString(), Rarity = it.Rarity.ToString(), Def = it.DefId,
        Stats = it.Stats.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
        Powers = it.Powers.Select(p => new KeyValuePair<string, int>(p.power.ToString(), p.value)).ToList(),
    };

    static Item FromData(ItemData d)
    {
        var it = new Item { Name = d.Name, Slot = Parse<ItemSlot>(d.Slot), Rarity = Parse<Rarity>(d.Rarity) };
        foreach (var kv in d.Stats) it.Stats[Parse<Stat>(kv.Key)] = kv.Value;
        foreach (var kv in d.Powers) it.Powers.Add((Parse<ItemPower>(kv.Key == "MendSpeed" ? "UpkeepCut" : kv.Key), kv.Value));  // renamed in v0.12
        if (ItemCatalog.Get(d.Def) is ItemDef def) { it.DefId = def.Id; it.IconIndex = def.Icon; it.Flavor = def.Flavor; }
        return it;
    }

    public static Data Capture(Main g)
    {
        var r = g.Run;
        var tile = Area.ToTile(g.Player.Position);
        var d = new Data
        {
            Seed = r.Seed, TileX = tile.X, TileY = tile.Y,
            Level = r.Level, Xp = r.Xp, Gold = r.Gold, Kills = r.Kills, CryptsCleared = r.CryptsCleared, ShrinePurchases = r.ShrinePurchases,
            BasicPoints = r.BasicPoints, SpecialPoints = r.SpecialPoints, Hp = r.Hp, Mana = r.Mana, TimeAlive = r.TimeAlive,
            GotLivingMask = r.GotLivingMask,
            Alloc = r.Alloc.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
            Equipped = r.Equipped.ToDictionary(kv => kv.Key.ToString(), kv => ToData(kv.Value)),
            Bag = r.Bag.Select(ToData).ToList(),
            HuntTimer = g.ActiveHunter != null ? 25 : r.HuntTimer, HuntsDone = r.HuntsDone,
            HunterKind = r.NextHunter?.Kind.ToString(), HunterName = r.NextHunter?.Name, HunterLevel = r.NextHunter?.Level ?? 0,
            NextShadeId = r.NextShadeId, VeilCooldown = r.VeilCooldown, SecondWind = r.SecondWind, Potions = new List<string>(r.Potions), PotionIndex = r.PotionIndex,
            AmbushSpots = r.AmbushSpots.SelectMany(p => new[] { p.X, p.Y }).ToList(),
            ActivePreset = r.ActivePreset,
            Shades = r.Shades.Select(s => new ShadeData
            {
                Id = s.Id, Kind = s.Kind.ToString(), Name = s.Name, Unique = s.Unique, Level = s.Level, Xp = s.Xp, Rank = s.Rank,
                State = s.State.ToString(),
            }).ToList(),
            Risen = g.Current.Minions.Where(m => m.Shade.Risen && !m.Dead && m.Lifetime <= 0)
                .Select(m => new ShadeData { Kind = m.Shade.Kind.ToString(), Level = m.Shade.Level }).ToList(),
            Presets = r.Presets.Select(p => p.Select(sl => new SlotData { Kind = sl.Kind.ToString(), X = sl.Cell.X, Y = sl.Cell.Y }).ToList()).ToList(),
            RivalTimer = g.ActiveRival != null ? 30 : r.RivalTimer, RivalMeets = r.RivalMeets, RivalSlain = r.RivalSlain, RivalName = r.RivalName,
            WorldBosses = r.BossState.Select(kv => new WorldBossData { Kind = kv.Key.ToString(), Slain = kv.Value.Slain, Seen = kv.Value.Seen, Hp = kv.Value.Hp }).ToList(),
        };
        foreach (var s in g.Current.Gen.KnownStructures)
            if (s.Cleared || s.ChestOpened || s.Alarmed || s.SavedHp >= 0 || s.GuardsKilled + s.ArchersKilled + s.VillagersKilled > 0 || s.SmithLooted || s.BankLooted || s.KnightsKilled > 0 || s.Breached != 0)
                d.Structures.Add(new StructureData
                {
                    X = s.Origin.X, Y = s.Origin.Y, Cleared = s.Cleared, ChestOpened = s.ChestOpened, Alarmed = s.Alarmed, SavedHp = s.SavedHp,
                    Guards = s.GuardsKilled, Archers = s.ArchersKilled, Villagers = s.VillagersKilled, Smith = s.SmithLooted, Bank = s.BankLooted, Knights = s.KnightsKilled, Breached = s.Breached,
                });
        return d;
    }

    public static bool Save(Main g)
    {
        if (g.Run == null || g.Player == null || g.Player.Dead || g.Current == null) return false;
        try
        {
            var json = JsonSerializer.Serialize(Capture(g), Json);
            var tmp = Full + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, Full, true);
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"Save failed: {e.Message}");
            return false;
        }
    }

    public static Data Read()
    {
        try { return Exists ? JsonSerializer.Deserialize<Data>(File.ReadAllText(Full), Json) : null; }
        catch (Exception e)
        {
            GD.PrintErr($"Save unreadable, starting fresh: {e.Message}");
            return null;
        }
    }

    /// <summary>Fills a fresh RunState (made from d.Seed) with the saved run.</summary>
    public static void ApplyRun(RunState r, Data d)
    {
        r.Level = d.Level; r.Xp = d.Xp; r.Gold = d.Gold; r.Kills = d.Kills; r.CryptsCleared = d.CryptsCleared;
        r.ShrinePurchases = d.ShrinePurchases; r.BasicPoints = d.BasicPoints; r.SpecialPoints = d.SpecialPoints;
        r.TimeAlive = d.TimeAlive; r.GotLivingMask = d.GotLivingMask;
        r.Alloc.Clear();
        foreach (var kv in d.Alloc) r.Alloc[Parse<Stat>(kv.Key)] = kv.Value;
        r.Equipped.Clear();
        foreach (var kv in d.Equipped) r.Equipped[Parse<ItemSlot>(kv.Key)] = FromData(kv.Value);
        r.Bag.Clear();
        r.Bag.AddRange(d.Bag.Select(FromData));
        r.HuntTimer = d.HuntTimer; r.HuntsDone = d.HuntsDone;
        r.NextHunter = d.HunterKind != null ? new HunterInfo(Parse<EnemyKind>(d.HunterKind), d.HunterName, d.HunterLevel) : null;
        r.Shades.Clear();
        foreach (var s in d.Shades)
            r.Shades.Add(new Shade
            {
                Id = s.Id, Kind = Parse<EnemyKind>(s.Kind), Name = s.Name, Unique = s.Unique, Level = s.Level, Xp = s.Xp, Rank = s.Rank,
                State = s.State == "Active" ? ShadeState.Active : ShadeState.Stored,   // "Mending" (before v0.15) loads as stored
            });
        r.NextShadeId = Math.Max(d.NextShadeId, r.Shades.Count == 0 ? 1 : r.Shades.Max(s => s.Id) + 1);
        r.VeilCooldown = d.VeilCooldown;
        r.SecondWind = d.SecondWind;
        r.Potions.Clear();
        if (d.Potions != null) r.Potions.AddRange(d.Potions);
        r.AmbushSpots.Clear();
        if (d.AmbushSpots != null) for (int i = 0; i + 1 < d.AmbushSpots.Count; i += 2) r.AmbushSpots.Add(new Vector2I(d.AmbushSpots[i], d.AmbushSpots[i + 1]));
        r.PotionIndex = d.PotionIndex;
        for (int i = 0; i < RunState.PresetCount; i++)
        {
            r.Presets[i].Clear();
            if (i < d.Presets.Count)
                r.Presets[i].AddRange(d.Presets[i].Select(sl => new FormationSlot(Parse<EnemyKind>(sl.Kind), new Vector2I(sl.X, sl.Y))));
        }
        r.ActivePreset = Math.Clamp(d.ActivePreset, 0, RunState.PresetCount - 1);
        if (d.RivalTimer >= 0) r.RivalTimer = d.RivalTimer;
        r.RivalMeets = d.RivalMeets; r.RivalSlain = d.RivalSlain; r.RivalName = d.RivalName;
        r.BossState.Clear();
        foreach (var wb in d.WorldBosses ?? new List<WorldBossData>())
            if (Enum.TryParse<EnemyKind>(wb.Kind, out var k)) r.BossState[k] = new WorldBossState { Slain = wb.Slain, Seen = wb.Seen, Hp = wb.Hp };
        r.Hp = Math.Min(d.Hp, r.MaxHp);
        r.Mana = Math.Min(d.Mana, r.MaxMana);
    }

    /// <summary>Restores what happened to villages and dungeons (before they are populated).</summary>
    public static void ApplyWorld(WorldGen gen, Data d)
    {
        foreach (var sd in d.Structures)
        {
            var s = gen.StructureAt(new Vector2I(sd.X, sd.Y));
            if (s == null || s.Origin != new Vector2I(sd.X, sd.Y)) continue;
            s.Cleared = sd.Cleared; s.ChestOpened = sd.ChestOpened; s.Alarmed = sd.Alarmed; s.SavedHp = sd.SavedHp;
            s.GuardsKilled = sd.Guards; s.ArchersKilled = sd.Archers; s.VillagersKilled = sd.Villagers;
            s.SmithLooted = sd.Smith; s.BankLooted = sd.Bank; s.KnightsKilled = sd.Knights; s.Breached = sd.Breached;
        }
    }
}
