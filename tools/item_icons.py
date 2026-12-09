"""
Item icons: flat cel-shaded pixel art.

What defines the look:
  * a solid warm dark-brown outline (OUT) around every silhouette and between the major parts
  * flat cel shading, 3-4 tones per material plus a bright highlight, light from the top-left
  * saturated, clean colour blocks, cream/parchment highlights, no noise or dithering
  * chunky silhouettes: staffs on the diagonal, masks face-on, books in 3/4 view, robes hung up

Every icon is built on a 32x32 grid from boolean masks (ellipses, polygons, thick lines). Each part is
painted with a 5-tone ramp [deep, shade, base, light, shine]: the tone comes from where the pixel sits
between the part's lit (top-left) and shadowed (bottom-right) edges. A part drawn with sep=True gets an
outline wherever it overlaps what is already painted; the whole icon gets an outer outline at the end.

Interface used by gen_items.py: DRAW[slot](params) -> 32x32 RGBA image, dress(img, rarity, seed),
hexc, hsv; plus potion_icons() for the potion slot (assets/sprites/potion_icons.png).
"""
import colorsys
import math
import random

import numpy as np
from PIL import Image, ImageDraw

S = 32
OUT = (43, 29, 24, 255)          # #2b1d18, the outline
HOLE = (30, 18, 22, 255)         # inside eye holes and mouths, a touch deeper than the outline


def hexc(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def hsv(h, s, v, a=255):
    r, g, b = colorsys.hsv_to_rgb(h % 1.0, max(0.0, min(1.0, s)), max(0.0, min(1.0, v)))
    return (int(r * 255), int(g * 255), int(b * 255), a)


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3)) + (255,)


def rp(*hexes):
    return [hexc(h) for h in hexes]


# ----------------------------------------------------------------------------------------------- palettes
# [deep, shade, base, light, shine]; shadows lean purple/red, lights lean warm.
P = {
    "bone": rp("6e4e44", "a8846c", "d8c09c", "f0e2c0", "fffbea"),
    "parch": rp("8a6a52", "bfa07c", "e6d2aa", "f6ead0", "fffdf2"),
    "gold": rp("6e3420", "b0602a", "e09a34", "f6cf5c", "fff3b4"),
    "copper": rp("5c2620", "94442c", "c66e40", "e69c62", "f8d2a0"),
    "iron": rp("3a3048", "5e566e", "8a8498", "b6b2c4", "e6e6f0"),
    "silver": rp("4a4462", "7a7896", "aeaecc", "dcdcee", "ffffff"),
    "steel": rp("34405a", "58708e", "8aa6c0", "c2d8e6", "f4ffff"),
    "wood": rp("4a2620", "74402a", "a0623a", "c48a50", "e2b476"),
    "darkwood": rp("2e1820", "4c2826", "6c3c30", "8e5840", "b47c58"),
    "bloodwood": rp("3a1220", "681e28", "94302e", "ba4c3a", "de7c5a"),
    "obsidian": rp("1e1630", "302448", "463866", "665690", "a294d0"),
    "black": rp("261d30", "3a2f48", "514662", "6e6584", "a69ebc"),
    "purple": rp("2c1848", "4a2876", "7044a8", "9a6cd2", "caa4f2"),
    "crimson": rp("3c1020", "6c1a2a", "a02a34", "cc4a40", "f08a68"),
    "red": rp("3c1020", "6c1a2a", "a02a34", "cc4a40", "f08a68"),
    "midnight": rp("161838", "222a64", "324598", "4a68c4", "8eaaee"),
    "blue": rp("1a1a54", "2a3a9c", "3c6ce0", "6aa2ff", "d2e8ff"),
    "green": rp("18302a", "26503a", "3a7646", "5c9e58", "9cca7a"),
    "toxic": rp("24501c", "449424", "7cd43a", "b6f064", "ecffb4"),
    "cyan": rp("0e3646", "18687a", "26a8b0", "68e2d6", "d4fff4"),
    "amber": rp("5a2810", "a04e1a", "e88e2a", "ffc450", "fff0b0"),
    "rgem": rp("4a0e1c", "8a1a28", "d0303c", "f2666a", "ffc4bc"),
    "pgem": rp("26104e", "4e24a0", "7c4ae0", "ae86ff", "eedcff"),
    "bgem": rp("161a5a", "2632a8", "3c64e4", "74a4ff", "dcecff"),
    "ggem": rp("143c1c", "247a2c", "44b844", "8ae66a", "e0ffc4"),
    "moth": rp("3a2e3c", "5e5058", "877a76", "ada190", "d6caae"),
    "soil": rp("2e1c1c", "4c3026", "6c4832", "8e6646", "b28a62"),
    "sack": rp("4a3024", "7a5634", "a8824c", "caa666", "e8cc8e"),
    "white": rp("5c4c5c", "948496", "cec4c8", "ece6e2", "fffaf2"),
    "grey": rp("3a3244", "5e5668", "868090", "aca8b4", "d6d2dc"),
    "brown": rp("3e2420", "64392a", "8c5a3a", "b07e52", "d4a674"),
    "jade": rp("183830", "285e4e", "3c886c", "62b28c", "aee6c2"),
    "pumpkin": rp("5c1e10", "a03c16", "e06a1e", "f8982e", "ffd070"),
    "pink": rp("5a1e40", "a03a70", "e06aa0", "f8a0c8", "ffe2f0"),
    "pearl": rp("6a5a74", "a49ab4", "dcd6e6", "f2eef6", "ffffff"),
    "void": rp("120a20", "24123e", "3e1c66", "6a3aa4", "c4a2ff"),
    "flame": rp("7a2410", "d0501a", "f89a2a", "ffd25a", "fff6c8"),
    "wax": rp("8a6a5a", "c8ac90", "eedcc0", "fbf0dc", "ffffff"),
    "clay": rp("5a2a1e", "8e4a2e", "b86e42", "d8955e", "f2c08a"),
    "leather": rp("3a2018", "5e3424", "80502e", "a46e40", "c89460"),
    "porcelain": rp("6a5a6c", "a69aa8", "dcd4d8", "f2eeec", "ffffff"),
    "skin": rp("6a3a34", "a6645a", "d8977e", "f0bc9c", "ffe2cc"),
    "sea": rp("143434", "1e5450", "2e7a6c", "4ea68c", "94d6b4"),
}


def _punch(ramp, k=1.14):
    """a little more saturation on the coloured ramps, like the reference sheet"""
    out = []
    for r, g, b, al in ramp:
        h, sa, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        if sa > 0.18:
            sa = min(1.0, sa * k)
        out.append(hsv(h, sa, v, al))
    return out


P = {k: _punch(v) for k, v in P.items()}
# param names that are not palette names
ALIAS = {"blood": "rgem", "white": "white", "void": "void", "rainbow": "gold"}
GEMS = {"green": "ggem", "red": "rgem", "blue": "bgem", "purple": "pgem", "cyan": "cyan", "amber": "amber",
        "toxic": "toxic", "blood": "rgem", "white": "pearl", "void": "void"}
GLOW = {"green": "7cff6b", "red": "ff4a4a", "blue": "6aa8ff", "purple": "c58bff", "cyan": "6af0ff",
        "amber": "ffb347", "toxic": "b6ff4a", "white": "ffffff", "void": "c58bff", "none": None}


def pal(name, default="iron"):
    if name is None:
        name = default
    name = ALIAS.get(name, name) if name not in P else name
    return P.get(name, P[default])


def gem(name):
    return P[GEMS.get(name, "pgem")]


# ----------------------------------------------------------------------------------------------- shapes
_Y, _X = np.mgrid[0:S, 0:S].astype(float) + 0.5


def ell(cx, cy, rx, ry=None):
    ry = rx if ry is None else ry
    m = ((_X - cx) / rx) ** 2 + ((_Y - cy) / ry) ** 2 <= 1.0
    if rx >= 3 and ry >= 3:
        # drop the lone one-pixel nubs at the four extremes
        n = shift(m, 1, 0).astype(int) + shift(m, -1, 0) + shift(m, 0, 1) + shift(m, 0, -1)
        m &= n >= 2
    return m


def poly(pts):
    im = Image.new("1", (S, S), 0)
    ImageDraw.Draw(im).polygon([tuple(p) for p in pts], fill=1, outline=1)
    return np.array(im, dtype=bool)


def box(x0, y0, x1, y1):
    """inclusive pixel box"""
    return (_X >= x0) & (_X < x1 + 1) & (_Y >= y0) & (_Y < y1 + 1)


def seg(x0, y0, x1, y1, r):
    dx, dy = x1 - x0, y1 - y0
    L = dx * dx + dy * dy or 1e-9
    t = np.clip(((_X - x0) * dx + (_Y - y0) * dy) / L, 0, 1)
    return (_X - (x0 + t * dx)) ** 2 + (_Y - (y0 + t * dy)) ** 2 <= r * r


def path(pts, r):
    m = np.zeros((S, S), bool)
    for a, b in zip(pts, pts[1:]):
        m |= seg(a[0], a[1], b[0], b[1], r)
    return m


def ring(cx, cy, r0, r1, ry0=None, ry1=None):
    return ell(cx, cy, r1, ry1 if ry1 else r1) & ~ell(cx, cy, r0, ry0 if ry0 else r0)


def pixels(*pts):
    m = np.zeros((S, S), bool)
    for x, y in pts:
        if 0 <= x < S and 0 <= y < S:
            m[y, x] = True
    return m


