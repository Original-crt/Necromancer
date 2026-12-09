using Godot;

namespace Necromancer;

/// <summary>A villager visual that ambles around its home. Lives inside an Interactable and moves it.</summary>
public partial class Npc : Node2D
{
    public Area Area;
    public string SpriteName = "villager";
    public Vector2 Home;
    public bool Wanders = true;
    Sprite2D _sprite;
    Vector2 _target;
    float _wait, _anim;

    public override void _Ready()
    {
        _sprite = Art.Sprite(SpriteName, 2);
        AddChild(Art.Shadow());
        AddChild(_sprite);
        _target = Home;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!Wanders || GetParent() is not Interactable it) return;
        _wait -= dt;
        var pos = it.Position;
        if (pos.DistanceTo(_target) < 2)
        {
            _sprite.Frame = 0;
            if (_wait <= 0)
            {
                _wait = 1 + (float)Area.Rng.NextDouble() * 3;
                var cand = Home + new Vector2((float)Area.Rng.NextDouble() * 64 - 32, (float)Area.Rng.NextDouble() * 48 - 24);
                if (Area.Walkable(Area.ToTile(cand))) _target = cand;
            }
            return;
        }
        if (Area.Player != null && pos.DistanceTo(Area.Player.Position) < 20) { _sprite.Frame = 0; return; }
        var next = pos.MoveToward(_target, 25 * dt);
        if (!Area.Walkable(Area.ToTile(next))) { _target = pos; return; }
        _sprite.FlipH = _target.X < pos.X;
        it.Position = next;
        _anim += dt;
        _sprite.Frame = (int)(_anim * 5 * _sprite.Hframes / 2f) % _sprite.Hframes;
    }
}
