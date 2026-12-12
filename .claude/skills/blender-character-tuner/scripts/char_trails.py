"""
Character trails (2026-12-11): Paper.io-style painted trail tiles for every shop character that is not a Pal (the Pals have theirs
in pals_trails.py). Same 256 x 128 tile contract and the same Unity shader (Pals/PaperTrail): x = along the trail (wraps),
y = across, alpha 0.62 = paint, 1.0 = a motif (glows / twinkles). Bold flat colours, outlined stickers, one idea per character.
The Totem and its hair variants keep their own trail (user, 2026-12-11) - never add them here.
Exec after lively_kit.py + pals_kit.py + pals_trails.py, then: paint_char_trails() or paint_char_trails("soul_fuzzo,hero_koi").
Writes Assets/Characters/Trails/Tiles/Trail_<skin id>.png and Assets/Characters/Trails/Editor/TrailTable.json (colours for
Unity's CharacterTrailBuilder: head / mid / tail of the runner's trail FX and the motif glow).
"""
import math, os, json
import numpy as np

CHAR_TRAIL_DIR = os.path.join(ROOT, r"Assets\Characters\Trails")
CT = {}


def ct(sid, base, mid, head="FFFFFF", glow=0.3):
    def deco(fn):
        CT[sid] = dict(fn=fn, base=base, mid=mid, head=head, glow=glow)
        return fn
    return deco


UP = -math.pi / 2          # turns a motif drawn upright (local +v) to face along the trail (+x), as the camera sees it


# ============================================================================================ helpers
def psdf(t, pts, cx, cy, rot=0.0, scale=1.0):
    u, v = t.local(cx, cy, rot)
    P = [(p[0] * scale, p[1] * scale) for p in pts]
    d = np.full(u.shape, 1e9, np.float32); sgn = np.ones(u.shape, np.float32)
    for i in range(len(P)):
        ax, ay = P[i]; bx, by = P[i - 1]
        ex, ey = bx - ax, by - ay
        wx, wy = u - ax, v - ay
        tt = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey + 1e-9), 0, 1)
        d = np.minimum(d, np.hypot(wx - ex * tt, wy - ey * tt))
        c1 = v >= ay; c2 = v < by; c3 = ex * wy > ey * wx
        sgn = np.where((c1 & c2 & c3) | (~c1 & ~c2 & ~c3), -sgn, sgn)
    return d * sgn


def opoly(t, pts, cx, cy, col, line="1A1A2A", w=2.2, rot=0.0, scale=1.0, a=1.0):
    """an outlined sticker (the Paper.io pop)."""
    d = psdf(t, pts, cx, cy, rot, scale)
    if line:
        t.put(d - w, line, a)
    t.put(d, col, a)


def odisc(t, cx, cy, r, col, line="1A1A2A", w=2.2, a=1.0):
    if line:
        t.disc(cx, cy, r + w, line, a)
    t.disc(cx, cy, r, col, a)


def ell_ring(t, cx, cy, rx, ry, w, col, rot=0.0, a=1.0):
    u, v = t.local(cx, cy, rot)
    k = np.hypot(u / rx, v / ry)
    t.put(np.abs(k - 1) * min(rx, ry) - w / 2, col, a)


def to_world(cx, cy, rot):
    c, s = math.cos(rot), math.sin(rot)
    return lambda u, v: (cx + u * c - v * s, cy + u * s + v * c)


def spiral(t, cx, cy, r1, turns, w, col, r0=1.5, a0=0.0, a=1.0, flip=1):
    n = int(18 * turns) + 4
    pts = []
    for i in range(n):
        f = i / (n - 1)
        ang = a0 + flip * 2 * math.pi * turns * f
        r = r0 + (r1 - r0) * f
        pts.append((cx + r * math.cos(ang), cy + r * math.sin(ang)))
    t.line(pts, w, col, a)


def wave(t, y, amp, waves, w, col, phase=0.0, a=1.0):
    t.line([(x, y + amp * math.sin(x / TW * 2 * math.pi * waves + phase)) for x in np.linspace(0, TW, 65)], w, col, a)


def zigzag(t, y, amp, n, w, col, a=1.0):
    t.line([(i * TW / (2 * n), y + (amp if i % 2 else -amp)) for i in range(2 * n + 1)], w, col, a)


def cloud(t, cx, cy, s, col, a=1.0):
    for (dx, dy, r) in ((-0.55, -0.1, 0.42), (0.0, 0.15, 0.55), (0.55, -0.05, 0.45), (0.0, -0.25, 0.42), (-0.3, -0.3, 0.36), (0.32, -0.3, 0.36)):
        t.disc(cx + dx * s, cy + dy * s, r * s, col, a)


BOLT = [(-0.15, 1.0), (0.35, 1.0), (0.05, 0.15), (0.42, 0.15), (-0.25, -1.0), (-0.02, -0.12), (-0.38, -0.12)]
DIAMOND = [(0, 1), (0.62, 0), (0, -1), (-0.62, 0)]
CROWN = [(-1, -0.6), (1, -0.6), (1, 0.55), (0.5, 0.05), (0, 0.75), (-0.5, 0.05), (-1, 0.55)]
ARROW = [(0, 1), (0.75, 0.15), (0.3, 0.15), (0.3, -0.9), (-0.3, -0.9), (-0.3, 0.15), (-0.75, 0.15)]
CURSOR = [(0, 0), (0, -1.0), (0.26, -0.76), (0.46, -1.16), (0.62, -1.08), (0.43, -0.7), (0.76, -0.7)]
CHEVRON = [(-0.6, -1.0), (0.0, -1.0), (0.6, 0.0), (0.0, 1.0), (-0.6, 1.0), (0.0, 0.0)]


def drip(t, x, from_high, ln, w, col, a=1.0):
    y0 = TH - 5 if from_high else 5
    yd = y0 - ln if from_high else y0 + ln
    t.line([(x, y0), (x, yd)], w, col, a)
    t.disc(x, yd, w * 0.78, col, a)


def flower(t, cx, cy, r, petal, centre, k=5, rot=0.0, a=1.0):
    for i in range(k):
        ang = rot + 2 * math.pi * i / k
        t.ellipse(cx + r * 0.62 * math.cos(ang), cy + r * 0.62 * math.sin(ang), r * 0.62, r * 0.4, petal, rot=ang, a=a)
    t.disc(cx, cy, r * 0.36, centre, a)


def leafy(t, cx, cy, ln, w, rot, col, vein=None, a=1.0):
    t.ellipse(cx, cy, ln, w, col, rot=rot, a=a)
    if vein:
        c, s = math.cos(rot), math.sin(rot)
        t.line([(cx - ln * 0.8 * c, cy - ln * 0.8 * s), (cx + ln * 0.8 * c, cy + ln * 0.8 * s)], 1.2, vein, a)


def feather(t, cx, cy, ln, rot, col, tip=None, quill="FFFFFF"):
    c, s = math.cos(rot), math.sin(rot)
    t.ellipse(cx, cy, ln, ln * 0.32, col, rot=rot)
    if tip:
        t.ellipse(cx + ln * 0.6 * c, cy + ln * 0.6 * s, ln * 0.42, ln * 0.26, tip, rot=rot)
    t.line([(cx - ln * 1.2 * c, cy - ln * 1.2 * s), (cx + ln * 0.85 * c, cy + ln * 0.85 * s)], 1.3, quill)


def moon(t, cx, cy, r, col, bg, rot=0.6):
    t.disc(cx, cy, r, col)
    t.disc(cx + r * 0.45 * math.cos(rot), cy + r * 0.45 * math.sin(rot), r * 0.85, bg, a=1.0)


def gear(t, cx, cy, r, col, hole, teeth=8, rot=0.0):
    for i in range(teeth):
        ang = rot + 2 * math.pi * i / teeth
        t.box(cx + r * math.cos(ang), cy + r * math.sin(ang), r * 0.24, r * 0.2, col, rot=ang, r=1.0)
    t.disc(cx, cy, r * 0.92, col)
    t.disc(cx, cy, r * 0.36, hole)


def hexagon2(t, x, y, r, col, rot=0.0, a=1.0):
    t.poly([(math.cos(rot + i * math.pi / 3), math.sin(rot + i * math.pi / 3)) for i in range(6)], x, y, col, scale=r, a=a)


def kerbs(t, c1, c2, h=6, n=16):
    for y in (h, TH - h):
        for i in range(n):
            t.box(TW / n * (i + 0.5), y, TW / n / 2 + 0.3, h, c1 if i % 2 else c2)


