#!/usr/bin/env python3
"""Dungeon boss sprites for Necromancer. Run directly: python3 tools/gen_bosses.py

Each boss is a horizontal strip of NINE 64x64 frames (576x64), transparent, facing right, feet on y=61,
body centred on x~32, nothing on the outermost row/column of a frame:
  f0..f3  walk cycle (contact, passing, contact other foot, passing)
  f4..f5  wind-up (loops: weapon raised / energy gathering)
  f6..f8  attack, played once (6 = start of the swing / cast, 7 = impact with effect, 8 = follow-through)

Style: lean silhouettes, flat cel shading with three tones per material (light from the top-left), a
near-black outer outline, dark interior lines where a part overlaps another, and small bright accents.

How it works: every pose is drawn with simple primitives (capsules, polygons, ellipses, 1px lines) on a
material canvas. Each draw "part" is shaded as one volume: the tone of a pixel comes from how far it is
from the part's edge towards the light (top-left) and away from it (bottom-right). A part drawn later
leaves a dark interior line on the parts it overlaps; far limbs are shaded one tone darker.
"""
import math
import os
import random
from PIL import Image

OUT = os.environ.get("BOSS_OUT") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sprites")


# ================================================================ engine
W = H = 64
NF = 9
GROUND = 61                 # lowest row of the feet; the outline lands on 62, row 63 stays clear
OUTLINE = (13, 10, 20)      # outer silhouette outline (near-black)


def hx(s):
    s = s.lstrip("#")
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4))


def R(*cols):
    """A material ramp from hex strings: light, mid, dark[, interior line]."""
    return [hx(c) for c in cols]


def lerp(a, b, t):
    return a + (b - a) * t


def lp(p, q, t):
    return (lerp(p[0], q[0], t), lerp(p[1], q[1], t))


def add(p, d):
    return (p[0] + d[0], p[1] + d[1])


def polar(p, ang, r):
    a = math.radians(ang)
    return (p[0] + math.cos(a) * r, p[1] + math.sin(a) * r)


def ang_of(p, q):
    return math.degrees(math.atan2(q[1] - p[1], q[0] - p[0]))


def dist(p, q):
    return math.hypot(q[0] - p[0], q[1] - p[1])


def ik(a, b, l1, l2, bend=1):
    """Two-bone joint between a and b; bend=+1/-1 picks the side (screen space, clockwise = +1)."""
    d = dist(a, b)
    d = max(0.01, min(d, l1 + l2 - 0.01))
    base = math.atan2(b[1] - a[1], b[0] - a[0])
    c = (l1 * l1 + d * d - l2 * l2) / (2 * l1 * d)
    c = max(-1.0, min(1.0, c))
    al = math.acos(c) * bend
    return (a[0] + math.cos(base - al) * l1, a[1] + math.sin(base - al) * l1)


class Cv:
    def __init__(self, pal):
        self.pal = pal
        self.m = [[None] * W for _ in range(H)]
        self.p = [[0] * W for _ in range(H)]
        self.t = [[None] * W for _ in range(H)]
        self.far = [[False] * W for _ in range(H)]
        self.no = [[False] * W for _ in range(H)]
        self.n = 0
        self.cur = 0
        self.sep = {0: False}
        self.shade = {0: True}
        self.k = {0: (0.3, 0.35)}

    # -- parts: every part is shaded as one volume and gets a dark line where a later part overlaps it
    def part(self, sep=True, shade=True, kl=0.3, kd=0.35):
        self.n += 1
        self.cur = self.n
        self.sep[self.cur] = sep
        self.shade[self.cur] = shade
        self.k[self.cur] = (kl, kd)
        return self.cur

    def set(self, x, y, mat, tone=None, far=False, noout=False, inside=False, detail=False, under=False):
        x = int(round(x)) if isinstance(x, float) else x
        y = int(round(y)) if isinstance(y, float) else y
        if not (0 <= x < W and 0 <= y < H):
            return
        if inside and self.m[y][x] is None:
            return
        if under and self.m[y][x] is not None:
            return
        self.m[y][x] = mat
        self.t[y][x] = tone
        self.far[y][x] = far
        self.no[y][x] = noout
        if not detail or self.p[y][x] == 0:
            self.p[y][x] = self.cur

    def clear(self, x, y):
        if 0 <= x < W and 0 <= y < H:
            self.m[y][x] = None
            self.p[y][x] = 0

    # -- primitives (pixel centres sit on integer coordinates)
    def px(self, x, y, mat, **kw):
        self.set(int(round(x)), int(round(y)), mat, **kw)

    def pts(self, pts, mat, dx=0, dy=0, **kw):
        for x, y in pts:
            self.px(x + dx, y + dy, mat, **kw)

    def disc(self, cx, cy, r, mat, **kw):
        self.ell(cx, cy, r, r, mat, **kw)

    def ell(self, cx, cy, rx, ry, mat, ymin=-99, ymax=99, xmin=-99, xmax=99, **kw):
        for y in range(int(cy - ry) - 1, int(cy + ry) + 2):
            for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
                if not (ymin <= y <= ymax and xmin <= x <= xmax):
                    continue
                if ((x - cx) / (rx + 0.35)) ** 2 + ((y - cy) / (ry + 0.35)) ** 2 <= 1.0:
                    self.set(x, y, mat, **kw)

    def poly(self, pts, mat, **kw):
        xs = [p[0] for p in pts]
        ys = [p[1] for p in pts]
        n = len(pts)
        for y in range(int(min(ys)) - 1, int(max(ys)) + 2):
            for x in range(int(min(xs)) - 1, int(max(xs)) + 2):
                inside = False
                j = n - 1
                for i in range(n):
                    xi, yi = pts[i]
                    xj, yj = pts[j]
                    if (yi > y) != (yj > y):
                        xc = xi + (y - yi) * (xj - xi) / (yj - yi)
                        if x < xc:
                            inside = not inside
                    j = i
                if inside:
                    self.set(x, y, mat, **kw)
        # edges too, so thin polygons do not vanish
        for i in range(n):
            self.line(pts[i], pts[(i + 1) % n], mat, **kw)

    def line(self, p, q, mat, **kw):
        x0, y0 = int(round(p[0])), int(round(p[1]))
        x1, y1 = int(round(q[0])), int(round(q[1]))
        dx, dy = abs(x1 - x0), -abs(y1 - y0)
        sx = 1 if x0 < x1 else -1
        sy = 1 if y0 < y1 else -1
        err = dx + dy
        while True:
            self.set(x0, y0, mat, **kw)
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0 += sx
            if e2 <= dx:
                err += dx
                y0 += sy

    def path(self, pts, mat, **kw):
        for i in range(len(pts) - 1):
            self.line(pts[i], pts[i + 1], mat, **kw)

    def seg(self, p, q, r0, mat, r1=None, **kw):
        """Thick tapered capsule from p (radius r0) to q (radius r1)."""
        if r1 is None:
            r1 = r0
        if max(r0, r1) <= 0.55:
            self.line(p, q, mat, **kw)
            return
        x0 = int(min(p[0], q[0]) - max(r0, r1)) - 1
        x1 = int(max(p[0], q[0]) + max(r0, r1)) + 2
        y0 = int(min(p[1], q[1]) - max(r0, r1)) - 1
        y1 = int(max(p[1], q[1]) + max(r0, r1)) + 2
        vx, vy = q[0] - p[0], q[1] - p[1]
        ll = vx * vx + vy * vy or 1e-6
        for y in range(y0, y1):
            for x in range(x0, x1):
                t = ((x - p[0]) * vx + (y - p[1]) * vy) / ll
                t = max(0.0, min(1.0, t))
                cx, cy = p[0] + vx * t, p[1] + vy * t
                r = r0 + (r1 - r0) * t
                if (x - cx) ** 2 + (y - cy) ** 2 <= (r + 0.15) ** 2:
                    self.set(x, y, mat, **kw)

    def chain(self, pts, r0, mat, r1=None, **kw):
        if r1 is None:
            r1 = r0
        n = len(pts) - 1
        for i in range(n):
            self.seg(pts[i], pts[i + 1], lerp(r0, r1, i / n), mat, lerp(r0, r1, (i + 1) / n), **kw)

    def arc(self, cx, cy, r0, r1, a0, a1, mat, **kw):
        """Ring band between radii r0..r1 and angles a0..a1 (degrees, screen space)."""
        lo, hi = min(a0, a1), max(a0, a1)
        for y in range(int(cy - r1) - 1, int(cy + r1) + 2):
            for x in range(int(cx - r1) - 1, int(cx + r1) + 2):
                d = math.hypot(x - cx, y - cy)
                if r0 <= d <= r1:
                    a = math.degrees(math.atan2(y - cy, x - cx))
                    for k in (-360, 0, 360):
                        if lo <= a + k <= hi:
                            self.set(x, y, mat, **kw)
                            break

    def shift(self, dx, dy):
        """Move everything drawn so far (used for whole-body bob / tremble)."""
        for name in ("m", "p", "t", "far", "no"):
            g = getattr(self, name)
            fill = None if name in ("m", "t") else (0 if name == "p" else False)
            ng = [[fill] * W for _ in range(H)]
            for y in range(H):
                for x in range(W):
                    yy, xx = y - dy, x - dx
                    if 0 <= yy < H and 0 <= xx < W:
                        ng[y][x] = g[yy][xx]
            setattr(self, name, ng)

    # -- rendering
    def _depth(self, x, y, dx, dy, a):
        n = 0
        while n < 16:
            x += dx
            y += dy
            n += 1
            if not (0 <= x < W and 0 <= y < H) or self.m[y][x] is None:
                return n
            b = self.p[y][x]
            if b != a and b < a:
                return n
        return n

    def render(self):
        img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        px = img.load()
        tones = [[None] * W for _ in range(H)]
        for y in range(GROUND + 1, H):      # nothing but effects below the ground line
            for x in range(W):
                if self.m[y][x] is not None and not self.no[y][x]:
                    self.m[y][x] = None
        for y in range(H):
            for x in range(W):
                mat = self.m[y][x]
                if mat is None:
                    continue
                ramp = self.pal[mat]
                if len(ramp) == 1:
                    tones[y][x] = 0
                    continue
                tone = self.t[y][x]
                a = self.p[y][x]
                if tone is None:
                    if not self.shade.get(a, True):
                        tone = 1
                    else:
                        dl = self._depth(x, y, -1, -1, a)
                        ds = self._depth(x, y, 1, 1, a)
                        t = dl + ds - 1
                        kl, kd = self.k.get(a, (0.3, 0.35))
                        if t <= 1:
                            tone = 1
                        elif dl <= max(1, int(round(t * kl))):
                            tone = 0
                        elif ds <= max(1, int(round(t * kd))):
                            tone = 2
                        else:
                            tone = 1
                    if self.sep.get(a):
                        for ddx, ddy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                            xx, yy = x + ddx, y + ddy
                            if 0 <= xx < W and 0 <= yy < H and self.m[yy][xx] is not None:
                                b = self.p[yy][xx]
                                if b > a and self.sep.get(b) and len(self.pal[self.m[yy][xx]]) > 1:
                                    tone = 3
                                    break
                if self.far[y][x] and tone < 2:
                    tone += 1
                tones[y][x] = tone
        for y in range(H):
            for x in range(W):
                mat = self.m[y][x]
                if mat is None:
                    continue
                ramp = self.pal[mat]
                tone = tones[y][x]
                if len(ramp) == 1:
                    c = ramp[0]
                elif tone >= 3:
                    c = ramp[3] if len(ramp) > 3 else tuple(int(v * 0.55) for v in ramp[2])
                else:
                    c = ramp[min(tone, len(ramp) - 1)]
                px[x, y] = c + (255,)
        # outer outline
        for y in range(H):
            for x in range(W):
                if self.m[y][x] is not None:
                    continue
                for ddx, ddy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    xx, yy = x + ddx, y + ddy
                    if 0 <= xx < W and 0 <= yy < H and self.m[yy][xx] is not None and not self.no[yy][xx]:
                        px[x, y] = OUTLINE + (255,)
                        break
        # 1px clear margin
        clipped = 0
        for y in range(H):
            for x in range(W):
                if (x == 0 or y == 0 or x == W - 1 or y == H - 1) and px[x, y][3]:
                    px[x, y] = (0, 0, 0, 0)
                    clipped += 1
        return img, clipped


# ---------------------------------------------------------------- shared rig helpers
def walk_feet(f, cx, stride, lift=2):
    """Foot positions (far, near) and body bob for walk frames 0..3: contact, passing, contact, passing."""
    g = GROUND
    if f == 0:
        return (cx + stride, g), (cx - stride, g), 0
    if f == 1:
        return (cx - 1, g), (cx + 1, g - lift), -1
    if f == 2:
        return (cx - stride, g), (cx + stride, g), 0
    return (cx + 1, g - lift), (cx - 1, g), -1


def leg(cv, hip, foot, l1, l2, mats, r=(1.6, 1.3), far=False, foot_len=3, bend=1, boot_r=None):
    """A biped leg, knee bending forward (to the right). mats = (thigh, shin, foot)."""
    knee = ik(hip, foot, l1, l2, bend)
    cv.seg(hip, knee, r[0], mats[0], r[1], far=far)
    cv.seg(knee, (foot[0], foot[1] - 1), boot_r or r[1], mats[1], boot_r or r[1], far=far)
    # foot: a little wedge pointing right
    fx, fy = foot
    for i in range(-1, foot_len + 1):
        cv.px(fx + i, fy, mats[2], far=far)
    cv.px(fx, fy - 1, mats[2], far=far)
    cv.px(fx + 1, fy - 1, mats[2], far=far)
    return knee


# ---------------------------------------------------------------- shared props / effects
def tatter(p0, p1, n, depth, phase=0, seed=0):
    """Ragged edge points from p0 to p1 (exclusive of the ends' neighbours), teeth pointing down."""
    rnd = random.Random(seed)
    pts = []
    for i in range(1, n * 2):
        t = i / (n * 2)
        x, y = lp(p0, p1, t)
        k = (i + phase) % 2
        d = depth * (0.55 + 0.45 * rnd.random()) if k else 0
        pts.append((x, y + d))
    return pts


def sparks(cv, pts, mat="fx0", **kw):
    for x, y in pts:
        cv.px(x, y, mat, noout=True, **kw)


def star(cv, x, y, r, core, halo):
    """A small 4-point glint / impact star."""
    for i in range(1, r + 1):
        for dx, dy in ((i, 0), (-i, 0), (0, i), (0, -i)):
            cv.px(x + dx, y + dy, halo if i > 1 else core, noout=True)
    cv.px(x, y, core, noout=True)


def slash(cv, c, r0, r1, a0, a1, edge, core, trail=None):
    """A crescent slash: bright edge on the outside, core band, optional dark trailing band inside."""
    if trail:
        cv.arc(c[0], c[1], r0 - 2, r0, a0 + (a1 - a0) * 0.35, a1, trail, noout=True)
    cv.arc(c[0], c[1], r0, r1 - 1, a0 + (a1 - a0) * 0.15, a1, core, noout=True)
    cv.arc(c[0], c[1], r1 - 1, r1, a0, a1, edge, noout=True)


