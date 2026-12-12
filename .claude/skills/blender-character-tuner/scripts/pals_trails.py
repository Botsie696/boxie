"""
Pals trail tiles: one tileable 256 x 128 RGBA tile per character, painted with numpy SDFs.
x = along the trail (wraps), y = across the ribbon. Unity's Pals/PaperTrail shader lays it on the leg face by distance
travelled, so the pattern stays put on the ground like Paper.io's paint.
Alpha: 0.62 = the paint (band colour), 1.0 = a motif (the shader can make motifs glow / twinkle: mask = (a - 0.62) / 0.38).
Exec after lively_kit.py + pals_kit.py: paint_trails("Bloop,Chirp") or paint_trails() for all.
"""
import math, os
import numpy as np

TW, TH = 256, 128
SS = 2                      # supersampling for clean edges
BASE_A = 0.62


class Tile:
    def __init__(self, base, seed=1):
        self.W, self.H = TW * SS, TH * SS
        y, x = np.mgrid[0:self.H, 0:self.W].astype(np.float32)
        self.x = (x + 0.5) / SS; self.y = (y + 0.5) / SS          # tile pixels, y up = across
        self.rgb = np.zeros((self.H, self.W, 3), np.float32); self.rgb[:] = hexc(base)
        self.a = np.full((self.H, self.W), BASE_A, np.float32)
        self.rnd = np.random.default_rng(seed)

    # ---- coverage helpers (soft edge from an SDF in tile pixels), wrapped along x
    def _dx(self, cx):
        d = self.x - cx
        return d - TW * np.round(d / TW)

    def put(self, sdf, col, a=1.0, soft=0.9):
        cov = np.clip(0.5 - sdf / soft, 0, 1) * a
        c = np.array(hexc(col), np.float32)
        self.rgb = self.rgb * (1 - cov[..., None]) + c * cov[..., None]
        self.a = self.a * (1 - cov) + 1.0 * cov
        return cov

    def local(self, cx, cy, rot=0.0):
        dx = self._dx(cx); dy = self.y - cy
        c, s = math.cos(rot), math.sin(rot)
        return dx * c + dy * s, -dx * s + dy * c

    # ---- shapes (all sizes in tile pixels)
    def disc(self, cx, cy, r, col, a=1.0):
        u, v = self.local(cx, cy)
        return self.put(np.hypot(u, v) - r, col, a)

    def ring(self, cx, cy, r, w, col, a=1.0):
        u, v = self.local(cx, cy)
        return self.put(np.abs(np.hypot(u, v) - r) - w / 2, col, a)

    def ellipse(self, cx, cy, rx, ry, col, rot=0.0, a=1.0):
        u, v = self.local(cx, cy, rot)
        k = np.hypot(u / rx, v / ry)
        return self.put((k - 1) * min(rx, ry), col, a)

    def capsule(self, cx, cy, ln, r, col, rot=0.0, a=1.0):
        u, v = self.local(cx, cy, rot)
        u = np.clip(np.abs(u) - ln / 2, 0, None)
        return self.put(np.hypot(u, v) - r, col, a)

    def box(self, cx, cy, hw, hh, col, rot=0.0, r=0.0, a=1.0):
        u, v = self.local(cx, cy, rot)
        qx = np.abs(u) - hw + r; qy = np.abs(v) - hh + r
        d = np.hypot(np.clip(qx, 0, None), np.clip(qy, 0, None)) + np.minimum(np.maximum(qx, qy), 0) - r
        return self.put(d, col, a)

    def poly(self, pts, cx, cy, col, rot=0.0, scale=1.0, a=1.0):
        """filled polygon (pts in unit coords) by an exact SDF."""
        u, v = self.local(cx, cy, rot)
        P = [(p[0] * scale, p[1] * scale) for p in pts]
        d = np.full(u.shape, 1e9, np.float32); sgn = np.ones(u.shape, np.float32)
        n = len(P)
        for i in range(n):
            ax, ay = P[i]; bx, by = P[i - 1]
            ex, ey = bx - ax, by - ay
            wx, wy = u - ax, v - ay
            t = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey + 1e-9), 0, 1)
            d = np.minimum(d, np.hypot(wx - ex * t, wy - ey * t))
            c1 = v >= ay; c2 = v < by; c3 = ex * wy > ey * wx
            flip = (c1 & c2 & c3) | (~c1 & ~c2 & ~c3)
            sgn = np.where(flip, -sgn, sgn)
        return self.put(d * sgn, col, a)

    def star(self, cx, cy, ro, ri, k, col, rot=0.0, a=1.0):
        pts = [((ro if i % 2 == 0 else ri) * math.cos(math.pi / 2 + i * math.pi / k), (ro if i % 2 == 0 else ri) * math.sin(math.pi / 2 + i * math.pi / k)) for i in range(2 * k)]
        return self.poly(pts, cx, cy, col, rot, 1.0, a)

    def heart(self, cx, cy, s, col, rot=0.0, a=1.0):
        pts = []
        for i in range(40):
            t = 2 * math.pi * i / 40
            pts.append((16 * math.sin(t) ** 3 / 17.0, (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) / 17.0))
        return self.poly(pts, cx, cy, col, rot, s, a)

    def line(self, pts, w, col, a=1.0):
        """a polyline stroke (tile pixel points, may cross the x seam)."""
        d = np.full(self.x.shape, 1e9, np.float32)
        for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
            ex, ey = bx - ax, by - ay
            wx = self._dx(ax); wy = self.y - ay
            t = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey + 1e-9), 0, 1)
            d = np.minimum(d, np.hypot(wx - ex * t, wy - ey * t))
        return self.put(d - w / 2, col, a)

    def paw(self, cx, cy, s, col, rot=0.0):
        self.ellipse(cx, cy, 0.42 * s, 0.36 * s, col, rot)
        for (px, py, r) in ((-0.42, 0.5, 0.17), (-0.15, 0.7, 0.18), (0.15, 0.7, 0.18), (0.42, 0.5, 0.17)):
            c, sn = math.cos(rot), math.sin(rot)
            self.disc(cx + (px * c - py * sn) * s, cy + (px * sn + py * c) * s, r * s, col)

    def scatter(self, n, margin=14, mind=26):
        """n well-spread points (x wraps)."""
        pts = []
        tries = 0
        while len(pts) < n and tries < 4000:
            tries += 1
            p = (float(self.rnd.uniform(0, TW)), float(self.rnd.uniform(margin, TH - margin)))
            ok = True
            for q in pts:
                dx = abs(p[0] - q[0]); dx = min(dx, TW - dx)
                if math.hypot(dx, p[1] - q[1]) < mind: ok = False; break
            if ok: pts.append(p)
        return pts

    def save(self, path):
        rgb = self.rgb.reshape(TH, SS, TW, SS, 3).mean((1, 3))
        a = self.a.reshape(TH, SS, TW, SS).mean((1, 3))
        save_png(np.concatenate([rgb, a[..., None]], 2), path, True)


