#!/usr/bin/env python3
"""Content update art (imported LAST by gen_art.py): the six new dungeon themes' monsters and bosses, their
projectiles, the knight, and new objects appended to the bottom of the objects atlas.

Characters reuse gen_chars' material renderer (auto-shaded ramps, violet-leaning outlines, light from the
top-left); objects reuse gen_objects' ramps and helpers. Nothing here changes an existing file except
objects.png, which only grows downward (rows 0-10 stay pixel-identical).

Frame layouts follow gen_chars: monsters 16x16 x4 (a move cycle, facing right; the sentry pulses instead),
bosses 32x32 x4 (walk cycle), projectiles single 8x8.
"""
import math
import os
from PIL import Image

import gen_chars as C
import gen_objects as O
from gen_chars import (BASE, BONE, GOLD, STEEL, DLEATHER, BOOTS, SKIN, Mat, canvas, compose, hx, leg_mats,
                       legs32, merge, mats, paint, ramp, render, rows_of, save, solid, strip, humanoid,
                       cloth, near_arm, far_arm, E)

OUT = C.OUT


def frames16(fn, pal, n=4, gaps=False):
    return strip([render(fn(f), pal, gaps=gaps) for f in range(n)])


def blank(w=16, h=16):
    return canvas(w, h)


def put_rows(cv, rows, dx=0, dy=0):
    paint(cv, rows, dx, dy)


# glow colours (luminance > 0.85 so they survive the minion recolour as bright accents)
ICE_GLOW = (196, 250, 255)
FIRE_Y = (255, 236, 140)
FIRE_O = (255, 150, 60)
FIRE_R = (226, 78, 46)
SPORE_G = (206, 255, 150)
SIGIL = (255, 214, 120)
LENS = (150, 255, 236)

# ================================================================ monsters (16x16, 4 frames)

# ---------------------------------------------------------------- yeti
YETI_FUR = ramp("d0deee", spread=1.25, hi=0.84)
YETI_SKIN = ramp("5a6aa0")
YETI_P = merge(BASE, mats(YETI_FUR, "u1234"), {"A": Mat(YETI_FUR, None, group="arm"), "U": Mat(YETI_FUR, 1, group="far"),
                                              "l": Mat(YETI_FUR, None, group="leg"), "L": Mat(YETI_FUR, 1, group="farleg")},
               mats(YETI_SKIN, "f5678"), mats(BONE, "c"), {"i": solid(ICE_GLOW, outline=False)})
YETI_BODY = [
    "",
    ".....c....c.....",
    ".....cuuuuc.....",
    "....uuuuuuuuu...",
    "...uu4uuu5555u..",
    "..uu4uuuu6i6iu..",
    "..uuuuuuu6666u..",
    ".uuuuuuuuuWkWu..",
    ".uuuuuuuuuuuu...",
    ".uuuuuuu2u......",
    ".uuu2uuuuu......",
    "..u2uu2uu2......",
    "..u.uu.uu.......",
]
YETI_FAR = ["", "", "", "", "", "", "", "", "", ".UU.............", ".UU.............", ".UU.............",
            ".55.............", ""]
YETI_ARM = ["", "", "", "", "", "", "", "", "..........AAA...", "...........AAA..", "...........AAA..",
            "...........AAA..", "...........AAAA.", "...........c.c.."]


def yeti_frame(f):
    b = [0, 1, 0, 1][f]
    s = [0, -1, 0, 1][f]
    cv = canvas(16, 16)
    paint(cv, YETI_FAR, 0, b)
    legs32(cv, f, "l", "L", "6", "5", hip_near=6, hip_far=3, y0=12, y1=14, w=3, stride=1)
    paint(cv, YETI_BODY, 0, b)
    paint(cv, YETI_ARM, s, b)
    return rows_of(cv)


save(frames16(yeti_frame, YETI_P), "yeti.png")

# ---------------------------------------------------------------- frost imp (floats, icy horns, an ice shard)
IMP_ICE = ramp("6a96c8")
HORN_I = ramp("c6f0fa", hi=0.84)
WING_I = ramp("44608e")
SHARD = ramp("7fe0f2", hi=0.84)
FIMP_P = merge(BASE, mats(IMP_ICE, "b1234"), {"B": Mat(IMP_ICE, None, group="arm")}, mats(HORN_I, "h"),
               mats(WING_I, "m"), mats(SHARD, "s1234"), {"i": solid(ICE_GLOW, outline=False), "I": solid(ICE_GLOW)})
FIMP_BODY = [
    "",
    "",
    ".....h....h.....",
    ".....hbbbbh.....",
    ".....bbbbbbb....",
    ".....bbbibib....",
    ".....bbbbbbb....",
    "......bb1bb.....",
    ".......bbb......",
    "......bbbbb.....",
    ".....bbbbbb.....",
    "......bbbb......",
    ".......bb.......",
    "......b.........",
]
FIMP_WINGS = [
    ["", "", "", "", "", "", "", "..mm............", "...mmm..........", "....mm.........."],
    ["", "", "", "", "", "", "", "", "..mmmm..........", "....mm.........."],
    ["", "", "", "", "", "", "", "", "", "...mmm..........", "....mm.........."],
    ["", "", "", "", "", "", "", "", "..mmmm..........", "....mm.........."],
]
FIMP_ARM = ["", "", "", "", "", "", "", "", "", "..........B.....", "..........BB....", ""]
FIMP_SHARD = ["", "", "", "", "", "", ".............I..", "............sIs.", "............s4s.", "............sss.",
              ".............s..", ""]
FIMP_TAIL = [[], []]


def fimp_frame(f):
    b = [0, 1, 1, 0][f]
    cv = canvas(16, 16)
    paint(cv, FIMP_WINGS[f], 0, b)
    paint(cv, FIMP_TAIL[f % 2], 0, b)
    paint(cv, FIMP_BODY, 0, b)
    paint(cv, FIMP_SHARD, 0, b)
    paint(cv, FIMP_ARM, 0, b)
    return rows_of(cv)


save(frames16(fimp_frame, FIMP_P), "frost_imp.png")

# ---------------------------------------------------------------- mummy (arms outstretched, glowing eyes)
WRAP = ramp("c4b48e")
WRAP_D = ramp("8a7a5e")
MUMMY_P = merge(BASE, cloth(WRAP, "c", "C", "x", "5", "6", "7", "8"), {"y": solid(FIRE_Y, outline=False)},
                {"v": solid(hx("2a1e2a"))}, leg_mats(WRAP, WRAP_D))
MUMMY_HEAD = ["", "......cccc......", ".....c6cccc.....", ".....cccccc.....", ".....cvyvvy.....", ".....c7cccc.....",
              "......c6cc......"]
MUMMY_TORSO = E + [".....cccccc.....", ".....c66ccc.....", ".....ccc77c.....", ".....c6cccc.....",
                   "...........6...."]
MUMMY_NEAR = ["", "", "", "", "", "", "", "..........CCCC..", "...........CCC6.", ""]
MUMMY_FAR = ["", "", "", "", "", "", "..........xxxx..", "...........xxx.."]
MUMMY_TRAIL = ["", "", "", "", "", "", "", "", "", "", "....6...........", "....6...........", "...6............"]
MUMMY = humanoid(MUMMY_HEAD, MUMMY_TORSO, MUMMY_NEAR, MUMMY_FAR, swing=[0, 0, 0, 0], extra=MUMMY_TRAIL)
save(strip([render(r, MUMMY_P) for r in MUMMY]), "mummy.png")

