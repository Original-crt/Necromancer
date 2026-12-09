using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Necromancer;

/// <summary>The rival necromancer, hero parties and the world bosses.</summary>
public partial class AutoTest
{
    async Task V29Checks(Area w)
    {
        _g.Player.God = true;
        _g.Run.HuntTimer = 9999;
        _g.Run.RivalTimer = 9999;
        ClearLegion(w);
        _g.Run.Alloc[Stat.Legion] = 12;   // room in storage for stolen shadows
        _g.Run.Mana = _g.Run.MaxMana;
        await RivalChecks(w);
        await PartyChecks(w);
        await WorldBossChecks(w);
        _g.Run.Alloc.Remove(Stat.Legion);
        ClearLegion(w);
        _g.Run.HuntTimer = 9999;
        _g.Run.RivalTimer = 9999;
    }

    void ToOpenField(Area w, Vector2I near)
    {
        _g.Teleport(FindOpenField(w, near, 12));
        ClearEnemiesNear(w, 700, DmgSource.Explosion);
        foreach (var c in w.Corpses.ToList()) { w.Corpses.Remove(c); c.QueueFree(); }
    }

    async Task RivalChecks(Area w)
    {
        var B = Balance.C;
        ToOpenField(w, w.PlayerStart + new Vector2I(70, 40));
        await Wait(0.3);
        Check(Art.Frames("rival") == 6 && Enemy.WalkFrames(EnemyKind.Rival, 6) == 4, "the rival necromancer has 4 walk frames, a casting and a raising pose");
        int meets = _g.Run.RivalMeets;
        var b = _g.SpawnRival();
        await Wait(0.5);
        int n = Math.Min(B.RivalBandMax, B.RivalBandBase + B.RivalBandPerMeet * meets);
        Check(b != null && _g.ActiveRival == b && b.Leader.Kind == EnemyKind.Rival && b.Alive.Count() == n && b.Roster.Count == n,
            $"{b?.Name} arrives with a legion of {n} shadows");
        Check(b.Alive.Append(b.Leader).All(e => w.Peaceful(e) && !e.Aggro) && b.Truce, "under the truce neither he nor his legion attacks");
        Check(b.Talk != null && b.Talk.Text == $"Parley with {b.Name}", $"press E to parley ('{b.Talk?.Text}')");
        float d0 = b.Leader.Position.DistanceTo(_g.Player.Position);
        await Wait(4.0);
        float d1 = b.Leader.Position.DistanceTo(_g.Player.Position);
        Check(d1 < d0 || d1 < 70, $"he walks up to you ({d0:0} -> {d1:0} px)");
        b.Talk.OnUse(b.Talk);
        Check(_g.Hud.DialogueOpen && _g.Hud.LastDialogue.Contains("ally") && _g.Hud.LastDialogue.Contains(b.Name), "parley: he offers an alliance (E) or a fight");
        await Shot("v29_rival_parley");
        int legion0 = w.LegionOut;
        var accept = _g.Hud.TakeConfirm();
        _g.Hud.HideDialogue();
        accept?.Invoke();
        await Wait(0.3);
        var lent = w.Minions.Where(m => m.Shade.Lent).ToList();
        Check(accept != null && _g.ActiveRival == null && lent.Count == n + 1 && lent.All(m => Mathf.Abs(m.Lifetime - B.RivalAllyTime) < 1)
              && lent.Any(m => m.ShadowOf == EnemyKind.Rival && m.Shade.Name == b.Name) && w.LegionOut == legion0,
            $"allied: his legion and he himself fight for you for {B.RivalAllyTime:0} s ({lent.Count} shadows), taking no place in yours");
        Check(lent.All(m => Math.Abs(m.MaxHp - Enemy.DefOf(m.ShadowOf).Hp * B.RivalAllyShare * (1 + B.HpPerLevel * (m.Level - 1)) * _g.Run.MinionHpMult) < 0.5f),
            "a lent shadow keeps 60% of the living creature");
        await Shot("v29_rival_allied");
        foreach (var m in lent) w.Unsummon(m);
        Check(_g.Run.RivalMeets == meets + 1 && _g.Run.RivalTimer > B.RivalBetween, "he comes back after a while, stronger");

        // War.
        ToOpenField(w, w.PlayerStart + new Vector2I(-70, 40));
        await Wait(0.3);
        b = _g.SpawnRival();
        await Wait(0.3);
        Check(b.Alive.Count() == n + 1, $"the next time his legion is bigger ({b.Alive.Count()})");
        foreach (var k in new[] { EnemyKind.Skeleton, EnemyKind.Wolf, EnemyKind.Skeleton })
            w.SpawnMinion(_g.Player.Position + new Vector2(w.Rng.Next(-12, 12), w.Rng.Next(-12, 12)), k, 8);
        var first = b.Alive.First();
        w.DamageEnemy(first, 1, DmgSource.Player);
        await Wait(0.3);
        Check(!b.Truce && b.Talk == null && b.Leader.Aggro && !w.Peaceful(b.Leader), "striking one of his shadows ends the truce");
        _g.Player.Position = b.Leader.Position + new Vector2(110, 0);
        for (int i = 0; i < 60 && b.Leader.RivalMovesUsed.Count < 2; i++) await Wait(0.2);
        await Shot("v29_rival_war");
        Check(b.Leader.RivalMovesUsed.Count >= 2, $"he fights with spells: {string.Join(", ", b.Leader.RivalMovesUsed)}");
        int shades0 = _g.Run.Shades.Count;
        int distinct = b.Roster.Distinct().Count();
        var leader = b.Leader;
        var name = b.Name;
        w.DamageEnemy(leader, 99999, DmgSource.Minion);
        await Wait(0.4);
        PickAll();
        int stolen = _g.Run.Shades.Count - shades0;
        Check(stolen == Math.Min(B.RivalSteal, distinct) && _g.Run.RivalSlain == 1 && _g.Run.RivalName == null && _g.ActiveRival == null,
            $"slain: you steal his {stolen} best shadows, and a new rival will come in time");
        Check(!b.Alive.Any(), "his legion falls apart when he dies");
        var body = w.Corpses.FirstOrDefault(c => c.Kind == EnemyKind.Rival);
        Check(body != null && body.ShadeName != null && body.ShadeName.StartsWith(name.Split(' ')[0]), $"his body can be reaped for a named shade ({body?.ShadeName})");
        if (body != null && w.TryReap(body, 0f))
        {
            var shade = _g.Run.Shades.Last(s => s.Kind == EnemyKind.Rival);
            Check(shade.Unique && w.TrySummonShade(shade, _g.Player.Position, quiet: true) && w.Minions.Any(m => m.Shade == shade && m.Ranged),
                $"{shade.Name} rises as your own shade and casts hex bolts");
        }
        await Wait(0.8);
        await Shot("v29_rival_shade");
        ClearLegion(w);

        // Ignored, he wanders off.
        b = _g.SpawnRival();
        await Wait(0.2);
        b.Age = B.RivalLeaveAfter + 1;
        await Wait(0.3);
        Check(_g.ActiveRival == null && (!GodotObject.IsInstanceValid(b.Leader) || b.Leader.IsQueuedForDeletion()), "ignored, he wanders off with his legion");
        var save = SaveGame.Capture(_g);
        Check(save.RivalSlain == 1 && save.RivalMeets == _g.Run.RivalMeets && save.RivalTimer > 0, "the save remembers the rival");
        _g.Run.RivalTimer = 9999;
    }