def edges(t, col, w=5):
    """a light border line along both edges of the paint (Paper.io trail look)."""
    t.box(TW / 2, 3.5, TW, w / 2, col)
    t.box(TW / 2, TH - 3.5, TW, w / 2, col)


TRAILS = {}


def trail(fn):
    TRAILS[fn.__name__.replace("t_", "").capitalize()] = fn
    return fn


@trail
def t_bloop(t):      # bubbles
    for (x, y) in t.scatter(16, 16, 26):
        r = float(t.rnd.uniform(5, 13))
        t.disc(x, y, r, "E8FCFF", a=0.85); t.disc(x - r * 0.3, y + r * 0.3, r * 0.28, "FFFFFF")
    for (x, y) in t.scatter(8, 12, 30):
        t.ring(x, y, 6, 2.2, "FFFFFF", a=0.9)
    edges(t, "BDF4FF")


@trail
def t_chirp(t):      # chick footprints + tiny feathers
    for k in range(4):
        x = 32 + 64 * k; y = 44 if k % 2 else 84
        for ang in (-35, 0, 35):
            a = math.radians(90 + ang)
            t.line([(x, y), (x + 15 * math.cos(a) * 1.0, y + 15 * math.sin(a))], 4.5, "FF8A00")
        t.line([(x, y), (x, y - 9)], 4.5, "FF8A00")
    for (x, y) in t.scatter(7, 14, 34):
        t.ellipse(x, y, 7, 3.2, "FFF6C8", rot=float(t.rnd.uniform(0, 3)))
    edges(t, "FFF0A0")


@trail
def t_pebble(t):     # snowflakes on ice
    for (x, y) in t.scatter(9, 18, 34):
        s = float(t.rnd.uniform(9, 14)); r0 = float(t.rnd.uniform(0, 1))
        for k in range(3):
            a = r0 + k * math.pi / 3
            t.line([(x - s * math.cos(a), y - s * math.sin(a)), (x + s * math.cos(a), y + s * math.sin(a))], 2.6, "FFFFFF")
        t.disc(x, y, 3, "FFFFFF")
    for (x, y) in t.scatter(10, 10, 20):
        t.disc(x, y, 2.4, "2A4A9A", a=0.8)
    edges(t, "E6F6FF")


@trail
def t_thunder(t):    # a lightning bolt down the middle + sparks
    pts = []
    for k in range(9):
        pts.append((k * TW / 8, TH / 2 + (22 if k % 2 else -22)))
    t.line(pts, 13, "1E5BFF")
    t.line(pts, 6, "BFF8FF")
    for (x, y) in t.scatter(8, 12, 30):
        t.star(x, y, 6, 2.2, 4, "FFD84A", rot=float(t.rnd.uniform(0, 1)))
    edges(t, "8FE8FF")


