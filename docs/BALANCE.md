# Shadow army balance sheet (v0.19)

Every number below lives in `src/Balance.cs`. You can change any of them without recompiling:

1. Copy `balance.example.json` (shipped next to the game, also in `docs/`) to `balance.json` in the same folder as `Necromancer.exe`.
2. Edit the values you want and delete the rest (anything missing keeps its default).
3. Restart the game. The log prints `Balance loaded from ...` when the file is picked up. A broken file is ignored and the defaults are used.

When running from the Godot editor, the file goes in the user data folder instead (`user://balance.json`).

Names used below: `L` is the shadow's level, `R` its rank (0 to 6), `P` your (the necromancer's) level, `Legion` your Legion stat points.

---

## 1. Reaping (extraction)

Every kill leaves a body. Right-click it to try to reap its shadow. A faint violet wisp over the body means it can still be reaped.

| Setting | Default | Meaning |
|---|---|---|
| `ReapWindow` | 30 s | how long after death a body can be reaped |
| `ReapAttempts` | 3 | tries per body; each failure uses one |
| `ReapBaseChance` | 0.70 | chance against a same-level foe with no will, right after death |
| `ReapPerLevel` | 0.05 | per level you are above the foe (negative when below) |
| `ReapLateDrop` | 0.35 | chance lost by the end of the window |
| `ReapLateCurve` | 2 | how the loss ramps over the window |
| `ReapMin` / `ReapMax` | 0.01 / 0.95 | clamp |
| `ReapCooldown` | 0.35 s | pause between tries |
| `Will` | per kind, see below | resistance, subtracted from the chance |
| `Unreapable` | `["Villager"]` | kinds that can never be reaped |
| `Unique` | Boss, Paladin, Ranger, Duelist, Champion | kinds that become named shadows |

**Formula**

```
t      = clamp(age / ReapWindow, 0, 1)
chance = ReapBaseChance + ReapPerLevel * (P - foeLevel) - Will[kind] - ReapLateDrop * t ^ ReapLateCurve
chance = clamp(chance, ReapMin, ReapMax)
```

A body can be reaped while `age < ReapWindow` and it has tries left. The wolf you start next to always succeeds; it glows with a pulsing ring and a "right-click" hint, and a continued save with no shadows gets one too.

**Default will**

| Villager | Slime, Bat | Wolf, Spider | Bandit, Archer, Skeleton, Skeleton Archer | Guard | Ranger, Duelist | Paladin | Dungeon boss | Aurelion |
|---|---|---|---|---|---|---|---|---|
| 0 | 0.05 | 0.10 | 0.15 | 0.20 | 0.30 | 0.35 | 0.40 | 0.60 |

**Examples**

- Same-level bandit, fresh body: 0.70 - 0.15 = **55%**. Halfway through the window: 0.55 - 0.35 x 0.25 = **46%**. At the very end: **20%**.
- Level 1 you against a level 5 hero (will 0.30): 0.70 - 0.20 - 0.30 = **20%** fresh.
- You 10 levels above a wolf: 0.70 + 0.50 - 0.10 = 1.10, clamped to **95%**.

**Unique foes.** Dungeon bosses, the three hero hunters and Aurelion become named shadows, for example "Brannoc the Hollow", "Aurelion the Fallen" or "Cave Warden, Bound". They get `UniqueMult` stats and the trait **Undying Will**: they regenerate `UniqueRegen` of their max HP per second.

| Setting | Default |
|---|---|
| `UniqueMult` | 1.25 |
| `UniqueRegen` | 0.01 (1% max HP per second) |

**Contagion items.** A shadow's kill may rise on the spot for free. This never applies to unique kinds, and only when there is a free active slot and free storage.

---

## 2. Storage and summoning

| Setting | Default |
|---|---|
| `StorageBase` | 12 |
| `StoragePerLevel` | 1 |
| `StoragePerLegion` | 4 |
| `ActiveBase` | 5 |
| `ActivePerLevel` | 1/6 (one more every 6 levels) |
| `ActivePerLegion` | 2 |
| `SummonCostPerRank` | 0.15 |
| `SummonCostMin` | 3 |
| `AttunementCut` | 0.08 (per Attunement point) |
| `AttunementMax` | 0.40 |
| `UpkeepPerCost` | 0.025 |
| `UpkeepPerRank` | 0.15 |
| `UpkeepMin` | 0.2 mana/s |
| `UpkeepPerShade` | 0 (flat extra per shadow) |
| `SovereignUpkeep` | 0.5 (Grave Sovereigns pay half) |

```
storage cap = StorageBase + floor(StoragePerLevel * P) + StoragePerLegion * Legion
active cap  = ActiveBase  + floor(ActivePerLevel * P)  + ActivePerLegion * Legion + (item minion slots)
summon cost = max(SummonCostMin, SummonCost[kind] * (1 + SummonCostPerRank * R) * (1 - min(AttunementMax, AttunementCut * Attunement)) - (item Cheap Raise))
upkeep      = (max(UpkeepMin, UpkeepPerCost * SummonCost[kind]) * (1 + UpkeepPerRank * R) + UpkeepPerShade)
              * (0.5 for Grave Sovereigns) * (1 - item Upkeep Cut / 100)      mana per second, per shadow out
```

There is **no summon cooldown**: mana is the only limit. Every shadow out costs upkeep every second, and when your mana hits 0 the last shadow summoned slips back into storage. The HUD shows your net mana per second next to the mana bar (red when negative).

**Upkeep at rank 0:** villager, slime, bat 0.2/s; wolf, spider 0.3/s; bandit, archer, skeleton 0.375/s; guard 0.45/s; heroes 0.875/s; dungeon boss 1.125/s; Aurelion 1.75/s. Each rank adds 15%.

Your base regen is 0.5 mana/s, so one wolf out is affordable, but two wolves already drain 0.1/s more than you regain.

At level 1 with no Legion, that is 13 stored and 5 out. At level 12 with 2 Legion points, it is 32 stored and 11 out.

**Base summon cost** (`SummonCost`)

| Villager | Slime, Bat | Wolf, Spider | Bandit, Archer, Skeleton, Skeleton Archer | Guard | Heroes | Dungeon boss | Aurelion |
|---|---|---|---|---|---|---|---|
| 6 | 8 | 12 | 15 | 18 | 35 | 45 | 70 |

