using System;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// A shade in the world: the shadow of a creature you reaped. It keeps that creature's speed, reach and attacks,
/// with stats from its Shade (conversion, rank, level, a share of yours). It holds its place in the formation,
/// charges out to fight, and runs back after the kill. Struck down, it sinks back into storage to mend.
/// </summary>
public partial class Minion : CharacterBody2D
{
    /// <summary>World pixels per formation cell.</summary>
    public const float CellSize = 12;

    public Area Area;
    public Shade Shade;
    public EnemyKind ShadowOf => Shade.Kind;
    public int Level => Shade.Level;
    public FormationSlot Slot; // its place in the formation, or null to hover around the master
    public bool Mega => ShadowOf is EnemyKind.Boss or EnemyKind.Champion || Enemy.IsWorldBossKind(ShadowOf);
    public bool Ranged => ShadowOf is EnemyKind.Boss or EnemyKind.Archer or EnemyKind.SkelArcher or EnemyKind.Ranger
        or EnemyKind.FrostImp or EnemyKind.FireImp or EnemyKind.Myconid or EnemyKind.Cultist or EnemyKind.Sentry or EnemyKind.Rival or EnemyKind.BoneDragon;
    /// <summary>The dungeon boss this shade was, for boss shades (themed name, sprite, summons and moves).</summary>
    public BossVariant Variant => ShadowOf == EnemyKind.Boss ? Bosses.ForShade(Shade.Name) : null;
    /// <summary>What to call this shade in messages.</summary>
    public string Called => !string.IsNullOrEmpty(Shade.Name) ? Shade.Name : Variant != null ? $"the shadow of {Variant.Name}" : Hud.KindName(ShadowOf);
    string ShotSprite => ShadowOf switch
    {
        EnemyKind.FrostImp => "iceshard",
        EnemyKind.FireImp => "fireball",
        EnemyKind.Myconid => "spore",
        EnemyKind.Cultist or EnemyKind.Rival => "hexbolt",
        EnemyKind.BoneDragon => "fireball",
        EnemyKind.Boss => Variant.Shot,
        _ => null,
    };
    public bool Dead;
    public float Hp, MaxHp;

    Sprite2D _sprite;
    float _attackTimer, _anim, _flash, _calm;
    float _slot;
    float _speed;
    bool _facesLeft;

    static Balance B => Balance.C;
    int Rank => Shade.Rank;

    /// <summary>Damage per hit right now: the shade's damage, plus a Captain's aura and the Veil when they apply.</summary>
    public float Damage
    {
        get
        {
            float d = Shade.Damage(Area.Run);
            if (Area.InVeil(Position)) d *= 1 + B.VeilDamage;
            foreach (var o in Area.Minions)
                if (o != this && o.Rank >= 4 && o.Position.DistanceTo(Position) <= B.CaptainRadius) { d *= 1 + B.CaptainAura; break; }
            return d;
        }
    }

    public void Setup(Area area, Shade shade, FormationSlot slot = null)
    {
        Area = area;
        Shade = shade;
        Slot = slot;
        var def = Enemy.DefOf(shade.Kind);
        _speed = Math.Max(def.Speed, 75);
        _facesLeft = shade.Kind == EnemyKind.Wolf;
        MaxHp = shade.MaxHp(area.Run);
        Hp = MaxHp;
        _slot = (float)(area.Rng.NextDouble() * Mathf.Tau);
    }

    /// <summary>After a level-up: max HP grows and the gain is healed.</summary>
    public void Refresh()
    {
        float old = MaxHp;
        MaxHp = Shade.MaxHp(Area.Run);
        Hp = Mathf.Min(MaxHp, Hp + Mathf.Max(0, MaxHp - old));
    }

    /// <summary>Wights and above drink a share of the damage they deal.</summary>
    /// <summary>Autotest: total damage this shade has dealt.</summary>
    public float DamageDealt;
    public string DebugFoe => _foe == null ? "none" : $"{_foe.Kind} at {Position.DistanceTo(_foe.Position):0}";

    public void OnDealtDamage(float dmg)
    {
        DamageDealt += dmg;
        if (Rank >= 2) Hp = Mathf.Min(MaxHp, Hp + dmg * B.WightLifesteal);
    }