@trail
def t_boo(t):        # little ghosts + stars
    for k in range(4):
        x = 32 + 64 * k; y = 40 if k % 2 else 88
        t.ellipse(x, y + 3, 11, 12, "FFFFFF"); t.box(x, y - 7, 11, 6, "FFFFFF")
        for j in (-7, 0, 7):
            t.disc(x + j, y - 13, 4, "FFFFFF")
        t.disc(x - 4, y + 5, 2.2, "5A2AA8"); t.disc(x + 4, y + 5, 2.2, "5A2AA8")
    for (x, y) in t.scatter(8, 12, 26):
        t.star(x, y, 5, 2, 4, "F2E8FF", a=0.9)
    edges(t, "E8E0FF")


@trail
def t_wobble(t):     # jelly blobs
    for (x, y) in t.scatter(12, 16, 28):
        r = float(t.rnd.uniform(7, 14))
        t.disc(x, y, r, "FF9AB5", a=0.9); t.disc(x - r * 0.35, y + r * 0.35, r * 0.3, "FFFFFF")
    edges(t, "FFC2D4")


@trail
def t_sprinkles(t):  # sprinkles on frosting
    cols = ("FFFFFF", "FFD21F", "2FD3FF", "7CFF4F", "6E5CFF", "FF8A1F")
    for i, (x, y) in enumerate(t.scatter(34, 8, 15)):
        t.capsule(x, y, 9, 2.6, cols[i % 6], rot=float(t.rnd.uniform(0, math.pi)))
    edges(t, "FFC6E2")


@trail
def t_jack(t):       # candy corn + bats of the night
    for (x, y) in t.scatter(8, 18, 34):
        rot = float(t.rnd.uniform(-0.5, 0.5))
        t.poly([(-0.6, -0.5), (0.6, -0.5), (0.0, 0.75)], x, y, "FFFFFF", rot, 15)
        t.poly([(-0.6, -0.5), (0.6, -0.5), (0.27, 0.06), (-0.27, 0.06)], x, y, "FF6A00", rot, 15)
        t.poly([(-0.6, -0.5), (0.6, -0.5), (0.48, -0.25), (-0.48, -0.25)], x, y, "FFD21F", rot, 15)
    for (x, y) in t.scatter(6, 12, 30):
        t.star(x, y, 4.5, 1.8, 4, "4A1A6A", a=0.85)
    edges(t, "FFC070")


@trail
def t_fang(t):       # bats + moons
    bat = [(-1.0, 0.1), (-0.65, 0.35), (-0.45, 0.1), (-0.2, 0.25), (0.0, 0.05), (0.2, 0.25), (0.45, 0.1), (0.65, 0.35),
           (1.0, 0.1), (0.7, -0.1), (0.45, -0.05), (0.2, -0.3), (0.0, -0.15), (-0.2, -0.3), (-0.45, -0.05), (-0.7, -0.1)]
    for k in range(4):
        x = 32 + 64 * k; y = 42 if k % 2 else 86
        t.poly(bat, x, y, "8CFF4A", float(t.rnd.uniform(-0.3, 0.3)), 17)
    for (x, y) in t.scatter(6, 14, 34):
        t.disc(x, y, 6, "FFE680"); t.disc(x + 3, y + 2, 5.2, "4B2FD8")
    edges(t, "9A88FF")


@trail
def t_punchy(t):     # hearts
    for i, (x, y) in enumerate(t.scatter(11, 16, 30)):
        t.heart(x, y, float(t.rnd.uniform(9, 14)), "FFFFFF" if i % 3 else "5CE8FF", rot=float(t.rnd.uniform(-0.5, 0.5)))
    edges(t, "FFC2DE")


@trail
def t_splash(t):     # waves + foam
    for yy in (34, 64, 94):
        pts = [(i * 4.0, yy + 7 * math.sin(i * 4.0 / TW * 4 * math.pi + yy)) for i in range(65)]
        t.line(pts, 4.5, "E6FAFF", a=0.95)
    for (x, y) in t.scatter(12, 10, 18):
        t.disc(x, y, float(t.rnd.uniform(2, 4)), "FFFFFF")
    edges(t, "BFEAFF")


@trail
def t_ribbit(t):     # lily pads + flowers
    for (x, y) in t.scatter(7, 20, 38):
        r = float(t.rnd.uniform(11, 15)); a = float(t.rnd.uniform(0, 6.28))
        t.disc(x, y, r, "2E9A22")
        t.poly([(0, 0), (1.2, 0.35), (1.2, -0.35)], x, y, "6BE04A", a, r)
        t.disc(x, y, r * 0.25, "FF7FB0") if t.rnd.uniform() < 0.5 else None
    edges(t, "C8FF9A")


