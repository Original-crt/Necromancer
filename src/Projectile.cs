using System.Collections.Generic;
using Godot;

namespace Necromancer;

public partial class Projectile : Node2D
{
    Area _area;
    Vector2 _vel;
    float _dmg, _life = 1.6f;
    public float Life { get => _life; set => _life = value; }
    bool _friendly;
    public Minion Owner; // the shade that fired it, if any
    int _pierce, _burst;
    bool _shadow; // fired by a shadow minion: counts as minion damage
    readonly HashSet<Enemy> _hit = new();

    string _spriteName;
    Color? _glow;   // a coloured light and trail on a shot that otherwise has none (heroes' golden arrows)

    public void Setup(Area area, Vector2 vel, float dmg, bool friendly, int pierce, int burst, bool shadow = false, string sprite = null, Color? glow = null)
    {
        _glow = glow;
        _spriteName = sprite;
        _shadow = shadow;
        _area = area;
        _vel = vel;
        _dmg = dmg;
        _friendly = friendly;
        _pierce = pierce;
        _burst = burst;
    }

    public override void _Ready()
    {
        var s = new Sprite2D { Texture = Art.Tex(_spriteName ?? (_friendly && !_shadow ? "bolt" : "orb_red")) };
        if (_shadow) s.Material = Art.ShadowMaterial;
        if ((_friendly && !_shadow && _spriteName == null) || _spriteName is "arrow" or "knife")
        {
            s.Hframes = 8; // pre-drawn in 8 directions: rotating pixel art at odd angles breaks it into stray pixels
            s.Frame = Mathf.PosMod(Mathf.RoundToInt(_vel.Angle() / (Mathf.Pi / 4)), 8);
        }
        AddChild(s);
        ZIndex = 5;
        // Magic glows and leaves a trail of motes; arrows, knives and stones don't.
        if (_glow is Color g) s.Modulate = new Color(1f + g.R * 0.4f, 1f + g.G * 0.3f, 1f + g.B * 0.1f);   // the shaft gleams
        if (_spriteName == null || _glow != null)
        {
            var c = _glow ?? (_shadow ? new Color(0.7f, 0.5f, 1f) : _friendly ? new Color(0.55f, 1f, 0.6f) : new Color(1f, 0.35f, 0.3f));
            if (Lit < MaxLit)
            {
                Lit++;
                _lit = true;
                AddChild(Atmosphere.Light(c, 0.7f, 0.12f, Vector2.Zero));
            }
            AddChild(new CpuParticles2D
            {
                Amount = 8, Lifetime = 0.3f, Texture = Atmosphere.Soft, Color = c, ColorRamp = Atmosphere.Fade, LocalCoords = false,
                Spread = 180, InitialVelocityMin = 2, InitialVelocityMax = 6, ScaleAmountMin = 0.4f, ScaleAmountMax = 0.8f,
                Material = Atmosphere.Glow, ShowBehindParent = true,
            });
        }
    }

    // Projectile lights are capped so a big fight doesn't drown in light passes.
    static int Lit;
    const int MaxLit = 16;
    bool _lit;

    public override void _ExitTree()
    {
        if (_lit) Lit--;
        _lit = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _life -= dt;
        Position += _vel * dt;
        if (_life <= 0) { Die(); return; }
        if (_area.BlocksShot(Position + new Vector2(0, 4))) { Die(); return; }
        // Sprites are drawn above the feet, so hit tests use a point slightly below the bolt.
        var hitPoint = Position + new Vector2(0, 6);
        if (_friendly)
        {
            foreach (var e in _area.Enemies.ToArray())
            {
                if (_hit.Contains(e)) continue;
                if (e.Position.DistanceTo(hitPoint) < e.Radius + 5)
                {
                    _hit.Add(e);
                    _area.DamageEnemy(e, _dmg, _shadow ? DmgSource.Minion : DmgSource.Player, Owner != null && IsInstanceValid(Owner) ? Owner : null,
                        pierce: _pierce > 0, from: e.Position - _vel.Normalized() * 12);
                    if (_burst > 0) Burst(e);
                    OnFriendlyHit(e);
                    if (_pierce-- <= 0) { QueueFree(); return; }
                }
            }
        }
        else
        {
            if (_dmg <= 0) return;   // a harmless puff (a lobbed spore that lands as a cloud)
            var p = _area.Player;
            if (p != null && !p.Dead && p.Position.DistanceTo(hitPoint) < 7) { p.Hurt(_dmg); OnHostileHit(p.Position); QueueFree(); return; }
            foreach (var m in _area.Minions.ToArray())
                if (m.Position.DistanceTo(hitPoint) < 7) { m.Hurt(_dmg); OnHostileHit(m.Position); QueueFree(); return; }
        }
    }

    /// <summary>Themed shots: ice shards chill the necromancer, fireballs splash.</summary>
    void OnHostileHit(Vector2 at)
    {
        if (_spriteName == "iceshard") _area.Player?.Slow(0.6f, 1.2f);
        else if (_spriteName == "fireball")
        {
            _area.SpawnEffect(at, 0.8f, new Color(1f, 0.55f, 0.2f));
            _area.HurtArea(at, 12, _dmg * 0.4f);
        }
    }

    /// <summary>The same themed shots fired by shades, turned on the necromancer's foes.</summary>
    void OnFriendlyHit(Enemy e)
    {
        var by = Owner != null && IsInstanceValid(Owner) ? Owner : null;
        switch (_spriteName)
        {
            case "iceshard": if (!e.Dead) e.Slow(0.6f, 1.2f); break;
            case "fireball" or "spore" or "hexbolt":
                var tint = _spriteName == "fireball" ? new Color(1f, 0.55f, 0.2f) : _spriteName == "spore" ? new Color(0.7f, 1f, 0.4f) : new Color(0.75f, 0.4f, 1f);
                _area.SpawnEffect(e.Position, 0.8f, tint);
                foreach (var o in _area.Enemies.ToArray())
                    if (o != e && !o.Dead && !_area.Peaceful(o) && o.Position.DistanceTo(e.Position) < 14 + o.Radius)
                        _area.DamageEnemy(o, _dmg * 0.4f, _shadow ? DmgSource.Minion : DmgSource.Player, by);
                break;
        }
    }

    void Burst(Enemy center)
    {
        float r = 18 + 6 * _burst;
        _area.SpawnEffect(center.Position, r / 20f, new Color(1, 1, 0.8f));
        foreach (var e in _area.Enemies.ToArray())
            if (e != center && e.Position.DistanceTo(center.Position) < r)
                _area.DamageEnemy(e, _dmg * 0.5f * _burst, DmgSource.Player);
    }

    void Die()
    {
        if (_friendly && _burst > 0) _area.SpawnEffect(Position, 0.4f, new Color(1, 1, 0.8f));
        QueueFree();
    }
}
