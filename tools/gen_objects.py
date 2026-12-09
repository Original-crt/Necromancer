#!/usr/bin/env python3
"""World objects atlas (trees, houses, props), shadows and candles.

Palette philosophy (see DESIGN.md "Art direction"):
  * The wilds are cool and desaturated: teal-greens, slate blues, violet greys.
  * Warm colours (lit windows, lanterns, gold) are reserved for safety and reward.
  * Necromancy owns the accent pair: spectral green vs. the player's violet.

Rendering: every material uses a 5-6 tone hue-shifted ramp: shadows lean cool violet-blue, highlights
lean warm (yellow-green on leaves). Light comes from the top-left. Leaves are built from overlapping clusters,
each lit on its top-left rim and dark underneath; outlines are tinted from the colour they wrap instead of flat
black. Objects carry a soft contact shadow so they sit on the ground. No per-pixel noise: shading comes in
clustered tone regions and a cleanup step removes lone pixels.

Object atlas layout must match src/Objects.cs (20x11 cells of 16px):
  row 0-1: oak (0), oak2 (2), pine (4), dead tree (6) [2x2 each], well (8), shrine (9), lamp (10) [1x2],
           crypt gate (11) [2x2], pillar (13) [1x2]
  row 2:   grave, fence, bones, bush, boulder, mushrooms, flowers, barrel, crate, hay, stump [1x1]
  row 3-6: 5-wide houses rust/slate/moss at x 0/5/10; row 7-10: 6-wide houses at x 0/6/12.
The leafy trees (oak, oak2, pine) keep their trunk in objects.png and their leaves in canopy.png (same layout).
"""
import math
import os
import random
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sprites")
T = 16
COLS, ROWS = 20, 11


def hexc(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def ramp(*hs):
    return [hexc(h) for h in hs]


def mix(a, b, t):
    return tuple(int(round(a[i] * (1 - t) + b[i] * t)) for i in range(3)) + (255,)


INK = hexc("#120c1c")       # deepest violet-black, the base of every outline
OUTLINE = INK
SHADOW_RGB = (12, 8, 26)    # contact shadows: cool violet, translucent

# ------------------------------------------------------------------ palettes (dark -> light, hue shifted)
OAK = ramp("#16243a", "#1d3a3e", "#26553f", "#3a7046", "#5a8c4c", "#8aab5c", "#b4c56f")
OAK2 = ramp("#1a2240", "#22374a", "#2b4f52", "#3c6a5c", "#578666", "#7fa274", "#a8bf84")
PINE = ramp("#111a30", "#162b38", "#1c3e3e", "#265446", "#356a4f", "#4f845a", "#7aa267")
BUSHR = ramp("#18233a", "#20383f", "#2a5244", "#3d6c4a", "#5b8a52", "#88a862")
BARK = ramp("#1c1424", "#2e2030", "#46302f", "#634337", "#7f5b43", "#9a7656")
DEADB = ramp("#17121f", "#272030", "#3b3245", "#544a5e", "#706679", "#8e869a")
STONE = ramp("#1a1626", "#2b2639", "#3f394f", "#575167", "#736d84", "#958fa5", "#b8b3c4")
MOSS = ramp("#1f3134", "#2d4a3c", "#41653f", "#5f824a")
WOOD = ramp("#1d1320", "#352230", "#4f3330", "#6e4a3a", "#8d6649", "#ab865e")
IRON = ramp("#110d1a", "#211b2c", "#332b40", "#4a4058", "#655a74")
BONE = ramp("#3b3442", "#6f6670", "#a59c94", "#d3cbb8", "#efe8d4")
GLOW = ramp("#7a3a1e", "#c4692c", "#eda04a", "#ffd47a", "#fff2c4")  # warm light: windows, lamps, candles
SPECTRAL = ramp("#1e5a4a", "#3fae5a", "#7cff6b", "#d4ffc8")
CYAN = ramp("#1d3f5c", "#2f6f8f", "#4fb0c6", "#9be3ef", "#e2fbff")
VIOLET = ramp("#3b2a5c", "#5e4688", "#8f6fb3", "#c7a6e6")
HAYR = ramp("#3a2a26", "#6a4a32", "#977046", "#c2a25a", "#e0c47a", "#f2dc9c")
WATER = ramp("#16233e", "#203f63", "#2f6f8f", "#4fb0c6", "#9be3ef")


# ------------------------------------------------------------------ helpers
def new(w, h):
    return Image.new("RGBA", (w, h), (0, 0, 0, 0))


def outline(img, base=INK, k=0.78, solid=None):
    """1px outline around opaque pixels, tinted by the colour it wraps (a dark version of the neighbour)."""
    w, h = img.size
    src = img.load()
    out = img.copy()
    o = out.load()
    for y in range(h):
        for x in range(w):
            if src[x, y][3] > 0:
                continue
            best = None
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny][3] > 200:
                    c = src[nx, ny]
                    if best is None or sum(c[:3]) < sum(best[:3]):
                        best = c
            if best is not None:
                o[x, y] = solid if solid else mix(best, base, k)
    return out


def despeckle(img, passes=1):
    """A pixel whose four neighbours all share one other colour takes that colour (no lone pixels)."""
    for _ in range(passes):
        w, h = img.size
        src = img.load()
        out = img.copy()
        o = out.load()
        for y in range(1, h - 1):
            for x in range(1, w - 1):
                n = [src[x + 1, y], src[x - 1, y], src[x, y + 1], src[x, y - 1]]
                if src[x, y][3] and n[0][3] and all(c == n[0] for c in n) and n[0] != src[x, y]:
                    o[x, y] = n[0]
        img = out
    return img


