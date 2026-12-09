using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Necromancer;

/// <summary>
/// Every tunable number of the shadow army in one place. Defaults live here; a balance.json next to the game
/// (or in the user data folder) overrides any of them without recompiling. docs/BALANCE.md explains each formula.
/// </summary>
public class Balance
{
    public static Balance C { get; private set; } = new();

    // Reaping (taking a shade from a fresh body)
    public float ReapWindow = 30f;          // seconds a body can be reaped after death
    public int ReapAttempts = 3;            // tries per body
    public float ReapBaseChance = 0.70f;    // chance against a same-level, will-less body, right after death
    public float ReapPerLevel = 0.05f;      // + per level you are above the target (- per level below)
    public float ReapLateDrop = 0.35f;      // chance lost by the end of the window
    public float ReapLateCurve = 2f;        // how the loss ramps: (age / window) ^ curve
    public float ReapMin = 0.01f, ReapMax = 0.95f;
    public float ReapCooldown = 0.35f;      // seconds between tries

    /// <summary>Will (resistance): subtracted from the reap chance.</summary>
    public Dictionary<string, float> Will = new()
    {
        ["Villager"] = 0f, ["Slime"] = 0.05f, ["Bat"] = 0.05f, ["Wolf"] = 0.10f, ["Spider"] = 0.10f,
        ["Bandit"] = 0.15f, ["Archer"] = 0.15f, ["Skeleton"] = 0.15f, ["SkelArcher"] = 0.15f, ["Guard"] = 0.20f,
        ["Paladin"] = 0.35f, ["Ranger"] = 0.30f, ["Duelist"] = 0.30f, ["Boss"] = 0.40f, ["Champion"] = 0.60f,
        ["Scarab"] = 0.05f, ["Sporeling"] = 0.05f, ["FrostImp"] = 0.10f, ["FireImp"] = 0.10f, ["Ghost"] = 0.15f, ["Cultist"] = 0.15f,
        ["Myconid"] = 0.15f, ["Mummy"] = 0.20f, ["Automaton"] = 0.20f, ["Sentry"] = 0.20f, ["Yeti"] = 0.20f, ["MagmaGolem"] = 0.25f,
        ["Knight"] = 0.25f,
        ["Rival"] = 0.45f, ["BoneDragon"] = 0.50f, ["Treant"] = 0.45f, ["Kraken"] = 0.50f,
    };
    public List<string> Unreapable = new() { "Villager" };     // these bodies can't be reaped at all
    public List<string> Unique = new() { "Boss", "Paladin", "Ranger", "Duelist", "Champion", "Rival", "BoneDragon", "Treant", "Kraken" }; // become named shades

    // What a shade keeps of its source
    public float Conversion = 0.5f;         // share of the source's base stats
    public float UniqueMult = 1.25f;        // named shades are stronger...
    public float UniqueRegen = 0.01f;       // ...and regenerate this share of max HP per second (trait: Undying Will)
    public float HpPerLevel = 0.20f;        // level scaling: x (1 + HpPerLevel * (level - 1))
    public float DmgPerLevel = 0.12f;
    public float PlayerHpShare = 0.05f;     // + this share of the necromancer's max HP
    public float PlayerDmgShare = 0.10f;    // + this share of the necromancer's bolt damage
    public float LegionPower = 0f;          // + per Legion point, on the base part (0: stat points never add power)

