using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Dungeon traps. Spikes rise from the floor on a cycle (they warn first), dart slits shoot across a hall,
/// and loose ceilings drop rocks on whoever walks under them. Spikes hurt monsters too: lure them in.
/// Icicles fall on whoever lingers (ice cave), quicksand drags at your feet (pyramid), flame vents fire a
/// lane of fire (forge), spore puffs burst when stepped near (fungal), saw blades run up and down corridors
/// (clockwork), and cursed runes flare and blast (abbey).
/// </summary>
public partial class Trap : Node2D
{
    public Area Area;
    public TrapKind Kind;
    public Vector2I Dir;
    public int Level = 1;
    float _t, _cooldown, _glow;
    bool _up;
    Vector2 _origin;
    float _saw;     // saw blade: 0..1 along its run
    int _sawDir = 1;

    const float Cycle = 3f, WarnAt = 1.8f, UpAt = 2.3f;

    float Damage => Balance.C.TrapBase + Balance.C.TrapPerLevel * Level;

    public override void _Ready()
    {
        ZIndex = -2;
        // Out of phase with each other, but deterministic per spot.
        _t = Mathf.PosMod(Position.X * 0.37f + Position.Y * 0.61f, Cycle);
        _origin = Position;
        _saw = Mathf.PosMod(Position.X * 0.013f, 1f);
        if (Kind == TrapKind.SawBlade) ZIndex = 1;
    }

    /// <summary>Hurts the necromancer, minions and monsters inside a circle.</summary>
    void Blast(Vector2 at, float radius, float dmg, bool monsters = true)
    {
        Area.HurtArea(at, radius, dmg);
        if (!monsters) return;
        foreach (var e in Area.Enemies.ToArray())
            if (!e.IsBig && e.Position.DistanceTo(at) < radius + e.Radius) Area.DamageEnemy(e, dmg, DmgSource.Explosion);
    }

    bool PlayerNear(float r) => Area.Player.Position.DistanceTo(Position) < r;

