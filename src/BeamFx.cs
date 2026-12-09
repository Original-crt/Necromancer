using Godot;

namespace Necromancer;

/// <summary>A pillar of holy light slamming into the ground (the Dawnblade's judgment).</summary>
public partial class BeamFx : Node2D
{
    float _t;
    const float Life = 0.35f;

    public override void _Ready() => ZIndex = 9;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_t >= Life) { QueueFree(); return; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float k = _t / Life;
        int w = k < 0.3f ? 12 : (int)Mathf.Lerp(12, 2, (k - 0.3f) / 0.7f);
        DrawRect(new Rect2(-w / 2, -140, w, 140), new Color(1f, 0.85f, 0.35f, 0.75f * (1 - k)));
        DrawRect(new Rect2(-Mathf.Max(1, w / 4), -140, Mathf.Max(2, w / 2), 140), new Color(1, 1, 0.9f, 1 - k));
        DrawCircle(Vector2.Zero, Mathf.Round(20 * (0.6f + k)), new Color(1f, 0.85f, 0.35f, 0.4f * (1 - k)));
    }
}