# ---------------------------------------------------------------- scarab (small golden-teal beetle)
SHELL = ramp("2e9a8c")
SC_GOLD = ramp("e0b040")
SC_LEG = (70, 50, 62)
SCARAB_P = merge(BASE, mats(SHELL, "t1234"), mats(SC_GOLD, "g1234"), {"l": solid(SC_LEG, outline=False)})
SCARAB_BODY = [
    "", "", "", "", "", "",
    ".....tttt.......",
    "....t44ttt......",
    "...t4tttttgg....",
    "...ttttttggggg..",
    "...tttttttgkgg..",
    "...ggggggggg....",
]
SCARAB_LEGS = [
    ["", "", "", "", "", "", "", "", "", "", "", "", "....l..l..l.....", "...l..l..l......"],
    ["", "", "", "", "", "", "", "", "", "", "", "", "....l..l..l.....", ".....l..l..l...."],
    ["", "", "", "", "", "", "", "", "", "", "", "", "....l..l..l.....", "....l..l..l....."],
    ["", "", "", "", "", "", "", "", "", "", "", "", "....l..l..l.....", "...l...l...l...."],
]


def scarab_frame(f):
    cv = canvas(16, 16)
    paint(cv, SCARAB_LEGS[f], 0, 1)
    paint(cv, SCARAB_BODY, 0, 1)
    return rows_of(cv)


save(frames16(scarab_frame, SCARAB_P), "scarab.png")

# ---------------------------------------------------------------- fire imp (flame tail, fireball)
IMP_RED = ramp("c8503a")
HORN_D = ramp("4a3038")
FIRE_IMP_P = merge(BASE, mats(IMP_RED, "b1234"), {"B": Mat(IMP_RED, None, group="arm"), "x": Mat(IMP_RED, 1, group="far")},
                   mats(HORN_D, "h"), {"y": solid(FIRE_Y, outline=False), "o": solid(FIRE_O, outline=False),
                                       "R": solid(FIRE_R, outline=False), "Y": solid(FIRE_Y)},
                   leg_mats(IMP_RED, HORN_D))
FI_HEAD = ["", "", "......h...h.....", "......hbbbbh....", "......bbybby....", "......bbbbbb....", ".......b2bb....."]
FI_TORSO = ["", "", "", "", "", "", "", "......bbbbb.....", "......bbbbb.....", "......bbbb......",
            "......bbbb......"]
FI_LEGS = [
    ["", "......o.p.......", "......o.p.......", ".....QQ.qq......"],
    ["", "......pp........", ".....o...p......", ".....Q...qq....."],
    ["", "......op........", ".....Q.p........", ".......qq......."],
    ["", "......pp........", ".....p...o......", ".....q...QQ....."],
]
FI_TAIL = [
    ["", "", "", "", "", "", "", "", "..R.............", "..oR............", "..yob...........", "...b............"],
    ["", "", "", "", "", "", "", ".R..............", ".Ro.............", "..yo............", "..yob...........", "...b............"],
    ["", "", "", "", "", "", "", "", "...R............", "..Roo...........", "..yob...........", "...b............"],
    ["", "", "", "", "", "", "", "..R.............", ".oR.............", ".yo.............", "..yob...........", "...b............"],
]
FI_ARM = ["", "", "", "", "", "", "", "..........B.....", "..........BB....", ""]
FI_BALL = [
    ["", "", "", "", "", "", "............R...", "...........RoR..", "...........oyo..", "............o...", ""],
    ["", "", "", "", "", "", "...........R....", "...........RoR..", "...........oyyo.", "............oo..", ""],
    ["", "", "", "", "", "", "............R...", "...........oRo..", "...........oyo..", "............o...", ""],
    ["", "", "", "", "", "", "............RR..", "...........Roo..", "...........oyyo.", "............o...", ""],
]


def fire_imp_frame(f):
    b = [0, 1, 0, 1][f]
    cv = canvas(16, 16)
    paint(cv, FI_TAIL[f], 0, b)
    paint(cv, FI_LEGS[f], 0, 11)
    paint(cv, FI_TORSO, 0, b)
    paint(cv, FI_HEAD, 0, b)
    paint(cv, FI_BALL[f], 0, b)
    paint(cv, FI_ARM, 0, b)
    return rows_of(cv)


save(frames16(fire_imp_frame, FIRE_IMP_P), "fire_imp.png")

# ---------------------------------------------------------------- magma golem (squat basalt, lava cracks)
BASALT = ramp("5a4e5e", sat=0.9)
MAGMA_P = merge(BASE, mats(BASALT, "a1234"), {"A": Mat(BASALT, None, group="arm"), "x": Mat(BASALT, 1, group="far"),
                                             "l": Mat(BASALT, None, group="leg"), "L": Mat(BASALT, 0, group="farleg")},
                {"o": solid(FIRE_O, outline=False), "y": solid(FIRE_Y, outline=False), "R": solid(FIRE_R, outline=False)})
MAGMA_BODY = [
    "", "", "",
    "......aaaaa.....",
    ".....aaaaaaa....",
    "....aaaayaya....",
    "...aaaaaaaaaa...",
    "...aaRaaaaaaa...",
    "...aaaoaaRaaa...",
    "...aaaoyoaaaa...",
    "....aaaaRaaa....",
    "....aaaaaaaa....",
]
MAGMA_FAR = ["", "", "", "", "", "", "..xx............", ".xxx............", ".xxx............", ".xxx............",
             ".xxR............"]
MAGMA_ARM = ["", "", "", "", "", "", "", "........AAA.....", "........AAAA....", ".........AAAA...",
             ".........AARA...", "..........AA...."]


def magma_frame(f):
    b = [0, 1, 0, 1][f]
    s = [0, -1, 0, 1][f]
    cv = canvas(16, 16)
    paint(cv, MAGMA_FAR, -s, b)
    legs32(cv, f, "l", "L", "l", "L", hip_near=8, hip_far=5, y0=12, y1=14, w=3, stride=1)
    paint(cv, MAGMA_BODY, 0, b)
    paint(cv, MAGMA_ARM, s, b)
    return rows_of(cv)


save(frames16(magma_frame, MAGMA_P), "magma_golem.png")

# ---------------------------------------------------------------- sporeling (little walking mushroom)
CAP_R = ramp("b45a3e")
STEM = ramp("d8ccae", hi=0.83)
SPORELING_P = merge(BASE, mats(CAP_R, "c1234"), mats(STEM, "s1234"), {"d": Mat(STEM, 3, group="dots")},
                    {"S": Mat(STEM, 1, group="farf")})
SPL_CAP = [
    "", "",
    "......cccc......",
    "....ccdcccc.....",
    "...ccccccdcc....",
    "...cdcccccccc...",
    "...ccccccdccc...",
    "....111111111...",
]
SPL_STEM = ["", "", "", "", "", "", "", "", ".....ssssss.....", ".....sssksk.....", ".....ssssss.....",
            "......ssss......", "......ssss......"]
SPL_FEET = [
    ["......s..s......", ".....SS.ss......"],
    [".......s..s.....", "......SS..ss...."],
    ["......sS........", "......SSs......."],
    ["......s..s......", ".....ss..SS....."],
]