def shift(m, dx, dy):
    """r[y, x] = m[y + dy, x + dx]"""
    r = np.zeros_like(m)
    h, w = m.shape
    ys, yd = (slice(dy, h), slice(0, h - dy)) if dy >= 0 else (slice(0, h + dy), slice(-dy, h))
    xs, xd = (slice(dx, w), slice(0, w - dx)) if dx >= 0 else (slice(0, w + dx), slice(-dx, w))
    r[yd, xd] = m[ys, xs]
    return r


def grow(m, diag=False):
    g = m | shift(m, 1, 0) | shift(m, -1, 0) | shift(m, 0, 1) | shift(m, 0, -1)
    if diag:
        g |= shift(m, 1, 1) | shift(m, -1, -1) | shift(m, 1, -1) | shift(m, -1, 1)
    return g


def shrink(m):
    return m & shift(m, 1, 0) & shift(m, -1, 0) & shift(m, 0, 1) & shift(m, 0, -1)


def flipx(m):
    return m[:, ::-1]


def _depth(m, dx, dy, n=24):
    d = np.full(m.shape, n, int)
    found = ~m
    for k in range(1, n + 1):
        inside = shift(m, int(round(k * dx)), int(round(k * dy)))
        hit = ~inside & ~found
        d[hit] = k
        found |= hit
        if found.all():
            break
    return d


# ----------------------------------------------------------------------------------------------- canvas
class Canvas:
    def __init__(self):
        self.a = np.zeros((S, S, 4), np.uint8)

    @property
    def filled(self):
        return self.a[..., 3] > 0

    def fill(self, m, c):
        self.a[m] = c

    def sep(self, m, diag=False):
        """outline where m borders what is already painted"""
        edge = grow(m, diag) & ~m & self.filled
        self.a[edge] = OUT

    def part(self, m, ramp, sep=True, style="round", light=(0.55, 0.85), bands=(0.2, 0.42, 0.78), shine=True,
             diag=False):
        """paint mask m with a cel-shaded ramp. style: round (form shading), flat (rims only), soft (no deep)"""
        if not m.any():
            return
        if sep:
            self.sep(m, diag)
        lx, ly = light
        a = _depth(m, lx, ly)          # steps to the shadowed edge
        b = _depth(m, -lx, -ly)        # steps to the lit edge
        t = b / (a + b)                # 0 at lit edge .. 1 at shadow edge
        tone = np.full(m.shape, 2)
        if style == "flat":
            tone[a <= 1] = 1
            tone[b <= 1] = 3
        else:
            d0, d1, d2 = bands
            tone[t >= 1 - d1] = 1
            tone[(t >= 1 - d0) | (a <= 1)] = 1 if style == "soft" else 0
            tone[(a <= 1) & (style != "soft")] = 0
            tone[(t <= 1 - d2) & (a > 1)] = 3
            if shine:
                # the brightest pixels: a short run along the lit edge near the top-left
                hot = (b <= 1) & (t < 0.3) & (a >= 3)
                tone[hot] = 4
        for k in range(5):
            sel = m & (tone == k)
            self.a[sel] = ramp[k]

    def px(self, x, y, c):
        if 0 <= x < S and 0 <= y < S:
            self.a[y, x] = c

    def line(self, pts, c, w=1):
        im = Image.fromarray(self.a, "RGBA")
        ImageDraw.Draw(im).line([tuple(p) for p in pts], fill=c, width=w)
        self.a = np.array(im)

    def outline(self, diag=False):
        edge = grow(self.filled, diag) & ~self.filled
        self.a[edge] = OUT

    def img(self, outline=True):
        if outline:
            self.outline()
        return Image.fromarray(self.a.copy(), "RGBA").copy()


def sparkle(c, x, y, col, big=False):
    c.px(x, y, hexc("ffffff"))
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        c.px(x + dx, y + dy, col)
    if big:
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            c.px(x + dx, y + dy, col[:3] + (150,))


def gem_at(c, cx, cy, r, ramp, ry=None, sep=True):
    """a round cabochon with a two-pixel glint"""
    m = ell(cx, cy, r, ry if ry else r)
    c.part(m, ramp, sep=sep, bands=(0.25, 0.5, 0.8), shine=False)
    gx, gy = int(math.floor(cx - r * 0.4)), int(math.floor(cy - (ry or r) * 0.4))
    if r >= 1.6:
        c.px(gx, gy, ramp[4])
    if r >= 2.6:
        c.px(gx + 1, gy, ramp[4])
        c.px(gx, gy + 1, ramp[3])
    return m


def rot(pts, cx, cy, deg):
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)
    return [(cx + (x - cx) * ca - (y - cy) * sa, cy + (x - cx) * sa + (y - cy) * ca) for x, y in pts]


def along(x0, y0, x1, y1, t0, t1, r):
    """the part of a thick segment between fractions t0..t1 of its length (for wraps and collars)"""
    dx, dy = x1 - x0, y1 - y0
    L = dx * dx + dy * dy
    t = ((_X - x0) * dx + (_Y - y0) * dy) / L
    return seg(x0, y0, x1, y1, r) & (t >= t0) & (t <= t1)


# ----------------------------------------------------------------------------------------------- skulls
def skull(c, cx, cy, w, mat, eye=None, jaw=True, sep=True, cracks=False):
    """a front-facing skull about w px wide, centred on the cranium"""
    rx = w / 2.0
    ry = rx * 0.9
    m = ell(cx, cy, rx, ry)
    if jaw:
        jw = rx * 0.62
        m |= box(int(round(cx - jw)), int(cy + ry * 0.35), int(round(cx + jw)) - 1, int(cy + ry * 1.1))
        m |= ell(cx - rx * 0.5, cy + ry * 0.45, rx * 0.42, ry * 0.42) | ell(cx + rx * 0.5, cy + ry * 0.45, rx * 0.42, ry * 0.42)
    c.part(m, mat, sep=sep)
    # eye sockets
    ex = max(1.5, rx * 0.42)
    ew, eh = max(1.2, rx * 0.3), max(1.2, ry * 0.32)
    ey = cy + ry * 0.12
    for sx in (-1, 1):
        sock = ell(cx + sx * ex, ey, ew, eh)
        c.fill(sock, HOLE)
        if eye:
            g = hexc(eye)
            px_ = int(math.floor(cx + sx * ex))
            c.px(px_, int(math.floor(ey)), g)
            if w >= 11:
                c.px(px_ - 1 if sx < 0 else px_, int(math.floor(ey)) - 1, mix(g, (255, 255, 255), 0.6))
    # nose
    nx, ny = int(math.floor(cx)), int(math.floor(cy + ry * 0.55))
    c.px(nx, ny, HOLE)
    if w >= 10:
        c.px(nx - 1, ny, HOLE) if (w % 2 == 0) else None
        c.px(nx, ny - 1, mat[1])
    if jaw:
        ty = int(cy + ry * 0.95)
        for x in range(int(round(cx - rx * 0.5)), int(round(cx + rx * 0.5)) + 1):
            if (x - int(cx)) % 2 == 0:
                c.px(x, ty, OUT)
    if cracks:
        c.line([(cx + rx * 0.3, cy - ry * 0.95), (cx + rx * 0.15, cy - ry * 0.55), (cx + rx * 0.4, cy - ry * 0.3)], OUT)
    return m


# ----------------------------------------------------------------------------------------------- staffs
SB = (3.5, 28.5)       # bottom end of every staff


def shaft(c, p, top, bot=SB, r=1.5, wraps_at=(0.38, 0.62)):
    sm = pal(p.get("shaft"), "wood")
    x0, y0 = bot
    x1, y1 = top
    m = seg(x0, y0, x1, y1, r)
    c.part(m, sm, sep=False, light=(0.7, 0.7), bands=(0.25, 0.45, 0.72))
    if p.get("shaft") in ("wood", "darkwood", "bloodwood"):
        # bark knots
        for t in (0.3, 0.72):
            kx, ky = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            c.px(int(kx + 0.6), int(ky + 0.6), sm[0])
    if p.get("shaft") == "bone":
        for k in (bot, top):
            pass
    w = p.get("wraps")
    if w:
        wm = pal({"sack": "sack", "white": "white"}.get(w, w), "brown")
        t0, t1 = wraps_at
        n = 3
        for i in range(n):
            a = t0 + (t1 - t0) * i / n
            band = along(x0, y0, x1, y1, a, a + (t1 - t0) / n * 0.62, r + 0.45)
            c.part(band, wm, sep=True, light=(0.7, 0.7), bands=(0.3, 0.5, 0.7), shine=False)
    # butt cap
    mt = pal(p.get("metal"), "iron")
    cap = along(x0, y0, x1, y1, -0.1, 0.07, r + 0.5)
    c.part(cap, mt, sep=True, light=(0.7, 0.7), shine=False)
    return m


def collar(c, p, at, r=2.3, metal=None):
    mt = metal or pal(p.get("metal"), "iron")
    x, y = at
    m = seg(x - 1.3, y + 1.3, x + 1.3, y - 1.3, r)
    c.part(m, mt, sep=True, light=(0.6, 0.8))
    return m


