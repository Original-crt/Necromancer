using System.Collections.Generic;
using Godot;

namespace Necromancer;

public enum MapIcon { Village, Catacomb, Cave, Ruins, Citadel, Player, Sun, IceCave, Pyramid, Forge, Fungal, Clockwork, Abbey, Fortress, Skull }

/// <summary>
/// Little pixel icons for the minimap (7x7) and the world map (9x9), drawn straight into map images with an
/// ink outline and a soft shadow. Mask letters: '#' fill, '+' lit fill, 'd' shaded fill, 'k' ink, 'w' paper white.
/// </summary>
public static class MapIcons
{
    static readonly Dictionary<MapIcon, string[]> Small = new()
    {
        [MapIcon.Village] = new[] { "...#...", "..+##..", ".++##d.", "+++#ddd", ".wwwww.", ".wkwkw.", ".wwkww." },
        [MapIcon.Catacomb] = new[] { ".#####.", "#++###d", "#kk#kkd", "#kk#kkd", ".##k#d.", "..###..", "..#k#.." },
        [MapIcon.Cave] = new[] { "...#...", "..+##..", ".++##d.", "++kkk#d", "+kkkkkd", "#kkkkkd", "#kkkkkd" },
        [MapIcon.Ruins] = new[] { "+#.....", "+#...#.", "+#.#.#.", "+#.#.#.", "+#.#.#.", "#######", "ddddddd" },
        [MapIcon.Citadel] = new[] { "...#...", "..+#d..", "#.+#d.#", "#######", ".+###d.", ".+#k#d.", "#######" },
        [MapIcon.Player] = new[] { ".#####.", "#++##dd", "#+www#d", "#+www#d", ".#+#dd.", "..##d..", "...#..." },
        [MapIcon.Sun] = new[] { "...#...", ".#...#.", "..###..", "#.#w#.#", "..###..", ".#...#.", "...#..." },
        // Each newer kind of dungeon, and fortresses, get an icon of their own.
        [MapIcon.IceCave] = new[] { "...+...", "..+w#..", ".++w#d.", ".+kkkd.", "++kkkdd", "+kkkkkd", "#kkkkk#" },
        [MapIcon.Pyramid] = new[] { "...#...", "..+#d..", "..+#d..", ".++#dd.", ".++#dd.", "+++#ddd", "#######" },
        [MapIcon.Forge] = new[] { "...+...", "..++...", "..+#+..", ".+##d+.", ".+#w#d.", "+##w##d", ".#####." },
        [MapIcon.Fungal] = new[] { ".#####.", "#++###d", "#+w##wd", ".ddddd.", "..+#d..", "..+#d..", ".#####." },
        [MapIcon.Clockwork] = new[] { "..#.#..", ".#####.", "##+#d##", ".#+k#d.", "##+#d##", ".#####.", "..#.#.." },
        [MapIcon.Abbey] = new[] { "...#...", "..###..", "...#...", "..+#d..", ".++##d.", ".+#k#d.", "#######" },
        [MapIcon.Fortress] = new[] { "#.#.#.#", "#######", ".+###d.", ".+###d.", ".+#k#d.", ".+#k#d.", "#######" },
        // A world boss's lair, a horned skull.
        [MapIcon.Skull] = new[] { "+.....d", "#+###d#", "+kk#kkd", "+kk#kkd", ".##k##.", "..#k#..", "..k.k.." },
    };

    static readonly Dictionary<MapIcon, string[]> Big = new()
    {
        [MapIcon.Village] = new[]
        {
            "....#....", "...++#...", "..++##d..", ".++###dd.", "+++###ddd",
            ".wwwwwww.", ".wkwwwkw.", ".wwwkwww.", ".wwwkwww.",
        },
        [MapIcon.Catacomb] = new[]
        {
            "..#####..", ".#+++###.", "#++#####d", "#+kk#kk#d", "#+kk#kk#d",
            ".###k##d.", "..#####..", "..#k#k#..", "...###...",
        },
        [MapIcon.Cave] = new[]
        {
            "....#....", "...+##...", "..++###..", ".++###dd.", ".+#kkk#d.",
            "++kkkkkdd", "+#kkkkk#d", "+#kkkkk#d", "##kkkkk#d",
        },
        [MapIcon.Ruins] = new[]
        {
            ".##......", ".+#...##.", ".+#.#.+#.", ".+#.#.+#.", ".+#.+.+#.",
            ".+#.+.+#.", ".+#.+.+#.", "#########", "ddddddddd",
        },
        [MapIcon.Citadel] = new[]
        {
            "....#....", "....+....", "...+#d...", "#.#+#d#.#", "#########",
            ".#+###d#.", ".#+#k#d#.", ".#+kkkd#.", "#########",
        },
        [MapIcon.Player] = new[]
        {
            "..#####..", ".#++###d.", "#++www#dd", "#+wwwww#d", "#++www#dd",
            ".#+###dd.", "..#+#dd..", "...##d...", "....#....",
        },
        [MapIcon.Sun] = new[]
        {
            "....#....", ".#..#..#.", "..#####..", "..#+w+#..", "###www###",
            "..#+w+#..", "..#####..", ".#..#..#.", "....#....",
        },
    };

