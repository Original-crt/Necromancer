#!/usr/bin/env python3
"""Generates all placeholder pixel art for Necromancer.

Run from the project root:  python3 tools/gen_art.py
Writes PNGs into assets/sprites/. Tile order must match src/Tiles.cs.
"""
import math
import os
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sprites")
os.makedirs(OUT, exist_ok=True)
T = 16

PAL = {
    ".": None,
    "k": (26, 20, 36),      # outline
    "p": (52, 36, 84),      # robe dark
    "P": (94, 63, 143),     # robe
    "L": (140, 104, 196),   # robe light
    "s": (201, 212, 197),   # pale skin
    "e": (124, 255, 107),   # necro glow
    "g": (89, 227, 107),    # magic green
    "b": (230, 223, 200),   # bone
    "B": (168, 159, 134),   # bone shadow
    "r": (200, 40, 50),     # red
    "R": (120, 20, 30),     # dark red
    "o": (230, 140, 40),    # orange
    "y": (250, 220, 90),    # yellow
    "w": (250, 250, 250),   # white
    "n": (110, 70, 40),     # brown
    "N": (70, 45, 28),      # dark brown
    "t": (150, 110, 70),    # tan
    "c": (60, 150, 220),    # cyan/blue
    "C": (30, 80, 150),     # dark blue
    "G": (60, 140, 60),     # green
    "D": (30, 80, 40),      # dark green
    "a": (120, 120, 130),   # grey
    "A": (70, 70, 80),      # dark grey
    "f": (240, 190, 160),   # human skin
    "F": (190, 130, 100),   # human skin shade
    "m": (150, 60, 170),    # magenta
    "h": (240, 240, 200),   # pale yellow hair/beard
}


def sprite(rows, pal=PAL):
    h = len(rows)
    w = max(len(r) for r in rows)
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            c = pal.get(ch)
            if c is not None:
                img.putpixel((x, y), c + (255,))
    return img