@trail
def t_kit(t):        # paw prints walking
    for k in range(5):
        x = 26 + 51.2 * k; y = 42 if k % 2 else 86
        t.paw(x, y, 22, "FFFFFF", rot=-math.pi / 2)
    edges(t, "FFD2A8")


@trail
def t_buzz(t):       # honeycomb
    s = 16.0
    for j in range(-1, 6):
        for i in range(-1, 10):
            x = i * s * 1.732 + (s * 0.866 if j % 2 else 0); y = j * s * 1.5 + 6
            pts = [(math.cos(math.pi / 6 + k * math.pi / 3) * s, math.sin(math.pi / 6 + k * math.pi / 3) * s) for k in range(7)]
            t.line([(x + p[0], y + p[1]) for p in pts], 3.2, "C87A00", a=0.9)
            if (i * 7 + j * 3) % 5 == 0:
                t.poly([(math.cos(math.pi / 6 + k * math.pi / 3), math.sin(math.pi / 6 + k * math.pi / 3)) for k in range(6)], x, y, "FFE680", 0, s * 0.78)
    edges(t, "FFE680")


@trail
def t_drako(t):      # flames
    flame = [(0.0, 1.0), (0.32, 0.45), (0.42, 0.0), (0.3, -0.32), (0.0, -0.45), (-0.3, -0.32), (-0.42, 0.0), (-0.32, 0.45)]
    for k in range(6):
        x = 21 + 42.7 * k; flip = k % 2
        y = 30 if flip else 98; rot = 0 if flip else math.pi
        t.poly(flame, x, y, "FF6A1A", rot, 24)
        t.poly(flame, x, y - (4 if flip else -4), "FFD24A", rot, 13)
    for (x, y) in t.scatter(5, 50, 30):
        t.disc(x, y, 3, "FFE680")
    edges(t, "8FF2D0")


@trail
def t_bamboo(t):     # bamboo leaves + panda paws
    for k in range(4):
        x = 32 + 64 * k; y = 44 if k % 2 else 84
        t.paw(x, y, 19, "1C1C28", rot=-math.pi / 2)
    for (x, y) in t.scatter(7, 12, 34):
        a = float(t.rnd.uniform(0, 3.14))
        t.ellipse(x, y, 13, 3.6, "2E9A2E", rot=a)
    edges(t, "E0FFD0")


@trail
def t_mochi(t):      # paws + fish
    for k in range(4):
        x = 32 + 64 * k; y = 44 if k % 2 else 84
        t.paw(x, y, 19, "FF9A3C" if k % 2 else "7A5038", rot=-math.pi / 2)
    for (x, y) in t.scatter(4, 20, 50):
        t.ellipse(x, y, 10, 5, "6EC8FF"); t.poly([(0, 0), (0.6, 0.45), (0.6, -0.45)], x + 8, y, "6EC8FF", 0, 9)
        t.disc(x - 5, y + 1, 1.4, "1C1C28")
    edges(t, "FFF4E6")


@trail
def t_beep(t):       # circuit traces + nodes
    for j, yy in enumerate((26, 52, 78, 102)):
        x0 = float(t.rnd.uniform(0, TW))
        pts = [(x0, yy), (x0 + 40, yy), (x0 + 52, yy + (12 if j % 2 == 0 else -12)), (x0 + 110, yy + (12 if j % 2 == 0 else -12)),
               (x0 + 122, yy), (x0 + 256, yy)]
        t.line(pts, 3.4, "9FF6FF")
        for p in (pts[1], pts[4]):
            t.disc(p[0] % TW, p[1], 5.5, "FFFFFF"); t.disc(p[0] % TW, p[1], 2.6, "1E7BFF")
    edges(t, "7FE8FF")


@trail
def t_twinkle(t):    # rainbow bands + sparkles
    cols = ("FF4F6D", "FF9F1C", "FFE14D", "5BE37D", "3DB2FF", "A66CFF")
    for k, c in enumerate(cols):
        t.box(TW / 2, TH * (k + 0.5) / 6, TW, TH / 12 + 0.6, c)
    t.a[:] = BASE_A + 0.1
    for (x, y) in t.scatter(8, 12, 30):
        t.star(x, y, 8, 2.4, 4, "FFFFFF", rot=float(t.rnd.uniform(0, 0.8)))
    edges(t, "FFFFFF", w=4)


BASES = dict(Bloop="2FC8FF", Chirp="FFD21F", Pebble="8FD8FF", Thunder="2E6BFF", Boo="B9A6FF", Wobble="FF3B6B", Sprinkles="FF7AB8",
             Jack="FF8A1F", Fang="4B2FD8", Punchy="FF4F9E", Splash="2E9BFF", Ribbit="6BE04A", Kit="FF8A2E", Buzz="FFC300",
             Drako="19C48F", Bamboo="9BE88A", Mochi="FFD9B0", Beep="1E7BFF", Twinkle="FFFFFF")