**Controls**

| Key | Action |
|---|---|
| F | the only way to summon: fills the active formation, or with no formation set raises your best ready shadows up to the active cap (there is no one-by-one summoning) |
| Q | **Arise** (from level 10): every body in a ring round you rises for 5 seconds, see section 3b |
| G / T | drink the selected potion / switch between health and mana potions (v0.26, see 7k) |
| X | **recall**: every shadow out returns to storage, unharmed and ready (risen shadows stay out) |
| C | Ritual of Sacrifice (item): your shadows detonate and return to storage, as if struck down |
| L | roster, sorted by name, then highest level first. Click a shadow that is out to dismiss it. Right-click a shadow twice to release it; the roster stays open so you can release several in a row. Drag a shadow onto the grid to give its kind a place |

**Storage full.** When storage is full and you reap a new shadow, the roster opens in release mode. Release one shadow (right-click it twice) to keep the new one, or press Esc to let the new one go.

---

## 3. Near-immortality and healing

A shadow at 0 HP is not lost. It returns to storage, ready to be summoned again at once (for mana). The only way to lose a shadow is to release it.

| Setting | Default |
|---|---|
| `HealDelay` | 3 s |
| `HealRate` | 0.10 (10% of max HP per second) |
| `HealManaPerHp` | 0.1 mana per HP |

**Healing out of combat.** A shadow that has not hit, been hit or had a foe in sight for `HealDelay` seconds heals `HealRate` of its max HP per second, and every HP costs you `HealManaPerHp` mana. No mana, no healing. Healing a wolf from half HP costs under 1 mana; healing a 160 HP hero shadow from empty costs 16.

---

## 3b. Arise (key Q)

A burst of quick muscle in a fight (reworked in v0.25). For a fixed mana cost, every body within `AriseRange` of you rises at once and fights for `AriseLife` seconds, then falls again. Their souls are spent: they never join the roster, take no place in your legion and cost no upkeep. Then Arise rests for `AriseCooldown`.

| Setting | Default |
|---|---|
| `AriseLevel` | 10 (locked before that) |
| `AriseLevelEarly` | 7, with the Early Riser upgrade |
| `AriseCost` | 50 mana (v0.25, was 10) |
| `AriseCooldown` | 60 s |
| `AriseLife` | 5 s |
| `AriseConversion` | 0.30 (v0.25, was 0.45) |
| `AriseRange` | 90 px, the radius of the ring |

```
risen max HP  = sourceBase HP     * AriseConversion * (1 + HpPerLevel  * (bodyLevel - 1)) * (item minion HP)
risen damage  = sourceBase damage * AriseConversion * (1 + DmgPerLevel * (bodyLevel - 1)) * (item minion damage)
upkeep        = 0
```

So the risen fight at 30% of the living creature's power, at that body's level (no share of yours, no rank, no unique bonus), and glow green. The HUD shows Arise's cooldown on its slot and counts the risen as "+N" allies next to your legion. Raising bodies in sight of a village raises the alarm.

## 4. Levels and ranks

Each shadow has its own level and XP. It can never be above your level: XP beyond that waits.

| Setting | Default |
|---|---|
| `ShadeXpBase` | 25 |
| `ShadeXpPerLevel` | 15 |
| `ShadeXpQuad` | 1.5 |
| `KillShare` | 0.5 |
| `AssistShare` | 0.2 |
| `AssistRadius` | 200 px |

```
xp to next level = floor(ShadeXpBase + ShadeXpPerLevel * L + ShadeXpQuad * L^2)
on a kill:  the shadow that landed the killing blow gets  KillShare   * foe essence
            every other shadow out within AssistRadius    AssistShare * foe essence
```

"Foe essence" is the same amount you collect from that kill. XP to the next level is 41 at level 1, 325 at level 10 and 925 at level 20. Together with the halved kill and assist shares, shadows level about 5 times slower than in v0.9.

**Ranks** (`RankNames`, `RankLevels`, `RankMult`)

| Rank | Reached at level | Stat multiplier | Ability gained (kept at higher ranks) |
|---|---|---|---|
| 0 Thrall | 1 | x1.0 | none |
| 1 Revenant | 5 | x1.3 | moves and attacks `RevenantSpeed` = 15% faster |
| 2 Wight | 10 | x1.7 | heals `WightLifesteal` = 10% of damage dealt |
| 3 Dread Wight | 16 | x2.2 | attacks `DreadHaste` = 25% faster |
| 4 Captain of Ash | 23 | x2.9 | other shadows within `CaptainRadius` = 60 px deal `CaptainAura` = 10% more damage |
| 5 Deathlord | 31 | x3.8 | melee hits splash `DeathlordCleave` = 50% to foes within `DeathlordCleaveRadius` = 20 px; shots pierce 2 (the warden's ring pierces 1) |
| 6 Grave Sovereign | 40 | x5.0 | erupts for `SovereignNova` = 3x its damage when struck down; half upkeep |

Promotion is automatic when the level threshold is reached.

---

## 5. Final stats

| Setting | Default |
|---|---|
| `Conversion` | 0.5 |
| `HpPerLevel` | 0.20 |
| `DmgPerLevel` | 0.12 |
| `LegionPower` | 0 (stat points never add shadow power) |
| `PlayerHpShare` | 0.05 |
| `PlayerDmgShare` | 0.10 |

```
base part   = sourceBase * Conversion * RankMult[R] * (1 + perLevel * (L - 1)) * (UniqueMult if named)
              * (1 + LegionPower * Legion) * items      (items: minion HP / minion damage powers only)
max HP      = base part (HP, HpPerLevel, items = minion HP items)    + PlayerHpShare  * your max HP
damage      = base part (damage, DmgPerLevel, items = minion damage items) + PlayerDmgShare * your bolt damage
```

`sourceBase` is the creature's own base HP and damage: for example wolf 24 HP / 7 damage, spearman 66 / 13, paladin 320 / 16, dungeon boss 650 / 12.

The shadow keeps its source's kind, speed, reach, attack style (melee, archer, the warden's shot ring) and movement (bats still flutter).

**Situational multipliers** on top of that: the Veil of Night (section 6) and a Captain's aura.

**Worked examples** (you have no Health points, so your max HP is 30)

