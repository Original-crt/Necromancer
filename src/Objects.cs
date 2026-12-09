using Godot;

namespace Necromancer;

/// <summary>Things that stand on the ground: trees, houses, props. Atlas layout matches tools/gen_objects.py.</summary>
public enum Obj
{
    None, Oak, Oak2, Pine, DeadTree, Well, Shrine, Lamp, CryptGate, Pillar,
    Grave, Fence, Bones, Bush, Boulder, Mushrooms, Flowers, Barrel, Crate, Hay, Stump,
    HouseRust5, HouseSlate5, HouseMoss5, HouseRust6, HouseSlate6, HouseMoss6,
    // Village points of interest, fortress dressing, dungeon dressing
    Blacksmith, Bank, Inn, Anvil, GoldPile, Brazier, Banner,
    Sarcophagus, IceCrystal, GiantMushroom, Cogwheel, Pew, LavaVent, Urn, Candelabra,
}

public static class Objects
{
    /// <summary>Atlas cell, size in cells, and how the texture sits relative to its anchor cell.</summary>
    public static (Vector2I cell, Vector2I size, Vector2I origin) Info(Obj o) => o switch
    {
        Obj.Oak => (new(0, 0), new(2, 2), Tall(2, 2)),
        Obj.Oak2 => (new(2, 0), new(2, 2), Tall(2, 2)),
        Obj.Pine => (new(4, 0), new(2, 2), Tall(2, 2)),
        Obj.DeadTree => (new(6, 0), new(2, 2), Tall(2, 2)),
        Obj.Well => (new(8, 0), new(1, 2), Tall(1, 2)),
        Obj.Shrine => (new(9, 0), new(1, 2), Tall(1, 2)),
        Obj.Lamp => (new(10, 0), new(1, 2), Tall(1, 2)),
        Obj.CryptGate => (new(11, 0), new(2, 2), new(-8, 8)),
        Obj.Pillar => (new(13, 0), new(1, 2), Tall(1, 2)),
        Obj.Grave => (new(0, 2), new(1, 1), Vector2I.Zero),
        Obj.Fence => (new(1, 2), new(1, 1), Vector2I.Zero),
        Obj.Bones => (new(2, 2), new(1, 1), Vector2I.Zero),
        Obj.Bush => (new(3, 2), new(1, 1), Vector2I.Zero),
        Obj.Boulder => (new(4, 2), new(1, 1), Vector2I.Zero),
        Obj.Mushrooms => (new(5, 2), new(1, 1), Vector2I.Zero),
        Obj.Flowers => (new(6, 2), new(1, 1), Vector2I.Zero),
        Obj.Barrel => (new(7, 2), new(1, 1), Vector2I.Zero),
        Obj.Crate => (new(8, 2), new(1, 1), Vector2I.Zero),
        Obj.Hay => (new(9, 2), new(1, 1), Vector2I.Zero),
        Obj.Stump => (new(10, 2), new(1, 1), Vector2I.Zero),
        Obj.HouseRust5 => (new(0, 3), new(5, 4), House(5)),
        Obj.HouseSlate5 => (new(5, 3), new(5, 4), House(5)),
        Obj.HouseMoss5 => (new(10, 3), new(5, 4), House(5)),
        Obj.HouseRust6 => (new(0, 7), new(6, 4), House(6)),
        Obj.HouseSlate6 => (new(6, 7), new(6, 4), House(6)),
        Obj.HouseMoss6 => (new(12, 7), new(6, 4), House(6)),
        Obj.Blacksmith => (new(0, 11), new(6, 4), House(6)),
        Obj.Bank => (new(6, 11), new(6, 4), House(6)),
        Obj.Inn => (new(12, 11), new(6, 4), House(6)),
        Obj.Brazier => (new(18, 11), new(1, 2), Tall(1, 2)),
        Obj.Banner => (new(19, 11), new(1, 2), Tall(1, 2)),
        Obj.IceCrystal => (new(18, 13), new(1, 2), Tall(1, 2)),
        Obj.GiantMushroom => (new(19, 13), new(1, 2), Tall(1, 2)),
        Obj.Candelabra => (new(0, 15), new(1, 2), Tall(1, 2)),
        Obj.Anvil => (new(1, 15), new(1, 1), Vector2I.Zero),
        Obj.GoldPile => (new(2, 15), new(1, 1), Vector2I.Zero),
        Obj.Sarcophagus => (new(3, 15), new(1, 1), Vector2I.Zero),
        Obj.Cogwheel => (new(4, 15), new(1, 1), Vector2I.Zero),
        Obj.Pew => (new(5, 15), new(1, 1), Vector2I.Zero),
        Obj.LavaVent => (new(6, 15), new(1, 1), Vector2I.Zero),
        Obj.Urn => (new(7, 15), new(1, 1), Vector2I.Zero),
        _ => (Vector2I.Zero, Vector2I.One, Vector2I.Zero),
    };

    // A w x h object whose bottom row is centred on the anchor cell.
    static Vector2I Tall(int w, int h) => new(0, (h - 1) * Tiles.Size / 2);