def vnoise(rng, w, h, cell):
    grid = [[rng.random() for _ in range(w // cell + 3)] for _ in range(h // cell + 3)]

    def f(x, y):
        x = min(max(x, 0), w + cell - 1)
        y = min(max(y, 0), h + cell - 1)
        gx, gy = x / cell, y / cell
        x0, y0 = int(gx), int(gy)
        tx, ty = gx - x0, gy - y0
        tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
        a = grid[y0][x0] * (1 - tx) + grid[y0][x0 + 1] * tx
        b = grid[y0 + 1][x0] * (1 - tx) + grid[y0 + 1][x0 + 1] * tx
        return a * (1 - ty) + b * ty
    return f


BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]


def pick(r, v, x=0, y=0, dither=0.0):
    """Ramp colour for v in [0,1]; optional ordered dither on band edges (kept small to stay clustered)."""
    n = len(r)
    v = v + (BAYER[y % 4][x % 4] / 16 - 0.5) * dither
    i = int(max(0, min(n - 1, math.floor(v * n))))
    return r[i]


def contact_shadow(img, cx, cy, rx, ry, alpha=90):
    """Soft translucent ellipse under an object (drawn first, the object goes on top)."""
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            d = ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2
            if d < 1 and px[x, y][3] == 0:
                a = alpha if d < 0.5 else int(alpha * 0.55)
                px[x, y] = SHADOW_RGB + (a,)


def over(dst, src, at=(0, 0)):
    dst.alpha_composite(src, at)
    return dst


# ------------------------------------------------------------------ leafy canopies
def leaf_canopy(seed, r, w=32, h=32, cx=16, cy=12, rx=12.5, ry=10.5, n_clusters=11, cluster_r=(4.2, 6.2)):
    """Canopy built from overlapping leaf clusters, each lit on the top-left and shaded underneath."""
    rng = random.Random(seed)
    nz = vnoise(rng, w, h, 3)
    # cluster centres inside the canopy ellipse; sorted top to bottom so lower (nearer) clusters overlap
    cl = []
    # a central mass first so the canopy has no holes
    cl.append((cx, cy, min(rx, ry) * 0.85))
    tries = 0
    while len(cl) < n_clusters and tries < 500:
        tries += 1
        a = rng.random() * math.tau
        d = math.sqrt(rng.random()) * 0.78
        x = cx + math.cos(a) * rx * d
        y = cy + math.sin(a) * ry * d
        rad = rng.uniform(*cluster_r)
        # stay inside the cell
        if x - rad < 1 or x + rad > w - 1 or y - rad < 1 or y + rad * 0.9 > h - 6:
            continue
        cl.append((x, y, rad))
    cl.sort(key=lambda c: (c[1] + c[2] * 0.3))
    phases = [(rng.random() * math.tau, rng.choice((5, 6, 7))) for _ in cl]

    owner = {}
    for i, (x0, y0, rad) in enumerate(cl):
        ph, k = phases[i]
        for y in range(h):
            for x in range(w):
                dx, dy = x + 0.5 - x0, (y + 0.5 - y0) * 1.08
                ang = math.atan2(dy, dx)
                re = rad * (1 + 0.13 * math.sin(ang * k + ph))
                if dx * dx + dy * dy < re * re:
                    owner[(x, y)] = i
    img = new(w, h)
    px = img.load()
    for (x, y), i in owner.items():
        x0, y0, rad = cl[i]
        dx, dy = (x + 0.5 - x0) / rad, (y + 0.5 - y0) / rad
        dd = min(1, math.sqrt(dx * dx + dy * dy))
        # local sphere lighting from the top-left
        nzz = math.sqrt(max(0, 1 - dd * dd))
        lam = max(0, -dx * 0.55 - dy * 0.7 + nzz * 0.45)
        # global: the canopy as a whole is lit from the top-left, its underside sits in shadow
        gx, gy = (x + 0.5 - cx) / rx, (y + 0.5 - cy) / ry
        glob = -gx * 0.18 - gy * 0.32
        v = 0.2 + lam * 0.74 + glob + (nz(x, y) - 0.5) * 0.16
        # inner core of clusters at the canopy bottom stays deep
        if gy > 0.6:
            v -= (gy - 0.6) * 0.35
        px[x, y] = pick(r, v, x, y, dither=0.03)
    # occlusion: a back cluster's pixels just above/left of a front cluster's rim get darker (depth between clumps)
    base = img.copy()
    b = base.load()
    for (x, y), i in owner.items():
        for (ox, oy, k) in ((0, 1, 3), (1, 1, 3), (0, 2, 2), (1, 2, 1)):
            j = owner.get((x + ox, y + oy))
            if j is not None and j > i:
                c = b[x, y]
                idx = r.index(c) if c in r else 2
                px[x, y] = r[max(0, min(idx - k, 2))]
                break
    # leaf tufts: little 3-pixel "leaf" marks of highlight in the lit areas, dark marks in the shade
    for _ in range(int(w * h / 34)):
        x, y = rng.randrange(1, w - 2), rng.randrange(1, h - 2)
        c = px[x, y]
        if c[3] == 0 or c not in r:
            continue
        idx = r.index(c)
        if idx >= 3:
            col = r[min(len(r) - 1, idx + 1)]
            pts = [(x, y), (x + 1, y), (x, y + 1)] if rng.random() < 0.5 else [(x, y), (x + 1, y), (x + 1, y + 1)]
        elif idx >= 1:
            col = r[idx - 1]
            pts = [(x, y), (x + 1, y)] if rng.random() < 0.5 else [(x, y), (x, y + 1)]
        else:
            continue
        if all(px[a, bb][3] and px[a, bb] in r and abs(r.index(px[a, bb]) - idx) <= 1 for a, bb in pts):
            for a, bb in pts:
                px[a, bb] = col
    img = despeckle(img, 2)
    # rim light: top-left silhouette edge gets the brightest tone where it is already lit
    px = img.load()
    rim = img.copy()
    rp = rim.load()
    for y in range(h):
        for x in range(w):
            c = px[x, y]
            if c[3] == 0 or c not in r:
                continue
            up = px[x, y - 1][3] if y > 0 else 0
            lf = px[x - 1, y][3] if x > 0 else 0
            if (not up or not lf) and r.index(c) >= 3 and x < cx + 4:
                rp[x, y] = r[min(len(r) - 1, r.index(c) + 1)]
    return outline(rim, base=hexc("#0d1222"), k=0.72)


def leafy_trunk(w=32, h=32, tx=16, top=14, bark=BARK, flare=True):
    """Trunk with root flare, lit left edge, bark striations; the upper part sits in the canopy's shade."""
    img = new(w, h)
    contact_shadow(img, tx, h - 2.5, 11, 3.2, alpha=80)
    px = img.load()
    base = h - 2
    for y in range(top, base + 1):
        t = (y - top) / max(1, base - top)
        half = 2.0 + (t ** 3) * 2.2 if flare else 2.0
        l, rr = int(round(tx - half)), int(round(tx + half))
        for x in range(l, rr):
            u = (x - l) / max(1, rr - l - 1)  # 0 left .. 1 right
            v = 0.78 - u * 0.62
            # bark striations: vertical dark grooves
            if (x * 7 + (y // 3) * 3) % 5 == 0 and 0 < u < 1:
                v -= 0.22
            # canopy shade on the upper trunk
            if y < top + 5:
                v -= 0.25
            c = pick(bark[1:], v)
            px[x, y] = c
    # roots: small lit knuckles at the base
    for (x, y, i) in ((tx - 5, base, 2), (tx - 4, base, 3), (tx + 3, base, 1), (tx + 4, base, 1), (tx - 4, base - 1, 2)):
        if px[x, y][3] < 200:
            px[x, y] = bark[i]
    return img


def pine_canopy(seed, r, w=32, h=32, cx=16, top=1, bottom=25, tiers=5):
    """Tiered pine: drooping boughs, each tier lit top-left with needle tips along its jagged lower edge."""
    rng = random.Random(seed)
    img = new(w, h)
    px = img.load()
    owner = {}
    tier_info = []
    span = bottom - top
    for k in range(tiers):
        # tier k from the top; each is a triangle-ish skirt
        t0 = top + span * (k / tiers) * 0.92
        t1 = top + span * ((k + 1) / tiers) + 2.5
        hw = 4 + (k + 1) / tiers * 10.5
        tier_info.append((t0, t1, hw))
    # draw bottom tier first; upper tiers overlap the lower ones
    for k in reversed(range(tiers)):
        t0, t1, hw = tier_info[k]
        ph = rng.random() * 3
        for y in range(h):
            for x in range(w):
                yy = y + 0.5
                if yy < t0 - 1:
                    continue
                dx = x + 0.5 - cx
                # skirt edge: widens towards the bottom, bottom edge zig-zags (needle tips droop at the sides)
                f = (yy - (t0 - 1)) / (t1 - t0 + 1)
                if f > 1.15:
                    continue
                half = hw * min(1, f ** 0.8 * 1.05)
                if abs(dx) > half:
                    continue
                droop = (abs(dx) / hw) ** 2 * 2.2
                tooth = 1.3 * abs(math.sin((dx + ph) * 1.25))
                if yy > t1 + droop - tooth:
                    continue
                owner[(x, y)] = k
    for (x, y), k in owner.items():
        t0, t1, hw = tier_info[k]
        dx = (x + 0.5 - cx) / hw
        f = (y + 0.5 - t0) / (t1 - t0)
        v = 0.55 - dx * 0.38 + f * 0.12 - k * 0.025
        # just under the tier above: its cast shadow
        if k > 0:
            pt0, pt1, phw = tier_info[k - 1]
            if y + 0.5 < pt1 + 3 and abs(x + 0.5 - cx) < phw + 2:
                v -= 0.4
        # central trunk shading line: boughs darken towards the centre-right
        if 0 < dx < 0.25:
            v -= 0.1
        px[x, y] = pick(r, v, x, y, dither=0.04)
    # needle tips: lighter pixels along each tier's lower-left edge
    base = img.copy()
    b = base.load()
    for (x, y), k in owner.items():
        below = owner.get((x, y + 1))
        if below != k and x + 0.5 < cx + 3:
            c = b[x, y]
            if c in r:
                px[x, y] = r[min(len(r) - 1, r.index(c) + 2)]
    # needle strokes inside the lit side
    for _ in range(40):
        x, y = rng.randrange(2, w - 3), rng.randrange(2, h - 3)
        c = px[x, y]
        if c[3] and c in r and r.index(c) >= 3 and x < cx:
            col = r[min(len(r) - 1, r.index(c) + 1)]
            for (a, bb) in ((x, y), (x - 1, y + 1)):
                if px[a, bb] in r and abs(r.index(px[a, bb]) - r.index(c)) <= 1:
                    px[a, bb] = col
    img = despeckle(img, 2)
    return outline(img, base=hexc("#0b1020"), k=0.7)


def dead_tree(seed):
    rng = random.Random(seed)
    img = new(32, 32)
    contact_shadow(img, 16, 29.5, 8, 2.6, alpha=80)
    mask = new(32, 32)
    d = ImageDraw.Draw(mask)
    W = (255, 255, 255, 255)
    # trunk: slight lean, tapering
    pts = [(16, 30), (16, 24), (15, 18), (16, 12), (15, 7)]
    widths = [5, 4, 3, 2]
    for i in range(len(pts) - 1):
        d.line([pts[i], pts[i + 1]], fill=W, width=widths[i])
    d.polygon([(12, 31), (20, 31), (18, 28), (14, 28)], fill=W)  # root flare

    def branch(x, y, ang, L, wid, depth):
        if depth == 0 or L < 2:
            return
        x2 = x + math.cos(ang) * L
        y2 = y + math.sin(ang) * L
        d.line([(x, y), (x2, y2)], fill=W, width=wid)
        branch(x2, y2, ang + rng.uniform(-0.6, -0.15), L * 0.62, max(1, wid - 1), depth - 1)
        if rng.random() < 0.8:
            branch(x2, y2, ang + rng.uniform(0.15, 0.6), L * 0.55, max(1, wid - 1), depth - 1)
    branch(15.5, 18, -2.5, 7, 2, 3)
    branch(16, 15, -0.65, 7, 2, 3)
    branch(15.5, 9, -1.95, 5, 1, 2)
    branch(15, 7, -1.2, 5, 1, 2)
    branch(16, 22, -0.3, 5, 1, 2)
    m = mask.load()
    px = img.load()
    for y in range(32):
        for x in range(32):
            if m[x, y][3] == 0:
                continue
            left = x == 0 or m[x - 1, y][3] == 0
            right = x == 31 or m[x + 1, y][3] == 0
            up = y == 0 or m[x, y - 1][3] == 0
            v = 0.5
            if left or up:
                v = 0.8
            if right and not left:
                v = 0.22
            if not left and not right and (x * 3 + y // 2) % 4 == 0 and y > 12:
                v = 0.3  # bark groove
            px[x, y] = pick(DEADB[1:], v)
    # a knot hole
    px[15, 21] = DEADB[0]
    px[16, 21] = DEADB[1]
    return outline(img, base=INK, k=0.7)


# ------------------------------------------------------------------ props (procedural)
def bush(seed):
    img = new(16, 16)
    contact_shadow(img, 8, 13.5, 7, 2.2, alpha=85)
    c = leaf_canopy(seed, BUSHR, w=16, h=16, cx=8, cy=10, rx=6.2, ry=4.6, n_clusters=6, cluster_r=(2.6, 3.8))
    over(img, c)
    px = img.load()
    # a few pale violet berries on the lit side
    for (x, y) in ((5, 8), (9, 7), (11, 10)):
        if px[x, y][3] == 255 and px[x, y] in BUSHR:
            px[x, y] = VIOLET[3]
            if px[x, y + 1] in BUSHR:
                px[x, y + 1] = VIOLET[1]
    return img


def boulder(seed):
    rng = random.Random(seed)
    img = new(16, 16)
    contact_shadow(img, 8, 13.6, 7.5, 2.3, alpha=95)
    px = img.load()
    nz = vnoise(rng, 16, 16, 3)
    # faceted rock: three planes (top, front-left, front-right)
    for y in range(16):
        for x in range(16):
            dx, dy = (x + 0.5 - 8) / 6.4, (y + 0.5 - 10.4) / 4.2
            if dx * dx + dy * dy + (nz(x, y) - 0.5) * 0.35 > 1 or y > 13:
                continue
            top = dy < -0.15 + dx * 0.15
            if top:
                v = 0.72 - dx * 0.18
            elif dx < 0.15:
                v = 0.5 - dy * 0.1
            else:
                v = 0.3 - dy * 0.08
            px[x, y] = pick(STONE[1:], v)
    # crack
    for (x, y) in ((9, 9), (10, 10), (10, 11), (11, 12)):
        if px[x, y][3] == 255:
            px[x, y] = STONE[1]
    if px[8, 9][3] == 255:
        px[8, 9] = STONE[5]
    # moss on the top surface
    for y in range(16):
        for x in range(16):
            c = px[x, y]
            if c[3] == 255 and c in STONE[4:] and nz(x + 7, y + 3) > 0.55:
                px[x, y] = MOSS[3] if x < 8 else MOSS[2]
    img = despeckle(img)
    return outline(img, base=INK, k=0.7)


def grave(seed):
    img = new(16, 16)
    contact_shadow(img, 8, 13.5, 6.5, 2.0, alpha=90)
    px = img.load()
    # dirt mound with a grass fringe in front of the stone
    for y in range(11, 15):
        for x in range(3, 13):
            dx, dy = (x + 0.5 - 8) / 5, (y + 0.5 - 12.6) / 2.1
            if dx * dx + dy * dy < 1:
                px[x, y] = WOOD[2] if dy < -0.2 else WOOD[1]
    # headstone: rounded top, lit left face, dark right side face (3/4 view: a 1px side band)
    for y in range(2, 13):
        for x in range(4, 12):
            if y < 5:
                dx, dy = (x + 0.5 - 8) / 4, (y + 0.5 - 5) / 3
                if dx * dx + dy * dy > 1:
                    continue
            if x == 11:
                v = 0.15
            elif x == 4:
                v = 0.8
            else:
                v = 0.62 - (x - 4) * 0.035 - (y / 13) * 0.18
            if y == 12:
                v = 0.25
            px[x, y] = pick(STONE[1:], v)
    # carved cross: dark inset with a lit lower-right lip
    cross = [(7, 4), (7, 5), (5, 6), (6, 6), (7, 6), (8, 6), (9, 6), (7, 7), (7, 8), (7, 9)]
    for (x, y) in cross:
        px[x, y] = STONE[0]
    for (x, y) in cross:
        for (ox, oy) in ((1, 0), (0, 1)):
            q = (x + ox, y + oy)
            if q not in cross and px[q[0], q[1]][3] == 255:
                px[q[0], q[1]] = STONE[5]
    # crack from the top right
    for (x, y) in ((10, 3), (10, 4), (9, 5)):
        px[x, y] = STONE[2]
    # moss creeping up the base and the top-left shoulder
    for (x, y) in ((4, 10), (5, 11), (4, 11), (6, 11), (5, 10), (10, 11), (9, 11), (5, 3), (6, 2)):
        if px[x, y][3] == 255:
            px[x, y] = MOSS[2] if (x + y) % 2 else MOSS[3]
    # grass blades at the mound
    for (x, y) in ((3, 13), (12, 12), (11, 13), (5, 14)):
        px[x, y] = MOSS[2]
    return outline(img, base=INK, k=0.72)


def fence():
    """Rails run across the whole cell so neighbouring fence tiles join; posts sit at x 1-4 and 10-13."""
    img = new(16, 16)
    px = img.load()
    for x in range(16):
        for y in (13, 14):
            px[x, y] = SHADOW_RGB + (60,)
    # rails
    for ry in (6, 9):
        for x in range(16):
            px[x, ry] = WOOD[4] if (x + ry) % 7 else WOOD[3]
            px[x, ry + 1] = WOOD[3] if x % 5 else WOOD[2]
            px[x, ry + 2] = WOOD[1]
    # posts with pointed lit caps
    for p in (1, 10):
        for y in range(3, 15):
            for x in range(p, p + 4):
                if y == 3 and x in (p, p + 3):
                    continue
                u = x - p
                v = (0.85, 0.62, 0.42, 0.18)[u]
                if y >= 13:
                    v -= 0.2
                c = pick(WOOD[1:], v)
                if y == 3:
                    c = WOOD[5]
                px[x, y] = c
        px[p + 1, 8] = IRON[3]  # nail heads
        px[p + 1, 11] = IRON[3]
        px[p, 12] = MOSS[2]
        px[p + 1, 13] = MOSS[3]
    return outline(img, base=INK, k=0.75)


def bones():
    img = new(16, 16)
    contact_shadow(img, 8, 13, 7, 2, alpha=70)
    rows = [
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "......abba......",
        ".ab..abccba.....",
        "acda.bdbbdb..ab.",
        ".bccccbbbbccccda",
        "..aa.abbbba..aa.",
        "......aabaa.....",
        "................",
    ]
    pal = {"a": BONE[1], "b": BONE[3], "c": BONE[4], "d": BONE[2]}
    px = img.load()
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch in pal:
                px[x, y] = pal[ch]
    px[7, 11] = INK
    px[9, 11] = INK  # eye sockets
    return outline(img, base=INK, k=0.7)


def mushrooms():
    img = new(16, 16)
    contact_shadow(img, 8, 13.8, 6, 1.8, alpha=70)
    px = img.load()

    def shroom(cx, top, rad, stem):
        for y in range(top, top + rad + 1):
            for x in range(cx - rad, cx + rad + 1):
                dx, dy = (x + 0.5 - cx - 0.5) / (rad + 0.5), (y + 0.5 - top - rad) / (rad + 0.5)
                if dx * dx + dy * dy < 1 and y < top + rad:
                    v = 0.7 - dx * 0.35 - dy * 0.1
                    if y == top + rad - 1:
                        v = 0.2
                    px[x, y] = pick(CYAN, v)
        for y in range(top + rad, top + rad + stem):
            px[cx, y] = BONE[3]
            px[cx + 1, y] = BONE[2]
        # glow spots
        px[cx - 1, top + 1] = CYAN[4]
    shroom(5, 7, 3, 4)
    shroom(11, 9, 2, 3)
    shroom(9, 11, 1, 2)
    img = outline(img, base=hexc("#0a1830"), k=0.7)
    return img


def flowers(seed):
    img = new(16, 16)
    px = img.load()
    # grass tufts
    for (x0, y0) in ((3, 14), (8, 14), (12, 13)):
        for (dx, h) in ((-1, 2), (0, 3), (1, 2), (2, 1)):
            for y in range(y0 - h, y0 + 1):
                px[x0 + dx, y] = MOSS[3] if y < y0 - 1 else MOSS[2]
    # flower heads (violet and pale, centre warm-white)
    for (x, y, col) in ((3, 9, VIOLET), (8, 8, BONE), (12, 10, VIOLET), (6, 11, VIOLET)):
        for (a, b) in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            px[x + a, y + b] = col[2] if b >= 0 and a >= 0 else col[3]
        px[x, y] = GLOW[3]
        for yy in range(y + 2, 15):
            if px[x, yy][3] == 0:
                px[x, yy] = MOSS[2]
    return outline(img, base=INK, k=0.75)


def barrel():
    img = new(16, 16)
    contact_shadow(img, 8, 14.2, 6.5, 1.8, alpha=90)
    px = img.load()
    for y in range(3, 15):
        bulge = 0.6 * math.sin((y - 3) / 11 * math.pi)
        l, r = int(round(3.5 - bulge)), int(round(11.5 + bulge))
        for x in range(l, r + 1):
            u = (x - l) / max(1, r - l)
            v = 0.82 - u * 0.68
            if (x - l) % 3 == 2:
                v -= 0.12  # stave seams
            c = pick(WOOD[1:], v)
            if y in (5, 6, 11, 12):  # iron hoops
                c = pick(IRON[1:], v + 0.1)
                if u < 0.25 and y in (5, 11):
                    c = IRON[4]
            px[x, y] = c
    # lid ellipse
    for x in range(4, 12):
        px[x, 3] = WOOD[5] if x < 8 else WOOD[4]
        px[x, 4] = WOOD[3]
    px[6, 4] = WOOD[2]
    return outline(img, base=INK, k=0.72)


def crate():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 7, 1.8, alpha=90)
    px = img.load()
    rows = [
        "eeeeeeeeeee",
        "ddddddddddd",
        "LLLLLLLLLLL",
        "LBbbbbbbbBl",
        "LbBbbbbbBbl",
        "LbbBbbbBbbl",
        "LbbbBbBbbbl",
        "LbbbbBbbbbl",
        "LbbbBbBbbbl",
        "LbbBbbbBbbl",
        "LBBbbbbbBBl",
        "lllllllllll",
    ]
    pal = {"e": WOOD[5], "d": WOOD[4], "L": WOOD[4], "l": WOOD[1], "b": WOOD[2], "B": WOOD[4]}
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            c = pal[ch]
            if ch == "b" and (y % 3 == 0):
                c = WOOD[1]  # plank seams behind the brace
            if ch == "B" and x >= 6:
                c = WOOD[3]
            if ch == "e" and x >= 6:
                c = WOOD[4]
            if ch == "d" and x >= 6:
                c = WOOD[3]
            px[x + 2, y + 2] = c
    for (x, y) in ((3, 5), (11, 5), (3, 12), (11, 12)):
        px[x, y] = IRON[4]
    return outline(img, base=INK, k=0.72)


def hay():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 7, 1.8, alpha=85)
    px = img.load()
    for y in range(5, 15):
        for x in range(1, 15):
            dx, dy = (x + 0.5 - 8) / 7, (y + 0.5 - 9.5) / 4.6
            if dx * dx + dy * dy > 1:
                continue
            v = 0.62 - dx * 0.35 - dy * 0.35
            if (x * 2 + y) % 5 == 0:
                v -= 0.2  # straw strands
            if y == 10:
                v = 0.05  # binding twine
            px[x, y] = pick(HAYR[:5], v)
    img = despeckle(img)
    px = img.load()
    for (x, y) in ((4, 5), (10, 4), (12, 6)):
        px[x, y] = HAYR[5]
    return outline(img, base=hexc("#1e1218"), k=0.72)


def stump():
    img = new(16, 16)
    contact_shadow(img, 8, 14, 7, 1.8, alpha=90)
    px = img.load()
    for y in range(8, 15):
        for x in range(3, 13):
            u = (x - 3) / 9
            v = 0.7 - u * 0.55
            if (x + y // 2) % 3 == 0:
                v -= 0.15
            px[x, y] = pick(BARK[1:], v)
    for (x, y) in ((2, 14), (13, 14), (2, 13)):
        px[x, y] = BARK[2]
    # top: tree rings
    for y in range(6, 11):
        for x in range(3, 13):
            dx, dy = (x + 0.5 - 8) / 5, (y + 0.5 - 8.5) / 2.4
            dd = dx * dx + dy * dy
            if dd < 1:
                ring = int(math.sqrt(dd) * 3.2)
                px[x, y] = [HAYR[3], HAYR[2], HAYR[3], WOOD[3]][min(3, ring)]
    px[8, 8] = HAYR[1]
    px[4, 10] = MOSS[3]
    px[5, 11] = MOSS[2]
    return outline(img, base=INK, k=0.72)


def well():
    img = new(16, 32)
    contact_shadow(img, 8, 28.5, 7.5, 2.4, alpha=90)
    px = img.load()
    # stone ring (rows 17-27): top rim ellipse with water inside, front wall of blocks
    for y in range(16, 28):
        for x in range(1, 15):
            if y < 21:
                dx, dy = (x + 0.5 - 8) / 7, (y + 0.5 - 18.5) / 2.6
                if dx * dx + dy * dy > 1:
                    continue
                ix, iy = (x + 0.5 - 8) / 5, (y + 0.5 - 18.7) / 1.5
                if ix * ix + iy * iy < 1:
                    px[x, y] = WATER[3] if (x == 5 and y == 18) or (x == 6 and y == 18) else WATER[1] if y < 19 else WATER[2]
                else:
                    px[x, y] = STONE[5] if x < 8 else STONE[4]
            else:
                row = (y - 21) // 3
                seam = (x + row * 2) % 5 == 0 or (y - 21) % 3 == 2
                u = (x - 1) / 13
                v = 0.7 - u * 0.45 - (y - 21) * 0.02
                if seam:
                    v -= 0.22
                px[x, y] = pick(STONE[1:], v)
    for (x, y) in ((2, 26), (3, 26), (2, 25), (12, 26)):
        px[x, y] = MOSS[2]
    # posts and roof
    for p in (2, 12):
        for y in range(5, 19):
            px[p, y] = WOOD[4] if p == 2 else WOOD[3]
            px[p + 1, y] = WOOD[2]
    for y in range(1, 6):
        inset = (5 - y) if y < 4 else 0
        for x in range(0 + inset // 2, 16 - inset // 2):
            v = 0.85 - (x / 16) * 0.5 - (0.3 if y == 5 else 0)
            if y == 4:
                v -= 0.15
            px[x, y] = pick(WOOD[1:], v)
    # crank beam, rope and bucket
    for x in range(3, 13):
        px[x, 9] = WOOD[3]
    for y in range(10, 15):
        px[8, y] = BONE[2]
    for (x, y, c) in ((7, 15, WOOD[4]), (8, 15, WOOD[3]), (9, 15, WOOD[2]), (7, 16, WOOD[3]), (8, 16, WOOD[2]), (9, 16, WOOD[2])):
        px[x, y] = c
    px[14, 9] = IRON[3]
    return outline(img, base=INK, k=0.72)


def shrine():
    img = new(16, 32)
    contact_shadow(img, 8, 20.5, 7.5, 2, alpha=90)
    px = img.load()
    # tiered plinth
    for y in range(9, 21):
        for x in range(1, 15):
            if y < 16 and not (2 <= x <= 13):
                continue
            u = (x - 1) / 13
            v = 0.66 - u * 0.42
            if y in (9, 16):
                v += 0.22
            if y in (15, 20):
                v -= 0.25
            px[x, y] = pick(STONE[1:], v)
    # skull on top
    skull = [
        "....aaaa....",
        "...abccba...",
        "..abccccba..",
        "..bc.cc.cb..",
        "..bc.cc.cb..",
        "..abcccba...",
        "...ab.ba....",
        "....bbb.....",
    ]
    pal = {"a": BONE[1], "b": BONE[2], "c": BONE[3]}
    for y, r in enumerate(skull):
        for x, ch in enumerate(r):
            if ch in pal:
                px[x + 2, y + 1] = pal[ch]
    for (x, y) in ((6, 4), (6, 5), (9, 4), (9, 5)):
        px[x, y] = SPECTRAL[2]
    px[6, 4] = SPECTRAL[3]
    # carved runes glowing spectral green
    for (x, y) in ((5, 12), (10, 12), (7, 18), (8, 13)):
        px[x, y] = SPECTRAL[2]
    for (x, y) in ((4, 11), (9, 11), (11, 11), (6, 17)):
        px[x, y] = SPECTRAL[1]
    px[3, 19] = MOSS[2]
    px[4, 19] = MOSS[3]
    return outline(img, base=INK, k=0.72)


def lamp():
    img = new(16, 32)
    contact_shadow(img, 8, 29.5, 4.5, 1.5, alpha=90)
    px = img.load()
    # soft warm halo around the lantern (translucent)
    for y in range(0, 14):
        for x in range(16):
            d = math.hypot(x + 0.5 - 8, (y + 0.5 - 6.5) * 1.1)
            if d < 7.5:
                a = 70 if d < 4.5 else 34
                px[x, y] = GLOW[3][:3] + (a,)
    # post
    for y in range(9, 29):
        px[7, y] = IRON[3]
        px[8, y] = IRON[1]
    for y in (14, 15):
        px[7, y] = IRON[4]
    # base
    for y in range(26, 30):
        for x in range(5, 11):
            if y == 26 and x in (5, 10):
                continue
            px[x, y] = IRON[3] if x < 8 else IRON[1]
            if y == 26:
                px[x, y] = IRON[4]
    # lantern: cap, glass cage with a bright core
    for x in range(5, 11):
        px[x, 2] = IRON[3]
    for x in range(6, 10):
        px[x, 1] = IRON[2]
    for y in range(3, 9):
        for x in range(5, 11):
            if x in (5, 10):
                px[x, y] = IRON[2]
            else:
                d = math.hypot(x + 0.5 - 8, y + 0.5 - 5.8)
                px[x, y] = GLOW[4] if d < 1.2 else GLOW[3] if d < 2.0 else GLOW[2]
    for x in range(5, 11):
        px[x, 9] = IRON[2]
    px[7, 10] = IRON[3]
    px[8, 10] = IRON[1]
    # outline only the solid parts (halo stays soft)
    solid = new(16, 32)
    sp = solid.load()
    for y in range(32):
        for x in range(16):
            if px[x, y][3] == 255:
                sp[x, y] = px[x, y]
    ol = outline(solid, base=INK, k=0.7)
    op = ol.load()
    for y in range(32):
        for x in range(16):
            if op[x, y][3] == 255 and px[x, y][3] < 255:
                px[x, y] = op[x, y]
    return img


def crypt_gate():
    img = new(32, 32)
    px = img.load()
    rng = random.Random(9)
    nz = vnoise(rng, 32, 32, 4)
    for y in range(32):
        for x in range(32):
            dx, dy = (x + 0.5 - 16) / 16, (y + 0.5 - 18) / 16
            outer = dx * dx + dy * dy < 1 or y >= 18
            ox, oy = (x + 0.5 - 16) / 9, (y + 0.5 - 20) / 11
            inner = (ox * ox + oy * oy < 1 or (y >= 20 and abs(x + 0.5 - 16) < 9))
            if not outer:
                continue
            if inner:
                # darkness: a faint violet gradient into black, steps at the bottom
                depth = (y - 9) / 22
                c = hexc("#07050c")
                if y >= 28:
                    c = STONE[1] if y % 2 == 0 else STONE[0]
                elif depth > 0.75:
                    c = hexc("#0e0a16")
                px[x, y] = c
                continue
            # voussoir blocks: radial seams around the arch, courses on the jambs
            ang = math.atan2(y + 0.5 - 20, x + 0.5 - 16)
            ring = math.hypot((x + 0.5 - 16) / 1.0, (y + 0.5 - 20) * 0.82)
            if y < 20:
                seam = int((ang + math.pi) / (math.pi / 9)) != int((math.atan2(y + 0.5 - 20, x - 0.5 - 16) + math.pi) / (math.pi / 9))
                seam = seam or abs(ring - 12.5) < 0.5
            else:
                seam = (y % 4 == 3) or ((x + (y // 4) * 3) % 6 == 0)
            # lighting: left side lit, right side shade; inner edge (reveal) dark
            v = 0.66 - (x / 32) * 0.4 + (nz(x, y) - 0.5) * 0.15
            if seam:
                v -= 0.22
            px[x, y] = pick(STONE[1:6], v)
    # reveal: the inner rim of the arch is lit on the right (we look into it from the left-lit side)
    base = img.copy()
    b = base.load()
    for y in range(32):
        for x in range(32):
            c = b[x, y]
            if c[3] and c not in (hexc("#07050c"), hexc("#0e0a16")) and y < 28:
                for (ox, oy) in ((1, 0), (0, 1), (-1, 0)):
                    nx, ny = x + ox, y + oy
                    if 0 <= nx < 32 and 0 <= ny < 32 and b[nx, ny] in (hexc("#07050c"), hexc("#0e0a16")):
                        px[x, y] = STONE[5] if x > 16 else STONE[2]
    # skull keystone
    sk = [".abba.", "abccba", "bc.c.b", "abccba", ".b.b.."]
    pal = {"a": BONE[1], "b": BONE[2], "c": BONE[3]}
    for y, r in enumerate(sk):
        for x, ch in enumerate(r):
            if ch in pal:
                px[13 + x, 3 + y] = pal[ch]
    px[15, 5] = SPECTRAL[2]
    px[17, 5] = SPECTRAL[2]
    # glowing eyes in the dark and moss / ivy on the stones
    for (x, y) in ((12, 23), (13, 23), (18, 23), (19, 23)):
        px[x, y] = SPECTRAL[2] if x in (12, 18) else SPECTRAL[1]
    for y in range(32):
        for x in range(32):
            c = px[x, y]
            if c[3] and c in STONE[1:6] and nz(x + 11, y + 5) > 0.66 and (y > 22 or x < 6):
                px[x, y] = MOSS[2] if c in STONE[3:] else MOSS[1]
    img = despeckle(img)
    return outline(img, base=INK, k=0.75)


def pillar():
    img = new(16, 32)
    contact_shadow(img, 8, 30, 6.5, 1.8, alpha=90)
    px = img.load()
    for y in range(4, 31):
        for x in range(4, 12):
            u = (x - 4) / 7
            v = 0.76 - u * 0.6
            if x in (6, 9):
                v -= 0.15  # fluting
            if y in (4, 5):
                v += 0.15
            if y >= 28:
                v = 0.7 - u * 0.5
            px[x, y] = pick(STONE[1:6], v)
    for y in range(2, 4):  # capital
        for x in range(3, 13):
            px[x, y] = STONE[5] if x < 8 else STONE[4]
            if y == 3:
                px[x, y] = STONE[4] if x < 8 else STONE[3]
    for y in range(29, 31):  # base
        for x in range(3, 13):
            px[x, y] = STONE[4] if x < 8 else STONE[2]
    for (x, y) in ((9, 12), (8, 13), (8, 14), (9, 15), (10, 16)):  # crack
        px[x, y] = STONE[1]
    for (x, y) in ((4, 26), (5, 27), (4, 27), (4, 28), (5, 28), (6, 28), (10, 28)):
        px[x, y] = MOSS[2] if (x + y) % 2 else MOSS[3]
    return outline(img, base=INK, k=0.75)


# ------------------------------------------------------------------ houses
ROOFS = [
    ramp("#24121f", "#43202c", "#663036", "#88443e", "#a75e4a", "#c4805d", "#d9a275"),   # rust
    ramp("#121427", "#1f2640", "#2f3a58", "#435273", "#5c6d8f", "#7e90ad", "#a2b3c8"),   # slate
    ramp("#10181c", "#1b2b28", "#283f33", "#38563d", "#4e7047", "#6d8b56", "#91a86b"),   # moss
]
PLASTER = ramp("#5e5459", "#857a72", "#a6998a", "#c2b49e", "#d6c9b0")
WALLWOOD = ramp("#24161f", "#3b2830", "#563a35", "#74503f", "#93704f", "#b08e66")


def house(wc, roof, seed, style):
    rng = random.Random(seed)
    W, H = wc * T, 4 * T
    img = new(W, H)
    px = img.load()
    wall_top = H - T - 2   # wall band is the bottom 18px
    roof_bottom = wall_top + 1
    nz = vnoise(rng, W, H, 5)

    # ---- walls
    for y in range(wall_top, H):
        for x in range(1, W - 1):
            yy = y - wall_top
            if style == "plaster":
                v = 0.62 + (nz(x, y) - 0.5) * 0.25 - (x / W) * 0.1
                c = pick(PLASTER[:4], v)
            elif style == "stone":
                row = yy // 4
                seam = yy % 4 == 3 or (x + row * 3 + (row % 2) * 2) % 7 == 0
                v = 0.58 - (x / W) * 0.18 + (nz(x, y) - 0.5) * 0.3
                if seam:
                    v -= 0.28
                elif yy % 4 == 0:
                    v += 0.12
                c = pick(STONE[1:], v)
            else:  # planks
                seam = yy % 3 == 2
                v = 0.55 - (x / W) * 0.15 + (nz(x, y * 3) - 0.5) * 0.3
                if seam:
                    v -= 0.3
                if (x + yy // 3 * 11) % 17 == 0:
                    v -= 0.25  # board ends
                c = pick(WALLWOOD[1:], v)
            px[x, y] = c
    # eave shadow under the roof (2px)
    for x in range(1, W - 1):
        for y in (wall_top + 1, wall_top + 2):
            c = px[x, y]
            px[x, y] = mix(c, hexc("#1a1230"), 0.55 if y == wall_top + 1 else 0.35)
    # stone foundation (bottom 3 rows) for timber/plank houses
    if style != "stone":
        for y in range(H - 3, H):
            for x in range(1, W - 1):
                seam = (x + (y % 2) * 3) % 6 == 0 or y == H - 1
                v = 0.5 - (x / W) * 0.15 - (0.25 if seam else 0) + (0.15 if y == H - 3 else 0)
                px[x, y] = pick(STONE[1:], v)
    if style == "plaster":  # timber frame
        for x in range(1, W - 1, 12):
            for y in range(wall_top + 1, H - 3):
                px[x, y] = WALLWOOD[2]
                if x + 1 < W - 1:
                    px[x + 1, y] = WALLWOOD[1]
        for x in range(1, W - 1):
            px[x, H - 4] = WALLWOOD[2]
    # corner posts
    for y in range(wall_top, H):
        px[1, y] = WALLWOOD[3] if style != "stone" else STONE[4]
        px[W - 2, y] = WALLWOOD[1] if style != "stone" else STONE[2]

    # ---- door (centre) with a step
    door_x = W // 2 - 3
    for y in range(wall_top + 5, H - 1):
        for x in range(door_x, door_x + 7):
            arch = y == wall_top + 5 and x in (door_x, door_x + 6)
            if arch:
                continue
            frame = x in (door_x, door_x + 6) or y == wall_top + 5 or (y == wall_top + 6 and x in (door_x + 1, door_x + 5))
            if frame:
                c = STONE[4] if style == "stone" else WALLWOOD[1]
            else:
                c = WOOD[3] if (x - door_x) % 2 else WOOD[2]
                if y == wall_top + 9:
                    c = IRON[2]  # strap hinge
            px[x, y] = c
    px[door_x + 4, H - 6] = GLOW[3]   # brass handle
    for x in range(door_x - 1, door_x + 8):
        px[x, H - 1] = STONE[5] if x < door_x + 3 else STONE[4]  # step

    # ---- windows: warm glow, cross mullion, lit sill, shutters
    for wx in range(5, W - 8, 14):
        if abs(wx - door_x) < 9:
            continue
        top, bot = wall_top + 4, wall_top + 11
        for y in range(top, bot):
            for x in range(wx, wx + 6):
                edge = y in (top, bot - 1) or x in (wx, wx + 5)
                if edge:
                    c = WALLWOOD[1]
                else:
                    d = math.hypot((x + 0.5 - wx - 3) / 2.2, (y + 0.5 - top - 3.5) / 2.6)
                    c = GLOW[4] if d < 0.55 else GLOW[3] if d < 1.0 else GLOW[2]
                    if y == bot - 2:
                        c = GLOW[1] if d >= 0.55 else GLOW[2]
                px[x, y] = c
        for y in range(top + 1, bot - 1):
            px[wx + 3, y] = WALLWOOD[2]
        for x in range(wx + 1, wx + 5):
            px[x, top + 3] = WALLWOOD[2]
        for x in range(wx - 1, wx + 7):  # sill catches the light
            px[x, bot] = WALLWOOD[4] if x < wx + 3 else WALLWOOD[3]
        # shutters
        for y in range(top, bot):
            px[wx - 1, y] = WALLWOOD[3] if y % 2 else WALLWOOD[2]
            px[wx + 6, y] = WALLWOOD[2] if y % 2 else WALLWOOD[1]
        # a little window box of greenery on some
        if rng.random() < 0.5:
            for x in range(wx, wx + 6):
                px[x, bot + 1] = MOSS[3] if x % 2 else MOSS[2]

    # ---- roof: hip roof, side facets + front plane, tile rows
    ridge_l, ridge_r = int(W * 0.3), W - int(W * 0.3)
    for y in range(0, roof_bottom):
        t = y / roof_bottom
        inset = int((1 - t) * 6)
        hl = ridge_l + (1 - ridge_l) * t       # left hip line x at this y
        hr = ridge_r + (W - 2 - ridge_r) * t   # right hip line
        for x in range(inset, W - inset):
            if x < hl:
                facet = "L"
            elif x > hr:
                facet = "R"
            else:
                facet = "F"
            row = y // 4
            ry = y % 4
            shift = 3 if row % 2 else 0
            base_v = {"L": 0.76, "F": 0.56, "R": 0.3}[facet]
            base_v += (t - 0.5) * -0.16  # lighter near the ridge, deeper towards the eaves
            base_v += (nz(x, y) - 0.5) * 0.12
            if ry == 0:
                v = base_v + 0.16   # lit top edge of each tile row
            elif ry == 3:
                v = base_v - 0.24   # shadow under the row above
            else:
                v = base_v
            if facet == "F" and (x + shift) % 6 == 0 and ry != 0:
                v -= 0.18           # tile seams
            if facet != "F" and (x + y + shift) % 6 == 0 and ry != 0:
                v -= 0.14
            c = pick(roof, v)
            px[x, y] = c
        # hip ridges: bright on the left hip, dark on the right
        if y > 0:
            xl, xr = int(round(hl)), int(round(hr))
            if inset <= xl < W - inset:
                px[xl, y] = roof[6] if y % 4 else roof[5]
            if inset <= xr < W - inset:
                px[xr, y] = roof[2]
    for x in range(ridge_l, ridge_r + 1):  # ridge cap
        px[x, 0] = roof[6]
        if px[x, 1][3]:
            px[x, 1] = roof[4]
    # moss and weathering patches on the roof
    mz = vnoise(random.Random(seed + 99), W, H, 4)
    for y in range(2, roof_bottom - 3):
        for x in range(4, W - 4):
            if roof is not ROOFS[2] and mz(x, y) > 0.8 and px[x, y][3] and px[x, y] in roof:
                i = roof.index(px[x, y])
                px[x, y] = MOSS[min(3, max(0, i - 2))]
    # eave: fascia board, darkest at the very bottom
    for x in range(0, W):
        if px[x, roof_bottom - 2][3]:
            px[x, roof_bottom - 2] = roof[2]
        if px[x, roof_bottom - 1][3]:
            px[x, roof_bottom - 1] = roof[1]
    # chimney (stone, lit left, sooty cap)
    cx = W - 14 if rng.random() < 0.5 else 10
    for y in range(0, 9):
        for x in range(cx, cx + 5):
            v = 0.72 - (x - cx) * 0.14 - (0.18 if y % 3 == 2 else 0)
            px[x, y] = pick(STONE[1:], v)
    for x in range(cx - 1, cx + 6):
        px[x, 0] = STONE[1] if cx <= x < cx + 5 else STONE[3]
    px[cx + 1, 0] = INK
    px[cx + 2, 0] = INK
    px[cx + 3, 0] = INK
    for x in range(cx, cx + 5):  # roof shadow cast by the chimney
        if px[x, 9][3]:
            px[x, 9] = mix(px[x, 9], hexc("#1a1230"), 0.45)
    return outline(despeckle(img), base=INK, k=0.75)


# ------------------------------------------------------------------ build atlas
atlas = new(COLS * T, ROWS * T)
canopy = new(COLS * T, ROWS * T)


def put(img, cx, cy, dst=None):
    (dst or atlas).alpha_composite(img, (cx * T, cy * T))


# leafy trees: trunk in objects.png, leaves in canopy.png
put(leafy_trunk(top=15), 0, 0)
put(leaf_canopy(1, OAK, cy=12, rx=13, ry=10.5, n_clusters=12), 0, 0, canopy)
put(leafy_trunk(top=16), 2, 0)
put(leaf_canopy(2, OAK2, cy=13, rx=11.5, ry=9.5, n_clusters=10, cluster_r=(3.8, 5.6)), 2, 0, canopy)
put(leafy_trunk(top=22, flare=False), 4, 0)
put(pine_canopy(3, PINE, top=1, bottom=25, tiers=5), 4, 0, canopy)
put(dead_tree(4), 6, 0)
put(well(), 8, 0)
put(shrine(), 9, 0)
put(lamp(), 10, 0)
put(crypt_gate(), 11, 0)
put(pillar(), 13, 0)
props = [grave(1), fence(), bones(), bush(7), boulder(8), mushrooms(), flowers(9), barrel(), crate(), hay(), stump()]
for i, p in enumerate(props):
    put(p, i, 2)
styles = ["plaster", "stone", "planks"]
for i, roof in enumerate(ROOFS):
    put(house(5, roof, 10 + i, styles[i]), i * 5, 3)
    put(house(6, roof, 20 + i, styles[i]), i * 6, 7)

canopy.save(os.path.join(OUT, "canopy.png"))
atlas.save(os.path.join(OUT, "objects.png"))


# ------------------------------------------------------------------ character shadows (3 soft alpha steps)
def soft_shadow(w, h):
    sh = new(w, h)
    cx, cy, rx, ry = (w - 1) / 2, (h - 1) / 2, w / 2, h / 2
    for y in range(h):
        for x in range(w):
            d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
            if d < 1:
                a = 120 if d < 0.35 else 85 if d < 0.7 else 45
                sh.putpixel((x, y), SHADOW_RGB + (a,))
    return sh


soft_shadow(14, 6).save(os.path.join(OUT, "shadow.png"))
soft_shadow(30, 10).save(os.path.join(OUT, "shadow_big.png"))   # warden-sized (no scaling = no uneven pixels)

# candle: bright flame core, warm outer flame, wax with a lit left side and a drip, iron dish
candle = new(8, 12)
cp = candle.load()
flame = {(3, 0): GLOW[2], (3, 1): GLOW[3], (2, 2): GLOW[2], (3, 2): GLOW[4], (4, 2): GLOW[2], (3, 3): GLOW[3]}
for (x, y), c in flame.items():
    cp[x, y] = c
for y in range(4, 9):
    cp[2, y] = BONE[4]
    cp[3, y] = BONE[3]
    cp[4, y] = BONE[2]
cp[3, 4] = INK  # wick
cp[2, 5] = BONE[4]
cp[1, 6] = BONE[3]  # drip
for x in range(1, 6):
    cp[x, 9] = IRON[3] if x < 3 else IRON[2]
for x in range(0, 7):
    cp[x, 10] = IRON[2] if x < 3 else IRON[1]
solid = new(8, 12)
for y in range(4, 12):
    for x in range(8):
        if cp[x, y][3]:
            solid.putpixel((x, y), cp[x, y])
ol = outline(solid, base=INK, k=0.7)
for y in range(3, 12):
    for x in range(8):
        if ol.getpixel((x, y))[3] and not cp[x, y][3]:
            cp[x, y] = ol.getpixel((x, y))
candle.save(os.path.join(OUT, "candle.png"))

print("objects atlas, canopy, shadows, candle written")