    async Task PartyChecks(Area w)
    {
        var B = Balance.C;
        ToOpenField(w, w.PlayerStart + new Vector2I(0, 90));
        await Wait(0.3);
        _g.Run.HuntsDone = 1;
        Check(!_g.Run.PartyDue, "the first hunts are single heroes");
        _g.Run.HuntsDone = B.PartyFrom;
        Check(_g.Run.PartyDue && _g.Run.PartySize == 2, "from the third hunt on, every third brings a party of two...");
        _g.Run.HuntsDone = B.PartyThreeFrom + 1;
        Check(_g.Run.PartyDue == ((B.PartyThreeFrom + 1 - B.PartyFrom) % B.PartyEvery == 0) && _g.Run.PartySize == 3, "...and of three once five heroes are dead");
        _g.Run.HuntsDone = B.PartyFrom + B.PartyEvery;   // 5: a party of three
        _g.Run.NextHunter = new HunterInfo(EnemyKind.Paladin, "Ser Testric the Paladin", 8);
        int done0 = _g.Run.HuntsDone;
        var lead = _g.SpawnHunter();
        await Wait(0.3);
        var party = _g.ActiveParty;
        Check(party != null && party.Members.Count == 3 && party.Members.Select(m => m.Kind).Distinct().Count() == 3
              && party.Members.Select(m => m.HeroName).Distinct().Count() == 3 && party.Members.All(m => m.Party == party),
            $"a hero party arrives: {string.Join(", ", party?.Members.Select(m => $"{m.HeroName} (Lv {m.Level})") ?? Array.Empty<string>())}");
        Check(party.Members.Where(m => m != lead).All(m => m.Level == lead.Level - B.PartyLevelDrop), "the companions are a little weaker than the leader");
        var ranger = party.Members.First(m => m.Kind == EnemyKind.Ranger);
        float hp0 = ranger.Hp;
        ranger.GiveAegis(1f);
        w.DamageEnemy(ranger, 100, DmgSource.Minion);
        Check(Mathf.Abs(hp0 - ranger.Hp - 100 * (1 - ranger.Armor) * (1 - B.AegisBlock)) < 0.5f, $"the paladin's Aegis turns {B.AegisBlock:P0} of a blow");
        ranger.AegisLeft = 0;
        // Hurt the companions and crowd them with shadows: the team moves come out.
        foreach (var m in party.Members.Where(m => m != lead)) m.Hp = m.MaxHp * 0.5f;
        foreach (var m in party.Members)
            for (int i = 0; i < 2; i++) w.SpawnMinion(m.Position + new Vector2(w.Rng.Next(-10, 10), w.Rng.Next(-10, 10)), EnemyKind.Skeleton, 1);
        for (int i = 0; i < 150 && !(party.Combos.Overlaps(new[] { "Aegis", "Prayer" }) && party.Combos.Overlaps(new[] { "Mark", "Cover" })); i++)
        {
            if (i % 25 == 0) foreach (var m in party.Alive.Where(m => m.Kind != EnemyKind.Paladin)) m.Hp = m.MaxHp * 0.55f;
            if (i == 3) await Shot("v29_party");
            await Wait(0.2);
        }
        GD.Print($"[autotest] team moves seen: {string.Join(", ", party.Combos)}");
        Check(party.Combos.Contains("Aegis") || party.Combos.Contains("Prayer"), "the paladin shields or prays for his companions");
        Check(party.Combos.Contains("Mark") || party.Combos.Contains("Cover"), "the ranger marks you or covers her companions");
        w.DamageEnemy(lead, 99999, DmgSource.Minion);
        await Wait(0.2);
        Check(_g.Run.HuntsDone == done0 && _g.ActiveHunter != null && _g.ActiveHunter != lead && _g.ActiveParty == party, "the hunt goes on while one of the party still stands");
        foreach (var m in party.Alive.ToList()) w.DamageEnemy(m, 99999, DmgSource.Minion);
        await Wait(0.2);
        PickAll();
        Check(_g.Run.HuntsDone == done0 + 1 && _g.ActiveParty == null && _g.ActiveHunter == null && w.Corpses.Count(c => c.Kind is EnemyKind.Paladin or EnemyKind.Ranger or EnemyKind.Duelist) == 3,
            "the whole party dead counts as one hunt, and leaves three heroes to reap");
        _g.Run.HuntTimer = 9999;
        ClearLegion(w);
    }