    public static readonly Color Ink = new("2a1d14");
    static readonly Color Paper = new("f6eeda");
    static readonly Color Shadow = new("3a2614");

    public static MapIcon For(Structure s) => s.Kind switch
    {
        StructureKind.Village => MapIcon.Village,
        StructureKind.Citadel => MapIcon.Citadel,
        StructureKind.Fortress => MapIcon.Fortress,
        _ => s.Style switch
        {
            DungeonStyle.Cave => MapIcon.Cave, DungeonStyle.Ruins => MapIcon.Ruins,
            DungeonStyle.IceCave => MapIcon.IceCave, DungeonStyle.Pyramid => MapIcon.Pyramid, DungeonStyle.Forge => MapIcon.Forge,
            DungeonStyle.Fungal => MapIcon.Fungal, DungeonStyle.Clockwork => MapIcon.Clockwork, DungeonStyle.Abbey => MapIcon.Abbey,
            _ => MapIcon.Catacomb,
        },
    };

    public static Color ColorFor(Structure s, int playerLevel) => s.Kind switch
    {
        StructureKind.Village => new Color("ffd75a"),
        StructureKind.Citadel => new Color("fff2a8"),
        StructureKind.Fortress => Area.Conquered(s) ? new Color("8a8494") : new Color("e0705a"),
        _ => s.Cleared ? new Color("8a8494") : DungeonSign.DifficultyColor(s.Level - playerLevel),
    };

    static Color Pick(char ch, Color fill) => ch switch
    {
        '+' => fill.Lightened(0.35f),
        'd' => fill.Darkened(0.32f),
        'k' => Ink,
        'w' => Paper,
        _ => fill,
    };

    /// <summary>Draws an icon centred on a pixel: soft shadow, ink outline, shaded fill. Clipped to the canvas.</summary>
    public static void Draw(MapCanvas cv, Vector2I center, MapIcon icon, Color fill, bool big = false, bool shadow = true)
    {
        var m = big ? (Big.TryGetValue(icon, out var b) ? b : Grow(Small[icon])) : Small[icon];
        int n = m.Length, h = n / 2;
        bool Set(int x, int y) => x >= 0 && y >= 0 && x < n && y < n && m[y][x] != '.';
        bool Shape(int x, int y) => Set(x, y) || Set(x - 1, y) || Set(x + 1, y) || Set(x, y - 1) || Set(x, y + 1);
        if (shadow)
            for (int y = -1; y <= n + 1; y++)
                for (int x = -1; x <= n + 1; x++)
                    if (!Shape(x, y) && Shape(x - 1, y - 1))
                        cv.Blend(center.X - h + x, center.Y - h + y, Shadow, 0.45f);
        for (int y = -1; y <= n; y++)
            for (int x = -1; x <= n; x++)
            {
                int px = center.X - h + x, py = center.Y - h + y;
                if (Set(x, y)) cv.Set(px, py, Pick(m[y][x], fill));
                else if (Shape(x, y)) cv.Set(px, py, Ink);
            }
    }

    static readonly Dictionary<string[], string[]> _grown = new();

    /// <summary>A 9x9 icon from a 7x7 one: the middle row and column of each half are doubled.</summary>
    static string[] Grow(string[] small)
    {
        if (_grown.TryGetValue(small, out var g)) return g;
        int[] map = { 0, 1, 1, 2, 3, 4, 5, 5, 6 };
        g = new string[9];
        for (int y = 0; y < 9; y++)
        {
            var row = new char[9];
            for (int x = 0; x < 9; x++) row[x] = small[map[y]][map[x]];
            g[y] = new string(row);
        }
        _grown[small] = g;
        return g;
    }

    /// <summary>Draws a small icon into a Godot image (kept for older callers).</summary>
    public static void Draw(Image img, Vector2I center, MapIcon icon, Color fill)
    {
        var cv = new MapCanvas(11, 11);
        Draw(cv, new Vector2I(5, 5), icon, fill, false, false);
        for (int y = 0; y < 11; y++)
            for (int x = 0; x < 11; x++)
            {
                var c = cv.Get(x, y);
                int px = center.X - 5 + x, py = center.Y - 5 + y;
                if (c.A > 0 && px >= 0 && py >= 0 && px < img.GetWidth() && py < img.GetHeight()) img.SetPixel(px, py, c);
            }
    }

    /// <summary>An icon as its own little texture (for legends).</summary>
    public static ImageTexture Texture(MapIcon icon, Color fill, bool big = true)
    {
        var cv = new MapCanvas(13, 13);
        Draw(cv, new Vector2I(6, 6), icon, fill, big);
        return ImageTexture.CreateFromImage(cv.ToImage());
    }
}