    public override void _PhysicsProcess(double delta)
    {
        if (Area.Player == null || Position.DistanceTo(Area.Player.Position) > 420) return;
        float dt = (float)delta;
        _t = (_t + dt) % Cycle;
        _cooldown -= dt;
        switch (Kind)
        {
            case TrapKind.Spikes:
                bool up = _t >= UpAt;
                if (up && !_up)
                {
                    Area.HurtArea(Position, 6, Damage);
                    foreach (var e in Area.Enemies.ToArray())
                        if (!e.IsBig && e.Position.DistanceTo(Position) < 10) Area.DamageEnemy(e, Damage, DmgSource.Explosion);
                }
                _up = up;
                QueueRedraw();
                break;
            case TrapKind.Darts:
                if (_cooldown <= 0)
                {
                    _cooldown = 2.2f;
                    var dir = new Vector2(Dir.X, Dir.Y);
                    // The slit sits in the wall; the dart crosses the hall.
                    Area.SpawnProjectile(Position - dir * 7 + new Vector2(0, -2), dir * 170, Damage, false, sprite: "arrow");
                }
                break;
            case TrapKind.Rockfall:
                if (_cooldown <= 0 && Area.Player.Position.DistanceTo(Position) < 14)
                {
                    _cooldown = 6;
                    var at = Area.Player.Position;
                    Area.Telegraph(at, 22, 0.7f, () =>
                    {
                        Area.SpawnEffect(at, 1.4f, new Color(0.7f, 0.65f, 0.6f));
                        Area.Game.Hud.Shake();
                        Area.HurtArea(at, 22, Damage * 1.5f);
                    });
                    Area.FloatText(at, "Rumble!", new Color(0.8f, 0.75f, 0.7f));
                }
                break;
            case TrapKind.Icicle:
                if (_cooldown <= 0 && PlayerNear(20))
                {
                    _cooldown = 3.5f;
                    var at = Area.Player.Position;
                    Area.Telegraph(at, 14, 0.7f, () =>
                    {
                        Area.SpawnEffect(at, 1f, new Color(0.75f, 0.92f, 1f));
                        Blast(at, 14, Damage * 1.3f);
                    }, new Color(0.6f, 0.85f, 1f));
                }
                break;
            case TrapKind.Quicksand:
                if (PlayerNear(15))
                {
                    Area.Player.Slow(0.35f, 0.25f);
                    if (_cooldown <= 0) { _cooldown = 1f; Area.Player.Hurt(Damage * 0.35f); Area.FloatText(Position, "Sinking!", new Color(0.9f, 0.8f, 0.5f)); }
                }
                foreach (var m in Area.Minions)
                    if (m.Position.DistanceTo(Position) < 15) m.Velocity *= 0.4f;
                QueueRedraw();
                break;
            case TrapKind.FlameJet:
                if (_cooldown <= 0)
                {
                    _cooldown = 3.6f;
                    var dir = new Vector2(Dir.X, Dir.Y);
                    var from = Position;
                    float dmg = Damage * 1.2f;
                    var lane = Area.Telegraph(from, 8, 0.8f, () =>
                    {
                        _glow = 0.6f;
                        for (int i = 1; i <= 4; i++) Area.SpawnEffect(from + dir * i * 14, 0.7f, new Color(1f, 0.55f, 0.15f));
                        LaneHurt(from, dir, 60, 9, dmg);
                    }, new Color(1f, 0.5f, 0.1f));
                    lane.Line = dir * 60;
                }
                _glow -= dt;
                QueueRedraw();
                break;
            case TrapKind.SporePuff:
                if (_cooldown <= 0 && PlayerNear(14))
                {
                    _cooldown = 4f;
                    var at = Position;
                    Area.Telegraph(at, 24, 0.6f, () =>
                    {
                        Area.SpawnEffect(at, 1.7f, new Color(0.55f, 0.95f, 0.35f));
                        Blast(at, 24, Damage);
                    }, new Color(0.5f, 0.9f, 0.3f));
                }
                break;
            case TrapKind.SawBlade:
            {
                // Runs back and forth along its corridor; anything it touches is cut.
                var run = new Vector2(Dir.X, Dir.Y) * Tiles.Size;
                float len = Mathf.Max(16, run.Length());
                _saw += _sawDir * dt * 80f / len;
                if (_saw > 1) { _saw = 1; _sawDir = -1; }
                if (_saw < 0) { _saw = 0; _sawDir = 1; }
                Position = _origin + run * _saw + new Vector2(8, 8);
                if (_cooldown <= 0)
                {
                    bool hit = PlayerNear(10) || Area.Minions.Any(m => m.Position.DistanceTo(Position) < 10) || Area.Enemies.Any(e => !e.IsBig && e.Position.DistanceTo(Position) < 10);
                    if (hit) { _cooldown = 0.5f; Blast(Position, 10, Damage); }
                }
                QueueRedraw();
                break;
            }
            case TrapKind.CurseRune:
                if (_cooldown <= 0 && PlayerNear(30))
                {
                    _cooldown = 5.5f;
                    _glow = 1f;
                    var at = Position;
                    Area.Telegraph(at, 30, 1.0f, () =>
                    {
                        Area.SpawnEffect(at, 2.2f, new Color(0.85f, 0.2f, 0.55f));
                        Blast(at, 30, Damage * 1.4f);
                    }, new Color(0.85f, 0.15f, 0.45f));
                }
                _glow -= dt * 0.8f;
                QueueRedraw();
                break;
        }
    }

    void LaneHurt(Vector2 from, Vector2 dir, float length, float half, float dmg)
    {
        bool In(Vector2 p) { var r = p - from; float a = r.Dot(dir); return a > -4 && a < length && Mathf.Abs(r.Cross(dir)) < half; }
        if (In(Area.Player.Position)) Area.Player.Hurt(dmg);
        foreach (var m in Area.Minions.ToArray()) if (In(m.Position)) m.Hurt(dmg);
        foreach (var e in Area.Enemies.ToArray()) if (!e.IsBig && In(e.Position)) Area.DamageEnemy(e, dmg, DmgSource.Explosion);
    }