    async Task WorldBossChecks(Area w)
    {
        var B = Balance.C;
        var sites = w.BossSites;
        Check(sites.Count == 3 && sites.Select(s => s.Kind).Distinct().Count() == 3, $"three world bosses have lairs: {string.Join(", ", sites.Select(s => $"{s.Kind} at {s.Tile} (Lv {s.Level})"))}");
        int found = 0;
        for (int seed = 1; seed <= 6; seed++) found += WorldBosses.Find(new WorldGen(seed)).Count;
        Check(found == 18, $"every world finds lairs for all three ({found}/18 across 6 seeds)");
        foreach (var s in sites)
        {
            var t = w.TileAt(s.Tile);
            bool ok = s.Kind switch
            {
                EnemyKind.Treant => t is Tile.Forest or Tile.Tree,
                EnemyKind.Kraken => t == Tile.Water && new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right }.Any(d => w.Walkable(s.Tile + d)),
                _ => w.Walkable(s.Tile),
            };
            Check(ok, $"the {Hud.KindName(s.Kind)} lives where it should ({t})");
        }
        Check(new[] { "bone_dragon", "treant", "kraken" }.All(n => Art.Frames(n) == 9 && Art.Tex(n).GetHeight() == 96), "world bosses are 96 px tall with walk, wind-up and strike frames");

