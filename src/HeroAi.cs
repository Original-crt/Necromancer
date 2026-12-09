using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Move sets for heroes. Every move is telegraphed (a pose plus a gold marker on the ground) and most of
/// them hit an area, so a wall of minions does not stop a hero from reaching the necromancer.
/// </summary>
public partial class HeroAi
{
    enum Act { None, Swing, Combo, Nova, Judgment, Charge, Slam, Heal, Volley, Rain, Roll, Blink, Knives, Rally, Purge, Whirl, Aegis, Prayer, Mark, Cover }

    static readonly Color Gold = new(1f, 0.82f, 0.3f);

    readonly Enemy _e;
    Act _act;
    float _t, _next = 1.5f, _swing, _roll, _summon = 15, _tick;
    Act _last;
    int _step;
    Vector2 _dir, _at;
    bool _phase2, _healed;
    float _hpAtPrayer;
    readonly HashSet<Node2D> _struck = new();

    public bool Busy => _act != Act.None;
    public int Moves; // for the autotest
    public readonly HashSet<string> Used = new(); // which moves he has used, for the autotest
    public bool Telling { get; private set; }
    public Vector2 Facing { get; private set; } = Vector2.Right;
    public bool Phase2 => _phase2;

    public HeroAi(Enemy e) => _e = e;

    Area A => _e.Area;
    Node2D T => _e.Target;
    Vector2 Pos => _e.Position;
    float Dmg => _e.Damage;
    // pause between moves: shorter for everyone (HeroTempo), and Aurelion is quicker still
    float Cd => Balance.C.HeroTempo * (_e.Kind == EnemyKind.Champion ? (_phase2 ? 0.45f : 0.65f) : _phase2 ? 0.6f : 1f);
    static float Tell(float t) => t * Balance.C.HeroTempo;

    Vector2 ToTarget()
    {
        var d = T.Position - Pos;
        return d.LengthSquared() > 0.01f ? d.Normalized() : Facing;
    }

    void Begin(Act act, float t, int pose = 2)
    {
        _act = act;
        Used.Add(act.ToString());
        _t = Tell(t);
        _step = 0;
        Moves++;
        _e.Pose = pose;
        _struck.Clear();
    }

    void End(float next)
    {
        _act = Act.None;
        _e.Pose = -1;
        Telling = false;
        _next = next * Cd * (0.8f + (float)A.Rng.NextDouble() * 0.4f);
    }

    /// <summary>A sword or hammer blow: hurts everything (necromancer and minions) in a small arc in front.</summary>
    void Strike(Vector2 dir, float reach, float radius, float mult)
    {
        var at = Pos + new Vector2(0, -4) + dir * reach;
        A.Entities.AddChild(new SlashFx { Position = (Pos + new Vector2(0, -6)).Round(), Dir = dir, Radius = reach + radius * 0.6f, Tint = _e.Kind == EnemyKind.Champion ? Gold : Colors.White });
        A.HurtArea(at, radius, Dmg * mult);
    }

    // Heroes' arrows and knives burn with a golden light, so you can tell them from common archers' shots.
    void Shoot(Vector2 dir, float speed, float mult, string sprite) =>
        A.SpawnProjectile(Pos + new Vector2(0, -8), dir * speed, Dmg * mult, false, sprite: sprite, glow: sprite == "arrow" ? Gold : null);

    Telegraph Mark(Vector2 at, float radius, float seconds, Action onFire, bool gold = true) =>
        A.Telegraph(at, radius, Tell(seconds), onFire, gold ? Gold : null);

    public (Vector2 move, float speed) Tick(float dt)
    {
        _next -= dt;
        _swing -= dt;
        _roll -= dt;
        _t -= dt;
        if (T == null) return (Vector2.Zero, 0);
        if (_act == Act.None) Facing = ToTarget();
        if (_e.Party != null && PartyTick(dt) is { } team) return team;   // team moves in a hero party
        return _e.Kind switch
        {
            EnemyKind.Champion => Champion(dt),
            EnemyKind.Paladin => Paladin(dt),
            EnemyKind.Ranger => Ranger(dt),
            _ => Duelist(dt),
        };
    }

    (Vector2, float) Approach(float dt, float keep)
    {
        float dist = Pos.DistanceTo(T.Position);
        if (!_e.TargetVisible || dist > keep) return (_e.Brain.Toward(T.Position, dt), 1);
        return (Vector2.Zero, 0);
    }

