using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Shades keep the moves of the creature they were, turned on your enemies.
/// Summoned allies are one-life shadows that fade after a while and never take a place in your legion.
/// </summary>
public partial class Minion
{
    /// <summary>A temporary ally called by another shade: fades when this runs out (0 = not summoned).</summary>
    public float Lifetime;
    public Minion Summoner;
    /// <summary>Autotest: how many signature moves this shade has used.</summary>
    public int AbilityUses;

    float _moveTimer = 1.5f, _slamTimer = 3f, _thirdTimer = 4f;
    float _windT;
    System.Action _windThen;
    bool _dashPierce;
    readonly System.Collections.Generic.HashSet<Enemy> _pierced = new();
    static readonly Color Gold = new(1f, 0.82f, 0.3f);
    int _swings, _shots;
    float _dashTime, _dashMult;
    Vector2 _dashDir;
    float _dashDmg;
    bool _dashHit;

    static readonly Color Violet = new(0.7f, 0.45f, 1f);

    /// <summary>Hurts every hostile creature in a circle.</summary>
    void HitArea(Vector2 at, float radius, float dmg)
    {
        foreach (var o in Area.Enemies.ToArray())
            if (!o.Dead && !Area.Peaceful(o) && o.Position.DistanceTo(at) <= radius + o.Radius)
                Area.DamageEnemy(o, dmg, DmgSource.Minion, this);
    }

    /// <summary>A hero's charge: through every foe on a line of this length.</summary>
    public int Charges;   // autotest

    void Charge(Vector2 dir, float reach, float mult, float dmg)
    {
        Charges++;
        Dash(dir, reach / (_speed * mult), mult, dmg);
        _dashPierce = true;
        _pierced.Clear();
    }

    /// <summary>How far a charge can run along dir before a wall stops it (up to max).</summary>
    float ClearRun(Vector2 dir, float max)
    {
        float d = 0;
        while (d < max && Nav.WalkLine(Area, Position, Position + dir * (d + 10), 6)) d += 10;
        return d;
    }

    /// <summary>The hero's wind-up, minus the gold warning marker: stands still, then strikes.</summary>
    void Windup(float t, System.Action then)
    {
        _windT = t;
        _windThen = then;
        AbilityUses++;
    }

    void Dash(Vector2 dir, float time, float mult, float dmg)
    {
        _dashPierce = false;
        _dashDir = dir;
        _dashTime = time;
        _dashMult = mult;
        _dashDmg = dmg;
        _dashHit = false;
        AbilityUses++;
    }

    /// <summary>During a dash: moves fast along a line and strikes the first foe it meets. True while dashing.</summary>
    bool Dashing(float dt, Enemy foe, out Vector2 move)
    {
        move = Vector2.Zero;
        if (_dashTime <= 0) return false;
        _dashTime -= dt;
        move = _dashDir * _dashMult;
        if (_dashPierce)
        {
            // A charge cuts through everything along its line, as the hero's does.
            foreach (var o in Area.Enemies.ToArray())
                if (!o.Dead && !Area.Peaceful(o) && !_pierced.Contains(o) && o.Position.DistanceTo(Position) < o.Radius + 12)
                {
                    _pierced.Add(o);
                    Strike(o, _dashDmg);
                }
            return true;
        }
        if (!_dashHit && foe != null && !foe.Dead && foe.Position.DistanceTo(Position) < foe.Radius + 9)
        {
            _dashHit = true;
            Strike(foe, _dashDmg);
        }
        return true;
    }

    /// <summary>Count of living summons this shade has called.</summary>
    int Summons => Area.Minions.Count(m => m.Summoner == this && !m.Dead);

    void Summon(EnemyKind kind, int n)
    {
        for (int i = 0; i < n; i++)
        {
            // Tile centres can repeat: a small scatter keeps two summons from standing exactly on top of each other.
            var at = Area.RandomWalkableNear(Position, 16, 34) + new Vector2(Area.Rng.Next(-5, 6), Area.Rng.Next(-4, 5));
            var m = Area.RaiseRisen(kind, Level, at, summoned: true);
            m.Lifetime = B.SummonLife;
            m.Summoner = this;
            m.Slot = null;
        }
        AbilityUses++;
    }

