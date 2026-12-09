using Godot;

namespace Necromancer;

/// <summary>
/// Terrain is drawn per chunk by one shader quad, as a dual-grid autotiler: every pixel looks at the
/// four tile centres around it and blends their terrain layers with a smooth (bilinear, eased) field.
/// Thresholding that field gives clean, rounded transitions between terrains with 1px outlines and
/// drop shadows, and no per-pixel noise, so there are no stray pixels and nothing shimmers.
/// Layers stack (deep water, water, sand, dirt, grass, cobble, crypt floor, rock, crypt wall); a
/// higher layer covers a lower one. Rock and crypt walls get a lit rim and a south face for a 3/4 look.
/// </summary>
public static class Ground
{
    /// <summary>Tiles of neighbouring chunks carried around each chunk's data, so edges match across chunks.</summary>
    public const int Border = 2;
    public const int Grass = 0, Meadow = 1, TallGrass = 2, Forest = 3, Sand = 4, Water = 5, Deep = 6,
        Dirt = 7, Cobble = 8, Rock = 9, CryptFloor = 10, CryptWall = 11, Ice = 12;

    public static int Of(Tile t) => t switch
    {
        Tile.Grass or Tile.Grave or Tile.Fence or Tile.HouseWall or Tile.Roof or Tile.Door => Grass,
        Tile.Grass2 => Meadow,
        Tile.TallGrass => TallGrass,
        Tile.Tree or Tile.Forest => Forest,
        Tile.Sand => Sand,
        Tile.Water => Water,
        Tile.DeepWater => Deep,
        Tile.Dirt => Dirt,
        Tile.Cobble or Tile.Well or Tile.Shrine or Tile.VillageIcon or Tile.Gate => Cobble,
        Tile.Rock or Tile.Cave => Rock,
        Tile.DFloor or Tile.DFloor2 or Tile.Stairs => CryptFloor,
        Tile.DWall or Tile.Void or Tile.Rampart or Tile.Battlement => CryptWall,
        Tile.Ice => Ice,
        _ => Grass,
    };

    static Shader _shader;

    public static Shader Shader => _shader ??= new Shader { Code = Code };

