using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>Crypt is a dungeon's entrance in the overworld; Dungeon is its inside; Citadel is where the Dawnblade waits.</summary>
public enum StructureKind { Village, Crypt, Dungeon, Citadel, Fortress }

public enum DungeonStyle { Catacomb, Cave, Ruins, IceCave, Pyramid, Forge, Fungal, Clockwork, Abbey }

public enum TrapKind { Spikes, Darts, Rockfall, Icicle, Quicksand, FlameJet, SporePuff, SawBlade, CurseRune }

/// <summary>A village, dungeon or citadel stamped into the endless world. Layout cells that are null keep the natural ground.</summary>
public class Structure
{
    public StructureKind Kind;
    public Vector2I Region;
    public Vector2I Origin;
    public Vector2I Size;
    public Tile?[,] Layout;
    public string Name = "";
    public int Level = 1;

    // Village points of interest (world tiles).
    public Vector2I ElderPos, ShrinePos;
    public readonly List<Vector2I> VillagerHomes = new();
    public Vector2I BlacksmithPos, BankPos, InnPos;   // the tile in front of each door; zero = this village has none
    public bool HasSmith => BlacksmithPos != Vector2I.Zero;
    public bool HasBank => BankPos != Vector2I.Zero;
    public bool HasInn => InnPos != Vector2I.Zero;
    public readonly List<Vector2I> Towers = new();    // fortress: an archer's post in each corner tower
    public readonly List<(Rect2I wall, Vector2I outside)> Breaches = new();   // fortress: weak wall sections
    public bool Living => Kind is StructureKind.Village or StructureKind.Fortress;   // home to people who can be disguised from

    // Dungeon points of interest (world tiles). Entrance is the overworld tile just outside the way in.
    public readonly List<Rect2I> Rooms = new();
    public Vector2I BossPos, ChestPos, Entrance, Door;
    public DungeonStyle Style;
    public Structure Interior, Parent;      // entrance <-> inside
    public Vector2I ExitPos, Arrival;       // inside: the stairs out, and where you arrive
    public Vector2I BossExit;               // inside: the rune gate in the boss room (placed when the dungeon is populated)
    public readonly List<(Vector2I tile, TrapKind kind, Vector2I dir)> Traps = new();
    public readonly List<Vector2I> SpawnPoints = new();
    public readonly List<Vector2I> Lights = new();

    // Objects drawn on top of the layout (houses, lamps, the crypt gate), anchored on a world tile.
    public readonly List<(Vector2I tile, Obj obj)> Props = new();

    // Runtime state, survives the structure streaming out and back in.
    public bool Active, Cleared, ChestOpened;
    public bool Alarmed; // the village has seen the necromancer for what they are
    public float SavedHp = -1; // the Dawnblade's wounds persist if you run away
    public int GuardsKilled, ArchersKilled, VillagersKilled, KnightsKilled;
    public bool SmithLooted, BankLooted;
    public int Breached;   // bit i: fortress wall section i has been smashed
    public readonly List<Node> Spawned = new();

    public Rect2I Rect => new(Origin, Size);
    public Vector2I Center => Origin + Size / 2;
    public bool Contains(Vector2I t) => Rect.HasPoint(t);
}

/// <summary>
/// Deterministic, endless world: biome noise plus structures placed one-per-region.
/// Any tile can be generated on demand from (seed, x, y).
/// </summary>
public partial class WorldGen
{
    public const int RegionSize = 96;
    // The overworld is an island WorldRadius regions across (deep sea beyond, far past the citadel). Dungeon
    // interiors live in "pocket" regions north of the sea. They must stay fairly close to the origin: physics runs
    // in 32-bit floats, and at a million pixels out bodies wedge themselves into wall corners.
    public const int WorldRadius = 30;
    const int PocketBase = -100, PocketLimit = -35;
    public readonly int Seed;
    public readonly Vector2I CitadelRegion;
    public readonly Vector2I Spawn = new(48, 66);

    readonly FastNoiseLite _elev, _moist, _detail, _ridge;
    readonly Dictionary<Vector2I, Structure> _regions = new();
    /// <summary>Every structure generated so far (overworld parts and dungeon insides).</summary>
    public IEnumerable<Structure> KnownStructures => _regions.Values.Where(s => s != null).SelectMany(s => s.Interior != null ? new[] { s, s.Interior } : new[] { s }).Distinct();
    readonly Vector2I _firstCryptRegion;

    public WorldGen(int seed)
    {
        Seed = seed;
        // Smooth shapes: fewer, softer octaves and a gentle domain warp give flowing coasts and biome
        // edges instead of ragged ones, and the detail layer is soft patches rather than per-tile static.
        _elev = new FastNoiseLite
        {
            Seed = seed, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.012f, FractalOctaves = 3, FractalGain = 0.42f,
            DomainWarpEnabled = true, DomainWarpType = FastNoiseLite.DomainWarpTypeEnum.SimplexReduced, DomainWarpAmplitude = 22f, DomainWarpFrequency = 0.008f, DomainWarpFractalType = FastNoiseLite.DomainWarpFractalTypeEnum.None,
        };
        _moist = new FastNoiseLite
        {
            Seed = seed + 101, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.02f, FractalOctaves = 2, FractalGain = 0.4f,
            DomainWarpEnabled = true, DomainWarpType = FastNoiseLite.DomainWarpTypeEnum.SimplexReduced, DomainWarpAmplitude = 16f, DomainWarpFrequency = 0.012f, DomainWarpFractalType = FastNoiseLite.DomainWarpFractalTypeEnum.None,
        };
        _detail = new FastNoiseLite { Seed = seed + 202, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.055f, FractalOctaves = 2, FractalGain = 0.25f };
        _ridge = new FastNoiseLite
        {
            Seed = seed + 303, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.009f,
            FractalType = FastNoiseLite.FractalTypeEnum.Ridged, FractalOctaves = 3,
        };
        _firstCryptRegion = (Hash(0, 0, 7) % 2 == 0) ? new Vector2I(1, 0) : new Vector2I(-1, 0);
        float ang = Hash(0, 0, 11) % 360 * Mathf.Pi / 180f;
        CitadelRegion = new Vector2I(Mathf.RoundToInt(Mathf.Cos(ang) * 8.5f), Mathf.RoundToInt(Mathf.Sin(ang) * 7.5f));
    }

