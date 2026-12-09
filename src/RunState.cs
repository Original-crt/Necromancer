using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

public record HunterInfo(EnemyKind Kind, string Name, int Level);

/// <summary>A place in a legion formation: which soul stands there, and where (in cells around the necromancer; -Y is the front).</summary>
public record FormationSlot(EnemyKind Kind, Vector2I Cell);

/// <summary>Everything about the current run. Recreated on death.</summary>
public partial class RunState
{
    public readonly int Seed;
    public readonly Random Rng;
    public int Level = 1;
    public int Xp;
    public int Gold;
    public float Hp;
    public float Mana;
    public int Kills;
    public int CryptsCleared;
    public int ShrinePurchases;
    public double TimeAlive;

    // Stat points: two basic points per level, one special point every 5 levels.
    public readonly Dictionary<Stat, int> Alloc = new();
    public int BasicPoints, SpecialPoints;

    // Equipment: one item per slot, plus a small bag for finds.
    public const int BagSize = 8;
    public readonly Dictionary<ItemSlot, Item> Equipped = new();
    public readonly List<Item> Bag = new();
    public bool GotLivingMask;

    // The shadow army: every reaped soul is a shade in the roster. Shades are never lost in battle (they mend);
    // only releasing one destroys it.
    public readonly List<Shade> Shades = new();
    public int NextShadeId = 1;
    public float VeilLeft, VeilCooldown; // the Veil of Night: time left active, and until it can be cast again
    public bool VeilOn => VeilLeft > 0;

    // Legion formations: three presets of slots around the necromancer.
    public const int PresetCount = 3;
    public readonly List<FormationSlot>[] Presets = { new(), new(), new() };
    public int ActivePreset;
    public List<FormationSlot> Formation => Presets[ActivePreset];

    static Balance B => Balance.C;

    public int StorageCap => B.StorageBase + (int)(B.StoragePerLevel * Level) + B.StoragePerLegion * StatTotal(Stat.Legion) + PowerTotal(ItemPower.StorageSlots);
    public int ActiveCap => B.ActiveBase + (int)(B.ActivePerLevel * Level) + B.ActivePerLegion * StatTotal(Stat.Legion) + PowerTotal(ItemPower.MinionSlots) + Meta.ActiveBonus;
    public int MaxMinions => ActiveCap;
    public bool StorageFull => Shades.Count >= StorageCap;
    public readonly List<Vector2I> AmbushSpots = new();   // where ambushes already happened (never twice in one place)
    public readonly List<string> Potions = new();   // "health" or "mana", bought in the Bone Market for the next run
    public int PotionIndex;                         // the one G drinks; T cycles
    public string SelectedPotion => Potions.Count == 0 ? null : Potions.Contains(PotionKinds[PotionIndex % 2]) ? PotionKinds[PotionIndex % 2] : Potions[0];
    public static readonly string[] PotionKinds = { "health", "mana" };
    public int PotionCount(string kind) => Potions.Count(p => p == kind);

    /// <summary>T: switch to the other kind of potion, if you carry it.</summary>
    public void CyclePotion()
    {
        if (Potions.Count == 0) return;
        PotionIndex = (PotionIndex + 1) % 2;
        if (!Potions.Contains(PotionKinds[PotionIndex])) PotionIndex = (PotionIndex + 1) % 2;
    }

    /// <summary>G: drinks the selected potion. Health restores PotionHeal of your max HP, mana PotionMana of your max mana.</summary>
    public bool DrinkPotion()
    {
        var kind = SelectedPotion;
        if (kind == null) return false;
        if (kind == "health") { if (Hp >= MaxHp) return false; Hp = Math.Min(MaxHp, Hp + MaxHp * B.PotionHeal); }
        else { if (Mana >= MaxMana) return false; Mana = Math.Min(MaxMana, Mana + MaxMana * B.PotionMana); }
        Potions.Remove(kind);
        if (!Potions.Contains(kind) && Potions.Count > 0) CyclePotion();
        return true;
    }
    public bool SecondWind;   // Bone Market upgrade: survive one killing blow this run
    public int AriseLevel => Meta.Level(Upgrade.EarlyRiser) > 0 ? B.AriseLevelEarly : B.AriseLevel;
    public float AriseCooldown;          // seconds until Arise can be cast again
    public bool VeilUnlocked => Level >= B.VeilUnlockLevel || PowerTotal(ItemPower.EternalVeil) > 0;
    public float VeilDrain => PowerTotal(ItemPower.EternalVeil) > 0 ? 0 : B.VeilDrain;
    public float VeilCost => PowerTotal(ItemPower.EternalVeil) > 0 ? 0 : B.VeilCost;