def sporeling_frame(f):
    b = [0, 1, 0, 1][f]
    cv = canvas(16, 16)
    paint(cv, SPL_FEET[f], 0, 13)
    paint(cv, SPL_STEM, 0, b)
    paint(cv, SPL_CAP, 0, b + (1 if f == 2 else 0) - (1 if f == 2 else 0))
    return rows_of(cv)


save(frames16(sporeling_frame, SPORELING_P), "sporeling.png")

# ---------------------------------------------------------------- myconid (taller purple-green mushroom man, spores)
CAP_P = ramp("7e4c9e")
MYC_BODY = ramp("8aa46e")
MYCONID_P = merge(BASE, mats(CAP_P, "c1234"), {"d": Mat(CAP_P, 3, group="dots")},
                  cloth(MYC_BODY, "g", "G", "x", "5", "6", "7", "8"), leg_mats(MYC_BODY, ramp("5a6a4a")),
                  {"e": solid(SPORE_G, outline=False), "E": solid(SPORE_G)}, {"w": solid(C.EYE_W, outline=False)})
MYC_HEAD = [
    "",
    ".....cccccc.....",
    "...ccdcccccdc...",
    "..cccccccdcccc..",
    "..11111111111...",
    "......gggg......",
    "......gkgk......",
]
MYC_TORSO = E + [".....gggggg.....", ".....gg5ggg.....", ".....gggg6g.....", "......gggg......"]
MYC_NEAR = near_arm("G", "G", x=11)
MYC_FAR = far_arm("x", "x", x=4)
MYC_SPORES = [
    ["", "", "", "", ".e..............", "e...............", ".e.............."],
    ["", "", ".e..............", "ee..............", "", "...............e"],
    ["", "e...............", "ee..............", "", "..............e.", "...............e"],
    ["e...............", "", "", "...............e", "..............ee"],
]
MYCONID = humanoid(MYC_HEAD, MYC_TORSO, MYC_NEAR, MYC_FAR)
MYCONID = [compose(16, 16, (r, 0, 0), (MYC_SPORES[i], 0, 0)) for i, r in enumerate(MYCONID)]
save(strip([render(r, MYCONID_P) for r in MYCONID]), "myconid.png")

# ---------------------------------------------------------------- automaton (brass clockwork soldier)
BRASS = ramp("c69a48")
BRASS_D = ramp("8a6a3a")
IRON_D = ramp("4e4a5e")
AUTOMATON_P = merge(BASE, mats(BRASS, "b1234"), {"B": Mat(BRASS, None, group="arm"), "x": Mat(BRASS, 1, group="far")},
                    mats(IRON_D, "i5678"), {"l": solid(LENS, outline=False)}, mats(STEEL, "s"),
                    {"a": Mat(STEEL, 3), "W": solid(C.EYE_W)}, leg_mats(BRASS_D, IRON_D))
AUT_HEAD = ["", "......bbbb......", ".....bbbbbb.....", ".....b4bbbb.....", ".....bbilli.....", ".....bbbbbb.....",
            "......5555......"]
AUT_TORSO = E + [".....bbbbbb.....", ".....bb5b5b.....", ".....b5l55b.....", ".....bb5b5b.....",
                 "......5555......"]
AUT_TORSO = E + [".....bb5bbb.....", ".....b5l5bb.....", ".....bb5bbb.....", ".....bbbbbb.....",
                 "......5555......"]
AUT_NEAR = ["", "", "", "", "", "", "", "...........B....", "...........5....", "...........B....", "...........i...."]
AUT_FAR = ["", "", "", "", "", "", "", "....x...........", "....5...........", "....x...........", "....i..........."]
AUT_BLADE = ["", "", "", "", "............W...", "............a...", "............a...", "............s...",
             "............s...", "...........isi..", ""]
AUTOMATON = humanoid(AUT_HEAD, AUT_TORSO, AUT_NEAR, AUT_FAR, weapon=AUT_BLADE)
save(strip([render(r, AUTOMATON_P) for r in AUTOMATON]), "automaton.png")

# ---------------------------------------------------------------- sentry (brass turret on a tripod; the lens pulses)
SENTRY_P = merge(BASE, mats(BRASS, "b1234"), mats(IRON_D, "i5678"), {"L": solid(LENS, outline=False)},
                 {"l": solid((70, 180, 170), outline=False)}, {"W": solid(C.EYE_W, outline=False)},
                 {"t": Mat(IRON_D, None, group="tri"), "T": Mat(IRON_D, 0, group="trif")})
SENTRY_HEAD = [
    "", "", "",
    "......bbbb......",
    ".....bbbbbb.....",
    "....bbbbbbbbii..",
    "....bbbbbbbbii..",
    "....bb4bbbbb....",
    ".....bbbbbb.....",
    "......5555......",
    ".......55.......",
]
SENTRY_TRIPOD = ["", "", "", "", "", "", "", "", "", "", "", ".......tt.......", "......t..t......",
                 ".....t....t.....", "....tT....Tt...."]
SENTRY_TRIPOD = ["", "", "", "", "", "", "", "", "", "", "", ".......tt.......", "......tTTt......",
                 ".....t.T..t.....", "....tt.T...tt..."]
SENTRY_LENS = [
    {(10, 5): "l", (11, 5): "l", (10, 6): "l", (11, 6): "l"},
    {(10, 5): "L", (11, 5): "l", (10, 6): "l", (11, 6): "l"},
    {(10, 5): "W", (11, 5): "L", (10, 6): "L", (11, 6): "L"},
    {(10, 5): "L", (11, 5): "L", (10, 6): "l", (11, 6): "L"},
]
SENTRY_BARREL = [["", "", "", "", "", "............ii..", "............ii.."],
                 ["", "", "", "", "", "............iii.", "............iii."],
                 ["", "", "", "", "", "............iiii", "............iiii"],
                 ["", "", "", "", "", "............iii.", "............iii."]]


def sentry_frame(f):
    cv = canvas(16, 16)
    paint(cv, SENTRY_TRIPOD)
    paint(cv, SENTRY_BARREL[f])
    paint(cv, SENTRY_HEAD)
    for (x, y), ch in SENTRY_LENS[f].items():
        cv[y][x] = ch
    return rows_of(cv)


save(frames16(sentry_frame, SENTRY_P), "sentry.png")

# ---------------------------------------------------------------- ghost (opaque body, translucent wispy tail)
ECTO = ramp("c8dce4", hi=0.84)
GHOST_P = merge(BASE, mats(ECTO, "g1234"), {"G": Mat(ECTO, None, group="arm")}, {"t": Mat(ECTO, 1, group="tail", outline=False),
                                                                             "T": Mat(ECTO, 0, group="tail", outline=False)},
                {"v": solid(hx("241c34"), outline=False), "e": solid(ICE_GLOW, outline=False)})