    float SpeedMult => 1 + (Rank >= 1 ? B.RevenantSpeed : 0) + (Area.InVeil(Position) ? B.VeilSpeed : 0);
    float HasteMult => Rank >= 3 ? 1 + B.DreadHaste : 1;

    /// <summary>A Deathlord's melee blow splashes onto foes around the target.</summary>
    void Strike(Enemy enemy, float dmg)
    {
        _calm = 0;
        Area.DamageEnemy(enemy, dmg, DmgSource.Minion, this);
        if (Rank < 5) return;
        foreach (var o in Area.Enemies.ToArray())
            if (o != enemy && !o.Dead && !Area.Peaceful(o) && o.Position.DistanceTo(enemy.Position) <= B.DeathlordCleaveRadius + o.Radius)
                Area.DamageEnemy(o, dmg * B.DeathlordCleave, DmgSource.Minion, this);
    }

    /// <summary>Where this minion's formation slot is right now: it turns with the necromancer's facing.</summary>
    public Vector2 SlotPosition()
    {
        var player = Area.Player;
        if (Slot == null) return player.Position + Vector2.FromAngle(_slot) * (18 + Area.Minions.IndexOf(this) % 3 * 8);
        return player.Position + FormationOffset(Slot.Cell, player.Facing);
    }

    public static Vector2 FormationOffset(Vector2I cell, Vector2 facing)
    {
        var right = -facing.Orthogonal();
        return (facing * -cell.Y + right * cell.X) * CellSize;
    }