    /// <summary>Shades of a kind that are in storage and ready to rise.</summary>
    public int SoulCount(EnemyKind k) => Shades.Count(s => s.Kind == k && s.Ready);
    public int TotalSouls => Shades.Count;
    /// <summary>Kinds you hold shades of (for the HUD strip and number keys).</summary>
    public IEnumerable<EnemyKind> SoulKinds => Shades.Select(s => s.Kind).Distinct().OrderBy(k => (int)k);
    /// <summary>The best ready shade of a kind: highest rank, then level.</summary>
    public Shade BestReady(EnemyKind k) => Shades.Where(s => s.Kind == k && s.Ready).OrderByDescending(s => s.Rank).ThenByDescending(s => s.Level).FirstOrDefault();

    public Shade NewShade(EnemyKind k, int level, string name = null)
    {
        var s = new Shade { Id = NextShadeId++, Kind = k, Level = Math.Clamp(level, 1, Level), Name = name, Unique = name != null };
        s.Rank = s.RankForLevel;
        return s;
    }

    public void AddShade(Shade s) => Shades.Add(s);

    /// <summary>Test helper: adds a fresh shade of a kind.</summary>
    public Shade AddSoul(EnemyKind k, int level) { var s = NewShade(k, level); AddShade(s); return s; }

    public float SummonCost(EnemyKind k) => BestReady(k)?.SummonCost(this) ?? Math.Max(B.SummonCostMin, B.BaseCost(k) * SummonCostMult - PowerTotal(ItemPower.CheapRaise));
    /// <summary>Attunement points make summoning cheaper.</summary>
    public float SummonCostMult => 1 - Math.Min(B.AttunementMax, B.AttunementCut * StatTotal(Stat.Vigor));

    // The hunt: heroes come for you one after another, each stronger than the last.
    public float HuntTimer = Balance.C.HuntFirst;
    public int HuntsDone;
    public HunterInfo NextHunter;

    static readonly string[] HunterNames = { "Brannoc", "Elys", "Garrick", "Maren", "Tobias", "Ysolde", "Corwin", "Hale", "Isolde", "Roderic", "Wenna", "Aldric" };

    /// <summary>Who is coming next. Their level rises with every hero you kill, not with yours: get stronger in time.</summary>
    public HunterInfo EnsureNextHunter()
    {
        if (NextHunter != null) return NextHunter;
        var kind = new[] { EnemyKind.Paladin, EnemyKind.Ranger, EnemyKind.Duelist }[Rng.Next(3)];
        string name = HunterNames[Rng.Next(HunterNames.Length)];
        name = kind switch
        {
            EnemyKind.Paladin => $"Ser {name} the Paladin",
            EnemyKind.Ranger => $"{name} the Ranger",
            _ => $"{name} the Duelist",
        };
        NextHunter = new HunterInfo(kind, name, 3 + 4 * HuntsDone);
        return NextHunter;
    }

    public RunState(int seed)
    {
        Seed = seed;
        Rng = new Random(seed);
        Hp = MaxHp;
        Mana = MaxMana;
    }

    public int XpToNext => (int)((Balance.C.XpBase + Balance.C.XpPerLevel * Level + Balance.C.XpQuad * Level * Level)
                                 * (1 + Balance.C.XpLateSteep * Mathf.Max(0, Level - Balance.C.XpLateLevel)));

    /// <summary>Adds souls; returns how many levels were gained.</summary>
    public int GainXp(int amount)
    {
        Xp += (int)Math.Ceiling(amount * (1 + PowerTotal(ItemPower.SoulHunger) / 100f) * Meta.XpMult);
        int levels = 0;
        while (Xp >= XpToNext)
        {
            Xp -= XpToNext;
            Level++;
            levels++;
            BasicPoints += 2;
            if (Level % 5 == 0) SpecialPoints++;
        }
        return levels;
    }

    // stats and items
    public static bool IsSpecial(Stat s) => s >= Stat.Legion;

    public static string StatName(Stat s) => s switch
    {
        Stat.Legion => "Legion",
        Stat.Vigor => "Attunement",
        Stat.Echo => "Echo",
        Stat.Siphon => "Siphon",
        _ => s.ToString(),
    };

    public static string StatHelp(Stat s) => s switch
    {
        Stat.Health => $"+{B.HpPerPoint:0} max HP",
        Stat.Mana => $"+{B.ManaPerPoint:0} max mana, +{B.ManaRegenPerPoint:0.##} regen",
        Stat.Speed => "+4% move speed (max 10 points)",
        Stat.Defense => "-7% damage taken (diminishing)",
        Stat.Power => $"+{B.BoltPerPower:0.#} bolt damage",
        Stat.Legion => "+2 shadows out, +4 stored",
        Stat.Vigor => "-8% summon cost (max -40%)",
        Stat.Echo => "+1 bolt per cast",
        Stat.Siphon => "+2 mana per kill",
        _ => "",
    };