    /// <summary>Creates the quad for one chunk. Data holds (chunk+2*Border)^2 ground ids including the border.</summary>
    public static ColorRect MakeChunk(Vector2I chunk, int chunkSize, byte[] data)
    {
        int n = chunkSize + 2 * Border;
        var img = Image.CreateFromData(n, n, false, Image.Format.R8, data);
        var mat = new ShaderMaterial { Shader = Shader };
        var origin = (Vector2)(chunk * chunkSize * Tiles.Size);
        mat.SetShaderParameter("map", ImageTexture.CreateFromImage(img));
        mat.SetShaderParameter("origin", origin);
        return new ColorRect
        {
            Position = origin,
            Size = new Vector2(chunkSize * Tiles.Size, chunkSize * Tiles.Size),
            Material = mat,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    public static void UpdateChunk(ColorRect rect, int chunkSize, byte[] data)
    {
        int n = chunkSize + 2 * Border;
        var img = Image.CreateFromData(n, n, false, Image.Format.R8, data);
        ((ShaderMaterial)rect.Material).SetShaderParameter("map", ImageTexture.CreateFromImage(img));
    }


    const string Code = @"
shader_type canvas_item;
uniform sampler2D map : filter_nearest;
uniform vec2 origin;
// Each texel holds a ground id in its low 4 bits and a dungeon style in the high 4:
// 3 ice, 4 pyramid, 5 forge, 6 fungal, 7 clockwork, 8 abbey, 9 fortress walls. Pocket chunks are themed throughout;
// on the surface only a themed dungeon's entrance is, so a pyramid is sandstone, not a purple hill.
varying vec2 wpos;

const int BORDER = 2;
// Layers, low to high
const int DEEP = 0;
const int WATER = 1;
const int ICE = 2;
const int SAND = 3;
const int DIRT = 4;
const int GRASS = 5;
const int COBBLE = 6;
const int FLOOR = 7;
const int ROCK = 8;
const int WALL = 9;

void vertex() { wpos = VERTEX + origin; }

float h21(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}
float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = h21(i), b = h21(i + vec2(1.0, 0.0)), c = h21(i + vec2(0.0, 1.0)), d = h21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}
int id_at(ivec2 tile) {
    ivec2 t = tile - ivec2(floor(origin / 16.0)) + ivec2(BORDER);
    t = clamp(t, ivec2(0), textureSize(map, 0) - 1);
    return int(texelFetch(map, t, 0).r * 255.0 + 0.5) & 15;
}
int theme_at(vec2 p) {
    ivec2 t = ivec2(floor(p / 16.0)) - ivec2(floor(origin / 16.0)) + ivec2(BORDER);
    t = clamp(t, ivec2(0), textureSize(map, 0) - 1);
    return (int(texelFetch(map, t, 0).r * 255.0 + 0.5) >> 4) & 15;
}
int prio(int id) {
    if (id <= 3) return GRASS;
    if (id == 4) return SAND;
    if (id == 5) return WATER;
    if (id == 6) return DEEP;
    if (id == 7) return DIRT;
    if (id == 8) return COBBLE;
    if (id == 9) return ROCK;
    if (id == 10) return FLOOR;
    if (id == 12) return ICE;
    return WALL;
}
// How lush each grass kind is: meadow, grass, tall grass, forest floor.
float lush(int id) { return id == 1 ? 0.0 : (id == 2 ? 2.0 : (id == 3 ? 3.0 : 1.0)); }

// Where the border of layer L sits: a slow wobble so coasts are not perfectly regular.
float thr(int L, vec2 p) {
    float amp = L == COBBLE ? 0.14 : (L >= FLOOR ? 0.22 : (L == WATER ? 0.42 : 0.32));
    return 0.5 + (vnoise(p / 22.0 + float(L) * 17.31) - 0.5) * 2.0 * amp;
}

// Dual grid: blend the four tile centres around the pixel.
int layer_at(vec2 p) {
    vec2 g = p / 16.0 - 0.5;
    vec2 i = floor(g);
    vec2 f = g - i;
    ivec2 ii = ivec2(i);
    int a = prio(id_at(ii)), b = prio(id_at(ii + ivec2(1, 0)));
    int c = prio(id_at(ii + ivec2(0, 1))), d = prio(id_at(ii + ivec2(1, 1)));
    int res = min(min(a, b), min(c, d));
    for (int k = 0; k < 4; k++) {
        int L = k == 0 ? a : (k == 1 ? b : (k == 2 ? c : d));
        if (L <= res) continue;
        float w = mix(mix(a >= L ? 1.0 : 0.0, b >= L ? 1.0 : 0.0, f.x),
                      mix(c >= L ? 1.0 : 0.0, d >= L ? 1.0 : 0.0, f.x), f.y);
        if (w > thr(L, p)) res = L;
    }
    return res;
}
float lush_at(vec2 p) {
    vec2 g = p / 16.0 - 0.5;
    vec2 i = floor(g);
    vec2 f = g - i;
    ivec2 ii = ivec2(i);
    return mix(mix(lush(id_at(ii)), lush(id_at(ii + ivec2(1, 0))), f.x),
               mix(lush(id_at(ii + ivec2(0, 1))), lush(id_at(ii + ivec2(1, 1))), f.x), f.y);
}
// Grass shade band (0 meadow .. 3 forest floor): a wide, soft blend of the nearby grass kinds.
int grass_band(vec2 p) {
    float v = (lush_at(p + vec2(-7.0, -7.0)) + lush_at(p + vec2(7.0, -7.0)) +
               lush_at(p + vec2(-7.0, 7.0)) + lush_at(p + vec2(7.0, 7.0))) * 0.25;
    v += (vnoise(p / 26.0 + 5.0) - 0.5) * 1.3;
    return clamp(int(floor(v + 0.5)), 0, 3);
}
bool is_land(int l) { return l >= SAND; }

// 4x4 ordered dither threshold, for pixel-art friendly gradients.
float bayer(vec2 ip) {
    int x = int(mod(ip.x, 4.0)), y = int(mod(ip.y, 4.0));
    int i = x + y * 4;
    float m[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
    return (m[i] + 0.5) / 16.0;
}
// Big soft patches of warmer and cooler ground, stepped with a dither so they stay crisp pixels.
vec3 patch_tint(vec2 ip) {
    float n = vnoise(ip / 70.0 + 31.0) * 0.7 + vnoise(ip / 23.0 + 11.0) * 0.3;
    float s = floor(n * 4.0 + bayer(ip) - 0.5);
    s = clamp(s, 0.0, 3.0);
    if (s < 0.5) return vec3(0.90, 0.97, 1.07);     // cool, bluish moss
    if (s < 1.5) return vec3(0.97, 1.0, 1.0);
    if (s < 2.5) return vec3(1.04, 1.03, 0.94);
    return vec3(1.12, 1.06, 0.84);                   // sunlit, yellowed grass
}
// Wind: a slow wave rolling across the land; blades lean one pixel when it passes.
float wind(vec2 p) { return sin(p.x * 0.045 + p.y * 0.02 - TIME * 1.6) + 0.5 * sin(p.x * 0.11 - TIME * 2.3); }

vec3 grass_tone(int band) {
    if (band == 0) return vec3(0.310, 0.462, 0.290);
    if (band == 1) return vec3(0.255, 0.400, 0.267);
    if (band == 2) return vec3(0.204, 0.337, 0.235);
    return vec3(0.149, 0.262, 0.204);
}

vec3 grass(vec2 ip, int band) {
    vec3 c = grass_tone(band);
    // Hand-placed looking details: one per cell, drawn from small fixed shapes, never lone pixels.
    vec2 size = vec2(8.0, 7.0);
    vec2 cell = floor(ip / size);
    vec2 anchor = cell * size + vec2(1.0 + floor(h21(cell) * 6.0), 1.0 + floor(h21(cell + 7.1) * 4.0));
    vec2 l = ip - anchor;
    if (l.y == 0.0 && wind(anchor) > 1.0) l.x -= 1.0;   // the tip leans with the wind
    if (l.x < 0.0 || l.y < 0.0 || l.x > 2.0 || l.y > 2.0) return c;
    float pick = h21(cell + 13.7);
    int ab = grass_band(anchor + 0.5);
    if (layer_at(anchor + vec2(-0.5)) != GRASS || layer_at(anchor + vec2(3.5)) != GRASS) return c;
    vec3 base = grass_tone(ab);
    vec3 lite = base * 1.28 + vec3(0.0, 0.02, 0.0);
    vec3 dark = base * 0.75;
    if (ab == 0 && pick > 0.72) {                          // flower
        float k = h21(cell * 3.3);
        vec3 petal = k < 0.33 ? vec3(0.780, 0.651, 0.902) : (k < 0.66 ? vec3(0.890, 0.860, 0.720) : vec3(0.600, 0.850, 0.910));
        if (l == vec2(1.0, 1.0)) return vec3(0.941, 0.753, 0.376);
        if (l == vec2(1.0, 0.0) || l == vec2(0.0, 1.0) || l == vec2(2.0, 1.0)) return petal;
        if (l == vec2(1.0, 2.0)) return dark;
    } else if (ab == 2 && pick > 0.3) {                    // tall grass: two blades
        if (l.x == 0.0 || l.x == 2.0) return l.y == 2.0 ? base : lite;
        if (l == vec2(1.0, 2.0)) return dark;
    } else if (ab == 3 && pick > 0.6) {                    // leaf litter
        if (l.y == 1.0 && l.x <= 1.0) return vec3(0.290, 0.235, 0.188);
        if (l == vec2(2.0, 1.0)) return vec3(0.200, 0.161, 0.137);
    } else if (ab >= 1 && pick < 0.12) {                   // pebble
        if (l == vec2(1.0, 1.0) || l == vec2(2.0, 1.0)) return vec3(0.420, 0.430, 0.400);
        if (l == vec2(1.0, 2.0) || l == vec2(2.0, 2.0)) return dark;
    } else if (ab == 3 && pick < 0.2) {                    // tiny mushroom
        if (l == vec2(1.0, 0.0) || l == vec2(0.0, 0.0) || l == vec2(2.0, 0.0)) return vec3(0.690, 0.360, 0.330);
        if (l == vec2(1.0, 1.0)) return vec3(0.820, 0.780, 0.700);
        if (l == vec2(1.0, 2.0)) return dark;
    } else if (pick > 0.55) {                               // short tuft
        if (l == vec2(1.0, 0.0) || l == vec2(0.0, 1.0) || l == vec2(2.0, 1.0)) return lite;
        if (l == vec2(1.0, 1.0)) return dark;
    }
    return c;
}

// Recolours a pixel by its brightness onto a ramp, keeping the pattern (bricks, cracks) intact.
vec3 grade(vec3 c, vec3 lo, vec3 hi) {
    float l = dot(c, vec3(0.30, 0.59, 0.11));
    return mix(lo, hi, clamp((l - 0.08) / 0.42, 0.0, 1.0));
}

vec3 themed(vec3 c, int C, vec2 ip, vec2 p, bool edge, int theme) {
    if (theme == 3) {                                   // ice cave: blue ice walls, packed snow
        if (C == ROCK) return grade(c, vec3(0.11, 0.17, 0.28), vec3(0.52, 0.66, 0.80));
        if (C == DIRT || C == SAND) {
            vec3 s = grade(c, vec3(0.24, 0.29, 0.40), vec3(0.50, 0.56, 0.66));
            if (h21(floor(ip / 3.0)) > 0.992) s = vec3(0.70, 0.80, 0.90);   // glints of frost
            return s;
        }
        if (C == ICE) return c * vec3(0.52, 0.58, 0.66);   // the frozen lakes, kept dim so the lights don't wash them out
    } else if (theme == 4) {                            // pyramid: sandstone blocks
        if (C == WALL || C == ROCK) return grade(c, vec3(0.22, 0.14, 0.08), vec3(0.88, 0.70, 0.44));
        if (C == FLOOR) return grade(c, vec3(0.26, 0.18, 0.10), vec3(0.78, 0.62, 0.40));
        if (C == SAND) return c * vec3(1.12, 1.02, 0.84);
    } else if (theme == 5) {                            // magma forge: basalt, ash and lava
        if (C == ROCK) return grade(c, vec3(0.05, 0.04, 0.05), vec3(0.40, 0.30, 0.28));
        if (C == DIRT || C == SAND) {
            vec3 a = grade(c, vec3(0.09, 0.07, 0.07), vec3(0.34, 0.25, 0.22));
            float crack = abs(vnoise(p / 7.0 + 11.0) - 0.5);
            if (crack < 0.02 && vnoise(p / 40.0) > 0.5) a = mix(vec3(0.9, 0.3, 0.05), vec3(1.0, 0.65, 0.2), 0.5 + 0.5 * sin(TIME * 2.0 + p.x * 0.1));
            return a;
        }
        if (C == COBBLE) return grade(c, vec3(0.10, 0.08, 0.08), vec3(0.46, 0.40, 0.38));
        if (C == WATER || C == DEEP) {
            float n = vnoise(p / 14.0 + vec2(TIME * 0.25, TIME * 0.1)) * 0.7 + vnoise(p / 5.0 - TIME * 0.4) * 0.3;
            vec3 l = n > 0.62 ? vec3(1.0, 0.86, 0.35) : (n > 0.42 ? vec3(0.98, 0.52, 0.10) : vec3(0.78, 0.22, 0.05));
            if (n < 0.28) l = vec3(0.36, 0.10, 0.06);       // cooling crust
            if (edge) l = vec3(1.0, 0.70, 0.25);
            return l;
        }
    } else if (theme == 6) {                            // fungal grotto: violet rock, moss, toxic bog
        if (C == ROCK) return grade(c, vec3(0.09, 0.05, 0.13), vec3(0.46, 0.32, 0.52));
        if (C == DIRT || C == SAND) {
            vec3 m = grade(c, vec3(0.07, 0.11, 0.08), vec3(0.30, 0.42, 0.26));
            vec2 cell = floor(ip / 9.0);
            vec2 l = ip - cell * 9.0 - vec2(2.0 + floor(h21(cell) * 5.0), 2.0 + floor(h21(cell + 1.7) * 5.0));
            if (h21(cell + 4.4) > 0.8 && l.x >= 0.0 && l.x < 2.0 && l.y >= 0.0 && l.y < 2.0)
                m = vec3(0.45, 0.95, 0.85) * (0.75 + 0.25 * sin(TIME * 1.5 + cell.x));   // glowing spores
            return m;
        }
        if (C == WATER || C == DEEP) {
            vec3 b = vnoise(p / 12.0 + TIME * 0.1) > 0.55 ? vec3(0.34, 0.58, 0.16) : vec3(0.24, 0.44, 0.12);
            vec2 cell = floor(ip / 7.0);
            if (h21(cell + floor(TIME * 1.3 + h21(cell) * 4.0)) > 0.93 && ip - cell * 7.0 == vec2(3.0)) b = vec3(0.70, 0.95, 0.40);   // bubbles
            if (edge) b = vec3(0.16, 0.28, 0.08);
            return b;
        }
    } else if (theme == 7) {                            // clockwork vault: brass plates and iron grates
        if (C == WALL || C == ROCK) {
            vec3 b = grade(c, vec3(0.16, 0.10, 0.05), vec3(0.74, 0.54, 0.26));
            if (mod(ip.x, 8.0) == 2.0 && mod(ip.y, 8.0) == 2.0) b = vec3(0.95, 0.82, 0.52);   // rivets
            return b;
        }
        if (C == FLOOR) {
            vec3 g = grade(c, vec3(0.09, 0.09, 0.11), vec3(0.44, 0.42, 0.40));
            if (mod(ip.x, 4.0) == 0.0 || mod(ip.y, 4.0) == 0.0) g *= 0.6;
            return g;
        }
    } else if (theme == 8) {                            // haunted abbey: chequered marble, crimson carpet, grey stone
        if (C == WALL || C == ROCK) return grade(c, vec3(0.12, 0.12, 0.16), vec3(0.58, 0.58, 0.64));
        if (C == FLOOR) {
            bool dark = mod(floor(ip.x / 16.0) + floor(ip.y / 16.0), 2.0) > 0.5;
            vec3 a = dark ? vec3(0.15, 0.14, 0.18) : vec3(0.40, 0.38, 0.40);
            float l = dot(c, vec3(0.30, 0.59, 0.11));
            a *= 0.7 + l * 1.4;
            if (vnoise(p / 6.0 + 2.0) > 0.78 && !dark) a *= 0.88;   // veins
            return a;
        }
        if (C == DIRT) {
            vec3 r = grade(c, vec3(0.30, 0.04, 0.07), vec3(0.66, 0.14, 0.16));
            if (edge) r = vec3(0.78, 0.60, 0.28);              // gold trim
            return r;
        }
    } else if (theme == 9) {                            // fortress: pale dressed stone ramparts
        if (C == WALL) {
            vec3 st = grade(c, vec3(0.16, 0.15, 0.16), vec3(0.74, 0.70, 0.62));
            if (mod(ip.y, 6.0) == 0.0 || mod(ip.x + floor(ip.y / 6.0) * 5.0, 12.0) == 0.0) st *= 0.72;   // mortar
            return st;
        }
    }
    return c;
}

void fragment() {
    vec2 ip = floor(wpos);
    vec2 p = ip + 0.5;
    int C = layer_at(p);
    int U = layer_at(p + vec2(0.0, -1.0)), D = layer_at(p + vec2(0.0, 1.0));
    int Wl = layer_at(p + vec2(-1.0, 0.0)), El = layer_at(p + vec2(1.0, 0.0));
    if (U == D && U != C) C = U;            // no lone pixels or 1px slivers
    else if (Wl == El && Wl != C) C = Wl;
    bool edge = U < C || D < C || Wl < C || El < C;
    bool shaded = U > C || layer_at(p + vec2(0.0, -2.0)) > C;   // drop shadow below a higher terrain
    vec3 c;

    if (C == GRASS) {
        c = grass(ip, grass_band(p));
        if (edge) c = grass_tone(grass_band(p)) * 0.72;
        else if (shaded) c *= 0.78;
        c *= patch_tint(ip);
    } else if (C == SAND) {
        c = vnoise(p / 16.0) > 0.58 ? vec3(0.620, 0.580, 0.463) : vec3(0.573, 0.533, 0.427);
        vec2 cell = floor(ip / vec2(12.0, 6.0));
        vec2 l = ip - cell * vec2(12.0, 6.0) - vec2(floor(h21(cell) * 7.0), floor(h21(cell + 3.0) * 4.0));
        if (h21(cell + 9.0) > 0.55 && l.y == 0.0 && l.x >= 0.0 && l.x < 4.0) c = vec3(0.522, 0.486, 0.392);
        bool wet = !is_land(layer_at(p + vec2(0.0, 2.0))) || !is_land(layer_at(p + vec2(0.0, -2.0))) ||
                   !is_land(layer_at(p + vec2(2.0, 0.0))) || !is_land(layer_at(p + vec2(-2.0, 0.0)));
        if (wet) c = vec3(0.471, 0.443, 0.373);
        if (edge) c = vec3(0.400, 0.380, 0.329);
        else if (shaded) c *= 0.8;
    } else if (C == WATER || C == DEEP) {
        bool deep = C == DEEP;
        c = deep ? vec3(0.137, 0.243, 0.349) : vec3(0.165, 0.298, 0.404);
        if (!deep && vnoise(p / 40.0 + 3.0) > 0.62) c = vec3(0.180, 0.322, 0.427);
        bool land1 = is_land(U) || is_land(D) || is_land(Wl) || is_land(El);
        bool land2 = is_land(layer_at(p + vec2(0.0, 2.0))) || is_land(layer_at(p + vec2(0.0, -2.0))) ||
                     is_land(layer_at(p + vec2(2.0, 0.0))) || is_land(layer_at(p + vec2(-2.0, 0.0)));
        bool land4 = !land2 && (is_land(layer_at(p + vec2(0.0, 4.0))) || is_land(layer_at(p + vec2(0.0, -4.0))) ||
                     is_land(layer_at(p + vec2(4.0, 0.0))) || is_land(layer_at(p + vec2(-4.0, 0.0))));
        // Foam breathes in and out by one pixel; whole stretches of coast move together.
        bool wide = fract(TIME * 0.35 + vnoise(p / 48.0) * 2.0) < 0.5;
        if (land1 || (land2 && wide)) c = vec3(0.604, 0.722, 0.769);
        else if (land2 || land4) c = vec3(0.220, 0.388, 0.506);
        else if (!deep && U == DEEP) c = vec3(0.149, 0.271, 0.373);
        else if (fract((ip.y + floor(sin(ip.x * 0.09 + TIME * 0.8) * 2.0 + sin(ip.x * 0.023 - TIME * 0.3) * 3.0)) / 11.0) < 0.091
                 && vnoise(ip / 18.0 + vec2(TIME * 0.15, 0.0)) > 0.55) {
            c = deep ? vec3(0.176, 0.298, 0.404) : vec3(0.243, 0.408, 0.522);   // rolling swell lines
        }
        else {
            vec2 cell = floor(ip / vec2(14.0, 9.0));
            vec2 l = ip - cell * vec2(14.0, 9.0) - vec2(2.0 + floor(h21(cell) * 8.0), 2.0 + floor(h21(cell + 1.3) * 5.0));
            float on = h21(cell + floor(TIME * 0.7 + h21(cell + 4.0) * 5.0) * 3.1);
            if (on > 0.88 && l.y == 0.0 && l.x >= 0.0 && l.x < 3.0) c = deep ? vec3(0.247, 0.388, 0.502) : vec3(0.420, 0.580, 0.690);
        }
    } else if (C == ICE) {
        // Frozen water: pale ice with soft blue patches, hairline cracks and a diagonal shine.
        c = vnoise(p / 20.0 + 9.0) > 0.55 ? vec3(0.560, 0.740, 0.860) : vec3(0.640, 0.800, 0.900);
        float crack = abs(vnoise(p / 9.0 + 3.0) - 0.5);
        if (crack < 0.018) c = vec3(0.420, 0.600, 0.740);
        float shine = mod(ip.x + ip.y, 37.0);
        if (shine < 2.0 && vnoise(p / 30.0) > 0.45) c = vec3(0.880, 0.950, 1.000);
        if (edge) c = vec3(0.340, 0.480, 0.600);
        else if (shaded) c *= 0.85;
    } else if (C == DIRT) {
        c = vnoise(p / 14.0) > 0.56 ? vec3(0.361, 0.282, 0.224) : vec3(0.322, 0.247, 0.204);
        vec2 cell = floor(ip / vec2(8.0, 7.0));
        vec2 l = ip - cell * vec2(8.0, 7.0) - vec2(1.0 + floor(h21(cell) * 5.0), 1.0 + floor(h21(cell + 2.0) * 4.0));
        if (h21(cell + 5.0) > 0.72 && l.x >= 0.0 && l.x < 2.0) {
            if (l.y == 0.0) c = vec3(0.490, 0.416, 0.345);
            else if (l.y == 1.0) c = vec3(0.243, 0.188, 0.161);
        }
        if (edge) c = vec3(0.243, 0.188, 0.161);
        else if (shaded) c *= 0.8;
        c *= mix(vec3(1.0), patch_tint(ip), 0.5);
    } else if (C == COBBLE) {
        float row = floor(ip.y / 5.0);
        float shift = mod(row, 2.0) * 3.0;
        vec2 cell = vec2(floor((ip.x + shift) / 6.0), row);
        vec2 l = vec2(mod(ip.x + shift, 6.0), mod(ip.y, 5.0));
        float hc = h21(cell * 1.3 + 5.0);
        c = hc < 0.33 ? vec3(0.353, 0.333, 0.388) : (hc < 0.66 ? vec3(0.392, 0.373, 0.431) : vec3(0.431, 0.412, 0.467));
        if (l.y == 1.0 && l.x > 0.0) c *= 1.1;
        if (l.x == 0.0 || l.y == 0.0) c = vec3(0.208, 0.192, 0.235);
        if (edge) c = vec3(0.180, 0.165, 0.208);
        else if (shaded) c *= 0.8;
    } else if (C == ROCK) {
        int k = 0;
        for (int j = 1; j <= 9; j++) {
            if (layer_at(p + vec2(0.0, float(j))) < ROCK) { k = j; break; }
        }
        if (k > 0) {                                                // south cliff face
            float col = h21(vec2(floor((ip.x + floor(vnoise(vec2(ip.x / 5.0, 2.0)) * 2.0)) / 3.0), 1.0));
            c = col > 0.5 ? vec3(0.212, 0.196, 0.259) : vec3(0.180, 0.165, 0.220);
            if (k == 9) c = vec3(0.486, 0.459, 0.565);              // lit lip of the cliff
            else if (k == 5) c = vec3(0.149, 0.137, 0.188);         // ledge line
            else if (k <= 2) c = vec3(0.129, 0.118, 0.161);
        } else {
            c = vnoise(p / 12.0) > 0.6 ? vec3(0.392, 0.369, 0.459) : vec3(0.333, 0.314, 0.396);
            vec2 cell = floor(ip / vec2(11.0, 9.0));
            vec2 l = ip - cell * vec2(11.0, 9.0) - vec2(1.0 + floor(h21(cell) * 6.0), 1.0 + floor(h21(cell + 2.0) * 5.0));
            if (h21(cell + 8.0) > 0.65 && (l == vec2(0.0) || l == vec2(1.0, 0.0) || l == vec2(1.0, 1.0) || l == vec2(2.0, 1.0)))
                c = vec3(0.180, 0.169, 0.220);
            if (U < ROCK) c = vec3(0.486, 0.459, 0.565);            // lit rim
            else if (edge) c = vec3(0.235, 0.220, 0.290);
        }
    } else if (C == FLOOR) {
        float row = floor(ip.y / 8.0);
        float shift = mod(row, 2.0) * 4.0;
        vec2 cell = vec2(floor((ip.x + shift) / 8.0), row);
        vec2 l = vec2(mod(ip.x + shift, 8.0), mod(ip.y, 8.0));
        float hc = h21(cell * 2.1 + 3.0);
        c = hc < 0.5 ? vec3(0.220, 0.196, 0.267) : vec3(0.255, 0.227, 0.306);
        if (l.y == 1.0 && l.x > 0.0) c *= 1.12;
        if (l.x == 0.0 || l.y == 0.0) c = vec3(0.114, 0.094, 0.149);
        int k = 0;
        for (int j = 1; j <= 4; j++) {
            if (layer_at(p + vec2(0.0, -float(j))) > FLOOR) { k = j; break; }
        }
        if (k > 0) c *= k <= 2 ? 0.5 : 0.7;                         // shadow under the wall
        else if (edge) c *= 0.7;
    } else {                                                        // crypt wall
        int k = 0;
        for (int j = 1; j <= 9; j++) {
            if (layer_at(p + vec2(0.0, float(j))) < WALL) { k = j; break; }
        }
        // Wall tops: dark slabs with faint seams, so the dungeon's shape still reads in the gloom.
        c = vnoise(p / 10.0) > 0.55 ? vec3(0.150, 0.128, 0.196) : vec3(0.127, 0.108, 0.168);
        if (mod(ip.x, 16.0) == 0.0 || mod(ip.y, 16.0) == 0.0) c = vec3(0.098, 0.082, 0.129);
        if (k > 0) {                                                // brick face toward the floor
            float ly = 9.0 - float(k);
            float brow = floor(ly / 4.0);
            float shift = mod(brow, 2.0) * 4.0;
            vec2 l = vec2(mod(ip.x + shift, 8.0), mod(ly, 4.0));
            float hc = h21(vec2(floor((ip.x + shift) / 8.0), brow + floor(ip.y / 16.0) * 7.0));
            c = hc < 0.5 ? vec3(0.239, 0.208, 0.286) : vec3(0.278, 0.243, 0.333);
            if (l.x == 0.0 || l.y == 0.0) c = vec3(0.149, 0.122, 0.192);
            if (k == 9) c = vec3(0.416, 0.373, 0.486);
            if (k == 1) c = vec3(0.110, 0.090, 0.145);
        } else if (edge) c = vec3(0.188, 0.161, 0.235);
    }
    int th = theme_at(p);
    if (th >= 3) c = themed(c, C, ip, p, edge, th);
    COLOR = vec4(c, 1.0);
}
";
}
