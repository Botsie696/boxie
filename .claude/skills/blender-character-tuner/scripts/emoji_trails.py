"""
Emoji Squad + Gadget Crew trails: Paper.io-style painted trail tiles for the RESCUE-only characters (rare finds, so every one
has its own pattern - a sticker motif of its mood). Same 256 x 128 tile contract as char_trails.py (alpha 0.62 paint, 1.0 motif).
Exec after lively_kit.py + pals_kit.py + pals_trails.py + char_trails.py, then paint_char_trails("emo_grinny,...", sheet=png).
"""
import math
import numpy as np

EMO_IDS = ["emo_grinny", "emo_giggles", "emo_fury", "emo_sobby", "emo_zany", "emo_partyo", "emo_howdy", "emo_imp",
           "emo_starry", "emo_bling", "emo_volt", "emo_pip", "emo_nib", "emo_tock"]


def smiley(t, cx, cy, r, col="FFD23F", mood="grin", line="1A1A2A"):
    """a one-eyed emoji sticker facing along the trail (its 'up' = local +v turned by UP)."""
    W = to_world(cx, cy, UP)
    odisc(t, cx, cy, r, col, line=line, w=2.0)
    ex, ey = W(0, 0.22 * r)
    t.disc(ex, ey, 0.3 * r, "FFFFFF"); t.disc(ex, ey, 0.15 * r, "2A1A0A")
    if mood == "grin":
        t.line([W(r * 0.5 * math.cos(a), -0.2 * r - 0.3 * r * math.sin(a)) for a in np.linspace(0, math.pi, 9)], 0.16 * r, "6A2A10")
    elif mood == "sad":
        t.line([W(r * 0.42 * math.cos(a), -0.55 * r + 0.22 * r * math.sin(a)) for a in np.linspace(0, math.pi, 9)], 0.14 * r, "6A2A10")
    elif mood == "o":
        x, y = W(0, -0.42 * r); t.disc(x, y, 0.17 * r, "6A2A10")


@ct("emo_grinny", "FFC21A", "FFE07A", glow=0.3)
def t_emo_grinny(t):     # a parade of grinning stickers on sunshine, sunbeam dashes between
    for (x, y) in row(4, 42, 86):
        smiley(t, x, y, 15, "FFE45C")
    for (x, y) in row(4, 86, 42, x0=TW / 4):
        for k in range(8):
            a = k * math.pi / 4
            t.capsule(x + 9 * math.cos(a), y + 9 * math.sin(a), 6, 1.6, "FFF6C8", rot=a)
        t.disc(x, y, 4, "FFF6C8")
    edges(t, "FFF0A8")


@ct("emo_giggles", "FFC93C", "FFE58A", glow=0.3)
def t_emo_giggles(t):    # tears of joy splashing out of laughing stickers, laugh-line arcs
    for (x, y) in row(4, 40, 88):
        smiley(t, x, y, 14, "FFE45C")
        for s in (-1, 1):
            t.poly([(0, 1.0), (0.55, -0.2), (0.4, -0.6), (0, -0.78), (-0.4, -0.6), (-0.55, -0.2)], x + 10, y + s * 19, "7FD4FF", rot=UP + s * 0.6, scale=6)
    for (x, y) in row(4, 88, 40, x0=TW / 4):
        for k in range(3):
            t.line([(x - 10 + 4 * k + 7 * math.cos(a), y + (10 + 5 * k) * math.sin(a)) for a in np.linspace(-1.1, 1.1, 9)], 2.2, "FFF6D0")
    edges(t, "FFF0B0")


@ct("emo_fury", "E8352B", "FF7A4D", head="FFD0A0", glow=0.4)
def t_emo_fury(t):       # flames licking along both edges, steam puffs and angry 'vein' marks
    for y, up in ((0, 1), (TH, -1)):
        for i in range(8):
            x = 16 + 32 * i
            h = float(t.rnd.uniform(18, 30))
            t.poly([(-1, 0), (-0.4, 0.55), (-0.1, 0.35), (0, 1.0), (0.25, 0.4), (0.55, 0.6), (1, 0)], x, y, "FFB13B", rot=0 if up > 0 else math.pi, scale=h * 0.55)
    for (x, y) in row(3, 52, 76):
        cloud(t, x, y, 11, "FFE6DA")
    for (x, y) in row(3, 76, 52, x0=TW / 3):
        for k in range(4):
            a = k * math.pi / 2 + math.pi / 4
            t.line([(x + 4 * math.cos(a) + 5 * math.cos(a + b), y + 4 * math.sin(a) + 5 * math.sin(a + b)) for b in np.linspace(-0.9, 0.9, 6)], 2.6, "6A0A0A")
    edges(t, "FF9A80")


