using System;
using System.Linq;
using Godot;

namespace Necromancer;

public enum EnemyKind
{
    Slime, Wolf, Bandit, Bat, Boss, Guard, Archer, Villager,
    Skeleton, SkelArcher, Spider,          // dungeon dwellers
    Paladin, Ranger, Duelist, Champion,    // heroes: hunters on your trail, and the Dawnblade himself
    Yeti, FrostImp, Mummy, Scarab, FireImp, MagmaGolem,          // dungeon dwellers
    Sporeling, Myconid, Automaton, Sentry, Ghost, Cultist,
    Knight,                                                     // fortress soldiers
    Swordsman, Shieldbearer,                                    // village soldiers (Guard is the spearman)
    Rival,                                                      // a wandering necromancer with a legion of his own
    BoneDragon, Treant, Kraken,                                 // world bosses that roam the overworld
}

/// <param name="Sight">How far it can spot you (only with a clear line of sight).</param>
/// <param name="Reach">Melee reach beyond its radius.</param>
/// <param name="Windup">Telegraph before an attack lands (it flashes red), in seconds.</param>
/// <param name="Cooldown">Time between attacks.</param>
public record EnemyDef(string Sprite, float Hp, float Speed, float Damage, int Xp, double GoldChance, int Gold, bool Ranged,
    float Radius, float Sight, float Reach, float Windup, float Cooldown);

/// <summary>
/// Monsters and the living. They only notice you with a clear line of sight (or when you are right next
/// to them or hit them), hunt your last known position with pathfinding, call their pack, telegraph
/// their attacks, and give up after a while if they lose you.
/// </summary>
public partial class Enemy : CharacterBody2D
{
    public static EnemyDef DefOf(EnemyKind k) => k switch
    {
        EnemyKind.Slime => new("slime", 22, 40, 7, 3, 0.5, 1, false, 6, 130, 7, 0.3f, 1.0f),
        EnemyKind.Wolf => new("wolf", 24, 90, 7, 4, 0.45, 1, false, 6, 170, 7, 0.32f, 1.4f),
        EnemyKind.Bandit => new("bandit", 28, 56, 8, 5, 0.8, 2, false, 6, 180, 8, 0.4f, 1.6f),
        EnemyKind.Bat => new("bat", 14, 100, 6, 3, 0.4, 1, false, 5, 150, 6, 0.22f, 1.2f),
        EnemyKind.Boss => new("boss", 650, 38, 12, 60, 1, 12, true, 14, 300, 8, 0.6f, 1.0f),
        EnemyKind.Guard => new("guard", 66, 50, 13, 8, 0.6, 3, false, 6, 180, 12, 0.4f, 1.3f),          // the spearman
        EnemyKind.Swordsman => new("swordsman", 62, 80, 11, 8, 0.6, 3, false, 6, 180, 12, 0.28f, 0.9f),
        EnemyKind.Shieldbearer => new("shieldbearer", 120, 38, 11, 10, 0.65, 3, false, 7, 180, 9, 0.42f, 1.4f),
        EnemyKind.Archer => new("archer", 30, 56, 8, 6, 0.6, 3, true, 6, 220, 7, 0.38f, 1.7f),
        EnemyKind.Villager => new("villager", 8, 58, 1, 1, 0.5, 1, false, 5, 130, 6, 0.4f, 1.5f),
        EnemyKind.Skeleton => new("skeleton_warrior", 34, 50, 10, 6, 0.55, 2, false, 6, 170, 9, 0.42f, 1.3f),
        EnemyKind.SkelArcher => new("skeleton_archer", 22, 48, 8, 6, 0.55, 2, true, 6, 230, 7, 0.5f, 1.9f),
        EnemyKind.Spider => new("spider", 20, 96, 7, 5, 0.45, 1, false, 6, 160, 7, 0.28f, 1.2f),
        EnemyKind.Paladin => new("paladin", 320, 62, 16, 90, 1, 25, false, 7, 400, 12, 0.5f, 1.1f),
        EnemyKind.Ranger => new("ranger", 210, 78, 12, 90, 1, 25, true, 6, 400, 7, 0.35f, 0.9f),
        EnemyKind.Duelist => new("duelist", 230, 88, 14, 90, 1, 25, false, 6, 400, 10, 0.3f, 0.9f),
        EnemyKind.Champion => new("champion", 3600, 72, 24, 600, 1, 60, false, 12, 420, 16, 0.35f, 1.0f),
        EnemyKind.Yeti => new("yeti", 60, 52, 13, 9, 0.6, 3, false, 7, 170, 10, 0.5f, 1.5f),
        EnemyKind.FrostImp => new("frost_imp", 22, 62, 7, 6, 0.5, 2, true, 5, 220, 7, 0.4f, 1.8f),
        EnemyKind.Mummy => new("mummy", 55, 34, 11, 8, 0.6, 3, false, 6, 160, 9, 0.5f, 1.5f),
        EnemyKind.Scarab => new("scarab", 8, 105, 4, 2, 0.25, 1, false, 4, 150, 5, 0.2f, 0.9f),
        EnemyKind.FireImp => new("fire_imp", 22, 66, 8, 6, 0.5, 2, true, 5, 220, 7, 0.4f, 1.9f),
        EnemyKind.MagmaGolem => new("magma_golem", 80, 36, 14, 10, 0.7, 4, false, 7, 160, 10, 0.55f, 1.7f),
        EnemyKind.Sporeling => new("sporeling", 14, 70, 14, 4, 0.35, 1, false, 5, 150, 6, 0.6f, 1.0f),
        EnemyKind.Myconid => new("myconid", 34, 44, 9, 7, 0.55, 2, true, 6, 210, 8, 0.6f, 2.2f),
        EnemyKind.Automaton => new("automaton", 54, 60, 11, 8, 0.6, 3, false, 6, 180, 9, 0.4f, 1.3f),
        EnemyKind.Sentry => new("sentry", 40, 0, 7, 7, 0.6, 3, true, 6, 240, 7, 0.45f, 2.0f),
        EnemyKind.Ghost => new("ghost", 26, 58, 9, 6, 0.4, 2, false, 5, 190, 8, 0.4f, 1.4f),
        EnemyKind.Cultist => new("cultist", 28, 52, 10, 7, 0.65, 3, true, 6, 220, 7, 0.5f, 2.4f),
        EnemyKind.Knight => new("knight", 90, 58, 14, 12, 0.7, 4, false, 7, 190, 10, 0.4f, 1.2f),
        EnemyKind.Rival => new("rival", 300, 60, 13, 150, 1, 30, true, 6, 300, 7, 0.45f, 1.5f),
        EnemyKind.BoneDragon => new("bone_dragon", 2200, 74, 24, 500, 1, 90, false, 20, 320, 18, 0.6f, 1.4f),
        EnemyKind.Treant => new("treant", 2600, 36, 22, 450, 1, 70, false, 18, 260, 18, 0.7f, 1.6f),
        EnemyKind.Kraken => new("kraken", 2400, 0, 23, 480, 1, 80, false, 20, 300, 26, 0.6f, 1.5f),
        _ => throw new ArgumentOutOfRangeException(nameof(k)),
    };

