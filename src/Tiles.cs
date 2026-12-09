using Godot;

namespace Necromancer;

/// <summary>Tile ids: what each world cell is. The ground shader (Ground.cs) and objects (Objects.cs) draw them.</summary>
public enum Tile
{
    Grass, Grass2, TallGrass, Tree, Water, Sand, Dirt, Rock,
    Cobble, HouseWall, Roof, Door, DFloor, DWall, Cave, Stairs,
    VillageIcon, Grave, Fence, DFloor2, DeepWater, Forest, Shrine, Well,
    Void, Ice, Rampart,
    Battlement, Gate,                       // fortress towers (shoot over them) and the barred gate
}

public static class Tiles
{
    public const int Size = 16;

    /// <summary>Trees are not solid: you walk through the forest, under the leaves.</summary>
    public static bool IsSolid(Tile t) => t switch
    {
        Tile.Water or Tile.Rock or Tile.HouseWall or Tile.Roof or Tile.Door or
        Tile.DWall or Tile.Void or Tile.Rampart or Tile.Battlement or Tile.Gate or Tile.Grave or Tile.Fence or Tile.DeepWater or Tile.Shrine or Tile.Well => true,
        _ => false,
    };

    /// <summary>Tiles where projectiles stop. Water is solid to walkers but bolts fly over it.</summary>
    /// Fortress walls stop shots and sight; only the towers' battlements are low enough to shoot over.
    public static bool BlocksShots(Tile t) => IsSolid(t) && t != Tile.Water && t != Tile.DeepWater && t != Tile.Grave && t != Tile.Fence && t != Tile.Battlement;

    /// <summary>A fortress's curtain wall or gate: nothing on one side notices anything on the other.</summary>
    public static bool IsFortressWall(Tile t) => t is Tile.Rampart or Tile.Gate;
}
