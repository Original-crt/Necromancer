#!/usr/bin/env python3
"""The rival necromancer's sprite (assets/sprites/rival.png), made from the player's necromancer.

Six 16x16 frames: 0-3 walk (the player's frames 2-5), 4 casting (6), 5 raising the dead (7). The violet robe
becomes crimson and near-black, the green soul glow burns orange.
"""
import colorsys
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SPR = os.path.join(HERE, "..", "assets", "sprites")


def recolor(c):
    r, g, b, a = c
    if a == 0:
        return c
    h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
    deg = h * 360
    if 70 <= deg <= 170 and s > 0.25:          # soul glow: green -> ember orange
        nh, ns, nv = 18 / 360, min(1, s * 1.1), v
    elif 230 <= deg <= 300 and s > 0.15:       # robe: violet -> crimson, a touch darker
        nh, ns, nv = 354 / 360, min(1, s * 1.3), v * 0.72
    else:
        return c
    nr, ng, nb = colorsys.hsv_to_rgb(nh, ns, nv)
    return (int(nr * 255), int(ng * 255), int(nb * 255), a)


def main():
    src = Image.open(os.path.join(SPR, "necro_anim.png")).convert("RGBA")
    out = Image.new("RGBA", (16 * 6, 16), (0, 0, 0, 0))
    for i, f in enumerate([2, 3, 4, 5, 6, 7]):
        fr = src.crop((f * 16, 0, f * 16 + 16, 16))
        px = fr.load()
        for y in range(16):
            for x in range(16):
                px[x, y] = recolor(px[x, y])
        out.paste(fr, (i * 16, 0))
    out.save(os.path.join(SPR, "rival.png"))
    print("wrote rival.png")


if __name__ == "__main__":
    main()