def staff_head(c, p, head):
    mt = pal(p.get("metal"), "iron")
    gm = gem(p.get("gem", "purple"))
    sm = pal(p.get("shaft"), "wood")

    if head == "knob" and p.get("shaft") == "bone":
        # a whole femur: knobbly ends top and bottom
        shaft(c, p, (21, 11), bot=(6, 26), r=1.7)
        for (cx, cy), d in (((23.0, 9.0), 1), ((5.0, 27.5), -1)):
            m = ell(cx - 2.2 * d, cy - 1.4 * d, 2.6) | ell(cx + 1.0 * d, cy + 1.6 * d, 2.6) | ell(cx, cy, 2.5)
            c.part(m, P["bone"], sep=True)
        # rust stains
        c.px(13, 17, hexc("8e3a2a")); c.px(14, 17, hexc("a8503a")); c.px(10, 22, hexc("8e3a2a"))
        return

    if head == "knob":
        # a crooked branch: kinked shaft, gnarled top and a stubborn leaf
        pts = [(4, 28), (9, 23), (9.5, 19), (14, 15), (18, 13), (20.5, 8.5)]
        m = path(pts, 1.6)
        c.part(m, sm, sep=False, light=(0.7, 0.7))
        knob = ell(21.5, 7.5, 3.4, 3.0)
        c.part(knob, sm, sep=True)
        c.px(21, 7, sm[0]); c.px(22, 8, sm[0])
        twig = path([(18, 13), (23, 14), (25.5, 12.5)], 0.8)
        c.part(twig, sm, sep=True, style="flat")
        leaf = poly([(25, 12), (28.5, 9), (29.5, 11), (27, 14)])
        c.part(leaf, P["green"], sep=True, style="flat")
        c.px(27, 11, P["green"][4])
        cap = seg(3.5, 28.5, 5, 27, 2.0)
        c.part(cap, mt, sep=True, shine=False)
        return

    if head == "shovel":
        shaft(c, p, (17, 15))
        cx, cy = 22.5, 9.5
        blade = rot([(-4.5, -6), (4.5, -6), (5, 3), (0, 7.5), (-5, 3)], 0, 0, 45)
        blade = [(cx + x, cy + y) for x, y in blade]
        # the broken corner: bite out a jagged chunk
        bm = poly(blade) & ~poly([(24, 0), (32, 0), (32, 9), (29, 7), (27, 8), (26, 4)])
        c.part(bm, P["iron"], sep=True, light=(0.6, 0.8))
        # socket and rivets
        sock = seg(16.5, 15.5, 19.5, 12.5, 2.0)
        c.part(sock, P["iron"], sep=True)
        c.px(18, 13, OUT); c.px(25, 7, P["iron"][4]); c.px(24, 8, P["iron"][3])
        # crack and dirt on the blade
        c.line([(27, 9), (25, 11), (25, 13)], OUT)
        c.px(21, 15, hexc("6c4832")); c.px(20, 14, hexc("6c4832")); c.px(22, 16, hexc("4c3026"))
        return

    if head == "candle":
        shaft(c, p, (17, 15))
        dish = ell(20, 14.5, 7, 2.6)
        c.part(dish, mt, sep=True, light=(0.4, 0.9))
        wax = box(16, 7, 23, 13)
        c.part(wax, P["wax"], sep=True, light=(0.9, 0.4))
        drip = box(16, 11, 16, 15) | box(23, 10, 23, 13) | box(20, 13, 20, 15)
        c.part(drip, P["wax"], sep=False, style="flat")
        c.px(19, 6, OUT); c.px(19, 5, OUT)
        flame = poly([(19.5, -0.5), (23, 3.5), (22, 6), (17.5, 6), (16.5, 3.5)])
        c.part(flame, P["flame"], sep=True, bands=(0.1, 0.3, 0.6))
        c.fill(box(19, 3, 20, 4), P["flame"][4])
        return

    if head in ("ember", "flame"):
        shaft(c, p, (17, 15))
        collar(c, p, (17.5, 14.5))
        hot = P["amber"] if head == "ember" else P["toxic"]
        # claw prongs gripping the orb
        if head == "flame":
            fl = poly([(25, -0.5), (26, 3), (29.5, 6), (30.5, 11), (27.5, 15.5), (21.5, 16), (17, 12.5), (17, 7.5), (19.5, 4), (21, 7), (22.5, 2.5)])
            c.part(fl, hot, sep=True, bands=(0.15, 0.35, 0.7))
            core = poly([(24, 5), (27, 9.5), (26.5, 13.5), (22.5, 14), (20.5, 11.5), (22, 8.5)])
            c.fill(core, hot[4])
            c.fill(core & ~shrink(core), hot[3])
            for pts in ([(18.5, 14), (16.5, 9), (18, 4.5)], [(19.5, 15), (25, 16.5), (29.5, 13)], [(18.5, 14), (21.5, 10.5), (23, 6.5)]):
                c.part(path(pts, 0.8), mt, sep=True, style="flat")
            return
        orb = ell(23, 9, 5.8)
        c.part(orb, hot, sep=True, bands=(0.18, 0.4, 0.75))
        if True:
            c.px(20, 7, hot[4]); c.px(21, 7, hot[4]); c.px(20, 8, hot[3])
            for fx, fy in ((21, 2.5), (27, 4)):
                c.part(poly([(fx, fy - 2), (fx + 1.5, fy + 1), (fx - 1, fy + 1.5)]), P["flame"], sep=True, style="flat")
        for pts in ([(18, 13.5), (16.5, 9), (18, 4.5)], [(19.5, 15), (24.5, 16), (28.5, 13)]):
            c.part(path(pts, 0.8), mt, sep=True, style="flat")
        return

    if head == "skull":
        sk = pal(p.get("skullmat", "bone"), "bone")
        crowned = p.get("skullmat") == "gold"
        shaft(c, p, (15.5, 16.5))
        collar(c, p, (15.5, 16.5), r=2.2)
        if crowned:
            spikes = poly([(16, 6), (17, 1), (19.5, 4), (22, 0.5), (24.5, 4), (27, 1), (28, 6)])
            c.part(spikes, P["gold"], sep=False, style="flat")
        skull(c, 22, 11 if crowned else 9.5, 15, sk, eye=GLOW.get(p.get("gem", "green")))
        if crowned:
            band = box(16, 4, 28, 5) & ~box(16, 4, 16, 4) & ~box(28, 4, 28, 4)
            c.part(band, P["gold"], sep=True, style="flat")
            gem_at(c, 22, 4.5, 1.3, gem(p.get("gem")), sep=True)
        return

    if head == "twinskull":
        shaft(c, p, (15, 17))
        fork = path([(15, 17), (13, 12), (12.5, 9)], 1.1) | path([(15, 17), (20, 15.5), (22.5, 14)], 1.1)
        c.part(fork, mt, sep=True)
        collar(c, p, (15, 17), r=2.2)
        skull(c, 11.5, 6.5, 9, P["bone"], eye=GLOW.get(p.get("gem")))
        skull(c, 24.5, 9.5, 10, P["bone"], eye=GLOW.get(p.get("gem")))
        return

    if head == "eye":
        shaft(c, p, (17, 15))
        collar(c, p, (17, 15))
        for pts in ([(17.5, 14), (16, 9), (17.5, 5)], [(18.5, 15), (23, 16.5), (27, 14.5)]):
            c.part(path(pts, 0.9), mt, sep=True, style="flat")
        ball = ell(23, 9.5, 6.8)
        c.part(ball, P["bone"], sep=True, bands=(0.15, 0.35, 0.8))
        iris = ell(22, 10.5, 3.3)
        c.part(iris, gm, sep=True, bands=(0.2, 0.4, 0.75), shine=False)
        c.fill(ell(22, 10.5, 1.5), HOLE)
        c.px(20, 9, hexc("ffffff")); c.px(21, 9, hexc("ffffff"))
        # veins
        for x, y in ((27, 7), (28, 8), (27, 13), (26, 14), (24, 4), (18, 6)):
            c.px(x, y, hexc("c0404a"))
        for pts in ([(16.5, 5.5), (18, 4.5)], [(26.5, 15), (27.5, 13.5)]):
            pass
        return

    if head == "ribs":
        shaft(c, p, (17, 15))
        collar(c, p, (17, 15), metal=P["bone"])
        gem_at(c, 23, 9, 4.0, gm)
        for pts in ([(17, 13), (15.5, 8), (18, 3), (22, 1.5)],
                    [(18.5, 14.5), (24, 16.5), (29, 13.5), (30, 9.5)],
                    [(18, 13), (18.5, 7.5), (23, 3.5), (27, 3.5)],
                    [(19, 14), (25, 14), (28, 9.5), (28, 5.5)]):
            c.part(path(pts, 0.9), P["bone"], sep=True, style="flat")
        return

    if head == "lantern":
        shaft(c, p, (15, 17), wraps_at=(0.3, 0.55))
        arm = path([(14.5, 17.5), (16, 6), (19, 3), (23.5, 3.5), (24.5, 6)], 1.1)
        c.part(arm, sm, sep=True)
        cx = 23.5
        topc = poly([(cx - 4, 9), (cx + 5, 9), (cx + 3, 6), (cx - 2, 6)])
        glass = box(int(cx - 4), 9, int(cx + 4), 19)
        botc = box(int(cx - 5), 20, int(cx + 5), 21)
        g = gem(p.get("gem", "cyan"))
        c.part(glass, g, sep=False, bands=(0.15, 0.35, 0.7))
        fl = poly([(cx + 0.5, 10.5), (cx + 3, 15), (cx + 0.5, 18.5), (cx - 2, 15)])
        c.fill(fl, g[4])
        c.fill(box(int(cx), 14, int(cx), 17), hexc("ffffff"))
        c.fill(box(int(cx - 4), 9, int(cx - 4), 19) | box(int(cx + 4), 9, int(cx + 4), 19), P["iron"][1])
        c.part(topc, P["iron"], sep=True, style="flat")
        c.part(botc, P["iron"], sep=True, style="flat")
        c.px(int(cx), 5, OUT)
        return

    if head == "crescent" and p.get("metal") == "silver":
        # the night shepherd: a silver crescent moon cradling a blue orb
        shaft(c, p, (17, 15))
        collar(c, p, (17, 15))
        moon = ell(21.5, 10, 9.2) & ~ell(25.5, 6.5, 7.6)
        c.part(moon, P["silver"], sep=True)
        gem_at(c, 24, 9, 3.4, gm)
        c.px(29, 3, hexc("ffffff")); c.px(17, 2, P["silver"][3])
        return

    if head == "crescent":
        # a shepherd's crook
        shaft(c, p, (17, 15), wraps_at=(0.45, 0.7))
        hook = path([(16.5, 15.5), (17.5, 9), (19.5, 4.5), (23.5, 2.5), (27.5, 3.5), (29, 7.5), (28, 11), (25, 12.5)], 1.9)
        c.part(hook, sm, sep=True, light=(0.6, 0.8))
        tip = ell(24.5, 12.5, 2.2, 2.2)
        c.part(tip, mt, sep=True, style="flat")
        # a gem lashed where the hook bends
        gem_at(c, 18.5, 10, 2.6, gm)
        return

    if head == "scythe":
        shaft(c, p, (21, 6), bot=(5, 29))
        blade = poly([(21.5, 2), (16, 1.5), (9, 3), (3.5, 7), (1.5, 12), (6, 8.5), (12, 6.5), (18, 6.5), (22, 7)])
        c.part(blade, P["steel"], sep=True, light=(0.4, 0.9), bands=(0.2, 0.45, 0.65))
        c.line([(4, 9), (9, 5.5), (16, 4.5)], P["steel"][4])
        cap = ell(22.5, 4.5, 2.6)
        c.part(cap, P["silver"], sep=True)
        gem_at(c, 22.5, 4.5, 1.6, gem(p.get("gem")), sep=True)
        return

    if head == "worldender":
        shaft(c, p, (17, 15))
        collar(c, p, (17, 15))
        cx, cy = 21.5, 10.5
        rays = []
        for k in range(8):
            a = math.radians(k * 45)
            L = 10.5 if k % 2 == 0 else 7.5
            rays.append((cx + math.cos(a) * L, cy + math.sin(a) * L))
            a2 = math.radians(k * 45 + 22.5)
            rays.append((cx + math.cos(a2) * 3.6, cy + math.sin(a2) * 3.6))
        c.part(poly(rays), P["gold"], sep=True, bands=(0.2, 0.42, 0.7))
        orb = ell(cx, cy, 4.8)
        c.part(orb, P["void"], sep=True, bands=(0.3, 0.6, 0.85), shine=False)
        c.px(20, 9, hexc("ffffff")); c.px(21, 9, hexc("ffffff")); c.px(23, 12, P["void"][4]); c.px(24, 12, P["void"][3])
        return

    # fallback: an orb
    shaft(c, p, (17, 15))
    collar(c, p, (17, 15))
    gem_at(c, 22.5, 9.5, 4.5, gm)