# ---- round 2 (2026-12-07)
def hexagon(t, x, y, r, col, rot=math.pi / 6):
    t.poly([(math.cos(rot + i * math.pi / 3), math.sin(rot + i * math.pi / 3)) for i in range(6)], x, y, col, scale=r)


@trail
def t_hammer(t):     # storm bolts + little hammers
    for k in range(4):
        x0 = k * TW / 4 + 8
        t.line([(x0, 26), (x0 + 14, 60), (x0 + 3, 64), (x0 + 18, 102)], 7, "BFF8FF")
        x = x0 + 40
        t.box(x, 76, 15, 10, "3A3658", r=3)
        t.box(x, 56, 3.5, 13, "8A4A22", r=1.5)
    edges(t, "BFF8FF")


@trail
def t_waddle(t):     # penguin footprints waddling + ice cubes
    for k in range(6):
        x = 20 + k * TW / 6; y = 44 if k % 2 else 84
        for ang in (-0.55, 0.0, 0.55):
            t.capsule(x + 8 * math.cos(ang), y + 8 * math.sin(ang), 11, 3.2, "FF8A1A", rot=ang)
    for k in range(3):
        t.box(40 + k * TW / 3 + 18, 64, 6, 6, "FFFFFF", rot=0.5 * k, r=1.5)
    edges(t, "FFFFFF")


@trail
def t_chomp(t):      # shark fins cutting through wavy water
    for row, y in enumerate((30, 98)):
        t.line([(x, y + 6 * math.sin(x / TW * 2 * math.pi * 4 + row * 2)) for x in np.linspace(0, TW, 49)], 4, "BFE8FF")
    for k in range(3):
        x = 42 + k * TW / 3
        t.poly([(-0.6, -0.3), (0.5, -0.3), (0.35, 0.1), (0.05, 0.6), (-0.1, 0.55)], x, 62, "0E3A7A", scale=28)
        t.line([(x - 24, 53), (x + 20, 53)], 3, "FFFFFF")
    edges(t, "BFE8FF")


@trail
def t_leo(t):        # little suns + paw prints
    for k in range(3):
        x = 30 + k * TW / 3
        t.disc(x, 64, 11, "FFF3B0")
        for i in range(8):
            a = i * math.pi / 4
            t.capsule(x + 18 * math.cos(a), 64 + 18 * math.sin(a), 6, 2.4, "FFF3B0", rot=a)
        t.paw(x + 44, 40 if k % 2 else 88, 16, "B8460C", rot=-math.pi / 2)
    edges(t, "FFE59A")


@trail
def t_shinobi(t):    # throwing stars + speed slashes
    for k in range(4):
        x = 24 + k * TW / 4; y = 40 if k % 2 else 88
        t.star(x, y, 13, 4.5, 4, "E8213A", rot=0.4 * k)
        t.disc(x, y, 3, "2A2F45")
        t.capsule(x + 32, 128 - y, 18, 2.2, "FFFFFF", rot=0.35, a=0.85)
    edges(t, "E8213A")


@trail
def t_stacky(t):     # sesame seeds, fries and ketchup drops
    for (x, y) in t.scatter(10, 12, 22):
        t.ellipse(x, y, 5, 3, "FFF6DC", rot=float(t.rnd.uniform(0, 3)))
    for k in range(3):
        x = 40 + k * TW / 3
        for j in range(3):
            t.box(x - 7 + 7 * j, 76, 2.6, 11, "FFC21A", r=1.2)
        t.box(x, 60, 12, 10, "E8213A", r=3)
        t.disc(x + 42, 36 if k % 2 else 92, 6, "D81E2E")
    edges(t, "FFFFFF")


@trail
def t_volt(t):       # hex power cells + circuit traces
    t.line([(0, 64), (TW, 64)], 3, "BFFFF6")
    for k in range(4):
        x = 32 + k * TW / 4; dy = 26 if k % 2 else -26
        t.line([(x, 64), (x + 14, 64 + dy), (x + 34, 64 + dy)], 3, "BFFFF6")
        t.disc(x + 34, 64 + dy, 4.5, "FFA52E")
        hexagon(t, x, 64, 15, "1A2A3A")
        hexagon(t, x, 64, 9.5, "FFA52E")
    edges(t, "BFFFF6")


@trail
def t_bulwark(t):    # sun crests + chevrons
    for k in range(3):
        x = 42 + k * TW / 3
        t.disc(x, 64, 10, "FFD84A")
        for i in range(8):
            a = i * math.pi / 4
            t.poly([(0.0, -0.4), (1.0, 0.0), (0.0, 0.4)], x + 14 * math.cos(a), 64 + 14 * math.sin(a), "FFD84A", rot=a, scale=9)
        t.line([(x + 32, 40), (x + 42, 64), (x + 32, 88)], 5, "FFFFFF")
    edges(t, "FFD84A")