    /// <summary>Wind up (pose), then dash along a line hurting whatever it passes through.</summary>
    (Vector2, float) DoCharge(float speed, float mult)
    {
        if (_step == 0)
        {
            Telling = true;
            if (_t > 0) return (Vector2.Zero, 0);
            _step = 1;
            _t = 0.42f;
            _e.Pose = 3;
            Telling = false;
        }
        if (_step == 1)
        {
            foreach (var n in A.Minions.Cast<Node2D>().Append(A.Player).ToList())
                if (!_struck.Contains(n) && n.Position.DistanceTo(Pos) < 16)
                {
                    _struck.Add(n);
                    if (n is Player p) p.Hurt(Dmg * mult);
                    else if (n is Minion m) m.Hurt(Dmg * mult);
                }
            if (_t > 0) return (_dir, speed);
            _step = 2;
            _t = 0.45f;
            _e.Pose = -1;
        }
        if (_t > 0) return (Vector2.Zero, 0);
        End(1.8f);
        return (Vector2.Zero, 0);
    }

    void StartCharge(float reach)
    {
        _dir = _e.Lead(T, 260).Normalized();
        Begin(Act.Charge, 0.6f);
        var t = Mark(Pos, 11, 0.6f, null);
        t.Line = _dir * reach;
    }

    (Vector2, float) Champion(float dt)
    {
        float dist = Pos.DistanceTo(T.Position);
        if (!_phase2 && _e.Hp < _e.MaxHp * 0.5f && _act == Act.None)
        {
            _phase2 = true;
            A.Game.Hud.Banner("Aurelion: Enough! Dawn take you, abomination!", 3f);
            Begin(Act.Rally, 1.2f, 3);
            _e.Armor = 0.9f;
            A.SpawnEffect(Pos, 3f, Gold);
        }
        _summon -= dt;
        switch (_act)
        {
            case Act.Rally:
                if (_t > 0) return (Vector2.Zero, 0);
                _e.Armor = 0.2f;
                Summon(2);
                End(0.6f);
                break;
            case Act.Combo:
                return Combo();
            case Act.Nova:
                if (_t > 0) return (Vector2.Zero, 0);
                if (_step == 0) { _step = 1; _t = 0.45f; return (Vector2.Zero, 0); }
                End(2.0f);
                break;
            case Act.Judgment:
                if (_t > 0) return (Vector2.Zero, 0);
                End(2.4f);
                break;
            case Act.Charge:
                return DoCharge(5.2f, 1.5f);
            case Act.Purge:
                if (_t > 0) return (Vector2.Zero, 0);
                End(1.8f);
                break;
            case Act.Blink:
                if (_step == 0)
                {
                    Telling = true;
                    if (_t > 0) return (Vector2.Zero, 0);
                    Telling = false;
                    A.SpawnEffect(Pos, 1.2f, Gold);
                    if (A.Walkable(Area.ToTile(_at))) _e.Position = _at;
                    A.SpawnEffect(_e.Position, 1.6f, Gold);
                    _dir = ToTarget();
                    Facing = _dir;
                    _e.Pose = 3;
                    Strike(_dir, 12, 26, 1.6f);
                    A.HurtArea(_e.Position, 26, Dmg * 0.6f, player: false); // the landing scorches minions around him
                    _step = 1;
                    _t = 0.3f;
                }
                if (_t > 0) return (Vector2.Zero, 0);
                End(1.2f);
                break;
            case Act.Whirl:
                if (_step == 0)
                {
                    Telling = true;
                    if (_t > 0) return (Vector2.Zero, 0);
                    Telling = false;
                    _step = 1;
                    _t = _phase2 ? 3f : 2.5f;
                    _tick = 0;
                    _e.Pose = 3;
                }
                if (_t > 0)
                {
                    _tick -= dt;
                    if (_tick <= 0)
                    {
                        _tick = 0.25f;
                        _dir = _dir.Rotated(2.1f);
                        A.Entities.AddChild(new SlashFx { Position = (Pos + new Vector2(0, -6)).Round(), Dir = _dir, Radius = WhirlRadius, Tint = Gold });
                        A.HurtArea(Pos, WhirlRadius, Dmg * 0.45f);
                    }
                    return (ToTarget(), 0.55f); // drifts after you while spinning
                }
                End(1.6f);
                break;
        }
        if (_phase2 && _summon <= 0)
        {
            _summon = 20;
            if (A.Enemies.Count(e => Enemy.IsGuardKind(e.Kind) && e.Position.DistanceTo(Pos) < 300) < 4) Summon(2);
        }
        if (_next <= 0 && _e.TargetVisible)
        {
            ChampionMove(dist);
            return (Vector2.Zero, 0);
        }
        if (_e.TargetVisible && dist < 30 && _swing <= 0)
        {
            _swing = 1.1f * Cd;
            StartCombo(1);
            return (Vector2.Zero, 0);
        }
        return Approach(dt, 28);
    }