    enum Mode { Idle, Chase, Windup, Lunge, Recover, Dodge }

    public Area Area;
    public Structure Owner; // crypt or village this enemy belongs to, if any
    public EnemyKind Kind;
    public EnemyDef Def;
    public float Hp, MaxHp;
    public bool Dead;
    public Minion LastHitBy; // the shade that struck it last (for kill XP)
    public Vector2 Home;
    /// <summary>Fortress tower archers: never stray more than a step from their post.</summary>
    public bool Stationed;
    public float Radius => Def.Radius;
    public bool IsVillageFolk => Kind is EnemyKind.Guard or EnemyKind.Swordsman or EnemyKind.Shieldbearer or EnemyKind.Archer or EnemyKind.Villager or EnemyKind.Knight && Owner != null && Owner.Living;
    public bool IsHero => Kind is EnemyKind.Paladin or EnemyKind.Ranger or EnemyKind.Duelist or EnemyKind.Champion;
    public bool IsBig => Kind is EnemyKind.Boss or EnemyKind.Champion || IsWorldBoss;
    /// <summary>The Bone Dragon, the Treant and the Kraken, who roam the overworld.</summary>
    public bool IsWorldBoss => IsWorldBossKind(Kind);
    public static bool IsWorldBossKind(EnemyKind k) => k is EnemyKind.BoneDragon or EnemyKind.Treant or EnemyKind.Kraken;
    /// <summary>Gets the boss bar when it fights you.</summary>
    public bool ShowsBar => IsBig || IsHero || Kind == EnemyKind.Rival;
    public int Level = 1;
    public float Armor;          // fraction of damage ignored
    public string HeroName;      // hunters are named
    public string SpriteName;
    public int Pose = -1;        // sprite frame override while a hero performs a move
    public int XpValue => Kind == EnemyKind.Champion ? Def.Xp : (int)(Def.Xp * (1 + 0.25f * (Level - 1)));
    public string DisplayName => HeroName ?? Kind switch
    {
        EnemyKind.Champion => "Aurelion the Dawnblade",
        EnemyKind.Boss => Bosses.Of(Owner?.Style).Name,
        EnemyKind.FrostImp => "Frost imp",
        EnemyKind.FireImp => "Fire imp",
        EnemyKind.MagmaGolem => "Magma golem",
        EnemyKind.Guard => "Spearman",
        EnemyKind.BoneDragon => "The Bone Dragon",
        EnemyKind.Treant => "The Elder Treant",
        EnemyKind.Kraken => "The Kraken",
        _ => Kind.ToString(),
    };
    public bool Aggro => _target != null;
    public Node2D Target => _target;
    public int Dodges, Dashes; // for the autotest

    Sprite2D _sprite;
    Brain _brain;
    Node2D _target;
    Vector2 _lastSeen, _lungeDir, _wander;
    Mode _mode;
    float _modeTime, _attackTimer, _shootTimer, _summonTimer, _chargeTimer, _flash, _anim, _sense, _lost, _strafeTimer, _wanderTimer;
    float _poisonTime, _poisonDps;
    float _speedScale = 1, _dmgScale = 1;
    int _strafe = 1;
    // Simple attack patterns: what the current windup will turn into, and counters for combos.
    enum Special { None, Leap, Knife, Chop, Bash, Combo, Slam, Wrap, Charge, Burst }
    Special _special;
    int _swings, _shots;
    Vector2 _leapAt;
    public int SpecialMoves; // autotest: how many patterned attacks this enemy has used
    bool _lungeHit, _charging;
    float _dodgeCooldown, _dodgeDelay, _orbit = 1, _slamTimer = 5, _spreadTimer = 3;
    Vector2 _dodgeDir;