GHOST_BODY = [
    "",
    "......gggg......",
    ".....gggggg.....",
    "....gggggggg....",
    "....ggvegvee....",
    "....ggvvgvvg....",
    "....gggggggg....",
    "....ggggvvgg....",
    "....gggggggg....",
    "....gggggggg....",
    ".....gggggg.....",
]
GHOST_ARM = ["", "", "", "", "", "", "", "..........GGG...", "...........GGG..", ""]
GHOST_TAILS = [
    ["", "", "", "", "", "", "", "", "", "", "", ".....ttttt......", "....ttttt.......", "...TTtt.........", "..TT............"],
    ["", "", "", "", "", "", "", "", "", "", "", ".....ttttt......", "....tttt........", "....TTt.........", "...TT..........."],
    ["", "", "", "", "", "", "", "", "", "", "", ".....tttt.......", ".....ttt........", "....Ttt.........", "..TTT..........."],
    ["", "", "", "", "", "", "", "", "", "", "", ".....tttt.......", "....tttt........", "...TTt..........", "...T............"],
]


def ghost_rows(f):
    b = [0, 1, 1, 0][f]
    cv = canvas(16, 16)
    paint(cv, GHOST_TAILS[f], 0, b - 1)
    paint(cv, GHOST_BODY, 0, b)
    paint(cv, GHOST_ARM, 0, b)
    return rows_of(cv)


def ghost_img(rows, pal, tail="tT", alpha=170):
    img = render(rows, pal)
    px = img.load()
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch in tail:
                c = px[x, y]
                px[x, y] = c[:3] + (alpha,)
    return img


save(strip([ghost_img(ghost_rows(f), GHOST_P) for f in range(4)]), "ghost.png")

# ---------------------------------------------------------------- cultist (hooded red robe, glowing sigil)
ROBE_R = ramp("9e2c36")
CULTIST_P = merge(BASE, cloth(ROBE_R, "a", "A", "x", "5", "6", "7", "8"), {"v": solid(hx("1e1220"))},
                  {"y": solid(SIGIL, outline=False), "Y": solid(SIGIL), "o": solid(FIRE_O, outline=False)},
                  mats(SKIN, "f"), {"q": Mat(BOOTS, 1), "Q": Mat(BOOTS, 0)})
CUL_HEAD = ["", "......aaaa......", ".....aaaaaa.....", "....aaaaaaav....", "....aaavyvyv....", "....aaavvvvv....",
            ".....aaavvv.....", "......aaaa......"]
CUL_TORSO = E + ["....aaaaaaa.....", "....aaaaoaa.....", "....aaaoyoa.....", "....aa5aoaa....."]
CUL_LEGS = C.ROBE_LEGS
CUL_NEAR = ["", "", "", "", "", "", "", "...........A....", "...........AA...", "............f...", ""]
CUL_SIGIL = [
    ["", "", "", "", "", "", ".............y..", "............yoy.", ".............y..", ""],
    ["", "", "", "", "", "", "............y.y.", ".............o..", "............y.y.", ""],
    ["", "", "", "", "", "", ".............y..", "............yoy.", ".............y..", ""],
    ["", "", "", "", "", ".............y..", "............yoy.", "...........yo.oy", "............yoy.", ".............y.."],
]
CULTIST = humanoid(CUL_HEAD, CUL_TORSO, CUL_NEAR, far_arm("x", "x", x=3), legs=CUL_LEGS, extra=CUL_SIGIL,
                   swing=[0, 0, 0, 0])
save(strip([render(r, CULTIST_P) for r in CULTIST]), "cultist.png")

# ---------------------------------------------------------------- knight (fortress soldier: plate, red tabard, kite shield)
TABARD = ramp("b4363c")
KNIGHT_P = merge(BASE, mats(STEEL, "s1234"), cloth(TABARD, "c", "C", "x", "5", "6", "7", "8"),
                 mats(STEEL, "a", group="arm"), {"A": Mat(STEEL, 1, group="arm")}, mats(GOLD, "y"),
                 {"d": Mat(TABARD, None, group="shield"), "D": Mat(STEEL, 2, group="shield"),
                  "Y": Mat(GOLD, 3, group="shield"), "e": Mat(STEEL, 1, group="shield")},
                 {"W": solid(C.EYE_W)}, mats(DLEATHER, "n"), leg_mats(STEEL, ramp("4e4a5c")))
K_HEAD = ["", "......ssss......", ".....s4sssss....", ".....ssssss.....", ".....sskkkk.....", ".....sss2ss.....",
          "......ssss......"]
K_TORSO = E + [".....ssssss.....", ".....ccyccc.....", ".....cyyycc.....", ".....ccycc......", ".....ssss......"]
K_NEAR = ["", "", "", "", "", "", "", "...........a....", "...........a....", "...........A....", "..........yay..."]
K_SHIELD = ["", "", "", "", "", "", "..eDDDe.........", "..DddYD.........", "..DdYYD.........", "..DddYD.........",
            "...DdD..........", "....D..........."]
K_SHIELD = ["", "", "", "", "", "", ".DDDDD..........", ".DdYdD..........", ".DYYYD..........", ".DdYdD..........",
            "..DYD...........", "...D............"]
K_SWORD = ["", "", "", "............W...", "............4...", "............4...", "............3...",
           "............3...", "............3...", ""]
KNIGHT = humanoid(K_HEAD, K_TORSO, K_NEAR, K_SHIELD, weapon=K_SWORD)
save(strip([render(r, KNIGHT_P) for r in KNIGHT]), "knight.png")


# ================================================================ bosses (32x32, 4 frames)
def ell(cv, cx, cy, rx, ry, ch, only=None):
    """Fill an ellipse (centre and radii in pixels) on a char canvas."""
    for y in range(len(cv)):
        for x in range(len(cv[0])):
            if ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 <= 1.0:
                if only is None or cv[y][x] in only:
                    cv[y][x] = ch


def box(cv, x0, y0, x1, y1, ch):
    for y in range(max(0, y0), min(len(cv), y1 + 1)):
        for x in range(max(0, x0), min(len(cv[0]), x1 + 1)):
            cv[y][x] = ch


def dots(cv, pts, ch, dx=0, dy=0):
    for (x, y) in pts:
        xx, yy = x + dx, y + dy
        if 0 <= yy < len(cv) and 0 <= xx < len(cv[0]):
            cv[yy][xx] = ch


# ================================================================ projectiles (8x8, symmetric: never rotated)
def pmap(rows, pal):
    img = Image.new("RGBA", (8, 8), (0, 0, 0, 0))
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch in pal:
                img.putpixel((x, y), pal[ch])
    return img


A = 255
save(pmap(["..kkkk..", ".kRooRk.", "kRooyoRk", "koyywyok", "koywwyok", "kRoyyoRk", ".kRooRk.", "..kkkk.."],
          {"k": (74, 22, 30, A), "R": (200, 64, 40, A), "o": FIRE_O + (A,), "y": FIRE_Y + (A,), "w": (255, 252, 226, A)}),
     "fireball.png")
save(pmap(["...kk...", "..kwck..", ".kwccCk.", "kwcccCCk", "kcccCCDk", ".kcCCDk.", "..kCDk..", "...kk..."],
          {"k": (22, 40, 74, A), "w": (232, 252, 255, A), "c": (155, 227, 239, A), "C": (79, 176, 198, A),
           "D": (47, 111, 143, A)}), "iceshard.png")
save(pmap(["..g..g..", ".gGGGGg.", "gGLwLGGg", ".GLLGGd.", ".GGGGdd.", "gGGGddGg", ".gGddGg.", "..g..g.."],
          {"g": (120, 170, 70, 150), "G": (150, 205, 90, A), "L": (196, 240, 130, A), "w": SPORE_G + (A,),
           "d": (96, 140, 64, A)}), "spore.png")