    const float WhirlRadius = 34;

    /// <summary>
    /// Aurelion's big move, picked by weight from what fits the range and the battlefield, never the same twice
    /// in a row. Purge only comes up when minions are bunched; whirl when they crowd him.
    /// </summary>
    void ChampionMove(float dist)
    {
        int crowd = A.Minions.Count(m => m.Position.DistanceTo(Pos) < 50);
        var (cluster, packed) = DensestCluster();
        var pool = new List<(Act act, float w)>
        {
            (Act.Judgment, 1f),
            (Act.Blink, dist > 30 ? 1.1f : 0.4f),
        };
        if (dist < 60) { pool.Add((Act.Combo, 1.2f)); pool.Add((Act.Nova, 0.9f)); }
        else if (dist < 180 && Nav.WalkLine(A, Pos, T.Position, 6)) pool.Add((Act.Charge, 1f));
        if (packed >= 3) pool.Add((Act.Purge, 0.8f + packed * 0.25f));
        if (crowd >= 2 || dist < 40) pool.Add((Act.Whirl, 0.5f + crowd * 0.25f));
        var choices = pool.Where(c => c.act != _last).ToList();
        if (choices.Count == 0) choices = pool;
        float roll = (float)A.Rng.NextDouble() * choices.Sum(c => c.w);
        var pick = choices[^1].act;
        foreach (var c in choices) { if ((roll -= c.w) <= 0) { pick = c.act; break; } }
        _last = pick;
        switch (pick)
        {
            case Act.Combo: StartCombo(); break;
            case Act.Nova: StartNova(); break;
            case Act.Charge: StartCharge(180); break;
            case Act.Purge: StartPurge(cluster); break;
            case Act.Blink: StartBlink(); break;
            case Act.Whirl: StartWhirl(); break;
            default: StartJudgment(); break;
        }
    }

    /// <summary>The spot with the most minions within 40 px of it, and how many.</summary>
    (Vector2 at, int count) DensestCluster()
    {
        Vector2 best = Vector2.Zero;
        int most = 0;
        foreach (var m in A.Minions)
        {
            int n = A.Minions.Count(o => o.Position.DistanceTo(m.Position) < 40);
            if (n > most) { most = n; best = m.Position; }
        }
        return (best, most);
    }

    /// <summary>A pillar of dawn on the thickest knot of minions, then a second ring around it.</summary>
    void StartPurge(Vector2 at)
    {
        Begin(Act.Purge, 1.1f, 3);
        A.FloatText(Pos + new Vector2(0, -20), "Be cleansed!", Gold);
        float r = _phase2 ? 56 : 46;
        Mark(at, r, 0.95f, () =>
        {
            if (_e.Dead) return;
            A.SpawnEffect(at, r / 14f, Gold);
            A.Entities.AddChild(new BeamFx { Position = at.Round() });
            A.Game.Hud.Shake();
            A.HurtArea(at, r, Dmg * 2f);
        });
        // the aftershock lands in a ring around the first blast, so stepping just outside is not enough
        for (int i = 0; i < 6; i++)
        {
            var p = at + Vector2.FromAngle(i * Mathf.Tau / 6 + (float)A.Rng.NextDouble() * 0.5f) * (r + 14);
            Mark(p, 18, 1.35f + (float)A.Rng.NextDouble() * 0.3f, () =>
            {
                if (_e.Dead) return;
                A.Entities.AddChild(new BeamFx { Position = p.Round() });
                A.HurtArea(p, 18, Dmg * 1.2f);
            });
        }
    }

    /// <summary>Vanish and reappear behind the necromancer with a cut.</summary>
    void StartBlink()
    {
        var away = ToTarget();
        var behind = T.Position + away * 24;
        if (!A.Walkable(Area.ToTile(behind))) behind = T.Position + away.Orthogonal() * (A.Rng.Next(2) * 2 - 1) * 24;
        if (!A.Walkable(Area.ToTile(behind))) behind = T.Position - away * 24;
        _at = behind;
        Begin(Act.Blink, _phase2 ? 0.4f : 0.5f, 3);
        Mark(behind, 26, _phase2 ? 0.4f : 0.5f, null);
    }

