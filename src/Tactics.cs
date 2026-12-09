using System;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Group tactics for monsters, the living and your shades.
/// </summary>
public partial class Enemy
{
    float _flank = 2, _retreatT;
    bool _regrouped;
    /// <summary>Autotest: falling back to its friends right now.</summary>
    public bool Regrouping => _retreatT > 0;

    /// <summary>Creatures with the sense to fall back: not the mindless, the swarms, bosses or heroes.</summary>
    bool CanRegroup => Kind is EnemyKind.Bandit or EnemyKind.Wolf or EnemyKind.Spider or EnemyKind.Archer or EnemyKind.Guard
        or EnemyKind.Swordsman or EnemyKind.Shieldbearer or EnemyKind.Knight or EnemyKind.Yeti or EnemyKind.Mummy
        or EnemyKind.FrostImp or EnemyKind.FireImp or EnemyKind.Cultist or EnemyKind.Myconid or EnemyKind.SkelArcher;

    /// <summary>Closes in on the target from its own side (its flank), so a pack surrounds you.</summary>
    Vector2 Approach(float dt, float dist)
    {
        if (_flank > 1.5f) _flank = (float)Area.Rng.NextDouble() * 2 - 1;
        if (TargetVisible && dist > Radius + Def.Reach + 4 && dist < 90)
        {
            var from = (Position - _target.Position).Normalized();
            // The more friends already pressing the same target, the wider this one swings round.
            int crowd = 0;
            foreach (var o in Area.Enemies)
                if (o != this && !o.Dead && o.Target == _target && o.Position.DistanceTo(_target.Position) < dist + 10) crowd++;
            float swing = Mathf.Clamp(0.35f * crowd, 0, 1.3f) * _flank;
            var spot = _target.Position + from.Rotated(swing) * (Radius + Def.Reach + 2);
            if (crowd > 0 && Area.Walkable(Area.ToTile(spot))) return _brain.Toward(spot, dt);
        }
        return _brain.Toward(Goal, dt);
    }

    /// <summary>Starts a fall-back when it is badly hurt (once per life). Returns the move while it lasts, or null.</summary>
    Vector2? Regroup(float dt)
    {
        if (_retreatT <= 0)
        {
            if (_regrouped || !CanRegroup || _target == null || Hp > MaxHp * 0.3f || Stationed || Area.Peaceful(this)) return null;
            _regrouped = true;
            _retreatT = 2.2f;
            _mode = Mode.Chase;
            SpecialMoves++;
            // It shouts for help: friends nearby join the fight.
            foreach (var o in Area.Enemies)
                if (o != this && !o.Dead && !o.Aggro && !Area.Peaceful(o) && o.Position.DistanceTo(Position) < 150) o.Alert(_target, _target.Position);
        }
        _retreatT -= dt;
        if (!IsInstanceValid(_target)) { _retreatT = 0; return null; }
        // Toward the nearest friend behind it (away from the threat) that isn't hurt too, else straight away.
        Enemy friend = null;
        float best = 170;
        foreach (var o in Area.Enemies)
        {
            if (o == this || o.Dead || o.Hp < o.MaxHp * 0.5f) continue;
            float d = o.Position.DistanceTo(Position);
            if (d < best && (o.Position - Position).Dot(Position - _target.Position) > 0) { best = d; friend = o; }   // only friends further back, away from the threat
        }
        var away = (Position - _target.Position).Normalized();
        Vector2 goal = friend != null && best > 18 ? friend.Position + (friend.Position - _target.Position).Normalized() * 16 : Position + away * 40;
        if (!Area.Walkable(Area.ToTile(goal))) goal = Home;
        return _brain.Toward(goal, dt);
    }

    /// <summary>How attractive a target is (lower is better): the necromancer when unguarded, shades about to fall.</summary>
    float TargetScore(Node2D t, float dist)
    {
        if (t is Player p)
        {
            bool guarded = Area.Minions.Any(m => !m.Dead && m.Position.DistanceTo(p.Position) < 40);
            return dist * (guarded ? 1f : 0.6f);
        }
        if (t is Minion m2) return dist * (0.65f + 0.35f * Mathf.Clamp(m2.Hp / Mathf.Max(1, m2.MaxHp), 0, 1));
        return dist;
    }
}

public partial class Minion
{
    float _fallBackT, _fallBackCd;
    /// <summary>Autotest: falling back to the necromancer to recover.</summary>
    public bool FallingBack => _fallBackT > 0;

    /// <summary>A badly hurt shade breaks off for a moment and falls back behind you (not bosses or summoned allies).</summary>
    Vector2? FallBack(float dt, Enemy foe)
    {
        _fallBackCd -= dt;
        if (_fallBackT <= 0)
        {
            if (foe == null || Mega || Summoner != null || _fallBackCd > 0 || Hp > MaxHp * 0.25f || foe.Position.DistanceTo(Position) > 60) return null;
            _fallBackT = 2.5f;
            _fallBackCd = 12f;
        }
        _fallBackT -= dt;
        var player = Area.Player;
        if (player == null || foe == null || !IsInstanceValid(foe)) { _fallBackT = 0; return null; }
        var behind = player.Position + (player.Position - foe.Position).Normalized() * 22;
        if (!Area.Walkable(Area.ToTile(behind))) behind = player.Position;
        return Position.DistanceTo(behind) > 6 ? _brain.Toward(behind, dt) : Vector2.Zero;
    }

    /// <summary>Shades fight as a team: a foe their friends are already on, or one that's nearly dead, comes first.</summary>
    float FoeScore(Enemy e, float d)
    {
        float score = d * (0.6f + 0.4f * Mathf.Clamp(e.Hp / Mathf.Max(1, e.MaxHp), 0, 1));
        int friends = 0;
        foreach (var m in Area.Minions)
            if (m != this && !m.Dead && m._foe == e) friends++;
        if (friends > 0) score *= friends >= 4 ? 0.9f : 0.75f;   // join in, but don't all pile on one
        if (Ranged && e.Def.Ranged) score *= 0.8f;                 // shooters pick off the enemy's shooters
        return score;
    }

    /// <summary>Melee shades spread round their foe instead of crowding one side.</summary>
    Vector2 Surround(Enemy enemy, float dt, float reach)
    {
        int crowd = 0, rank = 0;
        foreach (var m in Area.Minions)
        {
            if (m == this || m.Dead || m._foe != enemy || m.Ranged) continue;
            crowd++;
            if (m.GetInstanceId() < GetInstanceId()) rank++;
        }
        if (crowd == 0 || Position.DistanceTo(enemy.Position) > 70) return _brain.Toward(enemy.Position, dt);
        var from = (Area.Player.Position - enemy.Position).Normalized();
        if (from == Vector2.Zero) from = Vector2.Right;
        // Neighbours stand about 50 degrees apart: a pair stays shoulder to shoulder, a crowd closes the ring.
        float ang = (rank - crowd / 2f) * Mathf.Min(Mathf.Tau / (crowd + 1), 0.9f);
        var spot = enemy.Position + from.Rotated(ang) * (reach - 3);
        return Area.Walkable(Area.ToTile(spot)) ? _brain.Toward(spot, dt) : _brain.Toward(enemy.Position, dt);
    }
}