    public override void _Ready()
    {
        CollisionLayer = 8;
        MotionMode = MotionModeEnum.Floating; // top-down: no floors or ceilings, so corners never wedge the body
        CollisionMask = 1;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 4 }, Position = new Vector2(0, -3) });
        var name = Variant?.Sprite ?? Enemy.DefOf(ShadowOf).Sprite;
        _sprite = Art.Sprite(name, Art.Frames(name));
        _sprite.Material = Art.ShadowMaterial;
        if (ShadowOf == EnemyKind.Bat) _sprite.Offset += new Vector2(0, -6);
        AddChild(Art.Shadow(Mega));
        AddChild(_sprite);
        _sprite.Scale = new Vector2(1, 0.05f);
        var tint = Shade.Risen ? new Color(0.5f, 1f, 0.55f) : new Color(0.7f, 0.45f, 1f);
        var at = Position + new Vector2(0, -2);
        Callable.From(() => Burst.Spawn(Area.Entities, at, tint, Mega ? 26 : 14, 46, 0.7f, up: true, tex: Atmosphere.Soft)).CallDeferred();
    }

    float _rise, _squash;

    public void Hurt(float dmg)
    {
        if (Dead) return;
        if (Area.InVeil(Position)) dmg *= 1 - B.VeilGuard;
        if (ShadowOf == EnemyKind.Shieldbearer) dmg *= 0.7f;   // it still fights behind its shield
        Hp -= dmg;
        _flash = 0.12f;
        _squash = 1;
        _calm = 0;
        if (Hp <= 0) Area.KillMinion(this, false);
    }

    void Face(float dx)
    {
        if (Mathf.Abs(dx) > 1) _sprite.FlipH = _facesLeft ? dx > 0 : dx < 0;
    }

    Brain _brain;
    Enemy _foe;
    public Enemy Foe => _foe;   // autotest
    float _think;

    /// <summary>
    /// Picks what to fight: whatever is attacking the necromancer first, then the closest enemy this minion
    /// (or its master) can actually see. Peaceful villagers are never picked.
    /// </summary>
    Enemy ChooseFoe()
    {
        var player = Area.Player;
        // Summoned allies join their summoner's fight first, and look further for one.
        if (Summoner != null && IsInstanceValid(Summoner) && !Summoner.Dead && Summoner._foe is { Dead: false } shared && IsInstanceValid(shared) && !Area.Peaceful(shared) && (!shared.Stationed || Ranged))
            return shared;
        float range = Summoner != null ? 220 : Ranged ? 170 : 150;
        Enemy best = null;
        float bestScore = float.MaxValue;
        foreach (var e in Area.Enemies)
        {
            if (e.Dead || Area.Peaceful(e)) continue;
            if (e.Stationed && !Ranged) continue;   // archers up on a tower: only shades that shoot can reach them
            float d = Position.DistanceTo(e.Position);
            if (d > range || e.Position.DistanceTo(player.Position) > (Summoner != null ? 300 : 230)) continue;
            bool seen = (d < 28 && !Nav.CrossesFortressWall(Area, Position, e.Position)) || Nav.Sight(Area, Position + new Vector2(0, -6), e.Position + new Vector2(0, -6)) ||
                        Nav.Sight(Area, player.Position + new Vector2(0, -6), e.Position + new Vector2(0, -6));
            if (!seen) continue;
            float score = FoeScore(e, d);
            if (e.Target == player) score *= 0.5f;          // protect the master
            if (e == _foe) score *= 0.7f;                   // don't flip-flop between targets
            if (score < bestScore) { bestScore = score; best = e; }
        }
        return best;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Dead || Area.Player == null) return;
        float dt = (float)delta;
        var run = Area.Run;
        float speedMult = run.MinionSpeedMult * SpeedMult;
        float haste = speedMult * HasteMult;
        if (Shade.Unique && Hp < MaxHp) Hp = Mathf.Min(MaxHp, Hp + MaxHp * B.UniqueRegen * dt);
        // Out of combat, a hurt shade knits itself back together with your mana.
        _calm += dt;
        if (_calm >= B.HealDelay && Hp < MaxHp && run.Mana > 0)
        {
            float heal = Mathf.Min(MaxHp - Hp, MaxHp * B.HealRate * dt);
            if (B.HealManaPerHp > 0) heal = Mathf.Min(heal, run.Mana / B.HealManaPerHp);
            Hp += heal;
            run.Mana -= heal * B.HealManaPerHp;
            Area.HealSpend += heal * B.HealManaPerHp;
        }
        _attackTimer -= dt;
        _flash -= dt;
        _anim += dt;
        _think -= dt;
        _sprite.Modulate = _flash > 0 ? new Color(3, 1, 1) : Shade.Risen ? new Color(0.5f, 1.5f, 0.6f) : Colors.White;   // risen shadows glow green
        _brain ??= new Brain(Area, this);

        var player = Area.Player;
        if (Position.DistanceTo(player.Position) > 320)
        {
            var spot = SlotPosition();
            Position = Area.Walkable(Area.ToTile(spot)) ? spot : player.Position;
            _brain.Reset();
        }

        if (_think <= 0 || _foe == null || !IsInstanceValid(_foe) || _foe.Dead)
        {
            _think = 0.25f;
            _foe = ChooseFoe();
        }
        var enemy = _foe;
        Vector2 move;
        if (Lifetime > 0 && (Lifetime -= dt) <= 0) { Area.Unsummon(this); return; }
        if (Dashing(dt, enemy, out var dashMove)) { move = dashMove; _calm = 0; }
        else if (FallBack(dt, enemy) is Vector2 back) { move = back; Face(back.X); }
        else if (enemy != null && TryAbility(enemy, Position.DistanceTo(enemy.Position), (enemy.Position - Position).Normalized(),
                     Position.DistanceTo(enemy.Position) < 24 || Nav.Sight(Area, Position + new Vector2(0, -6), enemy.Position + new Vector2(0, -6)), Damage, haste, dt))
        {
            move = Dashing(0, enemy, out var m2) ? m2 : Vector2.Zero;
            _calm = 0;
            Face(enemy.Position.X - Position.X);
        }
        else if (enemy != null)
        {
            _calm = 0;   // a foe in sight: no healing until the fight is over
            var to = enemy.Position - Position;
            float dist = to.Length();
            var dir = dist > 0.01f ? to / dist : Vector2.Zero;
            float dmg = Damage;
            bool clear = dist < 24 || Nav.Sight(Area, Position + new Vector2(0, -6), enemy.Position + new Vector2(0, -6));
            if (Ranged)
            {
                if (!clear || dist > 120) move = _brain.Toward(enemy.Position, dt);
                else move = dist < 50 && Nav.WalkLine(Area, Position, Position - dir * 14) ? -dir : Vector2.Zero;
                if (_attackTimer <= 0 && dist < 150 && clear)
                {
                    _attackTimer = (Mega ? 2.2f : 1.4f) / haste;
                    var origin = Position + new Vector2(0, -6);
                    if (Mega)
                        for (int i = 0; i < 8; i++)
                            Area.SpawnProjectile(origin, Vector2.FromAngle(i * Mathf.Tau / 8 + _anim) * 120, dmg * 0.5f, true, Rank >= 5 ? 1 : 0, shadow: true, sprite: ShotSprite, owner: this);
                    else
                    {
                        var vel = enemy.Velocity;
                        var aim = (enemy.Position + vel * (dist / 160f) * 0.8f - Position).Normalized();
                        Area.SpawnProjectile(origin, aim * 160, dmg, true, Rank >= 5 ? 2 : 0, shadow: true, sprite: ShotSprite, owner: this);
                    }
                }
            }
            else
            {
                float reach = enemy.Radius + 8;
                move = dist > reach - 2 ? Surround(enemy, dt, reach) : Vector2.Zero;
                if (dist < reach && clear && _attackTimer <= 0)
                {
                    _attackTimer = 0.8f / haste;
                    if (Summoner != null) Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -6)).Round(), Dir = dir, Radius = 10 });   // a visible blow
                    Strike(enemy, dmg);
                    if (run.PoisonDps > 0 && !enemy.Dead) enemy.Poison(run.PoisonDps);
                }
            }
            // Melee shadows of the boss still hit what they touch.
            if (Mega && dist < enemy.Radius + 14 && _attackTimer <= 0)
            {
                _attackTimer = 0.8f / haste;
                Strike(enemy, dmg);
            }
            Face(to.X);
        }
        else
        {
            // Back to its place in the formation (loosely: it only corrects when it has drifted).
            if (Slot == null) _slot += dt * 0.3f;
            var home = SlotPosition();
            if (!Area.Walkable(Area.ToTile(home))) home = player.Position;
            var to = home - Position;
            float d = to.Length();
            if (d > 48 || (d > 6 && !Nav.WalkLine(Area, Position, home))) move = _brain.Toward(home, dt) * 1.3f;
            else move = d > 4 ? to / d * Mathf.Clamp(d / 24f, 0.25f, 1.4f) : Vector2.Zero;
            Face(move.LengthSquared() > 0.01f ? to.X : player.Facing.X);
        }
        if (ShadowOf == EnemyKind.Bat && move != Vector2.Zero)
            move = (move + new Vector2(Mathf.Sin(_anim * 5), Mathf.Cos(_anim * 4)) * 0.5f).Normalized();
        Velocity = move * _speed * speedMult;
        MoveAndSlide();
        _brain.AfterMove(move != Vector2.Zero, dt);
        bool flutter = ShadowOf is EnemyKind.Bat or EnemyKind.Slime;
        int walk = Enemy.WalkFrames(ShadowOf, _sprite.Hframes);
        _sprite.Frame = flutter || Velocity.LengthSquared() > 1 ? (int)(_anim * (ShadowOf == EnemyKind.Bat ? 8 : 6) * walk / 2f) % walk : 0;
        // A boss's shadow shows its wind-up and strike frames too.
        if (ShadowOf == EnemyKind.Boss && _sprite.Hframes >= 9)
        {
            if (_windT > 0) { _sprite.Frame = Enemy.BossFrame(4, 0, _anim); _strikeT = 0.3f; }
            else if (_strikeT > 0) { _strikeT -= dt; _sprite.Frame = Enemy.BossFrame(5, 0.3f - _strikeT, _anim); }
        }
        // Rising out of the ground when summoned, squashed when struck.
        _rise = Mathf.MoveToward(_rise, 1, dt * 3.5f);
        float up = 1 - (1 - _rise) * (1 - _rise);
        float over = _rise < 1 ? Mathf.Sin(_rise * Mathf.Pi) * 0.15f : 0;
        _squash = Mathf.MoveToward(_squash, 0, dt * 7);
        _sprite.Scale = Enemy.SquashScale(_squash, false, false, _anim) * new Vector2(1 - over * 0.5f, Mathf.Max(0.05f, up + over));
    }
}