def tyre_band(t, y, col, tread, hh=12):
    t.box(TW / 2, y, TW / 2 + 2, hh, col)
    for k in range(TW // 16):
        t.poly(CHEVRON, 8 + 16 * k, y, tread, scale=hh * 0.7)


def spots(t, n, col, rmin, rmax, margin=12, mind=30, seed_off=0):
    for i, (x, y) in enumerate(t.scatter(n, margin, mind)):
        t.poly(blob(1.0, 16, 7 + i + seed_off, 0.3), x, y, col, rot=float(t.rnd.uniform(0, 3)), scale=float(t.rnd.uniform(rmin, rmax)))


def sparkles(t, n, cols, rmin=4, rmax=7, margin=10, mind=20):
    for i, (x, y) in enumerate(t.scatter(n, margin, mind)):
        t.star(x, y, float(t.rnd.uniform(rmin, rmax)), 1.7, 4, cols[i % len(cols)], rot=float(t.rnd.uniform(0, 0.8)))


def row(n, y_hi=40, y_lo=88, x0=None):
    """n motif slots evenly along the tile, alternating across."""
    step = TW / n
    return [((x0 if x0 is not None else step / 2) + i * step, y_hi if i % 2 else y_lo) for i in range(n)]


# ============================================================================================ Soul cubes
@ct("soul_parcel", "D9A060", "F2D29A", glow=0.25)
def t_parcel(t):      # packing tape, this-way-up arrows, heart stamps
    t.box(TW / 2, 64, TW, 13, "F2D29A")
    for y in (56, 72):
        t.box(TW / 2, y, TW, 1.2, "C8A060")
    for (x, y) in row(4, 30, 98):
        opoly(t, ARROW, x, y, "6A4020", line=None, rot=UP, scale=11)
    for i in range(4):
        x = TW / 8 + i * TW / 4
        t.box(x, 64, 9, 7, "E8414A", rot=0.15, r=1.5)
        t.heart(x, 64, 5, "FFFFFF", rot=UP)
    edges(t, "F2D8B0")


@ct("soul_gloop", "9EDB52", "C8FF7A", glow=0.3)
def t_gloop(t):       # dripping goo from both edges, bubbles, nervous sweat drops
    for i in range(8):
        x = 16 + 32 * i
        drip(t, x, i % 2 == 0, float(t.rnd.uniform(14, 30)), 7, "C8FF7A")
    for (x, y) in t.scatter(7, 30, 28):
        r = float(t.rnd.uniform(4, 8))
        t.ring(x, y, r, 2.2, "F2FFD6"); t.disc(x - r * 0.35, y + r * 0.35, r * 0.25, "FFFFFF")
    for (x, y) in t.scatter(3, 40, 60):
        t.poly([(0, 1.0), (0.55, -0.2), (0.4, -0.6), (0, -0.78), (-0.4, -0.6), (-0.55, -0.2)], x, y, "BFF4FF", rot=UP, scale=7)
    edges(t, "D8FF9A")


@ct("soul_blorp", "FF7FBD", "FFB8DC", glow=0.35)
def t_blorp(t):       # bubblegum bubbles and the POP bursts
    for (x, y) in row(4, 40, 88):
        t.disc(x, y, 15, "FFB8DC"); t.disc(x - 5, y + 5, 4, "FFFFFF"); t.ring(x, y, 15, 2, "FF4FA0")
    for (x, y) in row(4, 88, 40, x0=TW / 8 + TW / 8):
        t.star(x, y, 12, 5, 8, "FFFFFF", rot=0.2)
        t.star(x, y, 7, 3.2, 8, "FF4FA0", rot=0.2)
    for (x, y) in t.scatter(8, 10, 18):
        t.disc(x, y, 2.4, "FFE0F0")
    edges(t, "FFD0E8")


@ct("soul_fuzzo", "FF8C4D", "FFC08A", glow=0.3)
def t_fuzzo(t):       # fluffy fur scallops on both edges, fur tufts and hugs (hearts)
    for y in (6, TH - 6):
        for i in range(16):
            t.disc(8 + 16 * i, y, 9, "FFD2A8")
    for (x, y) in row(4, 42, 86):
        cloud(t, x, y, 14, "FFC08A")
    for (x, y) in row(4, 86, 42, x0=TW / 4):
        t.heart(x, y, 10, "FFFFFF", rot=UP)
        t.heart(x, y, 6, "FF4F7A", rot=UP)


@ct("soul_fizzo", "4CA3FA", "DFF4FF", glow=0.35)
def t_fizzo(t):       # soda fizz bubbles + mischief sparks
    for (x, y) in t.scatter(16, 10, 18):
        r = float(t.rnd.uniform(2.5, 8))
        t.ring(x, y, r, 1.8, "DFF4FF"); t.disc(x - r * 0.4, y + r * 0.4, max(1.0, r * 0.22), "FFFFFF")
    for (x, y) in row(4, 36, 92):
        opoly(t, BOLT, x, y, "FFE14D", line="1A3A8A", w=1.8, rot=UP + 0.4, scale=11)
    edges(t, "BFE6FF")


@ct("soul_pip", "FF9E4D", "FFC890", glow=0.25)
def t_pip(t):         # a knitted scarf: V stitches in rows, ribbed edges, little hearts
    for y in (34, 94):
        t.box(TW / 2, y, TW, 9, "FFF0D8")
    for j in range(7):
        y = 22 + j * 14
        for i in range(12):
            x = 10.67 + 21.33 * i
            col = "FFB070" if j % 3 else "FF8A3A"
            t.capsule(x - 3, y + 3.5, 7.5, 2.8, col, rot=-0.55, a=0.85)
            t.capsule(x + 3, y + 3.5, 7.5, 2.8, col, rot=0.55, a=0.85)
    for (x, y) in row(4, 34, 94):
        t.heart(x, y, 10, "FF4F6D", rot=UP)
    for (x, y) in row(4, 94, 34, x0=TW / 4):
        t.disc(x, y, 4.5, "7ACBFF")
    for y in (4, TH - 4):
        for i in range(32):
            t.box(4 + 8 * i, y, 2.2, 4, "FFF0D8")

@ct("soul_slurp", "4CD6E6", "FF9AC8", glow=0.3)
def t_slurp(t):       # melting ice cream: pink and white drips, sprinkles, popsicle sticks
    for i in range(10):
        x = 13 + 25.6 * i
        drip(t, x, i % 2 == 0, float(t.rnd.uniform(16, 34)), 9, "FF9AC8" if i % 4 < 2 else "FFFFFF")
    cols = ("FFD21F", "FF5FA8", "FFFFFF", "7CFF4F", "6E5CFF")
    for i, (x, y) in enumerate(t.scatter(16, 40, 14)):
        t.capsule(x, y, 6, 2.0, cols[i % 5], rot=float(t.rnd.uniform(0, math.pi)))
    for (x, y) in row(2, 64, 64, x0=TW / 4):
        t.box(x, y, 12, 3.2, "E8C08A", r=3)


@ct("soul_fuzzle", "B98AF5", "F4EAFF", glow=0.3)
def t_fuzzle(t):      # soft clouds, shy little hearts, hello waves
    for (x, y) in row(3, 40, 88):
        cloud(t, x, y, 15, "F4EAFF")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        t.line([(x - 12 + 4 * k, y + (3 if k % 2 else -3)) for k in range(7)], 2.6, "FFFFFF")
        t.heart(x + 16, y, 6, "FF7FC0", rot=UP)
    edges(t, "E8DCFF")


@ct("soul_zuri", "F573C7", "FFE680", head="FFF6D6", glow=0.45)
def t_zuri(t):        # glam: kiss marks, gems and gold sparkles
    for (x, y) in row(4, 40, 88):
        t.ellipse(x, y - 4, 10, 4.5, "C8105A")
        t.ellipse(x - 4.5, y + 3, 6, 4, "C8105A", rot=0.35); t.ellipse(x + 4.5, y + 3, 6, 4, "C8105A", rot=-0.35)
        t.line([(x - 9, y), (x + 9, y)], 1.2, "F573C7")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        opoly(t, DIAMOND, x, y, "BFF4FF", line="FFFFFF", w=1.6, rot=UP, scale=10)
    sparkles(t, 8, ("FFE680", "FFFFFF"))
    edges(t, "FFD84A")


@ct("soul_momo", "FF9EB3", "FFFFFF", glow=0.3)
def t_momo(t):        # kitty paws and yarn balls
    for (x, y) in row(5, 42, 86):
        t.paw(x, y, 18, "FFFFFF", rot=-math.pi / 2)
    for (x, y) in row(2, 64, 64, x0=TW / 10 + TW / 4):
        t.disc(x, y, 11, "B88CFF")
        for k in range(3):
            ell_ring(t, x, y, 10, 4.5, 1.4, "E6D8FF", rot=0.6 * k)
        t.line([(x + 10, y), (x + 20, y + 6), (x + 28, y + 2)], 1.4, "B88CFF")
    edges(t, "FFE0E8")


@ct("soul_nori", "5A66D8", "C8D0FF", head="FFF6C8", glow=0.45)
def t_nori(t):        # a sleepy night: crescent moons, stars and little pillow clouds
    for (x, y) in row(3, 40, 88):
        moon(t, x, y, 13, "FFE680", "5A66D8")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        cloud(t, x, y, 11, "C8D0FF")
    sparkles(t, 10, ("FFFFFF", "FFE680"), 3.5, 6)
    edges(t, "C8D0FF")


@ct("soul_heech", "ED6B45", "FFFFFF", head="FFF0C8", glow=0.35)
def t_heech(t):       # jaws on both edges, tribal eye glyphs and dots down the middle
    for y0, sgn in ((0, 1), (TH, -1)):
        t.box(TW / 2, y0 + sgn * 5, TW, 5, "2A0E0A")
        for i in range(16):
            t.poly([(-0.5, 0), (0.5, 0), (0, 1)], 8 + 16 * i, y0 + sgn * 8, "FFFFFF", rot=0 if sgn > 0 else math.pi, scale=13)
    for (x, y) in row(4, 64, 64):
        t.poly([(-1, 0), (0, 0.6), (1, 0), (0, -0.6)], x, y, "2A0E0A", scale=16)
        t.ellipse(x, y, 11, 6, "FFFFFF"); t.disc(x, y, 4, "2A0E0A"); t.disc(x - 1.2, y + 1.2, 1.2, "FFFFFF")
    for i in range(4):
        x = TW / 8 + TW / 4 * i + TW / 8
        for dy in (-8, 0, 8):
            t.disc(x, 64 + dy, 2.2, "FFD84A")


@ct("soul_bloom", "7FE05A", "FFB0D0", glow=0.35)
def t_bloom(t):       # a flowering vine
    wave(t, 64, 14, 2, 3.4, "2E8A2A")
    for i in range(8):
        x = 16 + 32 * i
        y = 64 + 14 * math.sin(x / TW * 4 * math.pi)
        side = 1 if i % 2 else -1
        leafy(t, x + 4, y + side * 9, 8, 3.5, side * 0.9, "2E9A2E", vein="8AE86A")
    for i, (x, y) in enumerate(row(4, 28, 100)):
        flower(t, x, y, 12, ("FF6FA8", "FFFFFF", "FFD21F", "C08AFF")[i % 4], "FFD21F" if i % 4 != 2 else "FF8A1A")
    edges(t, "D8FFC0")


@ct("soul_duo", "2FD3B0", "FF6A3A", glow=0.35)
def t_duo(t):         # tribal feathers and jade eye glyphs
    for i, (x, y) in enumerate(row(4, 40, 88)):
        feather(t, x, y, 15, 0.3 if i % 2 else -0.3, "FFFFFF", tip="FF6A3A" if i % 2 else "FFD21F", quill="1A4A40")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        opoly(t, DIAMOND, x, y, "0E8A6A", line="FFFFFF", w=2.0, rot=0, scale=12)
        t.disc(x, y, 3.2, "FFD21F")
    edges(t, "BFFFF0")


@ct("soul_jinx", "FF6B8C", "3FE8FF", glow=0.4)
def t_jinx(t):        # cyan lightning marks and smirks
    for row_y in (36, 92):
        x0 = float(t.rnd.uniform(0, 30))
        t.line([(x0 + 16 * k, row_y + (7 if k % 2 else -7)) for k in range(17)], 4, "3FE8FF")
    for (x, y) in row(4, 64, 64):
        u = to_world(x, y, UP)
        pts = [u(-8 + 2 * k, 2.5 * ((k - 4) / 4) ** 2 + (1.5 if k > 5 else 0)) for k in range(9)]
        t.line(pts, 2.6, "FFFFFF")
    edges(t, "3FE8FF")


@ct("soul_solara", "FFC21F", "FF7A1A", head="FFF6C8", glow=0.45)
def t_solara(t):      # sunbursts and diagonal rays
    for i in range(16):
        t.box(8 + 16 * i, 64, 3.5, 70, "FFE47A", rot=0.5, a=0.9)
    for (x, y) in row(3, 64, 64):
        for k in range(10):
            ang = k * math.pi / 5
            t.poly([(0.0, -0.32), (1.0, 0.0), (0.0, 0.32)], x + 17 * math.cos(ang), y + 17 * math.sin(ang), "FF7A1A", rot=ang, scale=10)
        odisc(t, x, y, 13, "FFF2A8", line="FF7A1A", w=2.6)
    edges(t, "FFF2A8")


@ct("soul_glacio", "7DCBFF", "E6F8FF", glow=0.45)
def t_glacio(t):      # ice crystal shards and frost
    for (x, y) in row(3, 40, 88):
        for k in range(6):
            ang = k * math.pi / 3
            ex, ey = x + 13 * math.cos(ang), y + 13 * math.sin(ang)
            t.line([(x, y), (ex, ey)], 2.6, "FFFFFF")
            for f in (0.55, 0.8):
                bx, by = x + 13 * f * math.cos(ang), y + 13 * f * math.sin(ang)
                for side in (-1, 1):
                    t.line([(bx, by), (bx + 4.5 * math.cos(ang + side * 0.8), by + 4.5 * math.sin(ang + side * 0.8))], 1.8, "FFFFFF")
        t.disc(x, y, 3, "BFEFFF")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        for k, (dx, sc, r) in enumerate(((-7, 10, 0.35), (0, 15, 0.0), (7, 10, -0.35))):
            opoly(t, [(0, 1.0), (0.32, 0.55), (0.32, -0.8), (-0.32, -0.8), (-0.32, 0.55)], x - 4, y + dx, "E6F8FF", line="3A8AE8", w=1.4,
                  rot=UP + r, scale=sc)
    for (x, y) in t.scatter(8, 10, 18):
        t.star(x, y, 3.5, 1.2, 4, "FFFFFF")
    edges(t, "E6F8FF")

# ============================================================================================ Heroes
@ct("hero_grin", "3E3E52", "FFFFFF", glow=0.35)
def t_grin(t):        # big toothy grins and little top hats
    for (x, y) in row(4, 40, 88):
        odisc(t, x, y, 13, "FFE14D", line="FF3F8E", w=2.2)
        u = to_world(x, y, UP)
        for sx in (-4.5, 4.5):
            ex, ey = u(sx, 4)
            t.ellipse(ex, ey, 1.8, 2.8, "1A1A24", rot=UP)
        mouth = [u(-8 + 16 * f, -2 - 6.5 * math.sin(math.pi * f)) for f in np.linspace(0, 1, 9)]
        cx, cy = u(0, -2)
        opoly(t, [(px - cx, py - cy) for (px, py) in mouth], cx, cy, "FFFFFF", line="1A1A24", w=1.4)
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        u = to_world(x, y, UP)
        bx, by = u(0, -6)
        t.box(bx, by, 13, 2.2, "1A1A24", rot=UP, r=1)
        cx, cy = u(0, 2)
        t.box(cx, cy, 8, 7.5, "1A1A24", rot=UP, r=1.5)
        sx, sy = u(0, -2.5)
        t.box(sx, sy, 8.2, 2.2, "FF3F8E", rot=UP)
    edges(t, "FF3F8E")

@ct("hero_grump", "EC4472", "FFFFFF", glow=0.35)
def t_grump(t):       # angry steam puffs and cross marks
    for (x, y) in row(4, 40, 88):
        cloud(t, x, y, 12, "5A2A3A")
        cloud(t, x - 1.5, y + 1.5, 10, "7A3A4E")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        for k in range(4):
            ang = k * math.pi / 2 + math.pi / 4
            t.line([(x + 12 * math.cos(ang + 0.42), y + 12 * math.sin(ang + 0.42)), (x + 5 * math.cos(ang), y + 5 * math.sin(ang)),
                    (x + 12 * math.cos(ang - 0.42), y + 12 * math.sin(ang - 0.42))], 3.4, "FF2A4A")
    edges(t, "FFB0C8")

@ct("hero_squish", "FFE23A", "FF8A1A", glow=0.35)
def t_squish(t):      # bouncy springs and impact stars
    for (x, y) in row(4, 40, 88):
        t.line([(x - 14 + 4 * k, y + (8 if k % 2 else -8)) for k in range(8)], 3.2, "FF8A1A")
        t.box(x - 16, y, 2.2, 10, "FF8A1A"); t.box(x + 16, y, 2.2, 10, "FF8A1A")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        t.star(x, y, 12, 6, 8, "FFFFFF", rot=0.2)
        t.star(x, y, 6, 3, 8, "FF8A1A", rot=0.2)
    edges(t, "FFF6B0")


@ct("hero_dozer", "EDB52B", "2A2A34", glow=0.25)
def t_dozer(t):       # caterpillar tracks + hazard stripes down the middle
    for y in (20, 108):
        t.box(TW / 2, y, TW / 2 + 2, 13, "3A3A48")
        for k in range(16):
            t.box(8 + 16 * k, y, 4.5, 11, "5A5A6A", r=1)
    for k in range(16):
        t.box(8 + 16 * k, 64, 4, 18, "1A1A24", rot=0.6)
    t.box(TW / 2, 45, TW, 1.6, "1A1A24"); t.box(TW / 2, 83, TW, 1.6, "1A1A24")


@ct("hero_tubey", "2ED3BF", "FFFFFF", glow=0.35)
def t_tubey(t):       # test-card colour bars, play buttons and static
    bars = ("FFFFFF", "FFE14D", "3FE8FF", "4CFF7A", "FF4FD8", "FF3B4E", "3A5AFF")
    for (x, y) in row(3, 40, 88):
        for i, c in enumerate(bars):
            t.box(x - 15 + 5 * i, y, 2.5, 14, c)
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        odisc(t, x, y, 11, "FFFFFF", line="1A3A3A", w=2)
        t.poly([(0, 0.8), (0.7, -0.45), (-0.7, -0.45)], x, y, "FF3B4E", rot=UP, scale=8)
    for (x, y) in t.scatter(14, 8, 12):
        t.box(x, y, 1.2, 1.2, "1A3A3A" if t.rnd.uniform() < 0.5 else "FFFFFF", a=0.9)
    edges(t, "BFFFF6")


@ct("hero_cotton", "FF8FC7", "9FDFFF", glow=0.35)
def t_cotton(t):      # cotton candy clouds (pink and baby blue) with sugar sparkles
    for i, (x, y) in enumerate(row(4, 40, 88)):
        cloud(t, x, y, 15, "FFD6EC" if i % 2 else "BFEFFF")
        spiral(t, x, y, 9, 1.4, 1.8, "FFFFFF", a=0.8)
    sparkles(t, 10, ("FFFFFF", "9FDFFF"), 3, 5)
    edges(t, "FFE0F0")


@ct("hero_funk", "7A2BE3", "FFD21F", glow=0.45)
def t_funk(t):        # vinyl records, music notes, disco sparkles
    for i, (x, y) in enumerate(row(3, 40, 88)):
        t.disc(x, y, 16, "16101E")
        for r in (8, 11, 14):
            t.ring(x, y, r, 0.8, "4A3A5A")
        t.disc(x, y, 5.5, ("FFD21F", "FF4FA3", "3FE8FF")[i % 3]); t.disc(x, y, 1.4, "16101E")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        u = to_world(x, y, UP)
        hx, hy = u(-3, -5)
        t.ellipse(hx, hy, 4.5, 3.4, "FFD21F", rot=UP + 0.4)
        sx, sy = u(1, 0)
        t.box(sx, sy, 1.2, 9, "FFD21F", rot=UP)
        fx, fy = u(4, 8)
        t.capsule(fx, fy, 6, 1.8, "FFD21F", rot=UP - 0.9)
    sparkles(t, 7, ("FFFFFF", "FF4FA3"), 3.5, 6)
    edges(t, "FFD21F")


@ct("hero_kasa", "3EC83A", "FF3B4E", glow=0.35)
def t_kasa(t):        # paper umbrellas, raindrops and falling leaves
    for i, (x, y) in enumerate(row(3, 40, 88)):
        u = to_world(x, y, UP)
        dome = [u(14 * math.cos(math.pi * k / 10), 14 * math.sin(math.pi * k / 10)) for k in range(11)]
        t.poly([(p[0] - x, p[1] - y) for p in dome], x, y, "FF3B4E" if i % 2 else "FFFFFF")
        for k in (2, 5, 8):
            px, py = dome[k]
            t.line([(x, y), (px, py)], 1.2, "8A1A1A" if i % 2 == 0 else "FFFFFF")
        hx, hy = u(0, -13)
        t.line([(x, y), (hx, hy)], 2, "6A3A1A")
    for (x, y) in t.scatter(7, 12, 22):
        t.poly([(0, 1.0), (0.5, -0.2), (0, -0.7), (-0.5, -0.2)], x, y, "BFEAFF", rot=UP + math.pi, scale=5)
    for (x, y) in t.scatter(4, 16, 40):
        leafy(t, x, y, 7, 3.2, float(t.rnd.uniform(0, 3)), "FFD21F")
    edges(t, "D0FFC0")


@ct("hero_nyx", "2E1850", "FF4FA3", head="FFE6F2", glow=0.5)
def t_nyx(t):         # neon pink paws on a night sky, cat eyes and moons
    for (x, y) in row(5, 42, 86):
        t.paw(x, y, 17, "FF4FA3", rot=-math.pi / 2)
    for (x, y) in row(2, 64, 64, x0=TW / 10 + TW / 4):
        t.ellipse(x, y, 11, 6.5, "FFE14D"); t.ellipse(x, y, 1.8, 6, "1A0A2A")
    sparkles(t, 8, ("FFFFFF", "C8A0FF"), 3, 5)
    edges(t, "FF4FA3")


@ct("hero_sparta", "C81E3A", "FFD24A", glow=0.35)
def t_sparta(t):      # Greek key borders, round shields and spears
    for y0 in (14, TH - 14):
        pts = []
        for k in range(17):
            x = k * 16
            pts += [(x, y0 - 6), (x + 10, y0 - 6), (x + 10, y0 + 6), (x + 4, y0 + 6), (x + 4, y0)]
        t.line(pts + [(TW, y0 - 6)], 2.6, "FFD24A")
    for (x, y) in row(3, 64, 64):
        odisc(t, x, y, 14, "FFD24A", line="7A0A1A", w=2.2)
        t.star(x, y, 8, 3.4, 5, "C81E3A", rot=UP)
    for (x, y) in row(3, 64, 64, x0=TW / 3):
        t.line([(x - 18, y), (x + 12, y)], 2.2, "FFF2C8")
        t.poly([(0, 1), (0.4, 0), (0, -0.4), (-0.4, 0)], x + 15, y, "FFD24A", rot=UP, scale=7)


@ct("hero_jade", "34C02A", "D8FFC0", glow=0.35)
def t_jade(t):        # jade discs and curling spirals
    for (x, y) in row(4, 40, 88):
        t.disc(x, y, 13, "B8FFA0"); t.disc(x, y, 5, "34C02A"); t.ring(x, y, 10, 1.4, "7AE65A")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        spiral(t, x, y, 11, 1.6, 2.6, "FFFFFF")
    edges(t, "D8FFC0")


@ct("hero_ash", "E6E2EE", "6A6680", head="FFFFFF", glow=0.35)
def t_ash(t):         # curling smoke and a few embers
    for (x, y) in row(4, 40, 88):
        spiral(t, x, y, 13, 1.3, 4, "6A6680", a0=1.0)
        spiral(t, x + 11, y + 9, 8, 1.0, 3, "8A86A0", a0=2.0, flip=-1)
    for (x, y) in t.scatter(10, 10, 20):
        t.disc(x, y, float(t.rnd.uniform(2.4, 4)), "FF5A1A" if t.rnd.uniform() < 0.6 else "FFB01A")
    edges(t, "FFFFFF")


@ct("hero_raijin", "E3AC24", "2A1A4A", head="FFF6C8", glow=0.4)
def t_raijin(t):      # thunder drums (three-comma tomoe) and white bolts
    for (x, y) in row(3, 64, 64):
        odisc(t, x, y, 17, "FFF2C8", line="2A1A4A", w=2.4)
        for k in range(3):
            ang = k * 2 * math.pi / 3
            hx, hy = x + 7 * math.cos(ang), y + 7 * math.sin(ang)
            t.disc(hx, hy, 4.5, "2A1A4A")
            t.line([(x + 7 * math.cos(ang + 0.3 * j), y + 7 * math.sin(ang + 0.3 * j)) for j in range(6)], 2.6, "2A1A4A")
    for (x, y) in row(3, 64, 64, x0=TW / 3):
        opoly(t, BOLT, x, y + (22 if int(x) % 2 else -22), "FFFFFF", line="2A1A4A", w=1.8, rot=UP + 0.3, scale=12)
    edges(t, "FFF0B0")


@ct("hero_baron", "3FA9F5", "1A1A24", glow=0.3)
def t_baron(t):       # grand moustaches and monocles
    for (x, y) in row(3, 40, 88):
        u = to_world(x, y, UP)
        for sgn in (-1, 1):
            cx, cy = u(sgn * 7, 0)
            t.ellipse(cx, cy, 8.5, 4.2, "1A1A24", rot=UP + sgn * 0.25 + math.pi / 2)
            tx, ty = u(sgn * 15, 3)
            spiral(t, tx, ty, 4.2, 1.0, 2.4, "1A1A24", a0=0.0 if sgn > 0 else math.pi, flip=sgn)
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        t.ring(x, y, 9, 3, "FFD24A"); t.disc(x, y, 7.5, "DFF2FF", a=0.8)
        t.line([(x + 9, y), (x + 16, y + 6), (x + 24, y + 2)], 1.4, "FFD24A")
    edges(t, "DFF2FF")


@ct("hero_comet", "24308A", "7FE8FF", head="FFFFFF", glow=0.5)
def t_comet(t):       # comets streaking with tails, and stars
    for (x, y) in row(4, 40, 88):
        for k, (ln, r, a) in enumerate(((26, 6.5, 0.35), (18, 5, 0.6), (10, 4, 0.9))):
            t.capsule(x - ln / 2 - 2, y, ln, r, "7FE8FF", a=a)
        odisc(t, x, y, 6.5, "FFFFFF", line="7FE8FF", w=1.6)
    sparkles(t, 12, ("FFFFFF", "FFE680", "7FE8FF"), 3, 5.5)
    edges(t, "7FE8FF")


@ct("hero_koi", "F89520", "FFD08A", glow=0.3)
def t_koi(t):         # koi scales and a ripple
    s = 16
    for j in range(-1, 9):
        for i in range(-1, 17):
            x = i * s + (s / 2 if j % 2 else 0); y = j * s * 0.62 + 6
            t.disc(x % TW, y, s * 0.55, "FFB24A")
            t.ring(x % TW, y, s * 0.55, 1.6, "FFE6B0")
    t.a[:] = np.minimum(t.a, 0.84)
    for (x, y) in row(2, 64, 64, x0=TW / 4):
        t.ring(x, y, 12, 2.2, "FFFFFF"); t.ring(x, y, 6, 1.6, "FFFFFF")
    edges(t, "FFFFFF")


@ct("hero_volt", "FF40A0", "FFF23A", glow=0.5)
def t_volt(t):        # big yellow bolts and crackling zaps
    for (x, y) in row(4, 64, 64):
        opoly(t, BOLT, x, y, "FFF23A", line="FFFFFF", w=2.4, rot=UP + 0.25, scale=22)
    for (x, y) in t.scatter(8, 10, 22):
        t.line([(x - 6, y), (x - 2, y + 4), (x + 1, y - 3), (x + 6, y + 1)], 1.6, "FFFFFF")
    edges(t, "FFF23A")


@ct("hero_ember", "3A1A10", "FF7A1A", head="FFE680", glow=0.6)
def t_ember(t):       # glowing lava rivers through scorched rock, embers
    for yy, ph in ((40, 0.0), (88, 2.0)):
        pts = [(x, yy + 9 * math.sin(x / TW * 6 * math.pi + ph) + 4 * math.sin(x / TW * 14 * math.pi)) for x in np.linspace(0, TW, 65)]
        t.line(pts, 9, "FF5A1A"); t.line(pts, 3.6, "FFE680")
    for k in range(5):
        x = 26 + k * TW / 5
        t.line([(x, 40 + 9 * math.sin(x / TW * 6 * math.pi)), (x + 8, 62), (x + 4, 88 + 9 * math.sin(x / TW * 6 * math.pi + 2))], 3.2, "FF8A1A")
    for (x, y) in t.scatter(10, 8, 16):
        t.disc(x, y, float(t.rnd.uniform(1.4, 2.6)), "FFD23A")
    edges(t, "FF7A1A")


@ct("hero_crown", "7A1A5A", "FFD24A", head="FFF6C8", glow=0.45)
def t_crown(t):       # gold crowns and jewels on royal velvet
    for (x, y) in row(3, 40, 88):
        opoly(t, CROWN, x, y, "FFD24A", line="FFF2A8", w=1.4, rot=UP, scale=13)
        t.disc(x, y, 2.6, "FF3B5C")
    for i, (x, y) in enumerate(row(3, 88, 40, x0=TW / 3)):
        opoly(t, DIAMOND, x, y, ("3FE8FF", "FF3B5C", "4CFF7A")[i % 3], line="FFFFFF", w=1.6, rot=0, scale=9)
    for (x, y) in t.scatter(10, 8, 16):
        t.disc(x, y, 1.6, "FFD24A")
    edges(t, "FFD24A")


@ct("hero_scrappy", "EBA51C", "5A5A6A", glow=0.3)
def t_scrappy(t):     # gears, nuts and bolts, tidied in a row
    for i, (x, y) in enumerate(row(4, 40, 88)):
        gear(t, x, y, 12 if i % 2 else 9, "5A5A6A", "EBA51C", teeth=8, rot=0.3 * i)
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        hexagon2(t, x, y, 7, "8A8A9A"); t.disc(x, y, 2.6, "EBA51C")
        t.box(x + 13, y, 6, 2.2, "8A8A9A", r=1)
    edges(t, "FFE6A8")


# ============================================================================================ Lively
@ct("lv_shroom", "FF3B4F", "FFFFFF", glow=0.35)
def t_shroom(t):      # mushroom polka dots and little mushrooms
    for (x, y) in t.scatter(12, 10, 24):
        t.disc(x, y, float(t.rnd.uniform(3, 7)), "FFFFFF")
    for i, (x, y) in enumerate(row(3, 40, 88)):
        u = to_world(x, y, UP)
        cap = [u(12 * math.cos(math.pi * k / 12), 2 + 10 * math.sin(math.pi * k / 12)) for k in range(13)]
        sx, sy = u(0, -5)
        t.box(sx, sy, 3.5, 5, "FFF2DC", rot=UP, r=1.5)
        opoly(t, [(p[0] - x, p[1] - y) for p in cap], x, y, "FF8A1A" if i % 2 else "FFD21F", line="FFFFFF", w=1.6)
    edges(t, "FFFFFF")


@ct("lv_peeka", "FFD21F", "1E6AFF", glow=0.35)
def t_peeka(t):       # sonar pings, propellers and bubbles
    for (x, y) in row(3, 40, 88):
        for r in (5, 10, 15):
            t.ring(x, y, r, 2, "1E6AFF", a=1.0 - r / 30)
        t.disc(x, y, 2.6, "1E6AFF")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        for k in range(3):
            ang = k * 2 * math.pi / 3
            t.ellipse(x + 6 * math.cos(ang), y + 6 * math.sin(ang), 7, 3, "FFFFFF", rot=ang)
        t.disc(x, y, 2.6, "1E6AFF")
    for (x, y) in t.scatter(6, 10, 22):
        t.ring(x, y, 3, 1.2, "FFFFFF")
    edges(t, "FFF2A8")


@ct("lv_glim", "2A1A6A", "FFF06A", head="FFFBD6", glow=0.6)
def t_glim(t):        # the deep: glowing lure orbs, bubbles, a toothy grin
    for (x, y) in row(4, 40, 88):
        t.disc(x, y, 12, "4A3A9A", a=0.9); t.disc(x, y, 8, "FFF06A"); t.disc(x - 2.5, y + 2.5, 2.4, "FFFFFF")
        t.line([(x - 9, y - 4), (x - 17, y - 14)], 1.6, "B9A2FF")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        t.disc(x, y, 6, "4A3A9A", a=0.8); t.disc(x, y, 3.2, "7FE8FF")
        for k in range(6):
            ang = k * math.pi / 3
            t.disc(x + 9 * math.cos(ang), y + 9 * math.sin(ang), 1.4, "7FE8FF")
    for (x, y) in t.scatter(8, 10, 18):
        t.ring(x, y, float(t.rnd.uniform(2, 4)), 1.1, "7FE8FF")
    edges(t, "7B4DFF")


@ct("lv_inky", "8A3FFF", "FFB0E0", glow=0.35)
def t_inky(t):        # ink splats and curling tentacles with suckers
    for i, (x, y) in enumerate(row(3, 40, 88)):
        t.poly(blob(1.0, 20, 3 + i, 0.35), x, y, "2A0A5A", scale=12)
        for k in range(4):
            ang = 0.4 + k * 1.6
            t.disc(x + 18 * math.cos(ang), y + 18 * math.sin(ang), 2.6, "2A0A5A")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        pts = []
        for k in range(14):
            f = k / 13
            pts.append((x - 18 + 30 * f, y + 9 * math.sin(f * 4.2)))
        t.line(pts, 6, "C08AFF")
        for k in range(1, 13, 3):
            t.disc(pts[k][0], pts[k][1], 1.8, "FFB0E0")
    edges(t, "D8C0FF")


@ct("lv_knut", "FF7A1A", "FFD21F", glow=0.35)
def t_knut(t):        # viking shields, horns and braids
    for (x, y) in row(3, 40, 88):
        odisc(t, x, y, 14, "2E5AC8", line="FFD21F", w=2.4)
        t.box(x, y, 14, 2.4, "FFD21F"); t.box(x, y, 2.4, 14, "FFD21F")
        t.disc(x, y, 4, "D8E2F2")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        for sgn in (-1, 1):
            arc = [(x - 4 + 12 * f, y + sgn * (2 + 12 * f * f)) for f in np.linspace(0, 1, 7)]
            t.line(arc, 3.6, "FFF2DC")
    for i in range(16):
        t.ellipse(8 + 16 * i, 64, 6, 3.6, "C85A10" if i % 2 else "FFD21F", rot=0.5 if i % 2 else -0.5)
    edges(t, "FFD21F")


@ct("lv_mopsy", "5FF2D2", "FFFFFF", glow=0.3)
def t_mopsy(t):       # dog bones, paws and mop-fringe strands
    for (x, y) in row(3, 40, 88):
        t.capsule(x, y, 18, 3.4, "FFFFFF")
        for dx in (-10, 10):
            for dy in (-3.5, 3.5):
                t.disc(x + dx, y + dy, 4.2, "FFFFFF")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        t.paw(x, y, 15, "1E8A7A", rot=-math.pi / 2)
    for y in (6, TH - 6):
        for i in range(32):
            t.line([(4 + 8 * i, y - 4), (6 + 8 * i, y), (4 + 8 * i, y + 4)], 2.2, "FFFFFF")


@ct("lv_frizz", "FF3FA4", "FFE14D", glow=0.4)
def t_frizz(t):       # frizzy loop-de-loop curls
    for yy, col, ph in ((40, "FFE14D", 0.0), (88, "FFFFFF", 1.6)):
        pts = [(x + 8 * math.cos(x / TW * 24 * math.pi + ph), yy + 10 * math.sin(x / TW * 24 * math.pi + ph)) for x in np.linspace(-8, TW + 8, 420)]
        t.line(pts, 2.8, col)
    sparkles(t, 8, ("FFFFFF", "7FE8FF"), 3.5, 6, margin=56, mind=24)
    edges(t, "FFE14D")


@ct("lv_orbit", "1A2A6A", "FF7A1A", head="FFF2D8", glow=0.5)
def t_orbit(t):       # ringed planets, stars and a little rocket
    for i, (x, y) in enumerate(row(3, 40, 88)):
        t.disc(x, y, 10, ("FF7A1A", "3FE8FF", "FF4FA3")[i % 3])
        ell_ring(t, x, y, 17, 5, 2.4, "FFE680", rot=0.35)
        t.disc(x - 3, y + 3, 2.4, "FFFFFF", a=0.7)
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        opoly(t, [(0, 1.0), (0.35, 0.4), (0.35, -0.5), (0.6, -0.9), (-0.6, -0.9), (-0.35, -0.5), (-0.35, 0.4)], x, y, "FFFFFF",
              line="FF3B4E", w=1.6, rot=UP, scale=12)
        t.capsule(x - 15, y, 6, 2.6, "FFD21F")
    sparkles(t, 10, ("FFFFFF", "FFE680"), 2.5, 4.5)
    edges(t, "FF7A1A")


# ============================================================================================ Screen characters
@ct("computerguy", "4FC3FF", "FFFFFF", glow=0.3)
def t_computerguy(t):  # pixel windows, cursors and a cable
    wave(t, 64, 10, 2, 3, "1A3A6A")
    for (x, y) in row(3, 40, 88):
        t.box(x, y, 15, 12, "1A3A6A", r=1.5); t.box(x, y - 1.5, 13, 9, "FFFFFF")
        t.box(x, y + 9.5, 13, 1.6, "1A3A6A")
        for k in range(3):
            t.disc(x - 9 + 3.4 * k, y + 9.5, 1, ("FF5A5A", "FFD21F", "4CFF7A")[k])
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        opoly(t, CURSOR, x, y + 6, "FFFFFF", line="1A1A2A", w=1.6, rot=0.0, scale=14)
    edges(t, "DFF4FF")


@ct("greenscreen", "06140C", "4CFF7A", head="DFFFE6", glow=0.55)
def t_greenscreen(t):  # binary rain on a terminal and a blinking block
    for j in range(5):
        y = 18 + j * 23
        for i in range(12):
            x = 10 + i * TW / 12 + (8 if j % 2 else 0)
            if t.rnd.uniform() < 0.5:
                ell_ring(t, x, y, 5, 3.2, 1.8, "4CFF7A", rot=0.0)
            else:
                t.box(x, y, 5, 1.2, "4CFF7A")
    for (x, y) in row(2, 64, 64, x0=TW / 4):
        t.box(x, y, 4, 6, "4CFF7A")
    edges(t, "4CFF7A")


@ct("neonbyte", "2A0A4A", "FF4FD8", head="FFE6FA", glow=0.6)
def t_neonbyte(t):    # synthwave: a neon grid and striped sunsets
    for k in range(8):
        t.box(16 + 32 * k, 64, 1.0, 64, "FF4FD8", a=0.85)
    for y in (24, 44, 64, 84, 104):
        t.box(TW / 2, y, TW, 0.9, "FF4FD8", a=0.85)
    for (x, y) in row(2, 64, 64, x0=TW / 4):
        t.disc(x, y, 20, "FF8A2A")
        t.disc(x - 7, y, 14, "FF4F9E", a=0.7)
        for k in range(4):
            t.box(x - 6 - 5 * k, y, 1.1 + 0.35 * k, 21, "2A0A4A")
    edges(t, "29E3FF")


@ct("nova", "0E2A4A", "29E3FF", head="E6FCFF", glow=0.5)
def t_nova(t):        # target locked: reticles, brackets and red dots
    for (x, y) in row(3, 40, 88):
        t.ring(x, y, 13, 2, "29E3FF")
        for k in range(4):
            ang = k * math.pi / 2
            t.capsule(x + 13 * math.cos(ang), y + 13 * math.sin(ang), 7, 1.2, "29E3FF", rot=ang)
        t.disc(x, y, 2.6, "FF3B4E")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        for sx in (-1, 1):
            for sy in (-1, 1):
                t.line([(x + sx * 12, y + sy * 5), (x + sx * 12, y + sy * 12), (x + sx * 5, y + sy * 12)], 2, "FFFFFF")
        t.disc(x, y, 2, "FF3B4E")
    edges(t, "29E3FF")


@ct("toby", "FF9A1F", "1A1A24", glow=0.35)
def t_toby(t):        # a film strip and camera lenses
    t.box(TW / 2, 64, TW, 20, "1A1A24")
    for i in range(16):
        for y in (50, 78):
            t.box(8 + 16 * i, y, 3, 2.6, "FFFFFF", r=0.8)
    for i in range(4):
        t.box(32 + 64 * i, 64, 13, 8.5, "FFE2B0" if i % 2 else "BFEAFF", r=1)
    for (x, y) in row(4, 22, 106):
        t.disc(x, y, 9, "1A1A24"); hexagon2(t, x, y, 5.5, "3A6AFF"); t.disc(x - 2, y + 2, 1.5, "FFFFFF")
    edges(t, "FFE2B0")


# ============================================================================================ F1 cars (track paint)
def f1_base(t, kerb1, kerb2, tyre, tread):
    kerbs(t, kerb1, kerb2)
    tyre_band(t, 36, tyre, tread, 10)
    tyre_band(t, 92, tyre, tread, 10)


@ct("f1_blaze", "E3122C", "FFF3C4", glow=0.4)
def t_blaze(t):       # red / white kerbs, slick tracks, flames between
    f1_base(t, "FFFFFF", "B80E24", "B80E24", "8A0A1A")
    for k in range(4):
        x = 32 + 64 * k
        t.poly([(0.0, 1.0), (0.32, 0.45), (0.42, 0.0), (0.3, -0.32), (0.0, -0.45), (-0.3, -0.32), (-0.42, 0.0), (-0.32, 0.45)], x, 64, "FF8A1A", rot=-UP, scale=16)
        t.poly([(0.0, 1.0), (0.32, 0.45), (0.42, 0.0), (0.3, -0.32), (0.0, -0.45), (-0.3, -0.32), (-0.42, 0.0), (-0.32, 0.45)], x + 2, 64, "FFE680", rot=-UP, scale=9)


@ct("f1_nitro", "1458FF", "2CE6FF", glow=0.45)
def t_nitro(t):       # blue / white kerbs, nitro chevrons
    f1_base(t, "FFFFFF", "0A3AC8", "0A3AC8", "06288A")
    for k in range(8):
        t.poly(CHEVRON, 16 + 32 * k, 64, "2CE6FF", scale=10)


@ct("f1_sunset", "FF7A1A", "FFE680", glow=0.4)
def t_sunset(t):      # golden-hour bands, tracks, low suns
    for (y, c) in ((50, "FF4F9E"), (64, "FFB347"), (78, "8A3CFF")):
        t.box(TW / 2, y, TW, 5.5, c)
    f1_base(t, "FFFFFF", "8A3CFF", "C8501A", "8A3010")
    for (x, y) in row(2, 64, 64, x0=TW / 4):
        t.disc(x, y, 9, "FFE680")


@ct("f1_viper", "5ACC14", "1A1A24", glow=0.35)
def t_viper(t):       # snake scales between lime tracks
    for j in range(3):
        for i in range(16):
            x = 8 + 16 * i + (8 if j % 2 else 0); y = 52 + 12 * j
            t.poly(DIAMOND, x, y, "1A4A0A" if (i + j) % 2 else "8CF25A", rot=-UP, scale=7.5)
    kerbs(t, "FFFFFF", "1A1A24")
    tyre_band(t, 26, "3A8A0A", "1A4A0A", 8)
    tyre_band(t, 102, "3A8A0A", "1A4A0A", 8)


@ct("f1_midnight", "1E2650", "FFC21A", head="FFF3C4", glow=0.45)
def t_midnight(t):    # navy with red + yellow swooshes
    for k in range(4):
        x = 32 + 64 * k
        t.capsule(x, 52, 46, 4, "E31A2E", rot=0.3)
        t.capsule(x + 6, 72, 46, 3, "FFC21A", rot=0.3)
    kerbs(t, "FFFFFF", "E31A2E")
    sparkles(t, 6, ("FFFFFF",), 2.5, 4, margin=24)


@ct("f1_rosso", "D7141A", "FFD21F", glow=0.4)
def t_rosso(t):       # racing red, yellow stripe, chequered line
    t.box(TW / 2, 64, TW, 7, "FFD21F")
    for i in range(TW // 8):
        for r in (0, 1):
            t.box(4 + 8 * i, 44 + 40 * r, 4, 4, "FFFFFF" if (i + r) % 2 else "1A1A24")
    kerbs(t, "FFFFFF", "D7141A")


# ============================================================================================ others
@ct("moocow", "F6F2F8", "1A1A28", head="FFFFFF", glow=0.25)
def t_moocow(t):      # cow spots and daisies
    spots(t, 7, "1A1A28", 9, 15, margin=14, mind=40)
    for (x, y) in t.scatter(5, 12, 30):
        flower(t, x, y, 8, "FFFFFF", "FFD21F", k=6)
    edges(t, "FFB0CC")


@ct("lovely", "FF4F8B", "FFFFFF", glow=0.4)
def t_lovely(t):      # hearts big and small, love letters
    for i, (x, y) in enumerate(row(4, 40, 88)):
        t.heart(x, y, 14, "FFFFFF", rot=UP); t.heart(x, y, 9, "FF1F5E" if i % 2 else "FF9AB8", rot=UP)
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        t.box(x, y, 9, 6.5, "FFFFFF", r=1)
        t.line([(x - 9, y + 6.5), (x, y), (x + 9, y + 6.5)], 1.4, "FF4F8B")
        t.heart(x, y - 1, 3, "FF1F5E", rot=UP)
    edges(t, "FFD0E0")


@ct("curly", "FF5A2E", "FFD23A", glow=0.35)
def t_curly(t):       # curls rolling along
    for yy, col, ph in ((40, "7A2A0A", 0.0), (88, "FFD23A", 2.0)):
        pts = [(x + 10 * math.cos(x / TW * 20 * math.pi + ph), yy + 12 * math.sin(x / TW * 20 * math.pi + ph)) for x in np.linspace(-10, TW + 10, 400)]
        t.line(pts, 4, col)
    for (x, y) in t.scatter(8, 58, 26):
        t.disc(x, y, 2.6, "FFFFFF")
    edges(t, "FFD23A")


@ct("dreadeye", "2EE6FF", "3A1E10", head="E8FFFF", glow=0.35)
def t_dreadeye(t):    # swinging locs with gold beads, and a watching eye
    for k in range(6):
        y0 = 18 + k * 18.4
        pts = [(x, y0 + 4 * math.sin(x / TW * 4 * math.pi + k)) for x in np.linspace(0, TW, 65)]
        t.line(pts, 6, "3A1E10")
        for i in range(4):
            x = (24 + 64 * i + 13 * k) % TW
            t.capsule(x, y0 + 4 * math.sin(x / TW * 4 * math.pi + k), 2, 3.6, "FFD24A")
    for (x, y) in row(2, 64, 64, x0=TW / 4):
        t.ellipse(x, y, 10, 7, "FFFFFF"); t.disc(x, y, 4.2, "1A1A24"); t.disc(x - 1.5, y + 1.5, 1.3, "FFFFFF")


# ============================================================================================ round 5 Soul cubes (2026-12-11 pm)
@ct("soul_pomp", "FF4FA8", "FFC0E0", glow=0.4)
def t_pomp(t):        # bouncing pom-poms and hearts
    for i, (x, y) in enumerate(row(4, 40, 88)):
        cloud(t, x, y, 12, "FFFFFF" if i % 2 else "FFE14D")
        t.disc(x - 3, y + 3, 3, "FFFFFF", a=0.8)
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        t.heart(x, y, 10, "FFFFFF", rot=UP)
        t.heart(x, y, 6, "C8106A", rot=UP)
    for (x, y) in t.scatter(8, 10, 18):
        t.disc(x, y, 2.4, "FFE0F0")
    edges(t, "FFE14D")


@ct("soul_zizi", "7FE02A", "C08AFF", glow=0.45)
def t_zizi(t):        # tiger stripes and glowing antenna bobbles
    for k in range(10):
        x = 13 + 25.6 * k
        for y0 in (12, 116):
            t.poly([(-0.25, -1), (0.25, -1), (0.06, 1), (-0.06, 1)], x, y0 + (14 if y0 < 64 else -14), "6A2ACF",
                   rot=0.0 if y0 < 64 else math.pi, scale=13)
    for (x, y) in row(4, 64, 64):
        t.line([(x - 14, y - 10), (x - 4, y), (x - 14, y + 10)], 2.2, "FFFFFF")
        t.disc(x + 2, y, 8, "FFF06A"); t.disc(x + 2, y, 4.5, "FF4FD8"); t.disc(x, y + 2, 1.6, "FFFFFF")
    sparkles(t, 7, ("FFFFFF", "C08AFF"), 3, 5, margin=30)
    edges(t, "C8FF8A")


@ct("soul_frosty", "8FD8FF", "FFFFFF", head="FFFFFF", glow=0.45)
def t_frosty(t):      # snowballs, snowflakes and icicles
    for (x, y) in row(4, 40, 88):
        t.disc(x, y, 11, "FFFFFF"); t.disc(x - 3, y + 3, 3.5, "E6F6FF"); t.ring(x, y, 11, 1.4, "5AAAE8")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        for k in range(6):
            ang = k * math.pi / 3
            t.line([(x, y), (x + 10 * math.cos(ang), y + 10 * math.sin(ang))], 2.2, "FFFFFF")
            bx, by = x + 6 * math.cos(ang), y + 6 * math.sin(ang)
            for side in (-1, 1):
                t.line([(bx, by), (bx + 3.5 * math.cos(ang + side * 0.8), by + 3.5 * math.sin(ang + side * 0.8))], 1.5, "FFFFFF")
    for y0 in (6, TH - 6):
        for i in range(16):
            t.poly([(-0.5, 0), (0.5, 0), (0, 1)], 8 + 16 * i, y0, "FFFFFF", rot=0 if y0 < 64 else math.pi, scale=9)


@ct("soul_sudsy", "FFD21F", "BFF0FF", head="FFFFFF", glow=0.45)
def t_sudsy(t):       # sponge pores on yellow, a green scrubber edge and floating soap bubbles
    for (x, y) in t.scatter(18, 26, 15):
        t.ellipse(x, y, float(t.rnd.uniform(2.5, 5)), float(t.rnd.uniform(2, 3.5)), "D8A000", rot=float(t.rnd.uniform(0, 3)))
    t.box(TW / 2, 8, TW, 8, "2FB83A")
    for i in range(32):
        t.box(4 + 8 * i, 8, 1.2, 7, "1E8A2A")
    for k, (x, y) in enumerate(row(4, 52, 96)):
        r = 11 if k % 2 else 8
        t.disc(x, y, r, "DFF6FF", a=0.85); t.ring(x, y, r, 1.6, "FFFFFF")
        t.ellipse(x - r * 0.35, y + r * 0.35, r * 0.3, r * 0.18, "FFFFFF", rot=-0.6)
    edges(t, "FFF6B0")


# ============================================================================================ Swift (the capeless Totem, 2026-12-11)
@ct("swift_totem", "8A3CFF", "FF6FA8", head="FFFFFF", glow=0.5)
def t_swift(t):       # winking little eye blocks racing between white speed chevrons, pink sparkle dust
    for i, (x, y) in enumerate(row(3, 40, 88)):
        rot = 0.18 if i % 2 else -0.18
        t.box(x, y, 13, 13, "1A0A3A", rot=rot, r=4)
        t.box(x, y, 11, 11, "FFC21F", rot=rot, r=3.5)
        t.disc(x, y + 1, 7, "FFFFFF")
        t.disc(x + 1.5, y + 2, 3.6, "1A0A2A")
        t.disc(x + 0.3, y + 3.2, 1.2, "FFFFFF")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        for k in range(3):
            opoly(t, CHEVRON, x - 12 + 10 * k, y, "FFFFFF", line="FF6FA8", w=1.4, rot=0.0, scale=6 + k)
    sparkles(t, 9, ("FFFFFF", "FFB0D8", "FFE14D"), 3, 6)
    edges(t, "FF9AC8")


# ============================================================================================ round 5 Pals trails (registered in
# pals_trails.TRAILS by @trail, painted by paint_trails like every Pal)
@trail
def t_nessa(t):       # lake waves, bubbles and little humps swimming along
    wave(t, 40, 6, 4, 3, "BFFFF6")
    wave(t, 88, 6, 4, 3, "BFFFF6", phase=math.pi)
    for (x, y) in row(4, 64, 64):
        t.disc(x, y - 2, 9, "0B8A84"); t.box(x, y - 8, 10, 6, "12B8B0")
        t.disc(x + 13, y - 2, 6, "0B8A84"); t.box(x + 13, y - 6, 7, 4, "12B8B0")
    for (x, y) in t.scatter(10, 10, 16):
        t.ring(x, y, float(t.rnd.uniform(2, 4.5)), 1.3, "FFFFFF")
    edges(t, "FFF2B8")


@trail
def t_plume(t):       # white plumes and lavender fluff
    for i, (x, y) in enumerate(row(4, 40, 88)):
        feather(t, x, y, 16, 0.35 if i % 2 else -0.35, "FFFFFF", tip="FFD8F0", quill="C8B4FF")
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        cloud(t, x, y, 9, "C8B4FF")
    sparkles(t, 6, ("FFFFFF", "FFC0D2"), 3, 5)
    edges(t, "FFFFFF")


@trail
def t_duchess(t):     # royal: gold crowns, pearls and white feathers on sky blue
    for (x, y) in row(3, 40, 88):
        opoly(t, CROWN, x, y, "FFC21F", line="FFFFFF", w=1.6, rot=UP, scale=12)
        t.disc(x, y, 2.4, "FF2F6A")
    for i, (x, y) in enumerate(row(3, 88, 40, x0=TW / 3)):
        feather(t, x, y, 14, 0.3 if i % 2 else -0.3, "FFFFFF", tip="DCCFFF", quill="8FB8F0")
    for k in range(16):
        t.disc(8 + 16 * k, 64 + 5 * math.sin(k * 0.8), 3, "FFFFFF")
    edges(t, "FFF2C8")


@trail
def t_iggy(t):        # big eyes and hot-pink hair swirls with stars
    for (x, y) in row(3, 40, 88):
        t.disc(x, y, 13, "12308A"); t.disc(x, y, 11, "FFFFFF"); t.disc(x, y, 6.5, "B03CFF"); t.disc(x, y, 3, "1A0A2A")
        t.disc(x - 2.5, y + 2.5, 1.6, "FFFFFF")
    for (x, y) in row(3, 88, 40, x0=TW / 3):
        spiral(t, x, y, 11, 1.5, 3.4, "FF5FB4")
    sparkles(t, 8, ("FFE14D", "FFFFFF"), 3.5, 6)
    edges(t, "FF8AC8")


BASES.update(Nessa="12B8B0", Plume="8A5CFF", Duchess="8FC8FF", Iggy="2F7BFF")


# ============================================================================================ paint + table
def paint_char_trails(ids=None, sheet=None):
    want = list(CT) if not ids else [s.strip() for s in ids.split(",")]
    out_dir = os.path.join(CHAR_TRAIL_DIR, "Tiles")
    os.makedirs(out_dir, exist_ok=True)
    tiles = {}
    for i, sid in enumerate(want):
        d = CT[sid]
        t = Tile(d["base"], seed=101 + list(CT).index(sid))
        d["fn"](t)
        t.save(os.path.join(out_dir, "Trail_%s.png" % sid))
        tiles[sid] = t
    rows = [dict(id=sid, base=CT[sid]["base"], head=CT[sid]["head"], mid=CT[sid]["mid"], glow=CT[sid]["glow"]) for sid in CT]
    os.makedirs(os.path.join(CHAR_TRAIL_DIR, "Editor"), exist_ok=True)
    with open(os.path.join(CHAR_TRAIL_DIR, "Editor", "TrailTable.json"), "w") as fh:
        json.dump(dict(rows=rows), fh, indent=1)
    if sheet:
        imgs = []
        bg = np.array(hexc("3A4A6A"), np.float32)
        for sid in want:
            t = tiles[sid]
            rgb = t.rgb.reshape(TH, SS, TW, SS, 3).mean((1, 3)); a = t.a.reshape(TH, SS, TW, SS).mean((1, 3))
            img = rgb * a[..., None] + bg * (1 - a[..., None])
            imgs.append(np.concatenate([img, np.tile(bg, (TH, 6, 1))], 1))
        cols = 3
        blank = np.tile(bg, (TH, TW + 6, 1))
        while len(imgs) % cols:
            imgs.append(blank)
        rws = [np.concatenate(imgs[r * cols:(r + 1) * cols], 1) for r in range(len(imgs) // cols)]
        rws = [np.concatenate([r, np.tile(bg, (6, r.shape[1], 1))], 0) for r in rws]
        save_png(np.concatenate(rws[::-1], 0), sheet, True)
    return len(want)
