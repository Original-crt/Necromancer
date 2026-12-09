using Godot;

namespace Necromancer;

/// <summary>The Veil of Night: a slowly turning dark ring around the necromancer while it is up.</summary>
public partial class VeilFx : Node2D
{
    public Area Area;
    float _t;

    public override void _Ready()
    {
        ZIndex = -1;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if (!Visible || Area?.Player == null) return;
        _t += (float)delta;
        Position = Area.Player.Position;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float r = Balance.C.VeilRadius;
        DrawCircle(Vector2.Zero, r, new Color(0.12f, 0.02f, 0.2f, 0.22f));
        const int n = 48;
        for (int i = 0; i < n; i += 2)
        {
            float a = i * Mathf.Tau / n + _t * 0.4f;
            DrawArc(Vector2.Zero, r, a, a + Mathf.Tau / n, 3, new Color(0.7f, 0.45f, 1f, 0.6f), 1.5f);
        }
    }
}