    public static bool IsPocketRegion(Vector2I r) => r.Y <= PocketLimit;
    public static bool IsPocket(Vector2I tile) => IsPocketRegion(RegionOf(tile));
    static Vector2I PocketOf(Vector2I region) => new(region.X * 2, PocketBase + region.Y * 2);

    uint Hash(int a, int b, int salt)
    {
        unchecked
        {
            uint h = (uint)Seed * 0x9E3779B1u ^ (uint)a * 0x85EBCA77u ^ (uint)b * 0xC2B2AE3Du ^ (uint)salt * 0x27D4EB2Fu;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h;
        }
    }

    public static Vector2I RegionOf(Vector2I tile) => new(Mathf.FloorToInt(tile.X / (float)RegionSize), Mathf.FloorToInt(tile.Y / (float)RegionSize));

    public Tile Generate(int x, int y)
    {
        var t = new Vector2I(x, y);
        var s = StructureAt(t);
        if (IsPocket(t)) return s?.Layout[x - s.Origin.X, y - s.Origin.Y] ?? Tile.Void;
        var r = RegionOf(t);
        if (Mathf.Abs(r.X) >= WorldRadius || Mathf.Abs(r.Y) >= WorldRadius) return Tile.DeepWater; // the edge of the world
        if (s != null)
        {
            var cell = s.Layout[x - s.Origin.X, y - s.Origin.Y];
            return cell ?? Cleared(Base(x, y));
        }
        if (IsRoad(t) || SpawnRoad.Contains(t)) return Tile.Dirt;
        if (((Vector2)(t - Spawn)).LengthSquared() < 25) return Cleared(Base(x, y));
        return Base(x, y);
    }

    // Every structure is linked by a dirt road to the structure in the region to its east (if any).
    // Roads bridge water and cut through rock, so the starting village always reaches the first crypt.
    readonly Dictionary<Vector2I, HashSet<Vector2I>> _roads = new();

    static Vector2I DoorOf(Structure s) => s.Living ? s.Origin + new Vector2I(s.Size.X / 2 - 1, s.Size.Y) : s.Entrance;

    HashSet<Vector2I> RoadEast(Vector2I region)
    {
        if (_roads.TryGetValue(region, out var road)) return road;
        road = new HashSet<Vector2I>();
        _roads[region] = road;
        var a = StructureForRegion(region);
        var b = StructureForRegion(region + Vector2I.Right);
        if (a == null || b == null) return road;
        var from = DoorOf(a);
        var to = DoorOf(b);
        // Both doors face south: drop below both, run east, then come back up.
        int low = Math.Max(from.Y, to.Y) + 2;
        void Add(int x, int y)
        {
            for (int dx = 0; dx <= 1; dx++)
            {
                var t = new Vector2I(x + dx, y);
                if (StructureAt(t) == null) road.Add(t);
            }
        }
        void AddV(int x, int y) { Add(x, y); }
        for (int y = from.Y; y <= low; y++) AddV(from.X, y);
        for (int x = Math.Min(from.X, to.X); x <= Math.Max(from.X, to.X); x++) { Add(x, low); Add(x, low + 1); }
        for (int y = to.Y; y <= low; y++) AddV(to.X, y);
        return road;
    }

    HashSet<Vector2I> _spawnRoad;

    /// <summary>A track from where you wake to the first (easiest) dungeon.</summary>
    HashSet<Vector2I> SpawnRoad
    {
        get
        {
            if (_spawnRoad != null) return _spawnRoad;
            _spawnRoad = new HashSet<Vector2I>();
            var crypt = StructureForRegion(_firstCryptRegion);
            var from = Spawn + new Vector2I(0, 1);
            var to = crypt.Entrance;
            int low = Math.Max(from.Y, to.Y) + 2;
            void Add(int x, int y) { for (int dx = 0; dx <= 1; dx++) { var t = new Vector2I(x + dx, y); if (StructureAt(t) == null) _spawnRoad.Add(t); } }
            for (int y = from.Y; y <= low; y++) Add(from.X, y);
            for (int x = Math.Min(from.X, to.X); x <= Math.Max(from.X, to.X); x++) { Add(x, low); Add(x, low + 1); }
            for (int y = to.Y; y <= low; y++) Add(to.X, y);
            return _spawnRoad;
        }
    }

    /// <summary>
    /// How dangerous a spot is, by distance (in tiles) from where you wake. It rises in quiet jumps:
    /// the fields around spawn (1-2), the near wilds (3-5), the far wilds (7-10), the badlands (12-16), and beyond.
    /// </summary>
    public static int LevelAt(float dist)
    {
        if (dist < 150) return 1 + (int)(dist / 100);
        if (dist < 300) return 3 + (int)((dist - 150) / 60);
        if (dist < 480) return 7 + (int)((dist - 300) / 50);
        if (dist < 700) return 12 + (int)((dist - 480) / 45);
        return 18 + (int)((dist - 700) / 40);
    }

