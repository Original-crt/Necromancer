using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// The six themed dungeons, each with its own shape, hazards and dressing.
/// </summary>
public partial class WorldGen
{

    /// <summary>The overworld way in for the new styles. False for the classic ones (built by BuildEntrance).</summary>
    static bool BuildThemedEntrance(Structure s, Tile?[,] L, Random rng)
    {
        int w = s.Size.X, h = s.Size.Y, cx = w / 2 - 1;
        void Set(int x, int y, Tile t) { if (x >= 0 && y >= 0 && x < w && y < h) L[x, y] = t; }
        switch (s.Style)
        {
            case DungeonStyle.IceCave:
            case DungeonStyle.Forge:
            case DungeonStyle.Fungal:
            {
                // A hill with a dark mouth; the ground in front tells you what waits below.
                int mouth = Hill(L, w, h, rng, cx);
                for (int y = mouth + 1; y < h; y++) { Set(cx, y, Tile.Dirt); Set(cx + 1, y, Tile.Dirt); }
                for (int y = mouth + 2; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (L[x, y] != null) continue;
                        float dx = (x + 0.5f - w / 2f) / 8f, dy = (y - mouth - 3.5f) / 3.2f;
                        if (dx * dx + dy * dy > 1) continue;
                        if (s.Style == DungeonStyle.IceCave) L[x, y] = Tile.Ice;
                        else if (s.Style == DungeonStyle.Forge) L[x, y] = rng.NextDouble() < 0.5 ? Tile.Dirt : Tile.Sand;
                    }
                if (s.Style == DungeonStyle.Fungal)
                    foreach (var p in new[] { new Vector2I(cx - 4, mouth + 2), new Vector2I(cx + 5, mouth + 3), new Vector2I(cx - 6, mouth + 5), new Vector2I(cx + 7, mouth + 6) })
                        s.Props.Add((s.Origin + p, Obj.GiantMushroom));
                if (s.Style == DungeonStyle.Forge)
                    foreach (var p in new[] { new Vector2I(cx - 3, mouth + 2), new Vector2I(cx + 4, mouth + 2) })
                        s.Props.Add((s.Origin + p, Obj.LavaVent));
                if (s.Style == DungeonStyle.IceCave)
                    foreach (var p in new[] { new Vector2I(cx - 3, mouth + 1), new Vector2I(cx + 4, mouth + 1) })
                        s.Props.Add((s.Origin + p, Obj.IceCrystal));
                s.Door = s.Origin + new Vector2I(cx, mouth);
                return true;
            }
            case DungeonStyle.Pyramid:
            {
                // A stepped pyramid in a field of sand, its door at the foot of the south face.
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (Math.Abs(x + 0.5f - w / 2f) < 8.5f && y < h - 1) L[x, y] = Tile.Sand;
                for (int y = 1; y <= 10; y++)
                {
                    int half = y - 1;
                    for (int x = cx - half; x <= cx + 1 + half; x++) Set(x, y, Tile.Rock);
                }
                Set(cx, 10, Tile.Stairs); Set(cx + 1, 10, Tile.Stairs);
                for (int y = 11; y < h; y++) { Set(cx, y, Tile.Cobble); Set(cx + 1, y, Tile.Cobble); }
                foreach (var p in new[] { new Vector2I(cx - 3, 12), new Vector2I(cx + 4, 12) }) s.Props.Add((s.Origin + p, Obj.Urn));
                s.Door = s.Origin + new Vector2I(cx, 10);
                return true;
            }
            case DungeonStyle.Clockwork:
            {
                // A brass hatch in a paved court ringed by machinery.
                for (int y = 2; y < h - 1; y++)
                    for (int x = 2; x < w - 2; x++)
                        L[x, y] = Tile.Cobble;
                for (int x = cx - 2; x <= cx + 3; x++) Set(x, 4, Tile.DWall);
                Set(cx, 6, Tile.Stairs); Set(cx + 1, 6, Tile.Stairs);
                foreach (var p in new[] { new Vector2I(3, 3), new Vector2I(w - 4, 3), new Vector2I(3, h - 3), new Vector2I(w - 4, h - 3), new Vector2I(cx - 3, 7), new Vector2I(cx + 4, 7) })
                    s.Props.Add((s.Origin + p, Obj.Cogwheel));
                s.Door = s.Origin + new Vector2I(cx, 6);
                return true;
            }
            case DungeonStyle.Abbey:
            {
                // A ruined chapel with a bell tower, a graveyard in front.
                for (int y = 1; y <= 8; y++)
                    for (int x = cx - 4; x <= cx + 5; x++)
                        Set(x, y, Tile.Rock);
                for (int y = 0; y <= 2; y++) for (int x = cx; x <= cx + 1; x++) Set(x, y, Tile.Rock);
                Set(cx, 8, Tile.Stairs); Set(cx + 1, 8, Tile.Stairs);
                for (int y = 9; y < h; y++) { Set(cx, y, Tile.Cobble); Set(cx + 1, y, Tile.Cobble); }
                foreach (var g in new[] { new Vector2I(cx - 5, 11), new Vector2I(cx - 3, 13), new Vector2I(cx + 4, 11), new Vector2I(cx + 6, 13), new Vector2I(cx - 6, 14) })
                    Set(g.X, g.Y, Tile.Grave);
                s.Props.Add((s.Origin + new Vector2I(cx - 2, 9), Obj.Candelabra));
                s.Props.Add((s.Origin + new Vector2I(cx + 3, 9), Obj.Candelabra));
                s.Door = s.Origin + new Vector2I(cx, 8);
                return true;
            }
        }
        return false;
    }