def draw_staff(p):
    c = Canvas()
    staff_head(c, p, p.get("head", "orb"))
    return c.img()


# ----------------------------------------------------------------------------------------------- masks
def eyes(c, cx, y, gap, w, h, glow=None, slant=0, shape="oval"):
    """two eye holes, mirrored about cx; slant > 0 tilts them into a scowl"""
    holes = np.zeros((S, S), bool)
    for sx in (-1, 1):
        ex = cx + sx * gap
        if shape == "oval":
            m = ell(ex, y, w, h)
        elif shape == "almond":
            x0_, y_ = int(math.floor(ex - w + 0.5)), int(math.floor(y))
            m = box(x0_, y_, x0_ + int(round(2 * w)) - 1, y_) | box(x0_ + 1, y_ + 1, x0_ + int(round(2 * w)) - 2, y_ + 1)
        else:  # angry: a slanted wedge
            m = poly([(ex - w * sx, y - h + slant), (ex + w * sx, y - h - slant), (ex + w * sx * 0.7, y + h), (ex - w * sx * 0.8, y + h)])
        holes |= m
    c.fill(holes, HOLE)
    if glow:
        g = hexc(glow) if isinstance(glow, str) else glow
        for sx in (-1, 1):
            ex = int(math.floor(cx + sx * gap))
            c.px(ex, int(math.floor(y)), g)
            if w >= 2:
                c.px(ex + (1 if sx < 0 else -1) * 0, int(math.floor(y)) + 1, mix(g, (0, 0, 0), 0.25))
                c.px(ex - 1 if sx < 0 else ex + 1, int(math.floor(y)), mix(g, (0, 0, 0), 0.25))
    return holes


def ties(c, y, x_left, x_right, ramp, tails=True):
    """short cloth straps leaving both sides of a mask, each ending in a knot and a hanging tail"""
    y = int(y)
    for sx, x in ((-1, int(x_left)), (1, int(x_right))):
        end = x + sx * 3
        strap = box(min(x, end), y, max(x, end), y)
        tail = pixels((end, y + 1), (end, y + 2), (end + sx, y + 3), (end + sx, y + 4)) if tails else pixels()
        c.fill(strap | tail, ramp[2])
        c.fill(strap & shift(strap, 0, 0), ramp[3])
        c.px(end, y + 2, ramp[1]); c.px(end + sx, y + 4, ramp[1])