- Wolf, level 1 Thrall, you at level 1 (bolt 2.5): HP = 24 x 0.5 + 0.05 x 30 = **13.5** (the living wolf has 24); damage = 7 x 0.5 + 0.10 x 2.5 = **3.75** (living: 7).
- Same wolf at level 10 (Wight), you at level 10 (bolt 4.75): HP = 24 x 0.5 x 1.7 x 2.8 + 1.5 = **58.6**; damage = 7 x 0.5 x 1.7 x 2.08 + 0.48 = **12.9**.

---

## 6. The Veil of Night, key V

A timed cast since v0.25: for 100 mana, every shade you have out, wherever it is, fights harder for 5 seconds.

| Setting | Default |
|---|---|
| `VeilUnlockLevel` | 20 (locked before that) |
| `VeilToggle` | false: a timed cast (true brings back the old on/off toggle with `VeilDrain` mana/s) |
| `VeilCost` | 100 mana |
| `VeilDuration` | 5 s |
| `VeilCooldown` | 30 s |
| `VeilEverywhere` | true: every shade is empowered, not just those inside the ring (`VeilRadius` 110 px, drawn round you) |
| `VeilDamage` | +20% attack |
| `VeilSpeed` | 0 |
| `VeilGuard` | -20% damage taken (armor) |

```
in the Veil:  damage x (1 + VeilDamage),  speed x (1 + VeilSpeed),  damage taken x (1 - VeilGuard)
```

Base mana is 50 plus 10 per Mana point, so casting it takes at least 5 Mana points (or items with mana).

---

## 7. Your stat points

| Setting | Default |
|---|---|
| `ManaRegenBase` | 0.5 mana/s |
| `ManaRegenPerPoint` | 0.05 per Mana point (v0.25, was 0.1) |
| `HpPerPoint` | 3 max HP per Health point (v0.25, was 5) |
| `ManaPerPoint` | 10 max mana per Mana point (v0.25, was 6) |
| `BoltPerPower` | +0.5 flat bolt damage per Power point (v0.25, was +6%) |
| `BoltBase` | 2.5 |
| `BoltPerLevel` | 0.25 |


Two basic points per level and one special point every 5 levels. None of them makes shadows stronger: shadow power comes only from their own level and rank, items with minion powers, and the small share of your HP and bolt damage above.

| Stat | Per point |
|---|---|
| Health | +3 max HP (base 30) |
| Mana | +10 max mana (base 50), +0.05 mana/s regen (base 0.5/s) |
| Speed | +4% move speed, counts up to 10 points |
| Defense | damage taken x 100 / (100 + 7.5 x points) |
| Power | +0.5 bolt damage (the bolt does 2.5 at level 1, +0.25 per level) |
| Legion (special) | +2 shadows out, +4 stored |
| Attunement (special) | -8% summon cost, up to -40% |
| Echo (special) | +1 bolt per cast |
| Siphon (special) | +2 mana per kill |

## 7b. Your levels (v0.16)

Your own essence (XP) to the next level:

```
xp to next level = floor(XpBase + XpPerLevel * L + XpQuad * L^2)      XpBase 5, XpPerLevel 3, XpQuad 0.75
```

| Level | XP to next (v0.16) | before |
|---|---|---|
| 1 | 8 | 15 |
| 2 | 14 | 24 |
| 3 | 20 | 33 |
| 5 | 38 | 55 |
| 10 | 110 | 128 |
| 20 | 365 | 348 |
| 30 | 770 | 668 |

The first levels come about twice as fast; past level 15 each level costs a bit more than before.

## 7c. Starter dungeons (v0.16)

Dungeons of level 1 to 3 are softened. Every monster inside (boss included) has its HP and damage multiplied by `DungeonEase`, and the boss takes an extra `EasyBossHp` cut to its HP. Dungeons up to `EasyPackLevel` have packs of 1 to 2 monsters per spawn point instead of 2 to 4. Traps hit for `TrapBase + TrapPerLevel x level`.

| Setting | Default | |
|---|---|---|
| `DungeonEase` | 0.65, 0.8, 0.9 | for dungeon levels 1, 2, 3 |
| `EasyBossHp` | 0.75 | a level 1 Bone Warden has 317 HP instead of 650 |
| `EasyPackLevel` | 2 | the first catacomb holds about 37 monsters instead of about 75 |
| `TrapBase`, `TrapPerLevel` | 4.5, 1.2 | 5.7 at level 1 (was 7.2) |

## 8. Items

Items only come from dungeon chests. There are 65, each hand-made in `tools/gen_items.py` (the full list with icons is `docs/items_catalog.png`). Unlike the numbers above, item stats are not in `balance.json`: edit the list in the script and rerun it.

**Rarity budgets**

| Rarity | Colour | Items | Stat points | Powers |
|---|---|---|---|---|
| Common | grey | 16 | 1 to 2 | none |
| Uncommon | green | 12 | about 3 | sometimes a small one |
| Rare | blue | 12 | about 4 | one minor |
| Epic | purple | 13 | about 6 | one build-defining (the Mask of the Living only drops from the first chest) |
| Legendary | gold | 8 | 8 to 9 | two strong |
| GOD | rainbow | 4 | 12 to 15 | three or four broken |

An item found in a level `L` dungeon gets `+floor(L / 4)` to its first stat.

**Odds per roll** (`luck` = 1 + dungeon level / 3 for a chest, 2 + boss level / 3 for a boss hoard)

```
GOD        0.4% + 0.2% x luck
Legendary  3%   + 1.5% x luck   (minus the line above)
Epic       10%  + 3% x luck     (minus the lines above)
Rare       25%  + 5% x luck     ...
Uncommon   55%  + 4% x luck
Common     the rest
```

Each line is a cumulative threshold, so at luck 1 the chances are: GOD 0.6%, Legendary 3.9%, Epic 8.5%, Rare 17%, Uncommon 29%, Common 41%. A chest offers three different items. A boss hoard never offers less than Rare (anything that rolls lower becomes a random Rare).

**Powers added in v0.11** (Upkeep Cut replaced Mend Speed in v0.12)