    // Storage and summoning
    public int StorageBase = 12;
    public float StoragePerLevel = 1f;
    public int StoragePerLegion = 4;
    public int ActiveBase = 5;
    public float ActivePerLevel = 1f / 6f;  // one more active shade every 6 levels
    public int ActivePerLegion = 2;
    public Dictionary<string, float> SummonCost = new()
    {
        ["Villager"] = 6, ["Slime"] = 8, ["Bat"] = 8, ["Wolf"] = 12, ["Spider"] = 12, ["Bandit"] = 15, ["Archer"] = 15,
        ["Skeleton"] = 15, ["SkelArcher"] = 15, ["Guard"] = 18, ["Paladin"] = 35, ["Ranger"] = 35, ["Duelist"] = 35,
        ["Boss"] = 45, ["Champion"] = 70, ["Rival"] = 40, ["BoneDragon"] = 60, ["Treant"] = 60, ["Kraken"] = 60,
    };
    public float SummonCostPerRank = 0.15f; // x (1 + this * rank)
    public float SummonCostMin = 3f;
    public float AttunementCut = 0.08f;     // Attunement stat: summon cost -8% per point...
    public float AttunementMax = 0.40f;     // ...up to -40%
    public float UpkeepPerShade = 0f;       // flat extra mana per second for each active shade
    public float UpkeepPerCost = 0.025f;    // upkeep per second = this x the kind's base summon cost (slime 8 -> 0.2/s, hero 35 -> 0.875/s)...
    public float UpkeepPerRank = 0.15f;     // ...x (1 + this x rank)...
    public float UpkeepMin = 0.2f;          // ...and never less than this
    public float SovereignUpkeep = 0.5f;    // rank 6: upkeep x this

    // Village soldiers
    public float ShieldBlock = 0.75f;       // a raised tower shield turns this share of a frontal blow (piercing shots ignore it)

    // Arise (Q): every body in a ring around you rises for a few seconds
    public int AriseLevel = 10;             // unlocks at this level (the Early Riser upgrade: AriseLevelEarly)
    public int AriseLevelEarly = 7;
    public float AriseCost = 50f;           // mana per cast
    public float AriseCooldown = 60f;       // seconds between casts
    public float AriseLife = 5f;            // seconds the risen stand before they crumble
    public float AriseConversion = 0.30f;   // risen shadows keep this share of the living creature's stats (no share of yours)
    public float SummonConversion = 0.75f;  // allies a shade summons (the Bone Warden's skeletons...) keep this share
    public float AriseRange = 90f;          // radius of the ring: every body inside it rises

    // Shadow moves: summoning shades call allies of their own
    public float SummonLife = 20f;          // seconds a summoned ally lasts before it fades
    public int SummonCap = 4;               // living summons per summoner
    public float SummonCooldown = 10f;      // seconds between calls

    // Village plunder: only once every human in the village is dead
    public int BankGoldBase = 15;           // gold in a village bank...
    public int BankGoldPerLevel = 5;        // ...plus this per village level
    public float SalvageGold = 2f;          // salvaging an item: this x (rarity + 1)^2 gold (common 2 ... legendary 50)
    public int InnCostBase = 8;             // a night at the inn (conquered, or disguised and unseen)...
    public int InnCostPerLevel = 2;         // ...plus this per village level

    // Fortresses: level = surrounding level + 4
    public int FortressKnights = 4;         // knights in the yard (+1 per 5 fortress levels)
    public int FortressGuards = 3;          // guards at the halls; plus an archer in each of the 4 towers and 2 at the gate
    public int FortressGoldBase = 35;       // gold in the treasury...
    public int FortressGoldPerLevel = 9;    // ...plus this per fortress level

    // How common places are, per region (percent). Fortresses only 3+ regions out.
    public int FortressChance = 4, VillageChance = 14, CryptChance = 32;

    // The hunt
    public float HuntFirst = 360f;          // seconds before the first hero finds you
    public float HuntBetween = 320f;        // seconds after a hero dies before the next one comes

    // The rival necromancer: wanders up with a legion of his own; ally with him or kill him
    public float RivalFirst = 540f;         // seconds before the first rival finds you (on the overworld)
    public float RivalBetween = 420f;       // seconds between meetings
    public float RivalLeaveAfter = 75f;     // ignored, he wanders off after this long
    public int RivalBandBase = 4;           // shadows in his legion at the first meeting...
    public int RivalBandPerMeet = 1;        // ...+ this each time you have met him before...
    public int RivalBandMax = 9;            // ...up to this
    public int RivalSteal = 3;              // slay him and you take this many of his best shadows
    public float RivalAllyTime = 150f;      // ally with him: his legion fights for you this long...
    public float RivalAllyShare = 0.6f;     // ...keeping this share of the living creature's stats

