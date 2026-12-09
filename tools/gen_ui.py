#!/usr/bin/env python3
"""UI skin: gold-and-purple frames, cut as nine-slice cells into assets/sprites/ui.png.

Cell layout must match src/Ui.cs (name, rect, slice margins). Every frame is drawn pixel by pixel:
dark ink outline, a bevelled gold rim lit from the top left, a thin purple inner line and a deep violet fill.
Corners carry the ornaments (gems, studs, filigree); edges are plain runs so they stretch cleanly.
"""
import os
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "assets", "sprites", "ui.png")


def hexc(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


INK = hexc("#0d0714")
G0, G1, G2, G3, G4 = hexc("#4a2e10"), hexc("#8a5a1c"), hexc("#c8902e"), hexc("#f0c860"), hexc("#fff2b8")
P0, P1, P2, P3, P4 = hexc("#120a1c"), hexc("#1c1030"), hexc("#2c1848"), hexc("#4a2c78"), hexc("#8a5ccc")
GEM_D, GEM, GEM_L, GEM_H = hexc("#3a1460"), hexc("#7a2cc8"), hexc("#b070ff"), hexc("#f0d8ff")
CLEAR = (0, 0, 0, 0)

img = Image.new("RGBA", (128, 96), CLEAR)
px = img.load()


def put(x, y, c):
    if c is not None:
        px[x, y] = c


def rect(x0, y0, w, h, c):
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            put(x, y, c)


def ring(x0, y0, w, h, i, tl, br):
    """Ring i pixels in from the cell edge: top/left in tl, bottom/right in br."""
    for x in range(x0 + i, x0 + w - i):
        put(x, y0 + i, tl)
        put(x, y0 + h - 1 - i, br)
    for y in range(y0 + i, y0 + h - i):
        put(x0 + i, y, tl)
        put(x0 + w - 1 - i, y, br)
    put(x0 + w - 1 - i, y0 + i, tl if tl == br else G1)
    put(x0 + i, y0 + h - 1 - i, tl if tl == br else G1)


def fill_gradient(x0, y0, w, h, top, bottom):
    for y in range(y0, y0 + h):
        t = (y - y0) / max(1, h - 1)
        c = tuple(int(top[k] + (bottom[k] - top[k]) * t) for k in range(3)) + (255,)
        for x in range(x0, x0 + w):
            put(x, y, c)


def corners(x0, y0, w, h, stamp):
    """stamp(dx, dy) -> colour or None, drawn in the top-left corner and mirrored to the other three."""
    for dy in range(14):
        for dx in range(14):
            c = stamp(dx, dy)
            if c is None:
                continue
            for (sx, sy) in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
                x = x0 + dx if sx > 0 else x0 + w - 1 - dx
                y = y0 + dy if sy > 0 else y0 + h - 1 - dy
                put(x, y, shade_mirror(c, sx, sy))


def shade_mirror(c, sx, sy):
    """Ornaments are lit from the top left: highlights turn to mid gold on the far sides."""
    if c in (G4, G3) and (sx < 0 or sy < 0):
        return G2 if c == G3 else G3
    if c == GEM_H and (sx < 0 or sy < 0):
        return GEM_L
    return c


def gold_frame(x0, y0, w, h, fill_top, fill_bottom, rim=(G3, G1), inner=P3):
    rect(x0, y0, w, h, CLEAR)
    fill_gradient(x0 + 6, y0 + 6, w - 12, h - 12, fill_top, fill_bottom)
    ring(x0, y0, w, h, 0, INK, INK)
    ring(x0, y0, w, h, 1, rim[0], rim[1])
    ring(x0, y0, w, h, 2, G2, G0)
    ring(x0, y0, w, h, 3, INK, INK)
    ring(x0, y0, w, h, 4, inner, P2)
    ring(x0, y0, w, h, 5, G1, G0)
    ring(x0, y0, w, h, 6, P1, P1)


# ---------------------------------------------------------------- PANEL (0,0) 32x32, slice 10
gold_frame(0, 0, 32, 32, P2, P0)
# Corner boss: a forged gold plate holding a violet gem, with a scroll running off along each edge.
BOSS = [
    ".kkkkkkk......",
    "kdlhhhldk.....",
    "klhHGglmkkk...",
    "khHGggemlmlk..",
    "khGgggemkkdl..",
    "khggeemdk..k..",
    "kldeemdk..P...",
    "kmmmddk..P....",
    "kkkkkk..P.....",
    ".k.k..........",
    "..kl..........",
    "..kdk.........",
]
BOSSPAL = {"k": INK, "D": G0, "d": G1, "m": G2, "l": G3, "h": G4, "g": GEM, "G": GEM_L, "H": GEM_H, "e": GEM_D, "P": P4}


def panel_corner(dx, dy):
    if dy < len(BOSS) and dx < len(BOSS[dy]):
        ch = BOSS[dy][dx]
        if ch == "." and (dx, dy) == (0, 0):
            return CLEAR
        return BOSSPAL.get(ch)
    return None


corners(0, 0, 32, 32, panel_corner)
# a gem boss at the top centre is drawn in code (it would stretch); edges stay plain

# ---------------------------------------------------------------- TOOLTIP (32,0) 24x24, slice 7
rect(32, 0, 24, 24, CLEAR)
fill_gradient(35, 3, 18, 18, P2, P0)
ring(32, 0, 24, 24, 0, INK, INK)
ring(32, 0, 24, 24, 1, G3, G1)
ring(32, 0, 24, 24, 2, INK, INK)
ring(32, 0, 24, 24, 3, P3, P2)


def tip_corner(dx, dy):
    m = {(0, 0): CLEAR, (1, 1): G4, (2, 2): G3, (3, 3): GEM_H, (4, 3): G2, (3, 4): G2, (4, 4): GEM}
    return m.get((dx, dy))


corners(32, 0, 24, 24, tip_corner)


# ---------------------------------------------------------------- SLOTS (56,0) (72,0) (88,0) 16x16, slice 5
def slot(x0, rim_light, rim_mid, rim_dark, fill, glow=None, stud=G4):
    rect(x0, 0, 16, 16, CLEAR)
    rect(x0 + 3, 3, 10, 10, fill)
    ring(x0, 0, 16, 16, 0, INK, INK)
    ring(x0, 0, 16, 16, 1, rim_light, rim_dark)
    ring(x0, 0, 16, 16, 2, rim_mid, rim_dark)
    # inset bevel: shadow on the top left, faint light on the bottom right
    for i in range(3, 13):
        put(x0 + i, 3, INK)
        put(x0 + 3, i, INK)
    if glow:
        for i in range(4, 12):
            put(x0 + i, 12, glow)
            put(x0 + 12, i, glow)
    for (sx, sy) in ((1, 1), (14, 1), (1, 14), (14, 14)):
        put(x0 + sx, sy, stud)


slot(56, G3, G2, G1, P1, glow=P3)
slot(72, G4, G3, G2, P2, glow=P4, stud=hexc("#ffffff"))
# rarity rim: greyscale, tinted by the item's colour in code
slot(88, hexc("#f4f4f4"), hexc("#c4c4c4"), hexc("#7a7a7a"), hexc("#262626"), glow=hexc("#404040"), stud=hexc("#ffffff"))

# ---------------------------------------------------------------- BADGE (104,0) 16x12, slice 4
rect(104, 0, 16, 12, CLEAR)
fill_gradient(106, 2, 12, 8, P3, P1)
ring(104, 0, 16, 12, 0, INK, INK)
ring(104, 0, 16, 12, 1, G3, G1)
put(104, 0, CLEAR); put(119, 0, CLEAR); put(104, 11, CLEAR); put(119, 11, CLEAR)


# ---------------------------------------------------------------- BUTTONS (0,32)..(72,32) 24x16, slice 6
def button(x0, top, bottom, rim, rim_mid, rim_dark, shine, gem):
    y0 = 32
    rect(x0, y0, 24, 16, CLEAR)
    fill_gradient(x0 + 3, y0 + 3, 18, 10, top, bottom)
    ring(x0, y0, 24, 16, 0, INK, INK)
    ring(x0, y0, 24, 16, 1, rim, rim_dark)
    ring(x0, y0, 24, 16, 2, rim_mid, INK)
    for x in range(x0 + 3, x0 + 21):
        put(x, y0 + 3, shine)
    for (cx, cy) in ((x0, y0), (x0 + 23, y0), (x0, y0 + 15), (x0 + 23, y0 + 15)):
        put(cx, cy, CLEAR)
    # little gem rivets in the side margins
    put(x0 + 3, y0 + 7, gem); put(x0 + 3, y0 + 8, gem)
    put(x0 + 20, y0 + 7, gem); put(x0 + 20, y0 + 8, gem)


button(0, P3, P1, G3, G2, G1, P4, GEM)
button(24, hexc("#5a3494"), P2, G4, G3, G2, hexc("#b088f0"), GEM_L)
button(48, P1, P2, G2, G1, G0, P1, GEM_D)
button(72, hexc("#1a1420"), hexc("#120e16"), hexc("#5a4a3a"), hexc("#3a3028"), hexc("#2a2018"), hexc("#221a2a"), hexc("#3a3040"))

# ---------------------------------------------------------------- BAR (96,32) 12x8, slice 3
rect(96, 32, 12, 8, CLEAR)
rect(98, 34, 8, 4, INK)
ring(96, 32, 12, 8, 0, INK, INK)
ring(96, 32, 12, 8, 1, G3, G1)
put(96, 32, CLEAR); put(107, 32, CLEAR); put(96, 39, CLEAR); put(107, 39, CLEAR)

# ---------------------------------------------------------------- BANNER (0,48) 48x16, slice 12 / 4
y0 = 48
rect(0, y0, 48, 16, CLEAR)
fill_gradient(3, y0 + 3, 42, 10, hexc("#5a2c90"), hexc("#2a1048"))
for x in range(3, 45):
    put(x, y0 + 1, INK); put(x, y0 + 2, G3); put(x, y0 + 13, G1); put(x, y0 + 14, INK)
    put(x, y0 + 3, hexc("#8a5ccc"))
for y in range(1, 15):
    d = abs(y - 7.5)
    off = int(max(0, 3.5 - d))
    for x in (0 + off, 47 - off):
        put(x, y0 + y, INK)
    for x in range(1 + off, 3):
        put(x, y0 + y, G2)
    for x in range(45, 47 - off):
        put(x, y0 + y, G2)

# ---------------------------------------------------------------- DIVIDER (48,48) 48x5, slice 20
y0 = 48
rect(48, y0, 48, 5, CLEAR)
for x in range(50, 94):
    put(x, y0 + 2, G2)
    put(x, y0 + 3, G0)
for x in range(48, 50):
    put(x, y0 + 2, G1)
for x in range(94, 96):
    put(x, y0 + 2, G1)

# ---------------------------------------------------------------- GEM (96,48) 8x8: a loose gem ornament for panel tops
gem = ["..kkkk..", ".kGHLGk.", "kGHLLgGk", "kGLLggGk", "kGLggdGk", "kGgggdGk", ".kGddGk.", "..kkkk.."]
pal = {"k": INK, "G": G2, "H": GEM_H, "L": GEM_L, "g": GEM, "d": GEM_D}
for y, row in enumerate(gem):
    for x, ch in enumerate(row):
        if ch in pal:
            put(96 + x, 48 + y, pal[ch])

img.save(OUT)
print("ui skin written:", OUT)
