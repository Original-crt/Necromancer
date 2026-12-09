using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Village soldiers: swordsmen, spearmen and shieldbearers, with the archers keeping behind them.
/// </summary>
public partial class Enemy
{
    public static bool IsGuardKind(EnemyKind k) => k is EnemyKind.Guard or EnemyKind.Swordsman or EnemyKind.Shieldbearer;
    /// <summary>Soldiers the archers shelter behind.</summary>
    public bool IsFrontline => IsGuardKind(Kind) || Kind == EnemyKind.Knight;

    /// <summary>A shieldbearer with his shield raised.</summary>
    public bool ShieldUp { get; private set; }
    /// <summary>A swordsman catching his breath after his attack.</summary>
    public bool Winded => Kind == EnemyKind.Swordsman && _mode == Mode.Recover && _modeTime > 0;
    /// <summary>Autotest: an archer standing behind a soldier.</summary>
    public bool Sheltering { get; private set; }
    public int Blocks, Charges;   // autotest

    float _gait = 1, _chargeLen, _blockText;
    readonly HashSet<Node2D> _struck = new();

    /// <summary>Which soldier stands in guard slot i of a village or fortress: a mix of all three.</summary>
    public static EnemyKind GuardKindFor(Structure s, int i)
    {
        var order = new[] { EnemyKind.Swordsman, EnemyKind.Guard, EnemyKind.Shieldbearer };
        return order[(int)((uint)HashCode.Combine(s.Region.X, s.Region.Y, 91) % 3 + i) % 3];
    }

    Vector2 FacingDir => _target != null && IsInstanceValid(_target) && _target.Position != Position
        ? (_target.Position - Position).Normalized() : new Vector2(_sprite.FlipH ? -1 : 1, 0);

    /// <summary>Does the raised shield catch a blow coming from there?</summary>
    public bool ShieldCatches(Vector2 from)
    {
        if (!ShieldUp) return false;
        var d = from - Position;
        return d.LengthSquared() < 0.01f || d.Normalized().Dot(FacingDir) > 0.15f;
    }

    public void OnBlocked()
    {
        Blocks++;
        Burst.Spawn(Area.Entities, Position + FacingDir * 7 + new Vector2(0, -7), new Color(0.85f, 0.88f, 1f), 6, 50, 0.2f, tex: Atmosphere.Dot);
        if (_blockText <= 0)
        {
            _blockText = 0.5f;
            Area.FloatText(Position + new Vector2(0, -6), "BLOCKED", new Color(0.75f, 0.8f, 0.95f));
        }
    }

    /// <summary>Everything that would take a soldier's blow: the necromancer and the shades.</summary>
    IEnumerable<Node2D> Foes() => Area.Minions.Where(m => !m.Dead).Cast<Node2D>().Append(Area.Player).Where(n => n is not Player p || !p.Dead);

    void Strike(Node2D n, float dmg)
    {
        if (n is Player p) p.Hurt(dmg);
        else if (n is Minion m) m.Hurt(dmg);
    }

