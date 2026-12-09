using Godot;

namespace Necromancer;

/// <summary>
/// A dead creature, drawn as the dead version of its sprite. For a while after death its soul can be reaped
/// (right-click): a few tries, each a roll against the reap chance. A faint violet wisp over the body shows it
/// is still reapable. Afterwards it is just a body, and it rots away.
/// </summary>
public partial class Corpse : Node2D
{
    public EnemyKind Kind;
    public int Level = 1;
    public bool Permanent;      // never rots and never stops being reapable (the wolf you start next to)
    public string ShadeName;    // set for unique foes: the name their shade will carry
    public float Age;           // seconds since death
    public int TriesLeft;
    Area _area;
    Sprite2D _sprite;
    Node2D _wisp;

    public string SpriteName; // the creature it was: drawn as its dead body

    static Balance B => Balance.C;
    float Life => Mathf.Max(45f, B.ReapWindow + 10f);
    public bool Reapable => B.IsReapable(Kind) && (Permanent || (Age < B.ReapWindow && TriesLeft > 0));

    public void Setup(Area area, EnemyKind kind, int level, string sprite = null)
    {
        _area = area;
        Kind = kind;
        Level = level;
        SpriteName = sprite ?? Enemy.DefOf(kind).Sprite;
        TriesLeft = B.ReapAttempts;
    }

    public override void _Ready()
    {
        ZIndex = -1;
        var tex = Art.DeadTexture(SpriteName);
        int h = tex.GetHeight();
        // A dark pool under the body.
        AddChild(new Polygon2D
        {
            Color = new Color(0.32f, 0.04f, 0.06f, 0.55f),
            Polygon = new[] { new Vector2(-h / 2f, -1), new Vector2(-h / 4f, -4), new Vector2(h / 4f, -4), new Vector2(h / 2f, -1), new Vector2(h / 4f, 2), new Vector2(-h / 4f, 2) },
        });
        _sprite = new Sprite2D { Texture = tex, Offset = new Vector2(0, -h / 2f + 3), Position = new Vector2(0, -4), Modulate = new Color(2.5f, 2.5f, 2.5f) };
        AddChild(_sprite);
        // The body drops and settles, still flashing from the killing blow.
        var tw = _sprite.CreateTween().SetParallel();
        tw.TweenProperty(_sprite, "position", Vector2.Zero, 0.16f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_sprite, "modulate", Colors.White, 0.25f);
        _wisp = new Node2D { Position = new Vector2(0, -h / 2f - 2), Material = Atmosphere.Glow };
        _wisp.Draw += () =>
        {
            float bob = Mathf.Round(Mathf.Sin((float)Time.GetTicksMsec() / 330f) * 1.5f);
            _wisp.DrawCircle(new Vector2(0, bob), 2.5f, new Color(0.75f, 0.55f, 1f, 0.35f));
            _wisp.DrawCircle(new Vector2(0, bob), 1f, new Color(0.9f, 0.8f, 1f, 0.8f));
        };
        AddChild(_wisp);
    }

    void BuildBeacon()
    {
        int h = _sprite.Texture.GetHeight();
        {
            // The starter body has to be impossible to miss: a violet light and a bobbing hint until it is reaped.
            _beacon = new Node2D();
            _beacon.Draw += () =>
            {
                // a violet ring pulsing outward on the ground
                float t = Mathf.PosMod(Age, 1.2f) / 1.2f;
                _beacon.DrawArc(new Vector2(0, -1), 6 + 10 * t, 0, Mathf.Tau, 24, new Color(0.8f, 0.6f, 1f, 0.8f * (1 - t)), 1f);
                _beacon.DrawArc(new Vector2(0, -1), 9, 0, Mathf.Tau, 24, new Color(0.75f, 0.55f, 1f, 0.35f), 1f);
            };
            _beacon.AddChild(new PointLight2D { Texture = Art.LightTexture, Color = new Color(0.7f, 0.5f, 1f), Energy = 1.2f, TextureScale = 0.35f, Position = new Vector2(0, -4) });
            var hint = Art.MakeLabel(8, new Color("e2d4ff"));
            hint.AddThemeColorOverride("font_outline_color", new Color("1a1024"));
            hint.AddThemeConstantOverride("outline_size", 3);
            hint.Text = "right-click";
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.Size = new Vector2(60, 10);
            hint.Position = new Vector2(-30, -h - 12);
            hint.ZIndex = 50;
            _hint = hint;
            _beacon.AddChild(hint);
            AddChild(_beacon);
        }
    }

    Node2D _beacon;
    Label _hint;

    public override void _Process(double delta)
    {
        Age += (float)delta;
        _wisp.Visible = Reapable;
        if (_wisp.Visible) _wisp.QueueRedraw();
        if (Permanent && _beacon == null) BuildBeacon();
        _beacon?.QueueRedraw();
        if (_hint != null) _hint.Position = new Vector2(-30, -_sprite.Texture.GetHeight() - 12 + Mathf.Round(Mathf.Sin(Age * 4f) * 1.5f));
        if (B.IsUnique(Kind) || Permanent) return;   // named foes' bodies never rot
        float left = Life - Age;
        if (left < 5) _sprite.Visible = (int)(left * 6) % 2 == 0;
        if (left <= 0)
        {
            _area.Corpses.Remove(this);
            QueueFree();
        }
    }
}
