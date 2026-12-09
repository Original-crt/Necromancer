using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Necromancer;

/// <summary>Permanent upgrades bought with banked gold in the Bone Market.</summary>
public enum Upgrade
{
    // simple
    Vitality, DeepReserves, Hardened, Fleet, Scholar, Clarity,
    // unique
    BonePurse, GraveRobber, KeenReaper, EarlyRiser, LongNight, LuckyChests, Tutor, LegionBanner, SecondWind,
}

public record UpgradeDef(Upgrade Id, string Name, string Effect, int MaxLevel, int BaseCost, bool Unique);

/// <summary>
/// Meta-progression, kept between runs in user://meta.json: banked gold, permanent upgrades, and items bought
/// for the next run. Gold earned in a run is banked when the run ends (death, victory or abandoning it); a new
/// run always starts with 0 gold in hand.
/// </summary>
public static class Meta
{
    public static readonly UpgradeDef[] Upgrades =
    {
        new(Upgrade.Vitality, "Vitality", "+1 Health point (+3 max HP)", 5, 40, false),
        new(Upgrade.DeepReserves, "Deep Reserves", "+1 Mana point (+10 max mana, +0.05 regen)", 5, 40, false),
        new(Upgrade.Hardened, "Hardened Bones", "+1 Defense point", 5, 50, false),
        new(Upgrade.Fleet, "Fleet Feet", "+1 Speed point (+4% move speed)", 3, 50, false),
        new(Upgrade.Scholar, "Scholar of Death", "+5% essence (XP)", 5, 60, false),
        new(Upgrade.Clarity, "Clarity", "+0.1 mana per second", 4, 70, false),
        new(Upgrade.BonePurse, "Bone Purse", "+20% gold from every source", 3, 120, true),
        new(Upgrade.GraveRobber, "Grave Robber", "start with a level 1 Wolf shadow in your legion", 2, 150, true),
        new(Upgrade.KeenReaper, "Keen Reaper", "+5% chance to reap", 3, 120, true),
        new(Upgrade.EarlyRiser, "Early Riser", "Arise unlocks at level 7 instead of 10", 1, 250, true),
        new(Upgrade.LongNight, "Long Night", "the first hero finds you 60 s later", 3, 100, true),
        new(Upgrade.LuckyChests, "Lucky Chests", "chests roll as if 1 level deeper", 3, 150, true),
        new(Upgrade.Tutor, "Dark Tutor", "start every run with +1 stat point", 3, 140, true),
        new(Upgrade.LegionBanner, "Legion Banner", "+1 shadow out at once", 2, 300, true),
        new(Upgrade.SecondWind, "Second Wind", "once per run, a killing blow leaves you at 30% HP instead", 1, 400, true),
    };

    public const int StashSize = 4;      // items you can buy for the next run
    public const int StockSize = 4;      // common items on offer at a time
    public const int CommonPrice = 25;
    public const int MysteryPrice = 80;
    public const int PotionPrice = 30;
    public const int PotionCap = 2;     // potions you can carry into a run

    public class Data
    {
        public int Gold;                                  // banked gold
        public int Runs, BestLevel;
        public Dictionary<string, int> Levels = new();    // upgrade -> level
        public List<string> Stash = new();                // catalogue ids bought for the next run
        public List<string> Potions = new();              // "health" / "mana" potions bought for the next run
        public List<string> Stock = new();                // common items on offer in the market
        public int LastBanked;                            // gold banked by the last run (for the death screen)
    }

    public static Data D { get; private set; } = new();
    public static string FilePath = "user://meta.json";
    static string Full => ProjectSettings.GlobalizePath(FilePath);

    public static UpgradeDef Def(Upgrade u) => Upgrades.First(d => d.Id == u);
    public static int Level(Upgrade u) => D.Levels.TryGetValue(u.ToString(), out var v) ? v : 0;
    public static bool Maxed(Upgrade u) => Level(u) >= Def(u).MaxLevel;
    public static int Cost(Upgrade u) => u == Upgrade.Clarity && Level(u) + 1 == Def(u).MaxLevel ? ClarityTopCost : Def(u).BaseCost * (Level(u) + 1);
    public const int ClarityTopCost = 600;   // Clarity's last rank, which makes your base regen x1.5
    /// <summary>What the next rank does, for the market (Clarity's last rank reads differently).</summary>
    public static string EffectText(Upgrade u) => u == Upgrade.Clarity && Level(u) + 1 == Def(u).MaxLevel ? "1.5x your base mana regeneration" : Def(u).Effect;

    public static void Load()
    {
        try
        {
            D = System.IO.File.Exists(Full) ? JsonSerializer.Deserialize<Data>(System.IO.File.ReadAllText(Full), Opts) ?? new Data() : new Data();
        }
        catch (Exception e)
        {
            GD.PrintErr($"Could not read meta progress: {e.Message}");
            D = new Data();
        }
        D.Stash.RemoveAll(id => ItemCatalog.Get(id) == null);
        D.Stock.RemoveAll(id => ItemCatalog.Get(id) == null);
        if (D.Stock.Count == 0) RestockMarket(new Random());
    }