save(pmap(["..kkkk..", ".kmMMmk.", "kmMrrMmk", "kMrwyrMk", "kMryrrMk", "kmMrrMmk", ".kmMMmk.", "..kkkk.."],
          {"k": (40, 12, 36, A), "m": (110, 30, 90, A), "M": (170, 40, 90, A), "r": (226, 66, 96, A),
           "y": (255, 160, 190, A), "w": (255, 230, 240, A)}), "hexbolt.png")


# ================================================================ objects (appended below the existing atlas)
T = O.T
pick, outline, contact_shadow, new, mix, hexc = O.pick, O.outline, O.contact_shadow, O.new, O.mix, O.hexc
STONE, WOOD_O, IRON, GLOW, MOSS, BONE_O, CYAN = O.STONE, O.WOOD, O.IRON, O.GLOW, O.MOSS, O.BONE, O.CYAN
INK = O.INK
SAND = O.ramp("#3a2a2c", "#6a4e3e", "#9a7a56", "#c4a46e", "#e0c890", "#f2e2b4")
GOLDR = O.ramp("#4a2a1a", "#8a5a1e", "#c48a2a", "#eebc44", "#ffe27a", "#fff6c8")
REDC = O.ramp("#2a0e18", "#561a24", "#8a2a30", "#b4403a", "#d0604a")
BASALT_O = O.ramp("#120c16", "#1e1824", "#2e2634", "#433a48", "#5a505e")
BRASS_O = O.ramp("#2a1a14", "#5a3a1e", "#8a6430", "#c69a48", "#e8c46a", "#fae6a2")
FUNGUS = O.ramp("#2a1838", "#45285e", "#62408a", "#8460ae", "#a888cc")
LAVA = O.ramp("#7a2a1a", "#c4502a", "#ff9640", "#ffd27a", "#fff2c4")


def put_px(px, pts, c):
    for (x, y) in pts:
        px[x, y] = c


def halo(img, cx, cy, r, col, a_in=70, a_out=34):
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            d = math.hypot(x + 0.5 - cx, (y + 0.5 - cy) * 1.1)
            if d < r and px[x, y][3] == 0:
                px[x, y] = col[:3] + (a_in if d < r * 0.6 else a_out,)


def outline_solid(img, k=0.72):
    """Outline only the opaque pixels (halos and translucent smoke stay soft)."""
    w, h = img.size
    px = img.load()
    solid_l = new(w, h)
    sp = solid_l.load()
    for y in range(h):
        for x in range(w):
            if px[x, y][3] == 255:
                sp[x, y] = px[x, y]
    ol = outline(solid_l, base=INK, k=k)
    op = ol.load()
    for y in range(h):
        for x in range(w):
            if op[x, y][3] == 255 and px[x, y][3] < 255:
                px[x, y] = op[x, y]
    return img


def layer_on(base, deco, k=0.75):
    """Outline a decoration layer and composite it over an (already outlined) image."""
    base.alpha_composite(outline(deco, base=INK, k=k))
    return base


# ---------------------------------------------------------------- special houses (6x4 cells, the 6-wide house footprint)
ROOF_SOOT = O.ramp("#100e18", "#1c1a26", "#2a2734", "#3b3744", "#4f4a57", "#67606c", "#837b85")
ROOF_INN = O.ramp("#22121a", "#3e1f26", "#5e2e30", "#7e4234", "#9c5c40", "#b87c52", "#cf9d6a")
ROOF_BANK = O.ramp("#121427", "#1f2640", "#2f3a58", "#435273", "#5c6d8f", "#7e90ad", "#a2b3c8")
HW, HH = 6 * T, 4 * T
WALL_TOP = HH - T - 2      # 46: the wall band is the bottom 18px (as in gen_objects.house)
DOOR_X = HW // 2 - 3       # 45