    /// <summary>The signature moves. Returns true when a move took this frame's action.</summary>
    bool TryAbility(Enemy enemy, float dist, Vector2 dir, bool clear, float dmg, float haste, float dt)
    {
        _moveTimer -= dt * haste;
        _slamTimer -= dt * haste;
        _thirdTimer -= dt * haste;
        if (_windT > 0)
        {
            Face(enemy.Position.X - Position.X);
            if ((_windT -= dt * haste) > 0) return true;
            var then = _windThen;
            _windThen = null;
            then?.Invoke();
            return true;
        }
        if (Lifetime > 0 && ShadowOf is EnemyKind.Boss or EnemyKind.Champion) return false;   // summons never summon
        switch (ShadowOf)
        {
            case EnemyKind.Slime when _moveTimer <= 0 && dist < 85 && clear:
            {
                // Leap and splash down on everything around the landing spot.
                _moveTimer = 3f;
                var at = enemy.Position;
                float hop = Mathf.Clamp(dist / (_speed * 4f), 0.12f, 0.5f);
                Dash(dir, hop, 4f, 0);
                _dashHit = true;
                GetTree().CreateTimer(hop).Timeout += () =>
                {
                    if (Dead || !IsInstanceValid(this)) return;
                    Area.SpawnEffect(at, 1f, new Color(0.6f, 0.4f, 1f));
                    HitArea(at, 18, dmg * 1.4f);
                };
                return true;
            }
            case EnemyKind.Wolf or EnemyKind.Spider or EnemyKind.Scarab when _moveTimer <= 0 && dist < 70 && clear:
                // Pounce: a quick lunge through the foe.
                _moveTimer = 2.6f;
                Dash(dir, 0.28f, 3.6f, dmg * 1.5f);
                if (ShadowOf == EnemyKind.Spider) enemy.Slow(0.5f, 2f);   // a spat web clings
                return true;
            case EnemyKind.Bat when _moveTimer <= 0 && dist < 80:
                _moveTimer = 2.2f;
                Dash(dir, 0.3f, 3.2f, dmg * 1.5f);
                return true;
            case EnemyKind.Bandit when _moveTimer <= 0 && dist < 170 && clear:
                _moveTimer = 3.5f;
                AbilityUses++;
                Area.SpawnProjectile(Position + new Vector2(0, -6), Aim(enemy, 190) * 190, dmg * 0.9f, true, shadow: true, sprite: "knife", owner: this);
                return false;   // throwing doesn't stop it closing in
            case EnemyKind.Skeleton when _attackTimer <= 0 && dist < enemy.Radius + 9 && clear && ++_swings % 2 == 0:
            {
                // Overhead chop: a heavy blow that cleaves around the target.
                _attackTimer = 1.1f / haste;
                AbilityUses++;
                var at = Position + dir * 12;
                Area.Entities.AddChild(new SlashFx { Position = (at + new Vector2(0, -6)).Round(), Dir = dir, Radius = 14 });
                HitArea(at, 13, dmg * 1.5f);
                return true;
            }
            case EnemyKind.Guard when _moveTimer <= 0 && dist > 30 && dist < 110 && clear:
                // The spearman's charge, turned on your foes: through everything on the line.
                _moveTimer = 4f;
                Charge(dir, dist + 16, 3.4f, dmg * 2f);
                return true;
            case EnemyKind.Swordsman when _attackTimer <= 0 && dist < enemy.Radius + 12 && clear:
            {
                // A wide cut across everything in front of it.
                _attackTimer = 0.9f / haste;
                AbilityUses++;
                Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -6)).Round(), Dir = dir, Radius = 17 });
                HitArea(Position + dir * 8, 12, dmg);
                return true;
            }
            case EnemyKind.Shieldbearer or EnemyKind.Knight when _moveTimer <= 0 && dist > 10 && dist < 44 && clear:
                _moveTimer = 3f;
                Dash(dir, 0.22f, 3f, dmg * 1.3f);
                enemy.Slow(0.4f, 1f);   // staggered by the shield
                return true;
            case EnemyKind.Archer or EnemyKind.SkelArcher or EnemyKind.Sentry when _attackTimer <= 0 && dist < 150 && clear && ++_shots % 3 == 0:
            {
                // Every third shot is a fan of three.
                _attackTimer = 1.6f / haste;
                AbilityUses++;
                var aim = Aim(enemy, 160);
                for (int i = -1; i <= 1; i++)
                    Area.SpawnProjectile(Position + new Vector2(0, -6), aim.Rotated(i * 0.22f) * 160, dmg, true, Rank >= 5 ? 2 : 0, shadow: true, sprite: ShadowOf == EnemyKind.Sentry ? null : "arrow", owner: this);
                return true;
            }
            case EnemyKind.Ranger:
            {
                // The Ranger's set: roll clear of anything that closes in, loose volleys, call arrow rain.
                if (_thirdTimer <= 0 && dist < 50)
                {
                    _thirdTimer = 2.5f;
                    var away = -dir + dir.Orthogonal() * (Area.Rng.Next(2) * 2 - 1) * 0.6f;
                    if (!Nav.WalkLine(Area, Position, Position + away.Normalized() * 40)) away = dir.Orthogonal();
                    Dash(away.Normalized(), 0.25f, 4f, 0);
                    _dashHit = true;
                    return true;
                }
                if (_moveTimer <= 0 && dist < 170 && clear)
                {
                    _moveTimer = 4f;
                    Windup(0.45f, () =>
                    {
                        if (enemy.Dead) return;
                        int n = Level >= 10 ? 7 : 5;
                        var aim = Aim(enemy, 210);
                        for (int i = 0; i < n; i++)
                            Area.SpawnProjectile(Position + new Vector2(0, -6), aim.Rotated((i - (n - 1) / 2f) * 0.14f) * 210, dmg, true, Rank >= 5 ? 2 : 0, shadow: true, sprite: "arrow", owner: this);
                    });
                    return true;
                }
                if (_slamTimer <= 0 && dist < 170 && clear)
                {
                    _slamTimer = 6f;
                    AbilityUses++;
                    var at = enemy.Position;
                    for (int i = 0; i < 5; i++)
                    {
                        var spot = at + (i == 0 ? Vector2.Zero : Vector2.FromAngle(i * Mathf.Tau / 4 + (float)Area.Rng.NextDouble()) * 34);
                        GetTree().CreateTimer(0.9f + i * 0.08f).Timeout += () =>
                        {
                            if (Dead || !IsInstanceValid(this)) return;
                            Area.SpawnEffect(spot, 1.2f, Violet);
                            HitArea(spot, 22, dmg * 1.2f);
                        };
                    }
                    return false;
                }
                return false;
            }
            case EnemyKind.Boss:
                return BossShadeMove(enemy, dist, dir, clear, dmg, dt * haste);   // the boss's own moves (ShadowBossMoves.cs)
            case EnemyKind.Champion:
                if (_moveTimer <= 0 && Summons < B.SummonCap)
                {
                    // The Dawnblade rallies his guard, now sworn to you.
                    _moveTimer = B.SummonCooldown + 2;
                    Summon(EnemyKind.Shieldbearer, 1);
                    Summon(EnemyKind.Swordsman, 1);
                    AbilityUses--;
                    return false;
                }
                if (_slamTimer <= 0 && dist < 60)
                {
                    // Radiant nova.
                    _slamTimer = 6f;
                    Windup(0.8f, () =>
                    {
                        Area.SpawnEffect(Position, 4.6f, Violet);
                        Area.Game.Hud.Shake();
                        HitArea(Position, 76, dmg * 1.6f);
                    });
                    return true;
                }
                if (_thirdTimer <= 0 && dist < 180 && clear)
                {
                    _thirdTimer = 5f;
                    if (Area.Rng.NextDouble() < 0.5 && Nav.WalkLine(Area, Position, Position + Aim(enemy, 300) * 60, 6))
                        Windup(0.5f, () => { if (!enemy.Dead) Charge(Aim(enemy, 300), 180, 5.2f, dmg * 1.5f); });
                    else
                    {
                        // Judgment: pillars of light fall on the foe and around it.
                        AbilityUses++;
                        var at = enemy.Position;
                        for (int i = 0; i < 5; i++)
                        {
                            var spot = at + (i == 0 ? Vector2.Zero : Vector2.FromAngle((float)Area.Rng.NextDouble() * Mathf.Tau) * (float)Area.Rng.NextDouble() * 40);
                            GetTree().CreateTimer(0.8f + i * 0.14f).Timeout += () =>
                            {
                                if (Dead || !IsInstanceValid(this)) return;
                                Area.Entities.AddChild(new BeamFx { Position = spot.Round(), Modulate = Violet });
                                HitArea(spot, 20, dmg * 1.3f);
                            };
                        }
                    }
                    return true;
                }
                return false;
            case EnemyKind.Paladin:
                // The Paladin's set: shield charge, hammer slam, and a prayer that heals.
                if (_moveTimer <= 0 && Hp < MaxHp * 0.5f && _slamTimer > 1)
                {
                    _moveTimer = 15f;
                    Windup(1.2f, () =>
                    {
                        Hp = Mathf.Min(MaxHp, Hp + MaxHp * 0.35f);
                        Area.SpawnEffect(Position, 1.2f, new Color(0.9f, 0.85f, 0.6f));
                    });
                    return true;
                }
                if (_slamTimer <= 0 && dist < 50)
                {
                    _slamTimer = 6f;
                    Windup(0.6f, () =>
                    {
                        Area.SpawnEffect(Position, 2.6f, Violet);
                        Area.Game.Hud.Shake();
                        HitArea(Position, 44, dmg * 1.6f);
                    });
                    return true;
                }
                if (_thirdTimer <= 0 && dist < 160 && clear && ClearRun(Aim(enemy, 300), 150) >= 40)
                {
                    _thirdTimer = 4.5f;
                    Windup(0.45f, () => { if (!enemy.Dead) Charge(Aim(enemy, 300), Mathf.Max(40, ClearRun(Aim(enemy, 300), 150)), 4.2f, dmg * 1.4f); });
                    return true;
                }
                return false;
            case EnemyKind.Duelist when _slamTimer <= 0 && dist < 130 && clear && Nav.WalkLine(Area, Position, Position + Aim(enemy, 300) * 50):
                // The Duelist's dash: a breath, then straight through the foe and anything behind it.
                _slamTimer = 5f;
                Windup(0.35f, () => { if (!enemy.Dead) Charge(Aim(enemy, 300), 130, 5f, dmg * 1.3f); });
                return true;
            case EnemyKind.Duelist when _thirdTimer <= 0 && dist < 170 && clear:
                _thirdTimer = 4f;
                Windup(0.3f, () =>
                {
                    if (enemy.Dead) return;
                    var aim = Aim(enemy, 220);
                    for (int i = 0; i < 5; i++)
                        Area.SpawnProjectile(Position + new Vector2(0, -6), aim.Rotated((i - 2) * 0.25f) * 220, dmg * 0.8f, true, shadow: true, sprite: "knife", owner: this);
                });
                return true;
            case EnemyKind.Duelist or EnemyKind.Ghost when _moveTimer <= 0 && dist > 20 && dist < 120 && clear:
            {
                // Blink behind the foe and stab.
                var behind = enemy.Position + dir * 14;
                if (!Area.Walkable(Area.ToTile(behind))) return false;
                _moveTimer = 4f;
                AbilityUses++;
                Area.SpawnEffect(Position, 0.8f, Violet);
                Position = behind;
                Area.SpawnEffect(Position, 0.8f, Violet);
                _brain?.Reset();
                Strike(enemy, dmg * 1.6f);
                _attackTimer = 0.6f / haste;
                return true;
            }
        }
        return false;
    }

    Vector2 Aim(Enemy enemy, float speed)
    {
        float dist = Position.DistanceTo(enemy.Position);
        return (enemy.Position + enemy.Velocity * (dist / speed) * 0.8f - Position).Normalized();
    }
}