    // Hero parties: every few hunts two or three heroes come together and fight as one
    public int PartyFrom = 2;               // the first party is the hunt after this many heroes are dead...
    public int PartyEvery = 3;              // ...then every this many hunts
    public int PartyThreeFrom = 5;          // from this many dead heroes on, a party is three strong
    public int PartyLevelDrop = 2;          // companions come this many levels below the leader...
    public float PartyHp = 0.8f;            // ...with this share of their HP
    public float AegisBlock = 0.7f;         // a paladin's Aegis turns this share of every blow...
    public float AegisTime = 4f;            // ...for this long
    public float ComboCooldown = 7f;        // seconds between one hero's combo moves

    // World bosses: the Treant, the Kraken and the Bone Dragon, out on the overworld
    public int WorldBossLevelBonus = 3;     // their level: the wilds' level where they live + this
    public float WorldBossSpawn = 55f;      // tiles: they appear when you come this close to their lair...
    public float WorldBossLeave = 85f;      // ...and vanish (keeping their wounds) when you are this far away
    public float WorldBossRoam = 22f;       // tiles they wander from their lair (the dragon twice as far)
    public float TreantRegrow = 0.01f;      // share of max HP the Treant regrows per second when not hurt for 5 s

    // Enemy tempo: everyone attacks faster
    public float EnemyWindup = 0.5f;        // x every monster's and soldier's attack wind-up...
    public float EnemyCooldown = 0.65f;      // ...and the time between attacks
    public float EnemyTell = 0.6f;          // x every monster's, soldier's and boss's special-move telegraph (rings, lanes, wind-ups)
    public float HeroTempo = 0.5f;          // heroes: x their move telegraphs and the pause between moves
    public float ChampionPower = 5f;        // Aurelion's HP and damage x this

    // Healing out of combat
    public float HealDelay = 3f;            // seconds without hitting or being hit before a shade starts to heal
    public float HealRate = 0.10f;          // share of max HP healed per second
    public float HealManaPerHp = 0.1f;      // your mana spent per HP healed (no mana, no healing)

    // The necromancer
    public float ManaRegenBase = 0.5f;      // mana per second (one mana every two seconds)
    public float ManaRegenPerPoint = 0.05f; // + per Mana point
    public float HpPerPoint = 3f;           // max HP per Health point (30 to start)
    public float ManaPerPoint = 10f;        // max mana per Mana point (50 to start)
    public float BoltBase = 2.5f;           // bone bolt damage at level 1...
    public float BoltPerLevel = 0.25f;      // ...+ this per level
    public float BoltPerPower = 0.5f;       // ...+ this per Power point

    // Your levels: essence to the next level = base + perLevel*L + quad*L^2 (quick early, steeper later)
    public float XpBase = 5f, XpPerLevel = 3f, XpQuad = 0.75f;
    public int XpLateLevel = 8;             // from this level on...
    public float XpLateSteep = 0.15f;       // ...each level needs this much more again per level past it (level 10 x1.3, 20 x2.8)

    // Loot in low dungeons: up to this dungeon level chests hold at most rare items, and rarely
    public int LowDungeonLevel = 5;
    public float LowRareChance = 0.06f, LowUncommonChance = 0.34f;

    // Starter dungeons: monsters and bosses in low-level dungeons are softened (HP and damage x the factor
    // for that dungeon level; index 0 is level 1). Bosses take an extra cut, packs are smaller, traps hit softer.
    public List<float> DungeonEase = new() { 0.65f, 0.8f, 0.9f };
    public float EasyBossHp = 0.75f;        // extra boss HP factor in a softened dungeon
    public int EasyPackLevel = 2;           // dungeons up to this level have packs of 1-2 instead of 2-4
    public float TrapBase = 4.5f, TrapPerLevel = 1.2f;