def smithy():
    img = O.house(6, ROOF_SOOT, 34, "stone")     # seed 34 puts the house chimney on the right
    deco = new(HW, HH)
    px = deco.load()
    # forge chimney: a broad brick stack over the house chimney, glowing at the mouth
    cx0, cx1 = 79, 88
    for y in range(1, 15):
        for x in range(cx0, cx1 + 1):
            seam = (y % 3 == 0) or ((x + (y // 3) * 2) % 4 == 0)
            v = 0.72 - (x - cx0) / (cx1 - cx0) * 0.5 - (0.2 if seam else 0)
            px[x, y] = pick(STONE[1:], v)
    for x in range(cx0 - 1, cx1 + 2):
        px[x, 1] = STONE[5] if x < 84 else STONE[3]
    for x in range(cx0 + 1, cx1):
        px[x, 0] = LAVA[2] if x % 3 else LAVA[3]
    put_px(px, [(81, 1), (83, 1), (86, 1)], LAVA[1])
    for x in range(cx0, cx1 + 1):     # soot under the cap
        px[x, 2] = STONE[1]
    # forge opening on the right: a wide arch full of fire light, an anvil silhouette in front
    ox0, ox1, oy0 = 58, 85, 50
    for y in range(oy0, HH - 2):
        for x in range(ox0, ox1 + 1):
            if y == oy0 and x in (ox0, ox1):
                continue
            if x in (ox0, ox1) or y == oy0:
                px[x, y] = STONE[4] if x != ox1 else STONE[2]
                continue
            d = math.hypot((x + 0.5 - 72) / 12, (y + 0.5 - 59) / 6)
            px[x, y] = LAVA[3] if d < 0.35 else LAVA[2] if d < 0.7 else LAVA[1] if d < 1.0 else hexc("#3a1a1a")
    for x in range(ox0, ox1 + 1):     # stone lintel
        px[x, oy0 - 1] = STONE[5] if x < 70 else STONE[4]
    anvil_rows = ["..kkkkkkkk.", "kkkkkkkkkk.", "...kkkkk...", "....kkk....", "...kkkkk..."]
    for y, r in enumerate(anvil_rows):
        for x, ch in enumerate(r):
            if ch == "k":
                px[66 + x, 57 + y] = IRON[1]
    for x in range(68, 75):
        px[x, 57] = IRON[3]
    # hanging anvil sign on an iron bracket left of the door
    for x in range(30, 42):
        px[x, 47] = IRON[2]
    px[30, 48] = IRON[2]
    put_px(px, [(32, 48), (39, 48)], IRON[3])
    for y in range(49, 56):
        for x in range(30, 42):
            px[x, y] = WOOD_O[4] if x == 30 or y == 49 else WOOD_O[2] if x == 41 or y == 55 else WOOD_O[3]
    sign_anvil = ["kkkkkkkk", ".kkkkkk.", "...kk...", "..kkkk.."]
    for y, r in enumerate(sign_anvil):
        for x, ch in enumerate(r):
            if ch == "k":
                px[32 + x, 50 + y] = IRON[1]
    for x in range(33, 39):
        px[x, 50] = IRON[3]
    return layer_on(img, deco)


def bank():
    img = O.house(6, ROOF_BANK, 31, "stone")
    deco = new(HW, HH)
    px = deco.load()
    PALE = STONE[3:]
    # portico: pale stone facade across the middle of the wall, four columns, a broad step
    for y in range(WALL_TOP + 1, HH):
        for x in range(22, 74):
            if DOOR_X - 1 <= x <= DOOR_X + 7 and y >= WALL_TOP + 5:
                continue
            v = 0.42 - (x - 22) / 52 * 0.15
            px[x, y] = pick(STONE[1:5], v)
    for cx in (24, 34, 58, 68):
        for y in range(WALL_TOP + 2, HH - 1):
            for x in range(cx, cx + 4):
                v = (0.92, 0.75, 0.55, 0.3)[x - cx]
                px[x, y] = pick(PALE, v)
        for x in range(cx - 1, cx + 5):
            px[x, WALL_TOP + 1] = STONE[6] if x < cx + 2 else STONE[5]
            px[x, HH - 2] = STONE[5] if x < cx + 2 else STONE[4]
    for x in range(21, 75):
        px[x, HH - 1] = STONE[5] if x < 48 else STONE[4]
    # pediment over the portico (on the roof's front plane) with a gold coin emblem
    base_y = WALL_TOP
    for y in range(base_y - 14, base_y + 1):
        half = (y - (base_y - 14)) * 2.1
        for x in range(48 - int(half), 48 + int(half) + 1):
            if 18 <= x < 78:
                edge = y == base_y or abs(x - 48) >= int(half) - 1
                if edge:
                    px[x, y] = STONE[6] if x < 48 else STONE[5]
                else:
                    px[x, y] = STONE[3] if x < 48 else STONE[2]
    for y in range(base_y - 9, base_y - 1):
        for x in range(43, 54):
            d = math.hypot(x + 0.5 - 48.5, (y + 0.5 - (base_y - 5)) * 1.2)
            if d < 4.6:
                px[x, y] = GOLDR[5] if d < 1.4 and x < 48 else GOLDR[4] if d < 2.4 else GOLDR[3] if d < 3.6 else GOLDR[2]
    put_px(px, [(48, base_y - 7), (48, base_y - 6), (48, base_y - 5), (48, base_y - 4), (48, base_y - 3)], GOLDR[1])
    # gold trim along the eave line
    for x in range(22, 75):
        if px[x, base_y][3] == 0:
            px[x, base_y] = GOLDR[3] if x % 4 else GOLDR[2]
    return layer_on(img, deco)


def inn():
    img = O.house(6, ROOF_INN, 33, "plaster")
    deco = new(HW, HH)
    px = deco.load()
    # dormer window on the roof with a warm glow
    dx0, dy0 = 30, 20
    for y in range(dy0, dy0 + 12):
        t = y - dy0
        for x in range(dx0 - 1, dx0 + 12):
            if t < 4:
                if abs(x - (dx0 + 5)) > t + 2:
                    continue
                px[x, y] = ROOF_INN[5] if x < dx0 + 5 else ROOF_INN[3]
            else:
                if x < dx0 or x > dx0 + 10:
                    continue
                if x in (dx0, dx0 + 10) or y == dy0 + 11:
                    px[x, y] = WOOD_O[3] if x == dx0 else WOOD_O[1]
                else:
                    d = math.hypot((x + 0.5 - dx0 - 5.5) / 3, (y + 0.5 - dy0 - 8) / 3)
                    px[x, y] = GLOW[4] if d < 0.5 else GLOW[3] if d < 1.0 else GLOW[2]
    for y in range(dy0 + 5, dy0 + 11):
        px[dx0 + 5, y] = WOOD_O[2]
    for x in range(dx0 + 1, dx0 + 10):
        px[x, dy0 + 7] = WOOD_O[2]
    # hanging tankard sign on a bracket at the left of the door
    for x in range(29, 42):
        px[x, 47] = IRON[2]
    put_px(px, [(41, 48), (41, 46), (40, 46)], IRON[3])
    put_px(px, [(31, 48), (39, 48)], IRON[3])
    for y in range(49, 58):
        for x in range(29, 42):
            px[x, y] = WOOD_O[4] if x == 29 or y == 49 else WOOD_O[2] if x == 41 or y == 57 else WOOD_O[3]
    mug = ["wwwww..", "kgggk..", "kgygkkk", "kgggk.k", "kgygkkk", "kgggk..", ".kkk..."]
    mc = {"w": BONE_O[4], "k": WOOD_O[1], "g": GOLDR[3], "y": GOLDR[5]}
    for y, r in enumerate(mug):
        for x, ch in enumerate(r):
            if ch in mc:
                px[32 + x, 50 + y] = mc[ch]
    # a lantern beside the door
    put_px(px, [(53, 51), (54, 51)], IRON[2])
    for y in range(52, 56):
        for x in range(53, 56):
            px[x, y] = GLOW[4] if (x, y) == (54, 53) else GLOW[3] if x < 55 else GLOW[2]
    put_px(px, [(53, 56), (54, 56), (55, 56)], IRON[2])
    return layer_on(img, deco)


# ---------------------------------------------------------------- props (1x1 and 1x2)
def anvil():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 7, 1.8, alpha=90)
    px = img.load()
    # wooden block
    for y in range(11, 15):
        for x in range(5, 11):
            px[x, y] = pick(WOOD_O[1:], 0.8 - (x - 5) * 0.12 - (0.2 if y == 14 else 0))
    rows = ["kkkkkkkkkkk..",
            "kkkkkkkkkkkkk",
            "..kkkkkkkkk..",
            "....kkkkk....",
            "....kkkkk...."]
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch == "k":
                xx, yy = x + 1, y + 6
                v = 0.8 if y == 0 else 0.55 - x * 0.03
                if y >= 2:
                    v = 0.45 - x * 0.025
                px[xx, yy] = pick(IRON[1:], v)
    for x in range(2, 12):
        px[x, 6] = IRON[4] if x < 8 else IRON[3]
    px[13, 7] = IRON[3]
    px[3, 7] = IRON[4]
    return outline(img, base=INK, k=0.72)


def gold_pile():
    img = new(16, 16)
    contact_shadow(img, 8, 13.8, 7, 1.8, alpha=85)
    px = img.load()
    for y in range(6, 15):
        for x in range(1, 15):
            dx, dy = (x + 0.5 - 8) / 6.6, (y + 0.5 - 14) / 7.5
            if dx * dx + dy * dy > 1 or y > 13:
                continue
            v = 0.62 - dx * 0.3 - dy * 0.15
            if (x * 3 + y * 2) % 7 == 0:
                v += 0.2    # coin glints
            if (x + y * 3) % 9 == 0:
                v -= 0.2    # coin edges
            px[x, y] = pick(GOLDR[1:5], v)
    img = O.despeckle(img)
    px = img.load()
    put_px(px, [(6, 7), (9, 8), (4, 10)], GOLDR[5])
    # loose coins and a goblet
    for (x, y) in ((1, 13), (14, 12), (13, 13)):
        px[x, y] = GOLDR[3]
    for i, y in enumerate((5, 7, 9, 11)):      # a stack of coins at the right
        for x in range(11, 15):
            px[x, y] = GOLDR[5] if x == 11 else GOLDR[4] if x < 14 else GOLDR[3]
            px[x, y + 1] = GOLDR[2] if x < 14 else GOLDR[1]
    return outline(img, base=hexc("#1e1218"), k=0.72)


def brazier():
    img = new(16, 32)
    halo(img, 8, 13, 8, GLOW[3])
    contact_shadow(img, 8, 29.5, 5, 1.6, alpha=90)
    px = img.load()
    # tripod legs
    for y in range(20, 30):
        t = (y - 20) / 9
        for x in (round(8 - 1 - t * 4), round(8 + t * 4)):
            px[x, y] = IRON[3] if x < 8 else IRON[1]
        px[8, y] = IRON[2] if y < 27 else px[8, y]
    for x in range(6, 11):
        px[x, 24] = IRON[2]
    # bowl
    for y in range(15, 21):
        hw = 6 - max(0, y - 17)
        for x in range(8 - hw, 8 + hw):
            v = 0.75 - (x - (8 - hw)) / (2 * hw) * 0.6
            if y == 15:
                v = 0.85
            px[x, y] = pick(IRON[1:], v)
    for x in range(2, 14):
        px[x, 16] = IRON[1] if x % 3 == 0 else px[x, 16]
    # fire
    flame = ["......y.......", ".....yo...y...", "....yoo..yo...", "...yoowo.yoo..", "..yoowwwooo...",
             "..oowwwwwoo...", "...oowwwoo...."]
    fc = {"y": GLOW[2], "o": GLOW[3], "w": GLOW[4]}
    for y, r in enumerate(flame):
        for x, ch in enumerate(r):
            if ch in fc:
                px[x + 1, y + 8] = fc[ch]
    for x in range(3, 13):
        px[x, 15] = GLOW[1] if x % 2 else GLOW[2]
    return outline_solid(img)


def banner():
    img = new(16, 32)
    contact_shadow(img, 8, 29.5, 4, 1.4, alpha=90)
    px = img.load()
    for y in range(2, 29):       # pole
        px[3, y] = WOOD_O[4]
        px[4, y] = WOOD_O[2]
    put_px(px, [(3, 1), (4, 1)], GOLDR[4])
    put_px(px, [(3, 0)], GOLDR[5])
    for x in range(3, 14):       # crossbar
        px[x, 3] = WOOD_O[3] if x > 4 else px[x, 3]
    put_px(px, [(13, 3), (14, 3)], GOLDR[3])
    for y in range(4, 22):       # cloth: red with a gold border, swallowtail hem
        for x in range(5, 14):
            if y >= 18:
                k = y - 18
                if 9 - k <= x <= 9 + k - 0 and k > 0:
                    continue
            u = (x - 5) / 8
            v = 0.7 - u * 0.5 + (0.12 if (x + y) % 6 == 0 else 0)
            c = pick(REDC[1:], v)
            if x in (5, 13) or y == 4:
                c = GOLDR[3] if x != 13 else GOLDR[2]
            px[x, y] = c
    # emblem: a gold tower / crown
    emb = ["g.g.g", "ggggg", ".gyg.", ".ggg.", ".ggg.", "ggggg"]
    for y, r in enumerate(emb):
        for x, ch in enumerate(r):
            if ch in "gy":
                px[7 + x, 8 + y] = GOLDR[4] if ch == "y" or x < 2 else GOLDR[3]
    for y in range(28, 30):      # stone foot
        for x in range(1, 7):
            px[x, y] = STONE[4] if x < 4 else STONE[2]
    return outline(img, base=INK, k=0.72)


def sarcophagus():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 7.5, 1.8, alpha=90)
    px = img.load()
    # box (front face) and lid (top face), a carved face on the head end
    for y in range(9, 15):
        for x in range(1, 15):
            v = 0.48 - (x - 1) / 13 * 0.2 - (0.15 if y == 14 else 0)
            if y == 11:
                v -= 0.16
            px[x, y] = pick(SAND[1:], v)
    for y in range(4, 9):
        for x in range(1, 15):
            v = 0.78 - (x - 1) / 13 * 0.25 - (y - 4) * 0.03
            px[x, y] = pick(SAND[1:], v)
    for x in range(2, 14):
        px[x, 4] = SAND[5] if x < 9 else SAND[4]
    # head end: a mask with gold and lapis stripes
    for y in range(5, 9):
        for x in range(2, 6):
            px[x, y] = GOLDR[4] if (y % 2) else hexc("#2c4a9a")
    put_px(px, [(3, 6), (4, 6), (3, 7), (4, 7)], SAND[4])
    put_px(px, [(3, 6)], INK)
    # hieroglyph band on the front
    for x in range(3, 14, 3):
        px[x, 12] = SAND[1]
        px[x + 1, 13] = SAND[1]
    for x in range(1, 15):
        px[x, 9] = SAND[2]
    return outline(img, base=hexc("#1e1218"), k=0.72)


def ice_crystal():
    img = new(16, 32)
    halo(img, 8, 20, 8, CYAN[3], 56, 26)
    contact_shadow(img, 8, 29.5, 6, 1.6, alpha=80)
    px = img.load()

    def shard(cx, top, bottom, hw):
        for y in range(top, bottom + 1):
            t = (y - top) / max(1, bottom - top)
            w = max(0.5, min(1, t * 3) * hw)
            for x in range(int(round(cx - w)), int(round(cx + w)) + 1):
                u = (x - (cx - w)) / max(1, 2 * w)
                v = 0.85 - u * 0.7
                if abs(x - cx) < 0.6:
                    v += 0.1
                px[x, y] = pick(CYAN, v)
    shard(10, 12, 29, 2.2)
    shard(6, 6, 29, 2.6)
    shard(12, 20, 29, 1.6)
    shard(3, 19, 29, 1.4)
    put_px(px, [(5, 9), (5, 10), (9, 15)], CYAN[4])
    for x in range(1, 15):
        if px[x, 29][3] == 255:
            px[x, 29] = CYAN[1]
    return outline_solid(img)


def giant_mushroom():
    img = new(16, 32)
    contact_shadow(img, 8, 29.5, 5.5, 1.6, alpha=85)
    px = img.load()
    for y in range(12, 30):       # stem
        for x in range(6, 10):
            px[x, y] = pick(BONE_O[1:], 0.85 - (x - 6) * 0.22 - (0.1 if y > 26 else 0))
    put_px(px, [(5, 28), (5, 29), (10, 29)], BONE_O[2])
    for x in range(5, 11):        # ring
        px[x, 16] = BONE_O[3] if x < 8 else BONE_O[2]
    for y in range(2, 13):        # cap
        for x in range(0, 16):
            dx, dy = (x + 0.5 - 8) / 7.6, (y + 0.5 - 12) / 9.5
            if dx * dx + dy * dy > 1 or y > 11:
                continue
            v = 0.7 - dx * 0.3 - dy * -0.1 - (y - 2) * 0.02
            px[x, y] = pick(FUNGUS, v)
    for x in range(1, 15):        # glowing gills underneath
        if px[x, 11][3]:
            px[x, 11] = O.SPECTRAL[1] if x % 3 else O.SPECTRAL[0]
    for (x, y) in ((4, 5), (5, 5), (9, 4), (11, 7), (12, 7), (6, 8)):
        px[x, y] = FUNGUS[4] if x < 10 else FUNGUS[3]
    put_px(px, [(4, 5), (9, 4)], hexc("#d8c8e8"))
    return outline(img, base=INK, k=0.72)


def cogwheel():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 7, 1.8, alpha=90)
    px = img.load()
    for y in range(12, 15):       # iron base
        for x in range(2, 14):
            px[x, y] = pick(IRON[1:], 0.75 - (x - 2) * 0.05 - (0.2 if y == 14 else 0))

    def gear(cx, cy, r, teeth, ramp_, rot=0.0):
        for y in range(16):
            for x in range(16):
                dx, dy = x + 0.5 - cx, y + 0.5 - cy
                d = math.hypot(dx, dy)
                a = math.atan2(dy, dx) + rot
                tooth = math.cos(a * teeth) > 0.2
                if d < r - 1.2 or (d < r and tooth):
                    v = 0.65 - dx / r * 0.25 - dy / r * 0.25
                    if d < r * 0.35:
                        v = 0.15
                    elif d < r * 0.5:
                        v = 0.85
                    px[x, y] = pick(ramp_, v)
    gear(11, 8.5, 4.2, 6, IRON[1:], 0.3)
    gear(6, 7.5, 5.4, 8, BRASS_O[1:])
    return outline(img, base=INK, k=0.72)


