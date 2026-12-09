using System;
using Godot;

namespace Necromancer;

public enum ShadeState { Stored, Active }

/// <summary>
/// One reaped soul in the necromancer's roster. It is never lost when struck down (it mends in storage for a
/// while); only releasing it destroys it. It keeps its own level, XP and rank.
/// </summary>
public class Shade
{
    public int Id;
    public EnemyKind Kind;
    public string Name;          // named (unique) shades only
    public bool Unique;
    public int Level = 1;
    public int Xp;
    public int Rank;
    public ShadeState State;
    public bool Risen;           // raised with Arise: one life, no upkeep, never stored, gains no XP
    public bool Summoned;        // a risen ally called up by another shade's summon (keeps SummonConversion, not AriseConversion)
    public bool Lent;            // a rival necromancer's shadow fighting for you while you are allied (RivalAllyShare)

    static Balance B => Balance.C;

    public string Title => Name ?? Hud.KindName(Kind);
    public string RankName => B.RankName(Rank);
    public bool Ready => State == ShadeState.Stored;
    public int XpToNext => (int)(B.ShadeXpBase + B.ShadeXpPerLevel * Level + B.ShadeXpQuad * Level * Level);

    /// <summary>Highest rank this level qualifies for.</summary>
    public int RankForLevel => RankFor(Level);

    public static int RankFor(int level)
    {
        int r = 0;
        for (int i = 0; i < B.RankLevels.Count; i++) if (level >= B.RankLevels[i]) r = i;
        return r;
    }

    /// <summary>Mana per second to keep this shade out: scales with how strong its source was, and with rank.</summary>
    public float Upkeep(RunState run) => Risen ? 0 :
        (Math.Max(B.UpkeepMin, B.UpkeepPerCost * B.BaseCost(Kind)) * (1 + B.UpkeepPerRank * Rank) + B.UpkeepPerShade)
        * (Rank >= 6 ? B.SovereignUpkeep : 1f) * (1 - Math.Min(100, run.PowerTotal(ItemPower.UpkeepCut)) / 100f);

    /// <summary>Mana to call it up: base cost for its kind, more for higher ranks, less with Cheap Raise items.</summary>
    public float SummonCost(RunState run) =>
        Math.Max(B.SummonCostMin, B.BaseCost(Kind) * (1 + B.SummonCostPerRank * Rank) * run.SummonCostMult - run.PowerTotal(ItemPower.CheapRaise));

    float RisenShare => Lent ? B.RivalAllyShare : Summoned ? B.SummonConversion : B.AriseConversion;

    // final stats:  (base x conversion x rank x level scaling x unique x Legion x items) + a share of the necromancer's stats
    public float MaxHp(RunState run)
    {
        var def = Enemy.DefOf(Kind);
        if (Risen) return def.Hp * RisenShare * (1 + B.HpPerLevel * (Level - 1)) * run.MinionHpMult;
        float basePart = def.Hp * B.Conversion * B.RankMult[Rank] * (1 + B.HpPerLevel * (Level - 1)) * (Unique ? B.UniqueMult : 1)
                         * (1 + B.LegionPower * run.StatTotal(Stat.Legion)) * run.MinionHpMult;
        return basePart + B.PlayerHpShare * run.MaxHp;
    }

    public float Damage(RunState run)
    {
        var def = Enemy.DefOf(Kind);
        if (Risen) return def.Damage * RisenShare * (1 + B.DmgPerLevel * (Level - 1)) * run.MinionDamageMult;
        float basePart = def.Damage * B.Conversion * B.RankMult[Rank] * (1 + B.DmgPerLevel * (Level - 1)) * (Unique ? B.UniqueMult : 1)
                         * (1 + B.LegionPower * run.StatTotal(Stat.Legion)) * run.MinionDamageMult;
        return basePart + B.PlayerDmgShare * run.BoltDamage;
    }

    /// <summary>Adds XP; levels up (never past the necromancer's level) and promotes. Returns a message if it rose in rank.</summary>
    public string GainXp(int amount, int playerLevel)
    {
        Xp += amount;
        while (Xp >= XpToNext && Level < playerLevel)
        {
            Xp -= XpToNext;
            Level++;
        }
        if (Level >= playerLevel) Xp = Math.Min(Xp, XpToNext - 1);
        int r = RankForLevel;
        if (r > Rank)
        {
            Rank = r;
            return $"{Title} rises to {RankName}!";
        }
        return null;
    }

    /// <summary>A name for a unique shade, made from what it was.</summary>
    public static string NameFor(Enemy e)
    {
        if (e.Kind == EnemyKind.Champion) return "Aurelion the Fallen";
        if (e.HeroName != null)
        {
            var parts = e.HeroName.Replace("Ser ", "").Split(' ');
            return $"{parts[0]} the Hollow";
        }
        return $"{e.DisplayName}, Bound";
    }
}
