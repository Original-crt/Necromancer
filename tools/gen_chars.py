#!/usr/bin/env python3
"""Character and creature sprites for Necromancer (imported by gen_art.py).

Sprites are authored as fill-only character maps: every letter names a material, and a material is a
four-tone ramp with hue-shifted shadows (cool / violet) and warm highlights. Shading is computed from
the shape itself with a light from the top-left, and a tinted dark outline is added around the
silhouette automatically, so every animation frame is shaded and outlined consistently.

Luminance rules (raised minions are re-coloured by a shader that maps luminance to violet):
outline < 0.16, body tones 0.17..0.84, eyes / specular glints > 0.85.

Frame layouts:
  monsters   4 frames: a move cycle f0..f3, f0 is also the standing pose (slime: f2 is the flattest).
  heroes     4 frames: walk A, walk B, wind-up (weapon raised), strike (weapon thrust forward).
  necro_anim 8 frames: idle 1, idle 2, walk x4, cast, raise.
Everything faces right except the wolf, which faces left.
"""
import colorsys
import math
import os
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sprites")
os.makedirs(OUT, exist_ok=True)


# ---------------------------------------------------------------- colour
def lum(c):
    return (0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]) / 255.0


def hx(s):
    s = s.lstrip("#")
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4))


def _hue_toward(h, target, amt):
    d = (target - h + 0.5) % 1.0 - 0.5
    step = max(-abs(d), min(abs(d), amt if d > 0 else -amt))
    return (h + step) % 1.0


def _from_hls(h, l, s):
    r, g, b = colorsys.hls_to_rgb(h, max(0, min(1, l)), max(0, min(1, s)))
    return (round(r * 255), round(g * 255), round(b * 255))


def clamp_lum(c, lo, hi):
    h, l, s = colorsys.rgb_to_hls(*[v / 255 for v in c])
    for _ in range(60):
        lc = lum(c)
        if lc < lo:
            l += 0.01
        elif lc > hi:
            l -= 0.01
        else:
            break
        c = _from_hls(h, l, s)
    return c


SHADOW_HUE = 0.72   # violet
LIGHT_HUE = 0.13    # warm yellow


SHADOW_C = (46, 24, 98)     # violet the shadows lean into
LIGHT_C = (255, 244, 206)    # warm light the highlights lean into