def pew():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 7.5, 1.6, alpha=85)
    px = img.load()
    for y in range(3, 15):          # back rest
        for x in range(1, 15):
            if y < 9:
                if y == 3 and x in (1, 14):
                    continue
                v = 0.72 - (x - 1) / 13 * 0.4 - (0.18 if y % 3 == 2 else 0)
                px[x, y] = pick(WOOD_O[1:], v)
    for y in range(9, 11):          # seat
        for x in range(0, 16):
            px[x, y] = WOOD_O[5] if y == 9 and x < 9 else WOOD_O[4] if y == 9 else WOOD_O[2]
    for y in range(11, 15):         # side panels and legs
        for x in (1, 2, 13, 14):
            px[x, y] = WOOD_O[3] if x in (1, 13) else WOOD_O[1]
    for x in range(3, 13):
        px[x, 11] = WOOD_O[1]
    put_px(px, [(1, 2), (14, 2)], WOOD_O[4])  # finials
    return outline(img, base=INK, k=0.72)


def lava_vent():
    img = new(16, 16)
    halo(img, 8, 9, 8, LAVA[2], 40, 18)
    contact_shadow(img, 8, 14, 7.5, 1.8, alpha=95)
    px = img.load()
    for y in range(6, 15):
        for x in range(1, 15):
            dx, dy = (x + 0.5 - 8) / 7, (y + 0.5 - 11.5) / 4.6
            if dx * dx + dy * dy > 1 or y > 14:
                continue
            v = 0.6 - dx * 0.3 - dy * 0.2
            if (x * 5 + y * 3) % 11 == 0:
                v -= 0.25
            px[x, y] = pick(BASALT_O[1:], v)
    # the vent mouth and glowing cracks
    for y in range(8, 11):
        for x in range(5, 11):
            d = math.hypot((x + 0.5 - 8) / 3, (y + 0.5 - 9.3) / 1.6)
            if d < 1:
                px[x, y] = LAVA[4] if d < 0.4 else LAVA[3] if d < 0.75 else LAVA[2]
    for (x, y) in ((4, 11), (3, 12), (11, 11), (12, 12), (12, 13), (8, 12), (8, 13)):
        px[x, y] = LAVA[1] if y > 12 else LAVA[2]
    return outline_solid(img)