def burst(cv, c, r, core, mid, outer, rays=8, rot=0, ry=None):
    ry = ry or r
    cv.ell(c[0], c[1], r, ry, outer, noout=True)
    cv.ell(c[0], c[1], r * 0.62, ry * 0.62, mid, noout=True)
    cv.ell(c[0], c[1], r * 0.3, ry * 0.3, core, noout=True)
    for i in range(rays):
        a = rot + i * 360 / rays
        L = r + (3 if i % 2 == 0 else 1.5)
        cv.line(polar(c, a, r * 0.5), (c[0] + math.cos(math.radians(a)) * L, c[1] + math.sin(math.radians(a)) * L * ry / r), mid if i % 2 else core, noout=True)


# ================================================================ 1. The Bone Warden (catacomb)
# A lean skeletal knight: horned iron helm, bare ribcage with a green soul flame, iron greaves, a long
# tattered violet cape and a greatsword carried on the shoulder. Attack: overhead two-handed cleave.
WARDEN_P = {
    "bone": R("f2ead0", "c8bc98", "8a7c66", "4a3f4c"),
    "horn": R("e8dcb8", "b4a27c", "76664e", "3e3240"),
    "iron": R("9aa0b8", "5f6482", "3a3c58", "1e1c30"),
    "cape": R("8a4f96", "5e3168", "3e1f4a", "241330"),
    "steel": R("eef3f8", "aab6c8", "6a7290", "343650"),
    "gold": R("ffe08a", "d0a040", "8a5a24", "4a2c14"),
    "leath": R("a06a44", "6e4430", "46281e"),
    "glow": [hx("c8ff8a")],
    "glow2": [hx("6ee060")],
    "glowd": [hx("2f9a4a")],
    "fx0": [hx("f4ffe0")],
    "fx1": [hx("a6ff70")],
    "fx2": [hx("3cc45a")],
    "fx3": [hx("1f7a44")],
}


def greatsword(cv, H, ang, L=26, glow=False, mats=("steel", "gold", "leath", "gold")):
    blade, guard, grip, pommel = mats
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    pp = (-d[1], d[0])
    at = lambda k, s=0: (H[0] + d[0] * k + pp[0] * s, H[1] + d[1] * k + pp[1] * s)
    cv.part()
    cv.seg(at(-3), at(1), 0.7, grip)
    cv.disc(*at(-4.2), 1.1, pommel)
    cv.part()
    cv.seg(at(3, -1), at(L - 5, -0.6), 1.3, blade, 1.1)
    cv.seg(at(3, 1), at(L - 5, 0.6), 1.3, blade, 1.1)
    cv.seg(at(L - 5), at(L), 1.6, blade, 0.3)
    # fuller with soul runes
    cv.line(at(4), at(L - 7), blade, tone=3, detail=True)
    for k in range(6, L - 7, 4):
        cv.px(*at(k), "glow" if glow else "glow2", detail=True)
    cv.part()
    cv.seg(at(2, -3.6), at(2, 3.6), 0.85, guard)
    cv.px(*at(2), "glow", detail=True)


def warden(f):
    cv = Cv(WARDEN_P)
    cx = 29
    stride = 7
    if f < 4:
        ff, nf, bob = walk_feet(f, cx, stride)
        hip = (cx, 43 + bob)
        lean = 1
        swing = (-3, 0, 3, 0)[f]
        flare = (0, 1, 2, 1)[f]
        H = None
        ang = (22, 24, 22, 20)[f]
    else:
        bob = {4: 1, 5: 1, 6: 0, 7: 2, 8: 3}[f]
        hip = (cx + {4: -1, 5: -1, 6: 1, 7: 2, 8: 2}[f], 43 + bob)
        lean = {4: -1, 5: -1, 6: 3, 7: 4, 8: 4}[f]
        flare = {4: 4, 5: 5, 6: 2, 7: 0, 8: 1}[f]
        ff = {4: (cx + 5, GROUND), 5: (cx + 5, GROUND), 6: (cx + 7, GROUND), 7: (cx + 9, GROUND), 8: (cx + 9, GROUND)}[f]
        nf = {4: (cx - 6, GROUND), 5: (cx - 6, GROUND), 6: (cx - 5, GROUND), 7: (cx - 7, GROUND), 8: (cx - 7, GROUND)}[f]
        swing = 0
    neck = (hip[0] + lean, hip[1] - 13)
    S = (neck[0] + 2, neck[1] + 1)
    FS = (neck[0] - 3, neck[1] + 1)
    head = (neck[0] + 1, neck[1] - 5)
    tr = 1 if f == 5 else 0
    if f < 4:
        H = (S[0] + 4, S[1] + 9)
    else:
        H, ang = {4: ((neck[0] + 1, neck[1] - 9), -148), 5: ((neck[0] + 1 + tr, neck[1] - 10), -152),
                  6: ((neck[0] + 4, neck[1] - 7), -38), 7: ((neck[0] + 3, neck[1] + 9), 32),
                  8: ((neck[0] + 4, neck[1] + 9), 46)}[f]
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))

    # -- slash effect behind everything on the impact frame
    if f == 7:
        slash(cv, (neck[0], neck[1] + 2), 20, 25, -150, 42, "fx0", "fx1", "fx2")
    if f == 8:
        cv.arc(neck[0], neck[1] + 3, 25, 26, -40, 40, "fx2", noout=True)
        cv.arc(neck[0], neck[1] + 3, 26, 27, 0, 44, "fx1", noout=True)

    # -- cape
    cv.part()
    bl = (hip[0] - 13 - flare, 54 - flare * 1.5)
    br = (hip[0] + 1, 55 + min(bob, 1))
    top = [(neck[0] + 1, neck[1] - 1), (neck[0] - 4, neck[1]), (neck[0] - 8 - flare * 0.6, neck[1] + 11 - flare * 0.5), bl]
    edge = tatter(bl, br, 4, 4, phase=f % 2, seed=3 + f % 2)
    cv.poly(top + edge + [br, (hip[0] + 1, neck[1] + 6)], "cape")
    # inner fold line
    cv.line((neck[0] - 3, neck[1] + 3), (bl[0] + 5, bl[1] - 3), "cape", tone=2, detail=True)

    # -- far horn (behind the helm)
    cv.part()
    cv.chain([(head[0] - 2, head[1] - 2), (head[0] - 6, head[1] - 4), (head[0] - 8, head[1] - 8), (head[0] - 7, head[1] - 12), (head[0] - 5, head[1] - 14)], 1.6, "horn", 0.4, far=True)

    # -- sword (walk: on the shoulder, behind the body)
    if f in (4, 5):
        greatsword(cv, H, ang, glow=True)

    # -- far arm
    cv.part()
    if f < 4:
        FH = (FS[0] + swing, FS[1] + 12)
    else:
        FH = (H[0] - d[0] * 2.5, H[1] - d[1] * 2.5)
    el = ik(FS, FH, 6, 6, -1)
    cv.seg(FS, el, 1.0, "bone", far=True)
    cv.seg(el, FH, 1.0, "bone", far=True)
    cv.disc(FH[0], FH[1], 1.5, "iron", far=True)

    # -- far leg
    cv.part()
    k = leg(cv, (hip[0] - 1, hip[1] + 1), ff, 9.5, 9.5, ("bone", "iron", "iron"), r=(1.0, 1.0), boot_r=1.7, far=True)
    cv.disc(k[0], k[1], 1.4, "iron", far=True)

    # -- pelvis and tabard
    cv.part()
    cv.seg((hip[0], hip[1] - 2), (neck[0], neck[1] + 8), 1.0, "bone")
    cv.part()
    cv.poly([(hip[0] - 4, hip[1] - 2), (hip[0] + 4, hip[1] - 2), (hip[0] + 5, hip[1] + 3), (hip[0] - 5, hip[1] + 3)], "iron")
    cv.line((hip[0] - 4, hip[1] - 1), (hip[0] + 4, hip[1] - 1), "gold", detail=True)
    cv.part()
    sw = (0, 1, 0, -1)[f] if f < 4 else -1
    cv.poly([(hip[0], hip[1]), (hip[0] + 3, hip[1]), (hip[0] + 4 + sw, hip[1] + 9), (hip[0] + 2 + sw, hip[1] + 7), (hip[0] + sw, hip[1] + 9)], "cape")

    # -- ribcage with soul flame
    cv.part()
    rc = (neck[0], neck[1] + 5)
    cv.ell(rc[0], rc[1], 4, 4.5, "bone")
    for yy in (rc[1] - 1, rc[1] + 1, rc[1] + 3):
        cv.line((rc[0] - 2, yy), (rc[0] + 2, yy), "bone", tone=3, detail=True)
    cv.px(rc[0], rc[1] + 1, "glow", detail=True)
    cv.px(rc[0] - 1, rc[1] + 1, "glow2", detail=True)
    cv.px(rc[0], rc[1] - 1, "glow2", detail=True)
    cv.px(rc[0] + 1, rc[1] + 1, "glowd", detail=True)
    # iron gorget
    cv.part()
    cv.poly([(neck[0] - 3, neck[1] - 1), (neck[0] + 3, neck[1] - 1), (neck[0] + 4, neck[1] + 2), (neck[0] - 4, neck[1] + 2)], "iron")

    # -- near leg
    cv.part()
    k = leg(cv, (hip[0] + 1, hip[1] + 1), nf, 9.5, 9.5, ("bone", "iron", "iron"), r=(1.0, 1.0), boot_r=1.7)
    cv.disc(k[0], k[1], 1.4, "iron")
    cv.px(k[0] + 1, k[1] - 1, "gold", detail=True)

    # -- helm
    cv.part()
    hx_, hy_ = head
    cv.ell(hx_, hy_, 4.5, 4.5, "iron")
    cv.poly([(hx_, hy_ - 3), (hx_ + 5, hy_ - 1), (hx_ + 5, hy_ + 2), (hx_ + 3, hy_ + 4), (hx_ - 3, hy_ + 3)], "iron")
    cv.line((hx_ + 1, hy_), (hx_ + 5, hy_), "iron", tone=3, detail=True)
    cv.px(hx_ + 4, hy_, "glow", detail=True)
    cv.px(hx_ + 3, hy_, "glow2", detail=True)
    cv.px(hx_ - 3, hy_ - 1, "gold", detail=True)
    cv.px(hx_ - 3, hy_, "gold", detail=True)
    # skull jaw under the visor
    cv.part()
    cv.poly([(hx_ + 1, hy_ + 3), (hx_ + 4, hy_ + 3), (hx_ + 4, hy_ + 5), (hx_ + 1, hy_ + 5)], "bone")
    cv.line((hx_ + 1, hy_ + 4), (hx_ + 4, hy_ + 4), "bone", tone=3, detail=True)
    # near horn
    cv.part()
    cv.chain([(hx_ + 1, hy_ - 2), (hx_ + 4, hy_ - 5), (hx_ + 5, hy_ - 9), (hx_ + 4, hy_ - 12), (hx_ + 2, hy_ - 14)], 1.7, "horn", 0.4)
    # soul fire wisps from the eye slit
    fl = [(hx_ + 2, hy_ - 1), (hx_ + 1, hy_ - 2)] if f % 2 == 0 else [(hx_ + 2, hy_ - 1), (hx_ + 3, hy_ - 2)]
    sparks(cv, fl, "glow2")

    # -- near pauldron
    cv.part()
    cv.poly([(S[0] - 3, S[1] - 1), (S[0] + 1, S[1] - 3), (S[0] + 4, S[1] - 1), (S[0] + 4, S[1] + 2), (S[0] - 2, S[1] + 3)], "iron")
    cv.line((S[0] - 2, S[1] + 2), (S[0] + 4, S[1] + 1), "gold", detail=True)
    cv.part()
    cv.seg((S[0], S[1] - 2), (S[0] - 2, S[1] - 6), 1.0, "horn", 0.3)

    # -- sword in front for the swing
    if f >= 6 or f < 4:
        greatsword(cv, H, ang, glow=f >= 4)

    # -- near arm
    cv.part()
    el = ik(S, H, 6, 6.5, -1 if f < 6 else 1)
    cv.seg(S, el, 1.0, "bone")
    cv.seg(el, H, 1.0, "bone")
    cv.part()
    cv.disc(H[0], H[1], 1.6, "iron")

    # -- effects
    if f in (4, 5):
        tip = (H[0] + d[0] * 24, H[1] + d[1] * 24)
        pts = [(-3, -2), (2, -4), (4, 1), (-4, 3), (1, 4)] if f == 4 else [(-2, -4), (3, -2), (3, 3), (-4, 1), (-1, 5)]
        sparks(cv, [(tip[0] + a, tip[1] + b) for a, b in pts], "fx1")
        star(cv, int(tip[0]), int(tip[1]), 2 if f == 4 else 3, "fx0", "fx1")
    if f == 6:
        cv.arc(neck[0] + 1, neck[1] + 2, 24, 25, -150, -60, "fx2", noout=True)
    if f == 7:
        tip = (H[0] + d[0] * 26, H[1] + d[1] * 26)
        star(cv, min(int(tip[0]), 59), min(int(tip[1]), 59), 3, "fx0", "fx1")
        sparks(cv, [(tip[0] - 4, 59), (tip[0] - 6, 57), (tip[0] + 1, 56), (tip[0] - 2, 55)], "fx1")
    if f == 8:
        sparks(cv, [(54, 50), (58, 47), (50, 46), (60, 53)], "fx2")
    return cv


# ================================================================ 2. The Brood Mother (cave)
# A spider queen: a crowned head with a cluster of red eyes, ivory fangs, a ridged abdomen with a magenta
# hourglass and eight long, thin, high-kneed legs. Attack: rears up, then stabs down with both forelegs
# and spits a burst of venom.
BROOD_P = {
    "chit": R("6e4c90", "40285e", "2a1a40", "140c20"),
    "leg": R("b07ad0", "7a4aa0", "4c2c6c", "241634"),
    "legf": R("4a3466", "36264e", "281c3c", "150e22"),
    "band": R("ff7cc8", "d03c94", "86215e"),
    "fang": R("f4e8d4", "c4a890", "806452"),
    "mag": [hx("ff5cc0")],
    "magd": [hx("b02a7e")],
    "eye": [hx("ff4646")],
    "eyeg": [hx("ffd0c8")],
    "fx0": [hx("ffe6f6")],
    "fx1": [hx("ff7cd0")],
    "fx2": [hx("c03a9a")],
    "fx3": [hx("6e2a8a")],
    "ven": [hx("b6ff6a")],
}


def _sleg(cv, root, knee, foot, far, r0=1.4):
    cv.part()
    m = "legf" if far else "leg"
    far = False
    ank = lp(knee, foot, 0.55)
    ank = (ank[0] + (1 if foot[0] > knee[0] else -1) * 0.8, ank[1])
    cv.seg(root, knee, r0, m, 1.1, far=far)
    cv.seg(knee, ank, 1.1, m, 0.8, far=far)
    cv.seg(ank, foot, 0.7, m, 0.5, far=far)
    # joint bands and a barb on the knee
    cv.px(*knee, "band", far=far, detail=True)
    cv.px(*ank, "band", far=far, detail=True)
    cv.line(knee, (knee[0] + (1 if foot[0] > root[0] else -1), knee[1] - 2), m, far=far)