    /// <summary>Wind up, then spin for a few seconds, cutting everything around him.</summary>
    void StartWhirl()
    {
        Begin(Act.Whirl, 0.55f, 2);
        _dir = ToTarget();
        Mark(Pos, WhirlRadius, 0.55f, null);
    }

    int _comboSteps;

    void StartCombo(int steps = 0)
    {
        _comboSteps = steps > 0 ? steps : _phase2 ? 4 : 3;
        Begin(Act.Combo, 0.32f);
        _dir = ToTarget();
        Mark(Pos + _dir * 26, 18, 0.32f, null);
    }

    /// <summary>Three or four lunging sword cuts, re-aimed each time. In phase two each cut also sends a wave of light.</summary>
    (Vector2, float) Combo()
    {
        switch (_step % 3)
        {
            case 0: // wind up
                Telling = true;
                if (_t > 0) return (Vector2.Zero, 0);
                Telling = false;
                _e.Pose = 3;
                _struck.Clear();
                A.Entities.AddChild(new SlashFx { Position = (Pos + new Vector2(0, -6)).Round(), Dir = _dir, Radius = 30, Tint = Gold });
                if (_phase2) Shoot(_dir, 190, 0.7f, "holy");
                _step++;
                _t = 0.14f;
                return (_dir, 5.5f);
            case 1: // the blade cuts everything along the lunge
                foreach (var n in A.Minions.Cast<Node2D>().Append(A.Player).ToList())
                    if (!_struck.Contains(n) && n.Position.DistanceTo(Pos + _dir * 10) < 22)
                    {
                        _struck.Add(n);
                        if (n is Player p) p.Hurt(Dmg);
                        else if (n is Minion m) m.Hurt(Dmg);
                    }
                if (_t > 0) return (_dir, 5.5f);
                _step++;
                _t = 0.18f;
                _e.Pose = -1;
                return (Vector2.Zero, 0);
            default: // recover, then the next cut
                if (_t > 0) return (Vector2.Zero, 0);
                if (_step / 3 + 1 >= _comboSteps)
                {
                    // a quick single cut doesn't put off his next big move
                    if (_comboSteps == 1) { _act = Act.None; _e.Pose = -1; Telling = false; }
                    else End(1.6f);
                    return (Vector2.Zero, 0);
                }
                _step++;
                _t = Tell(_phase2 ? 0.24f : 0.3f);
                _e.Pose = 2;
                _dir = ToTarget();
                Mark(Pos + _dir * 26, 18, _t, null);
                return (Vector2.Zero, 0);
        }
    }

    void StartNova()
    {
        Begin(Act.Nova, 1.0f, 3);
        var at = Pos;
        float radius = 76;
        Mark(at, radius, 1.0f, () =>
        {
            if (_e.Dead) return;
            A.SpawnEffect(at, radius / 16f, Gold);
            A.Game.Hud.Shake();
            A.HurtArea(at, radius, Dmg * 1.6f);
            int n = _phase2 ? 24 : 16;
            float off = (float)A.Rng.NextDouble();
            for (int i = 0; i < n; i++) Shoot(Vector2.FromAngle(off + i * Mathf.Tau / n), 105, 0.6f, "holy");
        });
    }

    void StartJudgment()
    {
        Begin(Act.Judgment, 0.55f);
        int n = _phase2 ? 8 : 5;
        var lead = T is CharacterBody2D b ? b.Velocity : Vector2.Zero;
        for (int i = 0; i < n; i++)
        {
            var at = T.Position + lead * (0.3f + i * 0.12f) + (i == 0 ? Vector2.Zero : Vector2.FromAngle((float)A.Rng.NextDouble() * Mathf.Tau) * (float)A.Rng.NextDouble() * 40);
            float r = 20;
            Mark(at, r, 0.8f + i * 0.14f, () =>
            {
                if (_e.Dead) return;
                A.Entities.AddChild(new BeamFx { Position = at.Round() });
                A.HurtArea(at, r, Dmg * 1.3f);
            });
        }
    }

    void Summon(int n)
    {
        for (int i = 0; i < n; i++)
        {
            var g = A.SpawnEnemy(i % 2 == 0 ? EnemyKind.Shieldbearer : EnemyKind.Swordsman, A.RandomWalkableNear(Pos, 24, 50), 14, _e.Owner);
            _e.Owner?.Spawned.Add(g);
            g.Alert(A.Player, A.Player.Position);
            A.SpawnEffect(g.Position, 1f, Gold);
        }
    }