@trail
def t_boulder(t):    # magma cracks through stone + rubble
    for row in range(2):
        y0 = 40 + 48 * row
        pts = [(x, y0 + (10 if (i + row) % 2 else -10)) for i, x in enumerate(np.linspace(0, TW, 13))]
        t.line(pts, 6, "FF6A00"); t.line(pts, 2.5, "FFE08A")
    for k in range(4):
        t.poly([(math.cos(a) * (1 + 0.25 * math.sin(3 * a)), math.sin(a) * (1 + 0.25 * math.cos(2 * a))) for a in np.linspace(0, 2 * math.pi, 9)[:-1]],
               20 + k * TW / 4, 64, "4A4658", scale=8)
    edges(t, "A39CB2")


@trail
def t_nightpaw(t):   # gold claw slashes + paw prints
    for k in range(3):
        x = 30 + k * TW / 3
        for j in range(3):
            t.capsule(x + 8 * j, 64, 22, 2.6, "FFD24A", rot=1.0)
        t.paw(x + 46, 36 if k % 2 else 92, 15, "8FA8FF", rot=-math.pi / 2)
    edges(t, "FFD24A")


@trail
def t_zip(t):        # speed streaks + chevrons
    for k in range(6):
        t.capsule(18 + k * TW / 6, 30 if k % 2 else 98, 16 + 6 * (k % 3), 2.6, "FFFFFF", a=0.9)
    for k in range(4):
        x = 30 + k * TW / 4
        t.line([(x - 8, 46), (x + 8, 64), (x - 8, 82)], 7, "2FE0B0")
    edges(t, "7BFFD8")


