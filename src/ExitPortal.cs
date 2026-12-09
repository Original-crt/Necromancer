using System;
using Godot;

namespace Necromancer;

/// <summary>
/// The way out of a boss room: a rune circle on the floor. Dark and sealed while the boss lives;
/// when it falls the runes catch fire and a swirling gate opens that takes you straight back outside.
/// </summary>
public partial class ExitPortal : Node2D
{
    public Func<bool> IsOpen;
    public bool Open => IsOpen?.Invoke() ?? false;
    float _t, _glow;
    PointLight2D _light;
    CpuParticles2D _motes;

    static readonly Color Stone = new(0.16f, 0.13f, 0.2f), Rune = new(0.75f, 0.25f, 0.3f),
        Violet = new(0.7f, 0.45f, 1f), Gold = new(1f, 0.85f, 0.45f);

    public override void _Ready()
    {
        ZIndex = -4;
        _light = Atmosphere.Light(Violet, 0f, 0.35f, new Vector2(0, -4));
        AddChild(_light);
        _motes = new CpuParticles2D
        {
            Amount = 14, Lifetime = 1.1f, Texture = Atmosphere.Soft, Color = Violet, ColorRamp = Atmosphere.Fade, Emitting = false,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 9, Direction = Vector2.Up, Spread = 15,
            Gravity = Vector2.Zero, InitialVelocityMin = 10, InitialVelocityMax = 22, ScaleAmountMin = 0.4f, ScaleAmountMax = 0.9f,
            Material = Atmosphere.Glow, ZIndex = 6,
        };
        AddChild(_motes);
        if (Open) _glow = 1;   // a boss already slain: the gate stands open
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        bool open = Open;
        if (open && _glow == 0) Burst.Spawn(this, Vector2.Zero, Violet, 24, 70, 0.7f, up: true, tex: Atmosphere.Dot);
        _glow = Mathf.MoveToward(_glow, open ? 1 : 0, (float)delta * 1.5f);
        _light.Energy = 1.1f * _glow;
        _motes.Emitting = _glow > 0.5f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Seen from above at an angle: everything is squashed into an ellipse.
        DrawSetTransform(Vector2.Zero, 0, new Vector2(1, 0.55f));
        const float R = 16;
        DrawCircle(Vector2.Zero, R + 2, new Color(0, 0, 0, 0.35f));
        DrawCircle(Vector2.Zero, R, new Color(0.09f, 0.07f, 0.12f, 0.9f));
        DrawArc(Vector2.Zero, R, 0, Mathf.Tau, 32, Stone.Lightened(0.35f), 3f);
        DrawArc(Vector2.Zero, R - 5, 0, Mathf.Tau, 28, Stone.Lightened(0.15f), 1f);
        var runeCol = Rune.Lerp(Gold, _glow);
        float pulse = 0.55f + 0.45f * Mathf.Sin(_t * 3);
        for (int i = 0; i < 8; i++)
        {
            var at = Vector2.FromAngle(i * Mathf.Tau / 8 + _t * 0.4f * _glow) * R;
            DrawRect(new Rect2((at - new Vector2(1.5f, 1.5f)).Round(), new Vector2(3, 3)), new Color(runeCol, 0.5f + 0.5f * (_glow > 0 ? 1 : pulse)));
        }
        if (_glow <= 0) return;
        // The open gate: a violet swirl with a bright heart.
        DrawCircle(Vector2.Zero, (R - 4) * _glow, new Color(0.25f, 0.1f, 0.45f, 0.85f * _glow));
        for (int k = 0; k < 3; k++)
        {
            float a0 = _t * (2.2f + k * 0.6f) + k * 2.1f;
            DrawArc(Vector2.Zero, (R - 5 - k * 2.5f) * _glow, a0, a0 + 2.4f, 12, new Color(Violet.Lightened(k * 0.2f), 0.9f * _glow), 1.5f);
        }
        DrawCircle(Vector2.Zero, 2.5f * _glow, new Color(1, 0.95f, 1, _glow));
        // A pillar of violet light rising from it, so the open gate reads from across the room.
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        for (int i = 0; i < 6; i++)
        {
            float wdt = (R - 3) * 2 * (1 - i * 0.12f) * _glow, top = -34 - i * 2;
            DrawRect(new Rect2(-wdt / 2, top, wdt, -top), new Color(Violet, 0.05f * _glow * (0.8f + 0.2f * Mathf.Sin(_t * 4 + i))));
        }
    }
}