    float DodgeChance => Kind switch
    {
        EnemyKind.Bandit => 0.55f, EnemyKind.Bat => 0.45f, EnemyKind.Archer => 0.4f, EnemyKind.Wolf => 0.35f,
        EnemyKind.Boss => 0.2f, EnemyKind.Guard => 0.15f, EnemyKind.Villager => 0.2f, EnemyKind.Spider => 0.4f,
        EnemyKind.SkelArcher => 0.2f, EnemyKind.Ranger => 0.6f, EnemyKind.Duelist => 0.6f, EnemyKind.Paladin => 0.1f,
        EnemyKind.Champion => 0.3f, EnemyKind.FrostImp => 0.35f, EnemyKind.FireImp => 0.35f, EnemyKind.Scarab => 0.3f,
        EnemyKind.Cultist => 0.3f, EnemyKind.Myconid => 0.15f, EnemyKind.Knight => 0.1f, EnemyKind.Swordsman => 0.3f, _ => 0f,
    };

    HeroAi _hero;

    /// <summary>A bolt is flying at us: maybe sidestep it, after a short reaction time.</summary>
    public void TryDodge(Vector2 shotDir, float eta)
    {
        if (Dead || Kind == EnemyKind.Boss || _dodgeCooldown > 0 || _mode is Mode.Windup or Mode.Lunge or Mode.Dodge || Area.Peaceful(this) || (_hero?.Busy ?? false)) return;
        if (eta < 0.1f || Area.Rng.NextDouble() > DodgeChance) return;
        _dodgeCooldown = 1.3f;
        var side = shotDir.Orthogonal() * (Area.Rng.Next(2) * 2 - 1);
        if (!Nav.WalkLine(Area, Position, Position + side * 18)) side = -side;
        _dodgeDir = side;
        _dodgeDelay = Math.Min(0.1f, eta * 0.4f);
    }

    /// <summary>Monsters scale with the level of the place they live in, not with you: out-level a dungeon and it gets easy.</summary>
    public void Setup(Area area, EnemyKind kind, int level)
    {
        Area = area;
        Kind = kind;
        var B = Balance.C;
        var d = DefOf(kind);
        Def = d with { Windup = d.Windup * B.EnemyWindup, Cooldown = d.Cooldown * B.EnemyCooldown };   // everyone strikes faster
        Level = Math.Max(1, level);
        bool fixedStats = kind == EnemyKind.Champion;
        MaxHp = Hp = Def.Hp * (fixedStats ? B.ChampionPower : 1 + 0.2f * (Level - 1));
        _dmgScale = fixedStats ? B.ChampionPower : 1 + 0.12f * (Level - 1);
        if (kind == EnemyKind.Paladin) Armor = 0.25f;
        if (kind == EnemyKind.Champion) Armor = 0.2f;
        if (kind == EnemyKind.Automaton) Armor = 0.25f;
        if (kind == EnemyKind.Sentry) Armor = 0.3f;
        if (kind == EnemyKind.Knight) Armor = 0.35f;
        if (kind == EnemyKind.Shieldbearer) Armor = 0.15f;
        if (kind == EnemyKind.MagmaGolem) Armor = 0.15f;
        _speedScale = 0.92f + (float)area.Rng.NextDouble() * 0.16f;
        _shootTimer = (kind == EnemyKind.Bandit ? 0.2f : 1f) + (float)area.Rng.NextDouble() * (kind == EnemyKind.Bandit ? 0.5f : 1.5f); // bandits open with a thrown knife
        _summonTimer = 6;
        _chargeTimer = kind == EnemyKind.Guard ? 0.8f + (float)area.Rng.NextDouble() : 4;   // spearmen open with a charge
        _strafe = area.Rng.Next(2) * 2 - 1;
    }

    public float Damage => Def.Damage * _dmgScale;

    /// <summary>Softens a monster (starter dungeons): HP and damage times the factors.</summary>
    public void Soften(float hp, float dmg)
    {
        MaxHp *= hp;
        Hp = MaxHp;
        _dmgScale *= dmg;
    }