def draw_mask(p):
    c = Canvas()
    shape = p.get("shape", "porcelain")
    glow = GLOW.get(p.get("eyes", "none"))

    if shape == "sack":
        m = poly([(9, 4), (23, 4), (27, 10), (28, 22), (26, 27), (6, 27), (4, 22), (5, 10)]) | ell(16, 7, 8, 5)
        c.part(m, P["sack"], sep=False, bands=(0.18, 0.38, 0.8))
        # weave: a few darker stitches
        for x, y in ((10, 9), (21, 8), (8, 16), (24, 17), (12, 23), (20, 22), (15, 6)):
            c.px(x, y, P["sack"][1])
        eyes(c, 16, 13, 4.5, 2.2, 2.0)
        c.px(10, 11, P["sack"][1]); c.px(22, 12, P["sack"][1])
        # stitched mouth
        c.line([(11, 19), (21, 19)], OUT)
        for x in (12, 15, 18, 21):
            c.px(x - 1, 18, OUT); c.px(x - 1, 20, OUT)
        # rope cinch at the neck and a hanging frayed end
        rope = box(5, 24, 27, 25)
        c.part(rope, P["brown"], sep=True, style="flat")
        for x in range(6, 27, 2):
            c.px(x, 24, P["brown"][3])
        c.part(path([(19, 26), (20, 30)], 0.8) | path([(21, 26), (23, 29.5)], 0.8), P["brown"], sep=True, style="flat")
        c.part(box(5, 26, 27, 28) & poly([(5, 26), (27, 26), (27, 28), (24, 29), (20, 27), (15, 29), (10, 27), (5, 29)]), P["sack"], sep=True, style="flat")
        return c.img()

    if shape == "tribal":
        mat = P["clay"]
        m = ell(16, 15, 9.5, 13)
        ties(c, 12, 8, 24, P["sack"])
        c.part(m, mat, sep=True)
        paint = P["amber"]
        # painted stripes on the cheeks and a forehead chevron
        for sx in (-1, 1):
            stripe = poly([(16 + sx * 3, 18), (16 + sx * 8, 17), (16 + sx * 8, 19), (16 + sx * 3, 20)]) & m
            c.fill(stripe, paint[2])
            c.fill(shift(stripe, 0, -1) & ~stripe & m, paint[3])
        chev = poly([(11, 5), (16, 8), (21, 5), (21, 7), (16, 10), (11, 7)]) & m
        c.fill(chev, paint[2])
        eyes(c, 16, 13, 4, 2.0, 2.0)
        mouth = ell(16, 23, 3.2, 1.8)
        c.fill(mouth, HOLE)
        c.fill(box(14, 22, 18, 22) & mouth, hexc("e8d6b0"))
        # the crack
        c.line([(19, 2), (18, 6), (20, 9), (19, 11)], OUT)
        return c.img()

    if shape == "blindfold":
        rag = P["white"]
        # a cloth band that curves round an unseen head, knotted on the right with two fluttering tails
        tails = poly([(24, 13), (31, 19), (29, 22), (23, 17)]) | poly([(24, 16), (28, 26), (25, 27), (22, 18)])
        c.part(tails, rag, sep=False, style="flat")
        c.fill(box(29, 20, 30, 21) & tails, OUT); c.fill(box(26, 26, 27, 26) & tails, OUT)
        top = [(1, 7), (6, 10), (12, 11.5), (18, 11.5), (24, 10)]
        bot = [(24, 19), (18, 21.5), (12, 21.5), (6, 20), (1, 16.5)]
        band = poly(top + bot)
        c.part(band, rag, sep=True, bands=(0.15, 0.4, 0.82))
        c.line([(3, 12), (8, 15), (14, 16), (20, 15.5)], rag[1])
        c.line([(5, 16), (11, 18)], rag[3])
        c.fill(box(14, 17, 16, 18) & band, P["sack"][2])
        c.px(14, 17, P["sack"][1]); c.px(9, 13, P["sack"][1]); c.px(19, 13, P["sack"][1])
        knot = ell(24, 14.5, 3.4, 3.4)
        c.part(knot, rag, sep=True)
        c.px(24, 15, rag[1]); c.px(23, 13, rag[4])
        return c.img()

    if shape == "pumpkin":
        pm = P["pumpkin"]
        body = ell(16, 17, 14, 11.5)
        c.part(body, pm, sep=False)
        for x in (10.5, 21.5):
            rib = ell(x, 17, 4.5, 11) & body
            c.sep(rib)
        c.part(ell(16, 17, 6, 11.3), pm, sep=True)
        stem = poly([(15, 7), (18, 7), (19, 2), (21, 1), (21, 3), (19, 4), (18, 7)])
        c.part(stem, P["green"], sep=True, style="flat")
        # carved face, lit from inside
        lit = P["amber"]
        for sx in (-1, 1):
            tri = poly([(16 + sx * 3, 16), (16 + sx * 8, 16), (16 + sx * 5.5, 11)])
            c.fill(tri, lit[3]); c.fill(tri & shift(tri, 0, 1) & ~shift(tri, 0, -1), lit[2])
        c.fill(poly([(15, 18), (17, 18), (16, 16)]), lit[3])
        mouth = poly([(7, 20), (25, 20), (23, 25), (9, 25)]) & ~box(11, 20, 12, 21) & ~box(19, 20, 20, 21) & ~box(15, 24, 16, 25)
        c.fill(mouth, lit[2])
        c.fill(mouth & ~shift(mouth, 0, -1), lit[4])
        c.sep(mouth)
        return c.img()

    if shape == "plague":
        mat = pal(p.get("mat", "black"), "black")
        hood = ell(14, 14, 9.5, 9.5)
        c.part(hood, mat, sep=False)
        beak = poly([(10, 17), (19, 15), (25, 19), (30, 29.5), (24, 26), (14, 23)])
        c.part(beak, P["leather"], sep=True, light=(0.5, 0.9))
        c.line([(13, 19), (21, 19.5), (29, 28.5)], P["leather"][1])
        for x, y in ((16, 17), (20, 18), (24, 22)):
            c.px(x, y, P["iron"][3])
        g = gem(p.get("glass", "amber"))
        for cx in (9, 19):
            rim = ell(cx, 12.5, 4, 4)
            c.part(rim, P["copper"], sep=True, style="flat")
            gem_at(c, cx, 12.5, 2.6, g, sep=True)
        # the wide-brimmed hat
        crown = poly([(7, 7), (21, 7), (20, 1), (8, 1)])
        brim = ell(14, 7.5, 13, 2.4)
        c.part(brim, mat, sep=True, style="flat")
        c.part(crown, mat, sep=True, bands=(0.15, 0.35, 0.8))
        c.fill(box(8, 5, 20, 5) & crown, P["leather"][2])
        return c.img()

    if shape == "owl":
        fm = P["wood"]
        tufts = poly([(4, 2), (10, 7), (6, 10)]) | poly([(28, 2), (22, 7), (26, 10)])
        c.part(tufts, P["brown"], sep=False, style="flat")
        disc = ell(10.5, 15, 8, 10) | ell(21.5, 15, 8, 10) | poly([(4, 18), (16, 30), (28, 18)])
        c.part(disc, fm, sep=True, bands=(0.18, 0.38, 0.8))
        # feather scallops in rows
        for row, y in enumerate((20, 24)):
            for x in range(6 + (row % 2) * 2, 27, 4):
                if disc[y, x]:
                    c.px(x, y, fm[1]); c.px(x + 1, y + 1, fm[1]); c.px(x - 1, y + 1, fm[1])
        for cx in (10.5, 21.5):
            c.part(ell(cx, 13, 5, 5), P["parch"], sep=True)
        gm_ = P["amber"]
        for cx in (10.5, 21.5):
            hole = ell(cx, 13, 3, 3)
            c.part(hole, gm_, sep=True, bands=(0.2, 0.4, 0.8), shine=False)
            c.fill(ell(cx, 13, 1.3), HOLE)
            c.px(int(cx) - 1, 11, hexc("fff0b0"))
        beak = poly([(14, 17), (18, 17), (16, 23)])
        c.part(beak, P["gold"], sep=True, style="flat")
        return c.img()

    if shape in ("porcelain",):
        living = p.get("open")
        mat = P["skin"] if living else P["porcelain"]
        saint = not living and p.get("tears") == "blue"
        m = ell(16, 17, 9.5, 12.5) if saint else ell(16, 15.5, 9.5, 13.5)
        if saint:
            halo = ell(16, 4, 9, 3) & ~ell(16, 4, 6, 1.3)
            c.part(halo, P["gold"], sep=False, style="flat")
        ties(c, 12, 7, 24, P["purple"] if not living else P["crimson"])
        c.part(m, mat, sep=True, bands=(0.15, 0.36, 0.78))
        if saint:
            c.part(halo & (_Y > 4) & ~m, P["gold"], sep=True, style="flat")
        if living:
            eyes(c, 16, 13, 4, 2.2, 1.6, glow=glow, shape="almond")
            for cx in (10, 22):
                c.px(cx, 18, hexc("e88a7a")); c.px(cx + (1 if cx < 16 else -1), 18, hexc("e88a7a"))
            c.part(box(15, 9, 16, 18) & ~box(15, 9, 15, 15), mat, sep=False, style="flat")
            c.px(15, 19, mat[1]); c.px(16, 19, mat[1])
            lips = hexc(p.get("lips", "d06070"))
            c.fill(box(13, 22, 18, 22), lips)
            c.fill(box(14, 23, 17, 23), mix(lips, (0, 0, 0), 0.25))
            c.fill(box(14, 22, 17, 22), mix(lips, (255, 255, 255), 0.2))
            # brows
            c.line([(10, 9), (13, 9)], mat[0]); c.line([(19, 9), (22, 9)], mat[0])
            return c.img()
        # sorrowful: eyes droop outward, brows tilt up in the middle
        eyes(c, 16, 13, 4, 2.2, 1.4, shape="almond")
        c.line([(10, 10), (13, 9)], mat[1]); c.line([(19, 9), (22, 10)], mat[1])
        tear = gem(p.get("tears", "blue"))
        for x in (12, 20):
            c.fill(box(x, 15, x, 21), tear[2])
            c.px(x, 15, tear[3]); c.px(x, 22, tear[3]); c.px(x, 21, tear[4])
        lips = hexc(p.get("lips", "b05a6a"))
        c.fill(box(14, 23, 17, 23), lips)
        c.px(14, 24, mix(lips, (0, 0, 0), 0.3)); c.px(17, 24, mix(lips, (0, 0, 0), 0.3))
        if p.get("cracks"):
            c.line([(21, 3), (19, 7), (21, 9), (20, 11)], OUT)
            c.line([(9, 20), (11, 22)], OUT)
        return c.img()

    if shape == "raven":
        mat = P["black"]
        ties(c, 10, 6, 24, P["crimson"], tails=False)
        head = ell(14, 13, 10.5, 10)
        crest = poly([(6, 6), (2, 3), (9, 4)]) | poly([(10, 4), (8, 0.5), (14, 3)])
        c.part(crest, mat, sep=False, style="flat")
        c.part(head, mat, sep=True, bands=(0.18, 0.4, 0.8))
        # feathered cheeks
        for x, y in ((6, 16), (8, 19), (11, 21), (5, 12)):
            c.px(x, y, mat[3]); c.px(x + 1, y + 1, mat[1])
        beak = poly([(13, 12), (22, 10), (30, 19), (28, 21), (20, 20), (13, 17)])
        c.part(beak, P["obsidian"], sep=True, light=(0.4, 0.9))
        c.line([(14, 15), (21, 16), (29, 20)], OUT)
        c.line([(16, 12), (22, 11), (27, 15)], P["obsidian"][4])
        eyes(c, 14, 10, 5, 2.4, 2.0, glow=glow or "ff4a4a", shape="oval")
        return c.img()

    if shape == "drowned":
        mat = P["sea"]
        m = ell(16, 14.5, 10, 12.5)
        c.part(m, mat, sep=False)
        # weed drapes
        for pts in ([(8, 4), (6, 12), (8, 20), (6, 28)], [(23, 3), (26, 11), (24, 19), (26, 26)], [(14, 2), (12, 7)]):
            c.part(path(pts, 1.2), P["green"], sep=True, style="flat")
        eyes(c, 16, 12, 4.2, 2.4, 2.2, glow=glow)
        mouth = ell(16, 20.5, 2.5, 2.8)
        c.fill(mouth, HOLE)
        # barnacles and drips
        for x, y in ((20, 5), (11, 22), (21, 17)):
            c.part(ell(x + 0.5, y + 0.5, 1.4), P["bone"], sep=True, style="flat")
        drop = P["cyan"]
        for x, y in ((13, 27), (19, 28)):
            c.part(box(x, y - 2, x, y) | pixels((x, y + 1)), drop, sep=True, style="flat")
        c.px(18, 25, drop[3]); c.px(12, 24, drop[3])
        return c.img()

    if shape == "demon":
        mat = pal(p.get("mat", "red"), "red")
        horns = path([(9, 9), (5, 6), (3, 1.5)], 1.6) | path([(23, 9), (27, 6), (29, 1.5)], 1.6)
        c.part(horns, P["bone"], sep=False, light=(0.5, 0.85))
        m = poly([(7, 7), (25, 7), (28, 14), (24, 25), (16, 30), (8, 25), (4, 14)])
        c.part(m, mat, sep=True)
        # ears
        c.part(poly([(4, 13), (1, 10), (3, 17)]) | poly([(28, 13), (31, 10), (29, 17)]), mat, sep=True, style="flat")
        eyes(c, 16, 13, 5, 2.6, 1.8, glow=glow, shape="angry", slant=1.2)
        c.line([(9, 9), (14, 11)], mat[0]); c.line([(23, 9), (18, 11)], mat[0])
        # a wide fanged grin
        grin = poly([(8, 19), (24, 19), (21, 24), (11, 24)])
        c.fill(grin, HOLE)
        for x in (10, 13, 18, 21):
            c.fill(poly([(x, 19), (x + 2, 19), (x + 1, 22)]), P["bone"][3])
        c.px(16, 16, mat[0]); c.px(15, 17, mat[1]); c.px(17, 17, mat[1])
        return c.img()

    if shape == "skull":
        mat = pal(p.get("mat", "bone"), "bone")
        ties(c, 12, 6, 26, P["leather"], tails=False)
        skull(c, 16, 13, 22, mat, eye=None, cracks=p.get("cracks"))
        if glow:
            for sx in (-1, 1):
                x = int(16 + sx * 4.6)
                c.px(x, 14, hexc(glow)); c.px(x - 1 if sx < 0 else x, 13, mix(hexc(glow), (255, 255, 255), 0.5))
            # dripping plague
            c.fill(box(12, 22, 12, 24), hexc(glow)); c.fill(box(21, 22, 21, 25), hexc(glow))
        return c.img()

    if shape == "half":
        mat = pal(p.get("mat", "silver"), "silver")
        ties(c, 13, 4, 27, P["midnight"])
        m = poly([(2, 9), (8, 6), (16, 7), (24, 6), (30, 9), (28, 17), (21, 20), (16, 17), (11, 20), (4, 17)])
        c.part(m, mat, sep=True, bands=(0.2, 0.42, 0.75))
        eyes(c, 16, 12.5, 6, 3.0, 2.0, glow=glow, shape="almond")
        # filigree
        c.line([(4, 15), (8, 17)], mat[1]); c.line([(28, 15), (24, 17)], mat[1])
        if p.get("gemforehead"):
            gem_at(c, 16, 9, 2.4, gem(p.get("gemforehead")))
        return c.img()

    if shape == "lich":
        skull(c, 16, 16, 20, P["bone"], eye=glow or "6af0ff")
        crown = poly([(6, 12), (6, 4), (9, 7), (12, 1), (16, 6), (20, 1), (23, 7), (26, 4), (26, 12)])
        c.part(crown & ~ell(16, 16.5, 10, 9.0) | box(6, 9, 26, 11), P["silver"], sep=True)
        g = P["cyan"]
        for x in (12, 20):
            gem_at(c, x, 4.5, 1.2, g)
        gem_at(c, 16, 9.5, 1.8, g)
        return c.img()

    if shape == "horned":
        mat = P["obsidian"]
        horns = path([(9, 10), (4, 7), (2, 2), (5, -1)], 1.9) | path([(23, 10), (28, 7), (30, 2), (27, -1)], 1.9)
        c.part(horns, P["black"], sep=False, light=(0.5, 0.85))
        m = poly([(6, 8), (26, 8), (28, 16), (22, 27), (16, 30), (10, 27), (4, 16)])
        c.part(m, mat, sep=True)
        eyes(c, 16, 15, 5, 3.0, 2.2, shape="angry", slant=1.2)
        v = hexc("c58bff")
        for sx in (-1, 1):
            x = int(16 + sx * 5)
            c.px(x, 15, v); c.px(x, 16, mix(v, (0, 0, 0), 0.3)); c.px(x - sx, 15, mix(v, (255, 255, 255), 0.5))
        # a mouth of pure void with tiny teeth
        mouth = poly([(11, 21), (21, 21), (16, 26)])
        c.fill(mouth, P["void"][1])
        c.px(13, 21, P["bone"][3]); c.px(16, 21, P["bone"][3]); c.px(19, 21, P["bone"][3])
        c.line([(16, 9), (16, 12)], mat[3])
        return c.img()

    if shape == "deadgod":
        rays = []
        cx, cy = 16, 14
        for k in range(12):
            a = math.radians(k * 30 - 90)
            L = 15.5 if k % 2 == 0 else 12
            rays.append((cx + math.cos(a) * L, cy + math.sin(a) * L * 0.95))
            a2 = math.radians(k * 30 - 75)
            rays.append((cx + math.cos(a2) * 8, cy + math.sin(a2) * 8))
        c.part(poly(rays), P["amber"], sep=False, style="flat")
        skull(c, 16, 14, 20, P["gold"], eye=None)
        for sx, col in ((-1, "ff6ad5"), (1, "6af0ff")):
            x = int(16 + sx * 4.2)
            c.px(x, 15, hexc(col)); c.px(x - 1 if sx < 0 else x, 14, hexc("ffffff"))
        gem_at(c, 16, 7.5, 2.0, P["pgem"])
        return c.img()

    return c.img()


