using System;
using Godot;

namespace Necromancer;

/// <summary>A plain RGBA8 pixel buffer for painting map images without touching Godot objects per pixel.</summary>
public sealed class MapCanvas
{
    public readonly int W, H;
    public readonly byte[] D;

    public MapCanvas(int w, int h) { W = w; H = h; D = new byte[w * h * 4]; }

    public bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;

    public void Set(int x, int y, Color c)
    {
        if (!In(x, y)) return;
        int i = (y * W + x) * 4;
        D[i] = (byte)Mathf.Clamp((int)(c.R * 255f + 0.5f), 0, 255);
        D[i + 1] = (byte)Mathf.Clamp((int)(c.G * 255f + 0.5f), 0, 255);
        D[i + 2] = (byte)Mathf.Clamp((int)(c.B * 255f + 0.5f), 0, 255);
        D[i + 3] = (byte)Mathf.Clamp((int)(c.A * 255f + 0.5f), 0, 255);
    }

    public Color Get(int x, int y)
    {
        if (!In(x, y)) return new Color(0, 0, 0, 0);
        int i = (y * W + x) * 4;
        return new Color(D[i] / 255f, D[i + 1] / 255f, D[i + 2] / 255f, D[i + 3] / 255f);
    }

    /// <summary>Mixes a colour over a pixel (keeps the pixel's opacity, or makes a transparent one opaque-ish).</summary>
    public void Blend(int x, int y, Color c, float a)
    {
        if (!In(x, y)) return;
        var o = Get(x, y);
        if (o.A <= 0) { Set(x, y, new Color(c, a)); return; }
        var m = o.Lerp(c, a);
        m.A = o.A;
        Set(x, y, m);
    }

    public void Clear() => Array.Clear(D);

    public Image ToImage() => Image.CreateFromData(W, H, false, Image.Format.Rgba8, D);
}

/// <summary>
/// The cartographer's hand: paints the world map and the minimap as an aged parchment chart. Ink coastlines with
/// hatched shallows and ripple contours, shaded crags with little peaks, tree glyph clusters for forests, warm
/// paper tones tinted by biome, roads in brown ink, a torn and burnt sheet with a chart border, and a compass rose.
/// Everything is painted into plain byte buffers; the minimap reuses one image and texture.
/// </summary>
public static class MapArt
{
    // palette
    public static readonly Color Ink = new("2e2117"), InkSoft = new("6a5034"), PaperLight = new("f0e0b4"), PaperDark = new("d3b983"),
        Burn = new("7a5228"), Beach = new("f6e9c2"), GrassTint = new("d3cf96"), TallTint = new("e3c47c"), ForestTint = new("a9b276"),
        StoneTint = new("b8a487"), StoneLight = new("efe4c8"), StoneShade = new("7d6a52"), Brick = new("a3603f"),
        RoadInk = new("6e4526"), Bridge = new("4e321c"), Shallow = new("6f97ab"), Deep = new("24416a"), Foam = new("bcd3d8"),
        CoastInk = new("1f2a36"), Ribbon = new("7a2630"), Title = new("f3e6bf");
    static readonly Color TreeInk = new("27351c"), Canopy = new("587a3a"), CanopyLight = new("8aaa58"), CanopyShade = new("3e5a2a"),
        Trunk = new("5a3d24"), WallInk = new("3d2c20"), VoidInk = new("1b130e"), Floor = new("cdb68a");

    enum K : byte { Grass, Tall, Forest, Water, Deep, Sand, Rock, Road, Built, Floor, Wall, Void }

    static K Classify(Tile t) => t switch
    {
        Tile.TallGrass => K.Tall,
        Tile.Tree or Tile.Forest => K.Forest,
        Tile.Water => K.Water,
        Tile.DeepWater => K.Deep,
        Tile.Sand => K.Sand,
        Tile.Rock => K.Rock,
        Tile.Dirt => K.Road,
        Tile.DFloor or Tile.DFloor2 => K.Floor,
        Tile.DWall or Tile.Rampart or Tile.Battlement or Tile.Gate => K.Wall,
        Tile.Void => K.Void,
        Tile.Grass or Tile.Grass2 => K.Grass,
        _ => K.Built,
    };

    static bool IsWater(K k) => k == K.Water || k == K.Deep;

