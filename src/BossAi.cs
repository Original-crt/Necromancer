using System;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Every dungeon boss is its own creature with its own stats and move set.
/// A boss walks to its preferred range, swings when you are close and, when a
/// move is ready, stops for a telegraphed wind-up (sprite frame 4, red pulse, rings or lanes on the floor)
/// before it strikes (frame 5). Below half health it is enraged: its moves come back 35% sooner and it gains
/// one extra move.
/// </summary>
public partial class Enemy
{
    // What each move is called (for the autotest and the HUD), per style: four moves, the last one enraged only.
    internal static readonly string[][] BossMoveNames =
    {
        new[] { "Cleave", "Bone Spikes", "Raise the Fallen", "Soul Nova" },          // Catacomb
        new[] { "Pounce", "Web Spit", "Brood", "Venom Spray" },                      // Cave
        new[] { "Anchor Sweep", "Anchor Throw", "Call the Crew", "The Tide" },       // Ruins
        new[] { "Frost Breath", "Icicle Rain", "Glacial Slam", "Call the Cold" },    // IceCave
        new[] { "Sandstorm", "Sand Burial", "Scarab Swarm", "Sink and Rise" },       // Pyramid
        new[] { "Hammer Slam", "Eruption", "Molten Charge", "Fire Ring" },           // Forge
        new[] { "Spore Barrage", "Root Lash", "Sporelings", "Regrowth" },            // Fungal
        new[] { "Furnace Beam", "Piston Smash", "Cannon Volley", "Deploy Sentry" },  // Clockwork
        new[] { "Blink", "Hex Chain", "Censer Bolts", "Call the Faithful" },         // Abbey
    };
    internal static readonly float[][] BossMoveCooldowns =
    {
        new[] { 3.5f, 6f, 12f, 7f },
        new[] { 5f, 6f, 11f, 6f },
        new[] { 4.5f, 6f, 12f, 8f },
        new[] { 5f, 6.5f, 7f, 14f },
        new[] { 7f, 5f, 10f, 9f },
        new[] { 5f, 6f, 8f, 7f },
        new[] { 6f, 5f, 9f, 12f },
        new[] { 5f, 4f, 3.5f, 14f },
        new[] { 7f, 5f, 6f, 12f },
    };

    readonly float[] _bossCd = { 2f, 4f, 7f, 3f };
    int _bossMove = -1, _bossStep;
    float _bossT, _bossHpAtRegrow;
    Vector2 _bossAt, _bossFrom;
    public readonly System.Collections.Generic.HashSet<string> BossMovesUsed = new();   // for the autotest

    DungeonStyle BossStyle => Owner?.Style ?? DungeonStyle.Catacomb;
    Color BossTint => BossStyle switch
    {
        DungeonStyle.Catacomb => new Color(0.45f, 1f, 0.55f),
        DungeonStyle.Cave => new Color(0.75f, 0.9f, 0.4f),
        DungeonStyle.Ruins => new Color(0.35f, 0.75f, 0.85f),
        DungeonStyle.IceCave => new Color(0.6f, 0.85f, 1f),
        DungeonStyle.Pyramid => new Color(0.95f, 0.78f, 0.4f),
        DungeonStyle.Forge => new Color(1f, 0.45f, 0.1f),
        DungeonStyle.Fungal => new Color(0.55f, 0.95f, 0.3f),
        DungeonStyle.Clockwork => new Color(1f, 0.65f, 0.25f),
        _ => new Color(0.8f, 0.25f, 0.85f),
    };

    /// <summary>Applies the boss's own stats once its dungeon is known (called from _Ready).</summary>
    void ApplyBossStats()
    {
        var v = Bosses.Of(BossStyle);
        MaxHp *= v.HpMult;
        Hp = MaxHp;
        _dmgScale *= v.DmgMult;
        _speedScale *= v.SpeedMult;
        Armor = v.Armor;
    }