# ----------------------------------------------------------------------------------------------- books
COVERS = {"brown": "leather", "white": "white", "green": "green", "grey": "grey", "midnight": "midnight",
          "bone": "bone", "black": "black", "red": "crimson", "gold": "gold"}


def emblem(c, kind, cx, cy, m, gm, cover):
    """a cover emblem centred on (cx, cy), in metal m with gem gm"""
    if kind == "skull":
        skull(c, cx + 0.5, cy - 1, 10, P["bone"] if cover is not P["bone"] else P["parch"], eye=None)
    elif kind == "cross":
        c.part(box(cx - 1, cy - 5, cx, cy + 4) | box(cx - 3, cy - 3, cx + 2, cy - 2), m, sep=True, style="flat")
        # the defacing: horns scribbled on top
        c.line([(cx - 3, cy - 5), (cx - 2, cy - 7)], hexc("c03030")); c.line([(cx + 2, cy - 5), (cx + 1, cy - 7)], hexc("c03030"))
    elif kind == "coin":
        c.part(ell(cx, cy, 3.6), P["gold"], sep=True)
        c.fill(box(cx - 1, cy - 2, cx - 1, cy + 1), P["gold"][1])
        c.px(cx - 2, cy - 2, P["gold"][4])
    elif kind == "eye":
        c.part(poly([(cx - 5, cy), (cx, cy - 3.5), (cx + 5, cy), (cx, cy + 3.5)]), P["bone"], sep=True, style="flat")
        gem_at(c, cx, cy + 0.5, 1.9, gm, sep=False)
    elif kind == "moon":
        moon = ell(cx, cy, 5.5) & ~ell(cx + 2.8, cy - 1.8, 4.6)
        c.part(moon, m, sep=True)
        for sx, sy in ((cx + 3, cy + 3), (cx + 4, cy - 4)):
            c.px(sx, sy, hexc("fff6c8"))
    elif kind == "hand":
        palm = box(cx - 2, cy - 1, cx + 2, cy + 3) | ell(cx + 0.5, cy + 2.5, 2.8, 2)
        fingers = box(cx - 2, cy - 4, cx - 2, cy - 1) | box(cx, cy - 5, cx, cy - 1) | box(cx + 2, cy - 4, cx + 2, cy - 1) | box(cx + 3, cy - 0, cx + 4, cy + 1)
        c.part(palm | fingers, P["bone"], sep=True, style="flat")
        c.px(cx, cy + 1, gm[2])
    elif kind == "spiral":
        pts = [(cx + math.cos(t) * t * 0.55, cy + math.sin(t) * t * 0.5) for t in np.linspace(0.5, 10.5, 40)]
        c.line(pts, gm[3])
    elif kind == "chains":
        # a padlock holding the chain shut
        c.part(ring(cx + 0.5, cy - 2, 1.2, 3.0) & (_Y < cy - 1), P["iron"], sep=True, style="flat")
        c.part(box(cx - 3, cy - 2, cx + 3, cy + 4), P["gold"] if m is not P["gold"] else P["iron"], sep=True)
        c.fill(box(cx, cy, cx, cy + 2), HOLE)
    elif kind == "tentacle":
        t = path([(cx - 1, cy + 5), (cx + 2, cy + 2), (cx - 2, cy - 1), (cx + 1, cy - 4), (cx + 3, cy - 4)], 1.1)
        c.part(t, gm, sep=True, style="flat")
        c.px(cx + 1, cy + 3, gm[4]); c.px(cx - 1, cy, gm[4])
    elif kind == "rune":
        c.line([(cx, cy - 5), (cx, cy + 5)], gm[3])
        c.line([(cx, cy - 1), (cx - 3, cy - 4)], gm[3]); c.line([(cx, cy - 1), (cx + 3, cy - 4)], gm[3])
        c.line([(cx, cy + 2), (cx - 3, cy + 5)], gm[3]); c.line([(cx, cy + 2), (cx + 3, cy + 5)], gm[3])
    elif kind == "pentagram":
        pts = [(cx + math.cos(math.radians(-90 + k * 144)) * 4.6, cy + math.sin(math.radians(-90 + k * 144)) * 4.6) for k in range(6)]
        c.part(ring(cx, cy, 4.2, 5.4), m, sep=False, style="flat")
        c.line(pts, gm[3])
    elif kind == "hourglass":
        g = poly([(cx - 3, cy - 5), (cx + 3, cy - 5), (cx, cy), (cx + 3, cy + 5), (cx - 3, cy + 5), (cx, cy)])
        c.part(g, P["pearl"], sep=True, style="flat")
        c.fill(poly([(cx - 1.5, cy - 3), (cx + 1.5, cy - 3), (cx, cy)]) | box(cx - 2, cy + 3, cx + 1, cy + 4), gm[3])
        c.part(box(cx - 4, cy - 6, cx + 3, cy - 6) | box(cx - 4, cy + 5, cx + 3, cy + 5), m, sep=True, style="flat")
    elif kind == "infinity":
        pts = [(cx + 0.5 + 5.2 * math.cos(t) / (1 + math.sin(t) ** 2), cy + 0.5 + 5.2 * math.sin(t) * math.cos(t) / (1 + math.sin(t) ** 2) * 1.4)
               for t in np.linspace(0, 2 * math.pi, 60)]
        loop = path(pts, 0.85)
        c.sep(loop)
        for y, x in zip(*np.nonzero(loop)):
            c.px(x, y, hsv((x - cx) / 12.0 + 0.5, 0.55, 1.0))