def urn():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 5.5, 1.6, alpha=90)
    px = img.load()
    prof = {3: 2, 4: 2, 5: 3, 6: 4, 7: 5, 8: 5, 9: 5, 10: 5, 11: 4, 12: 3, 13: 3, 14: 4}
    for y, hw in prof.items():
        for x in range(8 - hw, 8 + hw):
            u = (x - (8 - hw)) / max(1, 2 * hw - 1)
            v = 0.85 - u * 0.65
            if y in (8, 9) and (x % 2 == 0):
                v -= 0.3       # painted band
            px[x, y] = pick(SAND[1:], v)
    for x in range(5, 11):
        px[x, 2] = SAND[4] if x < 8 else SAND[3]
    put_px(px, [(6, 3), (7, 3), (8, 3), (9, 3)], SAND[0])   # dark mouth
    for (x, y) in ((2, 6), (2, 7), (13, 6), (13, 7)):       # handles
        px[x, y] = SAND[3] if x < 8 else SAND[2]
    for x in range(4, 12):
        px[x, 8] = hexc("#2c4a9a") if x % 2 else GOLDR[3]
    return outline(img, base=hexc("#1e1218"), k=0.72)


def candelabra():
    img = new(16, 32)
    halo(img, 8, 6, 8, GLOW[3], 56, 26)
    contact_shadow(img, 8, 29.5, 5, 1.6, alpha=90)
    px = img.load()
    for y in range(10, 29):
        px[7, y] = IRON[3]
        px[8, y] = IRON[1]
    for x in range(2, 14):        # arms
        px[x, 11] = IRON[3] if x < 8 else IRON[2]
    put_px(px, [(2, 10), (13, 10), (2, 9), (13, 9)], IRON[2])
    for x in range(4, 12):        # foot
        px[x, 28] = IRON[3] if x < 8 else IRON[1]
        px[x, 29] = IRON[2] if x < 8 else IRON[1]
    put_px(px, [(6, 20), (9, 20), (6, 21), (7, 21), (8, 21), (9, 21)], IRON[3])  # knop
    for cxx, top in ((2, 5), (7, 3), (13, 5)):
        for y in range(top + 3, 9 + (2 if cxx == 7 else 0)):
            px[cxx, y] = BONE_O[4]
            px[cxx + 1 if cxx < 13 else cxx - 1, y] = BONE_O[3] if cxx < 13 else BONE_O[4]
        fx = cxx if cxx < 13 else cxx - 1
        px[fx, top] = GLOW[2]
        px[fx, top + 1] = GLOW[4]
        px[fx, top + 2] = GLOW[3]
    for x in range(6, 10):
        px[x, 10] = IRON[2]
    return outline_solid(img)


# ---------------------------------------------------------------- extend the atlas
NEW_ROWS = 17                        # rows 0-10 unchanged; 11-16 are new
atlas2 = new(O.COLS * T, NEW_ROWS * T)
atlas2.alpha_composite(O.atlas, (0, 0))


def put2(img, cx, cy):
    atlas2.alpha_composite(img, (cx * T, cy * T))


put2(smithy(), 0, 11)        # Blacksmith    6x4
put2(bank(), 6, 11)          # Bank          6x4
put2(inn(), 12, 11)          # Inn           6x4
put2(brazier(), 18, 11)      # Brazier       1x2
put2(banner(), 19, 11)       # Banner        1x2
put2(ice_crystal(), 18, 13)  # IceCrystal    1x2
put2(giant_mushroom(), 19, 13)  # GiantMushroom 1x2
put2(candelabra(), 0, 15)    # Candelabra    1x2
for i, p in enumerate([anvil(), gold_pile(), sarcophagus(), cogwheel(), pew(), lava_vent(), urn()]):
    put2(p, 1 + i, 15)       # Anvil, GoldPile, Sarcophagus, Cogwheel, Pew, LavaVent, Urn  1x1 at (1..7, 15)
assert atlas2.crop((0, 0, O.COLS * T, O.ROWS * T)).tobytes() == O.atlas.tobytes()
atlas2.save(os.path.join(OUT, "objects.png"))
print("content art written")