    (Vector2, float) Paladin(float dt)
    {
        float dist = Pos.DistanceTo(T.Position);
        switch (_act)
        {
            case Act.Swing:
                return Swing(14, 22, 1.0f);
            case Act.Slam:
                if (_t > 0) return (Vector2.Zero, 0);
                End(2.6f);
                break;
            case Act.Heal:
                if (_t > 0)
                {
                    if ((int)(_t * 10) % 3 == 0) A.SpawnEffect(Pos + new Vector2(0, -8), 0.5f, Gold);
                    return (Vector2.Zero, 0);
                }
                // Every wound taken during the prayer spoils it.
                float heal = Mathf.Max(0, _e.MaxHp * 0.3f - (_hpAtPrayer - _e.Hp) * 2);
                _e.Hp = Mathf.Min(_e.MaxHp, _e.Hp + heal);
                A.FloatText(Pos, $"+{heal:0}", Gold);
                End(2f);
                break;
            case Act.Charge:
                return DoCharge(4.2f, 1.4f);
        }
        if (_next <= 0)
        {
            if (!_healed && _e.Hp < _e.MaxHp * 0.4f)
            {
                _healed = true;
                Begin(Act.Heal, 1.6f, 3);
                _hpAtPrayer = _e.Hp;
                A.Game.Hud.Banner($"{_e.DisplayName} kneels to pray. Hurt him to spoil the healing!", 2f);
                return (Vector2.Zero, 0);
            }
            if (_e.TargetVisible && dist < 55)
            {
                Begin(Act.Slam, 0.9f, 2);
                var at = Pos;
                Mark(at, 44, 0.75f, () =>
                {
                    if (_e.Dead) return;
                    A.SpawnEffect(at, 2.6f, Gold);
                    A.Game.Hud.Shake();
                    A.HurtArea(at, 44, Dmg * 1.6f);
                }, gold: false);
                return (Vector2.Zero, 0);
            }
            if (_e.TargetVisible && dist < 160 && Nav.WalkLine(A, Pos, T.Position, 6))
            {
                StartCharge(150);
                return (Vector2.Zero, 0);
            }
        }
        if (_e.TargetVisible && dist < 26 && _swing <= 0)
        {
            _swing = 1.1f * Balance.C.HeroTempo;
            Begin(Act.Swing, 0.4f);
            _dir = ToTarget();
            return (Vector2.Zero, 0);
        }
        return Approach(dt, 20);
    }

    /// <summary>A single telegraphed melee blow.</summary>
    (Vector2, float) Swing(float reach, float radius, float mult)
    {
        if (_step == 0)
        {
            Telling = true;
            if (_t > 0) return (Vector2.Zero, 0);
            Telling = false;
            _e.Pose = 3;
            Strike(_dir, reach, radius, mult);
            _step = 1;
            _t = 0.3f;
        }
        if (_t > 0) return (Vector2.Zero, 0);
        _act = Act.None;
        _e.Pose = -1;
        return (Vector2.Zero, 0);
    }

