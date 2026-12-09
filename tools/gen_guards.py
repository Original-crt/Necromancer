#!/usr/bin/env python3
"""Village soldiers (imported by gen_art.py after gen_content): the swordsman and the shieldbearer.
The spearman is the original guard sprite (helmet, red tabard, spear).

  swordsman     4 frames: walk cycle, sword held high.
  shieldbearer  5 frames: walk cycle, then f4 = shield raised (crouched behind it, only the helmet showing).
"""
import gen_chars as C
from gen_chars import (BASE, GOLD, STEEL, WOOD, BOOTS, Mat, compose, leg_mats, merge, mats, ramp, render, save, strip,
                       humanoid, skin_mats, cloth, far_arm, E, LEGS)

TABARD_R = ramp("b4363c")

# ---------------------------------------------------------------- swordsman (open helm, red tabard, raised arming sword)
SWORD_P = merge(BASE, skin_mats(), mats(STEEL, "s1234"), cloth(TABARD_R, "c", "C", "x", "5", "6", "7", "8"),
                mats(ramp("8a6a4a"), "l"), mats(GOLD, "y"), {"W": C.solid((236, 240, 246)), "B": C.solid((150, 160, 182))},
                leg_mats(ramp("6c6878"), BOOTS))
SW_HEAD = ["", "......ssss......", ".....ssssss.....", "....ssssssss....", ".....sfkffkf....", ".....sffff1f....",
           "......ffff......"]
SW_TORSO = E + [".....llllll.....", ".....cclccc.....", ".....cccccc.....", ".....cyyyyc....."]
SW_NEAR = ["", "", "", "", "", "", "", "...........F....", "...........C....", "...........C....", "...........C...."]
SW_BLADE = ["", "............W...", "............BW..", "............BW..", "............BW..", "............BW..",
            "...........yyyy.", "............l...", ""]
SWORDSMAN = humanoid(SW_HEAD, SW_TORSO, SW_NEAR, far_arm("x"), weapon=SW_BLADE)
save(strip([render(r, SWORD_P) for r in SWORDSMAN]), "swordsman.png")

# ---------------------------------------------------------------- shieldbearer (great helm, tower shield, short mace)
SHIELD_W = ramp("7a2a30")
SHIELD_P = merge(BASE, skin_mats(), mats(STEEL, "s1234"), cloth(TABARD_R, "c", "C", "x", "5", "6", "7", "8"),
                 mats(STEEL, "a", group="arm"), {"A": Mat(STEEL, 1, group="arm")}, mats(GOLD, "y"),
                 {"d": Mat(SHIELD_W, None, group="shield"), "D": Mat(STEEL, 1, group="shield"),
                  "Y": Mat(GOLD, 3, group="shield")}, mats(WOOD, "n"),
                 leg_mats(ramp("5c5868"), BOOTS))
SB_HEAD = ["", "......ssss......", ".....ssssss.....", ".....ssssss.....", ".....sskkks.....", ".....ssssss.....",
           "......ssss......"]
SB_TORSO = E + ["....ssssssss....", ".....cccccc.....", ".....cccccc.....", ".....cccccc....."]
SB_FAR = ["", "", "", "", "", "", "", "....a...........", "....a...........", "....A...........", "...sss.........."]
# The tower shield is carried in front, covering the body from the shoulders to the shins.
SB_SHIELD = ["", "", "", "", "", "", "..........DDDD..", ".........DddddD.", ".........DdYYdD.", ".........DdYYdD.",
             ".........DddddD.", ".........DdYYdD.", ".........DddddD.", "..........DddD..", "...........DD..."]
SHIELDBEARER = humanoid(SB_HEAD, SB_TORSO, ["", "", "", "", "", "", ""], SB_FAR, extra=SB_SHIELD, swing=[0, 0, 0, 0])
# f4: braced behind the raised shield, crouched a pixel lower, the shield up to the helmet's eye slit.
SB_UP = [".........DDDDD..", "........DdddddD.", "........DdYYYdD.", "........DdYYYdD.", "........DdddddD.",
         "........DdYYYdD.", "........DdddddD.", "........DdddddD.", ".........DdddD..", "..........DDD..."]
braced = compose(16, 16, (SB_FAR, 0, 1), (LEGS[0], 0, 12), (SB_TORSO, 0, 2), (SB_HEAD, 0, 2), (SB_UP, 0, 5))
SHIELDBEARER.append(braced)
save(strip([render(r, SHIELD_P) for r in SHIELDBEARER]), "shieldbearer.png")