def brood(f):
    cv = Cv(BROOD_P)
    if f < 4:
        bob = (0, -1, 0, -1)[f]
        tilt, sx = 0, 0
    else:
        bob = {4: -2, 5: -3, 6: 0, 7: 2, 8: 1}[f]
        tilt = {4: -16, 5: -19, 6: -4, 7: 10, 8: 4}[f]
        sx = {4: -2, 5: -2, 6: 1, 7: 3, 8: 2}[f]
    P = (29, 41 + bob)

    def T(x, y):
        a = math.radians(tilt)
        dx, dy = x - 29, y - 42
        return (P[0] + sx + dx * math.cos(a) - dy * math.sin(a), P[1] + dx * math.sin(a) + dy * math.cos(a))

    # leg plan: (root local, base foot x, knee height); index 0 = front
    near = [((38, 43), 56, (15, -18)), ((35, 43), 50, (2, -24)), ((27, 42), 14, (-3, -24)), ((22, 42), 7, (-15, -18))]
    farl = [((36, 42), 53, (11, -15)), ((34, 42), 41, (4, -17)), ((32, 42), 27, (-5, -16)), ((30, 42), 14, (-11, -13))]

    def walk_leg(i, side, root, bfx, kh):
        grpA = (side == 0 and i % 2 == 0) or (side == 1 and i % 2 == 1)
        ph = math.radians(f * 90 + (0 if grpA else 180))
        st = 5 if i in (0, 3) else 4.5
        fx = bfx + st * math.cos(ph)
        lift = 4 * max(0.0, -math.sin(ph))
        foot = (fx, GROUND - lift)
        r = T(*root)
        knee = (r[0] + kh[0] + (fx - bfx) * 0.4, r[1] + kh[1])
        return r, knee, foot

    def plan(side, i):
        root, bfx, kh = (near if side == 0 else farl)[i]
        if f < 4:
            return walk_leg(i, side, root, bfx, kh)
        r = T(*root)
        if i == 0:
            r = T(44 - side * 2, 42)
            if f in (4, 5):
                tw = 1 if f == 5 else 0
                knee = (r[0] + 8 - side * 2, r[1] - 6 - tw)
                foot = (r[0] + 12 - side * 3 + tw, r[1] - 22 + side * 3)
            elif f == 6:
                knee = (r[0] + 9 - side * 2, r[1] - 7)
                foot = (min(60, r[0] + 16 - side * 2), r[1] - 1)
            elif f == 7:
                knee = (r[0] + 9 - side * 2, r[1] - 6)
                foot = (min(60, r[0] + 15 - side * 3), GROUND)
            else:
                knee = (r[0] + 8 - side * 2, r[1] - 5)
                foot = (min(60, r[0] + 13 - side * 3), GROUND - 1)
            return r, knee, foot
        # planted legs, braced
        brace = {4: -2, 5: -2, 6: 0, 7: 2, 8: 1}[f]
        fx = bfx + (brace if i < 3 else brace - 1) + (sx if i == 1 else 0)
        foot = (fx, GROUND)
        knee = (r[0] + kh[0], r[1] + kh[1] + (2 if f == 7 else 0))
        return r, knee, foot

    # far legs
    for i in range(4):
        _sleg(cv, *plan(1, i), far=True, r0=1.2)

    # near legs: drawn behind the body so the abdomen and head stay clean shapes; the knees arch above
    for i in ((3, 2, 1, 0) if f < 4 else (3, 2, 1)):
        _sleg(cv, *plan(0, i), far=False)

    # abdomen (behind the thorax)
    cv.part(kl=0.32, kd=0.33)
    ac = T(18, 36)
    cv.ell(ac[0], ac[1], 11, 9, "chit")
    cv.part()
    for k, (x, y) in enumerate([(12, 28), (17, 27), (22, 28)]):
        b = T(x, y + 1)
        t = T(x - 1 - k * 0.3, y - 3)
        cv.seg(b, t, 1.0, "chit", 0.3)
    sp = T(8, 41)
    cv.part()
    cv.disc(sp[0], sp[1], 1.5, "chit")
    # hourglass
    hc = T(17, 36)
    cv.poly([(hc[0] - 3, hc[1] - 4), (hc[0] + 3, hc[1] - 4), (hc[0], hc[1])], "mag", detail=True)
    cv.poly([(hc[0], hc[1]), (hc[0] - 3, hc[1] + 4), (hc[0] + 3, hc[1] + 4)], "mag", detail=True)
    cv.line((hc[0] - 2, hc[1] + 4), (hc[0] + 2, hc[1] + 4), "magd", detail=True)
    cv.line((hc[0] - 2, hc[1] - 4), (hc[0] + 2, hc[1] - 4), "fx1", detail=True)
    # ridge stripes on the abdomen
    for k in (-7, 7):
        cv.line(T(17 + k, 31), T(17 + k * 1.1, 42), "chit", tone=3, detail=True)

    # thorax and head
    cv.part()
    tc = T(35, 41)
    cv.ell(tc[0], tc[1], 6, 4.5, "chit")
    cv.part()
    hc = T(43, 37)
    cv.ell(hc[0], hc[1], 5, 4.5, "chit")
    # crown spikes
    for b, t in (((40, 34), (37, 27)), ((43, 33), (43, 24)), ((46, 34), (50, 27))):
        cv.part()
        cv.seg(T(*b), T(*t), 1.2, "leg", 0.3)
        cv.px(*T(*t), "band")
    # eyes
    cv.part(sep=False)
    cv.line(T(39, 34), T(47, 34), "mag", detail=True)
    cv.px(*T(43, 34), "eyeg", detail=True)
    for x, y in ((46, 36), (47, 36), (46, 37), (47, 37), (44, 36), (48, 39), (45, 39), (43, 38)):
        cv.px(*T(x, y), "eye", detail=True)
    cv.px(*T(47, 36), "eyeg", detail=True)

    # fangs
    op = 2 if f in (4, 5, 7) else 0
    cv.part()
    cv.chain([T(44, 41), T(46 + op * 0.5, 44), T(45 + op, 47)], 0.8, "fang", 0.3)
    cv.part()
    cv.chain([T(42, 42), T(43, 45), T(42 - op * 0.5, 47 + op * 0.5)], 0.7, "fang", 0.3, far=True)


    # attacking foreleg in front of the head
    if f >= 4:
        _sleg(cv, *plan(0, 0), far=False, r0=1.5)

    # effects
    if f in (4, 5):
        d = T(43, 49)
        sparks(cv, [(d[0], d[1] + 1), (d[0], d[1] + 3 + (f - 4) * 2)], "ven")
        for side in (0, 1):
            r, k, ft = plan(side, 0)
            cv.px(ft[0], ft[1], "fx0", noout=True)
    if f == 6:
        cv.arc(26, 30, 25, 26, -60, 10, "fx2", noout=True)
    if f == 7:
        for side in (0, 1):
            r, k, ft = plan(side, 0)
            star(cv, int(ft[0]), int(ft[1]) - 1, 3, "fx0", "fx1")
        m = T(46, 46)
        burst(cv, (m[0] + 6, m[1] - 1), 5, "fx0", "fx1", "fx2", rays=6, ry=4)
        sparks(cv, [(m[0] + 12, m[1] - 6), (m[0] + 13, m[1] + 3), (m[0] + 4, m[1] - 8), (m[0] + 10, m[1] + 7)], "ven")
    if f == 8:
        sparks(cv, [(52, 60), (55, 59), (58, 60), (49, 60), (57, 55)], "fx2")
        sparks(cv, [(54, 60), (56, 60)], "ven")
    return cv


# ================================================================ 3. The Drowned Chief (ruins)
# A drowned pirate captain: teal skin, seaweed beard, a gold-trimmed tricorn, a long navy coat with
# ragged tails and a huge barnacled anchor on his shoulder. Attack: overhead anchor slam with a splash.
CHIEF_P = {
    "skin": R("a8e8cc", "62b29c", "3c7a6c", "1e3c3a"),
    "coat": R("5a78b0", "36497a", "232e52", "141a30"),
    "trim": R("ffe08a", "d0a040", "8a5a24"),
    "hat": R("4e4a66", "2e2c44", "1e1c2e", "100e1a"),
    "shirt": R("e8e0c8", "b4a88e", "786c5c"),
    "pants": R("6a5a58", "463a3c", "2e2428"),
    "boot": R("8a5a3a", "5a3826", "38221a"),
    "rust": R("c88a5e", "8a5640", "56342a", "2a1818"),
    "weed": R("8ad85e", "4c9a3c", "2c6230"),
    "barn": [hx("e6e2cc")],
    "eye": [hx("fff6a0")],
    "fx0": [hx("f2fffc")],
    "fx1": [hx("9ff0e6")],
    "fx2": [hx("46b8c8")],
    "fx3": [hx("2a6a8a")],
}


def anchor(cv, H, ang, L=21, mat="rust"):
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    pp = (-d[1], d[0])
    at = lambda k, s=0: (H[0] + d[0] * k + pp[0] * s, H[1] + d[1] * k + pp[1] * s)
    cv.part()
    # ring
    rc = at(-4)
    cv.disc(rc[0], rc[1], 2.2, mat)
    cv.px(rc[0], rc[1], mat, tone=3, detail=True)
    cv.part()
    cv.seg(at(-2), at(L), 1.4, mat, 1.6)
    # stock (cross bar) near the ring
    cv.part()
    cv.seg(at(1, -5), at(1, 5), 1.0, mat)
    cv.disc(*at(1, -5.5), 1.2, mat)
    cv.disc(*at(1, 5.5), 1.2, mat)
    # crown: two curved arms with flukes
    cv.part()
    for s in (-1, 1):
        pts = [at(L + 0.5, 0), at(L + 0.5, s * 3.5), at(L - 1.5, s * 6.5), at(L - 5, s * 8)]
        cv.chain(pts, 1.5, mat, 1.1)
        f0 = at(L - 5.5, s * 8.2)
        cv.poly([f0, at(L - 9, s * 7.5), at(L - 4, s * 10.5)], mat)
    cv.disc(*at(L + 0.5), 2, mat)
    # barnacles and weed
    for k in (6, 13, 19):
        cv.px(*at(k, 0.6 if k % 2 else -0.6), "barn", detail=True)
    cv.px(*at(L, -2), "barn", detail=True)
    cv.part(sep=False)
    cv.chain([at(10, 1.5), at(11, 3), at(13, 3.5)], 0.6, "weed")


def chief(f):
    cv = Cv(CHIEF_P)
    cx = 28
    if f < 4:
        ff, nf, bob = walk_feet(f, cx, 6)
        hip = (cx, 42 + bob)
        lean = 1
        swing = (-3, 0, 3, 0)[f]
        sway = (0, 1, 2, 1)[f]
        H = None
        ang = (-150, -148, -150, -152)[f]
    else:
        bob = {4: 1, 5: 1, 6: 0, 7: 3, 8: 3}[f]
        hip = (cx + {4: -2, 5: -2, 6: 0, 7: 1, 8: 1}[f], 42 + bob)
        lean = {4: -2, 5: -2, 6: 2, 7: 4, 8: 3}[f]
        sway = {4: 4, 5: 5, 6: 2, 7: -1, 8: 0}[f]
        ff = {4: (cx + 5, GROUND), 5: (cx + 5, GROUND), 6: (cx + 7, GROUND), 7: (cx + 8, GROUND), 8: (cx + 8, GROUND)}[f]
        nf = {4: (cx - 6, GROUND), 5: (cx - 6, GROUND), 6: (cx - 5, GROUND), 7: (cx - 7, GROUND), 8: (cx - 7, GROUND)}[f]
        swing = 0
    neck = (hip[0] + lean, hip[1] - 13)
    S = (neck[0] + 2, neck[1] + 1)
    FS = (neck[0] - 3, neck[1] + 1)
    head = (neck[0] + 1, neck[1] - 4)
    tr = 1 if f == 5 else 0
    if f < 4:
        H = (S[0] + 4, S[1] + 5)
    else:
        H, ang = {4: ((neck[0] + 1 + tr, neck[1] - 10), -162), 5: ((neck[0] + 1 + tr, neck[1] - 11), -166),
                  6: ((neck[0] + 5, neck[1] - 6), -42), 7: ((neck[0] + 6, neck[1] + 7), 38),
                  8: ((neck[0] + 5, neck[1] + 8), 45)}[f]
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))

    if f == 6:
        cv.arc(neck[0] + 4, neck[1] - 1, 21, 22, -175, -75, "fx2", noout=True)
    if f == 7:
        slash(cv, (neck[0] + 4, neck[1] - 1), 19, 24, -160, 30, "fx0", "fx1", "fx2")

    # -- coat tails behind
    cv.part()
    bl = (hip[0] - 10 - sway, 53 - sway * 0.8)
    br = (hip[0] + 2, 54)
    edge = tatter(bl, br, 3, 3, phase=f % 2, seed=11 + f % 2)
    cv.poly([(neck[0] - 3, neck[1] + 1), (neck[0] + 2, neck[1] + 1), (hip[0] + 3, hip[1] - 1)] + [br] + edge[::-1][::-1] + [bl] if False else
            [(neck[0] - 4, neck[1] + 1), (neck[0] + 2, neck[1] + 1), (hip[0] + 3, hip[1]), br] + edge[::-1] + [bl, (hip[0] - 6 - sway * 0.5, hip[1] - 2)], "coat", far=True)
    cv.px(bl[0] + 2, bl[1] - 1, "weed", detail=True)

    # -- anchor on the shoulder (walk / wind-up): behind the body
    if f <= 5:
        anchor(cv, H, ang)

    # -- far arm
    cv.part()
    FH = (FS[0] + swing, FS[1] + 11) if f < 4 else (H[0] - d[0] * 3, H[1] - d[1] * 3)
    el = ik(FS, FH, 6, 6, -1)
    cv.seg(FS, el, 1.5, "coat", 1.3, far=True)
    cv.seg(el, FH, 1.3, "coat", 1.1, far=True)
    cv.disc(FH[0], FH[1], 1.4, "skin", far=True)

    # -- far leg
    cv.part()
    leg(cv, (hip[0] - 1, hip[1] + 1), ff, 9.5, 9.5, ("pants", "boot", "boot"), r=(1.6, 1.4), boot_r=1.8, far=True)

    # -- body: shirt, coat front, belt
    cv.part()
    cv.poly([(neck[0] - 3, neck[1]), (neck[0] + 3, neck[1]), (hip[0] + 4, hip[1] - 1), (hip[0] + 4, hip[1] + 2), (hip[0] - 4, hip[1] + 2), (hip[0] - 4, hip[1] - 1)], "coat")
    cv.poly([(neck[0] + 0, neck[1] + 1), (neck[0] + 3, neck[1] + 1), (hip[0] + 4, hip[1] - 2), (hip[0] + 1, hip[1] - 2)], "shirt", detail=True)
    cv.line((neck[0] + 2, neck[1] + 3), (hip[0] + 3, hip[1] - 4), "skin", detail=True)
    cv.line((hip[0] - 4, hip[1] - 2), (hip[0] + 4, hip[1] - 2), "pants", tone=2, detail=True)
    cv.px(hip[0] + 2, hip[1] - 2, "trim", detail=True)
    cv.line((neck[0] - 1, neck[1] + 1), (hip[0] - 1, hip[1] + 1), "trim", tone=1, detail=True)

    # -- near leg + coat front flap
    cv.part()
    leg(cv, (hip[0] + 1, hip[1] + 1), nf, 9.5, 9.5, ("pants", "boot", "boot"), r=(1.6, 1.4), boot_r=1.8)
    cv.part()
    fl = (0, 1, 0, -1)[f] if f < 4 else -1
    cv.poly([(hip[0] - 1, hip[1] - 1), (hip[0] + 4, hip[1] - 1), (hip[0] + 4 + fl, hip[1] + 9), (hip[0] + 1 + fl, hip[1] + 8), (hip[0] - 2 + fl, hip[1] + 9)], "coat")
    cv.line((hip[0] + 4, hip[1]), (hip[0] + 4 + fl, hip[1] + 8), "trim", detail=True)

    # -- head: teal face, seaweed beard, tricorn
    cv.part()
    hx_, hy_ = head
    cv.ell(hx_, hy_, 4, 4.5, "skin")
    cv.poly([(hx_ + 1, hy_ + 1), (hx_ + 4, hy_ + 1), (hx_ + 4, hy_ + 3), (hx_ + 1, hy_ + 3)], "skin")
    cv.px(hx_ + 2, hy_ - 1, "eye", detail=True)
    cv.px(hx_ + 3, hy_ - 1, "eye", detail=True)
    cv.line((hx_ + 1, hy_ - 2), (hx_ + 3, hy_ - 2), "skin", tone=3, detail=True)
    cv.px(hx_ + 4, hy_, "skin", tone=0, detail=True)
    cv.part()
    sw = 1 if f % 2 else 0
    cv.poly([(hx_ - 1, hy_ + 4), (hx_ + 4, hy_ + 4), (hx_ + 3, hy_ + 8 + sw), (hx_ + 1, hy_ + 6), (hx_ - 1, hy_ + 8 - sw)], "weed")
    cv.px(hx_ + 4, hy_ + 2, "skin", tone=3)
    cv.part()
    cv.ell(hx_ - 0.5, hy_ - 4, 4, 2.5, "hat")
    cv.poly([(hx_ - 8, hy_ - 7), (hx_ - 5, hy_ - 3), (hx_ + 5, hy_ - 3), (hx_ + 8, hy_ - 6), (hx_ + 6, hy_ - 1), (hx_ - 6, hy_ - 1)], "hat")
    cv.path([(hx_ - 8, hy_ - 7), (hx_ - 5, hy_ - 3), (hx_ + 5, hy_ - 3), (hx_ + 8, hy_ - 6)], "trim", detail=True)
    cv.px(hx_, hy_ - 5, "barn", detail=True)
    cv.px(hx_ - 1, hy_ - 5, "barn", detail=True)
    cv.px(hx_, hy_ - 4, "hat", tone=3, detail=True)

    # -- epaulette
    cv.part()
    cv.ell(S[0], S[1], 2.5, 1.6, "trim")
    cv.line((S[0] - 2, S[1] + 2), (S[0] + 2, S[1] + 2), "trim", tone=2)

    if f >= 6:
        anchor(cv, H, ang)

    # -- near arm
    cv.part()
    el = ik(S, H, 6, 6.5, -1 if f < 6 else 1)
    cv.seg(S, el, 1.6, "coat", 1.4)
    cv.seg(el, H, 1.4, "coat", 1.2)
    cv.px(*lp(el, H, 0.8), "trim", detail=True)
    cv.part()
    cv.disc(H[0], H[1], 1.5, "skin")

    # -- effects
    if f in (4, 5):
        c = (H[0] + d[0] * 21, H[1] + d[1] * 21)
        drops = [(2, 4), (-2, 6), (1, 9)] if f == 4 else [(1, 6), (-1, 9), (3, 11)]
        sparks(cv, [(c[0] + a, c[1] + b) for a, b in drops], "fx1")
    if f == 7:
        c = (H[0] + d[0] * 21, GROUND - 1)
        burst(cv, (c[0], c[1] - 3), 6, "fx0", "fx1", "fx2", rays=7, ry=5)
        sparks(cv, [(c[0] - 9, 52), (c[0] - 7, 48), (c[0] + 3, 47), (c[0] - 3, 45), (c[0] - 11, 56)], "fx1")
    if f == 8:
        c = (H[0] + d[0] * 21, GROUND)
        sparks(cv, [(c[0] - 8, 60), (c[0] - 10, 57), (c[0] + 4, 58), (c[0] - 4, 54), (c[0] + 2, 52)], "fx2")
        cv.line((c[0] - 9, GROUND), (min(c[0] + 5, 61), GROUND), "fx2", noout=True)
    return cv