    // Shadow levels and ranks
    public float ShadeXpBase = 25f, ShadeXpPerLevel = 15f, ShadeXpQuad = 1.5f;   // xp to next = base + perLevel*L + quad*L^2
    public float KillShare = 0.5f;          // the killing shade gets this share of the foe's essence
    public float AssistShare = 0.2f;        // other active shades nearby get this share
    public float AssistRadius = 200f;
    public List<string> RankNames = new() { "Thrall", "Revenant", "Wight", "Dread Wight", "Captain of Ash", "Deathlord", "Grave Sovereign" };
    public List<int> RankLevels = new() { 1, 5, 10, 16, 23, 31, 40 };
    public List<float> RankMult = new() { 1.0f, 1.3f, 1.7f, 2.2f, 2.9f, 3.8f, 5.0f };
    public float RevenantSpeed = 0.15f;     // rank 1: move faster
    public float WightLifesteal = 0.10f;    // rank 2: heal a share of damage dealt
    public float DreadHaste = 0.25f;        // rank 3: attack faster
    public float CaptainAura = 0.10f;       // rank 4: shades within CaptainRadius deal more damage
    public float CaptainRadius = 60f;
    public float DeathlordCleave = 0.5f;    // rank 5: melee hits splash, ranged shots pierce
    public float DeathlordCleaveRadius = 20f;
    public float SovereignNova = 3f;        // rank 6: erupts for this x damage when struck down; upkeep halved

    // Potions, bought in the Bone Market
    public float PotionHeal = 0.5f, PotionMana = 0.5f;   // share of max HP / max mana a potion restores

    // The Veil of Night (domain)
    public int VeilUnlockLevel = 20;        // the Veil can't be used before this level
    public bool VeilToggle = false;         // true: on/off with a mana drain; false: timed cast with a cooldown
    public float VeilCost = 100f, VeilDuration = 5f, VeilCooldown = 30f, VeilDrain = 12f;  // cost on activation; drain per second (toggle)
    public float VeilRadius = 110f;         // the dark ring drawn round you (and the reach when VeilEverywhere is off)
    public bool VeilEverywhere = true;      // the Veil empowers every shade, wherever it is
    public float VeilDamage = 0.20f, VeilSpeed = 0f, VeilGuard = 0.20f;  // +damage, +speed, -damage taken (armor)

    // helpers
    public float WillOf(EnemyKind k) => Will.TryGetValue(k.ToString(), out var v) ? v : 0.1f;
    public bool IsUnique(EnemyKind k) => Unique.Contains(k.ToString());
    public bool IsReapable(EnemyKind k) => !Unreapable.Contains(k.ToString());
    public float BaseCost(EnemyKind k) => SummonCost.TryGetValue(k.ToString(), out var v) ? v : 15f;
    public string RankName(int r) => RankNames[Math.Clamp(r, 0, RankNames.Count - 1)];

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };

    /// <summary>Loads balance.json overrides if one exists (next to the executable, then the user folder).</summary>
    public static void Load()
    {
        foreach (var path in Candidates())
        {
            try
            {
                if (!File.Exists(path)) continue;
                C = JsonSerializer.Deserialize<Balance>(File.ReadAllText(path), Json) ?? new Balance();
                GD.Print($"Balance loaded from {path}");
                return;
            }
            catch (Exception e) { GD.PrintErr($"balance.json ignored ({path}): {e.Message}"); }
        }
        C = new Balance();
    }

    public static string ToJson(Balance b) => JsonSerializer.Serialize(b, Json);

    static IEnumerable<string> Candidates()
    {
        if (!OS.HasFeature("editor")) yield return Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "balance.json");
        yield return ProjectSettings.GlobalizePath("user://balance.json");
    }
}