def chain(c, x0, x1, y, metal):
    """a horizontal chain across x0..x1 at row y: oval links alternating with side-on links"""
    for k, x in enumerate(range(x0, x1, 3)):
        if k % 2 == 0:
            lk = ring(x + 1.5, y + 0.5, 0.6, 2.0, 0.5, 1.6)
        else:
            lk = box(x, y, x + 2, y)
        c.part(lk, metal, sep=True, style="flat")


def draw_book(p):
    c = Canvas()
    cov = P[COVERS.get(p.get("cover"), "leather")]
    m = pal(p.get("metal"), "iron")
    gm = gem(p.get("gem", "red"))
    pages = P["black"] if p.get("blackpages") else P["parch"]
    x0, y0, x1, y1 = 5, 3, 23, 25          # the front cover
    d = 3                                  # depth: page block shows below and to the right
    back = box(x0 + d, y0 + d, x1 + d, y1 + d)
    block = np.zeros((S, S), bool)
    for k in range(d):
        block |= box(x0 + k, y0 + k, x1 + k, y1 + k)
    face = box(x0, y0, x1, y1)
    c.part(back, cov, sep=False, style="flat")
    pg = block & ~face
    c.part(pg, pages, sep=True, style="flat")
    # page lines along the edges
    c.fill(box(x1 + 2, y0 + 3, x1 + 2, y1) & pg, pages[1])
    c.fill(box(x0 + 3, y1 + 2, x1, y1 + 2) & pg, pages[1])
    c.sep(face)
    c.part(face, cov, sep=False, bands=(0.0, 0.07, 0.9))
    # spine on the left with two raised bands
    spine = box(x0, y0, x0 + 2, y1)
    c.part(spine, cov, sep=True, style="flat")
    for y in (y0 + 4, y1 - 4):
        c.fill(box(x0, y, x0 + 2, y), cov[0])
        c.fill(box(x0, y - 1, x0 + 2, y - 1), cov[3])
    fx0 = x0 + 4                           # the cover panel right of the spine
    cx, cy = (fx0 + x1) / 2.0, (y0 + y1) / 2.0 - 0.5
    if p.get("border"):
        br = box(fx0 + 1, y0 + 2, x1 - 2, y1 - 2)
        edge = br & ~shrink(br)
        c.fill(edge, m[2])
        c.fill(edge & ~shift(br, 1, 1), m[3])
    if p.get("corners", True):
        for (x, y), (dx, dy) in (((x1, y0), (-1, 1)), ((x1, y1), (-1, -1)), ((fx0 - 1, y1), (1, -1)), ((fx0 - 1, y0), (1, 1))):
            tri = pixels(*[(x + dx * i, y + dy * j) for i in range(4) for j in range(4) if i + j <= 3])
            c.part(tri & face, m, sep=True, style="flat")
            c.px(x + dx, y + dy, m[0])
    if p.get("chains_over"):
        chain(c, x0, x1 + 1, int(cy + 5) if p.get("emblem") != "chains" else int(cy + 3), P["iron"])
    ex, ey = int(round(cx)), int(round(cy))
    emblem(c, p.get("emblem", "skull"), ex, ey - (1 if p.get("chains_over") else 0), m, gm, cov)
    if p.get("gemstone"):
        gem_at(c, cx, y0 + 4.5, 1.8, gm)
    if p.get("clasp", True):
        strap = box(x1 - 1, int(cy) - 1, x1 + 3, int(cy) + 2)
        c.part(strap, P["leather"] if cov is not P["leather"] else P["brown"], sep=True, style="flat")
        c.part(box(x1 + 1, int(cy) - 1, x1 + 3, int(cy) + 2), m, sep=True, style="flat")
        c.px(x1 + 2, int(cy), OUT)
    rib = p.get("ribbons")
    if rib:
        rm = gem(rib) if rib in GEMS else P.get(rib, P["crimson"])
        r1 = poly([(12, y1 + 2), (14, y1 + 2), (14, 31), (13, 30), (12, 31)])
        c.part(r1, rm, sep=True, style="flat")
    return c.img()


# ----------------------------------------------------------------------------------------------- robes
CLOTH = {"moth": "moth", "soil": "soil", "sack": "sack", "white": "white", "black": "black", "bone": "bone",
         "purple": "purple", "crimson": "crimson", "midnight": "midnight"}
TRIM = {"brown": "brown", "sack": "sack", "grey": "grey", "red": "crimson", "gold": "gold", "bone": "bone",
        "green": "toxic", "black": "black", "crimson": "crimson", "rainbow": "gold"}


def moth(c, x, y, col):
    for dx, dy in ((0, 0), (-1, -1), (1, -1), (-1, 0), (1, 0)):
        c.px(x + dx, y + dy, col)
    c.px(x, y - 1, OUT)


