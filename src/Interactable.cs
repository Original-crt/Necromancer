using System;
using Godot;

namespace Necromancer;

/// <summary>Anything the player can use with E: NPCs, shrines, chests.</summary>
public partial class Interactable : Node2D
{
    public string Prompt = "";
    /// <summary>When set, the prompt is worked out each time it is shown (a door that unlocks, a price that changes).</summary>
    public Func<string> Dynamic;
    public string Text => Dynamic?.Invoke() ?? Prompt;
    public Action<Interactable> OnUse;
    public bool Enabled = true;
}
