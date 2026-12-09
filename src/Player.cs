using System.Linq;
using Godot;

namespace Necromancer;

public partial class Player : CharacterBody2D
{
    public Main Game;
    public Area Area;
    public bool Dead;
    public bool God; // autotest invulnerability
    public Camera2D Camera;

    Sprite2D _sprite;
    float _boltTimer;
    float _invuln;
    float _dashTime, _dashCooldown;
    Vector2 _dashDir;
    float _animTime;
    float _castTime, _raiseTime, _ghostTimer;

    /// <summary>Fraction of the bolt cooldown still to go, for the ability bar.</summary>
    public float BoltCooldownLeft => Run.BoltCooldown <= 0 ? 0 : Mathf.Clamp(_boltTimer / Run.BoltCooldown, 0, 1);
    public float DashCooldownLeft => Run.DashCooldown <= 0 ? 0 : Mathf.Clamp(_dashCooldown / Run.DashCooldown, 0, 1);
    public int AnimFrame => _sprite.Frame;
    /// <summary>Where the necromancer faces (toward the cursor, smoothed): the front of the legion's formation.</summary>
    public Vector2 Facing = Vector2.Up;

    RunState Run => Game.Run;

    public override void _Ready()
    {
        CollisionLayer = 2;
        MotionMode = MotionModeEnum.Floating; // top-down: no floors or ceilings, so corners never wedge the body
        CollisionMask = 1;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 4.5f }, Position = new Vector2(0, -3) });
        _sprite = Art.Sprite("necro_anim", 8);
        AddChild(Art.Shadow());
        AddChild(_sprite);
        // The camera sits on whole pixels and moves with the player in lockstep. A smoothed camera
        // lands on fractional positions, which makes the pixel-snapped world shimmer and wobble.
        Camera = new Camera2D { TopLevel = true };
        AddChild(Camera);
        SnapCamera();

        var grad = new Gradient();
        grad.SetColor(0, Colors.White);
        grad.SetColor(1, new Color(1, 1, 1, 0));
        var tex = new GradientTexture2D
        {
            Gradient = grad, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 256, Height = 256,
        };

        _light = new PointLight2D { Texture = tex, Energy = 1.15f, TextureScale = 1.3f, Color = new Color(0.8f, 1f, 0.85f), Enabled = false, Position = new Vector2(0, -6) };
        AddChild(_light);
    }

    PointLight2D _light;

    public void SnapCamera() => Camera.GlobalPosition = GlobalPosition.Round();

    /// <summary>The necromancer carries a ghostly aura: faint outdoors, a real light in dark places.</summary>
    public void SetLight(float darkness)
    {
        _light.Enabled = true;
        _light.Energy = Mathf.Lerp(0.35f, 1.15f, darkness) + _castGlow;
        _light.TextureScale = Mathf.Lerp(0.8f, 1.3f, darkness);
    }

    float _castGlow;   // the staff flares when a spell goes off
    float _stepTimer;
    bool _wasRaising;

    public override void _PhysicsProcess(double delta)
    {
        if (Dead || Area == null || Run == null) return;   // Run is briefly unset while the menu swaps runs
        float dt = (float)delta;
        Run.TimeAlive += dt;
        Run.Mana = Mathf.Min(Run.MaxMana, Run.Mana + Run.ManaRegen * dt);
        _invuln -= dt;
        _boltTimer -= dt;
        _dashCooldown -= dt;

        var input = Input.GetVector("move_left", "move_right", "move_up", "move_down");
        if (Input.IsActionJustPressed("dash") && _dashCooldown <= 0 && input != Vector2.Zero)
        {
            _dashTime = 0.15f;
            _dashCooldown = Run.DashCooldown;
            _dashDir = input.Normalized();
            _invuln = Mathf.Max(_invuln, 0.2f);
        }
        _slowTime -= dt;
        float speed = Run.MoveSpeed * (_slowTime > 0 ? _slowMult : 1);
        if (_dashTime > 0)
        {
            _dashTime -= dt;
            Velocity = _dashDir * Run.MoveSpeed * 3.2f;
        }
        else if (OnIce) Velocity = Velocity.Lerp(input * speed * 1.15f, Mathf.Min(1, dt * 2.2f));   // ice: you skate, slow to turn and stop
        else Velocity = input * speed;
        MoveAndSlide();
        SnapCamera();

        var aim = GetGlobalMousePosition();
        var want = aim - GlobalPosition;
        if (want.LengthSquared() > 64) Facing = Facing.Slerp(want.Normalized(), Mathf.Min(1, dt * 3f)).Normalized();
        _sprite.FlipH = aim.X < GlobalPosition.X;
        _castTime -= dt;
        _raiseTime -= dt;
        _animTime += dt;
        _castGlow = Mathf.MoveToward(_castGlow, 0, dt * 3f);
        bool raising = _raiseTime > 0;
        if (raising && !_wasRaising)
        {
            // Necromancy flares from the staff: green motes rise and the aura brightens.
            _castGlow = 1.2f;
            Burst.Spawn(GetParent(), Position + new Vector2(_sprite.FlipH ? -5 : 5, -14), new Color(0.55f, 1f, 0.55f), 14, 40, 0.6f, up: true, tex: Atmosphere.Spark);
        }
        _wasRaising = raising;
        if (Velocity.LengthSquared() > 1 && (_stepTimer -= dt) <= 0)
        {
            // A little dust kicked up by the robe.
            _stepTimer = _dashTime > 0 ? 0.04f : 0.3f;
            Burst.Spawn(GetParent(), Position + new Vector2(0, -1), new Color(0.75f, 0.72f, 0.7f, 0.6f), 3, 10, 0.35f, glow: false, up: true);
        }
        if (_raiseTime > 0) _sprite.Frame = 7;
        else if (_castTime > 0) _sprite.Frame = 6;
        else if (Velocity.LengthSquared() > 1) _sprite.Frame = 2 + (int)(_animTime * 9) % 4;
        else _sprite.Frame = (int)(_animTime * 1.6f) % 2;
        if (_dashTime > 0)
        {
            _ghostTimer -= dt;
            if (_ghostTimer <= 0) { _ghostTimer = 0.03f; SpawnAfterimage(); }
        }
        _sprite.Modulate = _invuln > 0 && _dashTime <= 0 ? new Color(1, 0.5f, 0.5f, (int)(_invuln * 20) % 2 == 0 ? 1 : 0.4f) : Colors.White;

        if (Input.IsActionPressed("attack") && _boltTimer <= 0) FireBolt(aim);
        if (Input.IsActionJustPressed("absorb") && Area.TryAbsorb(aim)) _raiseTime = 0.25f;
        if (Input.IsActionJustPressed("summon_legion") && Area.SummonFormation() > 0) _raiseTime = 0.35f;
        if (Input.IsActionJustPressed("sacrifice")) Area.Sacrifice();
        if (Input.IsActionJustPressed("recall")) Area.RecallAll();
        if (Input.IsActionJustPressed("veil") && Area.CastVeil()) _raiseTime = 0.3f;
        if (Input.IsActionJustPressed("arise") && Area.CastArise()) _raiseTime = 0.35f;
        if (Input.IsActionJustPressed("potion_next")) Run.CyclePotion();
        if (Input.IsActionJustPressed("potion")) DrinkPotion();
    }


    public void FireBolt(Vector2 target)
    {
        _boltTimer = Run.BoltCooldown;
        _castTime = 0.15f;
        _castGlow = Mathf.Max(_castGlow, 0.5f);
        var origin = Position + new Vector2(0, -7);
        var dir = (target - origin).Normalized();
        if (dir == Vector2.Zero) dir = Vector2.Right;
        Area.NotifyShot(origin, dir, 220f);
        int n = Run.BoltCount;
        float spread = 0.18f;
        for (int i = 0; i < n; i++)
        {
            float a = (i - (n - 1) / 2f) * spread;
            Area.SpawnProjectile(origin, dir.Rotated(a) * 220f, Run.BoltDamage, true, Run.BoltPierce, Run.BoltBurst);
        }
    }

    /// <summary>A fading violet copy of the sprite left behind while dashing.</summary>
    void SpawnAfterimage()
    {
        var ghost = new Sprite2D
        {
            Texture = _sprite.Texture, Hframes = _sprite.Hframes, Frame = _sprite.Frame, FlipH = _sprite.FlipH,
            Offset = _sprite.Offset, Centered = _sprite.Centered, Position = Position + _sprite.Position,
            Modulate = new Color(0.6f, 0.4f, 1f, 0.55f), ZIndex = ZIndex - 1, YSortEnabled = false,
        };
        GetParent().AddChild(ghost);
        var tw = ghost.CreateTween();
        tw.TweenProperty(ghost, "modulate:a", 0f, 0.25f);
        tw.TweenCallback(Callable.From(ghost.QueueFree));
    }

    float _slowTime, _slowMult = 1;

    /// <summary>Chilled, bound or caught in a sandstorm: moves at mult speed for a while.</summary>
    public void Slow(float mult, float time)
    {
        _slowMult = Mathf.Min(_slowTime > 0 ? _slowMult : 1, mult);
        _slowTime = Mathf.Max(_slowTime, time);
    }

    public bool Slowed => _slowTime > 0;
    public bool OnIce => Area != null && Area.TileAt(Area.ToTile(Position)) == Tile.Ice;

    public void Hurt(float dmg)
    {
        if (Dead || God || _invuln > 0) return;
        dmg *= Run.DamageTaken;
        Run.Hp -= dmg;
        _invuln = 0.5f;
        Area.FloatText(Position, Mathf.RoundToInt(dmg).ToString(), new Color("ff5050"));
        Game.Hud.Shake();
        if (Run.Hp <= 0 && Run.SecondWind)
        {
            // Bone Market: Second Wind turns one killing blow per run into a close call.
            Run.SecondWind = false;
            Run.Hp = Run.MaxHp * 0.3f;
            _invuln = 1.5f;
            Game.Hud.Banner("Second Wind! Death lets go of you, once", 2f);
            return;
        }
        if (Run.Hp <= 0)
        {
            Run.Hp = 0;
            Dead = true;
            _sprite.Modulate = new Color(0.4f, 0.4f, 0.4f);
            _sprite.RotationDegrees = 90;
            Game.OnPlayerDied();
        }
    }

    /// <summary>G: drinks the selected potion (a red or blue burst and a number).</summary>
    public bool DrinkPotion()
    {
        var kind = Run.SelectedPotion;
        if (kind == null) { Area.Game.Hud.Banner("No potions. Buy them in the Bone Market", 1.2f); return false; }
        float hp = Run.Hp, mana = Run.Mana;
        if (!Run.DrinkPotion()) { Area.Game.Hud.Banner(kind == "health" ? "Already at full health" : "Already at full mana", 1f); return false; }
        bool heal = kind == "health";
        var c = heal ? new Color("ff5a5a") : new Color("5a8cff");
        Area.SpawnEffect(Position, 1.2f, c);
        Area.FloatText(Position + new Vector2(0, -20), heal ? $"+{Run.Hp - hp:0} HP" : $"+{Run.Mana - mana:0} mana", c);
        return true;
    }
}