# ---- round 3 (2026-12-07): tyre tracks for the cars
@trail
def t_vroom(t):      # two racing-slick tracks + a chequered stripe between them
    for y0 in (38, 90):
        t.box(TW / 2, y0, TW / 2 + 2, 13, "B80E2A")
        for dy in (-5, 5):
            t.line([(0, y0 + dy), (TW, y0 + dy)], 2, "E83A52")
    for i in range(TW // 8):
        for row in (0, 1):
            t.box(4 + 8 * i, 60 + 8 * row, 4, 4, "FFFFFF" if (i + row) % 2 else "1E1E26")
    edges(t, "FFFFFF")


@trail
def t_rumble(t):     # chunky monster-truck tread + lime stars
    chev = [(-0.6, -1.0), (0.0, -1.0), (0.6, 0.0), (0.0, 1.0), (-0.6, 1.0), (0.0, 0.0)]
    for y0 in (34, 94):
        t.box(TW / 2, y0, TW / 2 + 2, 20, "4E14B8")
        for k in range(TW // 18):
            t.poly(chev, 9 + 18 * k, y0, "2E0A80", scale=15)
    for k in range(4):
        t.star(32 + k * TW / 4, 64, 8, 3.4, 5, "B4FF2A", rot=0.3 * k)
    edges(t, "D6B8FF")


@trail
def t_hotshot(t):    # whitewall zig-zag treads + flames between
    for y0 in (36, 92):
        t.box(TW / 2, y0, TW / 2 + 2, 14, "07737A")
        t.line([(x, y0 + (6 if i % 2 else -6)) for i, x in enumerate(range(0, TW + 1, 12))], 3, "5AF0E6")
        t.box(TW / 2, y0 - 16, TW / 2 + 2, 1.6, "FFFFFF")
        t.box(TW / 2, y0 + 16, TW / 2 + 2, 1.6, "FFFFFF")
    flame = [(-0.32, -0.02), (-0.2, -0.11), (0.0, -0.12), (0.3, -0.06), (0.1, -0.035), (0.36, 0.03), (0.09, 0.02), (0.27, 0.11), (0.0, 0.08), (-0.2, 0.08)]
    for k in range(3):
        t.poly(flame, 44 + k * TW / 3, 64, "FF7A1A", scale=52)
        t.poly(flame, 40 + k * TW / 3, 64, "FFD23A", scale=30)
    edges(t, "FFFFFF")


BASES.update(Vroom="FF3346", Rumble="8A3CFF", Hotshot="14C4C8")


BASES.update(Hammer="4F86D6", Waddle="A8D8FF", Chomp="1E6FD9", Leo="FFB21C", Shinobi="2A2F45", Stacky="FFD84A", Volt="0FB5A8",
             Bulwark="0E8A5A", Boulder="6E6A80", Nightpaw="1B2A5E", Zip="FF5A6A")


def paint_trails(names=None, sheet=None):
    want = list(TRAILS) if not names else [n.strip() for n in names.split(",")]
    out = {}
    for i, n in enumerate(want):
        t = Tile(BASES[n], seed=11 + i)
        TRAILS[n](t)
        p = os.path.join(PAL_DIR, "Trails", "Trail_%s.png" % n)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        t.save(p)
        out[n] = p
    if sheet:   # all tiles stacked 2x along, for a quick look
        rows = []
        for n in want:
            t = Tile(BASES[n], seed=11 + want.index(n)); TRAILS[n](t)
            rgb = t.rgb.reshape(TH, SS, TW, SS, 3).mean((1, 3)); a = t.a.reshape(TH, SS, TW, SS).mean((1, 3))
            bg = np.array(hexc("3A4A6A"), np.float32)
            img = rgb * a[..., None] + bg * (1 - a[..., None])
            img = np.concatenate([img, img], 1)
            rows.append(np.concatenate([img, np.tile(bg, (6, TW * 2, 1))], 0))
        save_png(np.concatenate(rows[::-1], 0), sheet, True)
    return out


# ---- round 4 (2026-12-11): the early buddies (necks, shell, stalks, toast)
@trail
def t_raffi(t):      # the giraffe's own coat: Voronoi patches (two browns) with sunny cracks between
    t.a[:] = BASE_A + 0.1
    pts = t.scatter(15, 4, 34)
    d1 = np.full(t.x.shape, 1e9, np.float32); d2 = d1.copy(); idx = np.zeros(t.x.shape, np.int32)
    for i, (px, py) in enumerate(pts):
        d = np.hypot(t._dx(px), t.y - py)
        closer = d < d1
        d2 = np.where(closer, d1, np.minimum(d2, d)); idx = np.where(closer, i, idx); d1 = np.minimum(d1, d)
    gap = 5.0 - (d2 - d1) * 0.5
    t.put(np.where(idx % 3 == 0, gap, 99.0), "B4601C", a=0.7, soft=1.4)
    t.put(np.where(idx % 3 != 0, gap, 99.0), "8E420C", a=0.7, soft=1.4)
    edges(t, "FFF2B0")


@trail
def t_stompy(t):     # three-toed dino tracks stomping along + fern fronds between them
    for k in range(4):
        x = 30 + k * TW / 4; y = 88 if k % 2 == 0 else 40
        t.ellipse(x - 2, y, 11, 12.5, "1E8A2A")
        for ang in (-0.62, 0.0, 0.62):
            t.capsule(x + 13 * math.cos(ang), y + 13 * math.sin(ang), 8, 4.4, "1E8A2A", rot=ang)
        fx, fy = x + 32, 64
        rot = 0.5 if k % 2 else -0.5
        c, s = math.cos(rot), math.sin(rot)
        t.line([(fx - 15 * c, fy - 15 * s), (fx + 15 * c, fy + 15 * s)], 2.2, "FFFFFF", a=0.95)
        for j in range(5):
            q = -12 + 6 * j
            for side in (-1, 1):
                ang = rot + side * 1.0
                ln = 7.5 - abs(j - 2) * 1.2
                t.ellipse(fx + q * c + math.cos(ang) * ln * 0.6, fy + q * s + math.sin(ang) * ln * 0.6, ln * 0.6, 2.2, "FFFFFF", rot=ang, a=0.95)
    edges(t, "D8FFB0")


@trail
def t_flossy(t):     # tropical: pink hibiscus, palm fronds and floating feathers
    for k in range(3):
        x = 40 + k * TW / 3; y = 38 if k % 2 else 90
        for i in range(5):
            a = i * 2 * math.pi / 5 + 0.3
            t.ellipse(x + 9 * math.cos(a), y + 9 * math.sin(a), 9.5, 6.5, "FFFFFF" if k == 1 else "FF2F7A", rot=a)
        t.disc(x, y, 4.5, "FFD21F")
        fx, fy = x + 43, 128 - y
        rot = 0.35 if k % 2 else -0.35
        c, s = math.cos(rot), math.sin(rot)
        t.line([(fx - 20 * c, fy - 20 * s), (fx + 20 * c, fy + 20 * s)], 2.4, "13A85A")
        for j in range(7):
            q = -16 + 5.5 * j
            for side in (-1, 1):
                ang = rot + side * 1.1
                t.ellipse(fx + q * c + math.cos(ang) * 7, fy + q * s + math.sin(ang) * 7, 7.5, 2.4, "1FC46A", rot=ang)
    for (x, y) in t.scatter(4, 16, 46):
        r = float(t.rnd.uniform(-0.6, 0.6))
        t.ellipse(x, y, 9, 3.6, "FFE0EE", rot=r, a=0.9)
        t.line([(x - 10 * math.cos(r), y - 10 * math.sin(r)), (x + 8 * math.cos(r), y + 8 * math.sin(r))], 1.2, "FF8AB8")
    edges(t, "FFD0E6")


@trail
def t_lolly(t):      # a woven Andean blanket: bands, zig-zags and a row of diamonds
    t.a[:] = BASE_A + 0.12
    for (y, h, c) in ((12, 9, "FFD21F"), (116, 9, "FFD21F"), (25, 5, "18C2C2"), (103, 5, "18C2C2")):
        t.box(TW / 2, y, TW, h / 2, c)
    for yy in (40, 88):
        t.line([(x, yy + (6 if i % 2 else -6)) for i, x in enumerate(range(0, TW + 1, 16))], 4, "FFFFFF")
    for k in range(8):
        x = 16 + 32 * k
        t.poly([(0, 1), (0.75, 0), (0, -1), (-0.75, 0)], x, 64, "8A3CFF", scale=15)
        t.poly([(0, 1), (0.75, 0), (0, -1), (-0.75, 0)], x, 64, "FFD21F", scale=7)
        t.disc(x + 16, 64, 3.2, "FFFFFF")
    edges(t, "FFFFFF", w=3)


@trail
def t_shelby(t):     # turtle-shell hex plates (ten across, so the tile wraps) with a few golden ones
    s = TW / (10 * math.sqrt(3))
    for j in range(-1, 7):
        for i in range(-1, 11):
            x = i * s * math.sqrt(3) + (s * math.sqrt(3) / 2 if j % 2 else 0); y = j * s * 1.5 + 4
            hexagon(t, x % TW, y, s * 0.94, "0B5A2C", rot=math.pi / 6)
            hexagon(t, x % TW, y, s * 0.66, "FFD23A" if (i * 7 + j * 3) % 9 == 0 else "5CD87A", rot=math.pi / 6)
    t.a[:] = np.minimum(t.a, 0.86)
    edges(t, "FFF0A0")


@trail
def t_swirl(t):      # glittery snail slime: glossy sheen streaks, little swirls and sparkles
    for (x, y) in t.scatter(5, 10, 40):
        t.capsule(x, y, float(t.rnd.uniform(18, 34)), 2.2, "FFFFFF", a=0.55)
    for k in range(3):
        cx = 44 + k * TW / 3; cy = 40 if k % 2 else 88
        pts = [(cx + (1.5 + 11.5 * i / 39) * math.cos(5.0 * math.pi * i / 39), cy + (1.5 + 11.5 * i / 39) * math.sin(5.0 * math.pi * i / 39)) for i in range(40)]
        t.line(pts, 3.4, "FF5FA8")
    for i, (x, y) in enumerate(t.scatter(9, 12, 22)):
        t.star(x, y, float(t.rnd.uniform(4, 7)), 1.8, 4, "FFF06A" if i % 2 else "FFFFFF", rot=float(t.rnd.uniform(0, 0.8)))
    edges(t, "E6FFF9")


@trail
def t_melon(t):      # watermelon: green rind edges with a pale band, red flesh full of seeds
    for y0, yb in ((8, 19.5), (120, 108.5)):
        t.box(TW / 2, y0, TW, 8, "1E9A3A")
        for k in range(16):
            t.capsule(8 + 16 * k, y0, 6, 2.2, "0B6A28")
        t.box(TW / 2, yb, TW, 3.5, "E8FFD6")
    for (x, y) in t.scatter(16, 30, 21):
        r = float(t.rnd.uniform(0, math.pi))
        t.ellipse(x, y, 5.2, 3.2, "1A0E10", rot=r)
        t.disc(x + 1.5 * math.cos(r + 1.4), y + 1.5 * math.sin(r + 1.4), 1.1, "FFFFFF", a=0.8)


@trail
def t_toasty(t):     # toast slices with butter, jam drops and crumbs
    for k in range(3):
        x = 40 + k * TW / 3; y = 40 if k % 2 else 88
        for dx in (-8, 8):
            t.disc(x + dx, y + 12, 9, "C8782A")
        t.box(x, y - 2, 17, 15, "C8782A", r=5)
        for dx in (-8, 8):
            t.disc(x + dx, y + 12, 6, "FFE3A8")
        t.box(x, y - 2, 13, 11, "FFE3A8", r=3)
        t.box(x + 2, y, 6, 5, "FFE14D", rot=0.35, r=1.5)
        jx, jy = x + 42, 128 - y
        t.disc(jx, jy, 7.5, "E8213A"); t.disc(jx - 2.5, jy + 2.5, 2.2, "FF9AAA")
    for (x, y) in t.scatter(10, 12, 18):
        t.box(x, y, 1.8, 1.4, "C8782A", rot=float(t.rnd.uniform(0, 3)), a=0.9)
    edges(t, "FFFFFF")


BASES.update(Raffi="FFD23A", Stompy="7AE65A", Flossy="FF6FAE", Lolly="FF2F5A", Shelby="0E6A36", Swirl="5FE3CF", Melon="FF3B55",
             Toasty="5CEBDC")