    public override void _Ready()
    {
        CollisionLayer = 4;
        MotionMode = MotionModeEnum.Floating; // top-down: no floors or ceilings, so corners never wedge the body
        CollisionMask = IsGhost || Kind is EnemyKind.BoneDragon or EnemyKind.Kraken ? 0u : 1u;   // ghosts drift through walls, the dragon flies, the kraken lurks in the water
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = IsBig ? 9 : 4 }, Position = new Vector2(0, -3) });
        string sprite = SpriteName = Kind == EnemyKind.Boss ? Bosses.Of(Owner?.Style).Sprite : Def.Sprite;
        _sprite = Art.Sprite(sprite, Art.Frames(sprite));
        if (Kind == EnemyKind.Bat) _sprite.Offset += new Vector2(0, -6);
        if (Band != null && Kind != EnemyKind.Rival) _sprite.Material = Art.RivalShadowMaterial;   // the rival's shadows burn crimson
        AddChild(Art.Shadow(IsBig));
        AddChild(_sprite);
        _brain = new Brain(Area, this);
        if (IsHero) _hero = new HeroAi(this);
        if (Kind == EnemyKind.Boss) ApplyBossStats();
        if (Kind == EnemyKind.Champion)
            AddChild(new PointLight2D { Texture = Art.LightTexture, Color = new Color(1f, 0.85f, 0.45f), Energy = 1.1f, TextureScale = 0.9f, Position = new Vector2(0, -16) });
        if (Home == Vector2.Zero) Home = Position;
    }

    public void Flash()
    {
        _flash = 0.12f;
        _squash = 1;
    }

    float _squash;   // 1 right after a hit, easing back to 0

    /// <summary>Frames of the walk cycle: heroes keep their extra frames for poses.</summary>
    /// <summary>Boss strips (9 frames): 0-3 walk, 4-5 a looping wind-up, 6-8 the strike played once.</summary>
    public static int BossFrame(int pose, float t, float anim) => pose == 4 ? 4 + (int)(anim * 8) % 2 : 6 + Math.Min(2, (int)(t * 11));

    int _lastPose = -1;
    float _poseT;

    public static int WalkFrames(EnemyKind k, int frames) =>
        k is EnemyKind.Paladin or EnemyKind.Ranger or EnemyKind.Duelist or EnemyKind.Champion ? 2 : k == EnemyKind.Shieldbearer || k == EnemyKind.Rival || ((k == EnemyKind.Boss || IsWorldBossKind(k)) && frames >= 6) ? 4 : frames;

    /// <summary>Squash and stretch: squashed flat by a hit, crouched in a wind-up, stretched in a lunge.</summary>
    public static Vector2 SquashScale(float hit, bool windup, bool lunge, float t)
    {
        float k = hit * hit;
        var s = new Vector2(1 + 0.22f * k, 1 - 0.2f * k);
        if (windup) s *= new Vector2(1.08f + 0.03f * Mathf.Sin(t * 30), 0.92f);
        else if (lunge) s *= new Vector2(0.9f, 1.1f);
        return s;
    }

    float _slowMult = 1, _slowTime;

    /// <summary>Webbed or staggered by a shade: moves at mult speed for a while.</summary>
    public void Slow(float mult, float time)
    {
        _slowMult = Math.Min(_slowTime > 0 ? _slowMult : 1, mult);
        _slowTime = Math.Max(_slowTime, time);
    }

    public void Poison(float dps)
    {
        _poisonDps = Math.Max(_poisonDps, dps);
        _poisonTime = 3f;
    }

    /// <summary>Something told us where the enemy is (a packmate, an alarm, or getting hit).</summary>
    public void Alert(Node2D target, Vector2 at)
    {
        if (Dead || Area.Peaceful(this)) return;
        if (_target == null) _target = target;
        _lastSeen = at;
        _lost = 0.01f; // known position, not yet seen
        if (_mode == Mode.Idle) _mode = Mode.Chase;
    }

    /// <summary>Forget the current target and go back to idling.</summary>
    public void Calm()
    {
        _target = null;
        _mode = Mode.Idle;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Dead) return;
        float dt = (float)delta;
        var player = Area.Player;
        if (player == null || Position.DistanceTo(player.Position) > (IsHero ? 1400 : IsWorldBoss || Band != null ? 800 : 460)) return;
        if (AegisLeft > 0) AegisLeft -= (float)delta;

        _flash -= dt;
        _attackTimer -= dt;
        _shootTimer -= dt;
        _anim += dt;
        _modeTime -= dt;

        if (_poisonTime > 0)
        {
            _poisonTime -= dt;
            Area.DamageEnemy(this, _poisonDps * dt, DmgSource.Poison);
            if (Dead) return;
        }

        if (_target != null && (!IsInstanceValid(_target) || (_target is Minion dm && dm.Dead) || (_target is Player dp && dp.Dead)))
        {
            _target = null;
            _mode = Mode.Idle;
            _sense = 0;
        }
        Sense(dt);
        _dodgeCooldown -= dt;
        if (_dodgeDelay > 0)
        {
            _dodgeDelay -= dt;
            if (_dodgeDelay <= 0) { _mode = Mode.Dodge; _modeTime = 0.18f; Dodges++; }
        }
        Vector2 move;
        if (_mode == Mode.Dodge)
        {
            move = _dodgeDir;
            if (_modeTime <= 0) _mode = _target != null ? Mode.Chase : Mode.Idle;
        }
        else if (_target == null) move = Idle(dt);
        else if (_hero != null)
        {
            _mode = Mode.Chase;
            (move, _heroSpeed) = _hero.Tick(dt);
        }
        else if (_mode == Mode.Chase && Regroup(dt) is Vector2 back) move = back;   // never mid-swing or winded
        else move = Kind switch
        {
            EnemyKind.Villager => Flee(dt),
            EnemyKind.Archer or EnemyKind.SkelArcher or EnemyKind.FrostImp or EnemyKind.FireImp => Ranged(dt),
            EnemyKind.Sentry => SentryAi(dt),
            EnemyKind.Myconid or EnemyKind.Cultist => CasterAi(dt),
            EnemyKind.Ghost => GhostAi(dt),
            EnemyKind.Bat => BatAi(dt),
            EnemyKind.Boss => BossAi(dt),
            EnemyKind.Guard => SpearAi(dt),
            EnemyKind.Swordsman => SwordAi(dt),
            EnemyKind.Shieldbearer => ShieldAi(dt),
            EnemyKind.Rival => RivalAi(dt),
            EnemyKind.BoneDragon or EnemyKind.Treant or EnemyKind.Kraken => WorldBossAi(dt),
            _ => Melee(dt),
        };
        if (Kind == EnemyKind.Shieldbearer && (_target == null || _mode == Mode.Dodge)) SetShield(false);

        float speed = Def.Speed * _speedScale;
        if (_slowTime > 0) { _slowTime -= (float)delta; speed *= _slowMult; }
        if (_hero != null && _mode == Mode.Chase) speed *= _heroSpeed;
        if (_mode == Mode.Chase) speed *= _gait;
        if (_mode == Mode.Lunge) speed *= _special == Special.Leap ? 4.5f : _charging ? 3.6f : Kind == EnemyKind.Bandit ? 4.2f : 3.2f;
        else if (_mode == Mode.Dodge) speed = Math.Max(speed, 70) * 3f;
        else if (_mode is Mode.Windup) speed = 0;
        else if (_mode == Mode.Recover) speed *= 0.35f;
        if (Kind == EnemyKind.Slime && _mode == Mode.Chase && _anim % 0.9f > 0.45f && _special != Special.Leap) speed *= 0.15f; // hops


        // A tower archer holds its post and shoots from there.
        if (Stationed && Position.DistanceTo(Home) > 10 && (Position + move - Home).Length() > Position.DistanceTo(Home)) move = Vector2.Zero;
        Velocity = move * speed;
        MoveAndSlide();
        _brain.AfterMove(move != Vector2.Zero && speed > 1, dt);

        // Telegraph: a red pulse before every attack, so dodging is fair.
        bool tell = (_mode == Mode.Windup || (_hero?.Telling ?? false)) && (int)(_anim * 16) % 2 == 0;
        _sprite.Modulate = _flash > 0 ? new Color(3, 3, 3) : tell ? new Color(2.2f, 0.6f, 0.6f) :
            (_poisonTime > 0 ? new Color(0.6f, 1.2f, 0.6f) : Colors.White);
        if (Intangible || Aloft) _sprite.Modulate = new Color(_sprite.Modulate, 0.3f);
        bool moving = Velocity.LengthSquared() > 1;
        int walk = WalkFrames(Kind, _sprite.Hframes);
        if (Pose != _lastPose) { _poseT = 0; _lastPose = Pose; } else _poseT += dt;
        _sprite.Frame = (Kind == EnemyKind.Boss || IsWorldBoss) && Pose >= 4 && _sprite.Hframes >= 9 ? BossFrame(Pose, _poseT, _anim)
            : Pose >= 0 && Pose < _sprite.Hframes ? Pose
            : Kind is EnemyKind.Bat or EnemyKind.Slime or EnemyKind.Sentry or EnemyKind.Ghost || moving ? (int)(_anim * (Kind == EnemyKind.Bat ? 8 : 5) * walk / 2f) % walk : 0;
        _squash = Mathf.MoveToward(_squash, 0, dt * 7);
        _sprite.Scale = SquashScale(_squash, _mode == Mode.Windup, _mode == Mode.Lunge, _anim);
        float faceTo = _mode is Mode.Windup or Mode.Lunge ? _lungeDir.X : Velocity.X;
        if (_hero != null) faceTo = _hero.Facing.X;
        if (_target != null && Def.Ranged && _mode == Mode.Chase) faceTo = _target.Position.X - Position.X;
        if (Mathf.Abs(faceTo) > 0.5f) _sprite.FlipH = Kind == EnemyKind.Wolf ? faceTo > 0 : faceTo < 0;
    }

    bool CanSee(Node2D t)
    {
        float d = Position.DistanceTo(t.Position);
        if (d > Def.Sight) return false;
        if (IsGhost) return true;   // walls don't hide you from the dead
        if (d < 30) return !Nav.CrossesFortressWall(Area, Position, t.Position);   // right next to you, unless a fortress wall is between
        return Nav.Sight(Area, Position + new Vector2(0, -6), t.Position + new Vector2(0, -6));
    }

    void Sense(float dt)
    {
        _sense -= dt;
        if (_sense > 0) return;
        _sense = 0.2f;
        if (Area.Peaceful(this)) { _target = null; return; }
        if (IsHero)
        {
            // Heroes are trackers: they always know where the necromancer is, and only care about them.
            var pl = Area.Player;
            if (pl.Dead) { _target = null; return; }
            if (Kind == EnemyKind.Champion && _target == null && !CanSee(pl) && Position.DistanceTo(Home) < 4) return; // waits on his throne
            bool first = _target == null;
            _target = pl;
            _lastSeen = pl.Position;
            _lost = CanSee(pl) ? 0 : 0.01f;
            if (_mode == Mode.Idle) _mode = Mode.Chase;
            if (first) Area.Game.OnHeroEngaged(this);
            return;
        }
        Node2D best = null;
        float bestD = float.MaxValue;
        var p = Area.Player;
        if (!p.Dead && CanSee(p)) { best = p; bestD = TargetScore(p, Position.DistanceTo(p.Position)); }
        if (Kind != EnemyKind.Bat) // bats go for the necromancer and keep away from minions
            foreach (var m in Area.Minions)
            {
                float d = TargetScore(m, Position.DistanceTo(m.Position));
                if (d < bestD * 0.8f && CanSee(m)) { best = m; bestD = d; }
            }
        // Stick with the current target unless the new one is much closer.
        if (_target != null && IsInstanceValid(_target) && best != null && best != _target && CanSee(_target) &&
            TargetScore(_target, Position.DistanceTo(_target.Position)) < bestD * 1.5f) best = _target;
        if (best != null)
        {
            bool fresh = _target == null;
            _target = best;
            _lastSeen = best.Position;
            _lost = 0;
            if (_mode == Mode.Idle) _mode = Mode.Chase;
            if (fresh) Area.OnEnemySpotted(this, best);
        }
        else if (_target != null)
        {
            if (!IsInstanceValid(_target) || (_target is Minion m && m.Dead)) { _target = null; _mode = Mode.Idle; return; }
            _lost += 0.2f;
            if (_lost > 5f || (_lost > 0.5f && Position.DistanceTo(_lastSeen) < 8 && _lost > 2.5f)) { _target = null; _mode = Mode.Idle; _brain.Reset(); }
        }
    }

    public string DebugState => $"mode {_mode} target {_target?.Name} vis {TargetVisible} atk {_attackTimer:0.0} shoot {_shootTimer:0.0} d {(_target != null ? Position.DistanceTo(_target.Position) : -1):0}";
    public bool TargetVisible => _target != null && _lost == 0;
    public Brain Brain => _brain;
    public int HeroMoves => _hero?.Moves ?? 0;
    public bool HeroPhase2 => _hero?.Phase2 ?? false;
    public System.Collections.Generic.IReadOnlyCollection<string> HeroMovesUsed => (System.Collections.Generic.IReadOnlyCollection<string>)_hero?.Used ?? Array.Empty<string>();
    public float Anim => _anim;
    float _heroSpeed = 1;
    Vector2 Goal => TargetVisible ? _target.Position : _lastSeen;

    Vector2 Idle(float dt)
    {
        _mode = Mode.Idle;
        if (IsWorldBoss) return WorldBossIdle(dt);
        if (Band is { Truce: true }) return TruceWalk(dt);
        _wanderTimer -= dt;
        if (_wanderTimer <= 0)
        {
            _wanderTimer = 1.5f + (float)Area.Rng.NextDouble() * 2.5f;
            var cand = Home + new Vector2((float)Area.Rng.NextDouble() * 96 - 48, (float)Area.Rng.NextDouble() * 64 - 32);
            _wander = Area.Rng.NextDouble() < 0.35 || !Area.Walkable(Area.ToTile(cand)) ? Position : cand;
        }
        if (Position.DistanceTo(_wander) < 4) return Vector2.Zero;
        return _brain.Toward(_wander, dt) * 0.45f;
    }

    Vector2 Melee(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        bool lunger = Kind is EnemyKind.Wolf or EnemyKind.Bandit or EnemyKind.Spider or EnemyKind.Scarab or EnemyKind.Sporeling;
        switch (_mode)
        {
            case Mode.Windup:
                if (_modeTime > 0) return Vector2.Zero;
                if (_special != Special.None) return ResolveSpecial(to, dist);
                if (lunger)
                {
                    _mode = Mode.Lunge;
                    Dashes++;
                    _modeTime = Kind == EnemyKind.Bandit ? 0.28f : 0.24f;
                    _lungeHit = false;
                    return _lungeDir;
                }
                // Swing: lands only if the target is still in reach (step out of it to dodge).
                Swing(dist, Damage);
                _mode = Mode.Recover;
                _modeTime = 0.35f;
                return Vector2.Zero;
            case Mode.Lunge:
                if (_special == Special.Leap)
                {
                    if (_modeTime > 0 && Position.DistanceTo(_leapAt) > 3) return _lungeDir;
                    _special = Special.None;
                    // A second leap straight after the first.
                    if (_chainLeft > 0 && TargetVisible && Position.DistanceTo(_target.Position) < 110) { _chainLeft--; StartLeap(T(0.3f)); return Vector2.Zero; }
                    _mode = Mode.Recover;
                    _modeTime = 0.6f;
                    return Vector2.Zero;
                }
                // The blade cuts everything along the dash.
                if (!_lungeHit && dist < Radius + (Kind == EnemyKind.Bandit ? 11 : 8))
                {
                    _lungeHit = true;
                    HitTarget(_special == Special.Bash ? Damage * 0.8f : Damage * 1.5f);
                }
                if (_modeTime > 0) return _lungeDir;
                bool wasCharge = _charging, wasBash = _special == Special.Bash;
                _special = Special.None;
                _charging = false;
                if (ChainNext(wasCharge)) return Vector2.Zero;   // the second lunge or charge
                if (wasBash && Kind == EnemyKind.Knight) { KnightCleave(); return Vector2.Zero; }
                _mode = Mode.Recover;
                _modeTime = 0.45f;
                return Vector2.Zero;
            case Mode.Recover:
                if (_modeTime > 0) return dist > 0.1f ? to / dist : Vector2.Zero;
                break;
        }
        _mode = Mode.Chase;
        // Bandits throw a knife when you keep your distance.
        if (Kind == EnemyKind.Bandit && TargetVisible && _shootTimer <= 0 && dist > 90 && dist < 170 && TryStartSpecial(dist)) return Vector2.Zero;
        if (TargetVisible && _attackTimer <= 0)
        {
            bool inReach = dist < Radius + Def.Reach + 2;
            float maxLunge = Kind == EnemyKind.Bandit ? 100 : 70;
            bool lungeRange = lunger && dist > 22 && dist < maxLunge && Nav.WalkLine(Area, Position, _target.Position);
            if (TryStartSpecial(dist)) return Vector2.Zero;
            if (inReach || lungeRange)
            {
                _swings++;
                _mode = Mode.Windup;
                _modeTime = Def.Windup;
                _attackTimer = Def.Cooldown;
                _chainLeft = lunger ? LungeChain : 0;
                _lungeDir = Lead(_target, lunger ? 160 : 999).Normalized();
                return Vector2.Zero;
            }
        }
        // Bandits weave as they close in, so they are hard to line up.
        if (Kind == EnemyKind.Bandit && TargetVisible && dist > 100 && Nav.WalkLine(Area, Position, _target.Position))
            return (to / dist + (to / dist).Orthogonal() * Mathf.Sin(_anim * 3) * 0.7f).Normalized();
        // Wolves fan out and come at you from the side instead of queueing in a line.
        if (Kind == EnemyKind.Wolf && TargetVisible && dist < 90 && dist > 40 && Nav.WalkLine(Area, Position, _target.Position))
            return (to / dist + (to / dist).Orthogonal() * _strafe * 0.8f).Normalized();
        if (TargetVisible && dist < Radius + Def.Reach - 1) return Vector2.Zero;
        return Approach(dt, dist);
    }

    Vector2 Ranged(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        var dir = dist > 0.01f ? to / dist : Vector2.Zero;
        if (_mode == Mode.Windup)
        {
            if (_modeTime > 0) return Vector2.Zero;
            if (TargetVisible)
            {
                float speed = ShotSpeed;
                Volley(Lead(_target, speed).Normalized(), speed);   // a double shot, every third a fan of five
            }
            _mode = Mode.Chase;
            return Vector2.Zero;
        }
        _mode = Mode.Chase;
        if (!TargetVisible) return _brain.Toward(_lastSeen, dt);
        if (_shootTimer <= 0 && dist < Def.Sight)
        {
            _shootTimer = Def.Cooldown * (0.85f + (float)Area.Rng.NextDouble() * 0.3f);
            _mode = Mode.Windup;
            _modeTime = Def.Windup * ((_shots + 1) % 3 == 0 ? 1.6f : 1f); // the volley takes longer to draw
            return Vector2.Zero;
        }
        if (Shelter(dt) is Vector2 behind) return behind;
        _strafeTimer -= dt;
        if (_strafeTimer <= 0) { _strafeTimer = 0.8f + (float)Area.Rng.NextDouble() * 1.2f; _strafe = -_strafe; }
        if (dist > 125) return _brain.Toward(_target.Position, dt);
        Vector2 want = dist < 65 ? -dir + dir.Orthogonal() * _strafe * 0.5f   // back off, sideways
                                 : dir.Orthogonal() * _strafe;                // circle at range
        want = want.Normalized();
        if (!Nav.WalkLine(Area, Position, Position + want * 14)) { _strafe = -_strafe; want = dir.Orthogonal() * _strafe; }
        return want * (Hp < MaxHp * 0.4f ? 1f : 0.7f);
    }

    /// <summary>Bats circle you, then suddenly dive in. They veer away from minions.</summary>
    Vector2 BatAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        var dir = dist > 0.01f ? to / dist : Vector2.Zero;
        switch (_mode)
        {
            case Mode.Windup:
                if (_modeTime > 0) return -dir * 0.3f;
                _lungeDir = Lead(_target, 300).Normalized();   // aimed at the last moment
                _mode = Mode.Lunge;
                _modeTime = 0.3f;
                _lungeHit = false;
                return _lungeDir;
            case Mode.Lunge:
                if (!_lungeHit && dist < Radius + 8) { _lungeHit = true; HitTarget(Damage * 1.5f); }
                if (_modeTime > 0) return _lungeDir;
                _mode = Mode.Recover;
                _modeTime = 0.3f;
                _orbit = -_orbit;
                return -dir;
            case Mode.Recover:
                if (_modeTime > 0) return -dir;
                if (ChainNext(false)) return Vector2.Zero;   // the second dive
                break;
        }
        _mode = Mode.Chase;
        if (!TargetVisible) return _brain.Toward(_lastSeen, dt);
        if (_attackTimer <= 0 && dist < 80)
        {
            _attackTimer = Def.Cooldown + (float)Area.Rng.NextDouble() * 1.4f;
            _chainLeft = 1;
            _mode = Mode.Windup;
            _modeTime = Def.Windup;
            _lungeDir = Lead(_target, 300).Normalized();
            return Vector2.Zero;
        }
        // Orbit at a distance, flipping direction now and then.
        var want = dir.Orthogonal() * _orbit + dir * Mathf.Clamp((dist - 48) / 30f, -1, 1);
        foreach (var m in Area.Minions)
        {
            var away = Position - m.Position;
            float d = away.Length();
            if (d < 50 && d > 0.1f) want += away / d * (50 - d) / 25f;
        }
        if (Area.Rng.NextDouble() < dt * 0.4f) _orbit = -_orbit;
        want += new Vector2(Mathf.Sin(_anim * 5), Mathf.Cos(_anim * 4)) * 0.3f;
        return want.LengthSquared() > 0.01f ? want.Normalized() : Vector2.Zero;
    }

    Vector2 Flee(float dt)
    {
        _mode = Mode.Chase;
        var away = Position - _target.Position;
        float dist = away.Length();
        if (dist > 170) return Idle(dt);
        // Frightened folk hurl stones over their shoulder as they run.
        if (TargetVisible && _shootTimer <= 0 && dist > 30 && dist < 130)
        {
            _shootTimer = 1.6f + (float)Area.Rng.NextDouble() * 1.4f;
            SpecialMoves++;
            Area.SpawnProjectile(Position + new Vector2(0, -6), Lead(_target, 120).Normalized() * 120, Damage + 2, false, sprite: "stone");
        }
        away = away.Normalized();
        for (int i = 0; i < 5; i++)
        {
            float ang = i switch { 0 => 0, 1 => 0.8f, 2 => -0.8f, 3 => 1.6f, _ => -1.6f };
            var cand = Position + away.Rotated(ang) * 48;
            if (Nav.WalkLine(Area, Position, cand)) return _brain.Toward(cand, dt);
        }
        // Cornered: jab at whatever has them trapped.
        if (dist < Radius + Def.Reach + 4 && _attackTimer <= 0)
        {
            _attackTimer = Def.Cooldown;
            SpecialMoves++;
            Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -6)).Round(), Dir = -away, Radius = 12 });
            HitTarget(Damage + 3);
        }
        return _brain.Toward(Home, dt);
    }

    void Swing(float dist, float dmg)
    {
        var dir = _lungeDir == Vector2.Zero ? Vector2.Right : _lungeDir;
        if (Kind is EnemyKind.Shieldbearer or EnemyKind.Skeleton)
            Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -6)).Round(), Dir = dir, Radius = Radius + Def.Reach });
        if (dist < Radius + Def.Reach + 5 && Nav.Sight(Area, Position, _target.Position)) HitTarget(dmg);
    }

    /// <summary>Picks a patterned attack instead of the plain one, when the moment is right.</summary>
    bool TryStartSpecial(float dist)
    {
        bool clear = Nav.WalkLine(Area, Position, _target.Position);
        if (TryPatternMove(dist, clear) || TryNewSpecial(dist, clear)) return true;
        switch (Kind)
        {
            case EnemyKind.Bandit when dist > 90 && dist < 170 && _shootTimer <= 0 && Nav.Sight(Area, Position, _target.Position):
                _special = Special.Knife;
                _shootTimer = 3.5f;
                return Begin(T(0.3f), Lead(_target, 190).Normalized());
            case EnemyKind.Skeleton when dist < Radius + Def.Reach + 8 && _swings % 2 == 1:
            {
                // Overhead chop: slower, telegraphed on the ground in front of it, hits harder in an area.
                _special = Special.Chop;
                _swings++;
                _chainLeft = 1;   // a quick cut follows the chop
                var dir = Lead(_target, 999).Normalized();
                var at = Position + dir * 14;
                float dmg = Damage * 1.5f;
                Area.Telegraph(at, 13, T(0.65f), () =>
                {
                    if (Dead) return;
                    Area.Entities.AddChild(new SlashFx { Position = (at + new Vector2(0, -6)).Round(), Dir = dir, Radius = 14 });
                    Area.HurtArea(at, 13, dmg);
                });
                return Begin(T(0.65f), dir);
            }
        }
        return false;
    }

    bool Begin(float windup, Vector2 dir)
    {
        SpecialMoves++;
        _mode = Mode.Windup;
        _modeTime = windup;
        _attackTimer = Def.Cooldown;
        _lungeDir = dir;
        return true;
    }

    Vector2 ResolveSpecial(Vector2 to, float dist)
    {
        switch (_special)
        {
            case Special.Leap:
                _mode = Mode.Lunge;
                _modeTime = Position.DistanceTo(_leapAt) / (Def.Speed * _speedScale * 4.5f) + 0.05f;
                return _lungeDir;
            case Special.Bash:
                _mode = Mode.Lunge;
                _modeTime = 0.14f;
                _lungeHit = false;
                return _lungeDir;
            case Special.Charge:
                _mode = Mode.Lunge;
                _charging = true;
                _modeTime = 0.45f;
                _lungeHit = false;
                Dashes++;
                return _lungeDir;
            case Special.Knife:
                if (TargetVisible && Kind == EnemyKind.Yeti)
                    Area.SpawnProjectile(Position + new Vector2(0, -10), Lead(_target, 150).Normalized() * 150, Damage * 1.1f, false, sprite: "iceshard");
                else if (TargetVisible)
                {
                    var aim = Lead(_target, 190).Normalized();
                    for (int i = -1; i <= 1; i++)   // a fan of three knives
                        Area.SpawnProjectile(Position + new Vector2(0, -6), aim.Rotated(i * 0.18f) * 190, Damage * 0.8f, false, sprite: "knife");
                }
                break;
            case Special.Chop when Kind == EnemyKind.Skeleton && _chainLeft > 0:
                _chainLeft--;
                _special = Special.Combo;
                _mode = Mode.Windup;
                _modeTime = T(0.2f);
                if (TargetVisible) _lungeDir = Lead(_target, 999).Normalized();
                return Vector2.Zero;
            case Special.Combo:
                SpecialMoves++;
                Swing(dist, Damage * 0.9f);
                break;
        }
        _special = Special.None;
        _mode = Mode.Recover;
        _modeTime = 0.4f;
        return Vector2.Zero;
    }

    /// <summary>Where to aim so a shot of the given speed meets a moving target.</summary>
    public Vector2 Lead(Node2D t, float shotSpeed)
    {
        var vel = t is CharacterBody2D b ? b.Velocity : Vector2.Zero;
        var aimAt = t.Position;
        for (int i = 0; i < 2; i++) aimAt = t.Position + vel * (Position.DistanceTo(aimAt) / shotSpeed) * 0.85f;
        var d = aimAt - Position;
        return d.LengthSquared() > 0.01f ? d : Vector2.Right;
    }

    public void HitTarget(float dmg)
    {
        if (_target is Player p) p.Hurt(dmg);
        else if (_target is Minion m) m.Hurt(dmg);
    }
}