    (Vector2, float) Ranger(float dt)
    {
        float dist = Pos.DistanceTo(T.Position);
        var dir = ToTarget();
        switch (_act)
        {
            case Act.Roll:
                if (_t > 0) return (_dir, 4f);
                End(Math.Max(_next, 0.3f));
                break;
            case Act.Volley:
                Telling = true;
                if (_t > 0) return (Vector2.Zero, 0);
                _e.Pose = 3;
                int n = _step == 1 ? 1 : _e.Level >= 10 ? 7 : 5;
                var aim = _e.Lead(T, 210).Normalized();
                for (int i = 0; i < n; i++) Shoot(aim.Rotated((i - (n - 1) / 2f) * 0.14f), 210, 1f, "arrow");
                End(_step == 1 ? Math.Max(_next, 0.2f) : 2.2f);
                break;
            case Act.Rain:
                if (_t > 0) return (Vector2.Zero, 0);
                End(2.4f);
                break;
        }
        if (_e.TargetVisible && dist < 80 && _roll <= 0)
        {
            _roll = 2.5f;
            _dir = (-dir + dir.Orthogonal() * (A.Rng.Next(2) * 2 - 1) * 0.6f).Normalized();
            if (!Nav.WalkLine(A, Pos, Pos + _dir * 40)) _dir = dir.Orthogonal() * (A.Rng.Next(2) * 2 - 1);
            Begin(Act.Roll, 0.25f, 3);
            return (_dir, 4f);
        }
        if (_next <= 0 && _e.TargetVisible)
        {
            if (A.Rng.NextDouble() < 0.5)
            {
                Begin(Act.Volley, 0.45f);
            }
            else
            {
                Begin(Act.Rain, 0.5f);
                for (int i = 0; i < 5; i++)
                {
                    var at = T.Position + (i == 0 ? Vector2.Zero : Vector2.FromAngle(i * Mathf.Tau / 4 + (float)A.Rng.NextDouble()) * 34);
                    Mark(at, 22, 0.9f + i * 0.08f, () =>
                    {
                        if (_e.Dead) return;
                        A.SpawnEffect(at, 1.2f, new Color(0.9f, 0.85f, 0.7f));
                        A.HurtArea(at, 22, Dmg * 1.2f);
                    }, gold: false);
                }
            }
            return (Vector2.Zero, 0);
        }
        if (_e.TargetVisible && _swing <= 0 && dist < 260)
        {
            _swing = 1.0f * Balance.C.HeroTempo;
            Begin(Act.Volley, 0.3f);
            _step = 1; // a single aimed arrow
            return (Vector2.Zero, 0);
        }
        if (!_e.TargetVisible || dist > 170) return (_e.Brain.Toward(T.Position, dt), 1);
        var want = dist < 110 ? (-dir + dir.Orthogonal() * 0.6f).Normalized() : dir.Orthogonal();
        if (!Nav.WalkLine(A, Pos, Pos + want * 16)) want = -dir.Orthogonal();
        return (want, 0.9f);
    }

    (Vector2, float) Duelist(float dt)
    {
        float dist = Pos.DistanceTo(T.Position);
        switch (_act)
        {
            case Act.Swing:
                return Swing(10, 20, 1.0f);
            case Act.Blink:
                if (_step == 0)
                {
                    if (_t > 0) return (Vector2.Zero, 0);
                    A.SpawnEffect(Pos, 0.8f, new Color(0.8f, 0.6f, 1f));
                    if (A.Walkable(Area.ToTile(_at))) _e.Position = _at;
                    A.SpawnEffect(_e.Position, 0.8f, new Color(0.8f, 0.6f, 1f));
                    _dir = ToTarget();
                    Facing = _dir;
                    _e.Pose = 3;
                    Strike(_dir, 10, 22, 1.4f);
                    _step = 1;
                    _t = 0.35f;
                }
                if (_t > 0) return (Vector2.Zero, 0);
                End(1.4f);
                break;
            case Act.Charge:
                return DoCharge(5f, 1.3f);
            case Act.Knives:
                Telling = true;
                if (_t > 0) return (Vector2.Zero, 0);
                _e.Pose = 3;
                var aim = _e.Lead(T, 220).Normalized();
                for (int i = 0; i < 5; i++) Shoot(aim.Rotated((i - 2) * 0.25f), 220, 0.8f, "arrow");
                End(1.4f);
                break;
        }
        if (_next <= 0 && _e.TargetVisible)
        {
            double r = A.Rng.NextDouble();
            if (r < 0.4)
            {
                // Appear behind the necromancer.
                var behind = T.Position + ToTarget() * 22;
                if (!A.Walkable(Area.ToTile(behind))) behind = T.Position - ToTarget().Orthogonal() * 22;
                _at = behind;
                Begin(Act.Blink, 0.35f);
                Mark(behind, 12, 0.35f, null);
            }
            else if (r < 0.7 && dist < 130 && Nav.WalkLine(A, Pos, T.Position))
                StartCharge(130);
            else Begin(Act.Knives, 0.3f);
            return (Vector2.Zero, 0);
        }
        if (_e.TargetVisible && dist < 24 && _swing <= 0)
        {
            _swing = 0.8f * Balance.C.HeroTempo;
            Begin(Act.Swing, 0.22f);
            _dir = ToTarget();
            return (Vector2.Zero, 0);
        }
        // Weave in like a bandit.
        if (_e.TargetVisible && dist > 40 && Nav.WalkLine(A, Pos, T.Position))
        {
            var d = ToTarget();
            return ((d + d.Orthogonal() * Mathf.Sin(_e.Anim * 4) * 0.8f).Normalized(), 1);
        }
        return Approach(dt, 18);
    }
}
