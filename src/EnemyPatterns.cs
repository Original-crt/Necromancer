using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Every creature hits faster (shorter wind-ups and telegraphs, Balance EnemyWindup / EnemyTell) and
/// fights in harder-to-dodge patterns (double lunges, fans, chained strikes).
/// </summary>
public partial class Enemy
{
    /// <summary>Follow-up attacks left in the current pattern (a second lunge, a second leap...).</summary>
    int _chainLeft;
    bool _wasPhased;

    /// <summary>A special move's telegraph, scaled by EnemyTell.</summary>
    static float T(float seconds) => seconds * Balance.C.EnemyTell;

    /// <summary>How many extra lunges a lunging creature makes in one attack.</summary>
    int LungeChain => Kind is EnemyKind.Wolf or EnemyKind.Spider or EnemyKind.Scarab or EnemyKind.Bandit ? 1 : 0;

    /// <summary>After a lunge, charge or dive: the next one in the pattern, re-aimed. True when one started.</summary>
    bool ChainNext(bool charge)
    {
        // A badly hurt creature breaks off instead (see Regroup).
        if (_chainLeft <= 0 || !TargetVisible || (CanRegroup && !_regrouped && Hp < MaxHp * 0.3f)) { _chainLeft = 0; return false; }
        _chainLeft--;
        SpecialMoves++;
        _mode = Mode.Windup;
        _modeTime = T(charge ? 0.3f : 0.16f);
        _lungeDir = Lead(_target, charge ? 999 : 160).Normalized();
        _lungeHit = false;
        if (charge) _special = Special.Charge;
        return true;
    }

    /// <summary>The slime's leap: a ring marks where it lands, then it splashes down and sprays globs.</summary>
    bool StartLeap(float windup)
    {
        _special = Special.Leap;
        _leapAt = _target.Position;
        float travel = Position.DistanceTo(_leapAt) / (Def.Speed * _speedScale * 4.5f);
        var at = _leapAt;
        float dmg = Damage * 1.4f;
        var area = Area;
        Area.Telegraph(at, 16, windup + travel, () =>
        {
            if (Dead || !IsInstanceValid(this)) return;
            area.SpawnEffect(at, 1f, new Color(0.5f, 1f, 0.5f));
            area.HurtArea(at, 16, dmg);
            for (int k = 0; k < 6; k++)
                area.SpawnProjectile(at + new Vector2(0, -4), Vector2.FromAngle(k * Mathf.Tau / 6 + _anim) * 75, dmg * 0.35f, false, glow: new Color(0.5f, 1f, 0.5f)).Life = 0.7f;
        });
        return Begin(windup, (at - Position).Normalized());
    }

    /// <summary>The extra moves, tried before a creature's older patterns. True when one started.</summary>
    bool TryPatternMove(float dist, bool clear)
    {
        switch (Kind)
        {
            case EnemyKind.Spider when dist > 50 && dist < 140 && clear && _shootTimer <= 0:
            {
                // Web spit: a ring where you stand; caught in it, you are bound.
                _shootTimer = 4f;
                var at = _target.Position + (_target is CharacterBody2D b ? b.Velocity * 0.3f : Vector2.Zero);
                float dmg = Damage * 0.6f;
                Area.SpawnProjectile(Position + new Vector2(0, -6), (at - Position).Normalized() * 160, 0, false, sprite: "spore", glow: new Color(0.9f, 0.9f, 0.85f)).Life = Mathf.Min(0.9f, Position.DistanceTo(at) / 160f);
                Area.Telegraph(at, 15, T(0.6f), () =>
                {
                    if (Dead || !IsInstanceValid(this)) return;
                    Area.SpawnEffect(at, 1.1f, new Color(0.9f, 0.9f, 0.85f));
                    Area.HurtArea(at, 15, dmg);
                    if (Area.Player.Position.DistanceTo(at) < 19) Area.Player.Slow(0.45f, 1.6f);
                }, new Color(0.9f, 0.9f, 0.85f));
                return Begin(T(0.3f), (at - Position).Normalized());
            }
            case EnemyKind.Yeti when dist > 50 && dist < 140 && clear && _shootTimer <= 0:
                // A snowball from range.
                _shootTimer = 3.5f;
                _special = Special.Knife;
                return Begin(T(0.4f), Lead(_target, 150).Normalized());
            case EnemyKind.Slime when dist > 26 && dist < 85 && clear && Area.Rng.NextDouble() < 0.6:
                _chainLeft = 1;   // it leaps twice
                return StartLeap(T(0.55f));
        }
        return false;
    }

    /// <summary>A ghost that has just faded back in reappears behind its prey and strikes.</summary>
    bool GhostAmbush()
    {
        bool was = _wasPhased;
        _wasPhased = _phase > 0;
        if (!was || _phase > 0 || !TargetVisible || _mode == Mode.Windup) return false;
        float d = Position.DistanceTo(_target.Position);
        if (d > 160) return false;
        var away = d > 0.1f ? (_target.Position - Position) / d : Vector2.Right;
        Area.SpawnEffect(Position, 1.2f, new Color(0.7f, 0.85f, 1f));
        Position = _target.Position + away * 15;
        Area.SpawnEffect(Position, 1.2f, new Color(0.7f, 0.85f, 1f));
        SpecialMoves++;
        _attackTimer = Def.Cooldown;
        _mode = Mode.Windup;
        _modeTime = T(0.35f);
        _lungeDir = -away;
        return true;
    }

    /// <summary>A knight's cleave after its shield bash: a wide arc in front, marked on the ground.</summary>
    void KnightCleave()
    {
        var dir = TargetVisible ? Lead(_target, 999).Normalized() : _lungeDir;
        var at = Position + dir * 14;
        float dmg = Damage * 1.6f;
        Area.Telegraph(at, 17, T(0.45f), () =>
        {
            if (Dead || !IsInstanceValid(this)) return;
            Area.Entities.AddChild(new SlashFx { Position = (at + new Vector2(0, -6)).Round(), Dir = dir, Radius = 18 });
            Area.HurtArea(at, 17, dmg);
        });
        _special = Special.Chop;
        Begin(T(0.45f), dir);
    }

    /// <summary>A volley from a ranged creature: a fan of five every third shot, otherwise a quick double shot.</summary>
    void Volley(Vector2 aim, float speed)
    {
        bool fan = ++_shots % 3 == 0;
        if (fan)
        {
            SpecialMoves++;
            for (int i = -2; i <= 2; i++)
                Area.SpawnProjectile(Position + new Vector2(0, -6), aim.Rotated(i * 0.2f) * speed, Damage, false, sprite: ShotSprite);
            return;
        }
        Area.SpawnProjectile(Position + new Vector2(0, -6), aim * speed, Damage, false, sprite: ShotSprite);
        GetTree().CreateTimer(0.14f).Timeout += () =>
        {
            if (Dead || !IsInstanceValid(this) || _target == null || !IsInstanceValid(_target)) return;
            // The second shot leads harder: it goes where you are dodging to.
            var lead = (Lead(_target, speed * 0.7f)).Normalized();
            Area.SpawnProjectile(Position + new Vector2(0, -6), lead * speed, Damage * 0.8f, false, sprite: ShotSprite);
        };
    }
}
