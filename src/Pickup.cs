using Godot;

namespace Necromancer;

public enum PickupKind { Soul, Coin, Item }

public partial class Pickup : Node2D
{
    Area _area;
    PickupKind _kind;
    int _value;
    float _t, _fullNotice;
    public Item Item;
    Sprite2D _icon;
    PointLight2D _light;

    public void Setup(Area area, PickupKind kind, int value)
    {
        _area = area;
        _kind = kind;
        _value = value;
    }

    public override void _Ready()
    {
        if (_kind == PickupKind.Item)
        {
            // Loot bag, tinted by rarity, with a soft glow so it reads in the dark.
            AddChild(new Sprite2D { Texture = Art.Tex("shadow"), Position = new Vector2(0, 1), Modulate = new Color(1, 1, 1, 0.7f) });
            // The item itself lies on the ground at half size; GOD items shimmer and cast a rainbow light.
            bool god = Item.Rarity == Rarity.God;
            _icon = new Sprite2D { Texture = Art.ItemIcon(Item.Icon), Scale = new Vector2(0.5f, 0.5f), Offset = new Vector2(0, -16) };
            if (god) _icon.Material = Art.RainbowMaterial;
            AddChild(_icon);
            _light = new PointLight2D
            {
                Texture = Art.LightTexture, Color = Item.Color, Energy = god ? 1.4f : Item.Rarity >= Rarity.Epic ? 1f : 0.7f,
                TextureScale = god ? 0.5f : 0.25f, Position = new Vector2(0, -6),
            };
            AddChild(_light);
            return;
        }
        AddChild(new Sprite2D { Texture = Art.Tex(_kind == PickupKind.Soul ? "soul" : "coin"), Offset = new Vector2(0, -4), Material = Atmosphere.Unlit });
        AddChild(Atmosphere.Light(_kind == PickupKind.Soul ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.8f, 0.35f), 0.6f, 0.1f, new Vector2(0, -4)));
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        if (_icon != null)
        {
            _icon.Position = new Vector2(0, Mathf.Sin(_t * 3f) * 1.5f);   // a gentle bob so finds catch the eye
            if (Item.Rarity == Rarity.God) _light.Color = ItemGen.Rainbow();
        }
        _fullNotice -= dt;
        var p = _area.Player;
        if (p == null || p.Dead) return;
        float d = Position.DistanceTo(p.Position);
        bool bagFull = _kind == PickupKind.Item && _area.Run.Bag.Count >= RunState.BagSize;
        if (_t > 0.3f && d < 56 && !bagFull) Position = Position.MoveToward(p.Position, (220 - d * 2) * dt);
        if (d < 8)
        {
            if (_kind == PickupKind.Item)
            {
                if (!_area.Run.Take(Item))
                {
                    if (_fullNotice <= 0) _area.Game.Hud.Banner("Your bag is full (I to open it)", 1.5f);
                    _fullNotice = 3;
                    return;
                }
                _area.Game.Hud.Banner($"Found {Item.Name}  [I] to equip", 2.5f);
            }
            else if (_kind == PickupKind.Soul) _area.Game.GainXp(_value);
            else _area.Run.Gold += Mathf.RoundToInt(_value * Meta.GoldMult);
            _area.Pickups.Remove(this);
            QueueFree();
        }
    }
}