def _mix(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def _mul(a, k):
    return tuple(min(255, round(v * k)) for v in a)


def ramp(base, spread=1.0, shift=1.0, lo=0.17, hi=0.84, sat=1.0, hl=1.0):
    """Four tones (deep shadow, shadow, base, highlight) around base. Shadows darken and lean violet,
    highlights lighten and lean warm. spread scales the contrast, shift the hue lean."""
    if isinstance(base, str):
        base = hx(base)
    if sat != 1.0:
        g = sum(base) / 3
        base = tuple(max(0, min(255, round(g + (v - g) * sat))) for v in base)
    sp = spread
    t1 = _sat(_rot(_mix(_mul(base, 1 - 0.17 * sp), SHADOW_C, 0.06 * shift), SHADOW_HUE, 0.035 * shift), 1.08)
    t0 = _sat(_rot(_mix(_mul(base, 1 - 0.36 * sp), SHADOW_C, 0.12 * shift), SHADOW_HUE, 0.075 * shift), 1.12)
    t3 = _rot(_mix(base, LIGHT_C, 0.36 * sp * hl), LIGHT_HUE, 0.03 * shift)
    return [clamp_lum(c, lo, hi) for c in (t0, t1, base, t3)]


def _rot(c, target, amt):
    h, l, s = colorsys.rgb_to_hls(*[v / 255 for v in c])
    return _from_hls(_hue_toward(h, target, amt), l, s)


def _sat(c, k):
    g = sum(c) / 3
    return tuple(max(0, min(255, round(g + (v - g) * k))) for v in c)


def outline_of(c, target=0.075):
    """A very dark, violet-leaning version of colour c, used to outline it."""
    h, l, s = colorsys.rgb_to_hls(*[v / 255 for v in c])
    h = _hue_toward(h, SHADOW_HUE, 0.12)
    s = min(1, max(s, 0.35))
    l = min(l, 0.2)
    c2 = _from_hls(h, l, s)
    while lum(c2) > target and l > 0:
        l -= 0.01
        c2 = _from_hls(h, l, s)
    return c2


# ---------------------------------------------------------------- materials
class Mat:
    """A material: a ramp plus how a letter uses it. tone=None means shaded automatically."""

    def __init__(self, tones, tone=None, outline=True, group=None, ol=None, bias=0.0):
        self.tones = tones
        self.tone = tone
        self.outline = outline
        self.group = group if group is not None else id(tones)
        self.ol = ol            # explicit outline colour
        self.bias = bias        # shifts automatic shading up (+) or down (-)


def solid(c, outline=True, ol=None):
    if isinstance(c, str):
        c = hx(c)
    return Mat([c], tone=0, outline=outline, ol=ol)


def mats(r, letters, group=None, ol=None, bias=0.0):
    """Material letters for one ramp: letters[0] auto-shaded, letters[1..4] fixed tones 0..3."""
    g = group if group is not None else id(r)
    d = {letters[0]: Mat(r, None, group=g, ol=ol, bias=bias)}
    for i, ch in enumerate(letters[1:]):
        if ch != " ":
            d[ch] = Mat(r, i, group=g, ol=ol)
    return d


LIGHT = (-0.62, -0.78, 0.55)
_ln = math.sqrt(sum(v * v for v in LIGHT))
LIGHT = tuple(v / _ln for v in LIGHT)


def render(rows, pal, outline=None, w=None, h=None, thresholds=(1.05, -0.35, -1.25), gaps=False):
    """rows: list of strings. pal: letter -> Mat. Returns an RGBA image (auto-shaded and outlined)."""
    H = h or len(rows)
    W = w or max(len(r) for r in rows)
    grid = [[None] * W for _ in range(H)]
    for y, row in enumerate(rows[:H]):
        for x, ch in enumerate(row[:W]):
            if ch in pal:
                grid[y][x] = pal[ch]
            elif ch != "." and ch != " ":
                raise KeyError("unknown letter %r" % ch)
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()

    # shading per group
    groups = {}
    for y in range(H):
        for x in range(W):
            m = grid[y][x]
            if m is not None and m.tone is None:
                groups.setdefault(m.group, []).append((x, y))
    shade_tone = {}
    for g, pts in groups.items():
        # occupancy of the whole group (fixed tones of the same ramp count as part of the shape)
        occ = [[0.0] * (W + 4) for _ in range(H + 4)]
        for y in range(H):
            for x in range(W):
                m = grid[y][x]
                if m is not None and m.group == g:
                    occ[y + 2][x + 2] = 1.0
        # two box blurs -> a soft height field
        for _ in range(2):
            nb = [[0.0] * (W + 4) for _ in range(H + 4)]
            for y in range(1, H + 3):
                for x in range(1, W + 3):
                    s = 0.0
                    for dy in (-1, 0, 1):
                        for dx in (-1, 0, 1):
                            s += occ[y + dy][x + dx] * (2 if dx == 0 and dy == 0 else 1)
                    nb[y][x] = s / 10.0
            occ = nb
        ys = [p[1] for p in pts]
        xs = [p[0] for p in pts]
        y0, y1 = min(ys), max(ys)
        x0, x1 = min(xs), max(xs)
        spy = max(1, y1 - y0)
        spx = max(1, x1 - x0)

        def inside(xx, yy):
            return 0 <= xx < W and 0 <= yy < H and grid[yy][xx] is not None and grid[yy][xx].group == g

        for (x, y) in pts:
            up, dn = not inside(x, y - 1), not inside(x, y + 1)
            lf, rt = not inside(x - 1, y), not inside(x + 1, y)
            d = up * 1.0 + lf * 0.75 - dn * 1.0 - rt * 0.85
            # second ring: a pixel just inside the lit edge stays mid, just inside the dark edge darkens a bit
            if not dn and not inside(x, y + 2) and not up:
                d -= 0.35
            if not rt and not inside(x + 2, y) and not lf:
                d -= 0.25
            d += 0.7 * (0.5 - (y - y0) / spy) + 0.3 * (0.5 - (x - x0) / spx)
            d += grid[y][x].bias
            t0, t1, t2 = thresholds
            tone = 3 if d > t0 else 2 if d > t1 else 1 if d > t2 else 0
            shade_tone[(x, y)] = tone

    for y in range(H):
        for x in range(W):
            m = grid[y][x]
            if m is None:
                continue
            if m.tone is not None:
                c = m.tones[min(m.tone, len(m.tones) - 1)]
            else:
                c = m.tones[shade_tone[(x, y)]]
            px[x, y] = c + (255,)

    # outline: transparent pixels touching an outlined fill (4-neighbourhood)
    add = []
    for y in range(H):
        for x in range(W):
            if grid[y][x] is not None:
                continue
            cands = []
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                xx, yy = x + dx, y + dy
                if 0 <= xx < W and 0 <= yy < H and grid[yy][xx] is not None and grid[yy][xx].outline:
                    cands.append(grid[yy][xx])
            if cands and gaps:
                def filled(xx, yy):
                    return 0 <= xx < W and 0 <= yy < H and grid[yy][xx] is not None
                # a one-pixel slit between two limbs stays open (negative space)
                if (filled(x - 1, y) and filled(x + 1, y) and not filled(x, y - 1)) or \
                        (filled(x - 1, y) and filled(x + 1, y) and not filled(x, y + 1)):
                    if y >= 6:
                        cands = []
            if cands:
                m = cands[0]
                if outline is not None:
                    c = outline
                elif m.ol is not None:
                    c = m.ol
                else:
                    c = outline_of(m.tones[0])
                add.append((x, y, c))
    for x, y, c in add:
        px[x, y] = c + (255,)
    return img


# ---------------------------------------------------------------- composition helpers
def canvas(w, h):
    return [["."] * w for _ in range(h)]


def paint(cv, rows, dx=0, dy=0):
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch == "." or ch == " ":
                continue
            yy, xx = y + dy, x + dx
            if 0 <= yy < len(cv) and 0 <= xx < len(cv[0]):
                cv[yy][xx] = ch
    return cv


def rows_of(cv):
    return ["".join(r) for r in cv]


def compose(w, h, *layers):
    """layers: (rows, dx, dy) painted in order."""
    cv = canvas(w, h)
    for layer in layers:
        if layer is None:
            continue
        rows, dx, dy = layer if len(layer) == 3 else (layer[0], 0, 0)
        paint(cv, rows, dx, dy)
    return rows_of(cv)


def mirror(rows):
    return [r[::-1] for r in rows]


def strip(frames):
    w, h = frames[0].size
    img = Image.new("RGBA", (w * len(frames), h), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        img.paste(f, (i * w, 0))
    return img


def save(img, name):
    img.save(os.path.join(OUT, name))


def merge(*dicts):
    out = {}
    for d in dicts:
        out.update(d)
    return out


# ================================================================ shared palettes
OUT_K = hx("1a1424")                 # neutral outline / interior line
EYE_W = (255, 255, 246)              # white glint (> 0.85)
GLOW_G = (178, 255, 160)             # spectral green core (> 0.85)
GLOW_g = (84, 222, 120)              # spectral green
RED_EYE = (255, 74, 74)
SKIN = ramp("e8b08c")
STEEL = ramp("8f98aa")
GOLD = ramp("f2c23c")
LEATHER = ramp("8a5a3a")
DLEATHER = ramp("5e3e2c", lo=0.17)
WOOD = ramp("9a6a40")
BONE = ramp("d6cdb4", hi=0.82)

BASE = {
    "k": solid(OUT_K),
    "w": solid(EYE_W, outline=False),
    "W": solid(EYE_W),
    "r": solid(RED_EYE, outline=False),
}


# ================================================================ slime
def slime_rows(a, b, bottom=14, cx=7.5, eye_dy=None, lean=0):
    cv = canvas(16, 16)
    top = bottom - b + 1
    for y in range(top, bottom + 1):
        t = (bottom - y + 0.5) / b             # 0 at bottom .. 1 at top
        hw = a * max(0, 1 - t ** 2.4) ** (1 / 2.4)
        xs = [x for x in range(16) if abs(x + 0.5 - cx - lean * t) <= hw]
        for x in xs:
            cv[y][x] = "G"
    # base band (tone 0) along the bottom row, darker underside
    for x in range(16):
        if cv[bottom][x] == "G":
            cv[bottom][x] = "1"
    ey = bottom - max(2, round(b * 0.5)) if eye_dy is None else bottom - eye_dy
    ex = round(cx + 0.5)
    for x in (ex - 1, ex + 2):
        cv[ey][x] = "k"
        cv[ey - 1][x] = "k"
        cv[ey - 1][x] = "k"
    cv[ey - 1][ex - 1] = "w"
    cv[ey - 1][ex + 2] = "w"
    # specular streak upper-left
    sy = top + 1
    row = [x for x in range(16) if cv[sy][x] != "."]
    if row:
        cv[sy][row[0] + 1] = "W"
        if top + 2 <= bottom:
            r2 = [x for x in range(16) if cv[sy + 1][x] != "."]
            cv[sy + 1][r2[0] + 1] = "4"
    return rows_of(cv)


SLIME_R = ramp("5fbf4a")
SLIME_P = merge(BASE, mats(SLIME_R, "G1234"))
save(strip([render(slime_rows(6.6, 8), SLIME_P),
            render(slime_rows(5.6, 10, lean=0.6), SLIME_P),
            render(slime_rows(7.6, 6), SLIME_P),
            render(slime_rows(7.1, 7), SLIME_P)]), "slime.png")


# ================================================================ humanoids
# Legs for the 4-frame walk (rows 11..15). 'p' near leg, 'o' far leg, 'q' near boot, 'Q' far boot.
LEGS = [
    [".....op.pp.....",      # f0 standing
     ".....oo.pp.....",
     ".....oo.pp.....",
     ".....QQ.qqq....",],
    ["......pp.......",      # f1 stride: near leg forward, far leg back
     ".....oo.pp.....",
     "....oo...pp....",
     "....QQ...qqq...",],
    [".....oppp......",      # f2 passing: near leg under the body, far leg lifted behind
     ".....oopp......",
     "....QQ.pp......",
     ".......qqq.....",],
    ["......pp.......",      # f3 stride: far leg forward, near leg back
     ".....pp.oo.....",
     "....pp...oo....",
     "....qq...QQQ...",],
]
BOB = [0, 1, 0, 1]
ARM_SWING = [0, -1, 0, 1]    # near hand moves back / forward with the stride (x offset)


def humanoid(head, torso, near_arm, far_arm=None, legs=LEGS, weapon=None, extra=None, frames=4,
             bob=BOB, swing=ARM_SWING, size=16):
    """Builds the 4 walk frames as char maps. Arms/weapon/torso/head are full-frame row lists."""
    out = []
    for f in range(frames):
        b = bob[f]
        s = swing[f]
        layers = []
        if far_arm:
            layers.append((far_arm, -s, b))
        layers.append((legs[f], 0, 11))
        layers.append((torso, 0, b))
        layers.append((head, 0, b))
        if weapon:
            wv = weapon[f] if isinstance(weapon[0], list) else weapon
            layers.append((wv, s, b))
        layers.append((near_arm, s, b))
        if extra:
            layers.append((extra[f] if isinstance(extra[0], list) else extra, 0, b))
        out.append(compose(size, size, *layers))
    return out


def leg_mats(pants, boots):
    return merge(mats(pants, "p"), {"o": Mat(pants, 1, group=id(pants))},
                 {"q": Mat(boots, 1), "Q": Mat(boots, 0)})


# ---------------------------------------------------------------- bandit
BANDANA = ramp("b8323a")
CLOAK_BR = ramp("7a5236")
SCARF = ramp("4a3a44", lo=0.17)
PANTS_BR = ramp("6a5a50")
BANDIT_P = merge(BASE, mats(BANDANA, "R1234"), mats(SKIN, "f1234"), mats(CLOAK_BR, "n1234"),
                 mats(SCARF, "m"), mats(STEEL, "a  ;:"), mats(DLEATHER, "d6789"),
                 leg_mats(PANTS_BR, DLEATHER))
BANDIT_HEAD = [
    "................",
    "......RRRR......",
    ".....RRRRRR.....",
    "....RRRRRRRR....",
    "...R.fffffff....",
    "..R..ffkffkf....",
    ".....mmmmmmm....",
    "......mmmmm.....",
]
BANDIT_TORSO = [
    "", "", "", "", "", "", "", "",
    ".....nnnnnn.....",
    ".....nnmmnn.....",
    ".....n8888n.....",
    ".....nnnnnn.....",
]
BANDIT_FAR = ["", "", "", "", "", "", "", "",
              "....n...........",
              "....n...........",
              "....f..........."]
BANDIT_NEAR = ["", "", "", "", "", "", "", "",
               "...........n....",
               "...........n....",
               "...........f...."]
BANDIT_KNIFE = ["", "", "", "", "", "", "", "",
                "............:...",
                "............;...",
                "...........6....", ]
save(strip([render(r, BANDIT_P) for r in humanoid(BANDIT_HEAD, BANDIT_TORSO, BANDIT_NEAR, BANDIT_FAR,
                                                  weapon=BANDIT_KNIFE)]), "bandit.png")


def cloth(r, auto, arm, far, *fixed):
    """Letters for a cloth ramp: auto (torso), arm (near arm, own shading group), far (far arm, shadow
    tone), then fixed tones 0..3."""
    d = {auto: Mat(r, None, group=("t", id(r))), arm: Mat(r, None, group=("a", id(r))),
         far: Mat(r, 1, group=("f", id(r)))}
    for i, ch in enumerate(fixed):
        if ch != " ":
            d[ch] = Mat(r, i, group=("t", id(r)))
    return d


def skin_mats(r=SKIN):
    return cloth(r, "f", "F", "e", "1", "2", "3", "4")


E = ["", "", "", "", "", "", ""]     # seven empty rows (prefix for row lists)


def far_arm(c, hand="e", x=4, top=7):
    return [""] * top + [("." * x) + c] * 3 + [("." * x) + hand]


def near_arm(c, hand="F", x=11, top=7):
    return [""] * top + [("." * x) + c] * 3 + [("." * x) + hand]


# ---------------------------------------------------------------- villager
HAIR_BR = ramp("7a4c2e")
SHIRT_BL = ramp("4f86c6")
APRON = ramp("c8a878")
PANTS_V = ramp("7a6450")
BOOTS = ramp("4e3628")
VILLAGER_P = merge(BASE, skin_mats(), mats(HAIR_BR, "h1234"), cloth(SHIRT_BL, "c", "C", "x", "5", "6", "7", "8"),
                   mats(APRON, "t"), leg_mats(PANTS_V, BOOTS))
VILLAGER = humanoid(
    ["", "......hhhh......", ".....hhhhhhh....", ".....hhhhhff....", ".....hfkffkf....", ".....hfffff4....",
     "......ffff......"],
    E + [".....cccccc.....", ".....cccccc.....", ".....cccccc.....", ".....tttttt....."],
    near_arm("C"), far_arm("x"))
save(strip([render(r, VILLAGER_P) for r in VILLAGER]), "villager.png")

# ---------------------------------------------------------------- elder (white hair and beard, grey robe, staff)
HAIR_W = ramp("dcd8cc", hi=0.83)
ROBE_G = ramp("8a8c9c")
ELDER_P = merge(BASE, skin_mats(), mats(HAIR_W, "h1234"), cloth(ROBE_G, "a", "A", "x", "5", "6", "7", "8"),
                mats(WOOD, "n"), {"q": Mat(BOOTS, 1), "Q": Mat(BOOTS, 0)})
ROBE_LEGS = [
    ["....aaaaaaa.....", "....aaaaaaa.....", "....aaaaaaaa....", ".....QQ.qqq....."],
    ["....aaaaaaa.....", "....aaaaaaaa....", "...aaaaaaaaa....", "....QQ....qqq..."],
    ["....aaaaaaa.....", "....aaaaaaa.....", "....aaaaaaa.....", "......Qqqq......"],
    ["....aaaaaaa.....", "...aaaaaaaa.....", "...aaaaaaaaa....", "....qq....QQQ..."],
]
ELDER = humanoid(
    ["", "......hhhh......", ".....hhhhhh.....", ".....hhffff.....", ".....hfkffkf....", ".....hhfff2h....",
     ".....hhhhhhh....", "......hhhhh.....", ".......hhh......", "........h......."],
    E + ["....aaaaaaa.....", "....aaaaaaa.....", "....aa8888a.....", "....aaaaaaa....."],
    near_arm("A", x=11) , far_arm("x", x=3), legs=ROBE_LEGS,
    weapon=["", "", "", "...........nnn..", "............n...", "............n...", "............n...",
            "............n...", "............n...", "", "", "............n...", "............n...",
            "............n...", "............n..."])
save(strip([render(r, ELDER_P) for r in ELDER]), "elder.png")

# ---------------------------------------------------------------- guard (helmet, red tabard, spear)
TABARD_R = ramp("b4363c")
GUARD_P = merge(BASE, skin_mats(), mats(STEEL, "s1234"), cloth(TABARD_R, "c", "C", "x", "5", "6", "7", "8"),
                mats(STEEL, "a", group="arm"), {"A": Mat(STEEL, 1, group="arm")}, mats(GOLD, "y"),
                mats(WOOD, "n"), leg_mats(ramp("6c6878"), BOOTS))
GUARD = humanoid(
    ["", "......ssss......", ".....ssssss.....", "....ssssssss....", ".....s1fkffkf...", ".....sffff1f....",
     "......ffff......"],
    E + [".....ssssss.....", ".....ccyycc.....", ".....ccyycc.....", ".....cccccc....."],
    near_arm("a", "F"), far_arm("A"),
    weapon=["............s...", "...........sss..", "............s...", "............n...", "............n...",
            "............n...", "............n...", "............n...", "............n...", "............n...",
            "", "............n...", "............n...", "............n..."])
save(strip([render(r, GUARD_P) for r in GUARD]), "guard.png")

# ---------------------------------------------------------------- archer (green hood, bow)
HOOD_G = ramp("6e7a4a", sat=0.75)
TUNIC_G = ramp("7a6a4c", sat=0.8)
ARCHER_P = merge(BASE, skin_mats(), mats(HOOD_G, "h1234"), cloth(TUNIC_G, "c", "C", "x", "5", "6", "7", "8"),
                 mats(LEATHER, "t"), mats(WOOD, "n"), solid((222, 214, 190), outline=False) and {"|": solid((214, 206, 180), outline=False)},
                 leg_mats(ramp("6e5a44"), BOOTS))
ARCHER = humanoid(
    ["", "......hhhh......", ".....hhhhhh.....", "....hhhhhhhh....", "....hhfkffkf....", "....hhffff4f....",
     ".....hhfff......"],
    E + [".....cccccc.....", ".....ctcccc.....", ".....cctccc.....", ".....tttttt....."],
    near_arm("C"), far_arm("x"),
    weapon=["", "", "............n...", ".............n..", ".............n|.", "..............n.", "..............n.",
            "..............n.", "..............n.", ".............n|.", ".............n..", "............n..."])
save(strip([render(r, ARCHER_P) for r in ARCHER]), "archer.png")


# ---------------------------------------------------------------- skeletons
SK_LEGS = [
    ["......b...b.....", "......b...b.....", "......b...b.....", ".....bb...bb...."],
    [".......b..b.....", "......B....b....", ".....B.....b....", "....BB.....bb..."],
    [".......bbB......", ".......b.B......", ".......b..B.....", "......bb.BB....."],
    [".......b..B.....", "......b....B....", ".....b.....B....", "....bb.....BB..."],
]
RUST = ramp("8a8478")
SHIELD_W = ramp("6a4a3a")
SK_P = merge(BASE, mats(BONE, "b1234"), {"B": Mat(BONE, 1, group="far")}, mats(STEEL, "s1234"),
             mats(SHIELD_W, "d"), mats(RUST, "a"), mats(GOLD, "y"), mats(WOOD, "n"),
             {"|": solid((214, 206, 180), outline=False)})
SK_HEAD = ["", "......bbbb......", ".....bbbbbb.....", ".....bkrbkr.....", ".....bbb2bb.....", "......bkbkb.....",
           "........b......."]
SK_TORSO = E + ["......bbbbb.....", "......bkbkb.....", "......bbbbb.....", "........b.......", ".......bbb......"]
SKW = humanoid(SK_HEAD, SK_TORSO,
               ["", "", "", "", "", "", "", "............b...", "............b...", "............b...", "...........yby.."],
               ["", "", "", "", "", "", "", ".ddd............", "dd4dd...........", "d4ssd...........", "ddsdd...........",
                ".ddd............"],
               legs=SK_LEGS,
               weapon=["", "", "", "............W...", "............4...", "............4...", "............3...",
                       "............3...", "............3..."])
save(strip([render(r, SK_P, gaps=True) for r in SKW]), "skeleton_warrior.png")
SKA = humanoid(SK_HEAD, SK_TORSO,
               ["", "", "", "", "", "", "", "............b...", "............bb..", ".............b..", ".............b.."],
               ["", "", "", "", "", "", "", "....B...........", "....B...........", "....B...........", "....B..........."],
               legs=SK_LEGS,
               weapon=["", "", "............n...", ".............n..", ".............n|.", "..............n.",
                       "..............n.", "..............n.", "..............n.", ".............n|.", ".............n..",
                       "............n..."])
save(strip([render(r, SK_P, gaps=True) for r in SKA]), "skeleton_archer.png")


# ---------------------------------------------------------------- multi-leg helper
def leg_line(cv, x0, y0, x1, y1, ch):
    n = max(1, y1 - y0)
    for i in range(n + 1):
        y = y0 + i
        x = round(x0 + (x1 - x0) * i / n)
        if 0 <= y < len(cv) and 0 <= x < len(cv[0]):
            cv[y][x] = ch


# ---------------------------------------------------------------- wolf (faces LEFT)
FUR = ramp("7c8698", sat=0.9)
FUR_L = ramp("b8bcc6")
WOLF_P = merge(BASE, mats(FUR, "a1234"), {"A": Mat(FUR, 0, group="farleg"), "d": Mat(FUR, 1)},
               mats(FUR_L, "m1234"), {"n": solid((30, 22, 36))})
WOLF_BODY = [
    "",
    "",
    "",
    "..a.a...........",
    "..aaa...........",
    ".aaaaad.........",
    ".araaaaddddd....",
    "nmmaaaaaaaaadd..",
    ".mmmaaaaaaaaaaa.",
    "...mmaaaaaaaaa..",
    "....mmmaaaaaaa..",
]
WOLF_LEGS = [
    ["....aA....aA....", "....aA....aA....", "....aA....aA....", "...aaA...aaA...."],
    ["....aA....Aa....", "...a.A....A.a...", "...a..A..A...a..", "..aa.AA.AA..aa.."],
    ["....aA....aA....", "....aA...aA.....", "...a.A...aA.....", "..aa.AA.aaA....."],
    ["....Aa....aA....", "...A.a....a.A...", "...A..a..a...A..", "..AA.aa.aa..AA.."],
]
WOLF_TAILS = [["...............a", "..............a.", "..............a."],
              ["", "..............aa", "...............a"]]


def wolf_frame(f):
    b = [0, 0, 1, 0][f]
    cv = canvas(16, 16)
    paint(cv, WOLF_LEGS[f], 0, 11)
    paint(cv, WOLF_BODY, 0, b)
    paint(cv, WOLF_TAILS[f % 2], 0, 6 + b)
    return rows_of(cv)


save(strip([render(wolf_frame(f), WOLF_P) for f in range(4)]), "wolf.png")


def sym(left_rows, right_rows=None, w=16):
    """Builds a symmetric frame from left halves (w/2 columns); right half mirrors right_rows (or left)."""
    hw = w // 2
    rr = right_rows if right_rows is not None else left_rows
    n = max(len(left_rows), len(rr))
    out = []
    for i in range(n):
        l = (left_rows[i] if i < len(left_rows) else "") + "." * hw
        r = (rr[i] if i < len(rr) else "") + "." * hw
        out.append(l[:hw] + r[:hw][::-1])
    return out


# ---------------------------------------------------------------- bat (4 wing beats)
BAT_FUR = ramp("8a4a8e", sat=0.85)
BAT_WING = ramp("5e3a78", sat=0.9)
BAT_P = merge(BASE, mats(BAT_FUR, "m1234"), mats(BAT_WING, "M5678"))
BAT_BODY = ["", "", "", "", "",
            ".....m..",
            ".....mmm",
            ".....mrm",
            ".....mmm",
            "......mm",
            "......wm",
            "......m."]
BAT_WINGS = [
    ["", "M.......", "MM......", "MMM.....", ".MMM....", "..MMM...", "...MMM..", "....MM..", "....M..."],
    ["", "", "", "", "M.......", "MM......", "MMMM....", ".MMMMM..", "..M.MM..", "........"],
    ["", "", "", "", "", "", "", "....MM..", "...MMM..", "..MMMM..", ".MMM.M..", "MMM.....", "M......."],
    ["", "", "", "", "", "", "", "..MMMM..", "MMMMMM..", "MMM.MM..", "M...M...", "M......."],
]
BAT_BOB = [1, 0, -1, 0]


def bat_frame(f):
    half = compose(8, 16, (BAT_WINGS[f], 0, 0), (BAT_BODY, 0, 0))
    full = sym(half)
    cv = canvas(16, 16)
    paint(cv, full, 0, BAT_BOB[f] + 1)
    return rows_of(cv)


save(strip([render(bat_frame(f), BAT_P) for f in range(4)]), "bat.png")


# ---------------------------------------------------------------- spider (legs scuttle; left and right out of phase)
def polyline(cv, pts, ch):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(n + 1):
            x = round(x0 + (x1 - x0) * i / n)
            y = round(y0 + (y1 - y0) * i / n)
            if 0 <= y < len(cv) and 0 <= x < len(cv[0]):
                cv[y][x] = ch


SPIDER_C = ramp("5a5468", sat=0.9)
SPIDER_LEG = ramp("4a4458")
SPIDER_MARK = ramp("b04aa8")
SPIDER_P = merge(BASE, mats(SPIDER_C, "A1234"), {"l": solid((44, 34, 56), outline=False)}, mats(SPIDER_MARK, "m"))
SPIDER_BODY = ["", "", "", "",
               "......AA",
               ".....AAA",
               ".....AAm",
               ".....AmA",
               ".....AAA",
               "......AA",
               "......lA",
               "......rA",
               ".......A"]
# each leg: (root, knee, foot) per phase offset; phases shift knees and feet
SPIDER_LEGS = [
    ((5, 8), (2, 5), (0, 9)),
    ((5, 9), (2, 8), (0, 12)),
    ((5, 10), (2, 10), (1, 14)),
    ((6, 11), (3, 12), (3, 15)),
]


def spider_half(f):
    cv = canvas(8, 16)
    for i, (root, knee, foot) in enumerate(SPIDER_LEGS):
        ph = (f + i) % 4
        dy = [0, -1, 0, 1][ph]
        dx = [0, 0, 1, 0][ph]
        polyline(cv, [root, (knee[0] + dx, knee[1] + dy), (foot[0] + dx, min(15, foot[1] + (dy if i < 3 else 0)))], "l")
    paint(cv, SPIDER_BODY)
    return rows_of(cv)


def spider_frame(f):
    return sym(spider_half(f), spider_half((f + 2) % 4))


save(strip([render(spider_frame(f), SPIDER_P) for f in range(4)]), "spider.png")


# ---------------------------------------------------------------- heroes (walk A, walk B, wind-up, strike)
def hero(head, torso, far, arms, weapons, legs=(LEGS[0], LEGS[1], LEGS[0], LEGS[1]), bobs=(0, 1, 0, 1),
         extra=None, size=16, legs_y=11):
    """arms / weapons: 4 row lists each (near arm and weapon per frame), drawn over the body."""
    out = []
    for f in range(4):
        b = bobs[f]
        layers = [(far, 0, b), (legs[f], 0, legs_y), (torso, 0, b), (head, 0, b)]
        if extra and extra[f]:
            layers.append((extra[f], 0, b))
        layers += [(weapons[f], 0, b), (arms[f], 0, b)]
        out.append(compose(size, size, *layers))
    return out


# Paladin: plate, blue tabard with a gold sun, a war hammer.
TABARD_B = ramp("3c64b4")
PALADIN_P = merge(BASE, skin_mats(), mats(STEEL, "s1234"), {"S": Mat(STEEL, None, group="arm"), "x": Mat(STEEL, 1, group="far")},
                  cloth(TABARD_B, "c", "C", "X", "5", "6", "7", "8"), mats(GOLD, "y", group="gold"),
                  {"Y": Mat(GOLD, 3, group="gold")}, mats(WOOD, "n"),
                  leg_mats(STEEL, ramp("5a5a6e")))
P_HEAD = ["", "......ssss......", ".....s4ssss.....", ".....yyyyyy.....", ".....sskkkk.....", ".....sss2ss.....",
          "......ssss......"]
P_TORSO = E + ["....sscccss.....", ".....ccYcc......", ".....cyyyc......", ".....ccycc......", ".....ssssss....."]
P_FAR = E + ["", "....x...........", "....x...........", "....x..........."]
P_ARM_IDLE = E + ["", "..........SS....", "..........SS....", "...........SS..."]
P_ARM_UP = ["", "", "", "", "", "..........S.....", "..........S.....", "..........SS....", "..........S....."]
P_ARM_HIT = E + ["", "..........SSSS..", "..........SS....", ""]
P_HAMMER_IDLE = ["", "", "............sss.", "............ss3.", "............222.", ".............n..", ".............n..",
                 ".............n..", ".............n..", ".............n..", ".............n.."]
P_HAMMER_UP = ["..ssss..........", "..sss3..........", "..2222..........", "....n...........", ".....n..........",
               "......n.........", ".......n........", "........n.......", ".........n......"]
P_HAMMER_HIT = E + ["..............ss", "..............ss", "............nnss", "..............22"]
save(strip([render(r, PALADIN_P) for r in hero(P_HEAD, P_TORSO, P_FAR,
                                                [P_ARM_IDLE, P_ARM_IDLE, P_ARM_UP, P_ARM_HIT],
                                                [P_HAMMER_IDLE, P_HAMMER_IDLE, P_HAMMER_UP, P_HAMMER_HIT])]),
     "paladin.png")

# Ranger: hood and leathers, a longbow.
HOOD_R = ramp("2e8a56")
RANGER_P = merge(BASE, skin_mats(), mats(HOOD_R, "h1234"), cloth(ramp("8a6a44"), "c", "C", "x", "5", "6", "7", "8"),
                 mats(GOLD, "y"),
                 mats(LEATHER, "t"), mats(WOOD, "n"), {"|": solid((226, 220, 200), outline=False)},
                 {"a": Mat(STEEL, 3), "A": Mat(STEEL, 2)}, leg_mats(ramp("6e5a44"), BOOTS))
R_HEAD = ["", "......hhhh......", ".....hhhhhh.....", "....hhhhhhhh....", "...hhhfkffkf....", "...hh.ffff4f....",
          "..hh..hfff......"]
R_TORSO = E + [".....hhyhhh.....", ".....cttccc.....", ".....ccttcc.....", ".....tttytt....."]
R_QUIVER = ["", "", "", "...nnW..........", "...nn...........", "....n...........", "....n..........."]
R_FAR = E + ["....x...........", "....x...........", "....x...........", "....e..........."]
R_ARM_IDLE = E + ["...........C....", "...........C....", "...........C....", "...........F...."]
R_ARM_DRAW = E + ["...........C....", "..........CCF...", "................", ""]
R_ARM_LOOSE = E + ["...........C....", "...........CCCF.", "................", ""]
R_BOW_IDLE = ["", "", "............n...", ".............n..", ".............n|.", "..............n.", "..............n.",
              "..............n.", "..............n.", ".............n|.", ".............n..", "............n..."]
R_BOW_DRAW = ["", "", "", "", "..............n.", "..............|n", ".............|.n", "...........aAAAnW",
              ".............|.n", "..............|n", "..............n."]
R_BOW_LOOSE = ["", "", "", "", "..............n.", "..............|n", "..............|n", "..............|n",
               "..............|n", "..............|n", "..............n."]
R_ARROW = E + ["", "................", ""]
save(strip([render(r, RANGER_P) for r in hero(R_HEAD, R_TORSO, [a or b for a, b in zip(R_FAR + [""] * 4, R_QUIVER + [""] * 8)],
                                               [R_ARM_IDLE, R_ARM_IDLE, R_ARM_DRAW, R_ARM_LOOSE],
                                               [R_BOW_IDLE, R_BOW_IDLE, R_BOW_DRAW, R_BOW_LOOSE])]), "ranger.png")

# Duelist: crimson cloak, feathered cap, a rapier.
CLOAK_C = ramp("a8283c")
DOUBLET = ramp("d04a3a")
DUELIST_P = merge(BASE, skin_mats(), mats(CLOAK_C, "R1234"), {"x": Mat(CLOAK_C, 0, group="far")},
                  cloth(DOUBLET, "c", "C", "X", "5", "6", "7", "8"), mats(GOLD, "y"), {"W": solid((250, 250, 244))},
                  {"a": Mat(STEEL, 3, outline=True), "A": Mat(STEEL, 2)}, mats(DLEATHER, "n"),
                  leg_mats(ramp("4e3e4a"), BOOTS))
D_HEAD = ["", "......RRRRR.....", ".....RRRRRRRWW..", "....RRRRRRRRRW..", ".....ffkffkf....", ".....fffff4f....",
          "......ffff......"]
D_TORSO = E + [".....RcccyR.....", "....RRccycR.....", "....RRcccRR.....", "....R.nnnn......"]
D_FAR = E + ["", "...x............", "...x............", ""]
D_ARM_IDLE = E + ["", "..........CC....", "...........C....", "...........F...."]
D_ARM_UP = ["", "", "", "", "", "", "..........C.....", "..........C.....", "..........F....."]
D_ARM_HIT = E + ["", "..........CCCF..", "", ""]
D_RAPIER_IDLE = E + ["", "", "", "..........yFy...", "...........a....", "............a...", "............a...",
                     ".............W.."]
D_RAPIER_UP = ["..W.............", "...a............", "....a...........", ".....a..........", "......a.........",
               ".......a........", "........y.......", ".........y......"]
D_RAPIER_HIT = E + ["", ".............yaW", "", ""]
D_RAPIER_HIT = E + ["", "..............aW", ".............y..", ""]
save(strip([render(r, DUELIST_P) for r in hero(D_HEAD, D_TORSO, D_FAR,
                                                [D_ARM_IDLE, D_ARM_IDLE, D_ARM_UP, D_ARM_HIT],
                                                [D_RAPIER_IDLE, D_RAPIER_IDLE, D_RAPIER_UP, D_RAPIER_HIT])]),
     "duelist.png")


# ---------------------------------------------------------------- the necromancer (8 frames)
# 0-1 idle (breathing, the staff orb pulses), 2-5 walk, 6 cast (staff thrust forward), 7 raise (arms up, green fire).
# Hand-toned: d/p/P/L = robe deep shadow / shadow / base / light.
ROBE = [hx("2e1f4c"), hx("4a3478"), hx("6a4aa8"), hx("9472d0")]
HOOD_IN = hx("140c1e")
PALE = [hx("8c8a9c"), hx("aeaebc"), hx("cfd2cc"), hx("e6eadc")]
NECRO_P = merge(BASE, {"d": Mat(ROBE, 0), "p": Mat(ROBE, 1), "P": Mat(ROBE, 2), "L": Mat(ROBE, 3),
                       "t": solid(hx("7e5cbc")), "v": solid(HOOD_IN), "s": Mat(PALE, 2), "S": Mat(PALE, 1)},
                mats(BONE, "b1234"), {"e": solid(GLOW_G, outline=False), "g": solid(GLOW_g, outline=False),
                                      "G": solid(GLOW_g), "E": solid(GLOW_G)},
                {"q": solid(hx("2c2238")), "Q": solid(hx("201a2c"))})
N_UPPER = ["",
           "......LLLP......",
           ".....LLPPPP.....",
           "....LLPPPPPp....",
           "....LPPpvvvv....",
           "....LPpvevev....",
           "....LPPpvvvp....",
           "...LPPPPpvpPp...",
           "...LPPPgpLPpp...",
           "...LPPPpPLPPp...",
           "...LPPPpPpPPs...",
           "...pddbdddp....."]
N_LOWER = [  # robe skirt and feet (rows 12..14), swaying with the walk
    ["..LPPPPpPPPPp...", "..tttttttttttt..", "....QQ...qqq...."],
    ["..LPPPPpPPPPPp..", ".ttttttttttttt..", "...QQ.....qqq..."],
    ["..LPPPPpPPPPp...", "..tttttttttttt..", "......Qqqq......"],
    [".LPPPPPpPPPPp...", ".ttttttttttttt..", "...qq.....QQQ..."],
]
N_STAFF = ["...........g.g..", "............Ee..", "...........bEeb.", "............bb..", "............b...",
           "............b...", "............b...", "............b...", "............b...", "............b...",
           "............b...", "............b...", "............b...", "............b...", "............b..."]
N_STAFF_BRIGHT = ["..........g..g.g", "...........gEeg.", "...........bEeb."]
# cast: arm thrust forward, staff tipped toward the target, a spark at the orb
N_CAST_ARM = ["", "", "", "", "", "", "", "", ".........LPpp...", ".........LPPPs..", "..........pp...."]
N_CAST_STAFF = ["..............g.", ".............gEe", "............bEeb", ".............bb.", ".............b..",
                "............b...", "............b...", "...........b....", "...........b....", "..........b.....",
                "..........b.....", ".........b......"]
# raise: both arms up, staff lifted high, green fire in the off hand
N_RAISE_ARMS = ["..g.........g.g.", ".gEg.........Ee.", ".geg........bEeb", "..s..........bb.", "..LP.........b..",
                "..LP........sb..", "...LP......Lpb..", "...LP......LPb..", "...........LPb..", "..........LPPb..",
                ".............b..", ".............b..", ".............b..", ".............b.."]


def necro_frame(bob, lower, staff=N_STAFF, arm=None, extra=None, upper=N_UPPER):
    layers = [(lower, 0, 12), (upper, 0, bob)]
    if staff:
        layers.append((staff, 0, bob))
    if arm:
        layers.append((arm, 0, bob))
    if extra:
        layers.append((extra, 0, bob))
    return compose(16, 16, *layers)


N_UPPER_FREE = [r[:9] + "PPp." if 8 <= i <= 10 else r for i, r in enumerate(N_UPPER)]
N_UPPER_FREE[10] = "...LPPPpPpPp...."
N_FRAMES = [
    necro_frame(0, N_LOWER[0]),
    necro_frame(1, N_LOWER[0], extra=N_STAFF_BRIGHT),
    necro_frame(0, N_LOWER[0]),
    necro_frame(1, N_LOWER[1]),
    necro_frame(0, N_LOWER[2]),
    necro_frame(1, N_LOWER[3]),
    necro_frame(0, N_LOWER[1], staff=N_CAST_STAFF, arm=N_CAST_ARM, upper=N_UPPER_FREE),
    necro_frame(0, N_LOWER[0], staff=None, extra=N_RAISE_ARMS, upper=N_UPPER_FREE),
]
save(strip([render(r, NECRO_P) for r in N_FRAMES]), "necro_anim.png")


# ================================================================ 32px figures
def thick_leg(cv, hx_, fx, y0, y1, ch, w=3, foot=2, boot=None, boot_rows=2):
    """A straight leg from the hip (hx_, y0) to the ankle (fx, y1), w px wide, with a foot pointing right."""
    n = max(1, y1 - y0)
    for i in range(n + 1):
        y = y0 + i
        x = round(hx_ + (fx - hx_) * i / n)
        c = boot if (boot and y > y1 - boot_rows) else ch
        for k in range(w):
            if 0 <= x + k < len(cv[0]) and 0 <= y < len(cv):
                cv[y][x + k] = c
    for k in range(foot):
        xx = fx + w + k
        if 0 <= xx < len(cv[0]):
            cv[y1][xx] = boot or ch


def legs32(cv, f, near, far, near_boot, far_boot, hip_near=16, hip_far=12, y0=21, y1=29, w=3, stride=3):
    """4-frame walk: 0 stand, 1 near leg forward, 2 passing (far leg lifted), 3 far leg forward."""
    fn = [hip_near, hip_near + stride, hip_near, hip_near - stride][f]
    ff = [hip_far, hip_far - stride, hip_far + 1, hip_far + stride][f]
    lift_far = 2 if f == 2 else 0
    thick_leg(cv, hip_far, ff, y0, y1 - lift_far, far, w, boot=far_boot)
    thick_leg(cv, hip_near, fn, y0, y1, near, w, boot=near_boot)


# ---------------------------------------------------------------- champion: Aurelion the Dawnblade
CAPE_W = ramp("e8e4dc", hi=0.83)
CHAMP_P = merge(BASE, skin_mats(), mats(GOLD, "y1234"), {"o": Mat(GOLD, 1, group="far"), "O": Mat(GOLD, 0, group="far")},
                {"Y": Mat(GOLD, None, group="arm")}, mats(CAPE_W, "c5678"), mats(STEEL, "s"),
                {"a": Mat(STEEL, 3), "A": Mat(STEEL, 2), "W": solid(EYE_W)}, mats(DLEATHER, "n"),
                {"q": Mat(GOLD, 1, group="boot"), "Q": Mat(GOLD, 0, group="boot2")}, {"R": solid(hx("c83a3a"))})
C_HEAD = [
    "",
    "",
    "..............WW................",
    "............cc4yW...............",
    "...........c.yyyyy..............",
    "............yyyyyyyy............",
    "...........yyyyyyyyyy...........",
    "...........yW4yyyyyyyy..........",
    "...........yyyyfffffff..........",
    "...........yyyfkffffkf..........",
    "...........yyyffffff2f..........",
    "............yyyfffff2...........",
    "............yyyyyyyyy...........",
]
C_TORSO = [
    "", "", "", "", "", "", "", "", "", "", "", "", "",
    "..........yyyyyyyyyyy...........",
    ".........yyyyyyyyyyyyy..........",
    ".........yyyy44yyyyyyy..........",
    ".........yyy4RR4yyyyyy..........",
    ".........yyyy44yyyyyy...........",
    "..........yyyyyyyyyyy...........",
    "..........nnnnn4nnnnn...........",
    "..........yyyyyyyyyyy...........",
    "..........yyyy...yyyy...........",
]
C_CAPE = [  # behind everything, per frame hem
    "", "", "", "", "", "", "", "", "", "", "", "",
    ".........ccc....................",
    "........cccc....................",
    ".......ccccc....................",
    ".......cccc.....................",
    "......ccccc.....................",
    "......ccccc.....................",
    ".....cccccc.....................",
    ".....cccccc.....................",
    ".....ccccccc....................",
    "....cccccccc....................",
    "....ccccccccc...................",
    "....cccccccc....................",
    "...ccccccccc....................",
    "...cccccccc.....................",
]
C_CAPE_HEM = [["...cc.ccc......................", "....c..c......................."],
              ["..ccc.ccc......................", "..c....c........................"],
              ["...cc.ccc......................", "....c..c......................."],
              [".cccc.ccc......................", ".c.....c........................"]]
C_FAR_ARM = ["", "", "", "", "", "", "", "", "", "", "", "", "",
             "........ooo.....................", "........ooo.....................", ".......ooo......................",
             ".......ooo......................", ".......oo.......................", ".......oO......................."]
C_ARM_IDLE = ["", "", "", "", "", "", "", "", "", "", "", "", "",
              "...................YYY..........", "..................YYYYY.........", "..................YYYYY.........",
              "...................YYYY.........", "...................YYYY.........", "....................YYY.........",
              "....................YYY.........", "....................ffff........"]
C_ARM_UP = ["", "", "", "", "", "", "",
            "..................ff............", "..................YYY...........", "..................YYY...........",
            ".................YYYY...........", ".................YYYY...........", "................YYYYY...........",
            "...............YYYYY............", "..................YYY...........", "..................YY............"]
C_ARM_HIT = ["", "", "", "", "", "", "", "", "", "", "", "", "",
             "...................YYY..........", "..................YYYYYY........", "..................YYYYYYYYff......",
             "...................YYYYYYYff.....", "....................YYY.........."]
C_SWORD_IDLE = ["", "", "", "", "",
                "........................W.......", "........................aA......", "........................aA......",
                "........................aA......", "........................aA......", "........................aA......",
                "........................aA......", "........................aA......", "........................aA......",
                "........................aA......", "........................aA......", "........................aA......",
                "......................yyyyyy....", "........................nn......", "........................nn......",
                "........................yy......"]
C_SWORD_UP = ["W...............................", ".aA.............................", "..aA............................",
              "...aA...........................", "....aA..........................", ".....aA.........................",
              "......aA........................", ".......aA.......................", "........aA......................",
              "........yaA.....................", ".........y.ynn..................", "..........y..nn.................",
              "..............y................."]
C_SWORD_HIT = ["", "", "", "", "", "", "", "", "", "", "", "", "", "",
               "...........................y....", "...........................y....",
               "..........................nyaaaW", "..........................nyAAAA",
               "...........................y....", "...........................y...."]


def champion_frame(f, legs_f, arm, sword, bob):
    cv = canvas(32, 32)
    if f == 2:
        paint(cv, sword, 0, bob)
    paint(cv, C_CAPE, 0, bob)
    paint(cv, C_CAPE_HEM[legs_f], 0, 26 + bob)
    paint(cv, C_FAR_ARM, 0, bob)
    legs32(cv, legs_f, "y", "o", "q", "Q", hip_near=16, hip_far=11, y0=22, y1=29)
    paint(cv, C_TORSO, 0, bob)
    paint(cv, C_HEAD, 0, bob)
    if f != 2:
        paint(cv, sword, 0, bob)
    paint(cv, arm, 0, bob)
    return rows_of(cv)


CHAMP = [champion_frame(0, 0, C_ARM_IDLE, C_SWORD_IDLE, 0),
         champion_frame(1, 1, C_ARM_IDLE, C_SWORD_IDLE, 1),
         champion_frame(2, 0, C_ARM_UP, C_SWORD_UP, 0),
         champion_frame(3, 1, C_ARM_HIT, C_SWORD_HIT, 1)]
save(strip([render(r, CHAMP_P) for r in CHAMP]), "champion.png")