    // Houses anchor on the bottom-left cell of their 3-row footprint; the roof overhangs one row above it.
    static Vector2I House(int w) => new(-(w - 1) * Tiles.Size / 2, 3 * Tiles.Size / 2);

    public static Obj HouseFor(int width, int variant) =>
        (width >= 6 ? Obj.HouseRust6 : Obj.HouseRust5) + (variant % 3);

    static TileSet _set;

    public static TileSet TileSet
    {
        get
        {
            if (_set != null) return _set;
            var ts = new TileSet { TileSize = new Vector2I(Tiles.Size, Tiles.Size) };
            var src = new TileSetAtlasSource
            {
                Texture = GD.Load<Texture2D>("res://assets/sprites/objects.png"),
                TextureRegionSize = new Vector2I(Tiles.Size, Tiles.Size),
            };
            ts.AddSource(src, 0);
            foreach (Obj o in System.Enum.GetValues(typeof(Obj)))
            {
                if (o == Obj.None) continue;
                var (cell, size, origin) = Info(o);
                src.CreateTile(cell, size);
                src.GetTileData(cell, 0).TextureOrigin = origin;
            }
            _set = ts;
            return ts;
        }
    }

    /// <summary>The leafy trees' canopies (canopy.png, same layout as objects.png), drawn above everyone.</summary>
    static TileSet _canopy;

    public static bool HasCanopy(Obj o) => o is Obj.Oak or Obj.Oak2 or Obj.Pine;

    public static TileSet CanopySet
    {
        get
        {
            if (_canopy != null) return _canopy;
            var ts = new TileSet { TileSize = new Vector2I(Tiles.Size, Tiles.Size) };
            var src = new TileSetAtlasSource
            {
                Texture = GD.Load<Texture2D>("res://assets/sprites/canopy.png"),
                TextureRegionSize = new Vector2I(Tiles.Size, Tiles.Size),
            };
            ts.AddSource(src, 0);
            foreach (var o in new[] { Obj.Oak, Obj.Oak2, Obj.Pine })
            {
                var (cell, size, origin) = Info(o);
                src.CreateTile(cell, size);
                src.GetTileData(cell, 0).TextureOrigin = origin;
            }
            _canopy = ts;
            return ts;
        }
    }

    /// <summary>Invisible tile set used purely for collision (one solid square).</summary>
    static TileSet _collision;

    public static TileSet CollisionSet
    {
        get
        {
            if (_collision != null) return _collision;
            var ts = new TileSet { TileSize = new Vector2I(Tiles.Size, Tiles.Size) };
            ts.AddPhysicsLayer();
            ts.SetPhysicsLayerCollisionLayer(0, 1);
            ts.SetPhysicsLayerCollisionMask(0, 0);
            var img = Image.CreateEmpty(Tiles.Size, Tiles.Size, false, Image.Format.Rgba8);
            var src = new TileSetAtlasSource { Texture = ImageTexture.CreateFromImage(img), TextureRegionSize = new Vector2I(Tiles.Size, Tiles.Size) };
            ts.AddSource(src, 0);
            src.CreateTile(Vector2I.Zero);
            var data = src.GetTileData(Vector2I.Zero, 0);
            float h = Tiles.Size / 2f;
            data.AddCollisionPolygon(0);
            data.SetCollisionPolygonPoints(0, 0, new[] { new Vector2(-h, -h), new Vector2(h, -h), new Vector2(h, h), new Vector2(-h, h) });
            _collision = ts;
            return ts;
        }
    }

    static uint Hash(int x, int y, int salt)
    {
        unchecked
        {
            uint h = (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u ^ (uint)salt * 0xC2B2AE3Du;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12;
            return h;
        }
    }

    /// <summary>The object that naturally stands on a world tile (structures add their own on top).</summary>
    public static Obj For(Tile t, int x, int y, int seed)
    {
        uint h = Hash(x, y, seed) % 1000;
        switch (t)
        {
            case Tile.Tree:
                return h < 380 ? Obj.Pine : h < 650 ? Obj.Oak : h < 920 ? Obj.Oak2 : Obj.DeadTree;
            case Tile.Grave: return Obj.Grave;
            case Tile.Fence or Tile.Gate: return Obj.Fence;
            case Tile.Shrine: return Obj.Shrine;
            case Tile.Well: return Obj.Well;
            case Tile.DFloor2: return Obj.None;
            case Tile.Grass:
                return h < 6 ? Obj.Bush : h < 10 ? Obj.Boulder : h < 14 ? Obj.Stump : Obj.None;
            case Tile.Grass2:
                return h < 40 ? Obj.Flowers : h < 46 ? Obj.Bush : Obj.None;
            case Tile.TallGrass:
                return h < 12 ? Obj.Bush : Obj.None;
            case Tile.Forest:
                return h < 25 ? Obj.Mushrooms : h < 45 ? Obj.Bush : h < 55 ? Obj.Stump : Obj.None;
            default: return Obj.None;
        }
    }
}
