using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>What became of a world boss this run.</summary>
public class WorldBossState
{
    public bool Slain, Seen;
    public float Hp = -1;   // share of its HP when it last left (-1: whole)
}

/// <summary>Where a world boss lives: its lair tile and its level.</summary>
public record WorldBossSite(EnemyKind Kind, Vector2I Tile, int Level);

/// <summary>
/// Three world bosses live out on the overworld, no dungeon around them; their lairs are marked on the map
/// (a horned skull). Each is far stronger than a dungeon boss, roams near its lair (and goes home if you lead it
/// too far), keeps its wounds if you run, and leaves a huge prize: a named shade of itself to reap (a giant
/// shadow), a pile of gold and a hoard of epic or better items.
/// </summary>
public static class WorldBosses
{
    public static readonly EnemyKind[] Kinds = { EnemyKind.Treant, EnemyKind.Kraken, EnemyKind.BoneDragon };

    /// <summary>Lairs for this world (the same for a seed). A boss with no fitting spot is simply left out.</summary>
    public static List<WorldBossSite> Find(WorldGen gen)
    {
        var list = new List<WorldBossSite>();
        foreach (var kind in Kinds)
        {
            var (lo, hi) = kind switch { EnemyKind.Treant => (170f, 300f), EnemyKind.Kraken => (220f, 430f), _ => (380f, 560f) };
            var rng = new Random(gen.Seed * 7 + 1337 + (int)kind * 31);
            Vector2I? best = null;
            for (int pass = 0; pass < 2 && best == null; pass++)
                for (int i = 0; i < 2500 && best == null; i++)
                {
                    float a = (float)(rng.NextDouble() * Mathf.Tau), d = lo + (float)rng.NextDouble() * (hi - lo);
                    var t = gen.Spawn + new Vector2I((int)(Mathf.Cos(a) * d), (int)(Mathf.Sin(a) * d));
                    if (WorldGen.IsPocket(t) || WorldGen.IsPocket(t + new Vector2I(0, -16)) || NearStructure(gen, t)) continue;
                    if (Fits(gen, kind, t, pass == 0)) best = t;
                }
            if (best is Vector2I tile)
                list.Add(new WorldBossSite(kind, tile, WorldGen.LevelAt(((Vector2)(tile - gen.Spawn)).Length()) + Balance.C.WorldBossLevelBonus));
        }
        return list;
    }

    static bool NearStructure(WorldGen gen, Vector2I t)
    {
        for (int dy = -14; dy <= 14; dy += 7)
            for (int dx = -14; dx <= 14; dx += 7)
                if (gen.StructureAt(t + new Vector2I(dx, dy)) != null) return true;
        return false;
    }

    static bool Land(Tile t) => !Tiles.IsSolid(t) && t is not (Tile.Water or Tile.DeepWater);

    static bool Fits(WorldGen gen, EnemyKind kind, Vector2I t, bool strict)
    {
        var c = gen.Generate(t.X, t.Y);
        switch (kind)
        {
            case EnemyKind.Treant:
            {
                // Deep in a wood: trees all round.
                if (c is not (Tile.Forest or Tile.Tree)) return false;
                int trees = 0;
                for (int dy = -6; dy <= 6; dy += 3)
                    for (int dx = -6; dx <= 6; dx += 3)
                        if (gen.Generate(t.X + dx, t.Y + dy) is Tile.Forest or Tile.Tree) trees++;
                return trees >= (strict ? 22 : 16);
            }
            case EnemyKind.Kraken:
            {
                // In the shallows, right where the land meets a deep sea.
                if (c != Tile.Water) return false;
                bool shore = false;
                foreach (var d in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                    if (Land(gen.Generate(t.X + d.X, t.Y + d.Y))) shore = true;
                if (!shore) return false;
                int deep = 0;
                for (int dy = -5; dy <= 5; dy++)
                    for (int dx = -5; dx <= 5; dx++)
                        if (gen.Generate(t.X + dx, t.Y + dy) == Tile.DeepWater) deep++;
                return deep >= (strict ? 14 : 4);
            }
            default:
            {
                // Open ground, under the crags.
                for (int dy = -4; dy <= 4; dy += 2)
                    for (int dx = -4; dx <= 4; dx += 2)
                        if (!Land(gen.Generate(t.X + dx, t.Y + dy))) return false;
                if (!strict) return true;
                int rock = 0;
                for (int dy = -15; dy <= 15; dy += 3)
                    for (int dx = -15; dx <= 15; dx += 3)
                        if (gen.Generate(t.X + dx, t.Y + dy) == Tile.Rock) rock++;
                return rock >= 3;
            }
        }
    }
}

public partial class RunState
{
    public readonly Dictionary<EnemyKind, WorldBossState> BossState = new();
    public WorldBossState Boss(EnemyKind k) => BossState.TryGetValue(k, out var s) ? s : BossState[k] = new WorldBossState();
}

public partial class Area
{
    List<WorldBossSite> _bossSites;
    public IReadOnlyList<WorldBossSite> BossSites => _bossSites ??= WorldBosses.Find(Gen);
    readonly Dictionary<EnemyKind, Enemy> _worldBosses = new();