| Power | Effect |
|---|---|
| Storage Slots | +N to the storage cap |
| Reap Chance | +N% to every reap chance (still clamped by `ReapMax`) |
| Upkeep Cut (was Mend Speed) | shadow upkeep x (1 - N/100); 100 means shadows cost no upkeep |
| Shadow XP | shadow XP from kills x (1 + N/100) |
| Eternal Veil | the Veil of Night works from level 1 and costs no mana |

**The GOD items**

| Item | Slot | Stats | Powers |
|---|---|---|---|
| Raiment of the Thousandfold Host | Robe | +6 Health, +5 Defense, +4 Speed | +50 shadows out, +60 stored, +200% minion HP |
| Worldender, the Unmaking Staff | Staff | +10 Power, +5 Mana | +5 bolts per cast, pierce +5, burst, -50% bolt cooldown |
| The Codex Infinitum | Spellbook | +8 Mana, +4 Power | 90% contagion, +300% shadow XP, no shadow upkeep |
| Visage of the Dead God | Mask | +6 Defense, +6 Health, +3 Speed | Eternal Veil, +300% minion damage, +6 mana/s, kills heal 10 |

Salvaging gives `5 x (rarity + 1)^2` gold: 5 for a Common up to 180 for a GOD item.

## 9. The hunt

| Setting | Default |
|---|---|
| `HuntFirst` | 360 s before the first hero finds you |
| `HuntBetween` | 320 s after a hero dies before the next one comes |

## 10. Saving

The game autosaves every 60 seconds, when you press **F5**, and when you close the window. It continues automatically on the next launch. Dying or winning deletes the save.