def strip(frames):
    w, h = frames[0].size
    img = Image.new("RGBA", (w * len(frames), h), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        img.paste(f, (i * w, 0))
    return img


def fix(rows, w=16):
    return [(r + "." * w)[:w] for r in rows]


def save(img, name):
    img.save(os.path.join(OUT, name))


# ---------------------------------------------------------------- characters
NECRO = fix([
    "................",
    "......kkkk......",
    ".....kPPPPk.....",
    "....kPPLPPPk....",
    "....kPkkkkPk..g.",
    "....kPekkePk.geg",
    "....kPkkkkPk..g.",
    "...kPPPkkPPPk.b.",
    "..kPPpPPPPpPPkb.",
    "..kPpPPPPPPpPsb.",
    "...kpPPPPPPpk.b.",
    "...kpPPgPPPpk.b.",
    "...kpPPPPPPpk.b.",
    "..kppPPPPPPppkb.",
    "..kkkpkkkkpkkkb.",
    "....kk....kk..b.",
])


# Creature, hero and player sprites live in gen_chars.py (imported at the end).


def scale(img, k):
    return img.resize((img.width * k, img.height * k), Image.NEAREST)


# 8x8 projectiles and pickups
# bone bolt in 8 directions (frame 0 = east, then clockwise); rotating pixel art at odd angles breaks it up
_bh = sprite(fix(["........", "........", "........", ".kkkkkk.", "kBbbbbbk", ".kkkkkk.", "........", "........"], 8))
_bd = sprite(fix(["........", "......kk", "....kkbk", "..kkbbk.", ".kbbbk..", "kBbkk...", "kkk.....", "........"], 8))
save(strip([_bh, _bd.transpose(Image.FLIP_TOP_BOTTOM), _bh.transpose(Image.ROTATE_270),
            _bd.transpose(Image.ROTATE_180), _bh.transpose(Image.FLIP_LEFT_RIGHT),
            _bd.transpose(Image.FLIP_LEFT_RIGHT), _bh.transpose(Image.ROTATE_90), _bd]), "bolt.png")
save(sprite(fix(["..kkkk..", ".krrrrk.", "krroorrk", "kroyyork", "kroyyork", "krroorrk", ".krrrrk.", "..kkkk.."], 8)), "orb_red.png")
save(sprite(fix(["...gg...", "..gegg..", ".geeeeg.", ".geeeeg.", "..geeg..", "...gg...", "........", "........"], 8)), "soul.png")
save(sprite(fix(["..kkkk..", ".kyyyyk.", "kyywyyyk", "kywyyyok", "kyyyyyok", "kyyyyook", ".kyoook.", "..kkkk.."], 8)), "coin.png")

CHEST = fix([
    "................",
    "................",
    "................",
    "..kkkkkkkkkkkk..",
    ".knnnnnnnnnnnnk.",
    ".knNNNNNNNNNNnk.",
    ".knnnnnnnnnnnnk.",
    ".kkkkkkyykkkkkk.",
    ".knnnnnyynnnnnk.",
    ".knnnnnkknnnnnk.",
    ".knnnnnnnnnnnnk.",
    ".knNNNNNNNNNNnk.",
    ".knnnnnnnnnnnnk.",
    ".kkkkkkkkkkkkkk.",
    "................",
    "................",
])
CHEST_OPEN = fix([
    "................",
    "..kkkkkkkkkkkk..",
    ".knnnnnnnnnnnnk.",
    ".knNNNNNNNNNNnk.",
    ".kkkkkkkkkkkkkk.",
    ".kyyywyyywyyyyk.",
    ".kkyyyyyyyyyykk.",
    ".kkkkkkkkkkkkkk.",
    ".knnnnnnnnnnnnk.",
    ".knnnnnkknnnnnk.",
    ".knnnnnnnnnnnnk.",
    ".knNNNNNNNNNNnk.",
    ".knnnnnnnnnnnnk.",
    ".kkkkkkkkkkkkkk.",
    "................",
    "................",
])
save(strip([sprite(CHEST), sprite(CHEST_OPEN)]), "chest.png")

# explosion: 4 frames of a clean necrotic burst, drawn at three sizes so it is never scaled
# (scaling pixel art by fractions makes uneven, wobbly pixels). No random noise: no stray pixels.
def burst(size):
    frames = []
    c = size / 2 - 0.5
    R = size / 2 - 0.5
    for i in range(4):
        img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        for y in range(size):
            for x in range(size):
                d = ((x - c) ** 2 + (y - c) ** 2) ** 0.5 / R
                ang = math.atan2(y - c, x - c)
                col = None
                if i == 0:
                    if d < 0.22: col = PAL["w"] + (255,)
                    elif d < 0.38: col = PAL["e"] + (255,)
                elif i == 1:
                    if d < 0.35: col = PAL["w"] + (255,)
                    elif d < 0.6: col = PAL["e"] + (255,)
                    elif d < 0.72: col = PAL["g"] + (255,)
                elif i == 2:
                    if 0.55 <= d < 0.72: col = PAL["e"] + (255,)
                    elif 0.72 <= d < 0.92: col = PAL["g"] + (255,)
                    elif d < 0.55: col = PAL["g"] + (90,)
                else:
                    if 0.84 <= d < 1.0 and math.sin(ang * 6) > -0.2: col = PAL["g"] + (170,)
                if col:
                    img.putpixel((x, y), col)
        frames.append(img)
    return strip(frames)


save(burst(16), "explosion_s.png")
save(burst(32), "explosion.png")
save(burst(64), "explosion_l.png")


# project icon
icon = Image.new("RGBA", (64, 64), (26, 20, 36, 255))
icon.alpha_composite(scale(sprite(NECRO), 4), (0, 0))
icon.save(os.path.join(OUT, "..", "..", "icon.png"))

print("generated", len(os.listdir(OUT)), "sprite files")


_ah = sprite(fix(["........", "........", "........", "k.......", "nttttttw", "k.......", "........", "........"], 8))
_ad = sprite(fix(["........", "......ww", "......tw", ".....t..", "....t...", ".kt.....", ".nk.....", "........"], 8))
save(strip([_ah, _ad.transpose(Image.FLIP_TOP_BOTTOM), _ah.transpose(Image.ROTATE_270),
            _ad.transpose(Image.ROTATE_180), _ah.transpose(Image.FLIP_LEFT_RIGHT),
            _ad.transpose(Image.FLIP_LEFT_RIGHT), _ah.transpose(Image.ROTATE_90), _ad]), "arrow.png")

# Thrown knife (8 directions like the arrow) and a villager's stone.
_kh = sprite(fix(["........", "........", "........", ".k......", "Nnkaaaww", ".k......", "........", "........"], 8))
_kd = sprite(fix(["........", "......ww", ".....aw.", "....aa..", "...k....", ".nk.....", ".Nn.....", "........"], 8))
save(strip([_kh, _kd.transpose(Image.FLIP_TOP_BOTTOM), _kh.transpose(Image.ROTATE_270),
            _kd.transpose(Image.ROTATE_180), _kh.transpose(Image.FLIP_LEFT_RIGHT),
            _kd.transpose(Image.FLIP_LEFT_RIGHT), _kh.transpose(Image.ROTATE_90), _kd]), "knife.png")
save(sprite(fix([".kkk..", "kaaak.", "kawaAk", "kaaaAk", ".kAAk.", "..kk.."], 6)), "stone.png")


import gen_objects  # noqa: E402,F401  (objects atlas, shadows, candle)


save(sprite(fix(["..oooo..", ".oyyyyo.", "oyywwyyo", "oywwwwyo", "oywwwwyo", "oyywwyyo", ".oyyyyo.", "..oooo.."], 8)), "holy.png")


# ---------------------------------------------------------------- HUD icons (12x12)
def fix12(rows):
    rows = [(r + "." * 12)[:12] for r in rows]
    return rows + ["." * 12] * (12 - len(rows))


HUD_SKULL = ["...kkkkkk...", "..kbbbbbbk..", ".kbbbbbbbbk.", ".kbbbbbbbbk.", ".kbkkbbkkbk.", ".kbkrbbkrbk.",
             ".kbbbbbbbbk.", "..kbbkkbbk..", "...kbbbbk...", "...kbkbkk...", "....kkkk...."]
HUD_ICONS = [
    ["....kkkk....", "..kkyyyykk..", ".kyyyyyyyok.", ".kyywwyyyok.", "kyywyyyyyyok", "kyyyyyyyyyok",
     "kyyyyyyyyyok", "kyyyyyyyyook", ".kyyyyyyook.", ".kooyyyoook.", "..kkooookk..", "....kkkk...."],     # 0 gold
    HUD_SKULL,                                                                                           # 1 kills
    [r.replace("b", "L").replace("r", "e") for r in HUD_SKULL],                                          # 2 minions
    ["..........kk", ".........kek", "........kegk", ".......kegk.", "......kegk..", ".....kegk...",
     "....kegk....", "...kegk.....", "..kegk......", ".kbbk.......", "kbbk........", "kkk........."],   # 3 bolt
    ["....e..e....", "..e.kkk..e..", "...kbkbk....", "...kbkbkk...", "...kbbbbbk..", "...kbbbbk...",
     "....kbbk....", "....kbbk....", "..nnkbbknn..", ".nNNNNNNNNn.", "nNNNNNNNNNNn"],                    # 4 raise
    ["............", "......kkk...", "......kPPk..", "......kPPk..", "kkkk..kPPk..", "......kPPPk.",
     ".kkkkkkPPPPk", "......kkkkkk", "..kkk.......", "............", "kkkkk......."],                    # 5 dash
    [".....e......", "..e..g...e..", "...g.e..g...", "....geeg....", ".egeewweege.", "...gewweg...",
     "....geeg....", "...g.ge.g...", "..e..g...e..", "......e....."],                                    # 6 sacrifice
    [".....kk.....", "....kyyk....", "....kyyk....", "kkkkkyykkkkk", "kyyyyyyyyyyk", ".kyyyyyyyyk.",
     "..kyyyyyyk..", "..kyyyyyyk..", ".kyyykkyyyk.", ".kyyk..kyyk.", "kyk......kyk", "kk........kk"],   # 7 stat point
    [".kkkkkkkkkk.", "..kttttttk..", "...kyyyyk...", "....kyyk....", ".....kk.....", "....k..k....",
     "...k.yy.k...", "..kyyyyyyk..", ".kkkkkkkkkk."],                                                    # 8 hunt timer
    ["............", "..kkkkkkkk..", ".kffffffffk.", "kffkkffkkffk", "kfk..kk..kfk", "kffkkffkkffk",
     ".kffffffffk.", "..kffFFffk..", "...kffffk...", "....kkkk...."],                                    # 9 disguise
    [".kkkkkkkkkk.", "kttttttttttk", "ktnntttnnttk", "kttntnttnttk", "ktttnttttntk", "kttnttnntttk",
     "ktnttttttntk", "ktttnnttnttk", "kttttttttttk", ".kkkkkkkkkk."],                                    # 10 map
    ["....kkkk....", "...kn..nk...", "..kkkkkkkk..", ".knnnnnnnnk.", "kntttttttnnk", "kntttyyttnnk",
     "knttttttttnk", "knnttttttnnk", ".knnnnnnnnk.", "..kkkkkkkk.."],                                    # 11 bag
    ["....kkkk....", "....kLLk....", "....kkkk....", "kkkk....kkkk", "kLLk.kk.kLLk", "kkkk.ke.kkkk",
     ".....kk.....", "............", ".kkkk..kkkk.", ".kLLk..kLLk.", ".kkkk..kkkk."],                    # 12 formation
    ["...kkkkkk...", "..kLLLLLLk..", ".kLkkLLkkLk.", ".kLkeLLkeLk.", ".kLLLLLLLLk.", "..kLkLkLkk..",
     "..kLLLLLk...", ".kPkLLLkPk..", "kPPPkkkPPPk.", ".kPPPPPPPk..", "..kkkkkkk..."],                     # 13 summon legion
    ["...kkkkk....", "..kLLLLLk...", ".kLk...kLk..", "kLk.....kLk.", "kLk..k..kk..", "kLk.kek.....",
     "kLk..k...k..", "kLk.....kLk.", ".kLk...kLLk.", "..kLLLLLLLLk", "...kkkkkkLk.", "........kk.."],   # 14 recall
    ["...kkkkkk...", "..kPLLLLPk..", ".kPpkkkkpPk.", "kPpk....kpPk", "kLk..kk..kLk", "kLk.kLLk.kLk",
     "kLk.kLLk.kLk", "kLk..kk..kLk", "kPpk....kpPk", ".kPpkkkkpPk.", "..kPLLLLPk..", "...kkkkkk..."],   # 15 veil
    ["e...kk....e.", "...kbbk.....", "..kbkbkk..e.", "..kbkbkbk...", "..kbbbbbk...", ".e.kbbbk....",
     "....kbBk....", "..e.kbBk.e..", "..ggkBBkgg..", ".gDDDDDDDDg.", "gDNNNNNNNNDg", "kkkkkkkkkkkk"],   # 16 arise
]
save(strip([sprite(fix12(r)) for r in HUD_ICONS]), "hud_icons.png")

# ---------------------------------------------------------------- characters, creatures, heroes, the necromancer
import gen_chars  # noqa: E402,F401

# ---------------------------------------------------------------- content update: new dungeons, village POIs, fortress
import gen_content  # noqa: E402,F401
import gen_guards  # noqa: E402,F401  (swordsman and shieldbearer)
import gen_bosses  # noqa: E402  (the nine 48px dungeon bosses)

for _fn, _pal, _name, _alpha in gen_bosses.BOSSES:
    gen_bosses.save_boss(_fn, _pal, _name, _alpha)