    public override void _Draw()
    {
        var dark = new Color(0.12f, 0.1f, 0.14f);
        var metal = new Color(0.75f, 0.75f, 0.8f);
        switch (Kind)
        {
            case TrapKind.Spikes:
                DrawRect(new Rect2(-7, -7, 14, 14), new Color(0.18f, 0.16f, 0.2f));
                DrawRect(new Rect2(-7, -7, 14, 14), dark, false, 1);
                bool warn = _t >= WarnAt && _t < UpAt;
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 3; x++)
                    {
                        var p = new Vector2(-5 + x * 4, -5 + y * 4);
                        if (_up)
                        {
                            DrawRect(new Rect2(p.X, p.Y - 4, 2, 5), metal);
                            DrawRect(new Rect2(p.X, p.Y - 4, 1, 1), Colors.White);
                        }
                        else if (warn) DrawRect(new Rect2(p.X, p.Y - 1, 2, 2), metal);
                        else DrawRect(new Rect2(p.X, p.Y, 2, 2), dark);
                    }
                break;
            case TrapKind.Darts:
                var d = new Vector2(Dir.X, Dir.Y);
                var slit = -d * 8;
                DrawRect(new Rect2(slit.X - 2, slit.Y - 2, 4, 4), dark);
                DrawRect(new Rect2(slit.X - 1, slit.Y - 1, 2, 2), new Color(0.6f, 0.15f, 0.15f));
                break;
            case TrapKind.Icicle:
                // Cracks in the frozen floor where ice has fallen before.
                var ice = new Color(0.55f, 0.75f, 0.9f, 0.8f);
                DrawLine(new Vector2(-5, -1), new Vector2(0, 1), ice);
                DrawLine(new Vector2(0, 1), new Vector2(4, -2), ice);
                DrawLine(new Vector2(0, 1), new Vector2(1, 5), ice);
                DrawRect(new Rect2(-2, -6, 2, 2), new Color(0.85f, 0.95f, 1f));
                DrawRect(new Rect2(3, 3, 2, 2), new Color(0.85f, 0.95f, 1f));
                break;
            case TrapKind.Quicksand:
            {
                // A swirling pit of darker sand.
                DrawCircle(Vector2.Zero, 14, new Color(0.45f, 0.34f, 0.18f, 0.85f));
                DrawCircle(Vector2.Zero, 10, new Color(0.38f, 0.28f, 0.14f, 0.9f));
                float a0 = _t * 1.5f;
                for (int i = 0; i < 3; i++)
                {
                    float a = a0 + i * Mathf.Tau / 3;
                    for (int k = 0; k < 6; k++)
                    {
                        var pt = Vector2.FromAngle(a + k * 0.35f) * (3 + k * 1.6f);
                        DrawRect(new Rect2(pt.Round(), Vector2.One), new Color(0.62f, 0.5f, 0.3f));
                    }
                }
                break;
            }
            case TrapKind.FlameJet:
            {
                DrawRect(new Rect2(-5, -5, 10, 10), new Color(0.1f, 0.07f, 0.07f));
                var hot = new Color(1f, 0.45f + 0.3f * Mathf.Max(0, _glow), 0.1f, 0.6f + 0.4f * Mathf.Clamp(_glow + 0.3f, 0, 1));
                for (int i = -3; i <= 3; i += 2) DrawRect(new Rect2(i, -4, 1, 8), hot);
                DrawRect(new Rect2(-5, -5, 10, 10), dark, false, 1);
                break;
            }
            case TrapKind.SporePuff:
                DrawCircle(new Vector2(0, 1), 5, new Color(0.42f, 0.55f, 0.28f));
                DrawCircle(new Vector2(-1, 0), 3, new Color(0.62f, 0.78f, 0.4f));
                DrawRect(new Rect2(-3, -2, 1, 1), new Color(0.85f, 1f, 0.6f));
                DrawRect(new Rect2(2, 1, 1, 1), new Color(0.85f, 1f, 0.6f));
                break;
            case TrapKind.SawBlade:
            {
                var run = new Vector2(Dir.X, Dir.Y) * Tiles.Size;
                var trackFrom = _origin + new Vector2(8, 8) - Position;
                DrawLine(trackFrom, trackFrom + run, new Color(0.1f, 0.08f, 0.06f), 3);
                DrawLine(trackFrom, trackFrom + run, new Color(0.35f, 0.3f, 0.25f), 1);
                DrawCircle(Vector2.Zero, 6, new Color(0.7f, 0.7f, 0.75f));
                float a = _t * 20;
                for (int i = 0; i < 6; i++)
                {
                    var tip = Vector2.FromAngle(a + i * Mathf.Tau / 6) * 7;
                    DrawRect(new Rect2(tip.Round() - Vector2.One, new Vector2(2, 2)), Colors.White);
                }
                DrawCircle(Vector2.Zero, 2, new Color(0.3f, 0.28f, 0.3f));
                break;
            }
            case TrapKind.CurseRune:
            {
                float k = Mathf.Clamp(_glow, 0, 1);
                var col = new Color(0.55f + 0.4f * k, 0.15f, 0.45f + 0.3f * k, 0.35f + 0.6f * k);
                DrawArc(Vector2.Zero, 9, 0, Mathf.Tau, 20, col, 1);
                for (int i = 0; i < 5; i++)
                {
                    var p1 = Vector2.FromAngle(-Mathf.Pi / 2 + i * Mathf.Tau / 5) * 8;
                    var p2 = Vector2.FromAngle(-Mathf.Pi / 2 + (i + 2) * Mathf.Tau / 5) * 8;
                    DrawLine(p1, p2, col, 1);
                }
                break;
            }
        }
    }
}