    /// <summary>The world boss of a kind if it is in the world right now.</summary>
    public Enemy WorldBoss(EnemyKind k) => _worldBosses.TryGetValue(k, out var e) && IsInstanceValid(e) && !e.Dead ? e : null;

    /// <summary>World bosses appear when you come near their lair and vanish (keeping their wounds) when you leave.</summary>
    void WorldBossTick(float dt)
    {
        var pt = ToTile(Player.Position);
        foreach (var site in BossSites)
        {
            var state = Run.Boss(site.Kind);
            if (state.Slain) continue;
            var e = WorldBoss(site.Kind);
            float d = ((Vector2)(site.Tile - pt)).Length();
            if (e != null)
            {
                state.Hp = e.Hp / e.MaxHp;
                if (d > B.WorldBossLeave && e.Position.DistanceTo(Player.Position) > B.WorldBossLeave * Tiles.Size) { Despawn(e); _worldBosses.Remove(site.Kind); continue; }
                if (!state.Seen && e.Position.DistanceTo(Player.Position) < 240)
                {
                    state.Seen = true;
                    Game.Hud.Banner(site.Kind switch
                    {
                        EnemyKind.BoneDragon => $"The Bone Dragon (level {e.Level}) wheels overhead. A shadow beyond all others, if you can take it",
                        EnemyKind.Kraken => $"The sea heaves: the Kraken (level {e.Level}) rises from the deep",
                        _ => $"The trees groan and move: the Elder Treant (level {e.Level}) wakes",
                    }, 4f);
                }
            }
            else if (d < B.WorldBossSpawn && !WorldGen.IsPocket(pt))
            {
                e = SpawnEnemy(site.Kind, ToWorld(site.Tile), site.Level, null, x => x.WorldSite = site);
                if (state.Hp > 0 && state.Hp < 1) e.Hp = e.MaxHp * state.Hp;
                _worldBosses[site.Kind] = e;
            }
        }
    }

    void OnWorldBossSlain(Enemy e)
    {
        var state = Run.Boss(e.Kind);
        state.Slain = true;
        state.Hp = -1;
        _worldBosses.Remove(e.Kind);
        for (int i = 0; i < 16; i++) SpawnPickup(PickupKind.Coin, e.Position, 8);
        SpawnEffect(e.Position, 4f, new Color(1f, 0.85f, 0.4f));
        Game.Hud.Shake();
        Game.OfferItems($"The hoard of {e.DisplayName}", Game.RollChoices(2f, Rarity.Epic, e.Level));
        Game.Hud.Banner($"{e.DisplayName} is slain! Reap its body before its shadow slips away", 4.5f);
    }
}

public partial class Enemy
{
    /// <summary>The lair this world boss lives in.</summary>
    public WorldBossSite WorldSite;
    public readonly HashSet<string> WorldMovesUsed = new();   // for the autotest
    /// <summary>The Bone Dragon up in the sky before Skyfall: drawn faint.</summary>
    public bool Aloft { get; private set; }

    readonly float[] _wbCd = { 1.5f, 4f, 3f, 2f };
    int _wbMove = -1;
    float _wbT, _wbRoam, _wbHurtT, _wbLastHp = -1;
    Vector2 _wbAt;

    internal static readonly Dictionary<EnemyKind, string[]> WorldMoveNames = new()
    {
        [EnemyKind.BoneDragon] = new[] { "Bone Breath", "Skyfall", "Tail Sweep", "Bone Storm" },
        [EnemyKind.Treant] = new[] { "Root Lash", "Entangle", "Stomp", "Saplings" },
        [EnemyKind.Kraken] = new[] { "Tentacle Slam", "Ink Spray", "Undertow", "Drowned Crew" },
    };
    static readonly Dictionary<EnemyKind, float[]> WorldMoveCooldowns = new()
    {
        [EnemyKind.BoneDragon] = new[] { 5f, 8f, 4f, 10f },
        [EnemyKind.Treant] = new[] { 4.5f, 6f, 4f, 14f },
        [EnemyKind.Kraken] = new[] { 4f, 5f, 7f, 14f },
    };