The save is `save.json` in the user data folder. On Windows that is `%APPDATA%\Godot\app_userdata\Necromancer\`.

It stores:

- the world seed and where you stand
- your level, XP, stats, gold, items and the hunt
- every shadow: kind, name, level, XP, rank, and state
- your three formations
- what happened to each village and dungeon: cleared, chest opened, alarm, kills

Shadows that were out when you saved rise again beside you.

## 11. Gold and the Bone Market (meta-progression)

Gold drops from kills (coins) and comes from salvaging items, as before. Since v0.15 the simple monsters drop coins much more often:

| Monster | Coin chance | Coins |
|---|---|---|
| Slime | 50% (was 20%) | 1 |
| Wolf | 45% (was 15%) | 1 |
| Bat | 40% (was 10%) | 1 |
| Spider | 45% (was 15%) | 1 |
| Bandit | 80% (was 70%) | 2 |
| Skeleton, Skeleton Archer | 55% (was 30%) | 2 |
| Guard, Archer | 60% | 3 |
| Villager | 50% | 1 |
| Bosses, heroes | always | 12 to 60 |

 You can still spend it in a run at the Bone Shrine. **When a run ends** (death, victory, or starting a new run over a saved one) whatever gold you hold is **banked**. Every new run starts with 0 gold in hand. Banked gold is only spent in the **Bone Market**, from the main menu. It lives in `meta.json` next to the save (`%APPDATA%\Godot\app_userdata\Necromancer\` on Windows), separate from the run save.

The main menu has Continue (when a run is saved), New run, Bone Market and Quit. In a run, Esc pauses and Enter then goes back to the menu (the run is saved). On the death or victory screen, R starts a new run and Enter goes to the menu.

**Permanent upgrades.** Rank `n` costs `base x n`. These numbers are in `src/Meta.cs`, not `balance.json`.

| Upgrade | Ranks | Base cost | Per rank |
|---|---|---|---|
| Vitality | 5 | 40 | +1 Health point (+3 max HP) |
| Deep Reserves | 5 | 40 | +1 Mana point (+10 max mana, +0.05 regen) |
| Hardened Bones | 5 | 50 | +1 Defense point |
| Fleet Feet | 3 | 50 | +1 Speed point (+4% move speed) |
| Scholar of Death | 5 | 60 | +5% essence (XP) |
| Clarity | 4 | 70 (the last rank 600) | +0.1 mana per second for ranks 1-3; the last rank instead makes your base regen (0.5/s) x1.5, not Mana points or items (v0.27) |
| *Bone Purse* | 3 | 120 | +20% gold from coins and salvage |
| *Grave Robber* | 2 | 150 | start each new run with a level 1 Wolf shadow |
| *Keen Reaper* | 3 | 120 | +5% reap chance |
| *Early Riser* | 1 | 250 | Arise unlocks at level 7 instead of 10 |
| *Long Night* | 3 | 100 | the first hero comes 60 s later |
| *Lucky Chests* | 3 | 150 | chests roll as if one dungeon level deeper (+1/3 luck) |
| *Dark Tutor* | 3 | 140 | +1 stat point at the start of each run |
| *Legion Banner* | 2 | 300 | +1 shadow out at once |
| *Second Wind* | 1 | 400 | once per run, a killing blow leaves you at 30% HP (1.5 s of invulnerability) |

Maxing everything costs 9,950 gold.

**Starting items.** The market stocks 4 random Common items at 25 gold each; the stock changes after every run. A Mystery item costs 80 gold and rolls a random rarity at the base odds (section 8), GOD included. Up to 4 bought items wait for your next new run: they start in your bag, and each is worn if its slot is still free.

## 7d. Shadow moves (v0.19)

Shades use their creature's signature move on a cooldown (scaled by Dread haste). Damage is a multiple of the shade's own hit.

| Shade | Move | Cooldown | Effect |
|---|---|---|---|
| Slime | Leap | 3 s | splash x1.4 in an 18 px circle |
| Wolf | Pounce | 2.6 s | dash, x1.5 |
| Spider | Pounce + web | 2.6 s | dash, x1.5, target at 50% speed for 2 s |
| Bat | Dive | 2.2 s | dash, x1.5 |
| Bandit | Throwing knife | 3.5 s | projectile x0.9, keeps closing in |
| Skeleton | Chop | every 2nd swing | x1.5 in a 13 px circle in front |
| Spearman (Guard) | Charge | 4 s | 30-110 px away: charges through every foe on the line, x2 |
| Swordsman | Wide cut | every attack | x1.0 to everything in a 12 px circle in front |
| Shieldbearer, Knight | Shield bash | 3 s | dash, x1.3, target at 40% speed for 1 s. A shieldbearer's shadow also takes 30% less damage |
| Archer, Skeleton archer | Fan | every 3rd shot | three arrows |
| Ranger | Roll / volley / arrow rain | 2.5 s / 4 s / 6 s | rolls away from foes within 50 px / 5 arrows (7 from level 10) after a 0.45 s draw / five x1.2 circles of 22 px |
| Paladin | Shield charge / slam / prayer | 4.5 s / 6 s / 15 s | 0.45 s wind-up, then 150 px through every foe, x1.4 / x1.6 in 44 px after 0.6 s / heals 35% below half HP |
| Duelist | Dash / blink-stab / knives | 5 s / 4 s / 4 s | 0.35 s wind-up, then 130 px through every foe, x1.3 / appears behind the foe, x1.6 / fan of 5 knives, x0.8 |
| Warden | Call skeletons / slam | 10 s / 7 s | 2 allied skeletons / x1.8 in 52 px |
| Dawnblade | Call guards / nova / charge or judgment | 12 s / 6 s / 5 s | a shieldbearer and a swordsman / x1.6 in 76 px after 0.8 s / 180 px charge x1.5, or five x1.3 pillars of light |

Summoned allies: Balance `SummonLife` 20 s, `SummonCap` 4 per summoner, `SummonCooldown` 10 s. They use `SummonConversion` 0.75 of the creature's stats at the summoner's level (separate from Arise since v0.22), cost no upkeep and never summon in turn.

## 7e. Themed dungeons (v0.20)

The few dungeons right by spawn are always one of the three classic kinds. Further out, 4 in 5 are one of the six newer kinds, dealt out in order of distance so that the six nearest are one of each (v0.21). In practice the first one is 90 to 200 tiles from spawn and all six turn up within about 400 tiles. Each has its own map icon. Every dungeon still has its level from distance, a chest, traps and a boss.

| Dungeon | Layout | Monsters | Trap | Boss (summons) | Boss signature |
|---|---|---|---|---|---|
| Ice cave | caverns with frozen lakes you skate on | Yeti, Frost imp, Bat | Icicle: falls where you stand, x1.3 in 14 px | Rime Tyrant (2 Frost imps) | icicle rain around you, chilling shards |
| Pyramid | gallery, 3 tiers of mirrored rooms, ring corridor, burial chamber | Mummy, Scarab swarms (x3) | Quicksand: 35% speed, x0.35 per second; darts | Sand Pharaoh (4 Scarabs) | sandstorm (55% speed for 3 s) and a ring of stone blades |
| Magma forge | caves cut by lava rivers with stone bridges | Fire imp, Magma golem | Flame jet: 60 px lane every 3.6 s, x1.2 | Cinder Lord (2 Fire imps) | lava eruptions and a ring of fireballs |
| Fungal grotto | round chambers joined by worm tunnels, toxic bog | Sporeling, Myconid, Slime | Spore puff: x1 in 24 px | Mycelium Mother (3 Sporelings) | spore barrage |
| Clockwork vault | grid of rooms with a hall for the boss | Automaton, Sentry | Saw blade: runs back and forth, x1 on touch | Brass Colossus (1 Sentry) | furnace beam down a lane |
| Haunted abbey | nave, transept, apse, side chapels | Ghost, Cultist, Skeleton | Curse rune: x1.4 in 30 px | Hollow Abbot (2 Ghosts) | blinks and drops hex circles |

New monsters (level 1 stats; they scale like the others):

| Monster | HP | Speed | Damage | Notes |
|---|---|---|---|---|
| Yeti | 60 | 52 | 13 | ground slam |
| Frost imp | 22 | 62 | 7 | ranged ice shard that slows you to 60% for 1.2 s |
| Mummy | 55 | 34 | 11 | bandage lash that slows |
| Scarab | 8 | 105 | 4 | lunger, packs of 3 |
| Fire imp | 22 | 66 | 8 | ranged fireball that splashes x0.4 in 12 px |
| Magma golem | 80 | 36 | 14 | 15% armour, slam, erupts when it dies |
| Sporeling | 14 | 70 | 14 | bursts beside you, leaves a spore cloud when it dies |
| Myconid | 34 | 44 | 9 | lobs spore clouds |
| Automaton | 54 | 60 | 11 | 25% armour, steam charge |
| Sentry | 40 | 0 | 7 | 30% armour, bolted down, 4-bolt bursts |
| Ghost | 26 | 58 | 9 | passes through walls, phases out (only explosions hurt it then) |
| Cultist | 28 | 52 | 10 | casts hex circles |

Their shades keep the moves too: Yeti and Magma golem slam (x1.6 in 30 px, the yeti's also slows), Mummy lashes (target at 30% speed for 2.5 s), Scarab pounces, Automaton charges (x1.8), Sporeling bursts (x1.6 in 24 px), Myconid and Cultist drop a cloud or hex circle (x1.4 in 24 px), Ghost blinks behind its foe, Sentry fires a fan, and imp shades' shards chill and their fireballs splash. A themed boss's shadow calls its own allies (the pharaoh's scarabs, the abbot's ghosts...).

## 7f. Village plunder (v0.20)

Every village has a random mix of a blacksmith, an inn and a bank (v0.21): one of them (40%), two (35%) or all three (25%), never none. The elder and the bone shrine are gone. A village counts as conquered once every villager, guard and archer in it is dead (the elder does not count).

| Building | Opens when | What it gives |
|---|---|---|
| Blacksmith | conquered | one item, uncommon or better, at the village's level (luck 1 + level/4); once per village |
| Bank | conquered | `BankGoldBase` 25 + `BankGoldPerLevel` 8 x village level gold; once per village |
| Inn | conquered, or wearing a disguise in a village that has not raised the alarm | full HP, mana and minion HP for `InnCostBase` 8 + `InnCostPerLevel` 2 x village level gold; any number of times |

Looted shops are saved with the world.

## 7g. Fortresses (v0.20)

Fortresses appear from 3 regions out (about 7% of regions there) and are `LevelAt(distance) + 4`, capped at 30.

- **Walls:** a two-tile ring of ramparts with a timber gate and four corner towers. Since v0.23 ramparts and the gate block walking, shots and sight; the towers' battlements block walking only, so tower archers shoot over them and can be shot down (see 7i).
- **Garrison:** `FortressKnights` 4 (+1 per 5 fortress levels), `FortressGuards` 3, and archers: one stationed in each tower (they never leave it) plus 2 at the gate. All at the fortress level. Knights have 90 HP, 35% armour and a shield bash.
- **Getting in:** wear a disguise and the gate opens, as long as the fortress hasn't raised the alarm. Attacking anyone or raising the dead in sight blows it, as in villages. Or bring a dungeon boss's shadow (the Dawnblade's works too) to one of the 4 cracked wall sections and order it to smash through. That opens a 2x3 gap for good and alarms the garrison.
- **Plunder** (only once the whole garrison is dead): the armory gives one item, rare or better (luck 2 + level/4). The treasury holds `FortressGoldBase` 60 + `FortressGoldPerLevel` 15 x level gold.

Hero shadows (v0.21) use the same wind-ups as the living heroes but show no gold warning marker. Item salvage pays `SalvageGold` 2 x (rarity + 1)^2 gold (it was 5x): common 2, rare 18, legendary 50.

## 7h. Village soldiers, boss exits and new careers (v0.22)

Village, fortress and citadel guards now come in three kinds, dealt in turn so every village with 3 or more guards has all three. All of them count as guards for conquering.

| Kind | HP | Speed | Damage | Reach | How it fights |
|---|---|---|---|---|---|
| Swordsman | 62 | 80 | 11 | 12 | Fast. Cuts everything in a wide arc in front of him; every other attack is a second cut straight after (x0.8). Then stands still, winded, for 1 s. 0.28 s wind-up, 0.9 s cooldown |
| Spearman | 66 | 50 | 13 | 12 | Slow. While his charge is nearly ready he keeps 50-120 px away (backing off if you close in). From 30-120 px with a clear line he marks a narrow lane (3 px each side) for 0.65 s, then charges down it at 3.6x speed. Only the spear tip hurts (6 px), for x2.2. Up close, a thrust that only hits straight ahead. 4.5 s between charges |
| Shieldbearer | 120 | 38 | 11 | 9 | Slow, 15% armour. Out of reach he raises his tower shield and shuffles forward at 55% speed: blows from the front do `1 - ShieldBlock` (25%) of their damage. Piercing shots and blows from behind or the side go through. Lowers it to fight; every third swing is a shield bash that slows you |

`ShieldBlock` 0.75. Village and fortress archers (not the ones posted in towers) keep 38 px behind the soldier closest to their target, so the soldiers stand between you and them.

**Boss exits:** every dungeon's boss room has a rune gate a few steps from the boss, on the far side from the way in. It is sealed until the boss dies, then it opens and takes you straight back to the dungeon's entrance.

**New career:** the main menu's *New career* button wipes banked gold, every Bone Market upgrade, bought starting items, run stats and the saved run. It only works after typing CONFIRM.

## 7i. Smarter fights, fortress walls and a cleaner screen (v0.23)

**Fortress walls:** ramparts and the gate stop arrows, bolts and line of sight, and nobody notices you through them, not even up close. The four towers are battlements: solid to walk, open to shots, so the stationed archers on them can be shot down from outside. Melee shades ignore tower archers (they could never reach them); only shades that shoot pick them as a target.

**Enemy tactics:**
- *Flanking:* melee fighters closing on a target that friends are already pressing swing round to its side (up to about 75 degrees more per crowd), so a pack surrounds you instead of queueing.
- *Regrouping:* bandits, wolves, spiders, archers, soldiers, knights, yetis, mummies, imps, cultists, myconids and skeleton archers break off once per life at 30% HP for 2.2 s, falling back toward an unhurt friend behind them, and call every idle friend within 150 px into the fight. Never mid-swing or while winded.
- *Targets:* the necromancer counts as 40% closer when no shade is within 40 px of him; a shade counts as up to 35% closer the more hurt it is.

**Shade tactics:**
- *Focus fire:* a foe counts as up to 40% closer the more hurt it is, and 25% closer when other shades already fight it (10% once four do). Shooters prefer enemy shooters (20%).
- *Surround:* melee shades on the same foe spread round it about 50 degrees apart, starting from your side.
- *Fall back:* a shade at 25% HP with its foe within 60 px retreats behind you for 2.5 s (12 s cooldown). Not bosses or summoned allies.

**World map:** the mouse wheel or + and - zoom through four levels (1, 2, 3 and 5 tiles per map pixel). It opens at 2, half again closer than the old fixed 3, centred on you; 5 shows the widest area.

**Screens:** the inventory, legion and Bone Market are split into bordered sections with striped rows. The inventory shows the hovered item in its own ITEM box instead of a tooltip over the stats. The HUD drops the I, L and M buttons (the keys still work), folds the compass and hunt timer into the minimap frame, hides the shadow bar until you have shadows, fades the region name after 4 s and uses smaller banner text.

## 7j. Balance pass (v0.25)

**Arise and the Veil:** see sections 3b and 6. Arise is a level 10 (7 with Early Riser) ring cast: 50 mana, every body within 90 px rises for 5 s at 30% power, 60 s cooldown. The Veil (level 20) costs 100 mana and gives every shade +20% attack and 20% armor for 5 s.

**Levels after 8:** the XP to the next level is multiplied by `1 + XpLateSteep x (L - XpLateLevel)` past `XpLateLevel` 8, with `XpLateSteep` 0.15.

| Level | XP to next (v0.25) | before |
|---|---|---|
| 5 | 38 | 38 |
| 8 | 77 | 77 |
| 10 | 143 | 110 |
| 15 | 448 | 218 |
| 20 | 1022 | 365 |

**Stat points:** Health +3 max HP, Mana +10 max mana but +0.05 regen, Power a flat +0.5 bolt damage (section 7).

**Faster attacks:** every common enemy's wind-up is x`EnemyWindup` 0.75 and its pause between attacks x`EnemyCooldown` 0.8. Heroes' tells, quick swings and pauses between moves are x`HeroTempo` 0.75.

**Aurelion:** HP and damage x`ChampionPower` 5 (18,000 HP, 120 per blow). Pauses between his moves are 0.65 of a hero's (0.45 in phase two), on top of `HeroTempo`. He picks his big move at random by weight from what fits, never the same one twice in a row, and has three new ones:
- *Purge:* a 46 px pillar of dawn (56 in phase two) on the thickest knot of shades (needs 3 within 40 px), 2x damage, then six 18 px aftershocks in a ring around it.
- *Blink strike:* vanishes and reappears behind you with a 1.6x cut that also scorches shades around him.
- *Whirl:* after a short wind-up he spins for 2.5 s (3 s in phase two), cutting everything within 34 px four times a second for 0.45x while drifting after you. More likely the more shades crowd him.
A single quick cut no longer puts off his next big move.

**Hunters:** (replaced in v0.26, see 7k.)

**World:** of every 100 regions away from spawn, `FortressChance` 4 are fortresses (was 7), `VillageChance` 14 villages (was 23) and `CryptChance` 32 dungeons (unchanged). Banks hold `BankGoldBase` 15 + `BankGoldPerLevel` 5 per level (was 25 + 8); treasuries `FortressGoldBase` 35 + 9 per level (was 60 + 15).

**Shallow dungeon loot:** dungeons up to `LowDungeonLevel` 5 never hold anything above Rare. Their chests roll Rare `LowRareChance` 6%, Uncommon `LowUncommonChance` 34%, else Common. Their boss hoards are Uncommon or better with Rare at 12%.

## 7k. Bosses, potions and new item art (v0.26)

**Hunters:** a hunter whose rank you have passed comes at your level, with no extra power (v0.25's +2 levels and up to x2 are gone).

**Dungeon bosses:** each one is its own creature with its own sprite (48x48, with wind-up and strike poses), stats and four moves (the fourth only below half health, when its moves also come back 35% sooner). Stats are multipliers on the base boss (650 HP, 12 damage at level 1, +20% HP and +12% damage per level):

| Boss | HP | Damage | Speed | Armor | Moves |
|---|---|---|---|---|---|
| Bone Warden (catacomb) | x1 | x1 | x1 | 20% | Cleave, Bone Spikes (a line of spikes), Raise the Fallen (3 skeletons); enraged: Soul Nova |
| Brood Mother (cave) | x0.85 | x0.9 | x1.4 | 10% | Pounce, Web Spit (binding webs), Brood (4 spiders); enraged: Venom Spray |
| Drowned Chief (ruins) | x1.15 | x1.1 | x0.9 | 15% | Anchor Sweep, Anchor Throw (a lane), Call the Crew (3 bandits); enraged: The Tide (slowing pools) |
| Rime Tyrant (ice cave) | x1.4 | x1.15 | x0.8 | 25% | Frost Breath, Icicle Rain, Glacial Slam (with shards); enraged: Call the Cold (frost imps) |
| Sand Pharaoh (pyramid) | x1 | x1 | x0.9 | 15% | Sandstorm, Sand Burial, Scarab Swarm (5); enraged: Sink and Rise (behind you) |
| Cinder Lord (forge) | x1.5 | x1.25 | x0.75 | 30% | Hammer Slam, Eruption, Molten Charge (leaves fire); enraged: Fire Ring |
| Mycelium Mother (fungal) | x1.2 | x0.85 | x0.7 | 10% | Spore Barrage, Root Lash, Sporelings (3); enraged: Regrowth (heals 15% unless you hurt her) |
| Brass Colossus (clockwork) | x1.6 | x1.2 | x0.65 | 40% | Furnace Beam, Piston Smash, Cannon Volley; enraged: Deploy Sentry |
| Hollow Abbot (abbey) | x0.9 | x1.1 | x1 | 10% | Blink, Hex Chain, Censer Bolts; enraged: Call the Faithful (ghosts) |

Bosses no longer dodge your bolts. The moves are in `src/BossAi.cs`, the stats in `src/EnemyMoves.cs` (`Bosses.All`).

**Clarity:** +0.1 mana per second per rank (was 0.05). Its last rank costs 600 gold and also multiplies your own regen by 1.5 (changed in v0.27, see 7l).

**Potions:** the Bone Market's Starting items tab sells health and mana potions for 30 gold (`Meta.PotionPrice`); you can carry 2 into a run (`Meta.PotionCap`). G drinks the selected one, T switches between health and mana. A health potion restores `PotionHeal` 50% of your max HP, a mana potion `PotionMana` 50% of your max mana. The potion slot sits left of the ability bar.

**Dungeon floors:** the old flat white bone piles scattered on catacomb floors are gone.

**Item icons:** all 65 redrawn in a new style (warm brown outlines, flat cel shading, diagonal staffs, 3/4 books, face masks), drawn by `tools/item_icons.py`.


## 7l. Boss shadows, fortress cracks, ambushes and Clarity (v0.27)

**Boss shadows:** a boss's shadow uses that boss's own moves from 7k, aimed at your enemies, with the same wind-ups but no warning markers (`src/ShadowBossMoves.cs`). It is never enraged, so all of its moves are open from the start (the Mycelium Mother's shadow still regrows only below half health), with the boss's own cooldowns. Its summon move calls its own allies as before (`B.SummonCooldown`, at most `B.SummonCap`). The Cinder Lord never summoned, so his shadow does not either.

**Fortress walls:** each weak wall section a boss's shadow can smash now shows a zigzag crack, broken-out bricks and mortar chips at its foot (`src/WallCracks.cs`); they go when the wall comes down.

**Ambushes:** a random ambush never happens within 40 tiles (`Area.AmbushSpotRadius`) of an earlier one in the same run. The spots are kept in the save.

**Clarity:** ranks 1-3 give +0.1 mana per second each. The last rank (600 gold) gives no +0.1; it makes your base regen (0.5/s) x1.5, so +0.25/s. Regen from Mana points, Clarity's other ranks and items is not multiplied (it was in v0.26). The market reads "+0.1 mana per second", and "1.5x your base mana regeneration" when the next rank is the last.

**Boss sprites:** all nine finalized (`tools/gen_bosses.py`): shading follows each shape under a top-left light, overlapping parts cast shadows on what is behind them, outlines are tinted on the lit side, effects stay inside the 48x48 frame, and each boss has more detail (the Sand Pharaoh now holds one clear crook). Preview: `docs/screenshots/bosses_v27.png`.

## 7m. Faster, harder enemies, empty cleared dungeons and new bosses (v0.28)

**Tempo:** every monster's and soldier's plain attack wind-up is x`EnemyWindup` 0.5 of its listed value (was 0.75) and the pause between attacks x`EnemyCooldown` 0.65 (was 0.8). Every special move's telegraph (rings, lanes, the wind-up before a leap, chop, slam, charge or cast) and every dungeon boss's wind-up is x`EnemyTell` 0.6. Heroes' tells and pauses are x`HeroTempo` 0.5 (was 0.75).

**Attack patterns** (`src/EnemyPatterns.cs`):

| Creature | New pattern |
|---|---|
| Wolf, spider, scarab, bandit | lunge twice: the second lunge re-aims at where you went |
| Bat | dives twice, aimed at the last moment |
| Slime | leaps twice; each landing sprays 6 globs (0.35x damage) |
| Spider | at 50-140 px spits a web: a 15 px ring that binds you (slowed) |
| Bandit | throws a fan of 3 knives |
| Skeleton | follows its overhead chop with a quick cut |
| Archer, skeleton archer, frost and fire imp | a double shot (the second leads harder, 0.8x); every third volley is a fan of 5 |
| Yeti | its slam throws 6 ice shards; hurls a snowball from 50-140 px |
| Magma golem | its slam is followed by a 40 px aftershock ring (0.7x) |
| Mummy | lashes 3 bandages in a fan |
| Sporeling | rushes you before it bursts |
| Myconid | lobs a cluster of 3 spore clouds |
| Cultist | casts a chain of 3 hex circles down your path |
| Automaton | charges twice |
| Sentry | a sweeping burst of 6 bolts |
| Ghost | when it fades back in, it reappears behind its prey and strikes |
| Knight | follows its shield bash with a marked cleave (1.6x) |
| Swordsman | always cuts twice, three times every third attack |
| Spearman | thrusts straight after his charge |
| Shieldbearer | bashes every other blow; the stagger lasts 1.2 s |

**Cleared dungeons:** going back into a dungeon whose boss is dead finds it empty (it used to refill with a few monsters).

**Boss sprites:** redrawn from scratch in a new style (crisp dark outlines, flat 2-3 tone shading, leaner silhouettes, big props) at 64x64, 9 frames each: 4 walk, 2 looping wind-up and 3 strike frames played once. Bosses and their shadows animate their wind-ups and strikes. Preview: `docs/screenshots/bosses_v28.png`.

## 7n. Rival necromancer, hero parties and world bosses (v0.29)

**Rival necromancer** (`src/Rival.cs`): a named necromancer in a crimson robe who wanders the overworld with his own legion of shadows (tinted red). He first comes `RivalFirst` 540 s into a run, then every `RivalBetween` 420 s, only on the overworld and never while a hunter is out. His legion is `RivalBandBase` 4 shadows +`RivalBandPerMeet` 1 each time you meet him, up to `RivalBandMax` 9, drawn from stronger kinds as you level. He arrives under a truce: neither side attacks. He walks up to you; press E to parley.

| Choice | Result |
|---|---|
| Ally (E in the parley) | he and his whole legion fight for you for `RivalAllyTime` 150 s, at `RivalAllyShare` 60% of the living creature, taking no place in your legion and costing no upkeep. Free; he leaves when the time runs out |
| Strike him or any of his shadows | the truce ends. He fights with Hex Bolts (a fan of 3), Raise Dead (bodies or fresh skeletons join his band), Soul Drain (a ring that heals him) and Blink when crowded |
| Kill him | you steal his `RivalSteal` 3 strongest distinct shadow kinds into your roster, his legion falls apart, he drops gold and his body can be reaped for a named shade ("X the Hollow") that casts hex bolts. The next rival comes after 1.5x the usual wait |
| Ignore him | he leaves after `RivalLeaveAfter` 75 s |

Rival: 300 HP, speed 60, 13 damage, ranged, will 0.45, summon cost 40.

**Hero parties** (`src/HeroParty.cs`): from hunt `PartyFrom` 2 (the third hunt) every `PartyEvery` 3rd hunt brings a party: two heroes, three once `PartyThreeFrom` 5 hunts are done. The companions are the other hero kinds, `PartyLevelDrop` 2 levels below the hunter, at `PartyHp` 80% HP. The hunt counts as one hunt and ends when the last of them falls; the HUD shows "+party" when the next hunt is a party. Team moves, each at most every `ComboCooldown` 7 s per hero:

| Hero | Team move |
|---|---|
| Paladin | **Aegis**: a golden beam to a hurt or crowded companion; it blocks `AegisBlock` 70% of damage for `AegisTime` 4 s. **Prayer**: when two of the party near him are under 60% HP, he kneels 1.3 s and heals everyone near him 20%; every wound he takes during the prayer spoils it |
| Ranger | **Mark**: an arrow that marks you for 3 s and calls the duelist (blinks behind you) or the paladin (charges). **Cover**: arrows on the shadows crowding a companion |
| Duelist | **Pincer**: when the paladin winds up a charge, blinks in behind his target |

**World bosses** (`src/WorldBoss.cs`): three giants with fixed lairs on the overworld, always marked on the map (M) with a red skull and their level. Level = the lair's wild level +`WorldBossLevelBonus` 3. They appear when you come within `WorldBossSpawn` 55 tiles, roam up to `WorldBossRoam` 22 tiles from the lair, give up and go home if led 1.6x that far, and leave when you go `WorldBossLeave` 85 tiles away, keeping their wounds. Below 50% HP they enrage and add a fourth move.

| Boss | Lair | Base HP / dmg / speed | Moves |
|---|---|---|---|
| Elder Treant | deep forest, 170-300 tiles out | 2600 / 22 / 36 | Root Lash, Entangle, Stomp, Saplings (enraged); after 5 s unhurt regrows `TreantRegrow` 1% HP per second |
| Kraken | shallow water by the deep sea, 220-430 tiles | 2400 / 23 / 0 (stays put) | Tentacle Slam, Ink Spray, Undertow, Drowned Crew (enraged) |
| Bone Dragon | open ground by the mountains, 380-560 tiles | 2200 / 24 / 74 (flies) | Bone Breath, Skyfall, Tail Sweep, Bone Storm (enraged) |

Prize: 16 piles of gold, a choice of items, all Epic or better, and a body that reaps into a unique giant shadow ("The Elder Treant, Bound"; summon cost 60, will 0.45-0.5). A slain world boss never comes back that run. Sprites: 96x96, 9 frames each (`tools/gen_worldbosses.py`); the rival is `tools/gen_rival.py`.
