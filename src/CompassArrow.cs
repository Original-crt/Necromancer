using Godot;

namespace Necromancer;

/// <summary>A little gold dial whose needle always points at the Dawnblade.</summary>
public partial class CompassArrow : Control
{
    public float Angle;

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        float r = Mathf.Min(Size.X, Size.Y) / 2;   // drawn to fit its box
        var c = new Vector2(r, r);
        DrawCircle(c, r, new Color("120e1a"));
        DrawArc(c, r - 0.5f, 0, Mathf.Tau, 24, new Color("8a6a2a"), 1f);
        var d = Vector2.FromAngle(Angle);
        var tip = c + d * (r - 2);
        var side = d.Orthogonal() * (r * 0.38f);
        DrawColoredPolygon(new[] { tip, c - d * (r * 0.25f) + side, c - d * (r * 0.25f) - side }, new Color("ffd75a"));
        DrawCircle(c, 1.5f, new Color("fff2a8"));
    }
}