    /// <summary>Points in a stat from allocation plus equipped items.</summary>
    public int StatTotal(Stat s) => (Alloc.TryGetValue(s, out var a) ? a : 0) + Equipped.Values.Sum(i => i.StatOf(s)) + Meta.StatBonus(s);

    public int PowerTotal(ItemPower p) => Equipped.Values.Sum(i => i.PowerOf(p));
    public bool Disguised => Equipped.Values.Any(i => i.Has(ItemPower.Disguise));

    public bool Spend(Stat s)
    {
        if (IsSpecial(s) ? SpecialPoints <= 0 : BasicPoints <= 0) return false;
        if (IsSpecial(s)) SpecialPoints--; else BasicPoints--;
        float hpFrac = Hp / MaxHp;
        Alloc[s] = (Alloc.TryGetValue(s, out var a) ? a : 0) + 1;
        if (s == Stat.Health) Hp = hpFrac * MaxHp + 5;
        Hp = Math.Min(Hp, MaxHp);
        return true;
    }

    /// <summary>Puts an item in the bag. False if the bag is full.</summary>
    public bool Take(Item item)
    {
        if (Bag.Count >= BagSize) return false;
        Bag.Add(item);
        return true;
    }

    /// <summary>Equips a bag item, swapping whatever was in that slot back into the bag.</summary>
    public void Equip(Item item)
    {
        if (!Bag.Remove(item)) return;
        if (Equipped.TryGetValue(item.Slot, out var old)) Bag.Add(old);
        Equipped[item.Slot] = item;
        ClampPools();
    }

    public bool Unequip(ItemSlot slot)
    {
        if (!Equipped.TryGetValue(slot, out var item) || Bag.Count >= BagSize) return false;
        Equipped.Remove(slot);
        Bag.Add(item);
        ClampPools();
        return true;
    }

    void ClampPools()
    {
        Hp = Math.Min(Hp, MaxHp);
        Mana = Math.Min(Mana, MaxMana);
    }

    // derived stats
    // The bone bolt is a sidearm; the army does the killing.
    public float MaxHp => 30 + B.HpPerPoint * StatTotal(Stat.Health);
    public float MaxMana => 50 + B.ManaPerPoint * StatTotal(Stat.Mana);
    // Mana is the summoner's real budget: it comes back slowly, so pick what to summon.
    public float ManaRegen => B.ManaRegenBase * Meta.ManaRegenMult + B.ManaRegenPerPoint * StatTotal(Stat.Mana) + Meta.ManaRegenBonus + PowerTotal(ItemPower.ManaFlow);   // Clarity's top rank: x1.5 on the base only
    public float MoveSpeed => 90 * (1 + 0.04f * Math.Min(10, StatTotal(Stat.Speed)));
    /// <summary>Multiplier on damage taken.</summary>
    public float DamageTaken => 100f / (100f + 7.5f * StatTotal(Stat.Defense));
    public float BoltDamage => B.BoltBase + B.BoltPerLevel * (Level - 1) + B.BoltPerPower * StatTotal(Stat.Power);
    public float BoltCooldown => 0.55f * (1 - Math.Min(60, PowerTotal(ItemPower.CastSpeed)) / 100f);
    public int BoltCount => 1 + StatTotal(Stat.Echo) + PowerTotal(ItemPower.ExtraBolt);
    public int BoltPierce => PowerTotal(ItemPower.Pierce);
    public int BoltBurst => PowerTotal(ItemPower.Burst);
    /// <summary>Item multipliers on a shade's base stats (see Shade.MaxHp / Shade.Damage). Stat points never add shade power.</summary>
    public float MinionHpMult => 1 + PowerTotal(ItemPower.MinionHp) / 100f;
    public float MinionDamageMult => 1 + PowerTotal(ItemPower.MinionDamage) / 100f;
    public float KillMana => PowerTotal(ItemPower.Siphon) + 2 * StatTotal(Stat.Siphon);
    public float DashCooldown => 0.9f * (1 - Math.Min(70, PowerTotal(ItemPower.SwiftDash)) / 100f);
    public float MinionSpeedMult => 1 + PowerTotal(ItemPower.Frenzy) / 100f;
    public float PoisonDps => PowerTotal(ItemPower.Poison);
    public float NovaDamage => PowerTotal(ItemPower.DeathNova);
    public float ContagionChance => Math.Min(90, PowerTotal(ItemPower.Contagion)) / 100f;
    public bool HasSacrifice => PowerTotal(ItemPower.Sacrifice) > 0;

    public string BuildSummary()
    {
        if (Equipped.Count == 0) return "(nothing equipped)";
        return string.Join(", ", Equipped.Values.Select(i => i.Name));
    }
}
