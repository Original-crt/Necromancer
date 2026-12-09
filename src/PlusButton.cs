using System;
using Godot;

namespace Necromancer;

/// <summary>A small "+" box for spending a stat point.</summary>
public partial class PlusButton : ColorRect
{
    public event Action Clicked;
    bool _disabled, _hover;
    Label _label;

    public bool Disabled
    {
        get => _disabled;
        set { _disabled = value; Restyle(); }
    }

    public override void _Ready()
    {
        Size = new Vector2(13, 11);
        MouseFilter = MouseFilterEnum.Stop;
        _label = Art.MakeLabel(8, Colors.White);
        _label.Text = "+";
        _label.Position = new Vector2(3, -1);
        _label.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_label);
        MouseEntered += () => { _hover = true; Restyle(); };
        MouseExited += () => { _hover = false; Restyle(); };
        GuiInput += ev =>
        {
            if (!_disabled && ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Clicked?.Invoke();
        };
        Restyle();
    }

    void Restyle()
    {
        Color = _disabled ? new Color("1d1726") : _hover ? new Color("8a5ccc") : new Color("4a2c78");
        if (_label != null) _label.Modulate = _disabled ? new Color(1, 1, 1, 0.25f) : Ui.Gold;
    }
}