@ct("emo_sobby", "6DBBFF", "B8E3FF", head="E6F6FF", glow=0.3)
def t_emo_sobby(t):      # a rainy trail: falling drops, puddle ripples and a little sad sticker
    for (x, y) in t.scatter(14, 10, 22):
        t.poly([(0, 1.0), (0.55, -0.2), (0.4, -0.6), (0, -0.78), (-0.4, -0.6), (-0.55, -0.2)], x, y, "E6F6FF", rot=UP, scale=float(t.rnd.uniform(4, 7)))
    for (x, y) in row(2, 40, 88):
        ell_ring(t, x, y, 16, 9, 2.0, "FFFFFF"); ell_ring(t, x, y, 9, 5, 1.6, "FFFFFF")
    for (x, y) in row(2, 88, 40, x0=TW / 4):
        smiley(t, x, y, 13, "FFE07A", mood="sad")
    edges(t, "D0ECFF")


@ct("emo_zany", "FF9F1C", "FFD08A", glow=0.35)
def t_emo_zany(t):       # a wonky zig-zag, dizzy spirals and wagging tongues
    zigzag(t, 64, 22, 6, 5, "FFE3B8")
    for (x, y) in row(4, 34, 94):
        spiral(t, x, y, 12, 2.2, 2.6, "7A2E00")
    for (x, y) in row(4, 94, 34, x0=TW / 8):
        t.capsule(x, y, 10, 6, "FF5D7A", rot=UP + 0.3); t.line([(x - 6, y), (x + 4, y + 2)], 1.4, "C02A4A")
    edges(t, "FFE0B8")


@ct("emo_partyo", "8B5CF6", "C4B5FD", head="FFE14D", glow=0.4)
def t_emo_partyo(t):     # confetti, curly streamers and little party hats
    cols = ["FFE14D", "33E1FF", "FF4FA3", "7CFF6B", "FFFFFF"]
    for i, (x, y) in enumerate(t.scatter(22, 8, 14)):
        t.box(x, y, 3.2, 1.6, cols[i % 5], rot=float(t.rnd.uniform(0, 3)))
    for k, y in enumerate((38, 90)):
        wave(t, y, 8, 4, 3, cols[k + 1], phase=k * 1.7)
    for (x, y) in row(3, 64, 64):
        opoly(t, [(0, 1.0), (0.62, -0.75), (-0.62, -0.75)], x, y, "FFE14D", line="2A1050", w=1.8, rot=UP, scale=13)
        t.disc(*to_world(x, y, UP)(0, 13), 3.4, "FF4FA3")
    edges(t, "DCD0FF")


@ct("emo_howdy", "C9792F", "E8B06A", glow=0.25)
def t_emo_howdy(t):      # a lasso rope wave, sheriff stars and horseshoes
    wave(t, 64, 14, 3, 4, "F2D3A0")
    wave(t, 64, 14, 3, 1.2, "8A4A18")
    for (x, y) in row(4, 30, 98):
        t.star(x, y, 11, 5, 5, "FFD54A", rot=UP); t.disc(x, y, 3, "B8860B")
    for (x, y) in row(4, 98, 30, x0=TW / 8):
        W = to_world(x, y, UP)
        t.line([W(8 * math.cos(a), 8 * math.sin(a)) for a in np.linspace(-0.6, math.pi + 0.6, 12)], 4.5, "B8BCC8")
    edges(t, "F2D8B0")


@ct("emo_imp", "C81E4A", "FF5C8A", head="FFC0D8", glow=0.4)
def t_emo_imp(t):        # tiny horns, pointy tail squiggles and purple flames
    for (x, y) in row(4, 40, 88):
        for s in (-1, 1):
            opoly(t, [(0, 1.0), (0.35, -0.4), (-0.35, -0.4)], x + s * 7, y, "7A0A25", line=None, rot=UP + s * 0.35, scale=9)
    for (x, y) in row(4, 88, 40, x0=TW / 8):
        t.line([(x - 14 + i * 3.5, y + 6 * math.sin(i * 0.9)) for i in range(9)], 2.4, "3D0A4A")
        opoly(t, [(0, 1.0), (0.6, 0.0), (0, -0.5), (-0.6, 0.0)], x + 16, y + 6 * math.sin(8 * 0.9), "3D0A4A", line=None, rot=UP + 1.2, scale=5)
    for (x, y) in t.scatter(6, 12, 30):
        t.poly([(-1, 0), (-0.4, 0.55), (0, 1.0), (0.4, 0.55), (1, 0), (0, -0.4)], x, y, "C026D3", rot=UP, scale=6)
    edges(t, "FF9AB8")


