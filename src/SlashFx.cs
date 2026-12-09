using Godot;

namespace Necromancer;

/// <summary>A blade's arc: a crescent of light in front of the attacker that flashes and fades.</summary>
public partial class SlashFx : Node2D
{
    public Vector2 Dir = Vector2.Right;
    public float Radius = 24;
    public Color Tint = Colors.White;
    float _t;
    const float Life = 0.18f;

    public override void _Ready() => ZIndex = 8;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_t >= Life) { QueueFree(); return; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float k = _t / Life;
        float a = Dir.Angle();
        float sweep = 1.1f + k * 0.5f;
        var c = new Color(Tint, 1 - k);
        DrawArc(Vector2.Zero, Mathf.Round(Radius), a - sweep, a + sweep, 16, c, 3f);
        DrawArc(Vector2.Zero, Mathf.Round(Radius - 4), a - sweep * 0.8f, a + sweep * 0.8f, 12, new Color(1, 1, 1, (1 - k) * 0.8f), 1f);
    }
}