def draw_robe(p):
    c = Canvas()
    cl = P[CLOTH.get(p.get("cloth"), "purple")]
    tr = P[TRIM.get(p.get("trim"), "gold")]
    mt = pal(p.get("metal"), "gold")
    hood = p.get("hood", True)
    rainbow = p.get("trim") == "rainbow"
    eye = GLOW.get(p.get("eyes", "none"))
    sh = p.get("shoulders")

    # wings go behind everything
    if sh == "wings":
        wm = P["black"] if p.get("cloth") != "moth" else P["moth"]
        for sx in (-1, 1):
            w = poly([(16 + sx * 5, 10), (16 + sx * 15, 3), (16 + sx * 15.5, 12), (16 + sx * 13, 17), (16 + sx * 11, 14), (16 + sx * 9, 19)])
            c.part(w if sx < 0 else w, wm, sep=False, style="flat")
            for k in (11, 13.5):
                c.line([(16 + sx * 6, 10), (16 + sx * k, 15 if k == 11 else 11)], wm[0])
    top = 10 if hood else 8
    body = poly([(10, top), (22, top), (26.5, 29), (5.5, 29)])
    if p.get("tatters"):
        teeth = [(5.5, 29)]
        for i, x in enumerate(range(6, 27, 3)):
            teeth.append((x + 1.5, 26.5 if i % 2 else 25.5))
            teeth.append((x + 3, 29.5))
        body = (body & (_Y < 26)) | (poly([(5.5, 25)] + teeth + [(26.5, 25)]) & poly([(10, top), (22, top), (26.5, 29.5), (5.5, 29.5)]))
    sleeves = poly([(11, top + 0.5), (5, top + 5), (2, top + 13), (6.5, top + 14.5), (10, top + 7)])
    sleeves |= flipx(sleeves)
    c.part(sleeves, cl, sep=False, style="soft")
    c.part(body, cl, sep=True, bands=(0.12, 0.3, 0.8))
    # folds
    for x in (10, 21):
        c.line([(x + (0 if x < 16 else 1), top + 8), (x + (-2 if x < 16 else 2), 27)], cl[1])
    c.line([(13, top + 10), (12, 27)], cl[3])
    # cuffs
    cuffs = (poly([(2, top + 13), (6.5, top + 14.5), (6, top + 16.5), (1.5, top + 15)]))
    cuffs |= flipx(cuffs)
    c.part(cuffs, tr, sep=True, style="flat")
    # front opening with trim
    front = box(15, top + 2, 16, 29) & body
    c.part(front, tr, sep=False, style="flat")
    hem = body & (_Y >= 27) & ~(shift(body, 0, 2) & (_Y >= 27) & False)
    hem = body & ~shift(body, 0, 2)
    if p.get("tatters"):
        c.fill(hem, cl[1])
        c.fill(front & (_Y >= 25), cl[1])
        if p.get("cloth") == "moth" and not p.get("pattern") == "moths" or p.get("trim") == "brown":
            for x, y in ((9, 15), (21, 19), (11, 22), (19, 13)):
                c.fill(box(x, y, x + 1, y) | pixels((x, y + 1)), HOLE)
    else:
        c.part(hem, tr, sep=False, style="flat")
        c.sep(hem)
    c.sep(front)
    if rainbow:
        for y, x in zip(*np.nonzero(front | hem | cuffs)):
            c.px(x, y, hsv((x * 0.7 + y) / 16.0, 0.6, 1.0))

    # patterns on the body
    pat = p.get("pattern")
    rn = GLOW.get(p.get("runes", "none")) or "c58bff"
    if pat == "moths":
        for x, y in ((10, 16), (20, 21), (12, 24), (22, 14)):
            if body[y, x]:
                moth(c, x, y, P["parch"][3])
    elif pat == "stars":
        for x, y in ((11, 15), (20, 19), (12, 23), (19, 25), (21, 14)):
            c.px(x, y, hexc("ffe08a"))
        c.px(11, 14, hexc("ffe08a")[:3] + (255,))
    elif pat == "ribs":
        for y in (top + 4, top + 7, top + 10):
            for sx in (-1, 1):
                c.line([(16 + sx * 2, y), (16 + sx * 6, y + 1), (16 + sx * 7, y + 3)], P["bone"][3])
    elif pat == "runes":
        g = hexc(rn)
        for x in (9, 13, 19, 23):
            c.line([(x, 22), (x, 25)], g); c.px(x - 1, 23, g); c.px(x + 1, 24, g)
    elif pat == "stripes":
        for x in (10, 20):
            c.fill(box(x, top + 4, x + 1, 26) & body, P["grey"][2])
        c.fill(box(12, 18, 13, 20), P["sack"][2])
    elif pat == "eyes":
        for x, y in ((11, 17), (20, 22), (12, 24), (21, 15)):
            c.fill(box(x - 1, y, x + 1, y), hexc(rn)); c.px(x, y - 1, OUT); c.px(x, y + 1, OUT)
    elif pat == "host":
        for x, y in ((10, 15), (20, 15), (9, 20), (21, 20), (12, 24), (19, 24), (16 - 4, 18), (16 + 3, 18)):
            c.px(x, y, hexc("ffffff")); c.px(x + 1, y, hexc("ffffff")); c.px(x, y + 1, P["grey"][1])

    sash = p.get("sash")
    if sash:
        sm = P[TRIM.get(sash, sash) if TRIM.get(sash, sash) in P else "brown"]
        band = box(7, top + 9, 25, top + 10) & body
        c.part(band, sm, sep=True, style="flat")
        c.part(path([(17, top + 11), (18, top + 15)], 0.8) | path([(18.5, top + 11), (21, top + 14)], 0.8), sm, sep=True, style="flat")

    if p.get("chains"):
        for t in np.linspace(0, 1, 7):
            x, y = 9 + 14 * t, top + 3 + 6 * (1 - abs(t - 0.5) * 2) * 0.5
            c.part(ring(x, y, 0.5, 1.4), mt, sep=True, style="flat")

    # hood or collar
    if hood:
        hm = ell(16, 7, 7, 6.5) | poly([(9, 8), (23, 8), (24, 12), (8, 12)])
        c.part(hm, cl, sep=True, bands=(0.12, 0.3, 0.75))
        opening = ell(16, 8.5, 4, 4.2) & (_Y > 4)
        c.fill(opening, cl[0])
        c.fill(opening & ~shift(opening, 0, -1), mix(cl[0], OUT, 0.6))
        if eye:
            g = hexc(eye)
            c.px(14, 9, g); c.px(17, 9, g)
        # trim around the hood face
        rim = grow(opening) & ~opening & hm & (_Y > 3)
        c.fill(rim, hexc("ffffff") if rainbow else tr[3] if p.get("trim") in ("gold", "crimson", "bone", "red") else cl[3])
    else:
        coll = poly([(10, 7), (16, 13), (22, 7), (23, 10), (16, 16), (9, 10)])
        neck = poly([(12, 7.5), (20, 7.5), (16, 12)])
        c.part(coll, tr, sep=True, style="flat")
        c.fill(neck, cl[0])
        c.sep(neck)
    if sh == "feathers":
        for sx in (-1, 1):
            f = poly([(16 + sx * 6, 9), (16 + sx * 12, 10), (16 + sx * 13.5, 16), (16 + sx * 10, 14), (16 + sx * 8, 15)])
            c.part(f, P["moth"] if p.get("cloth") != "moth" else P["brown"], sep=True, style="flat")
            c.line([(16 + sx * 9, 11), (16 + sx * 11, 15)], P["brown"][0])
    elif sh == "bone":
        for sx in (-1, 1):
            skull(c, 16 + sx * 9, 11.5, 7, P["bone"], eye=eye)
    elif sh == "spikes":
        for sx in (-1, 1):
            pad = ell(16 + sx * 8.5, 12, 4.2, 3.2)
            c.part(pad, mt, sep=True)
            for k in (0, 1):
                bx = 16 + sx * (6.5 + k * 3.5)
                c.part(poly([(bx - 1.3, 10), (bx + sx * 1.5, 4 + k * 2), (bx + 1.3, 10)]), P["silver"], sep=True, style="flat")
    if p.get("clasp"):
        gem_at(c, 16, 12 if hood else 13, 1.7, mt if not rainbow else P["pearl"])
    return c.img()


# ----------------------------------------------------------------------------------------------- rarity
def _halo(img, color, alphas):
    a = np.array(img)
    cur = a[..., 3] > 0
    out = np.zeros_like(a)
    for alpha in alphas:
        g = grow(cur)
        rim = g & ~cur
        for y, x in zip(*np.nonzero(rim)):
            col = color(x, y) if callable(color) else color
            out[y, x] = col[:3] + (alpha,)
        cur = g
    base = Image.fromarray(out, "RGBA")
    base.alpha_composite(img)
    return base


def _spots(img, n, rng, clear=2, near=5):
    a = np.array(img)[..., 3] > 0
    spots, tries = [], 0
    while len(spots) < n and tries < 1500:
        tries += 1
        x, y = rng.randint(2, S - 3), rng.randint(2, S - 3)
        if a[max(0, y - clear):y + clear + 1, max(0, x - clear):x + clear + 1].any():
            continue
        if not a[max(0, y - near):y + near + 1, max(0, x - near):x + near + 1].any():
            continue
        if any(abs(x - sx) + abs(y - sy) < 7 for sx, sy in spots):
            continue
        spots.append((x, y))
    return spots


def _star(img, x, y, col, big=False):
    px = img.load()
    def put(xx, yy, c):
        if 0 <= xx < S and 0 <= yy < S and px[xx, yy][3] < 200:
            px[xx, yy] = c
    put(x, y, (255, 255, 255, 255))
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        put(x + dx, y + dy, col[:3] + (230,))
    if big:
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            put(x + dx, y + dy, col[:3] + (120,))


def dress(img, rarity, seed):
    """the rarity cue: a sparkle for Rare, a soft halo for Epic and up, a rainbow halo for God"""
    rng = random.Random(seed)
    if rarity == "Rare":
        for x, y in _spots(img, 1, rng):
            _star(img, x, y, hexc("8ec4ff"))
    elif rarity == "Epic":
        img = _halo(img, hexc("c58bff"), (110, 40))
        for x, y in _spots(img, 2, rng):
            _star(img, x, y, hexc("d8b0ff"))
    elif rarity == "Legendary":
        img = _halo(img, hexc("ffb347"), (140, 70, 25))
        for x, y in _spots(img, 3, rng):
            _star(img, x, y, hexc("ffe08a"), True)
    elif rarity == "God":
        img = _halo(img, lambda x, y: hsv(math.atan2(y - 16, x - 16) / (2 * math.pi), 0.7, 1.0), (175, 105, 45))
        for x, y in _spots(img, 4, rng, 1):
            _star(img, x, y, hexc("ffffff"), True)
    return img


# ----------------------------------------------------------------------------------------------- potions
GLASS = rp("5e6a8a", "8e9cb8", "c4d0e2", "e6eef6", "ffffff")


def draw_potion(liquid):
    """a round flask tipped on the diagonal, corked, like the reference's potion row"""
    c = Canvas()
    lq = P[liquid]
    body = ell(11.5, 20.5, 8.2, 8.2)
    neck = seg(15.5, 16.5, 22.5, 9.5, 2.5)
    lip = seg(21.5, 10.5, 23.5, 8.5, 3.3)
    cork = seg(24, 8, 27.5, 4.5, 2.3)
    c.part(neck, GLASS, sep=False, light=(0.7, 0.7), bands=(0.2, 0.4, 0.7))
    glass = body
    c.part(glass, GLASS, sep=True, bands=(0.15, 0.35, 0.8))
    # the liquid settles level in the bowl
    fill = body & shrink(body) & (_Y >= 16)
    c.part(fill, lq, sep=False, light=(0.6, 0.8), bands=(0.18, 0.4, 0.82), shine=False)
    surf = fill & ~shift(fill, 0, -1)
    c.fill(surf, lq[4])
    # glass highlight streak and bubbles
    c.line([(5, 19), (5, 17), (7, 15)], hexc("ffffff"))
    c.px(8, 14, GLASS[3])
    for x, y, k in ((15, 23, 3), (11, 20, 4), (16, 19, 3)):
        c.px(x, y, lq[k])
    c.part(lip, GLASS, sep=True, style="flat")
    c.part(cork, P["wood"] if liquid == "rgem" else P["sack"], sep=True, light=(0.6, 0.8))
    c.px(26, 5, P["sack"][4]); c.px(25, 7, P["wood"][1])
    # a little label tag on a string
    return c.img()


def potion_icons():
    sheet = Image.new("RGBA", (64, 32), (0, 0, 0, 0))
    sheet.alpha_composite(draw_potion("rgem"), (0, 0))
    sheet.alpha_composite(draw_potion("bgem"), (32, 0))
    return sheet


DRAW = {"Robe": draw_robe, "Staff": draw_staff, "Spellbook": draw_book, "Mask": draw_mask}
