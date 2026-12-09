using System;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// A dungeon boss: name, sprite, what it summons, what its shade shoots, and its own stats (multipliers on the
/// base boss's HP, damage and speed, and its armour). Its moves are in BossAi.cs.
/// </summary>
public record BossVariant(DungeonStyle Style, string Name, string Sprite, EnemyKind Summon, int Count, string Shot,
    float HpMult = 1, float DmgMult = 1, float SpeedMult = 1, float Armor = 0.2f);

public static class Bosses
{
    public static readonly BossVariant[] All =
    {
        new(DungeonStyle.Catacomb, "The Bone Warden", "boss", EnemyKind.Skeleton, 2, null, 1f, 1f, 1f, 0.2f),
        new(DungeonStyle.Cave, "The Brood Mother", "boss_spider", EnemyKind.Spider, 2, null, 0.85f, 0.9f, 1.4f, 0.1f),
        new(DungeonStyle.Ruins, "The Drowned Chief", "boss_chief", EnemyKind.Bandit, 2, null, 1.15f, 1.1f, 0.9f, 0.15f),
        new(DungeonStyle.IceCave, "The Rime Tyrant", "boss_yeti", EnemyKind.FrostImp, 2, "iceshard", 1.4f, 1.15f, 0.8f, 0.25f),
        new(DungeonStyle.Pyramid, "The Sand Pharaoh", "boss_pharaoh", EnemyKind.Scarab, 4, "stone", 1f, 1f, 0.9f, 0.15f),
        new(DungeonStyle.Forge, "The Cinder Lord", "boss_cinder", EnemyKind.FireImp, 2, "fireball", 1.5f, 1.25f, 0.75f, 0.3f),
        new(DungeonStyle.Fungal, "The Mycelium Mother", "boss_myco", EnemyKind.Sporeling, 3, "spore", 1.2f, 0.85f, 0.7f, 0.1f),
        new(DungeonStyle.Clockwork, "The Brass Colossus", "boss_engine", EnemyKind.Sentry, 1, "stone", 1.6f, 1.2f, 0.65f, 0.4f),
        new(DungeonStyle.Abbey, "The Hollow Abbot", "boss_abbot", EnemyKind.Ghost, 2, "hexbolt", 0.9f, 1.1f, 1f, 0.1f),
    };

    public static BossVariant Of(DungeonStyle? s) => All.FirstOrDefault(b => b.Style == (s ?? DungeonStyle.Catacomb)) ?? All[0];

    /// <summary>The variant a boss's shade came from (its name starts with the boss's name), or the Bone Warden.</summary>
    public static BossVariant ForShade(string name) => All.FirstOrDefault(b => name != null && name.StartsWith(b.Name)) ?? All[0];
}

/// <summary>
/// The dungeon dwellers' moves. Every move is telegraphed (a red flash, a ring or a lane on the ground).
/// </summary>
public partial class Enemy
{
    public bool IsCaster => Kind is EnemyKind.Myconid or EnemyKind.Cultist;
    public bool IsGhost => Kind == EnemyKind.Ghost;
    /// <summary>A ghost mid-phase: blows pass through it.</summary>
    public bool Intangible => IsGhost && _phase > 0;

    float _phase, _phaseTimer = 3f, _signatureTimer = 6f;
    int _burstLeft;

    /// <summary>What a ranged creature shoots.</summary>
    string ShotSprite => Kind switch
    {
        EnemyKind.FrostImp => "iceshard",
        EnemyKind.FireImp => "fireball",
        EnemyKind.SkelArcher or EnemyKind.Archer => "arrow",
        _ => null,
    };

    float ShotSpeed => Kind switch { EnemyKind.Archer => 175, EnemyKind.FireImp => 120, EnemyKind.FrostImp => 140, _ => 150 };

    /// <summary>Sentries: bolted to the floor, they turn and fire a burst of four bolts.</summary>
    Vector2 SentryAi(float dt)
    {
        _mode = Mode.Chase;
        if (!TargetVisible) return Vector2.Zero;
        if (_burstLeft > 0 && _shootTimer <= 0)
        {
            _burstLeft--;
            _shootTimer = _burstLeft > 0 ? 0.11f : Def.Cooldown;
            // A burst of six that sweeps across you
            Area.SpawnProjectile(Position + new Vector2(0, -8), Lead(_target, 170).Normalized().Rotated((_burstLeft - 2.5f) * 0.1f) * 170, Damage, false);
            if (_burstLeft == 0) SpecialMoves++;
        }
        else if (_burstLeft == 0 && _shootTimer <= 0)
        {
            _mode = Mode.Windup;
            _modeTime = Def.Windup;
            _burstLeft = 6;
            _shootTimer = Def.Windup;
        }
        return Vector2.Zero;
    }