    Vector2 BossAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        bool enraged = Hp < MaxHp * 0.5f;
        int si = (int)BossStyle;
        for (int i = 0; i < 4; i++) _bossCd[i] -= dt * (enraged ? 1.35f : 1f);

        // A move in progress: wind-up, then its effect, then a short recovery.
        if (_bossMove >= 0)
        {
            _bossT -= dt;
            var m = BossMoveTick(_bossMove, dt, dist);
            if (_bossMove < 0) { Pose = -1; _mode = Mode.Recover; _modeTime = 0.45f; }
            return m;
        }
        if (_mode == Mode.Recover && _modeTime > 0) return Vector2.Zero;
        if (_mode == Mode.Windup)   // a plain swing
        {
            Pose = 4;
            if (_modeTime > 0) return Vector2.Zero;
            Pose = 5;
            var dir = _lungeDir == Vector2.Zero ? Vector2.Right : _lungeDir;
            Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -10)).Round(), Dir = dir, Radius = Radius + 16, Tint = BossTint });
            Area.HurtArea(Position + dir * 12, 18, Damage, player: false);
            if (dist < Radius + 18) HitTarget(Damage);
            _mode = Mode.Recover;
            _modeTime = 0.4f;
            return Vector2.Zero;
        }
        Pose = -1;
        _mode = Mode.Chase;

        if (TargetVisible)
        {
            foreach (int i in new[] { 3, 0, 1, 2 })   // the enraged move first, so the others never starve it
            {
                if (_bossCd[i] > 0 || (i == 3 && !enraged) || !BossMoveFits(i, dist)) continue;
                _bossCd[i] = BossMoveCooldowns[si][i] * (0.85f + (float)Area.Rng.NextDouble() * 0.3f);
                _bossMove = i;
                _bossStep = 0;
                SpecialMoves++;
                BossMovesUsed.Add(BossMoveNames[si][i]);
                BossMoveStart(i, dist);
                return Vector2.Zero;
            }
            if (dist < Radius + 14 && _attackTimer <= 0)
            {
                _attackTimer = Def.Cooldown;
                _mode = Mode.Windup;
                _modeTime = Def.Windup;
                _lungeDir = to.Normalized();
                return Vector2.Zero;
            }
        }
        float keep = BossStyle switch { DungeonStyle.Abbey or DungeonStyle.Fungal => 70, DungeonStyle.Clockwork => 36, DungeonStyle.Pyramid => 55, _ => 14 };
        if (!TargetVisible || dist > keep + 10) return _brain.Toward(Goal, dt);
        if (dist < keep - 20) return -to.Normalized() * 0.6f;
        return Vector2.Zero;
    }

    bool BossMoveFits(int i, float dist)
    {
        bool clear = Nav.WalkLine(Area, Position, _target.Position, 6);
        int near = Area.Enemies.Count(o => o != this && o.Position.DistanceTo(Position) < 180);
        return (BossStyle, i) switch
        {
            (DungeonStyle.Catacomb, 0) => dist < 46,
            (DungeonStyle.Catacomb, 2) => near < 6,
            (DungeonStyle.Cave, 0) => dist > 30 && dist < 130 && clear,
            (DungeonStyle.Cave, 2) => near < 7,
            (DungeonStyle.Ruins, 0) => dist < 52,
            (DungeonStyle.Ruins, 1) => dist > 30 && dist < 170,
            (DungeonStyle.Ruins, 2) => near < 6,
            (DungeonStyle.IceCave, 0) => dist < 110,
            (DungeonStyle.IceCave, 2) => dist < 80,
            (DungeonStyle.IceCave, 3) => near < 6,
            (DungeonStyle.Pyramid, 2) => near < 9,
            (DungeonStyle.Forge, 0) => dist < 60,
            (DungeonStyle.Forge, 2) => dist > 24 && dist < 170 && clear,
            (DungeonStyle.Fungal, 2) => near < 7,
            (DungeonStyle.Fungal, 3) => Hp < MaxHp * 0.5f,
            (DungeonStyle.Clockwork, 0) => dist < 220,
            (DungeonStyle.Clockwork, 1) => dist < 50,
            (DungeonStyle.Clockwork, 3) => near < 6,
            (DungeonStyle.Abbey, 3) => near < 6,
            _ => true,
        };
    }

    /// <summary>The wind-up: the pose, the markers on the floor and how long until it lands.</summary>
    void BossMoveStart(int i, float dist)
    {
        Pose = 4;
        _mode = Mode.Windup;   // the red pulse
        var c = BossTint;
        var dir = Lead(_target, 160).Normalized();
        _lungeDir = dir;
        _bossFrom = Position;
        _bossAt = _target.Position;
        float dmg = Damage;
        switch (BossStyle, i)
        {
            // the Bone Warden
            case (DungeonStyle.Catacomb, 0):
            {
                var at = Position + dir * 20;
                BossRing(at, 30, 0.6f, dmg * 1.6f, c);
                _bossT = 0.6f;
                break;
            }
            case (DungeonStyle.Catacomb, 1):
                for (int k = 0; k < 7; k++) BossRing(Position + dir * (24 + k * 20), 14, 0.7f + k * 0.09f, dmg * 1.3f, new Color(0.9f, 0.88f, 0.75f));
                _bossT = 0.7f;
                break;
            case (DungeonStyle.Catacomb, 2):
            case (DungeonStyle.Cave, 2):
            case (DungeonStyle.Ruins, 2):
            case (DungeonStyle.IceCave, 3):
            case (DungeonStyle.Pyramid, 2):
            case (DungeonStyle.Fungal, 2):
            case (DungeonStyle.Clockwork, 3):
            case (DungeonStyle.Abbey, 3):
                _bossT = 0.9f;   // summons: a long, loud wind-up
                Area.SpawnEffect(Position, 2.2f, c);
                break;
            case (DungeonStyle.Catacomb, 3):
                _bossT = 0.7f;
                break;
            // the Brood Mother
            case (DungeonStyle.Cave, 0):
            {
                float travel = Mathf.Clamp(dist / 220f, 0.25f, 0.55f);
                BossRing(_bossAt, 26, 0.55f + travel, dmg * 1.8f, c);
                _bossT = 0.55f;
                _bossStep = 0;
                _bossHpAtRegrow = travel;   // reused: the leap's flight time
                break;
            }
            case (DungeonStyle.Cave, 1):
                for (int k = 0; k < 3; k++)
                {
                    var at = _bossAt + (k == 0 ? Vector2.Zero : Vector2.FromAngle(k * 2.1f + _anim) * 30);
                    BossRing(at, 20, 0.9f + k * 0.1f, dmg * 0.7f, new Color(0.9f, 0.9f, 0.85f), slow: 0.45f);
                }
                _bossT = 0.5f;
                break;
            case (DungeonStyle.Cave, 3):
                for (int k = -2; k <= 2; k++) BossLane(Position, dir.Rotated(k * 0.32f), 110, 8, 0.75f, dmg * 0.9f, new Color(0.6f, 0.95f, 0.3f), poison: true);
                _bossT = 0.75f;
                break;
            // the Drowned Chief
            case (DungeonStyle.Ruins, 0):
                BossRing(Position, 44, 0.75f, dmg * 1.5f, c);
                _bossT = 0.75f;
                break;
            case (DungeonStyle.Ruins, 1):
                BossLane(Position, dir, 170, 11, 0.8f, dmg * 1.6f, new Color(0.6f, 0.55f, 0.5f), slow: 0.5f);
                _bossT = 0.8f;
                break;
            case (DungeonStyle.Ruins, 3):
                for (int k = 0; k < 6; k++) BossRing(Position + Vector2.FromAngle(k * Mathf.Tau / 6 + _anim) * 50, 22, 1.0f, dmg * 0.8f, c, slow: 0.5f);
                BossRing(_bossAt, 22, 1.1f, dmg, c, slow: 0.5f);
                _bossT = 0.8f;
                break;
            // the Rime Tyrant
            case (DungeonStyle.IceCave, 0):
                for (int k = -1; k <= 1; k++) BossLane(Position, dir.Rotated(k * 0.28f), 120, 10, 0.7f, dmg * 1.1f, c, slow: 0.5f);
                _bossT = 0.7f;
                break;
            case (DungeonStyle.IceCave, 1):
                for (int k = 0; k < 7; k++)
                {
                    var at = _bossAt + (k == 0 ? Vector2.Zero : Vector2.FromAngle(k * 1.3f + _anim) * (20 + k * 6));
                    BossRing(at, 14, 0.8f + k * 0.08f, dmg * 1.2f, c);
                }
                _bossT = 0.5f;
                break;
            case (DungeonStyle.IceCave, 2):
                BossRing(Position, 52, 0.85f, dmg * 1.7f, c);
                _bossT = 0.85f;
                break;
            // the Sand Pharaoh
            case (DungeonStyle.Pyramid, 0):
                _bossT = 0.8f;
                Area.SpawnEffect(Position, 3f, c);
                break;
            case (DungeonStyle.Pyramid, 1):
                BossRing(_bossAt + (_target is CharacterBody2D b ? b.Velocity * 0.3f : Vector2.Zero), 30, 1.1f, dmg * 2f, c, slow: 0.4f);
                _bossT = 0.6f;
                break;
            case (DungeonStyle.Pyramid, 3):
            {
                var behind = _target.Position + dir * 30;
                if (!Area.Walkable(Area.ToTile(behind))) behind = Area.RandomWalkableNear(_target.Position, 26, 50);
                _bossAt = behind;
                BossRing(behind, 26, 1.0f, dmg * 1.5f, c);
                _bossT = 1.0f;
                Area.SpawnEffect(Position, 2.5f, c);
                break;
            }
            // the Cinder Lord
            case (DungeonStyle.Forge, 0):
                BossRing(Position + dir * 14, 40, 0.8f, dmg * 1.8f, c);
                _bossT = 0.8f;
                break;
            case (DungeonStyle.Forge, 1):
                for (int k = 0; k < 4; k++)
                {
                    var at = _bossAt + (k == 0 ? Vector2.Zero : Vector2.FromAngle(_anim + k * Mathf.Tau / 3) * 30);
                    BossRing(at, 20, 0.9f + k * 0.12f, dmg * 1.5f, c);
                }
                _bossT = 0.5f;
                break;
            case (DungeonStyle.Forge, 2):
            {
                float len = Mathf.Min(170, dist + 30);
                BossLane(Position, dir, len, 12, 0.65f, 0, c);
                _bossT = 0.65f;
                _bossHpAtRegrow = len;   // reused: the charge's length
                break;
            }
            case (DungeonStyle.Forge, 3):
                _bossT = 0.6f;
                break;
            // the Mycelium Mother
            case (DungeonStyle.Fungal, 0):
                for (int k = 0; k < 6; k++)
                {
                    var at = k == 0 ? _bossAt : _bossAt + Vector2.FromAngle(k * Mathf.Tau / 5 + _anim) * 34;
                    BossRing(at, 18, 1.0f, dmg * 1.1f, c, poison: true);
                }
                _bossT = 0.5f;
                break;
            case (DungeonStyle.Fungal, 1):
                for (int k = -1; k <= 1; k++) BossLane(Position, dir.Rotated(k * 0.45f), 140, 8, 0.75f, dmg * 1.3f, new Color(0.6f, 0.45f, 0.3f), slow: 0.6f);
                _bossT = 0.75f;
                break;
            case (DungeonStyle.Fungal, 3):
                _bossHpAtRegrow = Hp;
                _bossT = 2.2f;   // a long channel: hurt her to stop it
                Area.FloatText(Position + new Vector2(0, -36), "Regrowing...", c);
                break;
            // the Brass Colossus
            case (DungeonStyle.Clockwork, 0):
                BossLane(Position, dir, 230, 13, 1.0f, dmg * 2f, c);
                _bossT = 1.0f;
                break;
            case (DungeonStyle.Clockwork, 1):
                BossRing(Position + dir * 16, 32, 0.6f, dmg * 2f, c);
                _bossT = 0.6f;
                break;
            case (DungeonStyle.Clockwork, 2):
                _bossT = 0.45f;
                break;
            // the Hollow Abbot
            case (DungeonStyle.Abbey, 0):
                _bossT = 0.45f;
                Area.SpawnEffect(Position, 2f, c);
                break;
            case (DungeonStyle.Abbey, 1):
                for (int k = 0; k < 4; k++)
                {
                    var at = _bossAt + (_target is CharacterBody2D v ? v.Velocity * (0.25f + k * 0.2f) : Vector2.Zero);
                    BossRing(at, 18, 0.8f + k * 0.35f, dmg * 1.4f, new Color(0.85f, 0.15f, 0.45f), slow: 0.6f);
                }
                _bossT = 0.6f;
                break;
            case (DungeonStyle.Abbey, 2):
                _bossT = 0.55f;
                break;
            default:
                _bossT = 0.5f;
                break;
        }
        _bossT *= Balance.C.EnemyTell;   // quicker wind-ups (the rings and lanes are scaled the same way)
        if (BossStyle == DungeonStyle.Cave && i == 0) _bossHpAtRegrow *= Balance.C.EnemyTell;   // the pounce lands as its ring bursts
    }

    /// <summary>After the wind-up: the move lands (frame 5). Returns the boss's movement this frame.</summary>
    Vector2 BossMoveTick(int i, float dt, float dist)
    {
        if (_bossStep == 0)
        {
            if (_bossT > 0) return Vector2.Zero;
            _bossStep = 1;
            Pose = 5;
            _mode = Mode.Chase;
            BossMoveFire(i);
            if (_bossMove < 0) return Vector2.Zero;
        }
        // moves with a body in motion after the wind-up
        switch (BossStyle, i)
        {
            case (DungeonStyle.Cave, 0):   // the pounce: fly to the marked spot
            {
                float flight = _bossHpAtRegrow;
                _bossStep++;
                var p = _bossFrom.Lerp(_bossAt, Mathf.Min(1, -_bossT / flight));
                if (Area.Walkable(Area.ToTile(p))) Position = p;
                if (-_bossT >= flight) { _brain.Reset(); _bossMove = -1; }
                return Vector2.Zero;
            }
            case (DungeonStyle.Forge, 2):  // the molten charge
            {
                var step = _lungeDir * 260 * dt;
                var next = Position + step;
                if (!Area.Walkable(Area.ToTile(next)) || Position.DistanceTo(_bossFrom) > _bossHpAtRegrow) { _brain.Reset(); _bossMove = -1; return Vector2.Zero; }
                Position = next;
                foreach (var m in Area.Minions.ToArray())
                    if (m.Position.DistanceTo(Position) < 16 && _struckBy.Add(m)) m.Hurt(Damage * 1.6f);
                if (Area.Player.Position.DistanceTo(Position) < 16 && _struckBy.Add(Area.Player)) Area.Player.Hurt(Damage * 1.6f);
                if ((int)(Position.DistanceTo(_bossFrom) / 18) > _bossStep) { _bossStep++; BossRing(Position, 12, 1.4f, Damage * 0.6f, BossTint); }
                return Vector2.Zero;
            }
            case (DungeonStyle.Fungal, 3):   // regrowth channel: any wound spoils it
                if (Hp < _bossHpAtRegrow - MaxHp * 0.02f) { Area.FloatText(Position + new Vector2(0, -36), "Spoiled!", BossTint); _bossMove = -1; return Vector2.Zero; }
                if ((int)(_bossT * 5) % 2 == 0) Area.SpawnEffect(Position + new Vector2(0, -16), 0.6f, BossTint);
                if (_bossT > -2.2f) return Vector2.Zero;
                float heal = MaxHp * 0.15f;
                Hp = Mathf.Min(MaxHp, Hp + heal);
                Area.FloatText(Position + new Vector2(0, -36), $"+{heal:0}", BossTint);
                _bossMove = -1;
                return Vector2.Zero;
            case (DungeonStyle.Clockwork, 2):   // a volley of three cannon shots
                if (_bossT > -0.18f * _bossStep) return Vector2.Zero;
                if (_bossStep >= 3) { _bossMove = -1; return Vector2.Zero; }
                _bossStep++;
                Area.SpawnProjectile(Position + new Vector2(0, -16), Lead(_target, 190).Normalized() * 190, Damage * 1.2f, false, sprite: "stone", glow: BossTint);
                return Vector2.Zero;
        }
        if (_bossT > -0.35f) return Vector2.Zero;   // hold the strike pose a moment
        _bossMove = -1;
        return Vector2.Zero;
    }

    readonly System.Collections.Generic.HashSet<Node2D> _struckBy = new();

    void BossMoveFire(int i)
    {
        var c = BossTint;
        float dmg = Damage;
        switch (BossStyle, i)
        {
            case (DungeonStyle.Catacomb, 0):
            case (DungeonStyle.Ruins, 0):
            case (DungeonStyle.Forge, 0):
            case (DungeonStyle.Clockwork, 1):
                Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -10)).Round(), Dir = _lungeDir, Radius = 40, Tint = c });
                Area.Game.Hud.Shake();
                break;
            case (DungeonStyle.IceCave, 2):
                Area.Game.Hud.Shake();
                for (int k = 0; k < 12; k++)
                    Area.SpawnProjectile(Position + new Vector2(0, -14), Vector2.FromAngle(k * Mathf.Tau / 12 + _anim) * 95, dmg * 0.8f, false, sprite: "iceshard");
                break;
            case (DungeonStyle.Catacomb, 2): BossSummon(EnemyKind.Skeleton, 3); break;
            case (DungeonStyle.Cave, 2): BossSummon(EnemyKind.Spider, 4); break;
            case (DungeonStyle.Ruins, 2): BossSummon(EnemyKind.Bandit, 3); break;
            case (DungeonStyle.IceCave, 3): BossSummon(EnemyKind.FrostImp, 2); break;
            case (DungeonStyle.Pyramid, 2): BossSummon(EnemyKind.Scarab, 5); break;
            case (DungeonStyle.Fungal, 2): BossSummon(EnemyKind.Sporeling, 3); break;
            case (DungeonStyle.Clockwork, 3): BossSummon(EnemyKind.Sentry, 1); break;
            case (DungeonStyle.Abbey, 3): BossSummon(EnemyKind.Ghost, 2); break;
            case (DungeonStyle.Catacomb, 3):
                for (int k = 0; k < 16; k++)
                    Area.SpawnProjectile(Position + new Vector2(0, -14), Vector2.FromAngle(k * Mathf.Tau / 16 + _anim) * 85, dmg * 0.9f, false, sprite: "holy", glow: c);
                break;
            case (DungeonStyle.Cave, 1):
                for (int k = 0; k < 3; k++) Area.SpawnProjectile(Position + new Vector2(0, -12), (_bossAt - Position).Normalized().Rotated((k - 1) * 0.3f) * 120, 0, false, sprite: "spore", glow: new Color(0.9f, 0.9f, 0.85f)).Life = 0.6f;
                break;
            case (DungeonStyle.Pyramid, 0):
                Area.Player.Slow(0.55f, 3f);
                for (int k = 0; k < 18; k++)
                    Area.SpawnProjectile(Position + new Vector2(0, -14), Vector2.FromAngle(k * Mathf.Tau / 18 + _anim) * 70, dmg * 0.8f, false, sprite: "stone");
                break;
            case (DungeonStyle.Pyramid, 3):
                Area.SpawnEffect(Position, 2.5f, c);
                Position = _bossAt;
                _brain.Reset();
                Area.SpawnEffect(Position, 2.5f, c);
                break;
            case (DungeonStyle.Forge, 2):
                _struckBy.Clear();
                _bossStep = 1;
                break;
            case (DungeonStyle.Clockwork, 2):
                Area.SpawnProjectile(Position + new Vector2(0, -16), Lead(_target, 190).Normalized() * 190, dmg * 1.2f, false, sprite: "stone", glow: c);
                break;
            case (DungeonStyle.Forge, 3):
                for (int k = 0; k < 14; k++)
                    Area.SpawnProjectile(Position + new Vector2(0, -14), Vector2.FromAngle(k * Mathf.Tau / 14) * 85, dmg, false, sprite: "fireball");
                break;
            case (DungeonStyle.Abbey, 0):
            {
                var spot = Area.RandomWalkableNear(_target.Position, 34, 60);
                var old = Position;
                Position = spot;
                _brain.Reset();
                Area.SpawnEffect(old, 2f, c);
                Area.SpawnEffect(Position, 2f, c);
                foreach (var at in new[] { old, (old + spot) / 2, _target.Position })
                    BossRing(at, 18, 0.8f, dmg * 1.3f, new Color(0.85f, 0.15f, 0.45f));
                break;
            }
            case (DungeonStyle.Abbey, 2):
                for (int k = 0; k < 10; k++)
                    Area.SpawnProjectile(Position + new Vector2(0, -16), Vector2.FromAngle(k * Mathf.Tau / 10 + _anim) * 80, dmg * 0.9f, false, sprite: "hexbolt");
                Area.SpawnProjectile(Position + new Vector2(0, -16), Lead(_target, 140).Normalized() * 140, dmg, false, sprite: "hexbolt");
                break;
        }
    }

    void BossSummon(EnemyKind kind, int n)
    {
        for (int k = 0; k < n; k++)
        {
            var e = Area.SpawnEnemy(kind, Area.RandomWalkableNear(Position, 20, 44), Owner?.Level ?? Level, Owner);
            Owner?.Spawned.Add(e);
            e.Alert(_target, _target.Position);
            Area.SpawnEffect(e.Position, 1f, BossTint);
        }
    }

    /// <summary>A ring on the floor that bursts after a delay (hurts the necromancer and shades inside).</summary>
    void BossRing(Vector2 at, float r, float delay, float dmg, Color c, float slow = 0, bool poison = false)
    {
        var area = Area;
        delay *= Balance.C.EnemyTell;
        Area.Telegraph(at, r, delay, () =>
        {
            if (Dead) return;
            area.SpawnEffect(at, r / 14f, c);
            if (dmg > 0) area.HurtArea(at, r, dmg);
            if (slow > 0 && area.Player.Position.DistanceTo(at) < r + 4) area.Player.Slow(slow, 1.6f);
            if (poison && area.Player.Position.DistanceTo(at) < r + 4) area.Player.Hurt(dmg * 0.3f);
        }, c);
    }

    /// <summary>A lane from a point along a direction that bursts after a delay.</summary>
    void BossLane(Vector2 from, Vector2 dir, float len, float half, float delay, float dmg, Color c, float slow = 0, bool poison = false)
    {
        var area = Area;
        delay *= Balance.C.EnemyTell;
        var lane = Area.Telegraph(from, half, delay, () =>
        {
            if (Dead || dmg <= 0) return;
            area.SpawnEffect(from + dir * len * 0.5f, 1.6f, c);
            bool In(Vector2 p) { var rel = p - from; float a = rel.Dot(dir); return a > 0 && a < len && Mathf.Abs(rel.Cross(dir)) < half + 3; }
            if (In(area.Player.Position))
            {
                area.Player.Hurt(dmg * (poison ? 1.3f : 1f));
                if (slow > 0) area.Player.Slow(slow, 1.6f);
            }
            foreach (var m in area.Minions.ToArray()) if (In(m.Position)) m.Hurt(dmg);
        }, c);
        lane.Line = dir * len;
    }
}