    // noise (hash based, no objects)
    static uint Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)x * 0x27d4eb2dU ^ (uint)y * 0x165667b1U ^ (uint)s * 0x9e3779b9U;
            h ^= h >> 15; h *= 0x85ebca6bU; h ^= h >> 13; h *= 0xc2b2ae35U; h ^= h >> 16;
            return h;
        }
    }

    static float Hf(int x, int y, int s) => (Hash(x, y, s) & 0xffffff) / 16777216f;

    static float VNoise(float x, float y, int s)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        float a = Hf(xi, yi, s), b = Hf(xi + 1, yi, s), c = Hf(xi, yi + 1, s), d = Hf(xi + 1, yi + 1, s);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float PaperNoise(int x, int y) => 0.55f * VNoise(x / 41f, y / 37f, 1) + 0.3f * VNoise(x / 13f, y / 11f, 2) + 0.15f * VNoise(x / 4f, y / 4f, 3);

    /// <summary>Mottled, grainy parchment at a pixel.</summary>
    public static Color PaperAt(int x, int y)
    {
        var c = PaperDark.Lerp(PaperLight, Mathf.Clamp(PaperNoise(x, y) * 1.5f - 0.25f, 0, 1));
        float g = (Hf(x, y, 7) - 0.5f) * 0.035f;
        return new Color(c.R + g, c.G + g, c.B + g);
    }

    static float Smooth(float a, float b, float v) => Mathf.SmoothStep(a, b, v);
    static int FloorDiv(int a, int b) => (int)MathF.Floor(a / (float)b);
    static int Mod(int a, int b) => ((a % b) + b) % b;

    // field helpers
    static float[] BoxBlur(float[] src, int w, int h, int r)
    {
        var sum = new float[(w + 1) * (h + 1)];
        for (int y = 0; y < h; y++)
        {
            float row = 0;
            for (int x = 0; x < w; x++)
            {
                row += src[y * w + x];
                sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + row;
            }
        }
        var o = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int x0 = Math.Max(0, x - r), y0 = Math.Max(0, y - r), x1 = Math.Min(w, x + r + 1), y1 = Math.Min(h, y + r + 1);
                float s = sum[y1 * (w + 1) + x1] - sum[y0 * (w + 1) + x1] - sum[y1 * (w + 1) + x0] + sum[y0 * (w + 1) + x0];
                o[y * w + x] = s / ((x1 - x0) * (y1 - y0));
            }
        return o;
    }

    /// <summary>Chamfer distance (x10) from each inside pixel to the nearest outside one; 0 outside.</summary>
    static int[] Distance(bool[] inside, int w, int h)
    {
        const int Big = 1 << 20;
        var d = new int[w * h];
        for (int i = 0; i < d.Length; i++) d[i] = inside[i] ? Big : 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x, v = d[i];
                if (v == 0) continue;
                if (x > 0) v = Math.Min(v, d[i - 1] + 10);
                if (y > 0)
                {
                    v = Math.Min(v, d[i - w] + 10);
                    if (x > 0) v = Math.Min(v, d[i - w - 1] + 14);
                    if (x < w - 1) v = Math.Min(v, d[i - w + 1] + 14);
                }
                d[i] = v;
            }
        for (int y = h - 1; y >= 0; y--)
            for (int x = w - 1; x >= 0; x--)
            {
                int i = y * w + x, v = d[i];
                if (v == 0) continue;
                if (x < w - 1) v = Math.Min(v, d[i + 1] + 10);
                if (y < h - 1)
                {
                    v = Math.Min(v, d[i + w] + 10);
                    if (x < w - 1) v = Math.Min(v, d[i + w + 1] + 14);
                    if (x > 0) v = Math.Min(v, d[i + w - 1] + 14);
                }
                d[i] = v;
            }
        return d;
    }

    // glyphs
    static readonly string[][] Trees =
    {
        new[] { "..k..", ".kgk.", "klgsk", "klgsk", ".kkk.", "..t.." },
        new[] { ".kkk.", "kllgk", "klggk", "kggsk", ".kkk.", "..t.." },
        new[] { "..k..", ".klk.", ".kgk.", "klgsk", "kggsk", ".ktk." },
    };

    static readonly string[][] Peaks =
    {
        new[] { "....k....", "...klk...", "..kllsk..", ".kllssskk", "klllsssss" },
        new[] { "...k...", "..klk..", ".kllsk.", "klllssk" },
    };

    static Color GlyphColor(char ch) => ch switch
    {
        'k' => TreeInk, 'g' => Canopy, 'l' => CanopyLight, 's' => CanopyShade, 't' => Trunk, _ => Canopy,
    };

    static Color PeakColor(char ch) => ch switch { 'k' => Ink, 'l' => StoneLight, 's' => StoneShade, _ => StoneTint };

    static void Stamp(MapCanvas cv, string[] g, int left, int top, Func<char, Color> pal)
    {
        for (int y = 0; y < g.Length; y++)
            for (int x = 0; x < g[y].Length; x++)
                if (g[y][x] != '.') cv.Set(left + x, top + y, pal(g[y][x]));
    }

    // The last sampled chart, so reopening the map nearby only samples the strip that came into view.
    static WorldGen _sGen;
    static Vector2I _sOrigin;
    static int _sW, _sH, _sStep;
    static K[] _sK;
    static bool[] _sRoad;

    static void SampleCell(WorldGen gen, Vector2I origin, int step, int x, int y, out K k, out bool road)
    {
        int half = step / 2, o = half == 0 ? 1 : 0;
        var t = origin + new Vector2I(x, y) * step;
        var tile = gen.Generate(t.X + half, t.Y + half);
        k = Classify(tile);
        // A road is two tiles wide, so it covers two of the cell's three rows (or columns): two diagonal samples find it.
        road = tile == Tile.Dirt || gen.Generate(t.X + o, t.Y + o) == Tile.Dirt;
    }

    static WorldGen _pGen;
    static Vector2I _pOrigin;
    static int _pRow = -1;
    static K[] _pK;
    static bool[] _pRoad;

    /// <summary>
    /// Samples the chart a few rows at a time (within a time budget per call) while the map is closed, so opening it is quick. Starts only when
    /// there is no chart yet or the last one is far from <paramref name="origin"/>.
    /// </summary>
    public static void Prefetch(WorldGen gen, Vector2I origin, int step, int w, int h, ulong budgetUsec)
    {
        if (_pRow >= 0 && (_pGen != gen || _pK.Length != w * h)) _pRow = -1;
        if (_pRow < 0)
        {
            if (_sGen == gen && _sW == w && _sH == h && _sStep == step
                && Math.Abs(origin.X - _sOrigin.X) < w * step / 6 && Math.Abs(origin.Y - _sOrigin.Y) < h * step / 6) return;
            _pGen = gen; _pOrigin = origin; _pRow = 0;
            _pK = new K[w * h];
            _pRoad = new bool[w * h];
        }
        ulong start = Time.GetTicksUsec();
        for (; _pRow < h && Time.GetTicksUsec() - start < budgetUsec; _pRow++)
            for (int x = 0; x < w; x++)
                SampleCell(gen, _pOrigin, step, x, _pRow, out _pK[_pRow * w + x], out _pRoad[_pRow * w + x]);
        if (_pRow < h) return;
        _sGen = gen; _sOrigin = _pOrigin; _sW = w; _sH = h; _sStep = step; _sK = _pK; _sRoad = _pRoad;
        _pRow = -1; _pK = null; _pRoad = null;
    }

    static (K[] k, bool[] road) SampleWorld(WorldGen gen, Vector2I origin, int step, int w, int h)
    {
        var k = new K[w * h];
        var road = new bool[w * h];
        bool reuse = _sGen == gen && _sW == w && _sH == h && _sStep == step
            && (origin.X - _sOrigin.X) % step == 0 && (origin.Y - _sOrigin.Y) % step == 0;
        int sx = reuse ? (origin.X - _sOrigin.X) / step : 0, sy = reuse ? (origin.Y - _sOrigin.Y) / step : 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x, px = x + sx, py = y + sy;
                if (reuse && px >= 0 && py >= 0 && px < w && py < h)
                {
                    k[i] = _sK[py * w + px];
                    road[i] = _sRoad[py * w + px];
                    continue;
                }
                SampleCell(gen, origin, step, x, y, out k[i], out road[i]);
            }
        _sGen = gen; _sOrigin = origin; _sW = w; _sH = h; _sStep = step; _sK = k; _sRoad = road;
        return (k, road);
    }

    /// <summary>Paints the overworld around <paramref name="origin"/> (top-left tile), one pixel per step tiles.</summary>
    public static void PaintWorld(MapCanvas cv, WorldGen gen, Vector2I origin, int step)
    {
        int w = cv.W, h = cv.H, n = w * h;
        var (k, road) = SampleWorld(gen, origin, step, w, h);

        // Water, smoothed by a 3x3 majority so the coast reads as a line, not as noise.
        var water = new bool[n];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int c = 0, tot = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                        tot++;
                        if (IsWater(k[yy * w + xx])) c++;
                    }
                water[y * w + x] = c * 2 > tot;
            }
        var land = new bool[n];
        for (int i = 0; i < n; i++) land[i] = !water[i];
        var dW = Distance(water, w, h);
        var dL = Distance(land, w, h);

        float[] Field(Func<K, bool> f, int r)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = f(k[i]) ? 1 : 0;
            return BoxBlur(a, w, h, r);
        }
        var forest = Field(c => c == K.Forest, 2);
        var tall = Field(c => c == K.Tall, 1);
        var sand = Field(c => c == K.Sand, 1);
        var rock = Field(c => c == K.Rock, 2);
        var crag = Field(c => c == K.Rock, 1);
        bool Crag(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && crag[y * w + x] > 0.34f && !water[y * w + x];

        // base colours
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                Color c;
                if (water[i])
                {
                    float d = dW[i] / 10f;
                    c = Shallow.Lerp(Deep, Smooth(1.5f, 11f, d));
                    float pn = PaperNoise(x, y);
                    c = new Color(c.R * (0.9f + 0.16f * pn), c.G * (0.9f + 0.16f * pn), c.B * (0.92f + 0.12f * pn));
                    if (d <= 1.01f) c = CoastInk;
                    else if (d <= 3.6f && Mod(x - y, 3) == 0) c = c.Darkened(0.2f);
                    else if (Mathf.Abs(d - 5.2f) < 0.5f) c = c.Lerp(Foam, 0.42f);
                    else if (Mathf.Abs(d - 8.6f) < 0.5f && Mod(x + y, 6) < 4) c = c.Lerp(Foam, 0.22f);
                }
                else
                {
                    c = PaperAt(x, y).Lerp(GrassTint, 0.32f);
                    c = c.Lerp(TallTint, tall[i] * 0.45f);
                    c = c.Lerp(ForestTint, Smooth(0.15f, 0.7f, forest[i]) * 0.75f);
                    c = c.Lerp(Beach, sand[i] * 0.75f);
                    c = c.Lerp(StoneTint, Smooth(0.05f, 0.4f, rock[i]) * 0.3f); // foothills
                    if (Crag(x, y))
                    {
                        c = c.Lerp(StoneTint, 0.85f);
                        if (Mod(x + y, 3) == 0) c = c.Lerp(StoneShade, 0.45f);
                        if (!Crag(x - 1, y) || !Crag(x, y - 1)) c = StoneLight;
                        else if (!Crag(x + 1, y) || !Crag(x, y + 1)) c = StoneShade;
                        else if (!Crag(x + 1, y + 1)) c = c.Lerp(StoneShade, 0.5f);
                    }
                    if (k[i] == K.Built) c = c.Lerp(Brick, 0.55f);
                    if (dL[i] <= 10) c = c.Lerp(Beach, 0.75f);
                }
                cv.Set(x, y, c);
            }

        // open water: little ripple strokes
        int[] wave = { 0, 1, 1, 0, 2, 0, 3, 1, 4, 1, 5, 0 };
        for (int gy = 0; gy < h; gy += 9)
            for (int gx = (gy / 9 % 2) * 8; gx < w; gx += 16)
            {
                int px = gx + (int)(Hf(gx, gy, 31) * 8), py = gy + (int)(Hf(gx, gy, 32) * 4);
                bool ok = true;
                for (int j = 0; j < wave.Length && ok; j += 2)
                {
                    int xx = px + wave[j], yy = py + wave[j + 1];
                    ok = xx < w && yy < h && water[yy * w + xx] && dW[yy * w + xx] > 70;
                }
                if (!ok) continue;
                for (int j = 0; j < wave.Length; j += 2) cv.Blend(px + wave[j], py + wave[j + 1], Foam, 0.55f);
            }

        // crags: little peaks on the high rock
        for (int gy = -4, row = 0; gy < h + 4; gy += 4, row++)
            for (int gx = -4 + (row % 2) * 3; gx < w + 4; gx += 6)
            {
                int px = gx + (int)(Hf(gx, gy, 41) * 3) - 1, py = gy + (int)(Hf(gx, gy, 42) * 2);
                if (px < 1 || py < 1 || px >= w - 1 || py >= h - 1) continue;
                int i = py * w + px;
                if (rock[i] < 0.3f || dL[i] < 40) continue;
                var g = Peaks[rock[i] > 0.55f ? 0 : 1];
                int gw = g[0].Length;
                Stamp(cv, g, px - gw / 2, py - g.Length + 1, PeakColor);
            }

        // forests: clusters of tree glyphs
        for (int gy = -4, row = 0; gy < h + 6; gy += 4, row++)
            for (int gx = -4 + (row % 2) * 2; gx < w + 4; gx += 4)
            {
                int px = gx + (int)(Hf(gx, gy, 51) * 3) - 1, py = gy + (int)(Hf(gx, gy, 52) * 2);
                if (px < 0 || py < 0 || px >= w || py >= h) continue;
                int i = py * w + px;
                if (dL[i] < 24 || k[i] == K.Built || rock[i] > 0.3f) continue;
                if (forest[i] < 0.4f && (forest[i] < 0.12f || Hf(gx, gy, 54) > forest[i] * 1.2f)) continue; // thinning out to lone trees
                bool nearRoad = false;
                for (int dy = -4; dy <= 2 && !nearRoad; dy++)
                    for (int dx = -2; dx <= 2 && !nearRoad; dx++)
                    {
                        int xx = px + dx, yy = py + dy;
                        if (xx >= 0 && yy >= 0 && xx < w && yy < h && road[yy * w + xx]) nearRoad = true;
                    }
                if (nearRoad) continue;
                Stamp(cv, Trees[Hash(gx, gy, 53) % 3], px - 2, py - 5, GlyphColor);
            }

        // roads in brown ink (bridges darker over water)
        for (int i = 0; i < n; i++)
            if (road[i] && k[i] != K.Built) cv.Set(i % w, i / w, water[i] ? Bridge : RoadInk);

        // a faint graticule tied to the world
        int ox = FloorDiv(origin.X, step), oy = FloorDiv(origin.Y, step);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if ((Mod(ox + x, 64) == 0 || Mod(oy + y, 64) == 0) && Mod(x + y, 3) != 0) cv.Blend(x, y, InkSoft, 0.16f);

        // burnt edges and a soft vignette
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int e = Math.Min(Math.Min(x, y), Math.Min(w - 1 - x, h - 1 - y));
                float dx = (x - w * 0.5f) / (w * 0.5f), dy = (y - h * 0.5f) / (h * 0.5f);
                float v = 0.14f * (dx * dx + dy * dy) + (1 - Smooth(0, 14, e)) * 0.4f;
                if (v > 0.002f) cv.Blend(x, y, Burn, v);
            }

        Compass(cv, w - 30, h - 32, 18);
    }

    // drawing primitives
    static bool InTri(float px, float py, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (px - b.X) * (a.Y - b.Y) - (a.X - b.X) * (py - b.Y);
        float d2 = (px - c.X) * (b.Y - c.Y) - (b.X - c.X) * (py - c.Y);
        float d3 = (px - a.X) * (c.Y - a.Y) - (c.X - a.X) * (py - a.Y);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    public static void FillTri(MapCanvas cv, Vector2 a, Vector2 b, Vector2 c, Color col)
    {
        int x0 = (int)MathF.Floor(Mathf.Min(a.X, Mathf.Min(b.X, c.X))), x1 = (int)MathF.Ceiling(Mathf.Max(a.X, Mathf.Max(b.X, c.X)));
        int y0 = (int)MathF.Floor(Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y))), y1 = (int)MathF.Ceiling(Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y)));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (InTri(x + 0.5f, y + 0.5f, a, b, c)) cv.Set(x, y, col);
    }

    public static void Line(MapCanvas cv, int x0, int y0, int x1, int y1, Color col)
    {
        int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
        while (true)
        {
            cv.Set(x0, y0, col);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    public static void Rect(MapCanvas cv, int x, int y, int w, int h, Color col)
    {
        for (int i = x; i < x + w; i++) { cv.Set(i, y, col); cv.Set(i, y + h - 1, col); }
        for (int j = y; j < y + h; j++) { cv.Set(x, j, col); cv.Set(x + w - 1, j, col); }
    }

    public static void FillRect(MapCanvas cv, int x, int y, int w, int h, Color col)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++) cv.Set(i, j, col);
    }

    static readonly string[] LetterN = { "k...k", "kk..k", "k.k.k", "k..kk", "k...k" };

    /// <summary>An eight-pointed compass rose with a ring and a red N.</summary>
    public static void Compass(MapCanvas cv, int cx, int cy, int r)
    {
        var c = new Vector2(cx + 0.5f, cy + 0.5f);
        float ring = r * 0.62f;
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float d = MathF.Sqrt(x * x + y * y);
                if (d < ring + 2.5f) cv.Blend(cx + x, cy + y, PaperLight, d < ring ? 0.55f : 0.35f);
                if (MathF.Abs(d - ring) < 0.5f) cv.Set(cx + x, cy + y, Ink);
                if (MathF.Abs(d - ring - 2.5f) < 0.45f && Mod(x + y, 2) == 0) cv.Set(cx + x, cy + y, InkSoft);
            }
        for (int pass = 0; pass < 2; pass++)
            for (int i = pass; i < 8; i += 2)
            {
                float ang = i * Mathf.Pi / 4 - Mathf.Pi / 2;
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var perp = new Vector2(-dir.Y, dir.X);
                float len = pass == 0 ? r : r * 0.55f, wid = pass == 0 ? r * 0.2f : r * 0.17f;
                var tip = c + dir * len;
                var light = pass == 0 ? StoneLight : PaperLight;
                FillTri(cv, c, tip, c + perp * wid, i == 0 ? new Color("c8503c") : light);
                FillTri(cv, c, tip, c - perp * wid, i == 0 ? new Color("7a2224") : Ink);
                Line(cv, (int)(c + perp * wid).X, (int)(c + perp * wid).Y, (int)tip.X, (int)tip.Y, Ink);
            }
        cv.Set(cx, cy, Ink);
        Stamp(cv, LetterN, cx - 2, cy - r - 7, ch => new Color("7a2224"));
    }

    /// <summary>A torn, burnt-edged parchment sheet with a double chart border, painted onto a transparent canvas.</summary>
    public static void PaintSheet(MapCanvas cv, Rect2I sheet)
    {
        int sx0 = sheet.Position.X, sy0 = sheet.Position.Y, sx1 = sheet.End.X - 1, sy1 = sheet.End.Y - 1;
        float cxm = (sx0 + sx1) * 0.5f, cym = (sy0 + sy1) * 0.5f;
        for (int y = sy0; y <= sy1; y++)
            for (int x = sx0; x <= sx1; x++)
            {
                int top = sy0 + (int)(VNoise(x / 6f, 0, 22) * 3.5f), bottom = sy1 - (int)(VNoise(x / 6f, 5, 23) * 3.5f);
                int left = sx0 + (int)(VNoise(0, y / 6f, 24) * 3.5f), right = sx1 - (int)(VNoise(5, y / 6f, 25) * 3.5f);
                if (x < left || x > right || y < top || y > bottom) continue;
                int e = Math.Min(Math.Min(x - left, right - x), Math.Min(y - top, bottom - y));
                var c = PaperAt(x, y);
                float dx = (x - cxm) / (sx1 - cxm), dy = (y - cym) / (sy1 - cym);
                c = c.Lerp(Burn, 0.1f * (dx * dx + dy * dy) + (1 - Smooth(0, 12, e)) * 0.55f);
                if (e == 0) c = new Color("3c2616");
                cv.Set(x, y, c);
            }
        // Double border with a chart-scale band between the lines.
        var outer = sheet.Grow(-4);
        Rect(cv, outer.Position.X, outer.Position.Y, outer.Size.X, outer.Size.Y, Ink);
        Rect(cv, outer.Position.X + 1, outer.Position.Y + 1, outer.Size.X - 2, outer.Size.Y - 2, Ink);
        var inner = sheet.Grow(-8);
        Rect(cv, inner.Position.X, inner.Position.Y, inner.Size.X, inner.Size.Y, Ink);
        int bx0 = outer.Position.X + 2, by0 = outer.Position.Y + 2, bx1 = inner.End.X, by1 = inner.End.Y;
        for (int x = bx0; x < bx1; x++)
            if ((x - bx0) / 8 % 2 == 0)
                for (int j = 0; j < 2; j++) { cv.Blend(x, by0 + j, InkSoft, 0.7f); cv.Blend(x, by1 + j, InkSoft, 0.7f); }
        for (int y = by0; y < by1; y++)
            if ((y - by0) / 8 % 2 == 0)
                for (int j = 0; j < 2; j++) { cv.Blend(bx0 + j, y, InkSoft, 0.7f); cv.Blend(bx1 + j, y, InkSoft, 0.7f); }
        foreach (var (px, py) in new[] { (bx0, by0), (bx1, by0), (bx0, by1), (bx1, by1) }) Knot(cv, px, py);
    }

    /// <summary>A small diamond knot for the border corners.</summary>
    static void Knot(MapCanvas cv, int cx, int cy)
    {
        for (int y = -4; y <= 4; y++)
            for (int x = -4; x <= 4; x++)
            {
                int d = Math.Abs(x) + Math.Abs(y);
                if (d <= 4) cv.Set(cx + x, cy + y, d >= 3 ? Ink : d == 2 ? Ribbon : new Color("e0b860"));
            }
    }

    /// <summary>A banner ribbon with notched, folded-back tails, for the title.</summary>
    public static void PaintRibbon(MapCanvas cv, int cx, int top, int halfW, int height)
    {
        int tTop = top + 4, tBot = top + height + 2, mid = (tTop + tBot) / 2;
        bool Body(int x, int y) => x >= cx - halfW && x < cx + halfW && y >= top && y < top + height;
        bool Tail(int x, int y)
        {
            if (y < tTop || y > tBot) return false;
            int notch = 5 - Math.Abs(y - mid) * 6 / Math.Max(1, (tBot - tTop) / 2);
            int l = cx - halfW - 20, r = cx + halfW + 20;
            if (x < cx) return x >= l + Math.Max(0, notch) && x < cx - halfW + 6;
            return x <= r - Math.Max(0, notch) && x >= cx + halfW - 6;
        }
        var dark = Ribbon.Darkened(0.38f);
        for (int y = top - 1; y <= tBot + 1; y++)
            for (int x = cx - halfW - 22; x <= cx + halfW + 22; x++)
            {
                if (Body(x, y))
                {
                    bool edge = !Body(x - 1, y) || !Body(x + 1, y) || !Body(x, y - 1) || !Body(x, y + 1);
                    var c = y == top + 1 ? Ribbon.Lightened(0.22f) : y >= top + height - 2 ? Ribbon.Darkened(0.2f) : Ribbon;
                    if (!edge && (y == top + 2 || y == top + height - 3) && x > cx - halfW + 2 && x < cx + halfW - 3 && Mod(x, 2) == 0) c = new Color("c99a4a");
                    cv.Set(x, y, edge ? Ink : c);
                }
                else if (Tail(x, y))
                {
                    bool edge = !Tail(x - 1, y) || !Tail(x + 1, y) || !Tail(x, y - 1) || !Tail(x, y + 1);
                    bool fold = (x == cx - halfW - 1 || x == cx + halfW) && y >= top + height;
                    cv.Set(x, y, edge || fold ? Ink : y == tTop + 1 ? dark.Lightened(0.15f) : dark);
                }
            }
    }

    static MapCanvas _mini;
    static K[] _miniK;
    static Image _miniImg;
    static ImageTexture _miniTex;

    /// <summary>
    /// The HUD minimap in the same parchment style, simpler: biome tints, inked coast, hatched shallows, tree dots,
    /// lit crags, roads. Reuses one buffer, image and texture, so it is cheap to rebuild every half second.
    /// </summary>
    public static ImageTexture Minimap(Area area, Vector2I center, int w, int h, int step, int playerLevel)
    {
        if (_mini == null || _mini.W != w || _mini.H != h)
        {
            _mini = new MapCanvas(w, h);
            _miniK = new K[(w + 2) * (h + 2)];
            _miniImg = null;
            _miniTex = null;
        }
        var cv = _mini;
        int kw = w + 2;
        var origin = center - new Vector2I(w / 2, h / 2) * step;
        for (int y = -1; y <= h; y++)
            for (int x = -1; x <= w; x++)
                _miniK[(y + 1) * kw + x + 1] = Classify(area.TileAt(origin + new Vector2I(x, y) * step));
        K At(int x, int y) => _miniK[(y + 1) * kw + x + 1];

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var k = At(x, y);
                int gx = FloorDiv(origin.X, step) + x, gy = FloorDiv(origin.Y, step) + y;
                Color c;
                bool wet = IsWater(k);
                bool nearWater = !wet && (IsWater(At(x - 1, y)) || IsWater(At(x + 1, y)) || IsWater(At(x, y - 1)) || IsWater(At(x, y + 1)));
                bool nearLand = wet && (!IsWater(At(x - 1, y)) || !IsWater(At(x + 1, y)) || !IsWater(At(x, y - 1)) || !IsWater(At(x, y + 1)));
                switch (k)
                {
                    case K.Water:
                    case K.Deep:
                        c = k == K.Deep ? Shallow.Lerp(Deep, 0.8f) : Shallow.Lerp(Deep, 0.25f);
                        if (nearLand) c = CoastInk;
                        else if (k == K.Water && Mod(gx - gy, 3) == 0) c = c.Darkened(0.18f);
                        else if (k == K.Deep && Mod(gx, 11) < 3 && Mod(gy + (gx / 11) * 3, 7) == 0) c = c.Lerp(Foam, 0.35f);
                        break;
                    case K.Rock:
                        c = PaperAt(gx, gy).Lerp(StoneTint, 0.9f);
                        if (Mod(gx + gy, 3) == 0) c = c.Lerp(StoneShade, 0.5f);
                        if (At(x - 1, y) != K.Rock || At(x, y - 1) != K.Rock) c = StoneLight;
                        else if (At(x + 1, y) != K.Rock || At(x, y + 1) != K.Rock) c = StoneShade;
                        break;
                    case K.Forest: c = PaperAt(gx, gy).Lerp(ForestTint, 0.8f); break;
                    case K.Tall: c = PaperAt(gx, gy).Lerp(GrassTint, 0.3f).Lerp(TallTint, 0.45f); break;
                    case K.Sand: c = Beach; break;
                    case K.Road: c = RoadInk.Lightened(0.15f); break;
                    case K.Built: c = Brick; break;
                    case K.Floor: c = PaperAt(gx, gy).Lerp(Floor, 0.5f); break;
                    case K.Wall: c = WallInk; break;
                    case K.Void: c = VoidInk; break;
                    default: c = PaperAt(gx, gy).Lerp(GrassTint, 0.32f); break;
                }
                if (nearWater && k != K.Road && k != K.Built) c = c.Lerp(Beach, 0.7f);
                cv.Set(x, y, c);
            }
        // Tree dots: little 2x2 crowns on a staggered world-anchored grid.
        int ox = FloorDiv(origin.X, step), oy = FloorDiv(origin.Y, step);
        for (int y = 0; y < h - 1; y++)
            for (int x = 0; x < w - 1; x++)
            {
                int gx = ox + x, gy = oy + y;
                if (Mod(gy, 3) != 0 || Mod(gx + (Mod(gy, 6) == 0 ? 0 : 2), 4) != 0) continue;
                if (At(x, y) != K.Forest || At(x + 1, y + 1) != K.Forest) continue;
                cv.Set(x, y, CanopyLight); cv.Set(x + 1, y, Canopy);
                cv.Set(x, y + 1, CanopyShade); cv.Set(x + 1, y + 1, TreeInk);
            }
        foreach (var s in area.Gen.StructuresNear(center, 2))
        {
            if (s.Kind == StructureKind.Dungeon) continue;
            var p = (s.Center - origin) / step;
            p = new Vector2I(Math.Clamp(p.X, 4, w - 5), Math.Clamp(p.Y, 4, h - 5));
            MapIcons.Draw(cv, p, MapIcons.For(s), MapIcons.ColorFor(s, playerLevel));
        }
        // An ink ring for the player's blinking dot (the HUD draws it at the centre), soft vignette, ink frame.
        int pcx = w / 2 - 1, pcy = h / 2 - 1;
        for (int i = -1; i <= 3; i++)
        {
            cv.Set(pcx + i, pcy - 1, Ink); cv.Set(pcx + i, pcy + 3, Ink);
            cv.Set(pcx - 1, pcy + i, Ink); cv.Set(pcx + 3, pcy + i, Ink);
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int e = Math.Min(Math.Min(x, y), Math.Min(w - 1 - x, h - 1 - y));
                if (e == 0) cv.Set(x, y, Ink);
                else if (e < 6) cv.Blend(x, y, Burn, (6 - e) * 0.07f);
            }

        if (_miniImg == null)
        {
            _miniImg = Image.CreateFromData(w, h, false, Image.Format.Rgba8, cv.D);
            _miniTex = ImageTexture.CreateFromImage(_miniImg);
        }
        else
        {
            _miniImg.SetData(w, h, false, Image.Format.Rgba8, cv.D);
            _miniTex.Update(_miniImg);
        }
        return _miniTex;
    }
}