    public static void Save()
    {
        try { System.IO.File.WriteAllText(Full, JsonSerializer.Serialize(D, Opts)); }
        catch (Exception e) { GD.PrintErr($"Could not write meta progress: {e.Message}"); }
    }

    /// <summary>A new career: banked gold, upgrades, stats and the run in progress are all wiped.</summary>
    public static void ResetCareer()
    {
        SaveGame.Delete();
        D = new Data();
        RestockMarket(new Random());
        Save();
    }

    /// <summary>For tests: a clean slate in a separate file.</summary>
    public static void Reset(string path)
    {
        FilePath = path;
        D = new Data();
        RestockMarket(new Random(1));
    }

    static readonly JsonSerializerOptions Opts = new() { IncludeFields = true, WriteIndented = true };

    public static bool Buy(Upgrade u)
    {
        if (Maxed(u) || D.Gold < Cost(u)) return false;
        D.Gold -= Cost(u);
        D.Levels[u.ToString()] = Level(u) + 1;
        Save();
        return true;
    }

    /// <summary>Buys one of the common items on offer for the next run.</summary>
    public static bool BuyStock(int index)
    {
        if (index < 0 || index >= D.Stock.Count || D.Stash.Count >= StashSize || D.Gold < CommonPrice) return false;
        D.Gold -= CommonPrice;
        D.Stash.Add(D.Stock[index]);
        D.Stock.RemoveAt(index);
        Save();
        return true;
    }

    /// <summary>A health or mana potion for the next run (30 gold, 2 at most).</summary>
    public static bool BuyPotion(string kind)
    {
        D.Potions ??= new();
        if (D.Potions.Count >= PotionCap || D.Gold < PotionPrice || (kind != "health" && kind != "mana")) return false;
        D.Gold -= PotionPrice;
        D.Potions.Add(kind);
        Save();
        return true;
    }

    /// <summary>A mystery item: any rarity, at the base odds (GOD included). Returns what it turned out to be.</summary>
    public static ItemDef BuyMystery(Random rng)
    {
        if (D.Stash.Count >= StashSize || D.Gold < MysteryPrice) return null;
        D.Gold -= MysteryPrice;
        var item = ItemGen.Roll(rng, 1);
        D.Stash.Add(item.DefId);
        Save();
        return ItemCatalog.Get(item.DefId);
    }

    public static void RestockMarket(Random rng)
    {
        var commons = ItemCatalog.All.Where(d => d.Rarity == Rarity.Common).OrderBy(_ => rng.Next()).Take(StockSize);
        D.Stock = commons.Select(d => d.Id).ToList();
    }

    /// <summary>The run is over (or abandoned): its gold goes into the bank and the market restocks.</summary>
    public static int BankRun(RunState run)
    {
        int gold = Math.Max(0, run.Gold);
        D.Gold += gold;
        D.LastBanked = gold;
        D.Runs++;
        D.BestLevel = Math.Max(D.BestLevel, run.Level);
        run.Gold = 0;
        RestockMarket(new Random());
        Save();
        return gold;
    }

    // effects, read by the run
    public static int StatBonus(Stat s) => s switch
    {
        Stat.Health => Level(Upgrade.Vitality),
        Stat.Mana => Level(Upgrade.DeepReserves),
        Stat.Defense => Level(Upgrade.Hardened),
        Stat.Speed => Level(Upgrade.Fleet),
        _ => 0,
    };
    public static float XpMult => 1 + 0.05f * Level(Upgrade.Scholar);
    public static float GoldMult => 1 + 0.20f * Level(Upgrade.BonePurse);
    public static float ManaRegenBonus => 0.1f * Mathf.Min(Level(Upgrade.Clarity), Def(Upgrade.Clarity).MaxLevel - 1);
    public static float ManaRegenMult => Maxed(Upgrade.Clarity) ? 1.5f : 1f;
    public static float ReapBonus => 0.05f * Level(Upgrade.KeenReaper);
    public static int ActiveBonus => Level(Upgrade.LegionBanner);
    public static float ChestLuck => Level(Upgrade.LuckyChests) / 3f;   // the same as one dungeon level per rank

    /// <summary>A fresh run (not a continued one): starting shadows, stat points, the hunt delay and the stash.</summary>
    public static void ApplyToNewRun(RunState run)
    {
        for (int i = 0; i < Level(Upgrade.GraveRobber); i++) run.AddShade(run.NewShade(EnemyKind.Wolf, 1));
        run.BasicPoints += Level(Upgrade.Tutor);
        run.HuntTimer += 60 * Level(Upgrade.LongNight);
        run.SecondWind = Level(Upgrade.SecondWind) > 0;
        foreach (var id in D.Stash)
        {
            var item = ItemGen.Create(ItemCatalog.Get(id));
            run.Bag.Add(item);
            if (!run.Equipped.ContainsKey(item.Slot)) run.Equip(item);
        }
        D.Stash.Clear();
        run.Potions.AddRange(D.Potions ?? new());
        D.Potions?.Clear();
        Save();
        run.Hp = run.MaxHp;
        run.Mana = run.MaxMana;
    }
}