    bool IsRoad(Vector2I t)
    {
        var r = RegionOf(t);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 0; dx++)
                if (RoadEast(r + new Vector2I(dx, dy)).Contains(t)) return true;
        return false;
    }

    public Tile Base(int x, int y)
    {
        float e = _elev.GetNoise2D(x, y) * 1.5f;
        float m = _moist.GetNoise2D(x, y);
        float d = _detail.GetNoise2D(x, y) * 1.5f;
        float ridge = _ridge.GetNoise2D(x, y);
        if (e < -0.42f) return Tile.DeepWater;
        if (e < -0.28f) return Tile.Water;
        if (e < -0.21f) return Tile.Sand;
        if (ridge > 0.72f && e > -0.05f) return Tile.Rock;
        // A few lone trees stand out in the open, mostly near groves (a sparse hash, not noise speckle).
        bool lone = Hash(x, y, 404) % 1000 < 9;
        if (m > 0.2f) return d > -0.2f ? Tile.Tree : Tile.Forest;
        if (m > 0.12f) return d > 0.35f || lone ? Tile.Tree : Tile.TallGrass;   // the forest edge thins into meadow
        if (m > 0.04f) return d > 0.65f || (lone && d > 0) ? Tile.Tree : Tile.TallGrass;
        if (d > 0.75f || (lone && d > 0.3f)) return Tile.Tree;
        return d > 0.18f ? Tile.Grass2 : d < -0.45f ? Tile.TallGrass : Tile.Grass;
    }

    static Tile Cleared(Tile t) => t switch
    {
        Tile.Tree or Tile.Rock or Tile.Water or Tile.DeepWater => Tile.Grass,
        Tile.TallGrass or Tile.Forest => Tile.Grass,
        _ => t,
    };

    public static string BiomeName(Tile t) => t switch
    {
        Tile.Forest or Tile.Tree => "Gloomwood",
        Tile.Sand or Tile.Water or Tile.DeepWater => "Drowned Shore",
        Tile.Rock => "Ashen Crags",
        Tile.TallGrass => "Whispering Fields",
        _ => "The Blighted Wilds",
    };

    public Structure StructureAt(Vector2I tile)
    {
        var s = StructureForRegion(RegionOf(tile));
        return s != null && s.Contains(tile) ? s : null;
    }

    public Structure StructureForRegion(Vector2I region)
    {
        if (_regions.TryGetValue(region, out var s)) return s;
        if (IsPocketRegion(region))
        {
            // A pocket region holds the inside of the dungeon whose entrance is in the matching overworld region.
            s = null;
            int ry = region.Y - PocketBase;
            if (region.X % 2 == 0 && ry % 2 == 0)
            {
                var owner = new Vector2I(region.X / 2, ry / 2);
                if (!IsPocketRegion(owner)) s = StructureForRegion(owner)?.Interior;
            }
            _regions[region] = s;
            return s;
        }
        s = MakeStructure(region);
        _regions[region] = s;
        return s;
    }

    public IEnumerable<Structure> StructuresNear(Vector2I tile, int regionRadius)
    {
        var r = RegionOf(tile);
        for (int dy = -regionRadius; dy <= regionRadius; dy++)
            for (int dx = -regionRadius; dx <= regionRadius; dx++)
            {
                var s = StructureForRegion(r + new Vector2I(dx, dy));
                if (s != null) yield return s;
            }
    }

    /// <summary>What a region holds, decided from hashes alone (cheap: nothing is built).</summary>
    StructureKind? KindOf(Vector2I region)
    {
        StructureKind? kind = null;
        if (Mathf.Abs(region.X) >= WorldRadius || Mathf.Abs(region.Y) >= WorldRadius) return null;
        if (region == CitadelRegion) kind = StructureKind.Citadel;
        else if (region == Vector2I.Zero) kind = null; // you wake in the open fields
        else if (region == _firstCryptRegion) kind = StructureKind.Crypt;
        else if (region == -_firstCryptRegion) kind = null; // breathing room on the other side of spawn
        else
        {
            // Near spawn there are only a few easy dungeons; villages start further out.
            uint roll = Hash(region.X, region.Y, 1) % 100;
            bool inner = ((Vector2)region).Length() < 1.8f;
            var B = Balance.C;
            if (inner) kind = roll < 45 ? StructureKind.Crypt : null;
            else if (roll < B.FortressChance && distRegionsOf(region) >= 3) kind = StructureKind.Fortress;
            else if (roll >= B.FortressChance && roll < B.FortressChance + B.VillageChance) kind = StructureKind.Village;
            else if (roll >= B.FortressChance + B.VillageChance && roll < B.FortressChance + B.VillageChance + B.CryptChance) kind = StructureKind.Crypt;
        }
        return kind;
    }

    readonly Dictionary<Vector2I, int> _newStyleIndex = new();

    /// <summary>Does this crypt region get one of the six newer dungeon kinds? (Not right by spawn; 4 in 5 elsewhere.)</summary>
    bool TakesNewStyle(Vector2I r) => r != _firstCryptRegion && ((Vector2)r).Length() >= 1.2f && KindOf(r) == StructureKind.Crypt && Hash(r.X, r.Y, 4) % 5 != 0;

    /// <summary>
    /// The newer kinds are dealt out in order of distance from spawn, so the six nearest such dungeons are one
    /// of each, the next six again, and so on: whichever way you walk, a new kind is never far.
    /// </summary>
    DungeonStyle NewStyleFor(Vector2I region)
    {
        if (!_newStyleIndex.TryGetValue(region, out int idx))
        {
            long Key(Vector2I r) => ((long)r.LengthSquared() << 16) + ((r.X + 64) << 8) + (r.Y + 64);
            long mine = Key(region);
            int R = Mathf.CeilToInt(((Vector2)region).Length());
            idx = 0;
            for (int y = -R; y <= R; y++)
                for (int x = -R; x <= R; x++)
                {
                    var r = new Vector2I(x, y);
                    if (Key(r) < mine && TakesNewStyle(r)) idx++;
                }
            _newStyleIndex[region] = idx;
        }
        // A per-world shuffle of the six, so not every world starts with the same kind.
        var order = new[] { 3, 4, 5, 6, 7, 8 };
        var shuffle = new Random((int)Hash(7, 7, 5));
        for (int i = order.Length - 1; i > 0; i--) { int j = shuffle.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
        return (DungeonStyle)order[idx % 6];
    }

    Structure MakeStructure(Vector2I region)
    {
        var kind = KindOf(region);
        if (kind == null) return null;

        var rng = new Random((int)Hash(region.X, region.Y, 2));
        var s = new Structure { Kind = kind.Value, Region = region };
        s.Size = kind switch { StructureKind.Village => new Vector2I(44, 34), StructureKind.Fortress => new Vector2I(FortressW, FortressH), StructureKind.Citadel => new Vector2I(46, 40), _ => new Vector2I(18, 16) };
        var regionOrigin = region * RegionSize;
        s.Origin = regionOrigin + new Vector2I(2 + rng.Next(RegionSize - s.Size.X - 4), 2 + rng.Next(RegionSize - s.Size.Y - 4));
        float distRegions = ((Vector2)region).Length();
        float distTiles = ((Vector2)(s.Origin + s.Size / 2 - Spawn)).Length();
        switch (kind)
        {
            case StructureKind.Village:
                s.Level = LevelAt(distTiles);
                BuildVillage(s, rng);
                break;
            case StructureKind.Fortress:
                // Better defended than any village around it.
                s.Level = Math.Min(30, LevelAt(distTiles) + 4);
                BuildFortress(s, rng);
                break;
            case StructureKind.Citadel:
                s.Level = 25;
                BuildCitadel(s, rng);
                break;
            default:
                // Deeper into the wilds, deadlier dungeons. The level is the recommended necromancer level.
                s.Level = region == _firstCryptRegion ? 1 : LevelAt(distTiles) + rng.Next(0, 2);
                s.Style = region == _firstCryptRegion ? DungeonStyle.Catacomb : (TakesNewStyle(region) ? NewStyleFor(region) : (DungeonStyle)rng.Next(3));
                BuildEntrance(s, rng);
                s.Interior = BuildInterior(s, new Random((int)Hash(region.X, region.Y, 3)));
                break;
        }
        return s;
    }

    static void BuildVillage(Structure s, Random rng)
    {
        int w = s.Size.X, h = s.Size.Y;
        var L = new Tile?[w, h];
        s.Layout = L;
        s.Name = VillageName(rng);
        int cx = w / 2, cy = h / 2;
        void Set(int x, int y, Tile t) { if (x >= 0 && y >= 0 && x < w && y < h) L[x, y] = t; }

        // Roads run all the way to the edges so the village blends into the wilds.
        for (int y = 0; y < h; y++) { Set(cx - 1, y, Tile.Cobble); Set(cx, y, Tile.Cobble); }
        for (int x = 0; x < w; x++) { Set(x, cy, Tile.Cobble); Set(x, cy + 1, Tile.Cobble); }
        for (int y = cy - 6; y <= cy + 7; y++)
            for (int x = cx - 7; x <= cx + 7; x++)
            {
                float dx = (x - cx + 0.5f) / 6.5f, dy = (y - cy - 0.5f) / 5.0f;
                if (dx * dx + dy * dy < 1) Set(x, y, Tile.Cobble);
            }
        Set(cx - 3, cy - 2, Tile.Well);
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                if (L[x, y] == null && rng.NextDouble() < 0.05) L[x, y] = Tile.Grass2;

        var houses = new List<Rect2I>
        {
            new(3, 4, 6, 3), new(11, 5, 5, 3),
            new(3, 23, 5, 3), new(11, 24, 6, 3),
            new(26, 23, 6, 3), new(34, 22, 5, 3),
        };
        // Each village has its own mix of the blacksmith, the inn and the bank: at least one, maybe all three.
        var shops = new List<Obj> { Obj.Blacksmith, Obj.Inn, Obj.Bank };
        for (int i = shops.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (shops[i], shops[j]) = (shops[j], shops[i]); }
        double roll = rng.NextDouble();
        int keep = roll < 0.4 ? 1 : roll < 0.75 ? 2 : 3;
        shops.RemoveRange(keep, shops.Count - keep);
        int big = 0;
        foreach (var r in houses)
        {
            for (int x = r.Position.X; x < r.End.X; x++)
            {
                Set(x, r.Position.Y, Tile.Roof);
                Set(x, r.Position.Y + 1, Tile.Roof);
                Set(x, r.Position.Y + 2, Tile.HouseWall);
            }
            int doorX = r.Position.X + r.Size.X / 2;
            Set(doorX, r.Position.Y + 2, Tile.Door);
            // The three big houses are the village's points of interest: the smithy, the inn and the bank.
            var front = s.Origin + new Vector2I(doorX, r.Position.Y + 3);
            Obj house = Objects.HouseFor(r.Size.X, rng.Next(3)), sideProp = rng.Next(3) switch { 0 => Obj.Barrel, 1 => Obj.Hay, _ => Obj.Crate };
            if (r.Size.X == 6 && big < shops.Count)
            {
                switch (shops[big++])
                {
                    case Obj.Blacksmith: house = Obj.Blacksmith; sideProp = Obj.Anvil; s.BlacksmithPos = front; break;
                    case Obj.Inn: house = Obj.Inn; sideProp = Obj.Barrel; s.InnPos = front; break;
                    default: house = Obj.Bank; sideProp = Obj.Crate; s.BankPos = front; break;
                }
            }
            s.Props.Add((s.Origin + new Vector2I(r.Position.X, r.Position.Y + 2), house));
            var side = s.Origin + new Vector2I(rng.Next(2) == 0 ? r.Position.X - 1 : r.End.X, r.Position.Y + 2);
            s.Props.Add((side, sideProp));
            int y0 = r.Position.Y + 3;
            if (y0 < cy) for (int y = y0; y < cy; y++) Set(doorX, y, Tile.Dirt);
            else Set(doorX, y0, Tile.Dirt);
            s.VillagerHomes.Add(s.Origin + new Vector2I(doorX, y0 + 1));
        }

        // Graveyard, north-east, fenced, opening to the south.
        var gy = new Rect2I(27, 3, 12, 8);
        for (int x = gy.Position.X; x < gy.End.X; x++) { Set(x, gy.Position.Y, Tile.Fence); Set(x, gy.End.Y - 1, Tile.Fence); }
        for (int y = gy.Position.Y; y < gy.End.Y; y++) { Set(gy.Position.X, y, Tile.Fence); Set(gy.End.X - 1, y, Tile.Fence); }
        int gate = gy.Position.X + 5;
        for (int y = gy.End.Y - 1; y < cy; y++) { Set(gate, y, Tile.Dirt); Set(gate + 1, y, Tile.Dirt); }
        for (int x = gy.Position.X + 1; x < gy.End.X - 1; x++)
            for (int y = gy.Position.Y + 1; y < gy.End.Y - 1; y++)
                if (L[x, y] == null) L[x, y] = Tile.Grass;
        for (int x = gy.Position.X + 2; x < gy.End.X - 2; x += 2)
            for (int y = gy.Position.Y + 2; y < gy.End.Y - 2; y += 3)
            {
                if (x == gate || x == gate + 1) continue;
                Set(x, y, Tile.Grave);
            }

        // Lamp posts line the roads; warm light marks safety.
        foreach (var lp in new[] { new Vector2I(cx - 2, 3), new Vector2I(cx + 1, h - 4), new Vector2I(4, cy - 1), new Vector2I(w - 5, cy + 2), new Vector2I(cx - 7, cy - 4), new Vector2I(cx + 6, cy + 5) })
            if (L[lp.X, lp.Y] == null) s.Props.Add((s.Origin + lp, Obj.Lamp));

        s.ElderPos = s.Origin + new Vector2I(cx - 3, cy);   // the plaza, where guards muster
    }

    static float distRegionsOf(Vector2I region) => ((Vector2)region).Length();

    static string VillageName(Random r)
    {
        string[] a = { "Ash", "Raven", "Mire", "Thorn", "Grey", "Hollow", "Crow", "Bleak", "Wither", "Dusk" };
        string[] b = { "ford", "wick", "stead", "moor", "vale", "barrow", "hollow", "fen", "by", "mere" };
        return a[r.Next(a.Length)] + b[r.Next(b.Length)];
    }

    static readonly Dictionary<DungeonStyle, string[]> DungeonNames = new()
    {
        [DungeonStyle.Catacomb] = new[] { "Weeping Catacomb", "Bone Vault", "Sunken Ossuary", "Hollow Catacomb", "Black Barrow", "Old Crypt" },
        [DungeonStyle.Cave] = new[] { "Gloam Caves", "Spider Hollow", "Dripping Grotto", "Wormwound Cave", "Blind Deeps" },
        [DungeonStyle.Ruins] = new[] { "Drowned Halls", "Fallen Keep", "Sunken Keep", "Broken Sanctum", "Mire Temple" },
        [DungeonStyle.IceCave] = new[] { "Rime Hollow", "Frostfang Caverns", "Glacier Maw", "Shiverdeep", "Hoarfrost Grotto" },
        [DungeonStyle.Pyramid] = new[] { "Tomb of Sekhaten", "Sunken Pyramid", "Dune Sepulchre", "Pyramid of Ash", "Scarab Vault" },
        [DungeonStyle.Forge] = new[] { "Cinder Forge", "Magma Depths", "Ashfall Crucible", "Emberdeep", "Molten Halls" },
        [DungeonStyle.Fungal] = new[] { "Sporewood Grotto", "Mycelium Warren", "Rotcap Hollow", "Moldering Deep", "Fungal Mire" },
        [DungeonStyle.Clockwork] = new[] { "Brass Vault", "Cogwork Halls", "Gearspire Engine", "Ticking Labyrinth", "Iron Foundry" },
        [DungeonStyle.Abbey] = new[] { "Hollow Abbey", "Chapel of Whispers", "Ashen Cloister", "Abbey of the Pale Saint", "Cursed Priory" },
    };

    public static string StyleName(DungeonStyle s) => s switch
    {
        DungeonStyle.Cave => "cave",
        DungeonStyle.Ruins => "ruins",
        DungeonStyle.IceCave => "ice cave",
        DungeonStyle.Pyramid => "pyramid",
        DungeonStyle.Forge => "magma forge",
        DungeonStyle.Fungal => "fungal grotto",
        DungeonStyle.Clockwork => "clockwork vault",
        DungeonStyle.Abbey => "haunted abbey",
        _ => "catacomb",
    };

    /// <summary>The overworld part of a dungeon: just a way in. The inside is a separate place (see <see cref="BuildInterior"/>).</summary>
    static void BuildEntrance(Structure s, Random rng)
    {
        int w = s.Size.X, h = s.Size.Y;
        var L = new Tile?[w, h];
        s.Layout = L;
        var names = DungeonNames[s.Style];
        s.Name = $"The {names[rng.Next(names.Length)]}";
        void Set(int x, int y, Tile t) { if (x >= 0 && y >= 0 && x < w && y < h) L[x, y] = t; }
        int cx = w / 2 - 1;
        if (BuildThemedEntrance(s, L, rng)) { s.Entrance = s.Door + new Vector2I(0, 2); return; }
        switch (s.Style)
        {
            case DungeonStyle.Catacomb:
            {
                // A mausoleum in a little graveyard; the stairs lead down.
                for (int y = 3; y <= 8; y++)
                    for (int x = cx - 3; x <= cx + 4; x++)
                        Set(x, y, Tile.Rock);
                Set(cx, 8, Tile.Stairs);
                Set(cx + 1, 8, Tile.Stairs);
                s.Props.Add((s.Origin + new Vector2I(cx, 8), Obj.CryptGate));
                for (int y = 9; y < h; y++) { Set(cx, y, Tile.Dirt); Set(cx + 1, y, Tile.Dirt); }
                foreach (var g in new[] { new Vector2I(cx - 6, 10), new Vector2I(cx - 6, 13), new Vector2I(cx - 3, 12), new Vector2I(cx + 4, 12), new Vector2I(cx + 7, 10), new Vector2I(cx + 7, 13) })
                {
                    Set(g.X, g.Y, Tile.Grave);
                }
                s.Props.Add((s.Origin + new Vector2I(cx - 4, 9), Obj.Lamp));
                s.Door = s.Origin + new Vector2I(cx, 8);
                break;
            }
            case DungeonStyle.Cave:
            {
                // A rocky hill with a dark mouth on its south side.
                float w1 = (float)rng.NextDouble() * 10;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f - w / 2f) / 7.5f, dy = (y + 0.5f - 6.5f) / 5f;
                        float ang = Mathf.Atan2(dy, dx);
                        float edge = 1 + 0.12f * Mathf.Sin(ang * 4 + w1) + 0.08f * Mathf.Sin(ang * 7 + w1 * 2);
                        if (dx * dx + dy * dy < edge * edge) L[x, y] = Tile.Rock;
                    }
                int mouth = 0;
                for (int y = 0; y < h; y++) if (L[cx, y] == Tile.Rock && L[cx + 1, y] == Tile.Rock) mouth = y;
                for (int y = mouth - 1; y <= mouth; y++) { Set(cx, y, Tile.Stairs); Set(cx + 1, y, Tile.Stairs); }
                for (int y = mouth + 1; y < h; y++) { Set(cx, y, Tile.Dirt); Set(cx + 1, y, Tile.Dirt); }
                s.Door = s.Origin + new Vector2I(cx, mouth);
                break;
            }
            default:
            {
                // Broken walls around stairs into the drowned halls below.
                for (int y = 0; y < h - 2; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f - w / 2f) / 7.5f, dy = (y + 0.5f - 7f) / 6f;
                        float r = dx * dx + dy * dy;
                        if (r < 1) L[x, y] = Tile.Cobble;
                        if (r > 0.62f && r < 1 && y < 11 && rng.NextDouble() < 0.75) L[x, y] = Tile.Rock;
                    }
                for (int y = 5; y <= 7; y++) { Set(cx, y, Tile.Stairs); Set(cx + 1, y, Tile.Stairs); }
                for (int y = 8; y < h; y++) { Set(cx, y, Tile.Cobble); Set(cx + 1, y, Tile.Cobble); }
                foreach (var p in new[] { new Vector2I(cx - 3, 5), new Vector2I(cx + 4, 5), new Vector2I(cx - 3, 9), new Vector2I(cx + 4, 9) })
                    s.Props.Add((s.Origin + p, Obj.Pillar));
                s.Door = s.Origin + new Vector2I(cx, 7);
                break;
            }
        }
        s.Entrance = s.Door + new Vector2I(0, 2);
    }

    /// <summary>
    /// Builds the inside of a dungeon. It lives in a "pocket" of the tile grid far to the north that the
    /// overworld never reaches, so the same streaming, pathfinding and rendering work there unchanged.
    /// </summary>
    Structure BuildInterior(Structure parent, Random rng)
    {
        var region = PocketOf(parent.Region);
        var d = new Structure
        {
            Kind = StructureKind.Dungeon, Region = region, Style = parent.Style, Level = parent.Level, Name = parent.Name, Parent = parent,
            Size = new Vector2I(84, 70),
        };
        d.Origin = region * RegionSize + new Vector2I(6, 6);
        switch (parent.Style)
        {
            case DungeonStyle.Cave: CarveCave(d, rng); break;
            case DungeonStyle.IceCave: CarveIceCave(d, rng); break;
            case DungeonStyle.Forge: CarveForge(d, rng); break;
            case DungeonStyle.Fungal: CarveFungal(d, rng); break;
            case DungeonStyle.Pyramid: CarvePyramid(d, rng); break;
            case DungeonStyle.Clockwork: CarveClockwork(d, rng); break;
            case DungeonStyle.Abbey: CarveAbbey(d, rng); break;
            default: CarveHalls(d, rng, parent.Style == DungeonStyle.Ruins); break;
        }
        return d;
    }

    static readonly Vector2I[] Four = { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };

    static int[,] Distances(bool[,] floor, Vector2I from)
    {
        int w = floor.GetLength(0), h = floor.GetLength(1);
        var dist = new int[w, h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) dist[x, y] = -1;
        var q = new Queue<Vector2I>();
        dist[from.X, from.Y] = 0;
        q.Enqueue(from);
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            foreach (var d in Four)
            {
                var n = c + d;
                if (n.X < 0 || n.Y < 0 || n.X >= w || n.Y >= h || !floor[n.X, n.Y] || dist[n.X, n.Y] >= 0) continue;
                dist[n.X, n.Y] = dist[c.X, c.Y] + 1;
                q.Enqueue(n);
            }
        }
        return dist;
    }

    static int FloorNeighbours(bool[,] f, int x, int y)
    {
        int n = 0;
        foreach (var d in Four)
        {
            int nx = x + d.X, ny = y + d.Y;
            if (nx >= 0 && ny >= 0 && nx < f.GetLength(0) && ny < f.GetLength(1) && f[nx, ny]) n++;
        }
        return n;
    }

    /// <summary>Natural caves: cellular automata, the biggest connected cavern is kept. Spiders, bats and slimes; falling rocks.</summary>
    static void CarveCave(Structure d, Random rng)
    {
        int w = d.Size.X, h = d.Size.Y;
        bool[,] floor = null;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            floor = new bool[w, h];
            for (int y = 3; y < h - 3; y++)
                for (int x = 3; x < w - 3; x++)
                    floor[x, y] = rng.NextDouble() > 0.46;
            for (int it = 0; it < 5; it++)
            {
                var next = new bool[w, h];
                for (int y = 3; y < h - 3; y++)
                    for (int x = 3; x < w - 3; x++)
                    {
                        int walls = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if ((dx != 0 || dy != 0) && !floor[x + dx, y + dy]) walls++;
                        next[x, y] = walls < 5;
                    }
                floor = next;
            }
            // Keep the largest cavern.
            var label = new int[w, h];
            int best = 0, bestSize = 0, id = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!floor[x, y] || label[x, y] != 0) continue;
                    id++;
                    int size = 0;
                    var q = new Queue<Vector2I>();
                    q.Enqueue(new Vector2I(x, y));
                    label[x, y] = id;
                    while (q.Count > 0)
                    {
                        var c = q.Dequeue();
                        size++;
                        foreach (var dd in Four)
                        {
                            var n = c + dd;
                            if (floor[n.X, n.Y] && label[n.X, n.Y] == 0) { label[n.X, n.Y] = id; q.Enqueue(n); }
                        }
                    }
                    if (size > bestSize) { bestSize = size; best = id; }
                }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) floor[x, y] = label[x, y] == best;
            if (bestSize > 1300) break;
        }

        // The way in is at the south; the boss waits in the deepest chamber.
        var entry = Vector2I.Zero;
        float bestScore = float.MinValue;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (floor[x, y] && floor[x, y - 1] && floor[x, y - 2])
                {
                    float sc = y - Math.Abs(x - w / 2) * 0.5f;
                    if (sc > bestScore) { bestScore = sc; entry = new Vector2I(x, y); }
                }
        var dist = Distances(floor, entry);
        var boss = entry;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (dist[x, y] > dist[boss.X, boss.Y]) boss = new Vector2I(x, y);
        for (int y = -6; y <= 6; y++)
            for (int x = -7; x <= 7; x++)
            {
                var p = boss + new Vector2I(x, y);
                if (p.X > 3 && p.Y > 3 && p.X < w - 4 && p.Y < h - 4 && x * x / 49f + y * y / 36f < 1) floor[p.X, p.Y] = true;
            }
        dist = Distances(floor, entry);
        int max = dist[boss.X, boss.Y];

        var L = new Tile?[w, h];
        d.Layout = L;
        var sandSpots = Enumerable.Range(0, 7).Select(_ => new Vector2(rng.Next(w), rng.Next(h))).ToList();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                L[x, y] = !floor[x, y] ? Tile.Rock : sandSpots.Any(c => c.DistanceTo(new Vector2(x, y)) < 3.5f) ? Tile.Sand : Tile.Dirt;
        L[entry.X, entry.Y] = Tile.Stairs;
        d.ExitPos = d.Origin + entry;
        d.Arrival = d.Origin + entry + new Vector2I(0, -2);
        d.BossPos = d.Origin + boss;
        d.Rooms.Add(new Rect2I(d.Origin + boss - new Vector2I(6, 5), new Vector2I(13, 11)));

        var cells = new List<Vector2I>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (floor[x, y]) cells.Add(new Vector2I(x, y));
        Shuffle(cells, rng);
        var chest = cells.Where(c => dist[c.X, c.Y] > max * 0.4f && dist[c.X, c.Y] < max * 0.8f)
            .OrderBy(c => FloorNeighbours(floor, c.X, c.Y)).FirstOrDefault();
        if (chest == Vector2I.Zero) chest = boss + new Vector2I(0, 3);
        d.ChestPos = d.Origin + chest;

        var picked = new List<Vector2I> { chest };
        foreach (var c in cells)
        {
            if (dist[c.X, c.Y] < 12 || ((Vector2)(c - boss)).Length() < 9) continue;
            if (picked.Any(p => ((Vector2)(p - c)).Length() < 9)) continue;
            picked.Add(c);
            d.SpawnPoints.Add(d.Origin + c);
            if (d.SpawnPoints.Count >= 12) break;
        }
        int rocks = 0, spikes = 0, lights = 0;
        foreach (var c in cells)
        {
            int dd = dist[c.X, c.Y];
            if (dd < 8 || ((Vector2)(c - boss)).Length() < 8) continue;
            int n = FloorNeighbours(floor, c.X, c.Y);
            if (rocks < 7 && n == 2 && !d.Traps.Any(t => ((Vector2)(t.tile - d.Origin - c)).Length() < 8)) { d.Traps.Add((d.Origin + c, TrapKind.Rockfall, Vector2I.Zero)); rocks++; }
            else if (spikes < 4 && n == 4 && !d.Traps.Any(t => ((Vector2)(t.tile - d.Origin - c)).Length() < 8)) { d.Traps.Add((d.Origin + c, TrapKind.Spikes, Vector2I.Zero)); spikes++; }
            else if (lights < 16 && n == 3 && !d.Lights.Any(l => ((Vector2)(l - d.Origin - c)).Length() < 7)) { d.Lights.Add(d.Origin + c); lights++; }
        }
    }

    /// <summary>Built dungeons: rooms on a grid joined by straight halls. Catacombs have graves and bones; ruins have pools and pillars.</summary>
    static void CarveHalls(Structure d, Random rng, bool ruins)
    {
        int w = d.Size.X, h = d.Size.Y;
        const int cols = 5, rows = 4;
        int cw = (w - 4) / cols, ch = (h - 4) / rows;
        var floor = new bool[w, h];
        var inRoom = new bool[w, h];
        var rooms = new Rect2I[cols, rows];
        var entrySlot = new Vector2I(cols / 2, rows - 1);

        // Which rooms connect: a random spanning tree over the grid plus a few loops.
        var links = new HashSet<(Vector2I, Vector2I)>();
        var seen = new HashSet<Vector2I> { entrySlot };
        var stack = new Stack<Vector2I>();
        stack.Push(entrySlot);
        while (stack.Count > 0)
        {
            var c = stack.Peek();
            var options = Four.Select(dd => c + dd).Where(n => n.X >= 0 && n.Y >= 0 && n.X < cols && n.Y < rows && !seen.Contains(n)).ToList();
            if (options.Count == 0) { stack.Pop(); continue; }
            var next = options[rng.Next(options.Count)];
            links.Add((c, next));
            seen.Add(next);
            stack.Push(next);
        }
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var a = new Vector2I(x, y);
                foreach (var b in new[] { a + Vector2I.Right, a + Vector2I.Down })
                    if (b.X < cols && b.Y < rows && !links.Contains((a, b)) && !links.Contains((b, a)) && rng.NextDouble() < 0.22) links.Add((a, b));
            }

        // Tree distance from the entrance picks the boss room (deepest) and the treasure room (a far dead end).
        var depth = new Dictionary<Vector2I, int> { [entrySlot] = 0 };
        var bq = new Queue<Vector2I>();
        bq.Enqueue(entrySlot);
        while (bq.Count > 0)
        {
            var c = bq.Dequeue();
            foreach (var (a, b) in links)
            {
                var n = a == c ? b : b == c ? a : new Vector2I(-1, -1);
                if (n.X < 0 || depth.ContainsKey(n)) continue;
                depth[n] = depth[c] + 1;
                bq.Enqueue(n);
            }
        }
        var bossSlot = depth.OrderByDescending(kv => kv.Value).ThenBy(_ => rng.Next()).First().Key;
        int Degree(Vector2I s) => links.Count(l => l.Item1 == s || l.Item2 == s);
        var chestSlot = depth.Keys.Where(s => s != bossSlot && s != entrySlot).OrderByDescending(s => (Degree(s) == 1 ? 10 : 0) + depth[s]).First();

        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var slot = new Vector2I(x, y);
                bool big = slot == bossSlot;
                int rw = big ? cw - 2 : 7 + rng.Next(Math.Max(1, cw - 9));
                int rh = big ? ch - 2 : 6 + rng.Next(Math.Max(1, ch - 8));
                var pos = new Vector2I(2 + x * cw + 1 + rng.Next(Math.Max(1, cw - rw - 1)), 2 + y * ch + 1 + rng.Next(Math.Max(1, ch - rh - 1)));
                var r = new Rect2I(pos, new Vector2I(rw, rh));
                rooms[x, y] = r;
                for (int yy = r.Position.Y; yy < r.End.Y; yy++)
                    for (int xx = r.Position.X; xx < r.End.X; xx++) { floor[xx, yy] = true; inRoom[xx, yy] = true; }
            }
        var hall = new List<Vector2I>();
        foreach (var (a, b) in links)
        {
            var p = rooms[a.X, a.Y].GetCenter();
            var q = rooms[b.X, b.Y].GetCenter();
            bool hFirst = rng.Next(2) == 0;
            var corner = hFirst ? new Vector2I(q.X, p.Y) : new Vector2I(p.X, q.Y);
            foreach (var (from, to) in new[] { (p, corner), (corner, q) })
            {
                var c = from;
                var step = new Vector2I(Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
                while (true)
                {
                    for (int dy = 0; dy <= 1; dy++)
                        for (int dx = 0; dx <= 1; dx++)
                        {
                            var t = c + new Vector2I(dx, dy);
                            if (!floor[t.X, t.Y]) hall.Add(t);
                            floor[t.X, t.Y] = true;
                        }
                    if (c == to) break;
                    c += step;
                }
            }
        }

        var L = new Tile?[w, h];
        d.Layout = L;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!floor[x, y]) { L[x, y] = Tile.DWall; continue; }
                double r = rng.NextDouble();
                L[x, y] = ruins ? (r < 0.07 ? Tile.Dirt : Tile.Cobble) : (r < 0.05 ? Tile.DFloor2 : Tile.DFloor);
            }

        var entryRoom = rooms[entrySlot.X, entrySlot.Y];
        var stairs = new Vector2I(entryRoom.GetCenter().X, entryRoom.End.Y - 1);
        L[stairs.X, stairs.Y] = Tile.Stairs;
        L[stairs.X + 1, stairs.Y] = Tile.Stairs;
        d.ExitPos = d.Origin + stairs;
        d.Arrival = d.Origin + stairs + new Vector2I(0, -2);

        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var slot = new Vector2I(x, y);
                var r = rooms[x, y];
                d.Rooms.Add(new Rect2I(d.Origin + r.Position, r.Size));
                if (slot == entrySlot) continue;
                if (slot != bossSlot && slot != chestSlot)
                {
                    d.SpawnPoints.Add(d.Origin + r.GetCenter());
                    if (r.Size.X * r.Size.Y > 100) d.SpawnPoints.Add(d.Origin + r.Position + new Vector2I(2, 2));
                }
                if (ruins && r.Size.X >= 10 && r.Size.Y >= 8 && slot != bossSlot && slot != chestSlot)
                {
                    // A sunken pool in the middle, pillars at the corners.
                    for (int yy = r.Position.Y + 3; yy < r.End.Y - 3; yy++)
                        for (int xx = r.Position.X + 3; xx < r.End.X - 3; xx++)
                            L[xx, yy] = Tile.Water;
                }
                if (ruins && r.Size.X >= 9 && r.Size.Y >= 7)
                    foreach (var c in new[] { r.Position + new Vector2I(1, 1), new Vector2I(r.End.X - 2, r.Position.Y + 1), new Vector2I(r.Position.X + 1, r.End.Y - 2), r.End - new Vector2I(2, 2) })
                        if (!hall.Contains(c)) L[c.X, c.Y] = Tile.DWall;
                // Graves line the north wall of catacomb rooms; candles light every room.
                int lit = 0;
                for (int xx = r.Position.X + 1; xx < r.End.X - 1; xx++)
                {
                    int top = r.Position.Y;
                    if (L[xx, top - 1] != Tile.DWall || hall.Contains(new Vector2I(xx, top)) || hall.Contains(new Vector2I(xx, top + 1))) continue;
                    if (!ruins && slot != bossSlot && xx % 2 == 0 && rng.NextDouble() < 0.6)
                    {
                        L[xx, top] = Tile.Grave;
                    }
                    else if (lit < 2 && rng.NextDouble() < 0.3) { d.Lights.Add(d.Origin + new Vector2I(xx, top)); lit++; }
                }
            }
        d.BossPos = d.Origin + rooms[bossSlot.X, bossSlot.Y].GetCenter();
        d.ChestPos = d.Origin + rooms[chestSlot.X, chestSlot.Y].GetCenter();
        var bossRoom = rooms[bossSlot.X, bossSlot.Y];
        d.Lights.Add(d.Origin + new Vector2I(bossRoom.Position.X + 2, bossRoom.Position.Y));
        d.Lights.Add(d.Origin + new Vector2I(bossRoom.End.X - 3, bossRoom.Position.Y));

        // Traps live in the halls: dart slits that shoot across them and spikes that block them.
        Shuffle(hall, rng);
        foreach (var c in hall)
        {
            if (d.Traps.Count >= 12) break;
            if (d.Traps.Any(t => ((Vector2)(t.tile - d.Origin - c)).Length() < 7)) continue;
            if (((Vector2)(c - stairs)).Length() < 8) continue;
            bool wallUp = !floor[c.X, c.Y - 1], wallDown = !floor[c.X, c.Y + 2], wallLeft = !floor[c.X - 1, c.Y], wallRight = !floor[c.X + 2, c.Y];
            bool horizontal = wallUp && wallDown && floor[c.X, c.Y + 1] && floor[c.X - 1, c.Y] && floor[c.X + 1, c.Y];
            bool vertical = wallLeft && wallRight && floor[c.X + 1, c.Y] && floor[c.X, c.Y - 1] && floor[c.X, c.Y + 1];
            if (!horizontal && !vertical) continue;
            if (rng.Next(2) == 0)
                d.Traps.Add((d.Origin + c, TrapKind.Darts, horizontal ? Vector2I.Down : Vector2I.Right));
            else
            {
                d.Traps.Add((d.Origin + c, TrapKind.Spikes, Vector2I.Zero));
                d.Traps.Add((d.Origin + c + (horizontal ? Vector2I.Down : Vector2I.Right), TrapKind.Spikes, Vector2I.Zero));
            }
        }
    }

    static void Shuffle<T>(List<T> list, Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// <summary>Sunspire: a walled court far from spawn where the Dawnblade waits. Killing him wins the run.</summary>
    static void BuildCitadel(Structure s, Random rng)
    {
        int w = s.Size.X, h = s.Size.Y;
        var L = new Tile?[w, h];
        s.Layout = L;
        s.Name = "Sunspire Citadel";
        float cx = w / 2f, cy = h / 2f - 1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - cx) / (w / 2f - 3), dy = (y + 0.5f - cy) / (h / 2f - 4);
                float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), 3) + Mathf.Pow(Mathf.Abs(dy), 3), 1 / 3f);
                if (r < 1) L[x, y] = r > 0.9f ? Tile.Rock : Tile.Cobble;
            }
        int gate = w / 2 - 2;
        for (int y = h / 2; y < h; y++)
            for (int x = gate; x < gate + 4; x++)
                if (L[x, y] == Tile.Rock || y > h - 5) L[x, y] = Tile.Cobble;
        // A ring of pillars around the duelling ground.
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.Tau / 10 + 0.3f;
            var p = new Vector2I((int)(cx + Mathf.Cos(a) * 13), (int)(cy + Mathf.Sin(a) * 9));
            if (Mathf.Abs(p.X - w / 2) < 4 && p.Y > cy) continue; // keep the way in open
            L[p.X, p.Y] = Tile.Rock;
            s.Props.Add((s.Origin + p + Vector2I.Down, Obj.Lamp));
        }
        s.BossPos = s.Origin + new Vector2I(w / 2, (int)cy - 2);
        s.Entrance = s.Origin + new Vector2I(gate + 1, h - 1);
        s.Door = s.Entrance;
    }

    public static string Compass(Vector2I d)
    {
        if (d == Vector2I.Zero) return "nearby";
        float ang = Mathf.RadToDeg(Mathf.Atan2(d.Y, d.X));
        string[] names = { "east", "south-east", "south", "south-west", "west", "north-west", "north", "north-east" };
        return names[(int)Mathf.PosMod(Mathf.Round(ang / 45f), 8)];
    }
}
