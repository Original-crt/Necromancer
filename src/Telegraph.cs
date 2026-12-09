using System;
using Godot;

namespace Necromancer;

/// <summary>
/// A warning on the ground that fills up, then fires its effect: a circle, or (with <see cref="Line"/>)
/// a lane for charges. Red for monsters, gold for heroes.
/// </summary>
public partial class Telegraph : Node2D
{
    public float Radius = 48, Duration = 0.8f;
    public Vector2 Line;            // non-zero: a lane from here to here + Line, Radius wide on each side
    public Color Tint = new(0.9f, 0.15f, 0.2f);
    public Action OnFire;
    float _t;

    public override void _Ready() => ZIndex = -5;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        QueueRedraw();
        if (_t >= Duration)
        {
            OnFire?.Invoke();
            QueueFree();
        }
    }

    public override void _Draw()
    {
        float k = Mathf.Clamp(_t / Duration, 0, 1);
        bool blink = (int)(_t * 12) % 2 == 0;
        var edge = blink ? Tint.Lightened(0.4f) : Tint.Darkened(0.2f);
        if (Line != Vector2.Zero)
        {
            var side = Line.Normalized().Orthogonal() * Radius;
            DrawColoredPolygon(new[] { side, Line + side, Line - side, -side }, new Color(Tint, 0.18f));
            DrawColoredPolygon(new[] { side, Line * k + side, Line * k - side, -side }, new Color(Tint, 0.25f));
            DrawPolyline(new[] { side, Line + side, Line - side, -side, side }, new Color(edge, 0.9f), 1f);
            return;
        }
        DrawCircle(Vector2.Zero, Radius, new Color(Tint, 0.18f));
        DrawCircle(Vector2.Zero, Mathf.Round(Radius * k), new Color(Tint, 0.25f));
        DrawArc(Vector2.Zero, Radius, 0, Mathf.Tau, 48, new Color(edge, 0.9f), 1f);
    }
}