    Color WorldTint => Kind switch
    {
        EnemyKind.BoneDragon => new Color(0.6f, 1f, 0.75f),
        EnemyKind.Treant => new Color(0.55f, 0.95f, 0.35f),
        _ => new Color(0.45f, 0.7f, 1f),
    };

    float RoamRange => B0.WorldBossRoam * Tiles.Size * (Kind == EnemyKind.BoneDragon ? 2 : 1);
    static Balance B0 => Balance.C;

    /// <summary>No foe in sight: drift about the lair (the dragon circles wide, the kraken waits).</summary>
    Vector2 WorldBossIdle(float dt)
    {
        Aloft = false;
        if (Kind == EnemyKind.Kraken) return Vector2.Zero;
        _wanderTimer -= dt;
        if (_wanderTimer <= 0 || Position.DistanceTo(_wander) < 6)
        {
            _wanderTimer = 3f + (float)Area.Rng.NextDouble() * 4f;
            for (int i = 0; i < 8; i++)
            {
                var c = Home + Vector2.FromAngle((float)(Area.Rng.NextDouble() * Mathf.Tau)) * (float)Area.Rng.NextDouble() * RoamRange * 0.6f;
                if (Kind == EnemyKind.BoneDragon || Area.Walkable(Area.ToTile(c))) { _wander = c; break; }
            }
        }
        if (Position.DistanceTo(_wander) < 6) return Vector2.Zero;
        return Kind == EnemyKind.BoneDragon ? (_wander - Position).Normalized() * 0.55f : _brain.Toward(_wander, dt) * 0.45f;
    }

    Vector2 WorldBossAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        var dir = dist > 0.01f ? to / dist : Vector2.Right;
        bool enraged = Hp < MaxHp * 0.5f;
        for (int i = 0; i < 4; i++) _wbCd[i] -= dt * (enraged ? 1.35f : 1f);
        // The Treant regrows when left alone for a while.
        if (_wbLastHp >= 0 && Hp < _wbLastHp) _wbHurtT = 0; else _wbHurtT += dt;
        if (Kind == EnemyKind.Treant && _wbHurtT > 5 && Hp < MaxHp) Hp = Mathf.Min(MaxHp, Hp + MaxHp * B0.TreantRegrow * dt);
        _wbLastHp = Hp;

        if (_wbMove >= 0)
        {
            Pose = 4;
            _mode = Mode.Windup;
            if ((_wbT -= dt) > 0) return Vector2.Zero;
            WorldFire(_wbMove, dist, dir);
            _wbMove = -1;
            Aloft = false;
            Pose = 5;
            _mode = Mode.Recover;
            _modeTime = 0.4f;
            return Vector2.Zero;
        }
        if (_mode == Mode.Recover && _modeTime > 0) return Vector2.Zero;
        Pose = -1;
        _mode = Mode.Chase;
        // Led too far from its lair, it gives up and goes home.
        if (Position.DistanceTo(Home) > RoamRange * 1.6f) { Calm(); return Vector2.Zero; }
        if (TargetVisible)
        {
            var names = WorldMoveNames[Kind];
            foreach (int i in new[] { 3, 0, 1, 2 })
            {
                if (_wbCd[i] > 0 || (i == 3 && !enraged) || !WorldMoveFits(i, dist)) continue;
                _wbCd[i] = WorldMoveCooldowns[Kind][i] * (0.85f + (float)Area.Rng.NextDouble() * 0.3f);
                WorldMovesUsed.Add(names[i]);
                SpecialMoves++;
                WorldStart(i, dist, dir);
                return Vector2.Zero;
            }
            if (dist < Radius + Def.Reach && _attackTimer <= 0)
            {
                // a plain blow (claw, branch, tentacle)
                _attackTimer = Def.Cooldown;
                _lungeDir = dir;
                _wbMove = 9;
                _wbT = Def.Windup;
                return Vector2.Zero;
            }
        }
        if (Kind == EnemyKind.Kraken) return Vector2.Zero;
        if (Kind == EnemyKind.BoneDragon)
        {
            // It flies straight at you, and hangs back a little to breathe.
            if (dist > 80) return dir;
            if (dist < 40) return -dir * 0.6f;
            return dir.Orthogonal() * _strafe * 0.5f;
        }
        if (!TargetVisible || dist > Radius + 12) return _brain.Toward(Goal, dt);
        return Vector2.Zero;
    }