    /// <summary>A rocky hill with a two-wide mouth on its south side; returns the mouth's row.</summary>
    static int Hill(Tile?[,] L, int w, int h, Random rng, int cx)
    {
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
        for (int y = mouth - 1; y <= mouth; y++) { L[cx, y] = Tile.Stairs; L[cx + 1, y] = Tile.Stairs; }
        return mouth;
    }

    /// <summary>Cellular-automata cavern: the largest connected open area.</summary>
    static bool[,] CaveFloor(int w, int h, Random rng, double open, int minSize)
    {
        bool[,] floor = null;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            floor = new bool[w, h];
            for (int y = 3; y < h - 3; y++)
                for (int x = 3; x < w - 3; x++)
                    floor[x, y] = rng.NextDouble() < open;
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
            int size = KeepLargest(floor);
            if (size > minSize) break;
        }
        return floor;
    }

    static int KeepLargest(bool[,] floor)
    {
        int w = floor.GetLength(0), h = floor.GetLength(1);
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
                        if (n.X < 0 || n.Y < 0 || n.X >= w || n.Y >= h) continue;
                        if (floor[n.X, n.Y] && label[n.X, n.Y] == 0) { label[n.X, n.Y] = id; q.Enqueue(n); }
                    }
                }
                if (size > bestSize) { bestSize = size; best = id; }
            }
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) floor[x, y] = label[x, y] == best;
        return bestSize;
    }

    /// <summary>The southernmost open spot with room above it (for the stairs).</summary>
    static Vector2I SouthEntry(bool[,] floor)
    {
        int w = floor.GetLength(0), h = floor.GetLength(1);
        var entry = Vector2I.Zero;
        float bestScore = float.MinValue;
        for (int y = 2; y < h; y++)
            for (int x = 0; x < w; x++)
                if (floor[x, y] && floor[x, y - 1] && floor[x, y - 2])
                {
                    float sc = y - Math.Abs(x - w / 2) * 0.5f;
                    if (sc > bestScore) { bestScore = sc; entry = new Vector2I(x, y); }
                }
        return entry;
    }

    static void Disc(bool[,] floor, Vector2I c, float rx, float ry, bool value = true)
    {
        int w = floor.GetLength(0), h = floor.GetLength(1);
        for (int y = (int)-ry - 1; y <= ry + 1; y++)
            for (int x = (int)-rx - 1; x <= rx + 1; x++)
            {
                var p = c + new Vector2I(x, y);
                if (p.X > 2 && p.Y > 2 && p.X < w - 3 && p.Y < h - 3 && x * x / (rx * rx) + y * y / (ry * ry) < 1) floor[p.X, p.Y] = value;
            }
    }

    /// <summary>
    /// Shared finishing for open (cave-like) layouts: the boss's chamber at the far end, the stairs, a chest at a
    /// dead end, spawn points spread out, and lights. walkable says which tiles monsters and the player can stand on.
    /// Returns the walking distance from the stairs to every tile.
    /// </summary>
    static int[,] FinishOpen(Structure d, Tile?[,] L, bool[,] floor, Vector2I entry, Random rng, int spawns = 12, int lights = 16)
    {
        int w = d.Size.X, h = d.Size.Y;
        var walk = new bool[w, h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) walk[x, y] = floor[x, y] && !Tiles.IsSolid(L[x, y] ?? Tile.Rock);
        var dist = Distances(walk, entry);
        var boss = entry;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (dist[x, y] > dist[boss.X, boss.Y]) boss = new Vector2I(x, y);
        int max = Math.Max(1, dist[boss.X, boss.Y]);
        L[entry.X, entry.Y] = Tile.Stairs;
        d.ExitPos = d.Origin + entry;
        d.Arrival = d.Origin + entry + new Vector2I(0, -2);
        d.BossPos = d.Origin + boss;
        d.Rooms.Add(new Rect2I(d.Origin + boss - new Vector2I(6, 5), new Vector2I(13, 11)));
        var cells = new List<Vector2I>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (walk[x, y] && dist[x, y] > 0) cells.Add(new Vector2I(x, y));
        Shuffle(cells, rng);
        var chest = cells.Where(c => dist[c.X, c.Y] > max * 0.4f && dist[c.X, c.Y] < max * 0.8f)
            .OrderBy(c => FloorNeighbours(walk, c.X, c.Y)).FirstOrDefault();
        if (chest == Vector2I.Zero) chest = boss + new Vector2I(0, 3);
        d.ChestPos = d.Origin + chest;
        var picked = new List<Vector2I> { chest };
        foreach (var c in cells)
        {
            if (dist[c.X, c.Y] < 12 || ((Vector2)(c - boss)).Length() < 9) continue;
            if (picked.Any(p => ((Vector2)(p - c)).Length() < 9)) continue;
            picked.Add(c);
            d.SpawnPoints.Add(d.Origin + c);
            if (d.SpawnPoints.Count >= spawns) break;
        }
        int lit = 0;
        foreach (var c in cells)
        {
            if (lit >= lights) break;
            if (FloorNeighbours(walk, c.X, c.Y) != 3 || d.Lights.Any(l => ((Vector2)(l - d.Origin - c)).Length() < 7)) continue;
            d.Lights.Add(d.Origin + c);
            lit++;
        }
        return dist;
    }

    /// <summary>Traps of one kind on open floor tiles, spread apart and kept off the stairs and the boss.</summary>
    static void ScatterTraps(Structure d, int[,] dist, TrapKind kind, int count, Random rng, Func<Vector2I, bool> ok = null, int spacing = 7)
    {
        int w = d.Size.X, h = d.Size.Y;
        var cells = new List<Vector2I>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (dist[x, y] >= 8) cells.Add(new Vector2I(x, y));
        Shuffle(cells, rng);
        int n = 0;
        foreach (var c in cells)
        {
            if (n >= count) break;
            var t = d.Origin + c;
            if (((Vector2)(t - d.BossPos)).Length() < 7 || ((Vector2)(t - d.ChestPos)).Length() < 3) continue;
            if (ok != null && !ok(c)) continue;
            if (d.Traps.Any(tr => ((Vector2)(tr.tile - t)).Length() < spacing)) continue;
            d.Traps.Add((t, kind, Vector2I.Zero));
            n++;
        }
    }

    static void CarveIceCave(Structure d, Random rng)
    {
        int w = d.Size.X, h = d.Size.Y;
        var floor = CaveFloor(w, h, rng, 0.55, 1400);
        var entry = SouthEntry(floor);
        var far = FarthestFrom(floor, entry);
        Disc(floor, far, 7.5f, 6.5f);
        KeepLargest(floor);
        var L = new Tile?[w, h];
        d.Layout = L;
        // Frozen lakes: smooth blobs of ice where you skate instead of walk.
        var lakes = Enumerable.Range(0, 6).Select(_ => (c: new Vector2(rng.Next(8, w - 8), rng.Next(8, h - 12)), r: 3.5f + (float)rng.NextDouble() * 4)).ToList();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!floor[x, y]) { L[x, y] = Tile.Rock; continue; }
                var p = new Vector2(x, y);
                bool ice = lakes.Any(l => l.c.DistanceTo(p) < l.r) && p.DistanceTo(new Vector2(entry.X, entry.Y)) > 6;
                L[x, y] = ice ? Tile.Ice : Tile.Dirt;
            }
        var dist = FinishOpen(d, L, floor, entry, rng);
        ScatterTraps(d, dist, TrapKind.Icicle, 12, rng, c => L[c.X, c.Y] == Tile.Dirt, 6);
        foreach (var c in RandomCells(floor, rng, 14, c => FloorNeighbours(floor, c.X, c.Y) == 3))
            if (((Vector2)(d.Origin + c - d.BossPos)).Length() > 6 && d.Origin + c != d.ChestPos) d.Props.Add((d.Origin + c, Obj.IceCrystal));
    }

    static Vector2I FarthestFrom(bool[,] floor, Vector2I from)
    {
        var dist = Distances(floor, from);
        var best = from;
        for (int y = 0; y < floor.GetLength(1); y++)
            for (int x = 0; x < floor.GetLength(0); x++)
                if (dist[x, y] > dist[best.X, best.Y]) best = new Vector2I(x, y);
        return best;
    }

    static IEnumerable<Vector2I> RandomCells(bool[,] floor, Random rng, int count, Func<Vector2I, bool> ok)
    {
        var cells = new List<Vector2I>();
        for (int y = 0; y < floor.GetLength(1); y++) for (int x = 0; x < floor.GetLength(0); x++) if (floor[x, y]) cells.Add(new Vector2I(x, y));
        Shuffle(cells, rng);
        var picked = new List<Vector2I>();
        foreach (var c in cells)
        {
            if (picked.Count >= count) break;
            if (!ok(c) || picked.Any(p => ((Vector2)(p - c)).Length() < 6)) continue;
            picked.Add(c);
        }
        return picked;
    }

    static void CarveForge(Structure d, Random rng)
    {
        int w = d.Size.X, h = d.Size.Y;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            var floor = CaveFloor(w, h, rng, 0.58, 1500);
            var entry = SouthEntry(floor);
            var far = FarthestFrom(floor, entry);
            Disc(floor, far, 7.5f, 6.5f);
            KeepLargest(floor);
            var L = new Tile?[w, h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) L[x, y] = floor[x, y] ? (rng.NextDouble() < 0.08 ? Tile.Sand : Tile.Dirt) : Tile.Rock;
            // Lava rivers wind east to west; stone bridges cross them every so often.
            int rivers = 2 + rng.Next(2);
            var bridges = new List<Vector2I>();
            for (int r = 0; r < rivers; r++)
            {
                float y = h * (0.25f + 0.5f * (r + 0.5f) / rivers) + rng.Next(-4, 5);
                float drift = 0;
                int nextBridge = 6 + rng.Next(8);
                for (int x = 3; x < w - 3; x++)
                {
                    drift += (float)(rng.NextDouble() - 0.5) * 0.9f;
                    drift = Mathf.Clamp(drift, -1.2f, 1.2f);
                    y = Mathf.Clamp(y + drift, 8, h - 10);
                    int yi = (int)y;
                    bool bridge = --nextBridge <= 0;
                    if (bridge && nextBridge <= -2) nextBridge = 9 + rng.Next(8);
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (!floor[x, yi + dy]) continue;
                        if (Math.Abs(((Vector2)(new Vector2I(x, yi + dy) - entry)).Length()) < 6) continue;
                        if (bridge) { L[x, yi + dy] = Tile.Cobble; bridges.Add(new Vector2I(x, yi + dy)); }
                        else if (L[x, yi + dy] != Tile.Cobble) L[x, yi + dy] = Tile.Water;
                    }
                }
            }
            var walk = new bool[w, h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) walk[x, y] = floor[x, y] && L[x, y] != Tile.Water;
            var reach = Distances(walk, entry);
            int open = 0, reached = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (walk[x, y]) { open++; if (reach[x, y] >= 0) reached++; }
            if (reached < open * 0.85f && attempt < 5) continue;   // a river cut off too much: try again
            // Anything the bridges didn't reach becomes floor again, so nothing is stranded.
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (walk[x, y] && reach[x, y] < 0) floor[x, y] = false;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (!floor[x, y]) L[x, y] = Tile.Rock;
            d.Layout = L;
            var dist = FinishOpen(d, L, floor, entry, rng);
            // Flame vents sit beside the lava and on the bridges' approaches; each fires a lane of fire.
            ScatterTraps(d, dist, TrapKind.FlameJet, 9, rng, c => Four.Any(f => InGrid(L, c + f) && L[c.X + f.X, c.Y + f.Y] == Tile.Water), 6);
            for (int i = 0; i < d.Traps.Count; i++)
            {
                var t = d.Traps[i];
                if (t.kind != TrapKind.FlameJet) continue;
                var c = t.tile - d.Origin;
                var dir = Four.Where(f => InGrid(L, c - f) && dist[c.X - f.X, c.Y - f.Y] >= 0).OrderBy(_ => rng.Next()).FirstOrDefault();
                d.Traps[i] = (t.tile, t.kind, -dir == Vector2I.Zero ? Vector2I.Up : -dir);
            }
            foreach (var c in RandomCells(floor, rng, 10, c => FloorNeighbours(walk, c.X, c.Y) == 3 && L[c.X, c.Y] == Tile.Dirt))
                if (((Vector2)(d.Origin + c - d.BossPos)).Length() > 6 && d.Origin + c != d.ChestPos) d.Props.Add((d.Origin + c, Obj.LavaVent));
            return;
        }
    }

    static bool InGrid(Tile?[,] L, Vector2I c) => c.X >= 0 && c.Y >= 0 && c.X < L.GetLength(0) && c.Y < L.GetLength(1);

    static void CarveFungal(Structure d, Random rng)
    {
        int w = d.Size.X, h = d.Size.Y;
        var floor = new bool[w, h];
        // Round chambers, the first at the south (the way in), the biggest in the far north (the boss).
        var chambers = new List<(Vector2I c, float r)> { (new Vector2I(w / 2, h - 9), 4.5f) };
        for (int tries = 0; tries < 400 && chambers.Count < 12; tries++)
        {
            var c = new Vector2I(rng.Next(9, w - 9), rng.Next(9, h - 14));
            float r = 3.5f + (float)rng.NextDouble() * 4.5f;
            if (chambers.Any(o => ((Vector2)(o.c - c)).Length() < o.r + r + 4)) continue;
            chambers.Add((c, r));
        }
        var bossIdx = chambers.Select((ch, i) => (ch, i)).OrderBy(t => t.ch.c.Y).First().i;
        chambers[bossIdx] = (chambers[bossIdx].c, 7.5f);
        foreach (var (c, r) in chambers) Disc(floor, c, r * 1.15f, r);
        // Tunnels: a minimum spanning tree over the chambers plus a couple of loops, each a wobbling worm.
        var inTree = new List<int> { 0 };
        var edges = new List<(int, int)>();
        while (inTree.Count < chambers.Count)
        {
            (int a, int b) best = (-1, -1);
            float bd = float.MaxValue;
            foreach (int a in inTree)
                for (int b = 0; b < chambers.Count; b++)
                {
                    if (inTree.Contains(b)) continue;
                    float dd = ((Vector2)(chambers[a].c - chambers[b].c)).Length();
                    if (dd < bd) { bd = dd; best = (a, b); }
                }
            edges.Add(best);
            inTree.Add(best.b);
        }
        for (int i = 0; i < 2; i++) edges.Add((rng.Next(chambers.Count), rng.Next(chambers.Count)));
        foreach (var (a, b) in edges)
        {
            var p = (Vector2)chambers[a].c;
            var q = (Vector2)chambers[b].c;
            float wob = (float)rng.NextDouble() * 10;
            int steps = (int)(p.DistanceTo(q) * 1.5f) + 1;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                var at = p.Lerp(q, t) + (q - p).Normalized().Orthogonal() * Mathf.Sin(t * Mathf.Pi * 2 + wob) * 3f;
                Disc(floor, new Vector2I((int)at.X, (int)at.Y), 1.6f, 1.6f);
            }
        }
        KeepLargest(floor);
        var L = new Tile?[w, h];
        d.Layout = L;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) L[x, y] = floor[x, y] ? Tile.Dirt : Tile.Rock;
        // Toxic bog pools in the middle of some of the bigger chambers.
        for (int i = 1; i < chambers.Count; i++)
        {
            if (i == bossIdx || chambers[i].r < 5.5f || rng.NextDouble() < 0.4) continue;
            var c = chambers[i].c;
            for (int y = -2; y <= 2; y++)
                for (int x = -3; x <= 3; x++)
                    if (x * x / 9f + y * y / 4f < 1) L[c.X + x, c.Y + y] = Tile.Water;
        }
        var entry = SouthEntry(floor);
        var dist = FinishOpen(d, L, floor, entry, rng);
        d.BossPos = d.Origin + chambers[bossIdx].c;
        d.Rooms[0] = new Rect2I(d.BossPos - new Vector2I(7, 6), new Vector2I(15, 13));
        ScatterTraps(d, dist, TrapKind.SporePuff, 12, rng, c => L[c.X, c.Y] == Tile.Dirt, 6);
        foreach (var c in RandomCells(floor, rng, 18, c => FloorNeighbours(floor, c.X, c.Y) == 3 && L[c.X, c.Y] == Tile.Dirt))
            if (((Vector2)(d.Origin + c - d.BossPos)).Length() > 7 && d.Origin + c != d.ChestPos)
                d.Props.Add((d.Origin + c, rng.Next(3) == 0 ? Obj.GiantMushroom : Obj.Mushrooms));
    }

    static void Room(bool[,] f, Rect2I r)
    {
        for (int y = r.Position.Y; y < r.End.Y; y++)
            for (int x = r.Position.X; x < r.End.X; x++)
                f[x, y] = true;
    }

    /// <summary>A straight two-wide hall from a to b (horizontal first, then vertical).</summary>
    static void Hall(bool[,] f, Vector2I a, Vector2I b, List<Vector2I> hall, int width = 2)
    {
        var corner = new Vector2I(b.X, a.Y);
        foreach (var (from, to) in new[] { (a, corner), (corner, b) })
        {
            var c = from;
            var step = new Vector2I(Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
            while (true)
            {
                for (int dy = 0; dy < width; dy++)
                    for (int dx = 0; dx < width; dx++)
                    {
                        var t = c + new Vector2I(dx, dy);
                        if (!f[t.X, t.Y]) hall?.Add(t);
                        f[t.X, t.Y] = true;
                    }
                if (c == to) break;
                c += step;
            }
        }
    }

    /// <summary>Lays tiles for a built dungeon and returns walking distances from the stairs.</summary>
    static int[,] LayBuilt(Structure d, bool[,] floor, Vector2I stairs, Func<int, int, Tile> floorTile, Tile wall = Tile.DWall)
    {
        int w = d.Size.X, h = d.Size.Y;
        var L = new Tile?[w, h];
        d.Layout = L;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) L[x, y] = floor[x, y] ? floorTile(x, y) : wall;
        L[stairs.X, stairs.Y] = Tile.Stairs;
        L[stairs.X + 1, stairs.Y] = Tile.Stairs;
        d.ExitPos = d.Origin + stairs;
        d.Arrival = d.Origin + stairs + new Vector2I(0, -2);
        return Distances(floor, stairs);
    }

    static void Candles(Structure d, Tile?[,] L, Rect2I r, Random rng, int max = 2)
    {
        int lit = 0;
        for (int x = r.Position.X + 1; x < r.End.X - 1 && lit < max; x++)
            if (L[x, r.Position.Y - 1] == Tile.DWall && L[x, r.Position.Y] != Tile.DWall && rng.NextDouble() < 0.35) { d.Lights.Add(d.Origin + new Vector2I(x, r.Position.Y)); lit++; }
    }

    static void CarvePyramid(Structure d, Random rng)
    {
        int w = d.Size.X, h = d.Size.Y, cx = w / 2;
        var floor = new bool[w, h];
        var hall = new List<Vector2I>();
        // The grand gallery runs up the middle to the burial chamber.
        var entryRoom = new Rect2I(cx - 5, h - 12, 11, 8);
        var burial = new Rect2I(cx - 9, 4, 19, 14);
        Room(floor, entryRoom);
        Room(floor, burial);
        for (int y = burial.End.Y; y < entryRoom.Position.Y; y++) for (int x = cx - 2; x <= cx + 2; x++) floor[x, y] = true;
        // Mirrored side chambers on three tiers, joined to the gallery by halls, plus an outer ring corridor.
        var rooms = new List<Rect2I>();
        for (int tier = 0; tier < 3; tier++)
        {
            int ry = 22 + tier * 14;
            int rw = 9 + rng.Next(4), rh = 7 + rng.Next(3);
            int off = 9 + rng.Next(5);
            foreach (int side in new[] { -1, 1 })
            {
                int rx = side < 0 ? cx - off - rw : cx + off + 1;
                var r = new Rect2I(rx, ry, rw, rh);
                Room(floor, r);
                rooms.Add(r);
                Hall(floor, new Vector2I(side < 0 ? r.End.X - 1 : cx + 2, ry + rh / 2), new Vector2I(side < 0 ? cx - 2 : r.Position.X, ry + rh / 2), hall);
            }
        }
        int ringL = 4, ringR = w - 6, ringT = 20, ringB = h - 8;
        Hall(floor, new Vector2I(ringL, ringT), new Vector2I(ringR, ringT), hall);
        Hall(floor, new Vector2I(ringL, ringB), new Vector2I(ringR, ringB), hall);
        Hall(floor, new Vector2I(ringL, ringT), new Vector2I(ringL, ringB), hall);
        Hall(floor, new Vector2I(ringR, ringT), new Vector2I(ringR, ringB), hall);
        foreach (var r in rooms)
            Hall(floor, r.GetCenter(), new Vector2I(r.GetCenter().X < cx ? ringL : ringR, r.GetCenter().Y), hall);
        Hall(floor, new Vector2I(entryRoom.Position.X, entryRoom.GetCenter().Y), new Vector2I(ringL, entryRoom.GetCenter().Y), hall);
        Hall(floor, new Vector2I(entryRoom.End.X - 1, entryRoom.GetCenter().Y), new Vector2I(ringR, entryRoom.GetCenter().Y), hall);
        var stairs = new Vector2I(cx - 1, entryRoom.End.Y - 1);
        var dist = LayBuilt(d, floor, stairs, (x, y) => rng.NextDouble() < 0.06 ? Tile.Sand : Tile.DFloor);
        var L = d.Layout;
        // Sand drifts in the corners of the chambers; sarcophagi and urns line the walls.
        foreach (var r in rooms.Append(burial))
        {
            d.Rooms.Add(new Rect2I(d.Origin + r.Position, r.Size));
            for (int y = r.Position.Y; y < r.End.Y; y++)
                for (int x = r.Position.X; x < r.End.X; x++)
                    if ((x - r.Position.X < 2 && y - r.Position.Y < 2) || (r.End.X - x <= 2 && r.End.Y - y <= 2)) L[x, y] = Tile.Sand;
            Candles(d, L, r, rng);
            if (r != burial)
            {
                d.SpawnPoints.Add(d.Origin + r.GetCenter());
                d.Props.Add((d.Origin + new Vector2I(r.Position.X + 1, r.End.Y - 1), Obj.Sarcophagus));
                d.Props.Add((d.Origin + new Vector2I(r.End.X - 2, r.Position.Y), Obj.Urn));
            }
        }
        for (int y = burial.Position.Y + 2; y < burial.End.Y - 2; y += 3)
        {
            d.Props.Add((d.Origin + new Vector2I(burial.Position.X + 1, y), Obj.Urn));
            d.Props.Add((d.Origin + new Vector2I(burial.End.X - 2, y), Obj.Urn));
        }
        for (int y = burial.End.Y + 2; y < entryRoom.Position.Y - 3; y += 6) d.SpawnPoints.Add(d.Origin + new Vector2I(cx, y));
        d.SpawnPoints.Add(d.Origin + new Vector2I(ringL + 1, (ringT + ringB) / 2));
        d.SpawnPoints.Add(d.Origin + new Vector2I(ringR, (ringT + ringB) / 2));
        d.BossPos = d.Origin + burial.GetCenter();
        d.ChestPos = d.Origin + rooms[rng.Next(2)].GetCenter();   // a top-tier side chamber, by the burial chamber
        d.Rooms.Insert(0, new Rect2I(d.Origin + burial.Position, burial.Size));
        d.Lights.Add(d.Origin + new Vector2I(burial.Position.X + 2, burial.Position.Y));
        d.Lights.Add(d.Origin + new Vector2I(burial.End.X - 3, burial.Position.Y));
        // Quicksand pits in the chambers and the gallery; darts still guard the ring corridor.
        ScatterTraps(d, dist, TrapKind.Quicksand, 8, rng, c => L[c.X, c.Y] == Tile.DFloor && FloorNeighbours(floor, c.X, c.Y) == 4 && !hall.Contains(c), 7);
        Shuffle(hall, rng);
        int darts = 0;
        foreach (var c in hall)
        {
            if (darts >= 6) break;
            if (dist[c.X, c.Y] < 8 || d.Traps.Any(t => ((Vector2)(t.tile - d.Origin - c)).Length() < 7)) continue;
            bool horizontal = !floor[c.X, c.Y - 1] && !floor[c.X, c.Y + 2] && floor[c.X - 1, c.Y] && floor[c.X + 1, c.Y];
            bool vertical = !floor[c.X - 1, c.Y] && !floor[c.X + 2, c.Y] && floor[c.X, c.Y - 1] && floor[c.X, c.Y + 1];
            if (!horizontal && !vertical) continue;
            d.Traps.Add((d.Origin + c, TrapKind.Darts, horizontal ? Vector2I.Down : Vector2I.Right));
            darts++;
        }
    }

    static void CarveClockwork(Structure d, Random rng)
    {
        int w = d.Size.X, h = d.Size.Y;
        const int cols = 7, rows = 5;
        int cw = (w - 4) / cols, ch = (h - 6) / rows;
        var floor = new bool[w, h];
        var rooms = new Rect2I[cols, rows];
        var hallRuns = new List<(Vector2I a, Vector2I b)>();
        var entrySlot = new Vector2I(cols / 2, rows - 1);
        var bossSlot = new Vector2I(rng.Next(2, cols - 2), 0);
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var pos = new Vector2I(3 + x * cw + 1, 3 + y * ch + 1);
                var r = new Rect2I(pos, new Vector2I(cw - 4, ch - 4));
                rooms[x, y] = r;
            }
        // The boss hall spans three slots of the top row.
        var bossRoom = new Rect2I(rooms[bossSlot.X - 1, 0].Position, new Vector2I(rooms[bossSlot.X + 1, 0].End.X - rooms[bossSlot.X - 1, 0].Position.X, ch - 2));
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
                if (!(y == 0 && Math.Abs(x - bossSlot.X) <= 1)) Room(floor, rooms[x, y]);
        Room(floor, bossRoom);
        // A grid of corridors: every room links right and down (most of them), long straight runs for the blades.
        var hall = new List<Vector2I>();
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var c = rooms[x, y].GetCenter();
                if (x + 1 < cols && !(y == 0 && Math.Abs(x - bossSlot.X) <= 1 && Math.Abs(x + 1 - bossSlot.X) <= 1) && rng.NextDouble() < 0.8)
                {
                    var n = rooms[x + 1, y].GetCenter();
                    Hall(floor, new Vector2I(rooms[x, y].End.X, c.Y), new Vector2I(rooms[x + 1, y].Position.X - 1, c.Y), hall);
                    hallRuns.Add((new Vector2I(rooms[x, y].End.X, c.Y), new Vector2I(rooms[x + 1, y].Position.X - 1, c.Y)));
                }
                if (y + 1 < rows && rng.NextDouble() < 0.75)
                {
                    var n = rooms[x, y + 1].GetCenter();
                    int top = y == 0 && Math.Abs(x - bossSlot.X) <= 1 ? bossRoom.End.Y : rooms[x, y].End.Y;
                    Hall(floor, new Vector2I(c.X, top), new Vector2I(c.X, rooms[x, y + 1].Position.Y - 1), hall);
                    hallRuns.Add((new Vector2I(c.X, top), new Vector2I(c.X, rooms[x, y + 1].Position.Y - 1)));
                }
            }
        // Make sure the boss hall connects down the middle.
        Hall(floor, new Vector2I(bossRoom.GetCenter().X, bossRoom.End.Y), rooms[bossSlot.X, 1].GetCenter(), hall);
        var entryRoom = rooms[entrySlot.X, entrySlot.Y];
        var stairs = new Vector2I(entryRoom.GetCenter().X, entryRoom.End.Y - 1);
        KeepLargestFrom(floor, stairs);
        var dist = LayBuilt(d, floor, stairs, (x, y) => Tile.DFloor);
        var L = d.Layout;
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var r = rooms[x, y];
                if (!floor[r.GetCenter().X, r.GetCenter().Y] || (y == 0 && Math.Abs(x - bossSlot.X) <= 1)) continue;
                d.Rooms.Add(new Rect2I(d.Origin + r.Position, r.Size));
                if (new Vector2I(x, y) != entrySlot && rng.NextDouble() < 0.6) d.SpawnPoints.Add(d.Origin + r.GetCenter());
                Candles(d, L, r, rng, 1);
                if (rng.NextDouble() < 0.5) d.Props.Add((d.Origin + r.Position, Obj.Cogwheel));
            }
        d.Rooms.Insert(0, new Rect2I(d.Origin + bossRoom.Position, bossRoom.Size));
        d.BossPos = d.Origin + bossRoom.GetCenter();
        var far = d.Rooms.Skip(1).Select(r => r.GetCenter()).Where(c => dist[c.X - d.Origin.X, c.Y - d.Origin.Y] > 0)
            .OrderByDescending(c => dist[c.X - d.Origin.X, c.Y - d.Origin.Y] - ((Vector2)(c - d.BossPos)).Length()).First();
        d.ChestPos = far;
        d.SpawnPoints.Remove(far);
        d.Lights.Add(d.Origin + new Vector2I(bossRoom.Position.X + 2, bossRoom.Position.Y));
        d.Lights.Add(d.Origin + new Vector2I(bossRoom.End.X - 3, bossRoom.Position.Y));
        // Saw blades patrol the longer corridors, back and forth.
        Shuffle(hallRuns, rng);
        foreach (var (a, b) in hallRuns)
        {
            if (d.Traps.Count >= 10) break;
            if (((Vector2)(b - a)).Length() < 3 || dist[a.X, a.Y] < 6) continue;
            var dir = new Vector2I(Math.Sign(b.X - a.X), Math.Sign(b.Y - a.Y));
            d.Traps.Add((d.Origin + a, TrapKind.SawBlade, (b - a)));
        }
    }

    /// <summary>Keeps only the floor reachable from a tile.</summary>
    static void KeepLargestFrom(bool[,] floor, Vector2I from)
    {
        var dist = Distances(floor, from);
        for (int y = 0; y < floor.GetLength(1); y++)
            for (int x = 0; x < floor.GetLength(0); x++)
                if (dist[x, y] < 0) floor[x, y] = false;
    }

    static void CarveAbbey(Structure d, Random rng)
    {
        int w = d.Size.X, h = d.Size.Y, cx = w / 2;
        var floor = new bool[w, h];
        var hall = new List<Vector2I>();
        var nave = new Rect2I(cx - 5, 14, 11, h - 20);
        var transept = new Rect2I(cx - 24, 22, 49, 9);
        var narthex = new Rect2I(cx - 7, h - 10, 15, 6);
        Room(floor, nave);
        Room(floor, transept);
        Room(floor, narthex);
        // The apse: a round chamber at the head of the nave, where the abbot waits.
        Disc(floor, new Vector2I(cx, 10), 9.5f, 7.5f);
        // Side chapels along the nave and at the ends of the transept, each through a narrow door.
        var chapels = new List<Rect2I>();
        for (int i = 0; i < 3; i++)
        {
            int y = 36 + i * 9;
            foreach (int side in new[] { -1, 1 })
            {
                var r = side < 0 ? new Rect2I(cx - 18, y, 9, 7) : new Rect2I(cx + 10, y, 9, 7);
                Room(floor, r);
                chapels.Add(r);
                int doorY = y + 3;
                for (int x = side < 0 ? r.End.X : nave.End.X; x < (side < 0 ? nave.Position.X : r.Position.X); x++) { floor[x, doorY] = true; floor[x, doorY + 1] = true; hall.Add(new Vector2I(x, doorY)); }
            }
        }
        foreach (int side in new[] { -1, 1 })
        {
            var r = side < 0 ? new Rect2I(transept.Position.X - 9, 18, 8, 16) : new Rect2I(transept.End.X + 1, 18, 8, 16);
            if (r.Position.X < 3 || r.End.X > w - 3) continue;
            Room(floor, r);
            chapels.Add(r);
            int doorY = 25;
            for (int x = side < 0 ? r.End.X : transept.End.X; x < (side < 0 ? transept.Position.X : r.Position.X); x++) { floor[x, doorY] = true; floor[x, doorY + 1] = true; }
        }
        var stairs = new Vector2I(cx - 1, narthex.End.Y - 1);
        var dist = LayBuilt(d, floor, stairs, (x, y) => Tile.DFloor);
        var L = d.Layout;
        // A carpet down the middle of the nave; two rows of pillars either side of it; pews between.
        for (int y = 4; y < narthex.Position.Y; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
                if (floor[x, y]) L[x, y] = Tile.Dirt;
        for (int y = nave.Position.Y + 2; y < nave.End.Y - 2; y += 4)
        {
            if (y > transept.Position.Y - 2 && y < transept.End.Y + 1) continue;
            L[cx - 4, y] = Tile.DWall;
            L[cx + 4, y] = Tile.DWall;
            if (y + 2 < nave.End.Y)
            {
                d.Props.Add((d.Origin + new Vector2I(cx - 3, y + 2), Obj.Pew));
                d.Props.Add((d.Origin + new Vector2I(cx + 3, y + 2), Obj.Pew));
            }
        }
        foreach (var r in chapels)
        {
            d.Rooms.Add(new Rect2I(d.Origin + r.Position, r.Size));
            for (int x = r.Position.X + 1; x < r.End.X - 1; x += 2)
                if (L[x, r.Position.Y - 1] == Tile.DWall && rng.NextDouble() < 0.7) L[x, r.Position.Y] = Tile.Grave;
            d.Props.Add((d.Origin + new Vector2I(r.End.X - 2, r.End.Y - 1), Obj.Candelabra));
            d.Lights.Add(d.Origin + new Vector2I(r.End.X - 2, r.End.Y - 1));
            d.SpawnPoints.Add(d.Origin + r.GetCenter() + new Vector2I(0, 1));
        }
        d.SpawnPoints.Add(d.Origin + new Vector2I(cx, transept.GetCenter().Y));
        d.SpawnPoints.Add(d.Origin + new Vector2I(transept.Position.X + 4, transept.GetCenter().Y));
        d.SpawnPoints.Add(d.Origin + new Vector2I(transept.End.X - 5, transept.GetCenter().Y));
        d.SpawnPoints.Add(d.Origin + new Vector2I(cx, nave.End.Y - 8));
        d.SpawnPoints.Add(d.Origin + new Vector2I(cx, transept.End.Y + 4));
        d.BossPos = d.Origin + new Vector2I(cx, 10);
        d.Rooms.Insert(0, new Rect2I(d.BossPos - new Vector2I(8, 6), new Vector2I(17, 13)));
        var chestRoom = chapels.OrderByDescending(r => dist[r.GetCenter().X, r.GetCenter().Y]).First();
        d.ChestPos = d.Origin + chestRoom.GetCenter();
        d.SpawnPoints.Remove(d.ChestPos + new Vector2I(0, 1));
        for (int i = -1; i <= 1; i += 2)
        {
            d.Props.Add((d.BossPos + new Vector2I(i * 6, -3), Obj.Candelabra));
            d.Lights.Add(d.BossPos + new Vector2I(i * 6, -3));
        }
        foreach (var x in new[] { nave.Position.X + 1, nave.End.X - 2 })
            for (int y = nave.Position.Y + 4; y < nave.End.Y; y += 8) d.Lights.Add(d.Origin + new Vector2I(x, y));
        // Cursed runes in the nave, the transept and the chapels.
        ScatterTraps(d, dist, TrapKind.CurseRune, 11, rng, c => L[c.X, c.Y] == Tile.DFloor, 7);
    }
}