@ct("emo_starry", "FFB703", "FFE066", head="FFFFFF", glow=0.5)
def t_emo_starry(t):     # a galaxy of stars: big outlined ones, twinkles and star-eyed stickers
    for (x, y) in row(4, 40, 88):
        opoly(t, [((10 if i % 2 == 0 else 4.2) * math.cos(math.pi / 2 + i * math.pi / 5), (10 if i % 2 == 0 else 4.2) * math.sin(math.pi / 2 + i * math.pi / 5)) for i in range(10)],
              x, y, "FFF3A8", line="B45309", w=1.8, rot=UP)
    for (x, y) in row(2, 88, 40, x0=TW / 8):
        smiley(t, x, y, 13, "FFE45C")
    sparkles(t, 10, ["FFFFFF", "FFF6C8"], 3, 6)
    edges(t, "FFF0A0")


@ct("emo_bling", "1F9D55", "6EE7A0", head="FFE14D", glow=0.45)
def t_emo_bling(t):      # gold coins, cut gems and a gold chain along the middle
    for i in range(16):
        x = 8 + 16 * i
        t.ring(x, 64, 6, 2.2, "FFC94A")
    for (x, y) in row(4, 30, 98):
        odisc(t, x, y, 11, "FFC94A", line="8A5A00", w=1.8); t.ring(x, y, 7, 1.4, "FFE88A")
    for (x, y) in row(4, 98, 30, x0=TW / 8):
        opoly(t, DIAMOND, x, y, "BFF4FF", line="0F5132", w=1.6, rot=UP, scale=10)
    edges(t, "B8F5D0")


@ct("emo_volt", "FFCF2E", "FFF08A", head="7DF9FF", glow=0.6)
def t_emo_volt(t):       # SUPER RARE: a crackling electric arc down the middle, bolts and crowns
    pts = [(x, 64 + float(t.rnd.uniform(-10, 10))) for x in np.linspace(0, TW, 17)]
    pts[-1] = (TW, pts[0][1])
    t.line(pts, 7, "7DF9FF"); t.line(pts, 2.4, "FFFFFF")
    for (x, y) in row(4, 30, 98):
        opoly(t, BOLT, x, y, "1B1F3B", line="7DF9FF", w=1.8, rot=UP + 0.35, scale=12)
    for (x, y) in row(4, 98, 30, x0=TW / 8):
        opoly(t, CROWN, x, y, "FFE14D", line="1B1F3B", w=1.6, rot=UP, scale=9)
    sparkles(t, 6, ["FFFFFF", "BFFCFF"], 3, 5)
    edges(t, "FFF6C0")


@ct("emo_pip", "34D399", "A7F3D0", glow=0.3)
def t_emo_pip(t):        # leafy sprouts, little red bow ties and round specs
    for (x, y) in row(4, 36, 92):
        leafy(t, x, y, 14, 6, UP + 0.6, "9BF06A", vein="2F9E6E")
        leafy(t, x + 4, y, 12, 5, UP - 0.6, "9BF06A", vein="2F9E6E")
    for (x, y) in row(4, 92, 36, x0=TW / 8):
        W = to_world(x, y, UP)
        for s in (-1, 1):
            t.poly([(0, 0), (0.9, 0.6), (0.9, -0.6)], *W(0, 0), "E5383B", rot=UP + (0 if s > 0 else math.pi), scale=8)
        t.disc(x, y, 2.6, "B5172A")
    for (x, y) in row(2, 64, 64, x0=TW / 4):
        t.ring(x, y, 9, 2.2, "7A3E12")
    edges(t, "C8F7DD")


@ct("emo_nib", "A78BFA", "DDD6FE", head="FFD166", glow=0.35)
def t_emo_nib(t):        # a tinkerer's trail: copper gears, bolts and knit-stripe bands
    for y in (22, 106):
        t.box(TW / 2, y, TW, 5, "FF8FAB")
    for (x, y) in row(3, 52, 76):
        gear(t, x, y, 14, "C8742E", "A78BFA", teeth=8)
    for (x, y) in row(3, 76, 52, x0=TW / 3):
        hexagon2(t, x, y, 7, "E6E6F0"); t.disc(x, y, 2.6, "6B5BB0")
    edges(t, "E4DCFF")


@ct("emo_tock", "FF8A65", "FFC2AD", head="7DD3FC", glow=0.3)
def t_emo_tock(t):       # aviator goggles, scarf stripes and swirly curls
    for y in (30, 98):
        t.box(TW / 2, y, TW, 6, "2EC4B6")
        for i in range(8):
            t.box(16 + 32 * i, y, 5, 6, "FFD166")
    for (x, y) in row(3, 64, 64):
        W = to_world(x, y, UP)
        for s in (-1, 1):
            px, py = W(s * 9, 0); t.ring(px, py, 7, 2.6, "6B4F3A"); t.disc(px, py, 4.6, "BDEBFF")
    for (x, y) in row(3, 64, 64, x0=TW / 6 + TW / 6):
        spiral(t, x, y, 8, 1.6, 2.2, "3B2A20")
    edges(t, "FFD9CC")