    bool WorldMoveFits(int i, float dist) => (Kind, i) switch
    {
        (EnemyKind.BoneDragon, 0) => dist < 170,
        (EnemyKind.BoneDragon, 1) => dist > 50 && dist < 280,
        (EnemyKind.BoneDragon, 2) => dist < 56,
        (EnemyKind.Treant, 0) => dist < 170,
        (EnemyKind.Treant, 1) => dist < 210,
        (EnemyKind.Treant, 2) => dist < 60,
        (EnemyKind.Kraken, 0) => dist < 230,
        (EnemyKind.Kraken, 1) => dist < 250,
        (EnemyKind.Kraken, 2) => dist < 210,
        _ => true,
    };

    /// <summary>Starts a move: its wind-up, and the rings and lanes that show where it will land.</summary>
    void WorldStart(int i, float dist, Vector2 dir)
    {
        _wbMove = i;
        var tint = WorldTint;
        float dmg = Damage;
        var at = _target.Position;
        switch (Kind, i)
        {
            case (EnemyKind.BoneDragon, 0):
                // Bone Breath: a line of soul fire.
                _wbT = T(0.8f);
                for (int k = 1; k <= 6; k++)
                {
                    var p = Position + dir * (22 * k);
                    Area.Telegraph(p, 15, _wbT + k * 0.06f, () =>
                    {
                        if (Dead || !IsInstanceValid(this)) return;
                        Area.SpawnEffect(p, 1.1f, tint);
                        Area.HurtArea(p, 15, dmg * 1.2f);
                    }, tint);
                }
                break;
            case (EnemyKind.BoneDragon, 1):
                // Skyfall: up into the sky, then down where you stand.
                _wbT = T(1.1f);
                Aloft = true;
                _wbAt = at;
                Area.Telegraph(at, 38, _wbT, () =>
                {
                    if (Dead || !IsInstanceValid(this)) return;
                    Position = at;
                    Area.SpawnEffect(at, 3f, tint);
                    Area.Game.Hud.Shake();
                    Area.HurtArea(at, 38, dmg * 1.8f);
                    for (int k = 0; k < 8; k++)
                        Area.SpawnProjectile(at + new Vector2(0, -6), Vector2.FromAngle(k * Mathf.Tau / 8) * 110, dmg * 0.5f, false, sprite: "stone");
                }, tint);
                break;
            case (EnemyKind.BoneDragon, 2):
            case (EnemyKind.Treant, 2):
                // Tail sweep / stomp: a ring all round it.
                _wbT = T(0.75f);
                float r = Kind == EnemyKind.Treant ? 52 : 48;
                var here = Position;
                Area.Telegraph(here, r, _wbT, () =>
                {
                    if (Dead || !IsInstanceValid(this)) return;
                    Area.SpawnEffect(here, r / 14f, tint);
                    Area.Game.Hud.Shake();
                    Area.HurtArea(here, r, dmg * 1.6f);
                }, tint);
                break;
            case (EnemyKind.BoneDragon, 3):
                // Bone Storm: bones rain down all round you.
                _wbT = T(0.6f);
                for (int k = 0; k < 9; k++)
                {
                    var p = at + (k == 0 ? Vector2.Zero : Vector2.FromAngle((float)(Area.Rng.NextDouble() * Mathf.Tau)) * (20 + (float)Area.Rng.NextDouble() * 60));
                    Area.Telegraph(p, 17, T(0.9f) + k * 0.09f, () =>
                    {
                        if (Dead || !IsInstanceValid(this)) return;
                        Area.SpawnEffect(p, 1.2f, new Color(0.9f, 0.88f, 0.8f));
                        Area.HurtArea(p, 17, dmg * 1.1f);
                    }, tint);
                }
                break;
            case (EnemyKind.Treant, 0):
                // Root Lash: roots erupt one after another in a line at you.
                _wbT = T(0.6f);
                for (int k = 1; k <= 7; k++)
                {
                    var p = Position + dir * (20 * k);
                    Area.Telegraph(p, 13, _wbT + k * 0.07f, () =>
                    {
                        if (Dead || !IsInstanceValid(this)) return;
                        Area.SpawnEffect(p, 0.9f, new Color(0.6f, 0.45f, 0.25f));
                        Area.HurtArea(p, 13, dmg * 1.2f);
                    }, tint);
                }
                break;
            case (EnemyKind.Treant, 1):
                // Entangle: roots close round where you stand and bind you.
                _wbT = T(0.9f);
                Area.Telegraph(at, 30, _wbT, () =>
                {
                    if (Dead || !IsInstanceValid(this)) return;
                    Area.SpawnEffect(at, 2f, tint);
                    Area.HurtArea(at, 30, dmg * 1.1f);
                    if (Area.Player.Position.DistanceTo(at) < 34) Area.Player.Slow(0.4f, 2.2f);
                }, tint);
                break;
            case (EnemyKind.Kraken, 0):
            {
                // Tentacle Slam: down a lane at you, and at the two nearest shadows.
                _wbT = T(0.8f);
                var targets = new List<Vector2> { at };
                targets.AddRange(Area.Minions.Where(m => m.Position.DistanceTo(Position) < 220).OrderBy(m => m.Position.DistanceTo(Position)).Take(2).Select(m => m.Position));
                foreach (var tgt in targets)
                {
                    var lane = (tgt - Position).Normalized();
                    float len = Mathf.Min(200, Position.DistanceTo(tgt) + 20);
                    for (int k = 1; k * 18 <= len; k++)
                    {
                        var p = Position + lane * (18 * k);
                        Area.Telegraph(p, 12, _wbT + k * 0.03f, () =>
                        {
                            if (Dead || !IsInstanceValid(this)) return;
                            Area.SpawnEffect(p, 0.9f, tint);
                            Area.HurtArea(p, 12, dmg * 1.3f);
                        }, tint);
                    }
                }
                break;
            }
            case (EnemyKind.Kraken, 2):
                // Undertow: a whirl at your feet that drags you towards the kraken.
                _wbT = T(1.0f);
                var self = this;
                Area.Telegraph(at, 28, _wbT, () =>
                {
                    if (Dead || !IsInstanceValid(self)) return;
                    Area.SpawnEffect(at, 1.8f, tint);
                    Area.HurtArea(at, 28, dmg * 1.1f);
                    var pl = Area.Player;
                    if (pl.Position.DistanceTo(at) < 32)
                    {
                        var pull = (self.Position - pl.Position).Normalized();
                        for (int k = 0; k < 5; k++)
                        {
                            var next = pl.Position + pull * 8;
                            if (!Area.Walkable(Area.ToTile(next))) break;
                            pl.Position = next;
                        }
                    }
                }, tint);
                break;
            default:
                // Ink Spray, Saplings, Drowned Crew: a plain wind-up; they happen in WorldFire.
                _wbT = T(0.7f);
                break;
        }
    }

