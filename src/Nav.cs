using System;
using System.Collections.Generic;
using Godot;

namespace Necromancer;

/// <summary>
/// Grid navigation for everything that walks: A* over the tile grid (8 directions, no cutting
/// corners), plus line tests. "Sight" is blocked by walls, rock, trees and houses but not water;
/// "walk lines" are blocked by anything solid, checked with the body's width.
/// </summary>
public static class Nav
{
    static readonly Vector2I[] Dirs =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
    };

    /// <summary>
    /// Path from one tile to another as world-space tile centres (excluding the start). If the goal
    /// can't be reached within the search budget, returns a path to the closest tile found.
    /// </summary>
    public static List<Vector2> FindPath(Area area, Vector2I from, Vector2I to, int maxNodes = 1600)
    {
        var result = new List<Vector2>();
        if (from == to) return result;
        if (!area.Walkable(to)) to = NearestWalkable(area, to, 3) ?? to;

        var open = new PriorityQueue<Vector2I, float>();
        var came = new Dictionary<Vector2I, Vector2I>();
        var cost = new Dictionary<Vector2I, float> { [from] = 0 };
        open.Enqueue(from, H(from, to));
        var best = from;
        float bestH = H(from, to);
        int expanded = 0;
        while (open.Count > 0 && expanded++ < maxNodes)
        {
            var cur = open.Dequeue();
            if (cur == to) { best = to; break; }
            float h = H(cur, to);
            if (h < bestH) { bestH = h; best = cur; }
            float g = cost[cur];
            foreach (var d in Dirs)
            {
                var n = cur + d;
                if (!area.Walkable(n)) continue;
                bool diagonal = d.X != 0 && d.Y != 0;
                if (diagonal && (!area.Walkable(cur + new Vector2I(d.X, 0)) || !area.Walkable(cur + new Vector2I(0, d.Y)))) continue;
                float ng = g + (diagonal ? 1.4142f : 1f);
                if (cost.TryGetValue(n, out var old) && old <= ng) continue;
                cost[n] = ng;
                came[n] = cur;
                open.Enqueue(n, ng + H(n, to));
            }
        }
        for (var c = best; c != from && came.ContainsKey(c); c = came[c]) result.Add(Area.ToWorld(c));
        result.Reverse();
        return result;
    }

    static float H(Vector2I a, Vector2I b)
    {
        int dx = Math.Abs(a.X - b.X), dy = Math.Abs(a.Y - b.Y);
        return Math.Max(dx, dy) + 0.4142f * Math.Min(dx, dy);
    }

    public static Vector2I? NearestWalkable(Area area, Vector2I t, int radius)
    {
        for (int r = 1; r <= radius; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r && area.Walkable(t + new Vector2I(dx, dy)))
                        return t + new Vector2I(dx, dy);
        return null;
    }

    /// <summary>Can someone at a see b? Walls, rock, trees and houses block sight; water does not.</summary>
    public static bool Sight(Area area, Vector2 a, Vector2 b)
    {
        var d = b - a;
        float len = d.Length();
        int steps = (int)(len / 5f);
        for (int i = 1; i < steps; i++)
            if (Tiles.BlocksShots(area.TileAt(Area.ToTile(a + d * (i / (float)steps))))) return false;
        return true;
    }

    /// <summary>Does the line from a to b cross a fortress wall or gate?</summary>
    public static bool CrossesFortressWall(Area area, Vector2 a, Vector2 b)
    {
        var d = b - a;
        int steps = Math.Max(1, (int)(d.Length() / 4f));
        for (int i = 1; i < steps; i++)
            if (Tiles.IsFortressWall(area.TileAt(Area.ToTile(a + d * (i / (float)steps))))) return true;
        return false;
    }

    /// <summary>Can a body of the given radius walk straight from a to b without touching anything solid?</summary>
    public static bool WalkLine(Area area, Vector2 a, Vector2 b, float radius = 4.5f)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 0.5f) return true;
        var side = new Vector2(-d.Y, d.X) / len * radius;
        int steps = Math.Max(1, (int)(len / 6f));
        for (int i = 1; i <= steps; i++)
        {
            var p = a + d * (i / (float)steps);
            if (!area.Walkable(Area.ToTile(p)) || !area.Walkable(Area.ToTile(p + side)) || !area.Walkable(Area.ToTile(p - side)))
                return false;
        }
        return true;
    }
}