        foreach (var site in sites.OrderBy(s => s.Kind == EnemyKind.Kraken ? 1 : 0))
        {
            var state = _g.Run.Boss(site.Kind);
            // Stand a little way off on open ground.
            var stand = site.Tile;
            for (int rr = 5; rr < 30 && stand == site.Tile; rr++)
                foreach (var d in new[] { Vector2I.Right, Vector2I.Left, Vector2I.Down, Vector2I.Up })
                    if (w.Walkable(site.Tile + d * rr) && w.Walkable(site.Tile + d * rr + Vector2I.Right)) { stand = site.Tile + d * (site.Kind == EnemyKind.Kraken ? Math.Max(rr, 6) : rr + 3); break; }
            if (!w.Walkable(stand)) stand = Area.ToTile(w.RandomWalkableNear(Area.ToWorld(site.Tile), 60, 120));
            _g.Teleport(stand);
            await Wait(0.4);
            foreach (var x in w.Enemies.Where(x => !x.IsWorldBoss && x.Position.DistanceTo(_g.Player.Position) < 400).ToList()) w.DamageEnemy(x, 99999, DmgSource.Explosion);
            PickAll();
            var e = w.WorldBoss(site.Kind);
            Check(e != null && e.Level == site.Level && Mathf.IsEqualApprox(e.Hp, e.MaxHp) && e.IsBig, $"near its lair the {Hud.KindName(site.Kind)} appears (level {e?.Level}, {e?.MaxHp:0} HP)");
            if (e == null) continue;
            if (site.Kind == EnemyKind.Kraken) Check(!w.Walkable(Area.ToTile(e.Position)), "the kraken lurks in the water");
            for (int i = 0; i < 3; i++) w.SpawnMinion(_g.Player.Position + new Vector2(w.Rng.Next(-14, 14), w.Rng.Next(-14, 14)), EnemyKind.Skeleton, 10);
            e.Alert(_g.Player, _g.Player.Position);
            for (int i = 0; i < 80 && e.WorldMovesUsed.Count < 2; i++)
            {
                if (i == 4) await Shot($"v29_{Enemy.DefOf(site.Kind).Sprite}");
                await Wait(0.2);
                if (!GodotObject.IsInstanceValid(e) || e.Dead) break;
                if (_g.Player.Position.DistanceTo(e.Position) > 150) _g.Player.Position = e.Position + (_g.Player.Position - e.Position).Normalized() * 90;
            }
            Check(e.WorldMovesUsed.Count >= 2 && state.Seen, $"it fights with its own moves: {string.Join(", ", e.WorldMovesUsed)}");
            // Wounds stay when you run off.
            e.Hp = e.MaxHp * 0.5f;
            await Wait(0.1);
            _g.Teleport(site.Tile + new Vector2I(0, (int)B.WorldBossLeave + 30));
            await Wait(0.4);
            Check(w.WorldBoss(site.Kind) == null && Mathf.Abs(state.Hp - 0.5f) < 0.02f, "run far enough and it leaves, keeping its wounds");
            _g.Teleport(stand);
            await Wait(0.4);
            e = w.WorldBoss(site.Kind);
            Check(e != null && Mathf.Abs(e.Hp / e.MaxHp - 0.5f) < 0.02f, "come back and it is still wounded");
            if (e == null) continue;
            if (site.Kind == EnemyKind.Treant)
            {
                e.Position = e.Home + new Vector2(B.WorldBossRoam * Tiles.Size * 2, 0);
                e.Alert(_g.Player, _g.Player.Position);
                await Wait(0.5);
                Check(!e.Aggro, "led too far from its lair it gives up and goes home");
                e.Position = e.Home;
            }
            int shades0 = _g.Run.Shades.Count;
            var name = e.DisplayName;
            w.DamageEnemy(e, 999999, DmgSource.Minion);
            await Wait(0.3);
            bool offered = _g.Hud.ChoiceOpen;
            PickAll();
            var body = w.Corpses.FirstOrDefault(c => c.Kind == site.Kind);
            Check(state.Slain && offered && body != null && body.ShadeName == $"{name}, Bound", $"slain: a hoard of items and a body to reap ({body?.ShadeName})");
            if (body != null && w.TryReap(body, 0f))
            {
                var shade = _g.Run.Shades.Last();
                ClearLegion(w);
                _g.Run.Mana = 999;
                bool up = w.TrySummonShade(shade, _g.Player.Position, quiet: true);
                await Wait(0.8);
                Check(up && shade.Unique && w.Minions.Any(m => m.Shade == shade && m.Mega), $"its shadow is yours: a giant ({shade.Name})");
                if (site.Kind == EnemyKind.Treant) await Shot("v29_treant_shade");
            }
            _g.Teleport(site.Tile + new Vector2I(0, (int)B.WorldBossLeave + 30));
            await Wait(0.3);
            _g.Teleport(stand);
            await Wait(0.3);
            Check(w.WorldBoss(site.Kind) == null, "a slain world boss never comes back");
            ClearLegion(w);
        }
        // The map marks the lairs.
        _g.Teleport(sites[0].Tile + new Vector2I(0, 12));
        await Wait(0.3);
        _g.OpenMap();
        await Wait(0.2);
        await Shot("v29_map");
        _g.CloseMap();
        var save = SaveGame.Capture(_g);
        Check(save.WorldBosses.Count == 3 && save.WorldBosses.All(b => b.Slain), "the save remembers the slain world bosses");
        var r = new RunState(_g.Run.Seed);
        SaveGame.ApplyRun(r, save);
        Check(r.BossState.Count == 3 && r.BossState.Values.All(s => s.Slain) && r.RivalSlain == _g.Run.RivalSlain, "and loads them back");
        _g.Teleport(w.PlayerStart);
        await Wait(0.3);
    }
}