    void WorldFire(int i, float dist, Vector2 dir)
    {
        var tint = WorldTint;
        switch (Kind, i)
        {
            case (_, 9):
                Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -14)).Round(), Dir = _lungeDir, Radius = Radius + 14, Tint = tint });
                Area.HurtArea(Position + _lungeDir * 16, Radius, Damage, player: false);
                if (_target != null && IsInstanceValid(_target) && Position.DistanceTo(_target.Position) < Radius + Def.Reach + 4) HitTarget(Damage);
                break;
            case (EnemyKind.Kraken, 1):
                if (_target == null || !IsInstanceValid(_target)) break;
                var aim = Lead(_target, 140).Normalized();
                for (int k = -3; k <= 3; k++)
                    Area.SpawnProjectile(Position + new Vector2(0, -10), aim.Rotated(k * 0.16f) * 140, Damage * 0.7f, false, sprite: "hexbolt", glow: new Color(0.25f, 0.2f, 0.45f));
                break;
            case (EnemyKind.Treant, 3):
            case (EnemyKind.Kraken, 3):
                for (int k = 0; k < 3; k++)
                {
                    var at = Area.RandomWalkableNear(Position, 24, 70);
                    var add = Area.SpawnEnemy(Kind == EnemyKind.Treant ? EnemyKind.Sporeling : EnemyKind.Skeleton, at, Math.Max(1, Level - 3));
                    if (_target != null && IsInstanceValid(_target)) add.Alert(_target, _target.Position);
                    Area.SpawnEffect(at, 1f, tint);
                }
                break;
        }
    }
}
