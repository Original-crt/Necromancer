using Godot;

namespace Necromancer;

/// <summary>One-shot necrotic burst animation.</summary>
public partial class Effect : Sprite2D
{
    float _t;

    /// <summary>Burst diameter in pixels; picks a pre-drawn size (16, 32 or 64) instead of scaling the sprite.</summary>
    public float Size = 32;

    public override void _Ready()
    {
        Texture = Art.Tex(Size < 24 ? "explosion_s" : Size < 48 ? "explosion" : "explosion_l");
        Hframes = 4;
        ZIndex = 10;
        Material = Atmosphere.Unlit;
        // A flash of light that dies with the burst.
        _light = Atmosphere.Light(Modulate, 1.3f, Size / 96f, Vector2.Zero);
        AddChild(_light);
    }

    PointLight2D _light;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        int f = (int)(_t / 0.07f);
        if (f >= 4) { QueueFree(); return; }
        Frame = f;
        _light.Energy = 1.3f * (1 - _t / 0.28f);
    }
}
