using Godot;

namespace Necromancer;

/// <summary>Floating text over a dungeon's way in: its recommended level, coloured by how it compares to yours.</summary>
public partial class DungeonSign : Node2D
{
    public Area Area;
    public Structure Dungeon;
    Label _label;
    float _refresh;

    /// <summary>Red: deadly. Orange: hard. White: a fair fight. Grey: beneath you.</summary>
    public static Color DifficultyColor(int levelsAbove) => levelsAbove switch
    {
        >= 3 => new Color("ff5050"),
        >= 1 => new Color("ffa040"),
        >= -2 => new Color("e6dfc8"),
        _ => new Color("8a8494"),
    };

    public override void _Ready()
    {
        ZIndex = 40;
        _label = Art.MakeLabel(8);
        _label.HorizontalAlignment = HorizontalAlignment.Center;
        _label.Size = new Vector2(80, 10);
        _label.Position = new Vector2(-40, 0);
        AddChild(_label);
    }

    public override void _Process(double delta)
    {
        _refresh -= (float)delta;
        if (_refresh > 0) return;
        _refresh = 0.5f;
        if (Dungeon.Cleared)
        {
            _label.Text = "Cleared";
            _label.AddThemeColorOverride("font_color", new Color("8a8494"));
            return;
        }
        int diff = Dungeon.Level - Area.Run.Level;
        _label.Text = $"Lv {Dungeon.Level}" + (diff >= 3 ? "  DEADLY" : "");
        _label.AddThemeColorOverride("font_color", DifficultyColor(diff));
    }
}
