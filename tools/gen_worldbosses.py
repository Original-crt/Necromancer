#!/usr/bin/env python3
"""World boss sprites: the Bone Dragon, the Elder Treant and the Kraken. Run: python3 tools/gen_worldbosses.py

They use the dungeon bosses' drawing engine (gen_bosses.py) on a bigger canvas: NINE 96x96 frames per strip
(864x96), feet (or the waterline) on y=93, facing right:
  f0..f3  move cycle (the dragon flaps, the treant walks, the kraken sways in the water)
  f4..f5  wind-up (loops)
  f6..f8  attack, played once (start, impact with effect, follow-through)
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen_bosses as gb  # noqa: E402

gb.W = gb.H = 96
gb.GROUND = 93
from gen_bosses import Cv, R, hx, polar, lp, ik, sparks, burst, tatter, save_boss  # noqa: E402

G = 93


def flap(f):
    """Wing angle (screen degrees) for the dragon: up, level, down, level; raised in the wind-up, swept back to strike."""
    return {0: -118, 1: -150, 2: 172, 3: -150, 4: -108, 5: -102, 6: -140, 7: -160, 8: -150}[f]


# ================================================================ the Bone Dragon
# A skeletal wyvern held up by spectral wings: a horned skull with soul-fire eyes, a long vertebral neck,
# a ribcage burning green inside, ragged violet membranes on bone fingers, a whip of a tail and hooked claws.
# Attack: rears back, the jaw glowing, then breathes a gout of soul fire.
DRAGON_P = {
    "bone": R("f4ecd6", "cbbf9e", "8e8169", "4a3f4c"),
    "boned": R("c2b698", "938870", "62584a", "2e2830"),
    "horn": R("6a6478", "46404f", "2a2632", "16131c"),
    "wing": R("7a62a0", "553f7c", "382a58", "1e1636"),
    "wingd": R("5a4880", "3e2e60", "2a2046", "160f28"),
    "glow": [hx("d8ffa0")],
    "glow2": [hx("7ef070")],
    "glowd": [hx("2f9a4a")],
    "fx0": [hx("f4ffe0")],
    "fx1": [hx("b0ff78")],
    "fx2": [hx("48cc5e")],
    "fx3": [hx("1f7a44")],
}


def dragon_wing(cv, S, ang, far):
    """A bone arm with three fingers and a tattered membrane between them."""
    m, b = ("wingd", "boned") if far else ("wing", "bone")
    L = 0.8 if far else 0.92
    wrist = polar(S, ang, 17 * L)
    tips = [polar(wrist, ang + d, l * L) for d, l in ((-28, 24), (8, 26), (42, 20))]
    back = (S[0] - 12, S[1] + 8)
    cv.part()
    pts = [S, wrist, tips[0]]
    for i in range(len(tips) - 1):
        a, c = tips[i], tips[i + 1]
        mid = lp(a, c, 0.5)
        sag = polar(mid, ang + 90, 4)
        pts += [lp(a, sag, 0.5), sag, lp(sag, c, 0.5), c]
    pts += tatter(tips[-1], back, 3, 3, seed=7 + int(far)) + [back]
    cv.poly(pts, m, far=far)
    cv.part()
    cv.seg(S, wrist, 1.8, b, 1.4, far=far)
    for t in tips:
        cv.seg(wrist, t, 1.1, b, 0.5, far=far)
    cv.disc(wrist[0], wrist[1], 1.8, b, far=far)
    cv.line(wrist, polar(wrist, ang - 70, 4), "horn", far=far)   # the thumb claw


def dragon(f):
    cv = Cv(DRAGON_P)
    bob = {0: -2, 1: 0, 2: 2, 3: 0, 4: -3, 5: -4, 6: -1, 7: 1, 8: 1}[f]
    B = (40, 54 + bob)
    ang = flap(f)
    S = (B[0] + 6, B[1] - 6)
    if f < 4:
        Hd, jaw = (B[0] + 32, B[1] - 15 + (1 if f % 2 else 0)), 1
    else:
        Hd, jaw = {4: ((B[0] + 22, B[1] - 26), 4), 5: ((B[0] + 21, B[1] - 27), 5), 6: ((B[0] + 32, B[1] - 14), 6),
                   7: ((B[0] + 36, B[1] - 8), 7), 8: ((B[0] + 34, B[1] - 10), 4)}[f]

    # breath behind nothing: drawn last, but the far wing and tail first
    dragon_wing(cv, (S[0] - 2, S[1] - 1), ang + 14, True)

    # tail: a whip of vertebrae curling down behind
    cv.part()
    wig = (0, 1.5, 0, -1.5, 1, 1, -1, -2, -1)[f]
    tail = [(B[0] - 11, B[1] + 2)]
    for i in range(1, 9):
        x = B[0] - 11 - i * 4.2
        y = B[1] + 2 + i * 2.6 + math.sin(i * 0.8 + f * 1.3) * (1.5 + i * 0.3) + wig * i * 0.15
        tail.append((x, y))
    cv.chain(tail, 3.0, "bone", 0.6)
    for p in tail[1:-1:2]:
        cv.px(p[0], p[1] - 2, "bone", tone=3, detail=True)
    end = tail[-1]
    cv.part()
    cv.poly([end, (end[0] - 4, end[1] - 3), (end[0] - 6, end[1] + 2), (end[0] - 1, end[1] + 2)], "horn")

    # far legs, claws hanging (or reaching in the strike)
    for dx, far in ((-6, True), (6, True)):
        cv.part()
        hip = (B[0] + dx, B[1] + 6)
        claw = (hip[0] + 3 + (3 if f >= 6 else 0), hip[1] + 13 - (2 if f in (4, 5) else 0))
        kn = ik(hip, claw, 8, 8, 1)
        cv.seg(hip, kn, 1.3, "boned", 1.1, far=far)
        cv.seg(kn, claw, 1.1, "boned", 0.8, far=far)
        for k in (-1, 0, 1):
            cv.line(claw, (claw[0] + 2 + k, claw[1] + 2), "horn", far=far)

    # ribcage
    cv.part()
    cv.ell(B[0], B[1], 14, 9, "bone")
    for i in range(-3, 4):
        x = B[0] + i * 3.4
        cv.line((x, B[1] - 6), (x - 1, B[1] + 6), "bone", tone=3, detail=True)
    for dx, dy, m in ((0, 0, "glow"), (-3, 1, "glow2"), (3, 1, "glow2"), (-1, 3, "glowd"), (2, -2, "glow2"), (-4, -1, "glowd")):
        cv.px(B[0] + dx, B[1] + dy, m, detail=True)
    # spine ridge along the top
    cv.part()
    for i in range(-4, 5):
        x = B[0] + i * 3.2
        cv.poly([(x - 1, B[1] - 8), (x + 1, B[1] - 8), (x - 0.5, B[1] - 12 - (i % 2))], "horn")

    # neck: vertebrae from the chest up to the skull
    cv.part()
    c0 = (B[0] + 12, B[1] - 4)
    mid = (lp(c0, Hd, 0.5)[0] - 2, lp(c0, Hd, 0.5)[1] - 5)
    neck = [lp(lp(c0, mid, t), lp(mid, Hd, t), t) for t in [i / 7 for i in range(8)]]
    cv.chain(neck, 3.2, "bone", 2.2)
    for p in neck[1:-1]:
        cv.px(p[0], p[1] - 3, "horn", detail=True)
        cv.px(p[0] - 1, p[1] + 1, "bone", tone=3, detail=True)

    # skull
    hx_, hy_ = Hd
    cv.part()
    cv.chain([(hx_ - 3, hy_ - 2), (hx_ - 8, hy_ - 6), (hx_ - 11, hy_ - 11), (hx_ - 10, hy_ - 15)], 1.8, "horn", 0.4, far=True)
    cv.part()
    cv.poly([(hx_ - 6, hy_ - 5), (hx_ + 2, hy_ - 6), (hx_ + 12, hy_ - 3), (hx_ + 13, hy_), (hx_ + 4, hy_ + 2), (hx_ - 5, hy_ + 3)], "bone")
    cv.ell(hx_ - 2, hy_ - 2, 5, 4.5, "bone")
    cv.line((hx_ + 3, hy_ - 1), (hx_ + 12, hy_ - 1), "bone", tone=3, detail=True)
    for k in range(4, 13, 3):
        cv.px(hx_ + k, hy_ + 1, "fx0", detail=True)   # upper teeth
    cv.px(hx_, hy_ - 3, "glow", detail=True)
    cv.px(hx_ + 1, hy_ - 3, "glow2", detail=True)
    cv.px(hx_ - 1, hy_ - 3, "glowd", detail=True)
    # lower jaw, open by 'jaw'
    cv.part()
    ja = math.radians(8 + jaw * 5)
    j0 = (hx_ - 3, hy_ + 2)
    j1 = (j0[0] + math.cos(ja) * 15, j0[1] + math.sin(ja) * 15)
    cv.seg(j0, j1, 1.6, "bone", 1.0)
    for k in (5, 9, 13):
        p = (j0[0] + math.cos(ja) * k, j0[1] + math.sin(ja) * k - 1.5)
        cv.px(p[0], p[1], "fx0", detail=True)
    if jaw >= 4:
        cv.part()
        mouth = lp((hx_ + 8, hy_ + 1), j1, 0.4)
        cv.disc(mouth[0], mouth[1] + 0.5, 1.6 + (jaw - 4) * 0.3, "glow2", noout=True)
        cv.px(mouth[0], mouth[1], "glow", noout=True)
    # near horn
    cv.part()
    cv.chain([(hx_ - 2, hy_ - 4), (hx_ - 6, hy_ - 9), (hx_ - 7, hy_ - 14), (hx_ - 5, hy_ - 18)], 2.0, "horn", 0.4)

    # near legs
    for dx in (-8, 4):
        cv.part()
        hip = (B[0] + dx, B[1] + 7)
        claw = (hip[0] + 4 + (4 if f >= 6 else 0), hip[1] + 14 - (3 if f in (4, 5) else 0))
        kn = ik(hip, claw, 9, 8, 1)
        cv.seg(hip, kn, 1.6, "bone", 1.2)
        cv.seg(kn, claw, 1.2, "bone", 0.9)
        for k in (-1, 0, 1):
            cv.line(claw, (claw[0] + 2 + k, claw[1] + 3), "horn")

    dragon_wing(cv, S, ang, False)

    # effects
    if f in (4, 5):
        mouth = (hx_ + 10, hy_ + 3)
        sparks(cv, [(mouth[0] + a, mouth[1] + b) for a, b in ((2, -3), (4, 1), (-1, 4), (5, -1), (3, 3))[: 3 + f - 4]], "fx1")
    if f == 6:
        o = (hx_ + 14, hy_ + 4)
        cv.ell(o[0] + 4, o[1] + 1, 5, 3, "fx2", noout=True)
        cv.ell(o[0] + 3, o[1] + 1, 3, 2, "fx1", noout=True)
    if f == 7:
        o = (hx_ + 14, hy_ + 6)
        for k, r in ((6, 4), (13, 6), (21, 7.5), (29, 8)):
            c = (min(o[0] + k, 92 - r), o[1] + k * 0.45)
            cv.ell(c[0], c[1], r, r * 0.75, "fx3" if k > 20 else "fx2", noout=True)
            cv.ell(c[0], c[1], r * 0.6, r * 0.45, "fx1", noout=True)
            cv.ell(c[0] - 1, c[1], r * 0.25, r * 0.2, "fx0", noout=True)
    if f == 8:
        o = (hx_ + 16, hy_ + 7)
        for k, r in ((10, 3), (18, 4), (25, 3)):
            cv.ell(min(o[0] + k, 90), o[1] + k * 0.5, r, r * 0.7, "fx3", noout=True)
        sparks(cv, [(o[0] + 8, o[1] - 2), (o[0] + 20, o[1] + 1), (o[0] + 14, o[1] + 9)], "fx2")
    return cv


# ================================================================ the Elder Treant
# An ancient walking oak: a split, mossy trunk with a hollow face and two amber eyes, a heavy leafy crown,
# branch arms ending in twig claws and root feet. Attack: both arms raised high, then a slam into the earth
# that sends roots and dirt flying.
TREANT_P = {
    "bark": R("a8875a", "7a5a3a", "523c28", "2c1e14"),
    "barkd": R("86684a", "604630", "3e2c1e", "22160e"),
    "leaf": R("9ad860", "62a43c", "3e7230", "1e3c18"),
    "leafd": R("6aa844", "467c30", "2c5424", "162c12"),
    "moss": R("b6d46a", "86a446", "5a7432"),
    "cap": R("e85a4a", "b0382e", "6e2420"),
    "hollow": [hx("1a1008")],
    "eye": [hx("ffd860")],
    "eye2": [hx("ff9a2e")],
    "fx0": [hx("f0e6c8")],
    "fx1": [hx("b89a6a")],
    "fx2": [hx("7a5e3e")],
    "fx3": [hx("4a3624")],
}


def leaf_cluster(cv, c, r, mat, seed, far=False):
    rnd = (seed * 9301 + 49297) % 233280
    cv.part()
    for k in range(5):
        a = (rnd % 360) + k * 72
        rr = r * (0.55 + ((rnd >> k) % 5) * 0.06)
        p = polar(c, a, r * 0.45)
        cv.disc(p[0], p[1], rr, mat, far=far)
    cv.disc(c[0], c[1], r * 0.7, mat, far=far)


def twig_hand(cv, w, ang, mat, far=False):
    for d, l in ((-30, 6), (0, 7), (28, 6)):
        e = polar(w, ang + d, l)
        cv.seg(w, e, 1.0, mat, 0.4, far=far)


def root_foot(cv, foot, mat, far=False):
    fx, fy = foot
    for dx, l in ((-5, 4), (-1, 5), (4, 6)):
        cv.seg((fx, fy - 2), (fx + dx, fy), 1.4, mat, 0.6, far=far)


def treant(f):
    cv = Cv(TREANT_P)
    cx = 44
    if f < 4:
        ff, nf, bob = gb.walk_feet(f, cx, 6, lift=3)
        sway = (0, 1, 0, -1)[f]
        lean = 0
    else:
        bob = {4: -2, 5: -3, 6: 0, 7: 3, 8: 2}[f]
        sway = 0
        lean = {4: -2, 5: -3, 6: 2, 7: 5, 8: 4}[f]
        ff = (cx + 9, G)
        nf = (cx - 8, G)
    hip = (cx, 64 + bob)
    sh = (cx + lean + 1, 36 + bob)

    # crown behind (far clusters)
    for i, (dx, dy, r) in enumerate(((-16, -6, 10), (14, -8, 9), (-4, -16, 11), (6, -14, 9))):
        leaf_cluster(cv, (sh[0] + dx + sway, sh[1] + dy), r, "leafd", 3 + i, far=True)

    # arms: shoulder -> elbow -> hand
    if f < 4:
        swing = (-4, 0, 4, 0)[f]
        hands = [((sh[0] - 13 - swing, sh[1] + 22), 110), ((sh[0] + 15 + swing, sh[1] + 21), 70)]
    elif f in (4, 5):
        t = f - 4
        hands = [((sh[0] - 8, sh[1] - 20 - t), -110), ((sh[0] + 12, sh[1] - 21 - t), -70)]
    elif f == 6:
        hands = [((sh[0] + 12, sh[1] - 18), -30), ((sh[0] + 22, sh[1] - 14), -20)]
    else:
        hands = [((sh[0] + 22, 78), 60), ((sh[0] + 30, 82), 40)]
    far_s, near_s = (sh[0] - 9, sh[1] + 3), (sh[0] + 9, sh[1] + 3)

    cv.part()
    (fh, fa) = hands[0]
    el = ik(far_s, fh, 15, 14, 1 if f < 4 else -1)
    cv.seg(far_s, el, 4.2, "barkd", 3.2, far=True)
    cv.seg(el, fh, 3.2, "barkd", 2.0, far=True)
    twig_hand(cv, fh, fa, "barkd", far=True)

    # far leg (a root leg)
    cv.part()
    k = ik((hip[0] - 4, hip[1]), ff, 15, 15, 1)
    cv.seg((hip[0] - 4, hip[1]), k, 5.4, "barkd", 4.4, far=True)
    cv.seg(k, (ff[0], ff[1] - 2), 4.4, "barkd", 3.8, far=True)
    root_foot(cv, ff, "barkd", far=True)

    # trunk
    cv.part()
    cv.poly([(hip[0] - 11, hip[1] + 3), (hip[0] + 11, hip[1] + 3), (sh[0] + 14, sh[1] + 2), (sh[0] + 8, sh[1] - 6),
             (sh[0] - 8, sh[1] - 7), (sh[0] - 14, sh[1] + 2)], "bark")
    for i, dx in enumerate((-7, -2, 4, 9)):
        top = (sh[0] + dx * 0.9, sh[1] + 2)
        bot = (hip[0] + dx, hip[1] + 1)
        cv.line(top, lp(top, bot, 0.5 + (i % 2) * 0.1), "bark", tone=3, detail=True)
        cv.line(lp(top, bot, 0.62), bot, "bark", tone=3, detail=True)
    # moss on the shoulders and a few mushrooms
    for dx, dy in ((-10, 1), (-7, 0), (8, 0), (11, 2), (-12, 4)):
        cv.px(sh[0] + dx, sh[1] + dy, "moss", detail=True)
    cv.part()
    cv.ell(hip[0] - 9, hip[1] - 5, 2.2, 1.2, "cap")
    cv.px(hip[0] - 9, hip[1] - 4, "fx0", detail=True)
    cv.ell(hip[0] - 7, hip[1] - 1, 1.6, 1, "cap")

    # the hollow face: two amber eyes and a crooked mouth
    fc = (sh[0] + 3, sh[1] + 9)
    cv.part()
    cv.ell(fc[0], fc[1], 7, 5, "hollow", noout=True, inside=True)
    blink = 1 if f == 2 else 0
    for ex in (-3, 3):
        cv.px(fc[0] + ex, fc[1] - 1 + blink, "eye", detail=True)
        cv.px(fc[0] + ex + 1, fc[1] - 1 + blink, "eye2", detail=True)
    for mx in range(-2, 3):
        cv.px(fc[0] + mx, fc[1] + 3 - (1 if mx in (-1, 2) else 0), "eye2" if f in (4, 5, 6, 7) else "hollow", detail=True)
    # a brow ridge of bark over the face
    cv.part()
    cv.seg((fc[0] - 7, fc[1] - 4), (fc[0] + 7, fc[1] - 5), 1.2, "bark")

    # near leg
    cv.part()
    k = ik((hip[0] + 4, hip[1]), nf, 15, 15, 1)
    cv.seg((hip[0] + 4, hip[1]), k, 5.8, "bark", 4.6)
    cv.seg(k, (nf[0], nf[1] - 2), 4.6, "bark", 4.0)
    root_foot(cv, nf, "bark")
    cv.px(k[0], k[1], "moss", detail=True)

    # crown in front
    for i, (dx, dy, r) in enumerate(((-12, -12, 9), (8, -18, 10), (16, -4, 8), (-2, -24, 8))):
        leaf_cluster(cv, (sh[0] + dx + sway, sh[1] + dy), r, "leaf", 11 + i)
    for dx, dy in ((-6, -20), (10, -22), (14, -10), (-14, -8)):
        cv.px(sh[0] + dx + sway, sh[1] + dy, "moss", detail=True)

    # near arm
    cv.part()
    (nh, na) = hands[1]
    el = ik(near_s, nh, 15, 14, 1 if f < 4 else -1)
    cv.seg(near_s, el, 4.6, "bark", 3.4)
    cv.seg(el, nh, 3.4, "bark", 2.2)
    twig_hand(cv, nh, na, "bark")
    cv.px(el[0], el[1] - 1, "moss", detail=True)

    # effects: leaves shaken loose in the wind-up, earth and roots bursting on the slam
    if f in (4, 5):
        sparks(cv, [(sh[0] - 18, sh[1] - 30 - f), (sh[0] + 22, sh[1] - 26 + f), (sh[0] + 4, sh[1] - 36)], "leaf")
    if f == 7:
        c = (min(sh[0] + 30, 84), 88)
        burst(cv, c, 9, "fx0", "fx1", "fx2", rays=10, ry=5)
        for dx, h in ((-10, 9), (-3, 13), (6, 11), (12, 7)):
            cv.part()
            cv.seg((c[0] + dx, G), (c[0] + dx + 2, G - h), 1.6, "bark", 0.5)
    if f == 8:
        c = (min(sh[0] + 34, 84), 88)
        sparks(cv, [(c[0] - 12, 84), (c[0] + 10, 82), (c[0] - 4, 80), (c[0] + 4, 78)], "fx2")
        for dx, h in ((-6, 6), (4, 8)):
            cv.part()
            cv.seg((c[0] + dx, G), (c[0] + dx + 1, G - h), 1.4, "bark", 0.5)
    return cv


# ================================================================ the Kraken
# A sea monster risen from the deep: a huge crimson mantle with fins, one great golden eye, a crown of
# curling tentacles with pale suckers, and churning water round its base. Attack: tentacles raised high,
# then slammed forward in a burst of spray.
KRAKEN_P = {
    "skin": R("d0607e", "963a5c", "642444", "36122a"),
    "skind": R("a84a66", "742c4a", "4a1a34", "260c1c"),
    "suck": R("f6d0d6", "d098a6", "946874"),
    "eye": [hx("ffe36a")],
    "eye2": [hx("e0a030")],
    "pupil": [hx("1a0a10")],
    "water": R("5a9ad6", "3270b0", "214e86", "12305a"),
    "foam": [hx("eaf6ff")],
    "fx0": [hx("f4fbff")],
    "fx1": [hx("a8dcff")],
    "fx2": [hx("5aa8e8")],
    "fx3": [hx("2a6ab0")],
}


def tentacle(cv, base, pts, r0, mat, far=False, suckers=True):
    path = [base] + pts
    cv.part()
    cv.chain(path, r0, mat, 0.7, far=far)
    if suckers:
        for i in range(1, len(path) - 1):
            a, b = path[i - 1], path[i + 1]
            dx, dy = b[0] - a[0], b[1] - a[1]
            n = math.hypot(dx, dy) or 1
            side = (dy / n, -dx / n)
            r = r0 * (1 - i / len(path)) * 0.8
            cv.px(path[i][0] + side[0] * r, path[i][1] + side[1] * r, "suck", detail=True, far=far)


def curl(base, ang, length, bend, n=7, ph=0.0):
    """Points along a tentacle that curls as it goes (bend: degrees added per step)."""
    pts, p, a = [], base, ang
    step = length / n
    for i in range(n):
        a += bend * (0.6 + i * 0.15) + math.sin(ph + i) * 6
        p = polar(p, a, step)
        pts.append(p)
    return pts


def kraken(f):
    cv = Cv(KRAKEN_P)
    ph = f * math.pi / 2
    rise = {0: 0, 1: -1, 2: 0, 3: 1, 4: -3, 5: -4, 6: -1, 7: 2, 8: 1}[f]
    wl = 78   # waterline
    M = (46, 44 + rise)

    # far tentacles (behind the mantle)
    if f < 4:
        far = [((34, wl), -120, 30, -12), ((54, wl), -60, 28, 12), ((44, wl), -95, 32, -6)]
    elif f in (4, 5):
        far = [((36, wl), -105, 46, -9), ((56, wl), -75, 44, 9), ((44, wl), -92, 30, -6)]
    else:
        far = [((36, wl), -40, 40, 8), ((54, wl), -10, 36, 10), ((44, wl), -70, 30, 6)]
    for i, (b, a, l, bd) in enumerate(far):
        tentacle(cv, b, curl(b, a, l, bd, ph=ph + i), 3.2, "skind", far=True)

    # mantle
    cv.part()
    cv.ell(M[0], M[1], 17, 22, "skin")
    cv.poly([(M[0] - 8, M[1] - 18), (M[0] - 2, M[1] - 30), (M[0] + 6, M[1] - 18)], "skin")
    # fins
    cv.part()
    cv.poly([(M[0] - 14, M[1] - 10), (M[0] - 24, M[1] - 18 - (f % 2)), (M[0] - 16, M[1] - 2)], "skind")
    cv.poly([(M[0] + 14, M[1] - 10), (M[0] + 24, M[1] - 18 + (f % 2)), (M[0] + 16, M[1] - 2)], "skin")
    # mottled spots
    for dx, dy in ((-6, -10), (4, -14), (-9, 2), (7, -4), (-2, -20), (10, 6)):
        cv.px(M[0] + dx, M[1] + dy, "skin", tone=3, detail=True)
    # the great eye (near) and a small far eye
    ey = (M[0] + 7, M[1] + 8)
    cv.part()
    cv.ell(ey[0], ey[1], 5, 4, "eye", noout=True, inside=True)
    cv.ell(ey[0] - 1, ey[1] + 1, 3, 2.5, "eye2", noout=True, inside=True)
    narrow = f in (4, 5, 6)
    cv.line((ey[0], ey[1] - (2 if narrow else 3)), (ey[0], ey[1] + (2 if narrow else 3)), "pupil", detail=True)
    cv.px(ey[0] - 2, ey[1] - 2, "fx0", detail=True)
    cv.part()
    cv.seg((ey[0] - 6, ey[1] - 5), (ey[0] + 5, ey[1] - 6), 1.0, "skin", tone=2)
    cv.px(M[0] - 8, M[1] + 9, "eye2", detail=True)

    # water churning at the base
    cv.part()
    cv.ell(46, 87, 41, 5.5, "water", noout=True)
    for i in range(-40, 41, 2):
        y = wl + 1 + round(math.sin(i * 0.35 + ph) * 1.2)
        cv.px(46 + i, y, "foam" if (i // 2 + f) % 3 else "water", noout=True)
    for dx in (-18, -6, 8, 20):
        cv.px(46 + dx + (f % 2), wl + 4, "foam", noout=True)
        cv.px(46 + dx + 1 + (f % 2), wl + 4, "foam", noout=True)

    # near tentacles (in front of the mantle, rising from the water)
    if f < 4:
        near = [((26, wl + 2), -150, 30, 14), ((64, wl + 2), -30, 30, -14), ((40, wl + 3), -110, 22, 18), ((54, wl + 3), -70, 22, -18)]
    elif f in (4, 5):
        t = f - 4
        near = [((28, wl + 2), -112, 52 + t * 2, 7), ((62, wl + 2), -68, 54 + t * 2, -7), ((40, wl + 3), -130, 20, 14), ((54, wl + 3), -50, 20, -14)]
    elif f == 6:
        near = [((28, wl + 2), -60, 46, 6), ((62, wl + 2), -40, 44, 5), ((40, wl + 3), -120, 20, 14), ((54, wl + 3), -50, 20, -14)]
    else:
        near = [((30, wl + 2), -14, 50, 3), ((62, wl + 2), 4, 34, 3), ((40, wl + 3), -120, 18, 14), ((54, wl + 3), -40, 22, -10)]
    for i, (b, a, l, bd) in enumerate(near):
        tentacle(cv, b, curl(b, a, l, bd, ph=ph * (1 if f < 4 else 0) + i * 1.7), 4.0, "skin")

    # spray
    if f in (4, 5):
        sparks(cv, [(20, wl - 3), (72, wl - 4), (30, wl - 6 - f), (64, wl - 5)], "fx1")
    if f == 7:
        c = (82, 84)
        burst(cv, c, 9, "fx0", "fx1", "fx2", rays=10, ry=6)
        sparks(cv, [(70, 74), (88, 72), (76, 70), (90, 80)], "fx1")
    if f == 8:
        sparks(cv, [(74, 80), (86, 78), (80, 74), (90, 84)], "fx2")
        cv.ell(82, 88, 7, 3, "fx3", noout=True)
    return cv


BOSSES = [(dragon, DRAGON_P, "bone_dragon.png"), (treant, TREANT_P, "treant.png"), (kraken, KRAKEN_P, "kraken.png")]

if __name__ == "__main__":
    want = sys.argv[1:]
    for fn, pal, name in BOSSES:
        if want and name[:-4] not in want:
            continue
        save_boss(fn, pal, name, verbose=True)
        print("wrote", name)