# ================================================================ 4. The Rime Tyrant (ice cave)
# A lean, hunched frost giant: blue skin, a shaggy pale fur mantle and leggings, a crown of ice spikes,
# tusks and long arms ending in three icicle claws. Attack: a raking double-claw swipe that leaves three
# frozen slash marks and a burst of ice shards.
YETI_P = {
    "skin": R("8ec8ff", "4f86d0", "2f5496", "18284e"),
    "fur": R("eef2fc", "b0b8d2", "727a9e", "3a3f60"),
    "hide": R("7c86a8", "545c80", "363c5a", "1c2036"),
    "ice": R("f0ffff", "92e6ff", "44a6dc", "1e4a78"),
    "tusk": R("fffbe8", "d6ccb0", "948a72"),
    "mouth": [hx("1a1030")],
    "eye": [hx("f4ffff")],
    "fx0": [hx("ffffff")],
    "fx1": [hx("b4f4ff")],
    "fx2": [hx("5ac4f0")],
    "fx3": [hx("2a6aa8")],
}


def _fur_edge(cv, pts, mat="fur", **kw):
    cv.poly(pts, mat, **kw)


def _claws(cv, H, ang, spread=22, L=5, far=False):
    for k in (-1, 0, 1):
        a = ang + k * spread
        cv.seg(H, polar(H, a, L + (1 if k == 0 else 0)), 0.9, "ice", 0.3, far=far)


def yeti(f):
    cv = Cv(YETI_P)
    cx = 30
    if f < 4:
        ff, nf, bob = walk_feet(f, cx, 6)
        hip = (cx, 41 + bob)
        lean = 4
        sw = (-1, 0, 1, 0)[f]
        mant = (0, 1, 0, 1)[f]
    else:
        bob = {4: -1, 5: -2, 6: 0, 7: 2, 8: 2}[f]
        hip = (cx + {4: -2, 5: -2, 6: 0, 7: 2, 8: 2}[f], 41 + bob)
        lean = {4: 1, 5: 1, 6: 4, 7: 7, 8: 6}[f]
        mant = {4: 1, 5: 2, 6: 0, 7: 1, 8: 0}[f]
        ff = {4: (cx + 5, GROUND), 5: (cx + 5, GROUND), 6: (cx + 6, GROUND), 7: (cx + 9, GROUND), 8: (cx + 9, GROUND)}[f]
        nf = {4: (cx - 6, GROUND), 5: (cx - 6, GROUND), 6: (cx - 5, GROUND), 7: (cx - 6, GROUND), 8: (cx - 6, GROUND)}[f]
        sw = 0
    neck = (hip[0] + lean, hip[1] - 15)
    S = (neck[0] - 1, neck[1] + 5)
    FS = (neck[0] - 4, neck[1] + 3)
    head = (neck[0] + 4, neck[1] - 4)
    roar = f in (4, 5, 7)
    tr = 1 if f == 5 else 0

    # hands
    if f < 4:
        NH = (S[0] + 2 + sw * 5, S[1] + 16)
        FH = (FS[0] + 1 - sw * 5, FS[1] + 16)
        nca, fca = 80 - sw * 15, 80 + sw * 15
    else:
        NH, nca = {4: ((S[0] + 4 + tr, S[1] - 14), -70), 5: ((S[0] + 4 + tr, S[1] - 15), -75),
                   6: ((S[0] + 8, S[1] - 12), -40), 7: ((S[0] + 14, S[1] + 10), 50), 8: ((S[0] + 10, S[1] + 16), 80)}[f]
        FH, fca = {4: ((FS[0] - 3 - tr, FS[1] - 13), -110), 5: ((FS[0] - 3, FS[1] - 14), -115),
                   6: ((FS[0] + 2, FS[1] - 14), -80), 7: ((FS[0] + 12, FS[1] + 4), 30), 8: ((FS[0] + 12, FS[1] + 12), 60)}[f]

    if f == 7:
        c = (S[0] + 2, S[1] - 2)
        for k, (r0, r1) in enumerate(((12, 14), (16, 18), (20, 22))):
            cv.arc(c[0], c[1], r0, r1, -60 + k * 6, 70, "fx1" if k != 1 else "fx0", noout=True)
            cv.arc(c[0], c[1], r0, r0 + 0.8, -30 + k * 6, 70, "fx2", noout=True)
    if f == 6:
        cv.arc(S[0] + 2, S[1] - 2, 20, 21, -120, -60, "fx2", noout=True)

    # -- far arm
    cv.part()
    el = ik(FS, FH, 9, 9, -1 if f < 6 else 1)
    cv.seg(FS, el, 1.8, "skin", 1.5, far=True)
    cv.seg(el, FH, 1.5, "skin", 1.8, far=True)
    cv.ell(el[0], el[1], 2, 2, "fur", far=True)
    _claws(cv, FH, fca, far=True)

    # -- far leg
    cv.part()
    leg(cv, (hip[0] - 1, hip[1] + 1), ff, 10, 10, ("skin", "skin", "fur"), r=(2.0, 1.5), boot_r=1.5, far=True, foot_len=4)
    cv.part()
    cv.ell(ff[0], ff[1] - 3, 2.5, 1.5, "fur", far=True)

    # -- torso: broad blue chest over a narrow waist, a pale fur ruff on the breast
    cv.part()
    cv.seg((hip[0], hip[1] - 1), lp(hip, neck, 0.6), 3.0, "skin", 3.5)
    cv.ell(neck[0] + 0.5, neck[1] + 5, 5, 6, "skin")
    cv.line((neck[0] + 1, neck[1] + 10), (neck[0] + 4, neck[1] + 9), "skin", tone=2, detail=True)
    cv.line((lp(hip, neck, 0.3)[0] + 1, lp(hip, neck, 0.3)[1]), (lp(hip, neck, 0.3)[0] + 3, lp(hip, neck, 0.3)[1] - 1), "skin", tone=2, detail=True)
    cv.part()
    ruff = [(neck[0] - 2, neck[1] - 1), (neck[0] + 5, neck[1] + 0), (neck[0] + 6, neck[1] + 4)]
    edge = tatter((neck[0] + 6, neck[1] + 4), (neck[0] - 2, neck[1] + 6), 3, 2.5, phase=f % 2, seed=21)
    cv.poly(ruff + edge + [(neck[0] - 2, neck[1] + 6)], "fur")
    # fur loincloth
    cv.part()
    lo = (1, 0, -1, 0)[f] if f < 4 else -1
    edge = tatter((hip[0] - 5, hip[1] + 5), (hip[0] + 5 + lo, hip[1] + 6), 3, 3, phase=f % 2, seed=5)
    cv.poly([(hip[0] - 5, hip[1] - 2), (hip[0] + 5, hip[1] - 2), (hip[0] + 5 + lo, hip[1] + 6)] + edge[::-1] + [(hip[0] - 5, hip[1] + 5)], "hide")

    # -- near leg
    cv.part()
    leg(cv, (hip[0] + 1, hip[1] + 1), nf, 10, 10, ("skin", "skin", "fur"), r=(2.0, 1.5), boot_r=1.5, foot_len=4)
    cv.part()
    cv.ell(nf[0], nf[1] - 3, 2.5, 1.5, "fur")
    for i in (0, 2, 4):
        cv.px(nf[0] + i, nf[1], "ice", detail=True)

    # -- fur mantle hump (behind the head)
    cv.part(kl=0.35)
    m = mant
    mpts = [(neck[0] - 8, neck[1] + 8 + m), (neck[0] - 7, neck[1] - 1), (neck[0] - 3, neck[1] - 4), (neck[0] + 2, neck[1] - 3), (neck[0] + 3, neck[1] + 2)]
    edge = tatter((neck[0] + 3, neck[1] + 2), (neck[0] - 8, neck[1] + 8 + m), 3, 3, phase=f % 2, seed=8)
    cv.poly(mpts + edge, "fur")
    for (a, b) in (((-6, 1), (-3, -2)), ((-3, 3), (0, 0)), ((-7, 5), (-5, 3))):
        cv.line((neck[0] + a[0], neck[1] + a[1]), (neck[0] + b[0], neck[1] + b[1]), "fur", tone=2, detail=True)

    # -- head: blue face with a jutting jaw, white eyes, tusks, crown of ice spikes
    cv.part()
    hx_, hy_ = head
    jaw = 1 if roar else 0
    cv.ell(hx_, hy_, 4, 4.5, "skin")
    cv.poly([(hx_ + 1, hy_ - 1), (hx_ + 6, hy_ + 0), (hx_ + 6, hy_ + 2), (hx_ + 2, hy_ + 3)], "skin")
    cv.poly([(hx_ - 1, hy_ + 3), (hx_ + 5, hy_ + 3 + jaw), (hx_ + 5, hy_ + 5 + jaw), (hx_, hy_ + 5)], "skin")
    cv.line((hx_ + 1, hy_ - 2), (hx_ + 5, hy_ - 2), "ice", tone=2, detail=True)
    cv.px(hx_ + 3, hy_ - 1, "eye", detail=True)
    cv.px(hx_ + 4, hy_ - 1, "eye", detail=True)
    cv.px(hx_ + 2, hy_ - 1, "fx2", detail=True)
    if roar:
        cv.line((hx_ + 2, hy_ + 3), (hx_ + 6, hy_ + 3), "mouth", detail=True)
        cv.px(hx_ + 5, hy_ + 2, "mouth", detail=True)
    else:
        cv.line((hx_ + 3, hy_ + 3), (hx_ + 5, hy_ + 3), "skin", tone=3, detail=True)
    cv.part()
    cv.seg((hx_ + 4, hy_ + 4 + jaw), (hx_ + 5, hy_ + 1), 0.7, "tusk", 0.3)
    # crown of ice spikes
    for (bx, by, tx, ty) in ((-3, -4, -7, -10), (-1, -5, -2, -13), (1, -5, 3, -12), (3, -4, 7, -8)):
        cv.part()
        cv.seg((hx_ + bx, hy_ + by), (hx_ + tx, hy_ + ty), 1.3, "ice", 0.3)
    cv.part()
    cv.seg((hx_ - 3, hy_ - 4), (hx_ + 3, hy_ - 4), 0.8, "ice")

    # -- near arm
    cv.part()
    el = ik(S, NH, 9, 9, -1 if f < 6 else 1)
    cv.seg(S, el, 2.0, "skin", 1.6)
    cv.seg(el, NH, 1.6, "skin", 2.0)
    cv.part()
    cv.ell(S[0], S[1] - 1, 2.5, 2, "fur")
    cv.part()
    cv.ell(el[0], el[1], 2, 2, "fur")
    _claws(cv, NH, nca)

    # -- effects
    if f in (4, 5):
        for H, a in ((NH, nca), (FH, fca)):
            t = polar(H, a, 7)
            star(cv, int(t[0]), int(t[1]), 2 + (f - 4), "fx0", "fx1")
        sparks(cv, [(hx_ + 6, hy_ - 4 - tr), (hx_ - 6, hy_ - 12), (hx_ + 8, hy_ - 9)], "fx1")
    if f == 7:
        for (x, y, h) in ((44, 61, 6), (49, 61, 9), (54, 61, 7), (58, 61, 4)):
            cv.part()
            cv.poly([(x - 1.5, y), (x + 1.5, y), (x + 0.5, y - h)], "ice")
        sparks(cv, [(40, 52), (60, 50), (47, 48), (56, 46)], "fx1")
    if f == 8:
        for (x, y, h) in ((47, 61, 4), (52, 61, 6), (56, 61, 3)):
            cv.part()
            cv.poly([(x - 1.5, y), (x + 1.5, y), (x + 0.5, y - h)], "ice")
        sparks(cv, [(44, 55), (59, 54), (50, 51)], "fx2")
    return cv