    /// <summary>Myconids and cultists keep their distance and cast at where you stand (a ring warns you).</summary>
    Vector2 CasterAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        var dir = dist > 0.01f ? to / dist : Vector2.Zero;
        if (_mode == Mode.Windup) { if (_modeTime > 0) return Vector2.Zero; _mode = Mode.Chase; }
        _mode = Mode.Chase;
        if (!TargetVisible) return _brain.Toward(_lastSeen, dt);
        if (_shootTimer <= 0 && dist < Def.Sight * 0.85f)
        {
            _shootTimer = Def.Cooldown * (0.85f + (float)Area.Rng.NextDouble() * 0.3f);
            _mode = Mode.Windup;
            _modeTime = Def.Windup;
            SpecialMoves++;
            var vel = _target is CharacterBody2D b ? b.Velocity : Vector2.Zero;
            bool spores = Kind == EnemyKind.Myconid;
            float r = spores ? 20 : 18, dmg = Damage * (spores ? 1.2f : 1.5f);
            var col = spores ? new Color(0.5f, 0.9f, 0.3f) : new Color(0.85f, 0.15f, 0.45f);
            // Myconids lob a cluster of three clouds; cultists cast a chain of three circles down your path.
            for (int k = 0; k < 3; k++)
            {
                var at = spores
                    ? _target.Position + vel * 0.4f + (k == 0 ? Vector2.Zero : Vector2.FromAngle(_anim + k * 2.1f) * 26)
                    : _target.Position + vel * (0.2f + k * 0.3f);
                float delay = T(spores ? 1.0f : 0.8f + k * 0.25f);
                if (spores && Area.SpawnProjectile(Position + new Vector2(0, -8), (at - Position).Normalized() * 100, 0, false, sprite: "spore") is { } puff)
                    puff.Life = Mathf.Min(1.2f, Position.DistanceTo(at) / 100f);
                Area.Telegraph(at, r, delay, () =>
                {
                    if (Dead && !spores) return;
                    Area.SpawnEffect(at, r / 14f, col);
                    Area.HurtArea(at, r, dmg);
                    if (!spores && Area.Player != null && Area.Player.Position.DistanceTo(at) < r + 4) Area.Player.Slow(0.6f, 1.2f);
                }, col);
            }
            return Vector2.Zero;
        }
        _strafeTimer -= dt;
        if (_strafeTimer <= 0) { _strafeTimer = 1f + (float)Area.Rng.NextDouble() * 1.2f; _strafe = -_strafe; }
        if (dist > 140) return _brain.Toward(_target.Position, dt);
        Vector2 want = dist < 80 ? -dir + dir.Orthogonal() * _strafe * 0.5f : dir.Orthogonal() * _strafe;
        want = want.Normalized();
        if (!Nav.WalkLine(Area, Position, Position + want * 14)) { _strafe = -_strafe; want = dir.Orthogonal() * _strafe; }
        return want * 0.7f;
    }

    /// <summary>Ghosts float straight at their prey through walls, and now and then fade out of reach.</summary>
    Vector2 GhostAi(float dt)
    {
        _phaseTimer -= dt;
        _phase -= dt;
        if (_phaseTimer <= 0 && _mode != Mode.Windup)
        {
            _phaseTimer = 4f + (float)Area.Rng.NextDouble() * 2f;
            _phase = 1.2f;
            SpecialMoves++;
        }
        if (GhostAmbush()) return Vector2.Zero;   // back out of the mist, behind you
        var to = Goal - Position;
        float dist = to.Length();
        if (_mode == Mode.Windup)
        {
            if (_modeTime > 0) return Vector2.Zero;
            Swing(dist, Damage);
            _mode = Mode.Recover;
            _modeTime = 0.4f;
            return Vector2.Zero;
        }
        if (_mode == Mode.Recover && _modeTime > 0) return Vector2.Zero;
        _mode = Mode.Chase;
        if (_phase <= 0 && dist < Radius + Def.Reach && _attackTimer <= 0)
        {
            _attackTimer = Def.Cooldown;
            _mode = Mode.Windup;
            _modeTime = Def.Windup;
            _lungeDir = to.Normalized();
            return Vector2.Zero;
        }
        var wob = new Vector2(Mathf.Sin(_anim * 3), Mathf.Cos(_anim * 2.3f)) * 0.3f;
        return dist > Radius + Def.Reach - 2 ? (to / dist + wob).Normalized() : Vector2.Zero;
    }

    /// <summary>The new dwellers' patterned attacks (called from TryStartSpecial).</summary>
    bool TryNewSpecial(float dist, bool clear)
    {
        switch (Kind)
        {
            case EnemyKind.Yeti when dist < Radius + Def.Reach + 10 && _swings % 3 == 2:
            case EnemyKind.MagmaGolem when dist < Radius + Def.Reach + 10 && _swings % 2 == 1:
            {
                // Ground slam: a ring around it, then everything inside takes a beating.
                _special = Special.Slam;
                _swings++;
                float r = Kind == EnemyKind.Yeti ? 28 : 24, dmg = Damage * 1.5f;
                var col = Kind == EnemyKind.Yeti ? new Color(0.6f, 0.85f, 1f) : new Color(1f, 0.45f, 0.1f);
                Area.Telegraph(Position, r, T(0.65f), () =>
                {
                    if (Dead) return;
                    Area.SpawnEffect(Position, r / 14f, col);
                    Area.Game.Hud.Shake();
                    Area.HurtArea(Position, r, dmg);
                    if (Kind == EnemyKind.Yeti && Area.Player.Position.DistanceTo(Position) < r + 4) Area.Player.Slow(0.5f, 1.5f);
                    if (Kind == EnemyKind.Yeti)   // the slam throws ice shards
                        for (int k = 0; k < 6; k++)
                            Area.SpawnProjectile(Position + new Vector2(0, -8), Vector2.FromAngle(k * Mathf.Tau / 6 + _anim) * 90, Damage * 0.6f, false, sprite: "iceshard");
                    else   // the magma golem's slam leaves an aftershock ring further out
                    {
                        var at = Position;
                        Area.Telegraph(at, 40, T(0.55f), () =>
                        {
                            if (Dead || !IsInstanceValid(this)) return;
                            Area.SpawnEffect(at, 2.6f, col);
                            Area.HurtArea(at, 40, dmg * 0.7f);
                        }, col);
                    }
                }, col);
                return Begin(T(0.65f), Lead(_target, 999).Normalized());
            }
            case EnemyKind.Mummy when dist > 26 && dist < 90 && clear && _shootTimer <= 0:
            {
                // Bandage lash: a lane toward you; caught in it, you are hurt and bound (slowed).
                _special = Special.Wrap;
                _shootTimer = 4f;
                var aim = Lead(_target, 999).Normalized();
                var from = Position;
                float dmg = Damage * 0.9f;
                foreach (float ang in new[] { -0.35f, 0f, 0.35f })   // three bandages in a fan
                {
                    var dir = aim.Rotated(ang);
                    var lane = Area.Telegraph(from, 7, T(0.6f), () =>
                    {
                        if (Dead) return;
                        var p = Area.Player;
                        var rel = p.Position - from;
                        float along = rel.Dot(dir);
                        if (along > 0 && along < 96 && Mathf.Abs(rel.Cross(dir)) < 10) { p.Hurt(dmg); p.Slow(0.45f, 2f); }
                        foreach (var m in Area.Minions.ToArray())
                        {
                            var mr = m.Position - from;
                            float ma = mr.Dot(dir);
                            if (ma > 0 && ma < 96 && Mathf.Abs(mr.Cross(dir)) < 10) m.Hurt(dmg);
                        }
                    }, new Color(0.85f, 0.8f, 0.6f));
                    lane.Line = dir * 96;
                }
                return Begin(T(0.6f), aim);
            }
            case EnemyKind.Automaton when dist > 36 && dist < 120 && clear && _shootTimer <= 0:
                // Wind-up, then a straight-line charge.
                _special = Special.Charge;
                _shootTimer = 4.5f;
                _chainLeft = 1;   // it charges twice
                return Begin(T(0.5f), Lead(_target, 999).Normalized());
            case EnemyKind.Knight when dist > 10 && dist < 44 && clear && _swings % 3 == 2:
                _special = Special.Bash;
                _swings++;
                return Begin(T(0.3f), Lead(_target, 999).Normalized());
            case EnemyKind.Sporeling when dist < 22:
            {
                // It swells and bursts: get clear of the ring.
                _special = Special.Burst;
                var at = Position;
                float dmg = Damage;
                Area.Telegraph(at, 26, T(0.6f), () =>
                {
                    if (Dead || !IsInstanceValid(this)) return;
                    Area.DamageEnemy(this, 99999, DmgSource.Explosion);   // the burst itself is its death (see OnKilled)
                }, new Color(0.5f, 0.9f, 0.3f));
                return Begin(T(0.7f), Vector2.Zero);
            }
        }
        return false;
    }

    /// <summary>Last gasps: a magma golem erupts, a sporeling (or the Mycelium Mother's spawn) bursts.</summary>
    public void OnKilled()
    {
        switch (Kind)
        {
            case EnemyKind.MagmaGolem:
            {
                var at = Position;
                float dmg = Damage * 1.4f;
                var area = Area;
                area.Telegraph(at, 26, T(0.8f), () =>
                {
                    area.SpawnEffect(at, 2f, new Color(1f, 0.5f, 0.1f));
                    area.HurtArea(at, 26, dmg);
                }, new Color(1f, 0.45f, 0.1f));
                break;
            }
            case EnemyKind.Sporeling:
                Area.SpawnEffect(Position, 1.8f, new Color(0.5f, 0.9f, 0.3f));
                Area.HurtArea(Position, 26, Damage * 1.3f);
                break;
        }
    }
}