    Vector2 SwordAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        switch (_mode)
        {
            case Mode.Windup:
                if (_modeTime > 0) return Vector2.Zero;
                Sweep(_special == Special.Combo ? Damage * 0.8f : Damage);
                if (_special == Special.None) _chainLeft = _swings % 3 == 0 ? 2 : 1;   // always two cuts, three every third attack
                if (_chainLeft > 0)
                {
                    // A second cut straight after the first, the other way.
                    _chainLeft--;
                    _special = Special.Combo;
                    _mode = Mode.Windup;
                    _modeTime = 0.16f;
                    _lungeDir = Lead(_target, 999).Normalized();
                    SpecialMoves++;
                    return Vector2.Zero;
                }
                _special = Special.None;
                _mode = Mode.Recover;
                _modeTime = 1f;   // winded: he stands still for a second, the moment to strike back
                return Vector2.Zero;
            case Mode.Recover:
                if (_modeTime > 0) return Vector2.Zero;
                break;
        }
        _mode = Mode.Chase;
        if (TargetVisible && _attackTimer <= 0 && dist < Radius + Def.Reach + 6)
        {
            _swings++;
            _mode = Mode.Windup;
            _modeTime = Def.Windup;
            _attackTimer = Def.Cooldown;
            _lungeDir = Lead(_target, 999).Normalized();
            return Vector2.Zero;
        }
        if (TargetVisible && dist < Radius + Def.Reach - 2) return Vector2.Zero;
        return Approach(dt, dist);
    }

    /// <summary>A wide cut: everything in a broad arc in front of him.</summary>
    void Sweep(float dmg)
    {
        var dir = _lungeDir == Vector2.Zero ? Vector2.Right : _lungeDir;
        float reach = Radius + Def.Reach + 7;
        Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -6)).Round(), Dir = dir, Radius = reach - 2 });
        foreach (var n in Foes().ToList())
        {
            var rel = n.Position - Position;
            if (rel.Length() < reach && (rel.LengthSquared() < 16 || rel.Normalized().Dot(dir) > 0.25f) && Nav.Sight(Area, Position, n.Position))
                Strike(n, dmg);
        }
    }

    Vector2 SpearAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        _chargeTimer -= dt;
        switch (_mode)
        {
            case Mode.Windup:
                if (_modeTime > 0) return Vector2.Zero;
                if (_special == Special.Charge)
                {
                    _mode = Mode.Lunge;
                    _charging = true;
                    _modeTime = _chargeLen / (Def.Speed * _speedScale * 3.6f);
                    _struck.Clear();
                    Dashes++;
                    Charges++;
                    return _lungeDir;
                }
                Thrust();
                _mode = Mode.Recover;
                _modeTime = 0.45f;
                return Vector2.Zero;
            case Mode.Lunge:
            {
                // Only the spear tip hurts: a small point out in front of him.
                var tip = Position + _lungeDir * (Radius + 6) + new Vector2(0, -2);
                foreach (var n in Foes().ToList())
                    if (!_struck.Contains(n) && n.Position.DistanceTo(tip) < 6)
                    {
                        _struck.Add(n);
                        Strike(n, Damage * 2.2f);
                        Area.Entities.AddChild(new SlashFx { Position = (tip + new Vector2(0, -4)).Round(), Dir = _lungeDir, Radius = 7, Tint = new Color(1f, 0.6f, 0.5f) });
                    }
                if (_modeTime > 0) return _lungeDir;
                _charging = false;
                _special = Special.None;
                if (TargetVisible && Position.DistanceTo(_target.Position) < Radius + Def.Reach + 24)
                {
                    // A quick thrust straight after the charge
                    _mode = Mode.Windup;
                    _modeTime = T(0.22f);
                    _lungeDir = Lead(_target, 999).Normalized();
                    SpecialMoves++;
                    return Vector2.Zero;
                }
                _mode = Mode.Recover;
                _modeTime = 0.7f;
                return Vector2.Zero;
            }
            case Mode.Recover:
                if (_modeTime > 0) return Vector2.Zero;
                break;
        }
        _mode = Mode.Chase;
        if (TargetVisible)
        {
            if (_chargeTimer <= 0 && dist > 30 && dist < 120 && Nav.WalkLine(Area, Position, _target.Position, 5))
            {
                // He lowers the spear; a narrow lane shows exactly where the charge will run.
                _special = Special.Charge;
                _chargeTimer = 4.5f;
                var dir = Lead(_target, 200).Normalized();
                _chargeLen = Math.Min(dist + 24, 140);
                var lane = Area.Telegraph(Position, 3, T(0.65f), null);
                lane.Line = dir * _chargeLen;
                Begin(T(0.65f), dir);
                return Vector2.Zero;
            }
            if (_attackTimer <= 0 && dist < Radius + Def.Reach + 3)
            {
                _swings++;
                _mode = Mode.Windup;
                _modeTime = Def.Windup;
                _attackTimer = Def.Cooldown;
                _lungeDir = Lead(_target, 999).Normalized();
                return Vector2.Zero;
            }
            if (dist < Radius + Def.Reach - 1) return Vector2.Zero;
            // With the charge nearly ready he keeps his distance to have room for it: backs off, or holds.
            if (_chargeTimer < 2.5f && dist < 120)
            {
                var away = -to / dist;
                if (dist < 50 && Nav.WalkLine(Area, Position, Position + away * 16)) return away * 0.8f;
                if (dist >= 50) return Vector2.Zero;
            }
        }
        return _brain.Toward(Goal, dt);
    }

    /// <summary>A jab straight ahead: long, but only as wide as the spear.</summary>
    void Thrust()
    {
        var dir = _lungeDir == Vector2.Zero ? Vector2.Right : _lungeDir;
        float reach = Radius + Def.Reach + 6;
        Area.Entities.AddChild(new SlashFx { Position = (Position + dir * 8 + new Vector2(0, -6)).Round(), Dir = dir, Radius = 8 });
        foreach (var n in Foes().ToList())
        {
            var rel = n.Position - Position;
            float along = rel.Dot(dir);
            if (along > -2 && along < reach && Mathf.Abs(rel.Cross(dir)) < 6) Strike(n, Damage);
        }
    }

    Vector2 ShieldAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        _blockText -= dt;
        switch (_mode)
        {
            case Mode.Windup:
                if (_modeTime > 0) return Vector2.Zero;
                Swing(dist, Damage);
                if (_special == Special.Bash)
                {
                    // The shield bash staggers: the target is slowed for a moment.
                    if (dist < Radius + Def.Reach + 5 && _target is Player p) p.Slow(0.5f, 1.2f);
                    _special = Special.None;
                }
                _mode = Mode.Recover;
                _modeTime = 0.5f;
                return Vector2.Zero;
            case Mode.Recover:
                if (_modeTime > 0) return Vector2.Zero;
                break;
        }
        _mode = Mode.Chase;
        bool inReach = dist < Radius + Def.Reach + 3;
        if (TargetVisible && inReach && _attackTimer <= 0)
        {
            SetShield(false);
            if (++_swings % 2 == 0) { _special = Special.Bash; SpecialMoves++; }   // every other blow
            _mode = Mode.Windup;
            _modeTime = Def.Windup;
            _attackTimer = Def.Cooldown;
            _lungeDir = Lead(_target, 999).Normalized();
            return Vector2.Zero;
        }
        // Out of reach: shield up, and shuffle forward behind it.
        SetShield(TargetVisible && dist > Radius + Def.Reach + 10);
        if (TargetVisible && inReach) return Vector2.Zero;
        return _brain.Toward(Goal, dt);
    }

    void SetShield(bool up)
    {
        ShieldUp = up;
        _gait = up ? 0.55f : 1f;
        Pose = up ? 4 : -1;
    }

    /// <summary>A village or fortress archer with soldiers nearby takes a spot just behind the one closest
    /// to the enemy, so the soldiers stand between them. Returns null when there is no one to hide behind.</summary>
    Vector2? Shelter(float dt)
    {
        Sheltering = false;
        if (Kind != EnemyKind.Archer || Stationed || Owner is not { Living: true } || !TargetVisible) return null;
        Enemy wall = null;
        float best = float.MaxValue;
        foreach (var o in Area.Enemies)
        {
            if (o == this || o.Dead || o.Owner != Owner || !o.IsFrontline || o.Position.DistanceTo(Position) > 200) continue;
            float d = o.Position.DistanceTo(_target.Position);
            if (d < best) { best = d; wall = o; }
        }
        if (wall == null) return null;
        var away = wall.Position - _target.Position;
        if (away.LengthSquared() < 1) return null;
        away = away.Normalized();
        var spot = wall.Position + away * 38 + away.Orthogonal() * _strafe * 12;
        if (!Area.Walkable(Area.ToTile(spot))) spot = wall.Position + away * 26;
        Sheltering = Position.DistanceTo(_target.Position) > best;
        if (Position.DistanceTo(spot) < 8) return Vector2.Zero;
        return _brain.Toward(spot, dt);
    }
}