# ================================================================ 5. The Sand Pharaoh (pyramid)
# A slender mummy king: gold/lapis striped nemes headdress with lappets and a cobra, withered dark face
# with cyan eyes and a gold false beard, a broad jewelled collar, a linen kilt, trailing bandages and a
# tall striped crook. Attack: raises the crook, then thrusts it and blasts a burst of golden sand.
PHARAOH_P = {
    "band": R("f2e4c4", "c8b38c", "8a7658", "4a3c30"),
    "gold": R("ffe68e", "e0a838", "9a6420", "4a2c12"),
    "lapis": R("62a4f4", "2f5ebc", "1d367c", "101c40"),
    "skin": R("8a6248", "5c3e30", "3a261e", "1e1210"),
    "linen": R("fffaf0", "d8d0c0", "a09888"),
    "red": R("f06a4a", "c03a30", "7a2222"),
    "eye": [hx("aaf8ff")],
    "fx0": [hx("fffbe6")],
    "fx1": [hx("ffe070")],
    "fx2": [hx("e0a030")],
    "fx3": [hx("9a6020")],
}


def crook(cv, H, ang, below=12, above=20, hook=1):
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    pp = (-d[1], d[0])
    at = lambda k, s=0: (H[0] + d[0] * k + pp[0] * s, H[1] + d[1] * k + pp[1] * s)
    cv.part()
    cv.seg(at(-below), at(above), 0.9, "gold")
    # lapis bands along the shaft
    k = -below + 1
    while k < above - 1:
        cv.line(at(k, -1), at(k, 1), "lapis", detail=True)
        k += 3
    # the hook curls forward (towards +pp*hook side)
    cv.part()
    pts = [at(above), at(above + 3, hook * 1), at(above + 4, hook * 4), at(above + 2, hook * 6.5), at(above - 1, hook * 7)]
    cv.chain(pts, 1.1, "gold", 0.8)
    cv.disc(*at(above + 0.5), 1.2, "lapis")
    cv.px(*at(-below), "lapis", detail=True)


def pharaoh(f):
    cv = Cv(PHARAOH_P)
    cx = 29
    if f < 4:
        ff, nf, bob = walk_feet(f, cx, 5)
        hip = (cx, 42 + bob)
        lean = 1
        swing = (-3, 0, 3, 0)[f]
        trail = (0, 1, 2, 1)[f]
    else:
        bob = {4: -1, 5: -1, 6: 0, 7: 1, 8: 1}[f]
        hip = (cx + {4: -1, 5: -1, 6: 1, 7: 2, 8: 1}[f], 42 + bob)
        lean = {4: -1, 5: -1, 6: 2, 7: 3, 8: 2}[f]
        trail = {4: 3, 5: 4, 6: 2, 7: 0, 8: 1}[f]
        ff = {4: (cx + 4, GROUND), 5: (cx + 4, GROUND), 6: (cx + 6, GROUND), 7: (cx + 8, GROUND), 8: (cx + 7, GROUND)}[f]
        nf = {4: (cx - 4, GROUND), 5: (cx - 4, GROUND), 6: (cx - 5, GROUND), 7: (cx - 6, GROUND), 8: (cx - 5, GROUND)}[f]
        swing = 0
    neck = (hip[0] + lean, hip[1] - 14)
    S = (neck[0] + 2, neck[1] + 2)
    FS = (neck[0] - 2, neck[1] + 2)
    head = (neck[0] + 1, neck[1] - 5)
    tr = 1 if f == 5 else 0
    if f < 4:
        H = (S[0] + 5 + (0, 1, 0, -1)[f], S[1] + 7)
        ang, below, above, hook = -90, 12, 22, 1
    else:
        H, ang, below, above, hook = {4: ((neck[0] + 4 + tr, neck[1] - 5), -108, 8, 15, 1),
                                      5: ((neck[0] + 4 + tr, neck[1] - 5), -112, 8, 14, 1),
                                      6: ((neck[0] + 8, neck[1] + 1), -40, 7, 17, 1),
                                      7: ((neck[0] + 9, neck[1] + 4), -22, 7, 14, 1),
                                      8: ((neck[0] + 7, neck[1] + 7), 10, 9, 13, 1)}[f]
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    tip = (H[0] + d[0] * (above + 3), H[1] + d[1] * (above + 3))

    # -- sand swirl behind (wind-up)
    if f in (4, 5):
        c = (neck[0], neck[1] - 6)
        a0 = 0 if f == 4 else 40
        cv.arc(c[0], c[1], 13, 14, a0 - 200, a0 - 80, "fx2", noout=True)
        cv.arc(c[0], c[1], 9, 10, a0 - 20, a0 + 90, "fx3", noout=True)
        for i in range(6):
            p = polar(c, a0 + i * 60, 15 if i % 2 else 11)
            cv.px(p[0], p[1], "fx1", noout=True)

    # -- trailing bandage strips behind
    cv.part(shade=False)
    cv.chain([(neck[0] - 2, neck[1] + 4), (neck[0] - 6 - trail, neck[1] + 8), (neck[0] - 9 - trail * 1.5, neck[1] + 7 + (f % 2)), (neck[0] - 12 - trail * 2, neck[1] + 9)], 0.9, "band", 0.6)
    cv.chain([(hip[0] - 2, hip[1] + 3), (hip[0] - 6 - trail, hip[1] + 6), (hip[0] - 9 - trail, hip[1] + 5 + (f % 2))], 0.8, "band", 0.5)

    # -- nemes back flap (behind body)
    cv.part()
    hx_, hy_ = head
    cv.poly([(hx_ - 4, hy_ - 1), (hx_ + 0, hy_ - 1), (neck[0] - 1, neck[1] + 6), (neck[0] - 5, neck[1] + 6)], "gold")
    for k in range(0, 9, 2):
        cv.line((hx_ - 5, hy_ + k), (hx_ + 1, hy_ + k), "lapis", detail=True, inside=True)

    # -- far arm
    cv.part()
    if f < 4:
        FH = (FS[0] + swing, FS[1] + 11)
    elif f in (4, 5):
        FH = (FS[0] - 5 - tr, FS[1] - 6)
    else:
        FH = (FS[0] + 1, FS[1] + 10)
    el = ik(FS, FH, 6, 6, -1)
    cv.seg(FS, el, 1.1, "band", far=True)
    cv.seg(el, FH, 1.1, "band", far=True)
    cv.px(FH[0], FH[1], "gold", far=True)
    cv.px(*lp(el, FH, 0.7), "gold", far=True, detail=True)

    # -- far leg
    cv.part()
    leg(cv, (hip[0] - 1, hip[1] + 1), ff, 9.5, 9.5, ("band", "band", "band"), r=(1.4, 1.2), far=True)

    # -- torso
    cv.part()
    cv.seg((hip[0], hip[1] - 1), neck, 2.6, "band", 3.4)
    for k in (4, 7, 10):
        y = neck[1] + k
        cv.line((neck[0] - 2, y + 1), (neck[0] + 3, y - 1), "band", tone=2, detail=True)
    # kilt with gold belt and a striped front panel
    cv.part()
    cv.poly([(hip[0] - 4, hip[1] - 2), (hip[0] + 4, hip[1] - 2), (hip[0] + 6, hip[1] + 7), (hip[0] - 5, hip[1] + 6)], "linen")
    cv.line((hip[0] - 4, hip[1] - 2), (hip[0] + 4, hip[1] - 2), "gold", detail=True)
    cv.line((hip[0] - 4, hip[1] - 1), (hip[0] + 4, hip[1] - 1), "gold", tone=2, detail=True)
    cv.poly([(hip[0] + 1, hip[1]), (hip[0] + 3, hip[1]), (hip[0] + 4, hip[1] + 7), (hip[0] + 0, hip[1] + 7)], "gold", detail=True)
    cv.line((hip[0] + 1, hip[1] + 2), (hip[0] + 3, hip[1] + 2), "lapis", detail=True)
    cv.line((hip[0] + 1, hip[1] + 5), (hip[0] + 4, hip[1] + 5), "lapis", detail=True)

    # -- near leg
    cv.part()
    k = leg(cv, (hip[0] + 1, hip[1] + 1), nf, 9.5, 9.5, ("band", "band", "band"), r=(1.4, 1.2))
    cv.px(*lp(k, nf, 0.4), "band", tone=2, detail=True)

    # -- broad collar
    cv.part()
    cv.ell(neck[0] + 0.5, neck[1] + 1.5, 4.5, 2.8, "gold")
    cv.ell(neck[0] + 0.5, neck[1] + 2.2, 3.5, 1.6, "lapis", detail=True, inside=True)
    cv.line((neck[0] - 2, neck[1] + 3), (neck[0] + 3, neck[1] + 3), "red", detail=True, inside=True)

    # -- head: nemes first, then the withered face cut into its front
    cv.part()
    cv.ell(hx_ - 0.5, hy_ - 1.5, 4.5, 3.5, "gold", ymax=hy_ - 1)
    cv.poly([(hx_ - 5, hy_ - 2), (hx_ + 0, hy_ - 2), (hx_ + 1, hy_ + 1), (hx_ + 2, hy_ + 8), (hx_ - 2, hy_ + 8), (hx_ - 4, hy_ + 2)], "gold")
    for k in range(-5, 9, 2):
        cv.line((hx_ - 6, hy_ + k), (hx_ + 5, hy_ + k), "lapis", detail=True, inside=True)
    cv.line((hx_ - 4, hy_ - 2), (hx_ + 4, hy_ - 2), "gold", tone=0, detail=True, inside=True)
    cv.part()
    cv.poly([(hx_ + 1, hy_ - 1), (hx_ + 4, hy_ - 1), (hx_ + 4, hy_ + 3), (hx_ + 2, hy_ + 4), (hx_ + 1, hy_ + 3)], "skin")
    cv.px(hx_ + 3, hy_, "eye", detail=True)
    cv.px(hx_ + 2, hy_, "eye", detail=True)
    cv.px(hx_ + 4, hy_ + 1, "skin", tone=0, detail=True)
    cv.line((hx_ + 2, hy_ + 2), (hx_ + 3, hy_ + 2), "skin", tone=3, detail=True)
    # cobra on the brow
    cv.part()
    cv.seg((hx_ + 3, hy_ - 3), (hx_ + 4, hy_ - 6), 0.7, "gold")
    cv.px(hx_ + 4, hy_ - 6, "red")
    # false beard
    cv.part()
    cv.seg((hx_ + 3, hy_ + 3), (hx_ + 3.5, hy_ + 7), 0.9, "gold", 0.7)
    cv.px(hx_ + 3, hy_ + 5, "lapis", detail=True)

    # -- crook and near arm
    crook(cv, H, ang, below, above, hook)
    cv.part()
    el = ik(S, H, 6, 6.5, -1 if f < 6 else 1)
    cv.seg(S, el, 1.2, "band")
    cv.seg(el, H, 1.2, "band")
    cv.px(*lp(el, H, 0.6), "gold", detail=True)
    cv.part()
    cv.disc(H[0], H[1], 1.3, "band")

    # -- effects
    if f in (4, 5):
        star(cv, int(tip[0]) + 3, int(tip[1]) + 1, 2 + (f - 4), "fx0", "fx1")
        sparks(cv, [(hx_ + 3, hy_ - 1)], "fx0")
    if f == 6:
        sparks(cv, [(tip[0] + 3, tip[1] + 2), (tip[0] + 5, tip[1] - 1), (tip[0] + 1, tip[1] - 3)], "fx1")
    if f == 7:
        c = (min(tip[0] + 5, 50), tip[1] + 6)
        burst(cv, c, 7, "fx0", "fx1", "fx2", rays=8, rot=10)
        sparks(cv, [(c[0] - 10, c[1] + 6), (c[0] + 2, c[1] + 12), (c[0] - 4, c[1] - 11), (c[0] + 6, c[1] + 10)], "fx2")
    if f == 8:
        c = (52, tip[1] + 2)
        cv.arc(c[0], c[1], 5, 6, -150, 150, "fx2", noout=True)
        cv.arc(c[0], c[1], 6, 7, -60, 60, "fx3", noout=True)
        sparks(cv, [(c[0] - 6, c[1] - 5), (c[0] + 6, c[1] - 3), (c[0] + 2, c[1] + 7), (c[0] - 4, c[1] + 6), (c[0] + 7, c[1] + 4)], "fx1")
    return cv


# ================================================================ 6. The Cinder Lord (forge)
# An obsidian-armoured lord: spiked pauldrons over a narrow waist, molten cracks glowing through the
# plates, a great helm crowned with a flaming crest and a long forge hammer with a white-hot head held
# across the body. Attack: hammer raised overhead, then slammed down in an eruption of fire.
CINDER_P = {
    "obs": R("847c9c", "4e475f", "302b3c", "17141e"),
    "iron": R("a09ab0", "646074", "3c3848", "1c1a24"),
    "hot": R("fff0a0", "ffb040", "e05a1c", "7a2410"),
    "flame": R("ffe680", "ff9a2a", "d8401a", "6a1c10"),
    "lava": [hx("ffc23a")],
    "lavad": [hx("ff6a1a")],
    "eye": [hx("fff4b0")],
    "leath": R("8a5a40", "5c3a2a", "3a241c"),
    "fx0": [hx("fffbe0")],
    "fx1": [hx("ffd04a")],
    "fx2": [hx("ff7a24")],
    "fx3": [hx("b8301a")],
}


def forge_hammer(cv, H, ang, L=19):
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    pp = (-d[1], d[0])
    at = lambda k, s=0: (H[0] + d[0] * k + pp[0] * s, H[1] + d[1] * k + pp[1] * s)
    cv.part()
    cv.seg(at(-6), at(L), 0.9, "leath")
    for k in range(-5, L - 1, 3):
        cv.px(*at(k), "iron", detail=True)
    cv.disc(*at(-6.5), 1.2, "iron")
    cv.part()
    # head: a block across the haft, with a spike on the back side
    cv.poly([at(L - 2, -5.5), at(L + 5, -5.5), at(L + 5, 5.5), at(L - 2, 5.5)], "iron")
    cv.poly([at(L - 1, 5.5), at(L + 4, 5.5), at(L + 1.5, 9.5)], "iron")
    # white-hot striking face
    cv.line(at(L - 2, -5.5), at(L + 5, -5.5), "hot", tone=0, detail=True)
    cv.line(at(L - 2, -4.5), at(L + 5, -4.5), "hot", tone=1, detail=True)
    cv.line(at(L - 2, -3.5), at(L + 5, -3.5), "hot", tone=2, detail=True)
    cv.line(at(L, -1), at(L + 2, 2), "lavad", detail=True)
    cv.px(*at(L + 1, 0.5), "lava", detail=True)
    cv.line(at(L - 2, 3), at(L + 4, 3), "iron", tone=3, detail=True)


def cinder(f):
    cv = Cv(CINDER_P)
    cx = 29
    if f < 4:
        ff, nf, bob = walk_feet(f, cx, 6)
        hip = (cx, 42 + bob)
        lean = 1
    else:
        bob = {4: 1, 5: 1, 6: 0, 7: 3, 8: 3}[f]
        hip = (cx + {4: -2, 5: -2, 6: 0, 7: 1, 8: 1}[f], 42 + bob)
        lean = {4: -2, 5: -2, 6: 2, 7: 4, 8: 3}[f]
        ff = {4: (cx + 5, GROUND), 5: (cx + 5, GROUND), 6: (cx + 7, GROUND), 7: (cx + 8, GROUND), 8: (cx + 8, GROUND)}[f]
        nf = {4: (cx - 6, GROUND), 5: (cx - 6, GROUND), 6: (cx - 5, GROUND), 7: (cx - 7, GROUND), 8: (cx - 7, GROUND)}[f]
    neck = (hip[0] + lean, hip[1] - 14)
    S = (neck[0] + 2, neck[1] + 4)
    FS = (neck[0] - 3, neck[1] + 2)
    head = (neck[0] + 1, neck[1] - 4)
    tr = 1 if f == 5 else 0
    if f < 4:
        H = (S[0] + 4, S[1] + 8 + (0, -1, 0, -1)[f])
        ang = -58 + (0, 2, 0, -2)[f]
        FH = (H[0] - 4 * math.cos(math.radians(ang)), H[1] - 4 * math.sin(math.radians(ang)))
    else:
        H, ang = {4: ((neck[0] + 1 + tr, neck[1] - 6), -150), 5: ((neck[0] + 1 + tr, neck[1] - 7), -154),
                  6: ((neck[0] + 4, neck[1] - 4), -50), 7: ((neck[0] + 5, neck[1] + 10), 32),
                  8: ((neck[0] + 6, neck[1] + 11), 38)}[f]
        FH = (H[0] - 4 * math.cos(math.radians(ang)), H[1] - 4 * math.sin(math.radians(ang)))
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    hd = (H[0] + d[0] * 20, H[1] + d[1] * 20)

    if f == 6:
        cv.arc(neck[0] + 2, neck[1] + 2, 22, 23, -170, -70, "fx3", noout=True)
    if f == 7:
        slash(cv, (neck[0] + 3, neck[1] + 2), 19, 24, -165, 25, "fx0", "fx1", "fx2")
    if f in (4, 5):
        forge_hammer(cv, H, ang)

    # -- far arm
    cv.part()
    el = ik(FS, FH, 6, 6.5, -1 if f < 6 else 1)
    cv.seg(FS, el, 1.5, "obs", 1.3, far=True)
    cv.seg(el, FH, 1.3, "obs", 1.5, far=True)
    cv.disc(FH[0], FH[1], 1.6, "obs", far=True)

    # -- far leg
    cv.part()
    k = leg(cv, (hip[0] - 1, hip[1] + 1), ff, 9.5, 9.5, ("obs", "obs", "obs"), r=(1.8, 1.5), boot_r=1.9, far=True)
    cv.px(k[0], k[1], "lavad", detail=True)

    # -- torso: broad chest, narrow waist, faulds
    cv.part()
    cv.poly([(neck[0] - 5, neck[1] + 1), (neck[0] + 5, neck[1] + 1), (neck[0] + 4, neck[1] + 8), (hip[0] + 3, hip[1] - 2),
             (hip[0] - 3, hip[1] - 2), (neck[0] - 4, neck[1] + 8)], "obs")
    # molten cracks and a glowing core
    cv.path([(neck[0] + 1, neck[1] + 3), (neck[0] + 2, neck[1] + 5), (neck[0] + 1, neck[1] + 7), (neck[0] + 2, neck[1] + 9), (hip[0] + 1, hip[1] - 3)], "lavad", detail=True)
    cv.px(neck[0] + 2, neck[1] + 5, "lava", detail=True)
    cv.px(neck[0] + 1, neck[1] + 5, "lava", detail=True)
    cv.part()
    cv.poly([(hip[0] - 4, hip[1] - 2), (hip[0] + 4, hip[1] - 2), (hip[0] + 6, hip[1] + 5), (hip[0] + 1, hip[1] + 6), (hip[0] - 5, hip[1] + 5)], "obs")
    cv.line((hip[0] - 4, hip[1] + 1), (hip[0] + 5, hip[1] + 1), "obs", tone=3, detail=True)
    cv.px(hip[0] + 2, hip[1] + 3, "lavad", detail=True)

    # -- near leg
    cv.part()
    k = leg(cv, (hip[0] + 1, hip[1] + 1), nf, 9.5, 9.5, ("obs", "obs", "obs"), r=(1.8, 1.5), boot_r=1.9)
    cv.part()
    cv.seg(k, (k[0] + 3, k[1] - 1), 1.0, "obs", 0.3)
    cv.px(k[0], k[1], "lava", detail=True)

    # -- flaming crest (rises from the helm and streams back)
    cv.part(kl=0.4, kd=0.3)
    hx_, hy_ = head
    fl = [(2, 4, 3), (4, 2, 5), (3, 5, 2), (5, 3, 4)][f % 4]
    big = 3 if f in (4, 5, 7) else 0
    back = -2 if f in (6, 7) else (2 if f in (4, 5) else 0)
    cv.poly([(hx_ + 3, hy_ - 4), (hx_ + 3 - back, hy_ - 10 - fl[0] - big), (hx_ + 0, hy_ - 7), (hx_ - 2 - back, hy_ - 14 - fl[1] - big),
             (hx_ - 3, hy_ - 7), (hx_ - 7 - back - big, hy_ - 12 - fl[2]), (hx_ - 6, hy_ - 5), (hx_ - 11 - back - big, hy_ - 5 - fl[0] // 2),
             (hx_ - 6, hy_ - 2), (hx_ - 10 - big, hy_ + 1), (hx_ - 4, hy_ + 0)], "flame")
    cv.poly([(hx_ + 1, hy_ - 4), (hx_ - 1 - back, hy_ - 10 - fl[1] // 2), (hx_ - 4, hy_ - 4)], "fx1", detail=True)
    cv.px(hx_ - 1, hy_ - 6, "fx0", detail=True)

    # -- helm
    cv.part()
    cv.poly([(hx_ - 4, hy_ - 4), (hx_ + 3, hy_ - 5), (hx_ + 5, hy_ - 2), (hx_ + 5, hy_ + 3), (hx_ + 2, hy_ + 5), (hx_ - 4, hy_ + 4)], "obs")
    cv.line((hx_ + 0, hy_ - 1), (hx_ + 5, hy_ - 1), "obs", tone=3, detail=True)
    cv.px(hx_ + 4, hy_ - 1, "eye", detail=True)
    cv.px(hx_ + 3, hy_ - 1, "lava", detail=True)
    cv.line((hx_ + 3, hy_ + 1), (hx_ + 3, hy_ + 3), "lavad", detail=True)
    cv.line((hx_ + 1, hy_ + 2), (hx_ + 1, hy_ + 3), "obs", tone=3, detail=True)
    # horns of the helm sweeping forward
    cv.part()
    cv.chain([(hx_ - 2, hy_ - 4), (hx_ + 1, hy_ - 7), (hx_ + 5, hy_ - 8)], 1.2, "iron", 0.4)

    # -- near pauldron, spiked
    cv.part()
    cv.poly([(S[0] - 4, S[1]), (S[0] - 1, S[1] - 3), (S[0] + 3, S[1] - 3), (S[0] + 5, S[1] + 1), (S[0] + 3, S[1] + 3), (S[0] - 3, S[1] + 3)], "obs")
    cv.line((S[0] - 3, S[1] + 2), (S[0] + 4, S[1] + 1), "lavad", detail=True)
    for b, t in (((S[0] - 3, S[1] - 1), (S[0] - 8, S[1] - 4)), ((S[0] + 4, S[1] + 0), (S[0] + 8, S[1] - 2))):
        cv.part()
        cv.seg(b, t, 1.2, "iron", 0.3)

    if f not in (4, 5):
        forge_hammer(cv, H, ang)

    # -- near arm
    cv.part()
    el = ik(S, H, 6.5, 6.5, -1 if f < 6 else 1)
    cv.seg(S, el, 1.6, "obs", 1.4)
    cv.seg(el, H, 1.4, "obs", 1.6)
    cv.px(el[0], el[1], "lavad", detail=True)
    cv.part()
    cv.disc(H[0], H[1], 1.7, "obs")

    # -- effects
    if f in (4, 5):
        sparks(cv, [(hd[0] + a, hd[1] + b) for a, b in ([(3, -5), (-4, -3), (6, 0), (-1, -7)] if f == 4 else [(4, -6), (-3, -5), (5, 2), (1, -8)])], "fx1")
    if f == 7:
        c = (min(hd[0] + 2, 54), GROUND - 2)
        cv.part()
        for (x, h) in ((-6, 8), (-2, 13), (2, 10), (5, 6)):
            cv.poly([(c[0] + x - 2, GROUND), (c[0] + x + 2, GROUND), (c[0] + x + 0.5, GROUND - h)], "flame")
        burst(cv, (c[0], c[1] - 2), 5, "fx0", "fx1", "fx2", rays=6)
        sparks(cv, [(c[0] - 9, 46), (c[0] + 5, 42), (c[0] - 4, 40), (c[0] + 8, 50)], "fx1")
    if f == 8:
        c = (min(hd[0] + 2, 54), GROUND)
        cv.line((c[0] - 8, GROUND), (min(c[0] + 6, 61), GROUND), "lavad", noout=True)
        cv.part()
        for (x, h) in ((-4, 4), (0, 6), (3, 3)):
            cv.poly([(c[0] + x - 1.5, GROUND - 1), (c[0] + x + 1.5, GROUND - 1), (c[0] + x, GROUND - 1 - h)], "flame")
        sparks(cv, [(c[0] - 7, 50), (c[0] + 4, 47), (c[0] - 2, 44)], "fx2")
    return cv


# ================================================================ 7. The Mycelium Mother (fungal)
# A gaunt fungal witch: a bent, pointed purple mushroom cap with pale spots, a long grey-green face with
# glowing eyes, mycelium hair, a ragged moss robe whose hem splits into crawling roots, and a gnarled
# staff crowned with glowing toadstools. Attack: thrusts the staff and bursts a cloud of spores.
MYCO_P = {
    "cap": R("d29cf0", "9054c0", "5c3482", "2c1a44"),
    "spot": R("fff0ff", "e2c4f4", "b08ad0"),
    "gill": R("eadcc0", "bca88c", "7e6c58"),
    "skin": R("f2ecf4", "c4b8cc", "84789a", "3a3048"),
    "robe": R("8a9a52", "56663a", "364226", "1c2414"),
    "root": R("b08260", "785438", "4c3424", "261a12"),
    "wood": R("9a7458", "644830", "3e2c1e"),
    "hair": R("eef0e0", "c0c4b0", "84887a"),
    "glow": [hx("e4ff7a")],
    "glow2": [hx("9cff7a")],
    "eye": [hx("eaff8a")],
    "fx0": [hx("f8ffd8")],
    "fx1": [hx("d4ff6a")],
    "fx2": [hx("8adc5a")],
    "fx3": [hx("4a9a50")],
}


def myco_staff(cv, H, ang, below=13, above=16, glow=False):
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    pp = (-d[1], d[0])
    at = lambda k, s=0: (H[0] + d[0] * k + pp[0] * s, H[1] + d[1] * k + pp[1] * s)
    cv.part()
    cv.chain([at(-below), at(-below / 2, 0.6), at(0), at(above / 2, -0.7), at(above)], 1.0, "wood", 0.9)
    cv.chain([at(above - 2), at(above + 1, 2.5), at(above + 3, 2)], 0.6, "wood")
    cv.chain([at(above - 1), at(above + 2, -2)], 0.6, "wood")
    # glowing toadstools on the top
    for k, s, r in ((above + 3, 2.4, 2.2), (above + 2, -2.5, 1.7), (above + 0.5, 0.5, 1.4)):
        cv.part()
        c = at(k, s)
        cv.ell(c[0], c[1], r + 0.5, r * 0.75, "cap")
        cv.px(c[0], c[1] - 1, "glow" if glow else "spot", detail=True)
    cv.px(*at(above + 4.5, 2.4), "glow2", noout=True)


def myco(f):
    cv = Cv(MYCO_P)
    cx = 30
    if f < 4:
        bob = (0, -1, 0, -1)[f]
        hip = (cx, 43 + bob)
        lean = 2
        sway = (0, 1, 2, 1)[f]
        swing = (-2, 0, 2, 0)[f]
    else:
        bob = {4: -1, 5: -2, 6: 0, 7: 1, 8: 1}[f]
        hip = (cx + {4: -1, 5: -1, 6: 1, 7: 2, 8: 1}[f], 43 + bob)
        lean = {4: 0, 5: 0, 6: 3, 7: 4, 8: 3}[f]
        sway = {4: 3, 5: 4, 6: 1, 7: -1, 8: 0}[f]
        swing = 0
    neck = (hip[0] + lean, hip[1] - 15)
    S = (neck[0] + 1, neck[1] + 4)
    FS = (neck[0] - 2, neck[1] + 3)
    head = (neck[0] + 1, neck[1] - 7)
    tr = 1 if f == 5 else 0
    if f < 4:
        H = (S[0] + 7, S[1] + 4 + (0, -1, 0, -1)[f])
        ang, below, above = -84 + (0, 2, 0, -2)[f], 15, 15
    else:
        H, ang, below, above = {4: ((neck[0] + 4 + tr, neck[1] - 2), -100, 8, 11),
                                5: ((neck[0] + 4 + tr, neck[1] - 3), -104, 8, 11),
                                6: ((neck[0] + 8, neck[1] + 0), -45, 8, 14),
                                7: ((neck[0] + 9, neck[1] + 3), -20, 8, 11),
                                8: ((neck[0] + 8, neck[1] + 6), -5, 9, 12)}[f]
    d = (math.cos(math.radians(ang)), math.sin(math.radians(ang)))
    top = (H[0] + d[0] * (above + 3), H[1] + d[1] * (above + 3))

    # -- spore swirl behind (wind-up)
    if f in (4, 5):
        c = top
        a0 = 0 if f == 4 else 50
        cv.arc(c[0], c[1], 7, 8, a0, a0 + 120, "fx3", noout=True)
        cv.arc(c[0], c[1], 7, 8, a0 + 180, a0 + 300, "fx3", noout=True)

    # -- mycelium hair (behind)
    cv.part(shade=False)
    hx_, hy_ = head
    for k in range(3):
        x0 = hx_ - 2 - k * 2
        wob = ((f + k) % 2)
        cv.path([(x0, hy_ - 1), (x0 - 1, hy_ + 4), (x0 - 1 - wob, hy_ + 8 + k), (x0 - 2 - wob, hy_ + 11 + k)], "hair")

    # -- roots: the hem splits into crawling roots that step like legs
    cv.part()
    roots_far = [((hip[0] - 2, 52), (hip[0] - 7 - (2 if f in (0, 3) else 0), GROUND)), ((hip[0] + 1, 52), (hip[0] + 4 + (3 if f in (1, 2) else 0), GROUND))]
    for a, b in roots_far:
        m = lp(a, b, 0.5)
        cv.chain([a, (m[0], m[1] - 1), b], 1.5, "root", 0.5, far=True)

    # -- far arm (thin, clawed)
    cv.part()
    if f < 4:
        FH = (FS[0] + swing - 1, FS[1] + 12)
    elif f in (4, 5):
        FH = (FS[0] - 6, FS[1] - 4 - tr)
    else:
        FH = (FS[0] - 4, FS[1] + 8)
    el = ik(FS, FH, 6.5, 6.5, -1)
    cv.seg(FS, el, 1.3, "robe", 1.1, far=True)
    cv.seg(el, FH, 0.9, "skin", far=True)
    for a in (-30, 20, 70):
        cv.line(FH, polar(FH, 90 + a + (180 if f in (4, 5) else 0) * 0, 2.5), "skin", far=True)

    # -- robe: narrow at the shoulders, flaring to a ragged hem
    cv.part(kl=0.3, kd=0.4)
    hem_l = (hip[0] - 9 - sway, 56)
    hem_r = (hip[0] + 7 - sway * 0.3, 57)
    edge = tatter(hem_r, hem_l, 4, 3, phase=f % 2, seed=31 + f % 2)
    cv.poly([(neck[0] - 3, neck[1] - 1), (neck[0] + 3, neck[1] - 1), (hip[0] + 4, hip[1] - 2), hem_r] + edge + [hem_l, (hip[0] - 4, hip[1] - 2)], "robe")
    cv.line((neck[0] + 1, neck[1] + 2), (hip[0] + 2, 55), "robe", tone=2, detail=True)
    cv.line((hip[0] - 3, hip[1]), (hem_l[0] + 3, hem_l[1] - 1), "robe", tone=2, detail=True)
    # glowing fungus patches on the robe
    for x, y in ((hip[0] - 3, hip[1] + 4), (hip[0] + 3, hip[1] + 8), (hip[0] - 6, hip[1] + 10)):
        cv.px(x, y, "glow2", detail=True)
    cv.part()
    cv.line((hip[0] - 4, hip[1] - 2), (hip[0] + 4, hip[1] - 2), "root", tone=1)

    # -- near roots
    cv.part()
    ph = f % 4 if f < 4 else 0
    roots = [((hip[0] - 4, 55), (hip[0] - 12 + (0, 1, 2, 1)[ph], GROUND)), ((hip[0] + 4, 55), (hip[0] + 10 - (0, 2, 3, 2)[ph], GROUND)),
             ((hip[0], 56), (hip[0] + 2 + (2, 0, -2, 0)[ph], GROUND))]
    for a, b in roots:
        m = lp(a, b, 0.5)
        cv.chain([a, (m[0], m[1] - 1), b], 1.6, "root", 0.5)
        cv.px(b[0] + (1 if b[0] > a[0] else -1), b[1], "root")

    # -- face: long and gaunt, the upper half in the cap's shadow, two glowing eyes
    cv.part()
    fy_ = hy_ + 2
    fx_ = hx_ + 1
    cv.poly([(fx_ - 2, fy_ - 1), (fx_ + 3, fy_ - 1), (fx_ + 4, fy_ + 3), (fx_ + 2, fy_ + 7), (fx_ - 1, fy_ + 6), (fx_ - 2, fy_ + 3)], "skin")
    cv.seg((fx_ + 3, fy_ + 1), (fx_ + 6, fy_ + 4), 0.6, "skin")
    cv.line((fx_ - 2, fy_), (fx_ + 4, fy_), "skin", tone=3, detail=True)
    cv.px(fx_ + 1, fy_ + 1, "eye", detail=True)
    cv.px(fx_ + 3, fy_ + 1, "eye", detail=True)
    cv.px(fx_ + 2, fy_ + 1, "glow2", detail=True)
    cv.line((fx_ + 1, fy_ + 5), (fx_ + 3, fy_ + 5), "skin", tone=3, detail=True)

    # -- the cap: a wide brim with gills and a bent, pointed top
    cv.part(kl=0.35, kd=0.3)
    droop = 1 if f % 2 else 0
    tipx = hx_ - 8 - (2 if f in (4, 5) else 0) + (3 if f in (6, 7) else 0)
    cv.poly([(hx_ - 11, hy_ + 2 + droop), (hx_ - 9, hy_ - 2), (hx_ - 5, hy_ - 6), (tipx + 1, hy_ - 11), (tipx - 1, hy_ - 15),
             (tipx + 5, hy_ - 13), (hx_ + 3, hy_ - 7), (hx_ + 8, hy_ - 4), (hx_ + 11, hy_ + 1 + droop), (hx_ + 7, hy_ - 1), (hx_ - 7, hy_ - 1)], "cap")
    cv.line((hx_ - 9, hy_ + droop), (hx_ + 9, hy_), "gill", detail=True, inside=True)
    cv.line((hx_ - 6, hy_ - 1), (hx_ + 6, hy_ - 1), "gill", tone=2, detail=True, inside=True)
    for x, y in ((hx_ - 4, hy_ - 5), (hx_ + 1, hy_ - 4), (hx_ - 1, hy_ - 8), (hx_ + 5, hy_ - 3), (hx_ - 8, hy_ - 2), (hx_ + 8, hy_ - 1)):
        cv.px(x, y, "spot", tone=1, detail=True)
        cv.px(x + 1, y, "spot", tone=0, detail=True)
    cv.px(tipx + 1, hy_ - 14, "spot", detail=True)

    # -- staff and near arm
    myco_staff(cv, H, ang, below, above, glow=f >= 4)
    cv.part()
    el = ik(S, H, 6.5, 6.5, -1 if f < 6 else 1)
    cv.seg(S, el, 1.4, "robe", 1.2)
    cv.seg(el, H, 0.9, "skin")
    cv.part()
    cv.disc(H[0], H[1], 1.2, "skin")

    # -- floating spores (always), effects
    rnd = random.Random(70 + f)
    for i in range(3 if f < 4 else 5):
        x = rnd.randint(8, 56)
        y = rnd.randint(14, 50)
        if cv.m[y][x] is None:
            cv.px(x, y, "glow" if i % 2 else "glow2", noout=True)
    if f in (4, 5):
        star(cv, int(top[0]), int(top[1]), 2 + (f - 4), "fx0", "fx1")
    if f == 6:
        sparks(cv, [(top[0] + 3, top[1]), (top[0] + 5, top[1] + 3), (top[0] + 2, top[1] - 3)], "fx1")
    if f == 7:
        c = (min(top[0] + 5, 48), top[1] + 7)
        for (dx, dy, r) in ((0, 0, 5), (5, 5, 4), (-3, 7, 3.5), (6, -3, 3), (-1, -5, 3)):
            cv.part(shade=False)
            cv.ell(c[0] + dx, c[1] + dy, r, r * 0.85, "fx2", noout=False)
        for (dx, dy, r) in ((0, 0, 3), (5, 5, 2), (6, -3, 1.5)):
            cv.ell(c[0] + dx - 1, c[1] + dy - 1, r, r * 0.8, "fx1", noout=True)
        star(cv, int(c[0]) - 1, int(c[1]) - 1, 3, "fx0", "fx1")
        sparks(cv, [(c[0] + 10, c[1] - 8), (c[0] - 8, c[1] - 6), (c[0] + 9, c[1] + 10), (c[0] - 7, c[1] + 11)], "fx1")
    if f == 8:
        c = (min(top[0] + 8, 52), top[1] + 8)
        for (dx, dy, r) in ((0, 0, 3), (5, 4, 2.5), (-3, 5, 2)):
            cv.part(shade=False)
            cv.ell(c[0] + dx, c[1] + dy, r, r, "fx3", noout=True)
        sparks(cv, [(c[0] + 8, c[1] - 5), (c[0] - 6, c[1] - 4), (c[0] + 6, c[1] + 9), (c[0] - 5, c[1] + 9), (c[0] + 1, c[1] - 7)], "fx1")
    return cv


# ================================================================ 8. The Brass Colossus (clockwork)
# A tall brass automaton on thin piston legs: a riveted boiler chest with a glowing furnace grate, a small
# domed head with a cyan lens, a smokestack venting steam, a pincer hand and a long arm cannon.
# Attack: the cannon charges, then fires a blast with recoil and smoke.
ENGINE_P = {
    "brass": R("ffe48e", "d49c3e", "8c5a24", "44280e"),
    "copper": R("f09062", "b0522e", "6a2c1a", "341410"),
    "iron": R("8a8898", "56546a", "36344a", "1a1824"),
    "furn": R("fff2a8", "ffa83a", "d0501c"),
    "eye": [hx("9ffcff")],
    "rivet": [hx("fff4c8")],
    "steam": R("f4f6fc", "c4cad8", "8890a8"),
    "fx0": [hx("ffffff")],
    "fx1": [hx("fff09a")],
    "fx2": [hx("ffa040")],
    "fx3": [hx("c4501c")],
}


def _puff(cv, x, y, r):
    cv.part()
    cv.disc(x, y, r, "steam")


def engine(f):
    cv = Cv(ENGINE_P)
    cx = 27
    if f < 4:
        ff, nf, bob = walk_feet(f, cx, 6)
        hip = (cx, 40 + bob)
        lean = 1
        swing = (-2, 0, 2, 0)[f]
    else:
        bob = {4: 1, 5: 1, 6: 0, 7: 1, 8: 0}[f]
        hip = (cx + {4: -1, 5: -1, 6: 0, 7: -2, 8: -1}[f], 40 + bob)
        lean = {4: 0, 5: 0, 6: 1, 7: -2, 8: -1}[f]
        ff = {4: (cx + 6, GROUND), 5: (cx + 6, GROUND), 6: (cx + 6, GROUND), 7: (cx + 5, GROUND), 8: (cx + 6, GROUND)}[f]
        nf = {4: (cx - 6, GROUND), 5: (cx - 6, GROUND), 6: (cx - 6, GROUND), 7: (cx - 7, GROUND), 8: (cx - 6, GROUND)}[f]
        swing = 0
    neck = (hip[0] + lean, hip[1] - 15)
    S = (neck[0] + 3, neck[1] + 3)
    FS = (neck[0] - 3, neck[1] + 4)
    tr = 1 if f == 5 else 0
    # cannon aim (degrees) and elbow
    aim = {0: 8, 1: 6, 2: 8, 3: 10, 4: -24, 5: -26, 6: -6, 7: -4, 8: -20}[f]
    E = (S[0] + 3, S[1] + 9) if f < 4 else (S[0] + 4, S[1] + 7)
    if f == 7:
        E = (E[0] - 1, E[1])
    d = (math.cos(math.radians(aim)), math.sin(math.radians(aim)))
    muzzle = (E[0] + d[0] * 15, E[1] + d[1] * 15)

    # -- steam from the stack (behind)
    st = (neck[0] - 5, neck[1] - 4)
    k = f % 2
    puffs = [(st[0] - 1 - k, st[1] - 4, 1.5), (st[0] - 4 - k, st[1] - 7 + k, 2), (st[0] - 8 - k, st[1] - 9, 1.5)]
    if f in (4, 5, 8):
        puffs += [(st[0] + 1, st[1] - 8, 2), (st[0] - 9, st[1] - 4, 2), (st[0] - 4, st[1] - 12, 1.5)]
    for x, y, r in puffs:
        _puff(cv, x, y, r)

    # -- far arm with pincer
    cv.part()
    FH = (FS[0] + swing + 1, FS[1] + 11) if f < 4 else (FS[0] - 3, FS[1] + 9)
    el = ik(FS, FH, 6, 6, -1)
    cv.seg(FS, el, 1.2, "iron", far=True)
    cv.seg(el, FH, 1.2, "brass", far=True)
    cv.disc(el[0], el[1], 1.4, "copper", far=True)
    cv.line(FH, (FH[0] + 2, FH[1] + 3), "iron", far=True)
    cv.line(FH, (FH[0] - 1, FH[1] + 3), "iron", far=True)

    # -- far leg (piston)
    cv.part()
    k = leg(cv, (hip[0] - 2, hip[1] + 1), ff, 10.5, 10.5, ("brass", "iron", "brass"), r=(1.6, 1.2), far=True, foot_len=4)
    cv.disc(k[0], k[1], 1.6, "copper", far=True)

    # -- smokestack
    cv.part()
    cv.seg((neck[0] - 4, neck[1] + 4), st, 1.4, "iron", 1.4)
    cv.seg((st[0] - 0.5, st[1]), (st[0] + 0.5, st[1]), 2.2, "copper")

    # -- pelvis block
    cv.part()
    cv.poly([(hip[0] - 4, hip[1] - 3), (hip[0] + 4, hip[1] - 3), (hip[0] + 3, hip[1] + 2), (hip[0] - 3, hip[1] + 2)], "iron")
    cv.px(hip[0], hip[1] - 1, "rivet", detail=True)

    # -- near leg
    cv.part()
    k = leg(cv, (hip[0] + 2, hip[1] + 1), nf, 10.5, 10.5, ("brass", "iron", "brass"), r=(1.6, 1.2), foot_len=4)
    cv.part()
    cv.disc(k[0], k[1], 1.7, "copper")
    cv.px(k[0], k[1], "rivet", detail=True)
    # piston rod alongside the shin
    cv.part(sep=False)
    cv.line((k[0] + 2, k[1] + 1), (nf[0] + 2, nf[1] - 3), "brass", tone=0)

    # -- cannon arm's upper arm comes out from behind the boiler
    cv.part()
    cv.seg(S, E, 1.6, "iron")
    cv.part()
    cv.disc(E[0], E[1], 1.8, "copper")

    # -- boiler chest
    cv.part(kl=0.3, kd=0.35)
    bc = (neck[0], neck[1] + 6)
    cv.ell(bc[0], bc[1], 6, 7.5, "brass")
    cv.line((bc[0] - 6, bc[1] - 3), (bc[0] + 6, bc[1] - 3), "brass", tone=3, detail=True, inside=True)
    cv.line((bc[0] - 6, bc[1] + 4), (bc[0] + 6, bc[1] + 4), "brass", tone=3, detail=True, inside=True)
    # furnace grate: glowing coals behind bars
    fl = f in (4, 5, 7)
    cv.poly([(bc[0] - 1, bc[1] - 3), (bc[0] + 5, bc[1] - 3), (bc[0] + 5, bc[1] + 2), (bc[0] - 1, bc[1] + 2)], "iron", tone=3, detail=True)
    cv.poly([(bc[0] + 0, bc[1] - 2), (bc[0] + 4, bc[1] - 2), (bc[0] + 4, bc[1] + 1), (bc[0] + 0, bc[1] + 1)], "furn", tone=1, detail=True)
    cv.line((bc[0] + 0, bc[1] + 1), (bc[0] + 4, bc[1] + 1), "furn", tone=0 if fl else 2, detail=True)
    cv.px(bc[0] + 2, bc[1], "furn", tone=0, detail=True)
    for x in (bc[0] + 1, bc[0] + 3):
        cv.line((x, bc[1] - 2), (x, bc[1] + 1), "iron", tone=3, detail=True)
    for x, y in ((bc[0] - 4, bc[1] - 5), (bc[0] - 1, bc[1] - 6), (bc[0] + 2, bc[1] - 6), (bc[0] - 5, bc[1] + 1), (bc[0] - 4, bc[1] + 6), (bc[0] - 1, bc[1] + 6), (bc[0] + 2, bc[1] + 6)):
        cv.px(x, y, "rivet", detail=True)
    # pressure gauge
    cv.px(bc[0] - 3, bc[1], "iron", tone=0, detail=True)
    cv.px(bc[0] - 3, bc[1] + 1, "copper", detail=True)

    # -- head: small dome with a lens
    cv.part()
    hd = (neck[0] + 2, neck[1] - 3)
    cv.ell(hd[0], hd[1], 3.5, 3, "brass", ymax=hd[1] + 1)
    cv.poly([(hd[0] - 3, hd[1] + 1), (hd[0] + 4, hd[1] + 1), (hd[0] + 3, hd[1] + 3), (hd[0] - 2, hd[1] + 3)], "iron")
    cv.px(hd[0] + 2, hd[1], "eye", detail=True)
    cv.px(hd[0] + 3, hd[1], "eye", detail=True)
    cv.px(hd[0] + 2, hd[1] - 1, "iron", tone=3, detail=True)
    cv.part()
    cv.line((hd[0] - 1, hd[1] - 3), (hd[0] - 2, hd[1] - 6), "iron")
    cv.px(hd[0] - 2, hd[1] - 7, "fx2" if f % 2 else "eye", noout=True)

    # -- near shoulder + arm cannon
    cv.part()
    back = (E[0] - d[0] * 3, E[1] - d[1] * 3)
    cv.seg(back, muzzle, 2.4, "brass", 2.0)
    cv.part()
    cv.seg((muzzle[0] - d[0] * 1.2, muzzle[1] - d[1] * 1.2), (muzzle[0] + d[0] * 0.8, muzzle[1] + d[1] * 0.8), 2.9, "copper")
    cv.px(*lp(back, muzzle, 0.35), "rivet", detail=True)
    cv.px(*lp(back, muzzle, 0.65), "rivet", detail=True)
    cv.line(lp(back, muzzle, 0.2), lp(back, muzzle, 0.85), "brass", tone=3, detail=True)
    cv.px(muzzle[0] + d[0] * 1.5, muzzle[1] + d[1] * 1.5, "iron", tone=3, detail=True)

    # -- effects
    tip = (muzzle[0] + d[0] * 3, muzzle[1] + d[1] * 3)
    if f in (4, 5):
        cv.ell(tip[0], tip[1], 1.5 + tr, 1.5 + tr, "fx2", noout=True)
        cv.px(tip[0], tip[1], "fx0", noout=True)
        sparks(cv, [(tip[0] + 3, tip[1] - 4 - tr), (tip[0] - 2, tip[1] - 5), (tip[0] + 5, tip[1] + 1)], "fx1")
    if f == 6:
        star(cv, int(tip[0]), int(tip[1]), 2, "fx0", "fx1")
    if f == 7:
        bx = int(tip[0])
        cv.ell(bx + 3, tip[1], 4, 3.5, "fx2", noout=True)
        cv.ell(bx + 3, tip[1], 2.5, 2, "fx1", noout=True)
        for x in range(bx + 5, 62):
            cv.px(x, tip[1], "fx0", noout=True)
            cv.px(x, tip[1] - 1, "fx1", noout=True)
            cv.px(x, tip[1] + 1, "fx1", noout=True)
            if x % 3 == 0:
                cv.px(x, tip[1] - 2, "fx2", noout=True)
                cv.px(x, tip[1] + 2, "fx2", noout=True)
        star(cv, bx + 3, int(tip[1]), 4, "fx0", "fx1")
    if f == 8:
        for x, y, r in ((tip[0] + 2, tip[1] - 1, 2), (tip[0] + 5, tip[1] - 4, 1.5), (tip[0] - 1, tip[1] - 4, 1.5)):
            _puff(cv, x, y, r)
        sparks(cv, [(tip[0] + 7, tip[1] + 2), (tip[0] + 9, tip[1] - 2)], "fx2")
    return cv


# ================================================================ 9. The Hollow Abbot (abbey)
# A tall hooded priest with nothing inside the hood but two violet eyes: a cracked golden halo, a long
# grey-violet habit with a gold-trimmed stole and rope belt, bell sleeves and bony hands, and a brass
# censer on a long chain trailing violet smoke. Attack: whirls the censer overhead and smashes it down in
# a burst of violet fire.
ABBOT_P = {
    "robe": R("8e82ac", "5c507c", "3a3054", "1c1630"),
    "stole": R("b05ad0", "7a3496", "4a1c60", "260c34"),
    "gold": R("ffe48e", "d4a040", "8c5c22", "44280e"),
    "bone": R("eae4d8", "b4aa98", "7a7064"),
    "void": [hx("0e0a16")],
    "chain": R("c8c4d8", "8a86a0", "56526a"),
    "eye": [hx("e8b4ff")],
    "eye2": [hx("b45cff")],
    "smoke": R("c8a0e8", "8a62b8", "5a3a86"),
    "fx0": [hx("fbeaff")],
    "fx1": [hx("d08cff")],
    "fx2": [hx("9a4cf0")],
    "fx3": [hx("5a2aa0")],
}


def censer(cv, H, ang, L=11, smoke=True, f=0):
    C = polar(H, ang, L)
    cv.part(sep=False)
    # chain: alternate link pixels
    n = int(L)
    for i in range(1, n):
        p = lp(H, C, i / n)
        cv.px(p[0], p[1], "chain", tone=0 if i % 2 else 2)
    cv.part()
    cv.ell(C[0], C[1] + 0.5, 3, 2.7, "gold")
    cv.poly([(C[0] - 2, C[1] - 1.5), (C[0] + 2, C[1] - 1.5), (C[0], C[1] - 5)], "gold")
    cv.line((C[0] - 2, C[1] + 0.5), (C[0] + 2, C[1] + 0.5), "gold", tone=3, detail=True)
    cv.px(C[0] - 1, C[1] + 0.5, "eye", detail=True)
    cv.px(C[0] + 1, C[1] + 0.5, "eye2", detail=True)
    cv.px(C[0], C[1] + 3, "gold", tone=2)
    if smoke:
        cv.part(shade=False)
        for i, (dx, dy, r) in enumerate(((-3, -2, 1.3), (-5, -5, 1.6), (-4, -9, 1.2))):
            w = 1 if (f + i) % 2 else 0
            cv.disc(C[0] + dx - w, C[1] + dy, r, "smoke", noout=True)
    return C


def abbot(f):
    cv = Cv(ABBOT_P)
    cx = 28
    if f < 4:
        bob = (0, -1, 0, -1)[f]
        hip = (cx, 42 + bob)
        lean = 1
        sway = (0, 1, 2, 1)[f]
        swing = (-2, 0, 2, 0)[f]
        cang = (78, 92, 104, 92)[f]
    else:
        bob = {4: -1, 5: -2, 6: 0, 7: 1, 8: 1}[f]
        hip = (cx + {4: -1, 5: -1, 6: 1, 7: 2, 8: 1}[f], 42 + bob)
        lean = {4: -1, 5: -1, 6: 2, 7: 4, 8: 3}[f]
        sway = {4: 3, 5: 4, 6: 1, 7: -1, 8: 0}[f]
        swing = 0
        cang = {4: -150, 5: -40, 6: -70, 7: 15, 8: 70}[f]
    neck = (hip[0] + lean, hip[1] - 15)
    S = (neck[0] + 2, neck[1] + 2)
    FS = (neck[0] - 3, neck[1] + 2)
    head = (neck[0] + 1, neck[1] - 4)
    hx_, hy_ = head
    tr = 1 if f == 5 else 0
    if f < 4:
        H = (S[0] + 4, S[1] + 9)
    else:
        H = {4: (neck[0] + 8, neck[1] - 6), 5: (neck[0] + 8 + tr, neck[1] - 5), 6: (neck[0] + 8, neck[1] - 1),
             7: (neck[0] + 8, neck[1] + 4), 8: (neck[0] + 6, neck[1] + 7)}[f]
    L = 11 if f < 4 else (13 if f in (4, 5) else 15)

    # -- halo behind the head, cracked
    cv.part(sep=False, shade=False)
    hc = (hx_ - 2, hy_ - 3)
    glow = f in (4, 5, 7)
    cv.arc(hc[0], hc[1], 7.5, 8.7, -215, -70, "gold", tone=0 if glow else 1)
    cv.arc(hc[0], hc[1], 7.5, 8.7, -55, 20, "gold", tone=0 if glow else 1)
    cv.arc(hc[0] + 1, hc[1] + 1, 7.5, 8.7, 32, 70, "gold", tone=1 if glow else 2)

    # -- wind-up: censer trail ring
    if f == 4:
        cv.arc(H[0], H[1], 12, 13, -150, 60, "fx3", noout=True)
    if f == 5:
        cv.arc(H[0], H[1], 12, 13, -40, 170, "fx3", noout=True)
    if f == 6:
        cv.arc(H[0], H[1], 14, 15, -170, -70, "fx2", noout=True)
    if f == 7:
        slash(cv, H, 12, 16, -80, 20, "fx0", "fx1", "fx2")

    # -- far arm (bony hand, prayer beads)
    cv.part()
    FH = (FS[0] + swing, FS[1] + 11) if f < 4 else ((FS[0] - 5, FS[1] + 3 - tr) if f in (4, 5) else (FS[0] - 2, FS[1] + 10))
    el = ik(FS, FH, 6, 6, -1)
    cv.seg(FS, el, 1.6, "robe", 1.8, far=True)
    cv.seg(el, FH, 1.8, "robe", 2.4, far=True)
    cv.disc(FH[0], FH[1] + 1, 1.0, "bone", far=True)
    cv.part(sep=False)
    cv.path([(FH[0], FH[1] + 2), (FH[0] - 1, FH[1] + 4), (FH[0], FH[1] + 6)], "gold")

    # -- habit
    cv.part(kl=0.3, kd=0.4)
    hem_l = (hip[0] - 9 - sway, 59)
    hem_r = (hip[0] + 8 - sway * 0.3, 60)
    edge = tatter(hem_r, hem_l, 5, 2, phase=f % 2, seed=41 + f % 2)
    cv.poly([(neck[0] - 4, neck[1]), (neck[0] + 3, neck[1]), (hip[0] + 5, hip[1] - 2), hem_r] + edge + [hem_l, (hip[0] - 5, hip[1] - 2)], "robe")
    cv.line((neck[0] - 1, neck[1] + 3), (hem_l[0] + 4, hem_l[1] - 1), "robe", tone=2, detail=True)
    cv.line((hip[0] + 1, hip[1] + 2), (hip[0] + 2 - sway * 0.5, 58), "robe", tone=2, detail=True)
    # stole
    cv.part()
    cv.poly([(neck[0] + 1, neck[1] + 1), (neck[0] + 4, neck[1] + 1), (hip[0] + 5, hip[1] + 10), (hip[0] + 2, hip[1] + 10)], "stole")
    cv.line((hip[0] + 2, hip[1] + 10), (hip[0] + 5, hip[1] + 10), "gold", detail=True)
    cv.px(hip[0] + 4, hip[1] + 6, "gold", detail=True)
    cv.px(hip[0] + 3, hip[1] + 3, "gold", detail=True)
    # rope belt with a hanging knot
    cv.part()
    cv.line((hip[0] - 4, hip[1] - 2), (hip[0] + 5, hip[1] - 2), "gold")
    cv.path([(hip[0] - 1, hip[1] - 1), (hip[0] - 2 - sway * 0.3, hip[1] + 4), (hip[0] - 1 - sway * 0.3, hip[1] + 7)], "gold")
    # feet peeking out
    if f < 4:
        fx = hip[0] + (5, 2, -1, 2)[f]
        cv.part()
        cv.poly([(fx, 59), (fx + 3, 60), (fx + 3, 61), (fx, 61)], "bone")

    # -- hood with the hollow face
    cv.part(kl=0.35)
    cv.ell(hx_, hy_, 4.5, 5, "robe")
    cv.poly([(hx_ - 3, hy_ - 4), (hx_ - 8, hy_ - 7), (hx_ - 4, hy_ + 2)], "robe")
    cv.poly([(hx_ - 4, hy_ + 2), (hx_ + 5, hy_ + 3), (hx_ + 3, hy_ + 7), (hx_ - 4, hy_ + 6)], "robe")
    cv.ell(hx_ + 2, hy_ + 1, 2.5, 3.2, "void", detail=True)
    cv.px(hx_ + 4, hy_ + 3, "void", detail=True)
    e = "eye" if not glow else "fx0"
    cv.px(hx_ + 2, hy_ + 1, e, detail=True)
    cv.px(hx_ + 4, hy_ + 1, e, detail=True)
    cv.px(hx_ + 2, hy_ + 2, "eye2", detail=True)
    cv.px(hx_ + 4, hy_ + 2, "eye2", detail=True)
    cv.line((hx_ - 1, hy_ - 3), (hx_ + 3, hy_ - 4), "robe", tone=0, detail=True)

    # -- censer (behind the near arm unless swung forward)
    if f >= 6:
        C = censer(cv, H, cang, L, smoke=f != 7, f=f)
    # -- near arm: bell sleeve and a bony hand
    cv.part()
    el = ik(S, H, 6, 6.5, -1 if f < 6 else 1)
    cv.seg(S, el, 1.7, "robe", 1.9)
    cv.seg(el, H, 1.9, "robe", 2.7)
    cv.line(lp(el, H, 0.92), lp(el, H, 0.92), "gold", detail=True)
    cv.part()
    cv.disc(H[0] + 1, H[1], 1.1, "bone")
    if f < 6:
        C = censer(cv, H, cang, L, f=f)

    # -- effects
    if f in (4, 5):
        star(cv, int(C[0]), int(C[1]), 2 + tr, "fx0", "fx1")
        sparks(cv, [(hc[0] - 7, hc[1] - 4), (hc[0] + 6, hc[1] - 6), (hc[0] - 3, hc[1] - 9)], "fx1")
    if f == 7:
        burst(cv, (min(C[0] + 2, 54), C[1]), 6, "fx0", "fx1", "fx2", rays=8, rot=20)
        sparks(cv, [(C[0] - 4, C[1] + 9), (C[0] + 6, C[1] - 9), (C[0] - 6, C[1] - 7), (C[0] + 5, C[1] + 9)], "fx1")
    if f == 8:
        for (dx, dy, r) in ((8, -10, 2), (12, -6, 1.5), (5, -14, 1.5)):
            cv.part(shade=False)
            cv.disc(C[0] + dx, C[1] + dy, r, "smoke", noout=True)
        sparks(cv, [(C[0] + 12, C[1] - 12), (C[0] + 9, C[1] - 2)], "fx2")
    return cv


# ================================================================ output
def save_boss(fn, pal, name, alpha=None, verbose=False):
    """Render the nine frames of one boss into a 576x64 strip. (alpha is unused, kept for gen_art.py.)"""
    strip = Image.new("RGBA", (W * NF, H), (0, 0, 0, 0))
    for f in range(NF):
        cv = fn(f)
        img, clipped = cv.render()
        if verbose and clipped:
            print("  %s frame %d: %d margin pixels clipped" % (name, f, clipped))
        strip.paste(img, (f * W, 0))
    strip.save(os.path.join(OUT, name))
    return strip


_ALL = [
    ("warden", "WARDEN_P", "boss.png"),
    ("brood", "BROOD_P", "boss_spider.png"),
    ("chief", "CHIEF_P", "boss_chief.png"),
    ("yeti", "YETI_P", "boss_yeti.png"),
    ("pharaoh", "PHARAOH_P", "boss_pharaoh.png"),
    ("cinder", "CINDER_P", "boss_cinder.png"),
    ("myco", "MYCO_P", "boss_myco.png"),
    ("engine", "ENGINE_P", "boss_engine.png"),
    ("abbot", "ABBOT_P", "boss_abbot.png"),
]
BOSSES = [(globals()[f], globals()[p], n, None) for f, p, n in _ALL if f in globals()]

if __name__ == "__main__":
    import sys
    want = sys.argv[1:]
    for fn, pal, name, alpha in BOSSES:
        if want and name[:-4] not in want:
            continue
        save_boss(fn, pal, name, alpha, verbose=True)
        print("wrote", name)

