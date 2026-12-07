"""
The Pals roster (2026-12-07): boxy Paper.io-style buddies. Exec lively_kit.py, pals_kit.py, then this file.
Every build_<name>() returns the finished Pal's meta. build("A,B", export_too) builds (and exports) them.
Front = -Y, up = Z, the runner cube = -0.5..0.5. Nothing may hang below z = -0.5 (the leg surface).
+X is the character's LEFT (it faces -Y).
"""
import math, os
import numpy as np
from mathutils import Vector, Matrix

ORDER = []
BUILD = {}


def pal(fn):
    name = fn.__name__.replace("build_", "").capitalize()
    BUILD[name] = fn; ORDER.append(name)
    return fn


PUPIL = "2F6BFF>0A1446"          # Paper.io pupils: bright royal at the bottom, ink navy on top
SHINE = "FFFFFF="


def V3(x, y, z):
    return Vector((x, y, z))


def shine(c, x=-0.31, z=0.33, face_y=None, w=0.05, h=0.075, rot=35):
    """the vinyl-toy shine dab on the upper front corner."""
    c.stick(oval(w, h, 14, 0, 0, math.radians(rot)), SHINE, depth=0.008, at_=(x, face_y, z), smooth=1.0, name="Shine", back=0.02)
    c.stick(oval(w * 0.42, h * 0.42, 10, 0, 0, 0), SHINE, depth=0.008, at_=(x + 0.075, face_y, z - 0.085), smooth=1.0, name="Shine2", back=0.02)


def oriented(bm, pos, along, up_hint=(0, 0, 1)):
    """turn a part built along +Z so +Z points along `along`, then move it to pos."""
    a = Vector(along).normalized()
    q = Vector((0, 0, 1)).rotation_difference(a)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(pos)) @ q.to_matrix().to_4x4(), verts=bm.verts[:])
    return bm


def chain_tube(c, pts, radii, col, parent="Head", sides=7, flat=1.0, name="hair", smooth=0.5, n=None):
    """a tube along a smooth curve through pts, bent by its own Hair chain."""
    P = polyline(*pts, n=n or len(radii)) if len(pts) != len(radii) else [Vector(p) for p in pts]
    bm, ts = tube(P, radii, sides=sides, flat=flat)
    names = c.chain([Vector(pts[0]), Vector(pts[len(pts) // 2]), Vector(pts[-1])], parent)
    c.add(bm, col, chain=names, ts=ts, name=name, smooth=smooth)
    return names


def taper_ear(c, pos, size, col, inner=None, tip=None, bone="Head", lean=(0, 0), taper=0.15, r=0.05, name="Ear"):
    """a boxy pointed ear: a tapered soft box (+ an inner panel and a dark tip), leaning (deg about Y, about X)."""
    bm = soft_box(size, r, nr=2, nf=1, taper=taper)
    at(bm, (0, 0, size[2] / 2))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(pos)) @ Matrix.Rotation(math.radians(lean[0]), 4, 'Y') @
                        Matrix.Rotation(math.radians(lean[1]), 4, 'X'), verts=bm.verts[:])
    c.add(bm, col, bone=bone, name=name, smooth=0.5)
    if inner:
        bi = soft_box((size[0] * 0.55, size[1] * 0.5, size[2] * 0.72), r * 0.6, nr=2, nf=1, taper=taper)
        at(bi, (0, -size[1] * 0.38, size[2] * 0.36 + 0.02))
        bmesh.ops.transform(bi, matrix=Matrix.Translation(Vector(pos)) @ Matrix.Rotation(math.radians(lean[0]), 4, 'Y') @
                            Matrix.Rotation(math.radians(lean[1]), 4, 'X'), verts=bi.verts[:])
        c.add(bi, inner, bone=bone, name=name + "In", smooth=0.5)
    if tip:
        bt = soft_box((size[0] * 0.42 * (1 + taper) / 2 + 0.02, size[1] * 1.08, size[2] * 0.3), r * 0.5, nr=2, nf=1, taper=taper * 1.5)
        at(bt, (0, 0, size[2] * 0.85))
        bmesh.ops.transform(bt, matrix=Matrix.Translation(Vector(pos)) @ Matrix.Rotation(math.radians(lean[0]), 4, 'Y') @
                            Matrix.Rotation(math.radians(lean[1]), 4, 'X'), verts=bt.verts[:])
        c.add(bt, tip, bone=bone, name=name + "Tip", smooth=0.5)


def feet(c, col, xs=(-0.2, 0.2), y=-0.33, size=(0.18, 0.21, 0.06)):
    for x in xs:
        c.box(size, 0.026, col, pos=(x, y, -0.5 + size[2] / 2 + 0.005), name="Foot")


def side_flaps(c, col, size=(0.07, 0.22, 0.3), z=-0.08, y=0.02, tilt=12, root_z=0.05, name="Wing", out=0.535):
    for sgn, side in ((1, "L"), (-1, "R")):
        c.bone("Flap_%s_1" % side, (0.5 * sgn, y, root_z), (0.62 * sgn, y, z - 0.15), "Head")
        c.box(size, 0.03, col, pos=(out * sgn, y, z), rot=(0, tilt * sgn, 0), bone="Flap_%s_1" % side, name=name)


# ============================================================================================ Bloop - the mascot
@pal
def build_bloop():
    """Bloop: the game's own buddy (default-character candidate). A plump aqua jelly cube with a sprout on top that bobs in
    the wind, huge friendly eyes low on a tall forehead, rosy cheeks and a little open smile. Maximum baby schema: round,
    soft, big eyes, tiny mouth. The squishiest of the set after Wobble."""
    c = Pal("Bloop")
    c.body("12A2FF>6FE6FF", r=0.27, bulge=0.02)
    c.eyes(xs=(-0.178, 0.178), z=-0.02, w=0.158, h=0.205, outline="0A55C8", ow=0.032, pupil=PUPIL, gaze=(0.05, 0.25))
    c.cheeks("FF6FA8", xs=(-0.335, 0.335), z=-0.21, w=0.07, h=0.042)
    c.mouth(dmouth(0.07, 0.058, smile=0.35), col="3A0A33", tongue="FF6F91", pos=(0, None, -0.235))
    shine(c)
    # sprout: a curved stem and two big leaves on one hair chain (wind + gravity)
    pts = [V3(0, 0.02, 0.47), V3(0.0, 0.03, 0.66), V3(0.05, 0.07, 0.84)]
    P = polyline(*pts, n=6)
    stem, ts = tube(P, [0.055, 0.05, 0.045, 0.04, 0.036, 0.032], sides=7)
    names = c.chain([pts[0], pts[1], pts[2] + V3(0, 0, 0.08)])
    c.add(stem, "2FBF3A>6BE04A", chain=names, ts=ts, name="Stem")
    for sgn, ln in ((1, 0.34), (-1, 0.28)):
        bm = leaf(ln, 0.135, 7, curl=0.07)
        M = Matrix.Translation(pts[2]) @ Matrix.Rotation(math.radians(-28 * sgn), 4, "Y") @ Matrix.Rotation(math.radians(-90 * sgn), 4, "Z")
        bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
        c.add(bm, "34D646>A4FF70", chain=names, ts=1.0, name="Leaf", smooth=0.6)
    return c.finish_pal(build_bloop.__doc__, juice=dict(squish=0.95))


# ============================================================================================ Chirp - the one-eyed chick
@pal
def build_chirp():
    """Chirp: a sunshine-yellow chick block with ONE huge eye (the totem's one-eyed family), orange outline, a tiny beak
    that snaps on every coin, a flat two-petal tuft that streams in the wind, flapping stub wings and orange feet."""
    c = Pal("Chirp")
    c.body("FFAE00>FFE84A", r=0.25, bulge=0.018)
    c.eyes(xs=(0.0,), z=0.05, w=0.245, h=0.255, outline="FF7300", ow=0.044, pupil=PUPIL, pw=0.56, ph=0.6, gaze=(0.06, 0.25),
           look=(0.5, 0.4, 0.35))
    c.cheeks("FF6A4D", xs=(-0.36, 0.36), z=-0.21, w=0.062, h=0.04)
    c.box((0.17, 0.12, 0.07), 0.03, "FF7A00>FFAA2E", pos=(0, -0.55, -0.26), name="BeakTop")
    c.bone("Jaw", (0, -0.52, -0.285), (0, -0.64, -0.285), "Head", roll=(0, 0, 1))
    c.box((0.14, 0.1, 0.05), 0.022, "E85D00>FF8A1A", pos=(0, -0.545, -0.315), bone="Jaw", name="BeakLow")
    shine(c, x=-0.335, z=0.36)
    # tuft: two broad flat petals in a V, leaning back (the Paper.io chick's tuft), one hair chain each
    for (fan, ln, wd) in ((-34, 0.4, 0.19), (0, 0.5, 0.21), (34, 0.4, 0.19)):
        base = V3(0.0, 0.04, 0.42)
        M = Matrix.Translation(base) @ Matrix.Rotation(math.radians(fan), 4, 'Y') @ Matrix.Rotation(math.radians(-10), 4, 'X') @ Matrix.Rotation(math.radians(90), 4, 'X')
        bm = leaf(ln, wd, 7, curl=0.06)
        bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.03)
        bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
        pts = [M @ V3(0, 0, 0), M @ V3(0, ln * 0.5, 0), M @ V3(0, ln, 0)]
        c.chain_part(bm, "FF8A00>FFCF33", pts, name="Tuft", smooth=0.6)
    side_flaps(c, "FF9F00>FFD43A", size=(0.07, 0.26, 0.28), z=-0.09)
    feet(c, "FF7A00")
    return c.finish_pal(build_chirp.__doc__, juice=dict(squish=0.8))


# ============================================================================================ Pebble - the penguin
@pal
def build_pebble():
    """Pebble: a rockhopper-penguin block - navy back, snow-white belly, a sunny yellow crest that sweeps back off its brows
    and streams in the wind, an orange beak that opens on a coin, a chunky red knitted scarf with tails flapping behind,
    flippers that flap, rosy cheeks and orange feet. (Penguins give pebbles to the ones they love.)"""
    c = Pal("Pebble")
    c.body("1E3A7E>4471CF", r=0.24, bulge=0.012)
    c.stick(oval(0.34, 0.2, 28, 0, 0), "DDE8FF>FFFFFF", depth=0.022, at_=(0, None, -0.33), name="Belly", smooth=0.5)
    c.eyes(xs=(-0.165, 0.165), z=0.22, w=0.135, h=0.16, outline="0E1C46", ow=0.028, pupil=PUPIL, gaze=(0.04, 0.2),
           brow="FFD21F", brow_tilt=-10, brow_lift=-0.01, look=(0.55, 0.4, 0.4))
    c.cheeks("FF7FAE", xs=(-0.335, 0.335), z=0.07, w=0.058, h=0.035)
    c.box((0.2, 0.13, 0.075), 0.03, "FF7000>FFA42E", pos=(0, -0.555, 0.04), name="BeakTop")
    c.bone("Jaw", (0, -0.52, 0.012), (0, -0.64, 0.012), "Head", roll=(0, 0, 1))
    c.box((0.16, 0.11, 0.055), 0.024, "E85A00>FF8A1A", pos=(0, -0.55, -0.012), bone="Jaw", name="BeakLow")
    # rockhopper crest: yellow plumes off the outer brow ends sweeping back over the head (hair chains)
    for sgn in (-1, 1):
        for k, (dz, dy, ln) in enumerate(((0.0, 0.0, 1.0), (0.055, 0.05, 0.85), (-0.05, 0.04, 0.8))):
            p0 = V3(0.27 * sgn, -0.47, 0.38 + dz * 0.5)
            p1 = V3(0.43 * sgn, -0.2 + dy, 0.53 + dz)
            p2 = V3(0.5 * sgn, 0.12 * ln + dy, 0.62 + dz * 1.2)
            chain_tube(c, [p0, p1, p2], [0.034, 0.038, 0.034, 0.028, 0.022, 0.013, 0.004], "FFB800>FFE45C", sides=6, name="Crest", smooth=0.6)
    # chunky knitted scarf under the beak, two stripes, two tails off the back
    c.add(ring(-0.12, 0.18, 0.06, body_r=0.24, half=0.505), "D9152E>FF4D5E", name="Scarf", smooth=0.25)
    for z in (-0.165, -0.075):
        c.add(ring(z, 0.028, 0.068, body_r=0.24, half=0.505), "FFFFFF=", name="ScarfStripe", smooth=0.25)
    for k, x in enumerate((0.14, 0.3)):
        p0 = V3(x, 0.53, -0.12); p1 = V3(x + 0.02, 0.68, -0.2); p2 = V3(x + 0.04, 0.83, -0.32)
        bm = soft_box((0.14, 0.045, 0.36), 0.02, nr=2, nf=1)
        at(bm, (0, 0, 0.17))
        oriented(bm, p0, p2 - p0)
        c.chain_part(bm, "D9152E>FF4D5E", [p0, p1, p2], name="ScarfTail", smooth=0.25)
    side_flaps(c, "1A3270>3F66BD", size=(0.065, 0.22, 0.4), z=-0.18, root_z=0.08, tilt=14, name="Flipper")
    feet(c, "FF7000", size=(0.19, 0.22, 0.065))
    shine(c, x=-0.33, z=0.39, w=0.04, h=0.06)
    return c.finish_pal(build_pebble.__doc__, juice=dict(squish=0.6))


# ============================================================================================ Thunder - the hammer god
@pal
def build_thunder():
    """Thunder: a storm-blue block in a winged steel helmet, bushy golden beard and handlebar moustache, a red cape streaming
    behind, fierce-cute brows over electric cyan eyes, and a floating fist gripping a glowing rune hammer that swings at its
    side and twirls on every coin."""
    c = Pal("Thunder")
    c.body("1648D8>4C9BFF", r=0.21)
    # helmet: a rounded steel cap with a gold rim and ridge
    c.box((1.05, 1.05, 0.3), 0.15, "7484A8>E6ECF8", pos=(0, 0, 0.4), metal=0.7, smooth=0.85, name="Helmet", nr=3)
    c.box((0.82, 0.82, 0.16), 0.08, "9AA8C8>F4F7FF", pos=(0, 0, 0.55), metal=0.7, smooth=0.85, name="HelmetCap", nr=3)
    c.box((0.075, 0.05, 0.2), 0.025, "E8A400>FFD84A", pos=(0, -0.545, 0.17), metal=0.8, smooth=0.9, name="NoseGuard")
    for x in (-0.38, -0.25, 0.25, 0.38):
        c.ball(0.022, "FFE066=", pos=(x, -0.553, 0.235), scale=(1, 0.6, 1), name="Rivet", segs=8, rings=5, smooth=0.9)
    c.add(ring(0.235, 0.07, 0.05, body_r=0.17, half=0.525, half_z=0.565), "E8A400>FFD84A", metal=0.8, smooth=0.9, name="Rim")
    c.box((0.12, 0.84, 0.08), 0.04, "E8A400>FFD84A", pos=(0, 0.0, 0.63), metal=0.8, smooth=0.9, name="Ridge")
    c.stick(star(0.06, 0.026, 4, rot=90), "FFE14D!0.9", depth=0.016, at_=(0, -0.565, 0.235), name="Gem", smooth=0.9)
    # big helmet wings (slow flap)
    for sgn, side in ((1, "L"), (-1, "R")):
        root = V3(0.5 * sgn, 0.04, 0.42)
        c.bone("Flap_%s_1" % side, root, root + V3(0.12 * sgn, 0.06, 0.12), "Head")
        for k, (ang, ln, wd) in enumerate(((12, 0.62, 0.16), (34, 0.56, 0.15), (56, 0.46, 0.13), (78, 0.34, 0.11))):
            lf = leaf(ln, wd, 6, curl=0.0)
            M = Matrix.Rotation(math.radians(ang), 4, 'X') @ Matrix.Rotation(math.radians(90 * sgn), 4, 'Y')
            bmesh.ops.transform(lf, matrix=Matrix.Translation(root) @ Matrix.Rotation(math.radians(-34 * sgn), 4, 'Z') @ M, verts=lf.verts[:])
            c.add(lf, "CFE0FF>FFFFFF", bone="Flap_%s_1" % side, name="Wing", smooth=0.6)
    c.eyes(xs=(-0.175, 0.175), z=0.04, w=0.145, h=0.165, outline="0C2F8C", ow=0.03, pupil="27E0FF>06336E", gaze=(0.03, 0.15),
           brow="1B1F4A", brow_tilt=16, brow_lift=-0.02, look=(0.5, 0.35, 0.35))
    c.cheeks("FF7FA8", xs=(-0.345, 0.345), z=-0.13, w=0.055, h=0.034)
    # bushy beard (tapered block) + handlebar moustache + two gold beads
    for (bx, bz, rr) in ((-0.33, -0.2, 0.1), (0.33, -0.2, 0.1), (-0.22, -0.3, 0.12), (0.22, -0.3, 0.12), (0.0, -0.36, 0.14),
                         (-0.11, -0.24, 0.11), (0.11, -0.24, 0.11), (-0.12, -0.42, 0.09), (0.12, -0.42, 0.09)):
        c.ball(rr, "E8820E>FFC048", pos=(bx, -0.5, bz), scale=(1, 0.5, 0.9), name="Beard", segs=12, rings=8, smooth=0.35)
    for sgn in (-1, 1):
        pts = [V3(0.0, -0.6, -0.165), V3(0.11 * sgn, -0.61, -0.15), V3(0.2 * sgn, -0.6, -0.19), V3(0.27 * sgn, -0.58, -0.12)]
        bm, ts = tube(polyline(*pts, n=8), [0.042, 0.048, 0.05, 0.046, 0.04, 0.032, 0.022, 0.01], sides=7)
        c.add(bm, "F08A12>FFC04A", name="Moustache", smooth=0.5)
        c.ball(0.04, "E8A400>FFE066", pos=(0.12 * sgn, -0.55, -0.49), scale=(1, 0.8, 1), name="Bead", segs=10, rings=7)
    # cape: three strips off the back of the helmet rim, streaming behind
    for k, x in enumerate((-0.31, 0.0, 0.31)):
        p0 = V3(x, 0.54, 0.28); p1 = V3(x * 1.05, 0.64, -0.02); p2 = V3(x * 1.1, 0.78, -0.3)
        bm = soft_box((0.33, 0.035, 0.64), 0.016, nr=2, nf=1)
        at(bm, (0, 0, -0.31))
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-20), 3, 'X'), verts=bm.verts[:])
        at(bm, p0)
        c.chain_part(bm, "C8102E>FF4258", [p0, p1, p2], name="Cape", smooth=0.35)
    for sgn in (-1, 1):
        c.ball(0.058, "E8A400>FFE066", pos=(0.4 * sgn, 0.52, 0.29), scale=(1, 0.5, 1), name="Clasp", segs=10, rings=7)
    # the hammer: floating fist + rune hammer on Swing_1 at the character's right (-X)
    grip = V3(-0.75, -0.02, -0.06)
    c.bone("Swing_1", grip, grip + V3(0, 0, 0.25), "Head")
    c.box((0.17, 0.17, 0.16), 0.065, "1A3D9E>3D73E8", pos=grip, bone="Swing_1", name="Fist")
    c.box((0.075, 0.075, 0.56), 0.03, "5A2E14>A0602E", pos=grip + V3(0, 0, 0.13), bone="Swing_1", name="Handle", smooth=0.3)
    c.box((0.36, 0.24, 0.22), 0.045, "7B88A6>DCE3F0", pos=grip + V3(0, 0, 0.47), bone="Swing_1", metal=0.75, smooth=0.85, name="HammerHead")
    for dx in (-0.165, 0.165):
        c.box((0.05, 0.265, 0.245), 0.022, "E8A400>FFE066", pos=grip + V3(dx, 0, 0.47), bone="Swing_1", metal=0.8, smooth=0.9, name="HammerBand")
    for sy in (-1, 1):
        bolt = [(-0.02, 0.075), (0.04, 0.075), (0.005, 0.012), (0.045, 0.012), (-0.04, -0.085), (-0.005, -0.018), (-0.045, -0.018)]
        c.stick(bolt, "7CF7FF!1.0", depth=0.012, at_=(grip.x, grip.y + 0.12 * sy, grip.z + 0.47), fwd=(0, sy, 0), right=(-sy, 0, 0),
                bone="Swing_1", name="Rune", smooth=0.9, centre=(0.0, 0.0))
    c.box((0.11, 0.11, 0.05), 0.02, "3A1A0A", pos=grip + V3(0, 0, -0.18), bone="Swing_1", name="Pommel")
    return c.finish_pal(build_thunder.__doc__, juice=dict(squish=0.3))


# ============================================================================================ Boo - the ghost
@pal
def build_boo():
    """Boo: a marshmallow ghost block - round lavender-white dome, big violet squircle eyes, a little 'ooo' mouth, nub arms
    that wave, scalloped hem, and a wispy ghost tail trailing behind that flows with the wind."""
    c = Pal("Boo")
    c.body("B9AEFF>FFFFFF", size=(1, 1, 0.86), r=0.33, pos=(0, 0, 0.07), bulge=0.015)
    for k in range(4):   # scalloped hem round the bottom
        for j in range(3):
            t = -0.32 + 0.32 * j
            for (x, y) in (((t, -0.42), (0.42, t), (t, 0.42), (-0.42, t))[k],):
                c.ball(0.14, "B3A6FF>E6E0FF", pos=(x, y, -0.38), scale=(1, 1, 0.75), name="Hem", segs=12, rings=8)
    c.eyes(xs=(-0.18, 0.18), z=0.06, w=0.16, h=0.18, outline="6D28D9", ow=0.03, pupil="9B5CFF>2A0A6B", pw=0.7, ph=0.72,
           gaze=(0.0, 0.12), white="F1EBFF=", pupil_shape=squircle(3.5), look=(0.35, 0.3, 0.3))
    c.cheeks("FF8AD0", xs=(-0.34, 0.34), z=-0.12, w=0.06, h=0.036)
    c.mouth(oval(0.045, 0.06, 16), col="3A0A5F", tongue="FF7FB5", pos=(0, None, -0.17), closed=0.55)
    shine(c, x=-0.3, z=0.36)
    side_flaps(c, "C7BCFF>F4F0FF", size=(0.09, 0.15, 0.2), z=-0.05, root_z=0.03, tilt=-20, name="Arm")
    # ghost tail: a flattened taper trailing back from the lower back
    pts = [V3(0, 0.38, -0.2), V3(0, 0.62, -0.26), V3(0.05, 0.86, -0.2), V3(0.1, 1.02, -0.1)]
    chain_tube(c, pts, [0.3, 0.26, 0.2, 0.14, 0.08, 0.03], "C2B6FF>F4F0FF", sides=10, flat=0.55, name="Tail", n=6)
    return c.finish_pal(build_boo.__doc__, juice=dict(squish=0.85))


# ============================================================================================ Wobble - the jelly
@pal
def build_wobble():
    """Wobble: a glossy strawberry jelly block with bubbles inside, a whipped-cream dollop and a cherry on top that
    wobble on their own springs. The squishiest character in the game."""
    c = Pal("Wobble")
    c.body("FF1A4A>FF7898", r=0.29, bulge=0.026, smooth=0.95)
    rnd = np.random.default_rng(7)
    for (x, z, rr) in ((-0.33, -0.3, 0.045), (0.36, -0.08, 0.03), (0.3, 0.3, 0.04), (-0.38, 0.12, 0.025), (0.06, -0.4, 0.03)):
        c.stick(oval(rr, rr, 12), "FFB3C6>FFE4EC", depth=0.006, at_=(x, None, z), smooth=1.0, name="Bubble", back=0.02)
    for (y, z, rr) in ((-0.2, 0.1, 0.05), (0.15, -0.25, 0.035), (0.3, 0.25, 0.03)):
        for sgn in (-1, 1):
            c.stick(oval(rr, rr, 12), "FFB3C6>FFE4EC", depth=0.006, at_=(0.52 * sgn, y * sgn, z), fwd=(sgn, 0, 0), right=(0, sgn, 0),
                    smooth=1.0, name="Bubble", back=0.02)
    c.eyes(xs=(-0.18, 0.18), z=0.0, w=0.158, h=0.2, outline="B8002E", ow=0.032, pupil=PUPIL, gaze=(0.04, 0.24))
    c.cheeks("FFD1DC", xs=(-0.34, 0.34), z=-0.2, w=0.065, h=0.04)
    c.mouth(dmouth(0.065, 0.055, smile=0.35), col="5A0018", tongue="FF9AB0", pos=(0, None, -0.24))
    shine(c, x=-0.31, z=0.34, w=0.055, h=0.085)
    # cream dollop (Jiggle_1) and the cherry on its own spring on top of it (Jiggle_2)
    c.bone("Jiggle_1", V3(0, 0, 0.5), V3(0, 0, 0.7), "Head")
    for (z, rr, sc) in ((0.55, 0.2, 0.55), (0.63, 0.14, 0.6), (0.69, 0.08, 0.7)):
        c.ball(rr, "F4E6EE>FFFFFF", pos=(0, 0.02, z), scale=(1, 1, sc), bone="Jiggle_1", name="Cream", segs=14, rings=8, smooth=0.7)
    c.bone("Jiggle_2", V3(0, 0.02, 0.72), V3(0, 0.02, 0.95), "Jiggle_1")
    c.ball(0.095, "C8002A>FF3355", pos=(0, 0.02, 0.8), bone="Jiggle_2", name="Cherry", segs=14, rings=10, smooth=0.95)
    stem, ts = tube(polyline(V3(0, 0.02, 0.88), V3(0.03, 0.04, 0.98), V3(0.08, 0.07, 1.04), n=5), [0.016, 0.015, 0.013, 0.011, 0.008], sides=5)
    c.add(stem, "4E7A1E>7BB33A", bone="Jiggle_2", name="Stem", smooth=0.4)
    c.ball(0.025, "FFFFFF=", pos=(-0.035, -0.05, 0.84), bone="Jiggle_2", name="CherryShine", segs=8, rings=5, smooth=1.0)
    return c.finish_pal(build_wobble.__doc__, juice=dict(squish=1.0))


# ============================================================================================ Sprinkles - the donut
@pal
def build_sprinkles():
    """Sprinkles: a square donut with pink frosting dripping down its sides, rainbow sprinkles on top, a hole in the middle,
    and two big happy eyes peeking out under the drips."""
    c = Pal("Sprinkles")
    c.body("D98B3A>FFCC80", r=0.25)
    c.box((1.05, 1.05, 0.38), 0.17, "FF4FA0>FF9ACB", pos=(0, 0, 0.33), name="Frosting", smooth=0.85, nr=3)
    c.stick(oval(0.15, 0.15, 24, 0, 0), "6E2E0C>9A5020", depth=0.012, at_=(0, 0, 0.525), fwd=(0, 0, 1), right=(1, 0, 0),
            name="Hole", smooth=0.2)
    c.stick(oval(0.19, 0.19, 24, 0, 0), "FF7AB8>FFB6D9", depth=0.01, at_=(0, 0, 0.523), fwd=(0, 0, 1), right=(1, 0, 0),
            name="HoleRim", smooth=0.8)
    # drips over the four sides
    rnd = np.random.default_rng(3)
    for k, (fwd, right) in enumerate((((0, -1, 0), (1, 0, 0)), ((1, 0, 0), (0, 1, 0)), ((0, 1, 0), (-1, 0, 0)), ((-1, 0, 0), (0, -1, 0)))):
        f = Vector(fwd); r = Vector(right)
        for j, u in enumerate((-0.33, -0.12, 0.1, 0.32)):
            ln = 0.05 if (k == 0 and abs(u) < 0.3) else float(rnd.uniform(0.1, 0.22))
            top = f * 0.515 + r * u + V3(0, 0, 0.16)
            bot = top - V3(0, 0, ln)
            side = abs(f.x) > 0.5
            c.box((0.05, 0.11, ln + 0.06) if side else (0.11, 0.05, ln + 0.06), 0.024, "FF4FA0>FF8AC2", pos=(top + bot) / 2, name="Drip", smooth=0.85)
            c.ball(0.058, "FF4FA0>FF8AC2", pos=bot, scale=(0.6, 1, 1) if side else (1, 0.6, 1), name="DripEnd", segs=10, rings=6, smooth=0.85)
    cols = ("FFFFFF=", "FFD21F=", "2FD3FF=", "7CFF4F=", "6E5CFF=", "FF8A1F=")
    for i in range(34):
        while True:
            x, y = rnd.uniform(-0.42, 0.42, 2)
            if math.hypot(x, y) > 0.24: break
        bm = soft_box((0.085, 0.03, 0.03), 0.014, nr=1, nf=1)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(V3(x, y, 0.525)) @ Matrix.Rotation(float(rnd.uniform(0, math.pi)), 4, 'Z'), verts=bm.verts[:])
        c.add(bm, cols[i % len(cols)], name="Sprinkle", smooth=0.5)
    c.eyes(xs=(-0.17, 0.17), z=-0.1, w=0.15, h=0.175, outline="A0521A", ow=0.03, pupil=PUPIL, gaze=(0.05, 0.25))
    c.cheeks("FF6F8F", xs=(-0.34, 0.34), z=-0.27, w=0.058, h=0.036)
    c.mouth(dmouth(0.055, 0.045, smile=0.35), col="5A1A0A", tongue="FF6F91", pos=(0, None, -0.33))
    return c.finish_pal(build_sprinkles.__doc__, juice=dict(squish=0.75))


# ============================================================================================ Jack - the pumpkin
@pal
def build_jack():
    """Jack: a jack-o'-lantern block made of four bulging pumpkin lobes, carved triangle eyes and a toothy grin that glow and
    flicker like a candle inside, and a curly green stem with a leaf and a vine that bounce in the wind."""
    c = Pal("Jack")
    c.body("C24A04>E8670F", size=(0.94, 0.94, 0.97), r=0.27, nr=3)
    c.box((0.6, 0.6, 0.1), 0.05, "F06A10>FF9A3A", pos=(0, 0, 0.45), name="Crown", smooth=0.55)
    c.ball(0.1, "5A3A10>7A5A1E", pos=(0, 0, 0.49), scale=(1, 1, 0.35), name="StemBase", segs=10, rings=6)
    for (sz, pos) in (((0.56, 1.0, 1.0), (0.22, 0, 0)), ((0.56, 1.0, 1.0), (-0.22, 0, 0)), ((1.0, 0.56, 1.0), (0, 0.22, 0)), ((1.0, 0.56, 1.0), (0, -0.22, 0))):
        c.box(sz, 0.28, "F05A08>FFA040", pos=pos, name="Lobe", smooth=0.55, nr=3, nf=1)
    fy = -0.513      # the front lobe bulges past the body
    for sgn, side in ((1, "L"), (-1, "R")):
        ec = V3(0.18 * sgn, fy, 0.08)
        c.bone("Blink_" + side, ec, ec + V3(0, -0.12, 0), "Head", roll=(0, 0, 1))
        c.add(sticker(tri(0.15, 0.125, 0, 0), 0.006, (0, -1, 0), (1, 0, 0), ec + V3(0, -0.002, 0), 2, 0.03), "7A1E00", bone="Blink_" + side, name="EyeRim", smooth=0.3)
        c.add(sticker(tri(0.12, 0.1, 0, -0.006), 0.012, (0, -1, 0), (1, 0, 0), ec + V3(0, -0.004, 0), 2, 0.03), "FFB000>FFF06A!1.0",
              bone="Blink_" + side, name="EyeGlow", smooth=0.3)
    # toothy grin on the Mouth bone (Unity opens it a little more on a coin)
    grin = []
    for i in range(13):
        x = -0.3 + 0.6 * i / 12
        grin.append((x, 0.05 * (x / 0.3) ** 2 + (0.0 if i % 4 else 0.0)))
    for i in range(13):
        x = 0.3 - 0.6 * i / 12
        teeth = 0.045 if i in (3, 9) else 0.0
        grin.append((x, -0.11 + 0.08 * (x / 0.3) ** 2 + teeth))
    c.bone("Mouth", V3(0, fy, -0.2), V3(0, fy - 0.1, -0.2), "Head", roll=(0, 0, 1))
    c.add(sticker([(p[0] * 1.08, p[1] * 1.15) for p in grin], 0.006, (0, -1, 0), (1, 0, 0), V3(0, fy - 0.002, -0.2), 2, 0.03, centre=(0, -0.03)),
          "7A1E00", bone="Mouth", name="GrinRim", smooth=0.3)
    c.add(sticker(grin, 0.012, (0, -1, 0), (1, 0, 0), V3(0, fy - 0.004, -0.2), 2, 0.03, centre=(0, -0.03)), "FFB000>FFF06A!1.0",
          bone="Mouth", name="Grin", smooth=0.3)
    c.meta["mouth_closed"] = 0.85
    # stem + leaf + curly vine on hair chains
    names = chain_tube(c, [V3(0, 0.0, 0.46), V3(0.03, 0.02, 0.6), V3(0.1, 0.06, 0.68)], [0.07, 0.065, 0.058, 0.05, 0.045], "3E7A1A>7BC43A", sides=7, name="Stem", n=5)
    bm = leaf(0.24, 0.1, 7, curl=0.05)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(V3(0.02, 0.0, 0.56)) @ Matrix.Rotation(math.radians(-25), 4, 'X') @ Matrix.Rotation(math.radians(200), 4, 'Z'), verts=bm.verts[:])
    c.add(bm, "2FA82A>7EE04A", chain=names, ts=0.5, name="Leaf", smooth=0.5)
    vine = helix(polyline(V3(-0.04, 0.0, 0.52), V3(-0.18, 0.1, 0.62), V3(-0.3, 0.22, 0.6), n=14), 0.035, 3.0)
    chain_tube(c, vine, [0.018] * 13 + [0.008], "3E8A1E>8CD44A", sides=5, name="Vine")
    return c.finish_pal(build_jack.__doc__, juice=dict(squish=0.5, flicker=1.0))


# ============================================================================================ Fang - the bat
@pal
def build_fang():
    """Fang: a royal-blue bat block with huge springy green ears, scalloped violet wings that flap as it runs, two tiny
    fangs in a big grin and violet night-vision eyes."""
    c = Pal("Fang")
    c.body("2E44EE>6E86FF", r=0.24)
    c.stick(oval(0.3, 0.17, 24, 0, 0), "8D9CFF>B9C3FF", depth=0.016, at_=(0, None, -0.33), name="Belly")
    for sgn, side in ((1, "L"), (-1, "R")):
        c.bone("Jiggle_" + ("1" if sgn > 0 else "2"), V3(0.27 * sgn, 0.02, 0.45), V3(0.34 * sgn, 0.02, 0.85), "Head")
        taper_ear(c, (0.26 * sgn, 0.03, 0.42), (0.38, 0.11, 0.48), "38C93A>9BFF5A", inner="FF6FB0>FFA8D2", bone="Jiggle_" + ("1" if sgn > 0 else "2"),
                  lean=(-15 * sgn, 0), taper=0.2, r=0.05)
    c.eyes(xs=(-0.175, 0.175), z=0.06, w=0.155, h=0.19, outline="14207A", ow=0.032, pupil="B34DFF>2A0A5E", gaze=(0.04, 0.22))
    c.cheeks("FF6FB0", xs=(-0.34, 0.34), z=-0.14, w=0.06, h=0.036)
    c.mouth(dmouth(0.1, 0.07, smile=0.45), col="3A0A33", tongue="FF5F8F", pos=(0, None, -0.2), closed=0.35)
    for sgn in (-1, 1):
        c.add(oriented(cone(0.022, 0.002, 0.07, 6), V3(0.05 * sgn, -0.525, -0.205), (0, -0.4, -1)), "FFFFFF=", bone="Mouth", name="Fang", smooth=0.6)
    # wings: scalloped membranes on Flap bones, swept back
    for sgn, side in ((1, "L"), (-1, "R")):
        root = V3(0.5 * sgn, 0.12, 0.08)
        c.bone("Flap_%s_1" % side, root, root + V3(0.15 * sgn, 0.1, 0.05), "Head")
        pts = [(0, 0.08), (0.18, 0.2), (0.4, 0.26), (0.5, 0.16), (0.42, 0.06), (0.36, -0.06), (0.26, 0.0), (0.18, -0.1), (0.08, -0.02), (0, -0.12)]
        bm = slab([(p[0] * sgn * 1.35, p[1] * 1.35) for p in pts], 0.03, fwd=(0, 1, 0), right=(1, 0, 0), at_=root)
        bmesh.ops.rotate(bm, cent=root, matrix=Matrix.Rotation(math.radians(-38 * sgn), 3, 'Z'), verts=bm.verts[:])
        c.add(bm, "4B1FA8>8A4DFF", bone="Flap_%s_1" % side, name="Wing", smooth=0.5)
        bones = [(0, 0.08, 0.4, 0.26), (0, 0.08, 0.5, 0.16)]
    feet(c, "1A2690", size=(0.15, 0.18, 0.05))
    shine(c, x=-0.33, z=0.36, w=0.04, h=0.06)
    return c.finish_pal(build_fang.__doc__, juice=dict(squish=0.6))


# ============================================================================================ Punchy - the boxing bunny
@pal
def build_punchy():
    """Punchy: a hot-pink boxing bunny block - tall ears that stream back (one floppy), a cyan headband, buck teeth and
    big cyan gloves with pink hearts that jab while it runs. Winks at you in the shop."""
    c = Pal("Punchy")
    c.body("FF3F96>FF9ACB", r=0.25)
    c.stick(oval(0.26, 0.15, 24, 0, 0), "FFD6EA>FFF0F7", depth=0.014, at_=(0, None, -0.36), name="Belly")
    # ears on hair chains (wind + gravity): left upright, right floppy
    L = 0.56; bend = 0.36
    for sgn, floppy in ((1, False), (-1, True)):
        M = Matrix.Translation(V3(0.2 * sgn, 0.05, 0.42)) @ Matrix.Rotation(math.radians(12 * sgn), 4, 'Y')
        parts = []
        for (sz, col, nm, dy) in (((0.22, 0.11, L), "FF3F96>FF8AC2", "Ear", 0.0), ((0.12, 0.04, L * 0.74), "FF7FBA>FFB8D8", "EarIn", -0.05)):
            bm = soft_box(sz, 0.05, nr=2, nf=1, taper=0.85)
            at(bm, (0, dy, sz[2] / 2 + (0.05 if dy else 0.0)))
            ts = [min(1.0, max(0.0, v.co.z / L)) for v in bm.verts]
            if floppy:   # fold the top out sideways and down
                for v in bm.verts:
                    if v.co.z > bend:
                        d = v.co - V3(0, 0, bend)
                        v.co = V3(0, 0, bend) + Matrix.Rotation(math.radians(55 * sgn), 3, 'Y') @ d
            bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
            parts.append((bm, ts, col, nm))
        tip = (V3(0, 0, bend) + Matrix.Rotation(math.radians(55 * sgn), 3, 'Y') @ V3(0, 0, L - bend)) if floppy else V3(0, 0, L)
        names = c.chain([M @ V3(0, 0, 0), M @ V3(0, 0, bend), M @ tip])
        for (bm, ts, col, nm) in parts:
            c.add(bm, col, chain=names, ts=ts, name=nm, smooth=0.5)
    c.add(ring(0.33, 0.1, 0.035, body_r=0.25), "10B8E8>5CE8FF", name="Band", smooth=0.5)
    c.add(ring(0.33, 0.026, 0.045, body_r=0.25), "FFFFFF=", name="BandStripe")
    c.eyes(xs=(-0.175, 0.175), z=0.07, w=0.15, h=0.18, outline="B0105A", ow=0.03, pupil=PUPIL, gaze=(0.04, 0.2))
    c.cheeks("FF6F8F", xs=(-0.34, 0.34), z=-0.11, w=0.06, h=0.036)
    c.ball(0.045, "E8306E>FF6F9C", pos=(0, -0.545, -0.1), scale=(1.2, 0.8, 0.9), name="Nose", segs=10, rings=7)
    c.mouth(dmouth(0.07, 0.05, smile=0.5), col="5A0A2E", tongue="FF7FA0", pos=(0, None, -0.2), closed=0.3)
    for sgn in (-1, 1):
        c.box((0.05, 0.03, 0.07), 0.012, "FFFFFF=", pos=(0.028 * sgn, -0.53, -0.175), name="Tooth")
    # gloves on Punch bones
    for sgn, side in ((1, "L"), (-1, "R")):
        g = V3(0.62 * sgn, -0.18, -0.16)
        c.bone("Punch_" + side, g + V3(0, 0.12, 0), g, "Head")
        c.box((0.3, 0.32, 0.3), 0.13, "12C6EE>7FF5FF", pos=g, bone="Punch_" + side, name="Glove", smooth=0.8, nr=3)
        c.box((0.24, 0.12, 0.2), 0.05, "FFFFFF=", pos=g + V3(0, 0.17, -0.02), bone="Punch_" + side, name="Cuff")
        c.box((0.1, 0.12, 0.12), 0.05, "12C6EE>7FF5FF", pos=g + V3(-0.12 * sgn, -0.06, 0.04), bone="Punch_" + side, name="Thumb")
        c.add(sticker(heart(0.07), 0.012, (sgn, 0, 0), (0, sgn, 0), g + V3(0.15 * sgn, 0, 0.0), 2, 0.02), "FF3F96>FF7FB8",
              bone="Punch_" + side, name="Heart", smooth=0.7)
    feet(c, "E8306E", size=(0.16, 0.2, 0.055))
    return c.finish_pal(build_punchy.__doc__, juice=dict(squish=0.7))


# ============================================================================================ Splash - the whale
@pal
def build_splash():
    """Splash: a sky-blue baby whale block with a pale belly, a tail fluke that beats up and down, little fins, freckle
    spots and a water spout on top that bursts in time with the run."""
    c = Pal("Splash")
    c.body("1F78F0>86D4FF", r=0.28, bulge=0.012)
    c.stick(oval(0.4, 0.13, 28, 0, 0), "CFEFFF>F2FBFF", depth=0.016, at_=(0, None, -0.37), name="Belly")
    for (x, y) in ((-0.22, -0.1), (-0.12, 0.08), (0.18, 0.22), (0.3, -0.04), (0.05, 0.3)):
        c.stick(oval(0.035, 0.035, 10), "6CC4FF>A8E2FF", depth=0.006, at_=(x, y, 0.52), fwd=(0, 0, 1), right=(1, 0, 0), name="Spot", smooth=0.6)
    c.eyes(xs=(-0.18, 0.18), z=0.05, w=0.148, h=0.178, outline="0B3E9A", ow=0.03, pupil=PUPIL, gaze=(0.04, 0.22))
    c.cheeks("FF7FAE", xs=(-0.34, 0.34), z=-0.13, w=0.06, h=0.036)
    smile = dmouth(0.17, 0.05, smile=0.9)
    c.mouth(smile, col="0A2A6E", tongue="FF7F9F", pos=(0, None, -0.2), closed=0.35)
    # fins
    side_flaps(c, "1A6AE0>5CB8FF", size=(0.06, 0.2, 0.16), z=-0.22, root_z=-0.14, tilt=35, name="Fin")
    # tail: stalk + fluke on Nod_1 (beats up / down)
    root = V3(0, 0.48, -0.12)
    c.bone("Nod_1", root, root + V3(0, 0.25, 0.1), "Head")
    stalk, ts = tube(polyline(root, V3(0, 0.66, -0.06), V3(0, 0.8, 0.06), n=5), [0.17, 0.14, 0.11, 0.09, 0.08], sides=9, flat=0.7)
    c.add(stalk, "1F78F0>6CC4FF", bone="Nod_1", name="Stalk")
    for sgn in (-1, 1):
        pts = [(0, 0), (0.08, 0.06), (0.2, 0.1), (0.3, 0.06), (0.26, -0.02), (0.14, -0.04), (0.04, -0.06)]
        bm = slab([(p[0] * sgn * 1.6, p[1] * 1.6) for p in pts], 0.05, fwd=(0, 0, 1), right=(1, 0, 0), at_=V3(0, 0.84, 0.08))
        bmesh.ops.rotate(bm, cent=V3(0, 0.84, 0.08), matrix=Matrix.Rotation(math.radians(-25), 3, 'X') @ Matrix.Rotation(math.radians(90), 3, 'Z') @ Matrix.Rotation(math.radians(-90), 3, 'Z'), verts=bm.verts[:])
        c.add(bm, "1A6AE0>5CB8FF", bone="Nod_1", name="Fluke", smooth=0.5)
    # spout on Pulse_1: a fountain stem and droplets
    c.bone("Pulse_1", V3(0, 0.05, 0.5), V3(0, 0.05, 0.75), "Head")
    jet, ts = tube([V3(0, 0.05, 0.5), V3(0, 0.05, 0.62), V3(0, 0.05, 0.72)], [0.04, 0.05, 0.03], sides=8, tip=False)
    c.add(jet, "7FE3FF>DFFBFF", bone="Pulse_1", name="Spout", smooth=0.95)
    for (x, z, rr) in ((-0.09, 0.76, 0.045), (0.09, 0.78, 0.04), (0.0, 0.82, 0.05), (-0.16, 0.7, 0.03), (0.16, 0.71, 0.032)):
        c.ball(rr, "8FE8FF>E6FDFF", pos=(x, 0.05, z), bone="Pulse_1", name="Drop", segs=8, rings=6, smooth=0.95)
    return c.finish_pal(build_splash.__doc__, juice=dict(squish=0.8))


# ============================================================================================ Ribbit - the frog
@pal
def build_ribbit():
    """Ribbit: a lime frog block with its eyes up on top in bulging sockets (you see them from anywhere), a wide grin,
    a sticky tongue that flicks out to grab coins, webbed feet and a tiny gold crown cocked on its head."""
    c = Pal("Ribbit")
    c.body("2FB828>9BFF6A", size=(1.02, 1, 0.9), pos=(0, 0, -0.05), r=0.26)
    c.stick(oval(0.34, 0.2, 26, 0, 0), "CFFF8A>F2FFC8", depth=0.016, at_=(0, None, -0.3), name="Belly")
    f = Vector((0, -0.75, 0.66)).normalized()
    for sgn in (-1, 1):
        c.ball(0.19, "2FB828>8CF25A", pos=(0.25 * sgn, -0.22, 0.4), name="Socket", segs=16, rings=10)
    # eye faces on the sockets: centre = socket + f * r  -> decomposed onto (u, f) of the tilted face
    u = f.cross(Vector((1, 0, 0)))
    p = V3(0, -0.22, 0.4)
    c.eyes(xs=(-0.25, 0.25), z=p.dot(u), face_d=p.dot(f) + 0.185, fwd=tuple(f), right=(1, 0, 0), w=0.13, h=0.135, depth=0.045,
           outline="1E8A16", ow=0.03, pupil=PUPIL, gaze=(0.0, 0.1), look=(0.5, 0.35, 0.35))
    c.cheeks("FF7FA0", xs=(-0.36, 0.36), z=-0.08, w=0.06, h=0.036)
    c.mouth(dmouth(0.15, 0.065, smile=0.7), col="1E4A12", tongue="FF6F91", pos=(0, None, -0.1), closed=0.4)
    # tongue: modelled shot out; Unity keeps it rolled in and flicks it on a coin
    c.bone("Tongue", V3(0, -0.5, -0.12), V3(0, -0.7, -0.12), "Head", roll=(0, 0, 1))
    tg, ts = tube([V3(0, -0.47, -0.12), V3(0, -0.62, -0.1), V3(0, -0.8, -0.08)], [0.04, 0.04, 0.036], sides=7, tip=False)
    c.add(tg, "FF5F8A>FF8FAE", bone="Tongue", name="TongueLong", smooth=0.8)
    c.ball(0.065, "FF5F8A>FF8FAE", pos=(0, -0.82, -0.08), scale=(1.1, 0.9, 0.9), bone="Tongue", name="TongueTip", smooth=0.8)
    # crown (Jiggle_1)
    cr = V3(-0.22, 0.12, 0.42)
    c.bone("Jiggle_1", cr, cr + V3(0, 0, 0.2), "Head")
    band, _ = tube([cr + V3(0.0, 0, 0.0), cr + V3(0, 0, 0.07)], [0.11, 0.11], sides=12, tip=False)
    c.add(band, "E8A400>FFE066", bone="Jiggle_1", metal=0.8, smooth=0.9, name="Crown")
    for k in range(5):
        a = 2 * math.pi * k / 5
        q = cr + V3(0.1 * math.cos(a), 0.1 * math.sin(a), 0.07)
        c.add(oriented(cone(0.03, 0.0, 0.08, 5), q + V3(0, 0, 0.035), (0, 0, 1)), "E8A400>FFE066", bone="Jiggle_1", metal=0.8, smooth=0.9, name="Point")
    c.ball(0.03, "FF3B5C=", pos=cr + V3(0, -0.105, 0.04), bone="Jiggle_1", name="Ruby", segs=8, rings=6, smooth=0.95)
    for sgn in (-1, 1):
        for k in (-1, 0, 1):
            c.box((0.08, 0.17, 0.05), 0.024, "28A020>6AE04A", pos=(0.22 * sgn + 0.07 * k, -0.42, -0.475), rot=(0, 0, 18 * k), name="Toe")
    return c.finish_pal(build_ribbit.__doc__, juice=dict(squish=0.75))


# ============================================================================================ Kit - the fox
@pal
def build_kit():
    """Kit: a tangerine fox block with big springy ears tipped in black, a white muzzle with a button nose, amber-bright eyes
    and a huge fluffy white-tipped tail that wags and streams behind."""
    c = Pal("Kit")
    c.body("F25F00>FFA040", r=0.23)
    muzzle = [(-0.42, -0.06), (-0.3, 0.0), (-0.16, -0.02), (0.0, -0.08), (0.16, -0.02), (0.3, 0.0), (0.42, -0.06), (0.36, -0.28),
              (0.2, -0.4), (0.0, -0.44), (-0.2, -0.4), (-0.36, -0.28)]
    c.stick(muzzle, "F2E6DA>FFFFFF", depth=0.02, at_=(0, None, -0.05), name="Muzzle", smooth=0.5, centre=(0, -0.22))
    for sgn in (-1, 1):
        jn = "Jiggle_" + ("1" if sgn > 0 else "2")
        c.bone(jn, V3(0.25 * sgn, 0.02, 0.45), V3(0.3 * sgn, 0.02, 0.85), "Head")
        taper_ear(c, (0.25 * sgn, 0.02, 0.42), (0.36, 0.12, 0.44), "F25F00>FF9A3A", inner="FFE6CC>FFFFFF", tip="2A1A12", bone=jn,
                  lean=(-12 * sgn, 0), taper=0.1, r=0.045)
    c.eyes(xs=(-0.17, 0.17), z=0.12, w=0.14, h=0.165, outline="A83400", ow=0.03, pupil="FF9F1A>5A2200", gaze=(0.04, 0.2))
    c.ball(0.055, "1A1A1A>3A3A3A", pos=(0, -0.53, -0.08), scale=(1.3, 0.8, 0.85), name="Nose", segs=10, rings=7, smooth=0.9)
    c.cheeks("FF8FA0", xs=(-0.33, 0.33), z=-0.1, w=0.055, h=0.034)
    c.mouth(dmouth(0.06, 0.045, smile=0.5), col="4A1A0A", tongue="FF6F91", pos=(0, None, -0.19), closed=0.3)
    # tail: Wag_1 root, hair chain of puffs
    root = V3(0, 0.48, -0.2)
    c.bone("Wag_1", root, root + V3(0, 0.15, 0.05), "Head")
    pts = [root + V3(0, 0.02, 0), V3(0.04, 0.72, -0.06), V3(0.1, 0.92, 0.08)]
    names = c.chain(pts, "Wag_1")
    puffs = []
    for k, (t, rr) in enumerate(((0.05, 0.14), (0.3, 0.2), (0.58, 0.22), (0.82, 0.18))):
        q = polyline(*pts, n=11)[int(t * 10)]
        bm = sphere(rr, 14, 9, (1, 1.15, 1))
        at(bm, q)
        tsv = [t] * len(bm.verts)
        c.add(bm, "F25F00>FFA040" if k < 3 else "F2E6DA>FFFFFF", chain=names, ts=t, name="Tail")
    c.ball(0.13, "F2E6DA>FFFFFF", pos=polyline(*pts, n=11)[10] + V3(0.01, 0.05, 0.02), name="TailTip", bone=names[2])
    feet(c, "2A1A12", size=(0.15, 0.18, 0.05))
    return c.finish_pal(build_kit.__doc__, juice=dict(squish=0.6))


# ============================================================================================ Buzz - the bee
@pal
def build_buzz():
    """Buzz: a fuzzy honey-yellow bee block with two black stripes, glassy wings buzzing on its back, springy antennae
    with bobbles, a tiny stinger and the happiest cheeks."""
    c = Pal("Buzz")
    c.body("FFB800>FFE45C", r=0.26)
    for z in (-0.12, -0.34):
        c.add(ring(z, 0.12, 0.014, body_r=0.26, sink=0.03), "1C1830>3A3456", name="Stripe", smooth=0.4)
    c.eyes(xs=(-0.175, 0.175), z=0.12, w=0.15, h=0.18, outline="3A2A00", ow=0.03, pupil=PUPIL, gaze=(0.04, 0.22))
    c.cheeks("FF6A4D", xs=(-0.34, 0.34), z=-0.04, w=0.06, h=0.036)
    c.mouth(dmouth(0.06, 0.045, smile=0.45), col="4A1A0A", tongue="FF6F91", pos=(0, None, -0.04), closed=0.3, depth=0.024)
    for sgn, side in ((1, "L"), (-1, "R")):
        root = V3(0.12 * sgn, 0.18, 0.5)
        c.bone("Flap_%s_1" % side, root, root + V3(0.2 * sgn, 0.1, 0.05), "Head")
        for (ln, wd, ang) in ((0.46, 0.19, 25), (0.34, 0.14, 55)):
            bm = leaf(ln, wd, 7, curl=0.0)
            M = Matrix.Translation(root) @ Matrix.Rotation(math.radians(-38 * sgn), 4, 'Y') @ Matrix.Rotation(math.radians(-(90 - ang) * sgn), 4, 'Z')
            bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
            c.add(bm, "BFEFFF>FFFFFF", bone="Flap_%s_1" % side, name="Wing", smooth=0.95)
        jn = "Jiggle_" + ("1" if sgn > 0 else "2")
        base = V3(0.14 * sgn, -0.3, 0.48)
        c.bone(jn, base, base + V3(0.05 * sgn, -0.04, 0.25), "Head")
        stalk, _ = tube(polyline(base, base + V3(0.03 * sgn, -0.03, 0.14), base + V3(0.08 * sgn, -0.06, 0.24), n=5), [0.018, 0.017, 0.016, 0.015, 0.014], sides=5)
        c.add(stalk, "1C1830", bone=jn, name="Antenna")
        c.ball(0.05, "1C1830>3A3456", pos=base + V3(0.085 * sgn, -0.065, 0.27), bone=jn, name="Bobble", segs=10, rings=7, smooth=0.9)
    c.add(oriented(cone(0.06, 0.0, 0.14, 8), V3(0, 0.56, -0.25), (0, 1, -0.2)), "1C1830>3A3456", name="Stinger", smooth=0.7)
    feet(c, "1C1830", size=(0.14, 0.17, 0.05))
    shine(c, x=-0.33, z=0.37, w=0.04, h=0.06)
    return c.finish_pal(build_buzz.__doc__, juice=dict(squish=0.7, flap_hz=14))


# ============================================================================================ Drako - the baby dragon
@pal
def build_drako():
    """Drako: a jade baby-dragon block with golden belly plates, cream horns, an orange spiked back, little wings that beat,
    a spade-tipped tail that wags, tiny fangs and molten-gold eyes. Breathes a puff of smoke now and then."""
    c = Pal("Drako")
    c.body("0FA878>5CF2C4", r=0.22)
    c.stick(oval(0.3, 0.15, 26, 0, 0), "FFB347>FFE0A0", depth=0.018, at_=(0, None, -0.37), name="Belly", smooth=0.6)
    for z in (-0.33, -0.41):
        c.stick(oval(0.22 if z > -0.35 else 0.2, 0.008, 16, 0, 0), "E8862A", depth=0.022, at_=(0, None, z), name="BellyLine", smooth=0.5)
    for sgn in (-1, 1):
        horn = polyline(V3(0.2 * sgn, -0.05, 0.46), V3(0.25 * sgn, 0.02, 0.62), V3(0.27 * sgn, 0.18, 0.72), n=6)
        bm, _ = tube(horn, [0.07, 0.062, 0.05, 0.036, 0.022, 0.004], sides=7)
        c.add(bm, "F0DFA8>FFFFFF", name="Horn", smooth=0.6)
        c.box((0.06, 0.2, 0.14), 0.03, "0FA878>5CF2C4", pos=(0.5 * sgn, 0.05, 0.3), rot=(0, 25 * sgn, 0), taper=0.4, name="EarFin")
    for k, (y, hh) in enumerate(((-0.12, 0.13), (0.08, 0.16), (0.27, 0.14), (0.44, 0.1))):
        bm = soft_box((0.05, 0.16, hh), 0.022, nr=2, nf=1, taper=0.25)
        at(bm, (0, y, 0.5 + hh / 2 - 0.02))
        c.add(bm, "FF6A1A>FFB347", name="Spike", smooth=0.6)
    c.eyes(xs=(-0.175, 0.175), z=0.08, w=0.15, h=0.175, outline="0A6048", ow=0.03, pupil="FFB000>9A2E00", gaze=(0.04, 0.2),
           brow="0A6048", brow_tilt=8, brow_lift=-0.01)
    c.cheeks("FF7FA0", xs=(-0.34, 0.34), z=-0.11, w=0.058, h=0.035)
    c.mouth(dmouth(0.09, 0.055, smile=0.5), col="3A0A10", tongue="FF5F7F", pos=(0, None, -0.19), closed=0.32)
    for sgn in (-1, 1):
        c.add(oriented(cone(0.02, 0.002, 0.06, 6), V3(0.055 * sgn, -0.525, -0.2), (0, -0.4, -1)), "FFFFFF=", bone="Mouth", name="Fang", smooth=0.6)
        c.ball(0.018, "0A6048", pos=(0.05 * sgn, -0.52, -0.08), name="Nostril", segs=6, rings=5)
    for sgn, side in ((1, "L"), (-1, "R")):
        root = V3(0.42 * sgn, 0.22, 0.38)
        c.bone("Flap_%s_1" % side, root, root + V3(0.15 * sgn, 0.08, 0.1), "Head")
        pts = [(0, 0), (0.12, 0.18), (0.32, 0.3), (0.4, 0.2), (0.33, 0.12), (0.28, 0.02), (0.2, 0.06), (0.14, -0.04)]
        bm = slab([(p[0] * sgn, p[1]) for p in pts], 0.03, fwd=(0, 1, 0), right=(1, 0, 0), at_=root)
        bmesh.ops.rotate(bm, cent=root, matrix=Matrix.Rotation(math.radians(-30 * sgn), 3, 'Z'), verts=bm.verts[:])
        c.add(bm, "FF8A1F>FFC870", bone="Flap_%s_1" % side, name="Wing", smooth=0.5)
        rib, _ = tube([root, root + V3(0.28 * sgn * 0.86, 0.28 * 0.5 * sgn * sgn, 0.3)], [0.025, 0.015], sides=5)
        c.add(rib, "0FA878>5CF2C4", bone="Flap_%s_1" % side, name="WingArm")
    root = V3(0, 0.46, -0.3)
    c.bone("Wag_1", root, root + V3(0, 0.15, 0.05), "Head")
    pts = [root, V3(0.06, 0.7, -0.32), V3(0.16, 0.88, -0.22)]
    names = chain_tube(c, pts, [0.13, 0.11, 0.09, 0.07, 0.05, 0.035], "0FA878>5CF2C4", parent="Wag_1", sides=8, name="Tail", n=6)
    spade = [(0, -0.02), (0.08, 0.04), (0.1, 0.12), (0.0, 0.2), (-0.1, 0.12), (-0.08, 0.04)]
    bm = slab(spade, 0.04, fwd=(1, 0, 0), right=(0, 1, 0), at_=V3(0.16, 0.9, -0.24))
    bmesh.ops.rotate(bm, cent=V3(0.16, 0.9, -0.24), matrix=Matrix.Rotation(math.radians(-60), 3, 'X'), verts=bm.verts[:])
    c.add(bm, "FF6A1A>FFB347", chain=names, ts=1.0, name="Spade")
    feet(c, "0A8A60", size=(0.17, 0.2, 0.055))
    shine(c, x=-0.33, z=0.37, w=0.04, h=0.06)
    return c.finish_pal(build_drako.__doc__, juice=dict(squish=0.45))


# ============================================================================================ Bamboo - the panda
@pal
def build_bamboo():
    """Bamboo: a snow-white panda block with round black ears that bounce, black eye patches round shiny eyes, rosy cheeks,
    stubby black paws and a bamboo stalk with leaves it munches on the go."""
    c = Pal("Bamboo")
    c.body("DCE3F0>FFFFFF", r=0.26)
    for sgn in (-1, 1):
        jn = "Jiggle_" + ("1" if sgn > 0 else "2")
        c.bone(jn, V3(0.3 * sgn, 0.08, 0.45), V3(0.34 * sgn, 0.08, 0.7), "Head")
        c.ball(0.14, "1C1C28>3A3A4A", pos=(0.32 * sgn, 0.08, 0.53), scale=(1, 0.62, 0.95), bone=jn, name="Ear", segs=14, rings=9)
        c.stick(oval(0.165, 0.2, 24, 0, 0, math.radians(-24 * sgn)), "1C1C28>2E2E3E", depth=0.014, at_=(0.2 * sgn, None, 0.02),
                name="Patch", smooth=0.5)
    c.eyes(xs=(-0.18, 0.18), z=0.06, w=0.112, h=0.13, outline="FFFFFF=", ow=0.02, pupil=PUPIL, gaze=(0.04, 0.22), tilt=-8)
    c.cheeks("FF8FB3", xs=(-0.35, 0.35), z=-0.17, w=0.06, h=0.036)
    c.ball(0.05, "1C1C28>3A3A4A", pos=(0, -0.535, -0.13), scale=(1.3, 0.7, 0.85), name="Nose", segs=10, rings=7, smooth=0.9)
    c.mouth(dmouth(0.06, 0.05, smile=0.5), col="2A0A14", tongue="FF6F91", pos=(0, None, -0.23), closed=0.3)
    side_flaps(c, "1C1C28>3A3A4A", size=(0.09, 0.2, 0.24), z=-0.16, root_z=0.0, tilt=10, name="Arm")
    feet(c, "1C1C28", size=(0.18, 0.2, 0.06))
    # bamboo stalk on Swing_1 at the right side, leaves on a hair chain
    grip = V3(-0.66, -0.1, -0.05)
    c.bone("Swing_1", grip, grip + V3(0, 0, 0.3), "Head")
    for k in range(3):
        seg, _ = tube([grip + V3(0, 0, -0.12 + 0.2 * k), grip + V3(0, 0, -0.12 + 0.2 * k + 0.19)], [0.05, 0.05], sides=8, tip=False)
        c.add(seg, "3DB83A>8FE86A", bone="Swing_1", name="Stalk", smooth=0.5)
        c.ball(0.058, "2E9A2E>6AD04A", pos=grip + V3(0, 0, -0.12 + 0.2 * k + 0.19), scale=(1, 1, 0.3), bone="Swing_1", name="Node", segs=10, rings=5)
    names = c.chain([grip + V3(0, 0, 0.47), grip + V3(-0.05, 0.03, 0.58), grip + V3(-0.12, 0.08, 0.66)], "Swing_1")
    for k, (rz, ry) in enumerate(((40, 20), (150, -10), (260, 30))):
        bm = leaf(0.22, 0.06, 6, curl=0.04)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(grip + V3(0, 0, 0.47 + 0.04 * k)) @ Matrix.Rotation(math.radians(rz), 4, 'Z') @
                            Matrix.Rotation(math.radians(-30), 4, 'X'), verts=bm.verts[:])
        c.add(bm, "2FA82A>8AE85A", chain=names, ts=0.6 + 0.2 * k, name="Leaf", smooth=0.5)
    c.box((0.14, 0.14, 0.14), 0.06, "1C1C28>3A3A4A", pos=grip + V3(0.02, -0.02, 0.05), bone="Swing_1", name="Paw")
    return c.finish_pal(build_bamboo.__doc__, juice=dict(squish=0.75, chew=1.0))


# ============================================================================================ Mochi - the calico cat
@pal
def build_mochi():
    """Mochi: a cream calico cat block with orange and cocoa patches, pointy springy ears, whiskers, emerald eyes, a ':3'
    smile, a red collar with a golden bell that jingles, and a curly striped tail that wags."""
    c = Pal("Mochi")
    c.body("F5DDC0>FFF8EE", r=0.25)
    c.stick(blob(0.2, 22, seed=2, rough=0.25), "FF9A3C>FFB868", depth=0.012, at_=(0.2, 0.05, 0.522), fwd=(0, 0, 1), right=(1, 0, 0), name="Patch")
    c.stick(blob(0.18, 22, seed=5, rough=0.25), "5A3A28>7A5038", depth=0.012, at_=(-0.25, 0.22, 0.522), fwd=(0, 0, 1), right=(1, 0, 0), name="Patch")
    c.stick(blob(0.16, 22, seed=9, rough=0.3), "FF9A3C>FFB868", depth=0.012, at_=(0.522, 0.15, 0.05), fwd=(1, 0, 0), right=(0, 1, 0), name="Patch")
    c.stick(blob(0.15, 22, seed=4, rough=0.3), "5A3A28>7A5038", depth=0.012, at_=(-0.522, -0.1, 0.2), fwd=(-1, 0, 0), right=(0, -1, 0), name="Patch")
    for sgn in (-1, 1):
        jn = "Jiggle_" + ("1" if sgn > 0 else "2")
        c.bone(jn, V3(0.27 * sgn, 0.02, 0.45), V3(0.3 * sgn, 0.02, 0.8), "Head")
        taper_ear(c, (0.27 * sgn, 0.02, 0.42), (0.27, 0.1, 0.27), "F5DDC0>FFF8EE" if sgn < 0 else "FF9A3C>FFB868", inner="FF9AB8>FFC8DA",
                  bone=jn, lean=(-14 * sgn, 0), taper=0.12, r=0.04)
    c.eyes(xs=(-0.175, 0.175), z=0.08, w=0.15, h=0.18, outline="7A4A2A", ow=0.03, pupil="3DDC84>0B5A2E", gaze=(0.04, 0.22))
    c.add(sticker(tri(0.04, 0.025, 0, 0, down=True), 0.014, (0, -1, 0), (1, 0, 0), V3(0, c.fy, -0.11), 2, 0.02), "FF6F9A", name="Nose", smooth=0.8)
    cat = []
    for i in range(17):
        x = -0.09 + 0.18 * i / 16
        cat.append((x, -0.03 * abs(math.sin(math.pi * (x / 0.09)))))
    for i in range(17):
        x = 0.09 - 0.18 * i / 16
        cat.append((x, -0.05 - 0.03 * abs(math.sin(math.pi * (x / 0.09)))))
    c.mouth(cat, col="5A2A1A", tongue="FF7F9F", pos=(0, None, -0.15), closed=0.5, tongue_pts=oval(0.035, 0.02, 12, 0, -0.06))
    for sgn in (-1, 1):
        for k, dz in enumerate((-0.035, 0.0, 0.035)):
            c.box((0.2, 0.012, 0.012), 0.005, "5A3A28", pos=(0.34 * sgn, -0.53, -0.12 + dz), rot=(0, -dz * 4 * sgn * 57, 0), name="Whisker")
    c.cheeks("FF9AB8", xs=(-0.33, 0.33), z=-0.06, w=0.055, h=0.033)
    c.add(ring(-0.3, 0.085, 0.04, body_r=0.25), "E01E3A>FF4D5E", name="Collar", smooth=0.4)
    c.bone("Jiggle_3", V3(0, -0.53, -0.33), V3(0, -0.53, -0.45), "Head")
    c.ball(0.065, "E8A400>FFE066", pos=(0, -0.57, -0.39), bone="Jiggle_3", name="Bell", segs=12, rings=8, smooth=0.95)
    c.box((0.09, 0.02, 0.012), 0.005, "8A5A00", pos=(0, -0.63, -0.4), bone="Jiggle_3", name="BellSlot")
    root = V3(0.1, 0.48, -0.28)
    c.bone("Wag_1", root, root + V3(0, 0.15, 0.05), "Head")
    pts = [root, V3(0.16, 0.68, -0.2), V3(0.2, 0.74, 0.05), V3(0.08, 0.66, 0.22)]
    chain_tube(c, pts, [0.07, 0.068, 0.066, 0.064, 0.06, 0.055, 0.048, 0.03], "FF9A3C>FFB868", parent="Wag_1", sides=8, name="Tail", n=8)
    feet(c, "F5DDC0>FFF8EE", size=(0.17, 0.2, 0.055))
    return c.finish_pal(build_mochi.__doc__, juice=dict(squish=0.75))


# ============================================================================================ Beep - the robot
@pal
def build_beep():
    """Beep: a chrome-and-cobalt robot block with glowing cyan LED eyes on a dark visor, a bass speaker that pumps on its
    chest, side panels with bolts, a springy antenna with a red beacon, and little thrusters underneath."""
    c = Pal("Beep")
    c.body("8C9CB8>E8EEF8", r=0.16, smooth=0.85)
    for sgn in (-1, 1):
        c.box((0.06, 0.86, 0.86), 0.06, "1F5FE8>4F95FF", pos=(0.5 * sgn, 0, 0), name="Panel", smooth=0.7, metal=0.3)
        for (y, z) in ((-0.32, 0.32), (0.32, 0.32), (-0.32, -0.32), (0.32, -0.32)):
            c.ball(0.03, "D8E2F2>FFFFFF", pos=(0.535 * sgn, y, z), scale=(0.6, 1, 1), name="Rivet", segs=8, rings=5, smooth=0.9)
        c.box((0.07, 0.2, 0.2), 0.05, "2EE6FF>A8F8FF!0.5", pos=(0.545 * sgn, 0, 0.05), name="Knob", smooth=0.9)
    visor = [(x * 1.0, z) for (x, z) in oval(0.4, 0.21, 32)]
    c.stick(visor, "0E1430>1E2850", depth=0.016, at_=(0, None, 0.17), name="Visor", smooth=0.95)
    c.eyes(xs=(-0.17, 0.17), z=0.17, w=0.13, h=0.13, depth=0.04, outline="1EC8FF!0.9", ow=0.022, white="BFFBFF!0.7",
           pupil="0A3A6E>06163A", pw=0.55, ph=0.55, gaze=(0.0, 0.1), white_smooth=0.95, look=(0.5, 0.35, 0.35))
    c.bone("Pulse_1", V3(0, -0.5, -0.24), V3(0, -0.62, -0.24), "Head", roll=(0, 0, 1))
    for (rr, col, d) in ((0.17, "2A3350>3E4A6E", 0.01), (0.13, "141A33>242C4E", 0.02), (0.06, "8C9CB8>D8E2F2", 0.034)):
        c.add(sticker(oval(rr, rr, 28), d, (0, -1, 0), (1, 0, 0), V3(0, -0.5, -0.24), 2, 0.02), col, bone="Pulse_1", name="Speaker", smooth=0.8)
    c.bone("Jiggle_1", V3(0.18, 0.05, 0.5), V3(0.2, 0.05, 0.8), "Head")
    stalk, _ = tube([V3(0.18, 0.05, 0.48), V3(0.19, 0.05, 0.62), V3(0.2, 0.05, 0.75)], [0.02, 0.018, 0.016], sides=6, tip=False)
    c.add(stalk, "5A6A88>B8C4D8", bone="Jiggle_1", metal=0.6, name="Antenna")
    c.ball(0.06, "FF2E4A>FF8A9A!0.9", pos=(0.2, 0.05, 0.79), bone="Jiggle_1", name="Beacon", segs=12, rings=8, smooth=0.95)
    c.box((0.16, 0.16, 0.05), 0.03, "5A6A88>B8C4D8", pos=(0.18, 0.05, 0.5), name="AntennaBase", metal=0.6)
    for sgn in (-1, 1):
        c.add(oriented(cone(0.07, 0.09, 0.08, 10), V3(0.22 * sgn, 0.25, -0.47), (0, 0, -1)), "3A4460>8C9CB8", metal=0.6, name="Thruster")
    shine(c, x=-0.33, z=0.38, w=0.04, h=0.06)
    return c.finish_pal(build_beep.__doc__, juice=dict(squish=0.2))


# ============================================================================================ Twinkle - the unicorn
@pal
def build_twinkle():
    """Twinkle: a cotton-candy unicorn block with a golden spiral horn that sparkles, a flowing rainbow mane and tail, long
    lashes over violet eyes, heart cheeks and a soft muzzle."""
    c = Pal("Twinkle")
    c.body("FF7CC0>FFC9E6", r=0.25)
    c.stick(oval(0.27, 0.15, 28, 0, 0), "FFD9EC>FFF4FA", depth=0.03, at_=(0, None, -0.3), name="Muzzle", smooth=0.6)
    for sgn in (-1, 1):
        c.stick(oval(0.026, 0.018, 10), "F07AB4", depth=0.036, at_=(0.08 * sgn, None, -0.25), name="Nostril", smooth=0.4)
    # horn: cone + spiral ridge, sparkle star on Pulse_1
    base = V3(0, -0.22, 0.48)
    tipp = base + V3(0, -0.12, 0.42)
    hornbm = cone(0.085, 0.006, (tipp - base).length, 12)
    at(hornbm, (0, 0, (tipp - base).length / 2))
    oriented(hornbm, base, tipp - base)
    c.add(hornbm, "FFB300>FFE680!0.2", metal=0.6, smooth=0.9, name="Horn")
    spiral = [base.lerp(tipp, t) + (V3(math.cos(t * 6 * math.pi), math.sin(t * 6 * math.pi), 0)) * 0.085 * (1 - t) for t in np.linspace(0.02, 0.9, 30)]
    bm, _ = tube(spiral, [0.018 * (1 - t * 0.8) for t in np.linspace(0, 1, 30)], sides=5)
    c.add(bm, "FFCB2E>FFF2A8!0.2", metal=0.6, smooth=0.9, name="HornSpiral")
    c.bone("Pulse_1", tipp, tipp + V3(0, 0, 0.1), "Head")
    c.add(sticker(star(0.07, 0.025, 4, rot=90), 0.01, (0, -1, 0), (1, 0, 0), tipp + V3(0, -0.02, 0.0), 2, 0.01), "FFFFFF!1.0", bone="Pulse_1", name="Sparkle", smooth=0.9)
    rainbow = ("FF4F6D", "FF9F1C", "FFE14D", "5BE37D", "3DB2FF", "A66CFF")
    for k, col in enumerate(rainbow):
        y0 = -0.08 + 0.1 * k
        p0 = V3(0.02, y0, 0.5); p1 = V3(-0.22, y0 + 0.03, 0.58); p2 = V3(-0.5, y0 + 0.08, 0.32 - 0.03 * k)
        chain_tube(c, [p0, p1, p2], [0.085, 0.095, 0.09, 0.08, 0.06, 0.025], col + ">" + col, sides=7, flat=0.7, name="Mane", n=6)
    chain_tube(c, [V3(0.0, -0.32, 0.47), V3(0.12, -0.42, 0.45), V3(0.2, -0.5, 0.36)], [0.06, 0.065, 0.055, 0.04, 0.02], "A66CFF>C9A2FF", sides=6, flat=0.6, name="Forelock", n=5)
    for sgn in (-1, 1):
        jn = "Jiggle_" + ("1" if sgn > 0 else "2")
        c.bone(jn, V3(0.3 * sgn, 0.05, 0.45), V3(0.34 * sgn, 0.05, 0.7), "Head")
        taper_ear(c, (0.3 * sgn, 0.05, 0.42), (0.17, 0.08, 0.2), "FF7CC0>FFB8DC", inner="FFE0F0", bone=jn, lean=(-18 * sgn, 0), taper=0.15, r=0.03)
    c.eyes(xs=(-0.175, 0.175), z=0.1, w=0.15, h=0.18, outline="C2185B", ow=0.03, pupil="8B5CFF>2A0A6B", gaze=(0.04, 0.22), lashes="3A0A3A")
    c.cheeks("FF4F9A", xs=(-0.36, 0.36), z=-0.1, w=0.05, h=0.05, shape="heart")
    c.mouth(dmouth(0.05, 0.04, smile=0.5), col="5A0A3A", tongue="FF7FA0", pos=(0, c.fy - 0.028, -0.36), closed=0.3)
    for k, col in enumerate(rainbow[::2]):
        p0 = V3(-0.04 + 0.04 * k, 0.48, -0.1); p1 = V3(-0.06 + 0.06 * k, 0.7, -0.2); p2 = V3(-0.1 + 0.1 * k, 0.86, -0.36)
        chain_tube(c, [p0, p1, p2], [0.075, 0.07, 0.06, 0.045, 0.02], col + ">" + col, sides=7, flat=0.7, name="Tail", n=5)
    feet(c, "E0559A", size=(0.16, 0.2, 0.055))
    return c.finish_pal(build_twinkle.__doc__, juice=dict(squish=0.7))


# ============================================================================================ round 2 (2026-12-07)
# The hammer, a simple Paper.io-look penguin, four more buddies and the Pal Squad (five ORIGINAL heroes: armoured tech,
# shield captain, rock strongman, stealth cat, speedster - no real franchise's look, names or emblems).
# Baby schema throughout: big eyes set low on a tall face, round soft corners, cheeks, small mouths, big heads.

def rrect(w, h, n=5.0, k=36, cx=0.0, cy=0.0):
    """a rounded-rectangle outline (superellipse) for stickers / slabs."""
    out = []
    for i in range(k):
        a = 2 * math.pi * i / k; cs, sn = math.cos(a), math.sin(a)
        out.append((cx + w * math.copysign(abs(cs) ** (2 / n), cs), cy + h * math.copysign(abs(sn) ** (2 / n), sn)))
    return out


def ngon(r, k=6, rot=0.0, cx=0.0, cy=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / k), cy + r * math.sin(rot + 2 * math.pi * i / k)) for i in range(k)]


def side_right(sgn):
    """the sticker / slab 'right' axis for the +X (sgn 1) or -X (sgn -1) face, seen from outside."""
    return (0, sgn, 0)


def crack(c, fwd, right, at0, segs, col="FF5A00>FFC24A!1.0", bone="Head"):
    """a glowing crack: short thin capsules (cx, cy, half length, angle deg) on a face."""
    for (cx, cy, ln, ang) in segs:
        c.add(sticker(oval(ln, 0.016, 12, cx, cy, math.radians(ang)), 0.012, fwd, right, at0, 2, 0.02, centre=(cx, cy)), col,
              bone=bone, name="Magma", smooth=0.6)


# ============================================================================================ Hammer - the storm hammer
@pal
def build_hammer():
    """Stormhammer: the hammer itself is the hero - a bevelled steel-blue head with slate bands, a lightning rune glowing on
    each striking face, a riveted front boss, a leather-wrapped handle with gold collars and a wrist strap that swings in the
    wind. Flies head-first (turn locked), ratchets a quarter roll on every tap and spins right round on every 8th coin."""
    c = Pal("Hammer")
    S = "Spin_1"
    c.bone(S, V3(0, 0.0, 0.0), V3(0, -0.3, 0.0), "Head", roll=(0, 0, 1))
    c.add(at(soft_box((0.8, 1.0, 1.0), 0.06, nr=3, nf=1)), "524E6E>7A779A", bone=S, metal=0.45, smooth=0.75, name="Body")
    for sgn in (-1, 1):
        bm = soft_box((1.0, 1.0, 0.13), 0.03, nr=2, nf=1, taper=0.76)
        at(bm, (0, 0, 0.065)); oriented(bm, V3(0.39 * sgn, 0, 0), (sgn, 0, 0))
        c.add(bm, "7FB2F0>B8DEFF", bone=S, metal=0.55, smooth=0.9, name="Bevel")
        bm = soft_box((0.72, 0.72, 0.03), 0.04, nr=2, nf=1)
        oriented(bm, V3(0.515 * sgn, 0, 0), (sgn, 0, 0))
        c.add(bm, "4A7FD0>6FA6EC", bone=S, metal=0.55, smooth=0.92, name="Strike")
        bolt = [(-0.05, 0.19), (0.09, 0.19), (0.015, 0.03), (0.1, 0.03), (-0.09, -0.21), (-0.015, -0.04), (-0.1, -0.04)]
        c.add(sticker(bolt, 0.014, (sgn, 0, 0), side_right(sgn), V3(0.53 * sgn, 0, 0), 2, 0.02, centre=(0.0, 0.0)), "8FF6FF!1.0",
              bone=S, name="Rune", smooth=0.9)
        for (y, z) in ((-0.27, 0.27), (0.27, 0.27), (-0.27, -0.27), (0.27, -0.27)):
            c.add(sticker(ngon(0.028, 8), 0.01, (sgn, 0, 0), side_right(sgn), V3(0.53 * sgn, y, z), 2, 0.02), "BFE6FF!0.5",
                  bone=S, name="RuneDot", smooth=0.9)
    boss = cone(0.17, 0.15, 0.07, 20); at(boss, (0, 0, 0.035)); oriented(boss, V3(0, -0.5, 0), (0, -1, 0))
    c.add(boss, "2C2944>4A4668", bone=S, metal=0.6, smooth=0.85, name="Boss")
    rim = torus(0.17, 0.028, 22, 6); oriented(rim, V3(0, -0.535, 0), (0, -1, 0))
    c.add(rim, "C9D3EA>FFFFFF", bone=S, metal=0.8, smooth=0.9, name="BossRim")
    c.add(sticker(star(0.075, 0.03, 4, rot=45), 0.012, (0, -1, 0), (1, 0, 0), V3(0, -0.57, 0), 2, 0.02), "8FF6FF!0.9", bone=S, name="BossRune", smooth=0.9)
    for (x, z) in ((-0.3, 0.38), (0.3, 0.38), (-0.3, -0.38), (0.3, -0.38)):
        c.ball(0.03, "D8E2F2>FFFFFF", pos=(x, -0.505, z), scale=(1, 0.5, 1), bone=S, segs=8, rings=5, name="Rivet", smooth=0.9)
    c.add(sticker(star(0.11, 0.022, 4, rot=45), 0.01, (0, 0, 1), (1, 0, 0), V3(0.0, -0.08, 0.5), 2, 0.02), "FFFFFF!0.8", bone=S, name="Glint", smooth=1.0)
    # handle: leather, a spiral wrap, gold collars, a heavy pommel with a rune gem and a wrist strap (hair chain)
    h = cone(0.125, 0.115, 0.62, 16); oriented(h, V3(0, 0.81, -0.02), (0, 1, 0))
    c.add(h, "6E3418>A35A2E", bone=S, smooth=0.3, name="Handle")
    sp = [V3(0.13 * math.cos(t * 2 * math.pi * 5.5), 0.56 + 0.52 * t, -0.02 + 0.13 * math.sin(t * 2 * math.pi * 5.5)) for t in np.linspace(0, 1, 56)]
    bm, _ = tube(sp, [0.024] * 56, sides=5, tip=False)
    c.add(bm, "3E1C0C>5A2A12", bone=S, smooth=0.3, name="Wrap")
    for y in (0.535, 1.12):
        bm = torus(0.145, 0.032, 20, 6); oriented(bm, V3(0, y, -0.02), (0, 1, 0))
        c.add(bm, "E8A400>FFE066", bone=S, metal=0.85, smooth=0.9, name="Collar")
    pm = cone(0.17, 0.15, 0.13, 18); oriented(pm, V3(0, 1.2, -0.02), (0, 1, 0))
    c.add(pm, "2C2944>4F4B6E", bone=S, metal=0.55, smooth=0.85, name="Pommel")
    c.ball(0.15, "2C2944>4F4B6E", pos=(0, 1.27, -0.02), scale=(1, 0.42, 1), bone=S, segs=16, rings=8, name="PommelCap", smooth=0.85)
    c.add(sticker(ngon(0.055, 6), 0.012, (0, 1, 0), (-1, 0, 0), V3(0, 1.333, -0.02), 2, 0.02), "8FF6FF!1.0", bone=S, name="PommelGem", smooth=0.95)
    chain_tube(c, [V3(0, 1.27, -0.12), V3(0.0, 1.36, -0.25), V3(0.02, 1.48, -0.36)], [0.045, 0.045, 0.044, 0.042, 0.04, 0.03],
               "6E3418>A35A2E", parent=S, sides=6, flat=0.35, name="Strap")
    return c.finish_pal(build_hammer.__doc__, juice=dict(squish=0.25))


# ============================================================================================ Waddle - the simple penguin
@pal
def build_waddle():
    """Waddle: a chunky little penguin block in the simple Paper.io look - slate-blue body, a snow-white bib wrapping round
    its front, a wide orange bill that honks open on coins, a sunny brow stripe, shiny button eyes with rosy cheeks, flippers
    that paddle and a flat tail that wags behind."""
    c = Pal("Waddle")
    c.body("4A5688>6C7CB6", r=0.1, smooth=0.55)
    c.add(at(soft_box((1.026, 0.5, 0.43), 0.1, nr=3, nf=1), (0, -0.263, -0.285)), "E6E3F4>FFFFFF", name="Bib", smooth=0.5)
    c.box((0.94, 0.07, 0.085), 0.03, "FFAE12>FFD23A", pos=(0, -0.522, 0.41), rot=(0, -3, 0), name="BrowStripe")
    c.eyes(xs=(-0.21, 0.21), z=0.235, w=0.075, h=0.092, depth=0.035, outline="1C1236", ow=0.012, white="261640=", pupil="261640>140A26",
           pw=0.9, ph=0.9, gaze=(0.0, 0.0), look=(0.25, 0.2, 0.2), ring_smooth=0.5)
    c.cheeks("FF8AB0", xs=(-0.37, 0.37), z=0.13, w=0.06, h=0.034)
    c.box((0.52, 0.27, 0.115), 0.035, "FF7410>FFA436", pos=(0, -0.62, 0.055), name="Bill")
    c.bone("Jaw", (0, -0.52, -0.005), (0, -0.64, -0.005), "Head", roll=(0, 0, 1))
    c.box((0.46, 0.23, 0.08), 0.03, "E25A00>FF8A1A", pos=(0, -0.6, -0.045), bone="Jaw", name="BillLow")
    side_flaps(c, "3E4A7C>5A68A0", size=(0.06, 0.46, 0.44), z=-0.05, y=0.06, tilt=6, root_z=0.16, name="Flipper", out=0.53)
    c.bone("Wag_1", V3(0, 0.46, -0.42), V3(0, 0.74, -0.42), "Head")
    c.box((0.58, 0.36, 0.1), 0.04, "5A68A0>8C98CC", pos=(0, 0.63, -0.445), bone="Wag_1", name="Tail")
    feet(c, "FF8A1A", xs=(-0.22, 0.22), y=-0.45, size=(0.2, 0.16, 0.05))
    return c.finish_pal(build_waddle.__doc__, juice=dict(squish=0.6))


# ============================================================================================ Chomp - the shark
@pal
def build_chomp():
    """Chomp: a grinning shark block - ocean-blue back, white belly band, a big toothy smile that chomps on every coin, a swept
    dorsal fin with a band-aid (it has stories), gill slits, fins that paddle and a tail that swishes."""
    c = Pal("Chomp")
    c.body("2466C8>58A8FF", r=0.22)
    c.add(at(soft_box((1.026, 1.026, 0.42), 0.21, nr=3, nf=1), (0, 0, -0.29)), "E4F2FF>FFFFFF", name="Belly", smooth=0.5)
    fy = -0.513
    c.eyes(xs=(-0.185, 0.185), z=0.13, w=0.135, h=0.16, outline="0E2A66", ow=0.028, pupil=PUPIL, gaze=(0.03, 0.18),
           brow="0E2A66", brow_tilt=14, brow_lift=-0.015, look=(0.5, 0.35, 0.35))
    c.cheeks("FF7FA8", xs=(-0.35, 0.35), z=-0.02, w=0.055, h=0.032)
    c.mouth(dmouth(0.29, 0.13, smile=0.45), col="2A0A2E", tongue="FF6F91", pos=(0, fy, -0.25), closed=0.55)
    for k in range(7):
        x = -0.24 + 0.08 * k
        top = -0.25 + 0.45 * 0.13 * (x / 0.29) ** 2
        c.add(sticker(tri(0.032, 0.035, 0, 0, down=True), 0.028, (0, -1, 0), (1, 0, 0), V3(x, fy, top - 0.03), 2, 0.02), "FFFFFF=",
              bone="Mouth", name="Tooth", smooth=0.6)
    fin = [(-0.22, 0.0), (0.18, 0.0), (0.24, 0.08), (0.3, 0.2), (0.34, 0.34), (0.28, 0.33), (0.12, 0.24), (-0.08, 0.1)]
    c.add(slab(fin, 0.075, (1, 0, 0), (0, 1, 0), V3(0, 0.02, 0.46)), "2466C8>6FB8FF", name="Dorsal", smooth=0.55)
    for sgn in (-1, 1):
        at0 = V3(0.04 * sgn, 0.3, 0.68)
        c.add(sticker(oval(0.07, 0.028, 14, 0, 0, 0.6 * sgn), 0.01, (sgn, 0, 0), side_right(sgn), at0, 2, 0.02), "FFC7A0", name="BandAid", smooth=0.4)
        c.add(sticker(oval(0.022, 0.02, 10), 0.014, (sgn, 0, 0), side_right(sgn), at0, 2, 0.02), "F0A07A", name="BandAidPad", smooth=0.4)
        for k, y in enumerate((-0.12, -0.02, 0.08)):
            c.add(sticker(oval(0.014, 0.1 - 0.012 * k, 12), 0.012, (sgn, 0, 0), side_right(sgn), V3(0.5 * sgn, y, 0.1), 2, 0.02), "123E8A",
                  name="Gill", smooth=0.4)
    for sgn, side in ((1, "L"), (-1, "R")):
        root = V3(0.5 * sgn, -0.05, -0.12)
        c.bone("Flap_%s_1" % side, root, root + V3(0.15 * sgn, 0.1, -0.05), "Head")
        pts = [(p[0], p[1] * sgn) for p in [(0.0, -0.12), (0.0, 0.12), (0.2, 0.3), (0.27, 0.27), (0.18, 0.02)]]
        c.add(slab(pts, 0.05, (0, 0, 1), (sgn, 0, 0), root - V3(0.03 * sgn, 0, 0)), "1E58B8>4F95F0", bone="Flap_%s_1" % side, name="Fin", smooth=0.55)
    c.bone("Wag_1", V3(0, 0.46, -0.05), V3(0, 0.75, -0.05), "Head")
    tail = [(0.0, -0.1), (0.0, 0.1), (0.12, 0.12), (0.28, 0.34), (0.33, 0.31), (0.24, 0.05), (0.31, -0.2), (0.26, -0.23), (0.12, -0.1)]
    c.add(slab(tail, 0.07, (1, 0, 0), (0, 1, 0), V3(0, 0.47, -0.05)), "2466C8>6FB8FF", bone="Wag_1", name="Tail", smooth=0.55)
    shine(c, x=-0.34, z=0.37, w=0.04, h=0.06)
    return c.finish_pal(build_chomp.__doc__, juice=dict(squish=0.55))


# ============================================================================================ Leo - the lion
@pal
def build_leo():
    """Leo: a sunny lion block with a huge fluffy two-tone mane that bounces and blows in the wind, round ears peeking out, a
    cream muzzle with a heart nose and whiskers, warm amber eyes and a tufted tail that wags when coins roll in."""
    c = Pal("Leo")
    c.body("FFAA14>FFD64A", r=0.24)
    for k in range(11):                                   # the front mane ring (hair chains: wind + gravity)
        a = math.radians(-28 + 236 * k / 10)
        cs, sn = math.cos(a), math.sin(a); m = max(abs(cs), abs(sn))
        p0 = V3(0.44 * cs / m, -0.34, 0.44 * sn / m); out = V3(cs, 0, sn)
        p1 = p0 + out * 0.17 + V3(0, 0.1, 0); p2 = p0 + out * 0.27 + V3(0, 0.3, -0.04)
        p2.z = max(p2.z, -0.42)
        chain_tube(c, [p0, p1, p2], [0.13, 0.15, 0.14, 0.11, 0.07, 0.03], "D9500C>FF8A2E" if k % 2 else "F06A10>FFA845",
                   sides=8, flat=0.85, name="Mane", n=6)
    for k in range(4):                                    # a back row over the crown
        x = -0.27 + 0.18 * k
        p0 = V3(x, 0.05, 0.47); p1 = V3(x * 1.2, 0.28, 0.6); p2 = V3(x * 1.4, 0.55, 0.5)
        chain_tube(c, [p0, p1, p2], [0.12, 0.14, 0.12, 0.08, 0.03], "D9500C>FF8A2E", sides=7, flat=0.85, name="ManeBack", n=5)
    for sgn in (-1, 1):
        jn = "Jiggle_" + ("1" if sgn > 0 else "2")
        c.bone(jn, V3(0.32 * sgn, 0.1, 0.5), V3(0.34 * sgn, 0.1, 0.72), "Head")
        c.ball(0.12, "FFAA14>FFD64A", pos=(0.33 * sgn, 0.1, 0.6), scale=(1, 0.55, 1), bone=jn, segs=14, rings=9, name="Ear")
        c.ball(0.07, "FF9A8A>FFC2B8", pos=(0.33 * sgn, 0.045, 0.6), scale=(1, 0.3, 1), bone=jn, segs=12, rings=7, name="EarIn")
    c.stick(oval(0.23, 0.15, 28), "FFF0CC>FFFBEA", depth=0.035, at_=(0, None, -0.24), name="Muzzle", smooth=0.55)
    c.add(sticker(heart(0.06), 0.022, (0, -1, 0), (1, 0, 0), V3(0, -0.535, -0.14), 2, 0.02), "D81B60>FF5A8A", name="Nose", smooth=0.8)
    c.mouth(dmouth(0.06, 0.05, smile=0.5), col="5A1A10", tongue="FF7F90", pos=(0, -0.535, -0.27), closed=0.3)
    for sgn in (-1, 1):
        for k in range(3):
            c.add(sticker(oval(0.075, 0.009, 10, 0, 0, (k - 1) * 0.2 * sgn), 0.01, (0, -1, 0), (1, 0, 0), V3(0.27 * sgn, -0.535, -0.2 - 0.035 * k), 2, 0.01),
                  "B86A1A", name="Whisker", smooth=0.4)
    c.eyes(xs=(-0.18, 0.18), z=0.06, w=0.14, h=0.165, outline="A84A00", ow=0.028, pupil="F08A00>4A1E00", gaze=(0.03, 0.2),
           brow="B5520A", brow_tilt=-6, brow_lift=-0.02, look=(0.5, 0.4, 0.35))
    c.cheeks("FF7F9A", xs=(-0.33, 0.33), z=-0.1, w=0.05, h=0.03)
    c.bone("Wag_1", V3(0, 0.5, -0.25), V3(0, 0.75, -0.1), "Head")
    tl, _ = tube(polyline(V3(0, 0.48, -0.28), V3(0.03, 0.66, -0.25), V3(0.06, 0.78, -0.05), n=8), [0.04, 0.038, 0.036, 0.034, 0.032, 0.03, 0.03, 0.03], sides=6)
    c.add(tl, "FFAA14>FFD64A", bone="Wag_1", name="Tail")
    c.ball(0.085, "D9500C>FF8A2E", pos=(0.06, 0.8, 0.0), bone="Wag_1", segs=12, rings=8, scale=(1, 1, 1.25), name="TailTuft")
    feet(c, "FFC94A")
    return c.finish_pal(build_leo.__doc__, juice=dict(squish=0.65))


# ============================================================================================ Shinobi - the ninja
@pal
def build_shinobi():
    """Shinobi: a charcoal ninja block with a peach eye-slot, sharp determined eyes, a crimson headband whose long tails stream
    behind, a katana slung across its back, a throwing star holstered on its hip and soft little split-toe feet."""
    c = Pal("Shinobi")
    c.body("20263A>3C4766", r=0.2)
    c.stick(rrect(0.42, 0.14, 6.0), "FFD2B0>FFE6D2", depth=0.022, at_=(0, None, 0.09), name="EyeSlot", smooth=0.55)
    c.eyes(xs=(-0.17, 0.17), z=0.08, w=0.115, h=0.095, face_d=0.522, outline="141826", ow=0.02, pupil="2FA0FF>0A1A46", gaze=(0.03, 0.12),
           brow="141826", brow_tilt=20, brow_lift=-0.07, look=(0.5, 0.3, 0.3))
    c.add(ring(0.34, 0.12, 0.055, body_r=0.2, half=0.505), "D8102E>FF4D5E", name="Headband", smooth=0.35)
    c.ball(0.075, "D8102E>FF4D5E", pos=(0.0, 0.55, 0.34), scale=(1.2, 0.8, 1), name="Knot", segs=12, rings=8)
    for x in (-0.07, 0.07):
        p0 = V3(x, 0.55, 0.32); p1 = V3(x * 2.2, 0.75, 0.22); p2 = V3(x * 3.5, 0.98, 0.06)
        bm = soft_box((0.12, 0.035, 0.5), 0.016, nr=2, nf=1); at(bm, (0, 0, 0.25)); oriented(bm, p0, p2 - p0)
        c.chain_part(bm, "D8102E>FF4D5E", [p0, p1, p2], name="BandTail", smooth=0.35)
    c.add(ring(-0.3, 0.08, 0.04, body_r=0.2, half=0.505), "48526E>66729A", name="Sash", smooth=0.4)
    a0 = V3(-0.34, 0.53, -0.32); a1 = V3(0.34, 0.53, 0.3); d = a1 - a0; dn = d.normalized()
    sc = soft_box((0.075, 0.05, d.length), 0.024, nr=2, nf=1); oriented(sc, (a0 + a1) / 2, d)
    c.add(sc, "5A0F1E>8A1A30", name="Scabbard", smooth=0.6)
    guard = cone(0.075, 0.075, 0.022, 12); oriented(guard, a1 + dn * 0.012, d)
    c.add(guard, "E8A400>FFE066", metal=0.8, smooth=0.9, name="Tsuba")
    grip = soft_box((0.06, 0.06, 0.24), 0.02, nr=2, nf=1); oriented(grip, a1 + dn * 0.14, d)
    c.add(grip, "1A1A24>2E2E3A", name="Grip", smooth=0.4)
    for t in (0.05, 0.11, 0.17, 0.23):
        c.ball(0.034, "D8102E>FF4D5E", pos=tuple(a1 + dn * (0.02 + t)), scale=(1, 1, 0.5), segs=6, rings=4, name="GripWrap")
    c.ball(0.042, "E8A400>FFE066", pos=tuple(a1 + dn * 0.28), segs=8, rings=5, name="Kashira")
    c.add(slab(star(0.13, 0.045, 4, rot=45), 0.022, (-1, 0, 0), side_right(-1), V3(-0.515, 0.12, -0.12)), "B8C4D8>EEF2FA",
          metal=0.8, smooth=0.9, name="Shuriken")
    c.ball(0.03, "3C4766", pos=(-0.53, 0.12, -0.12), scale=(0.5, 1, 1), segs=8, rings=5, name="ShurikenHole")
    feet(c, "DDE3EE", size=(0.18, 0.21, 0.06))
    shine(c, x=-0.34, z=0.37, w=0.035, h=0.05)
    return c.finish_pal(build_shinobi.__doc__, juice=dict(squish=0.45))


# ============================================================================================ Stacky - the burger
@pal
def build_stacky():
    """Stacky: a square cheeseburger with a face on the top bun - sesame seeds, melty cheese dripping off the corners, a frilly
    lettuce collar, tomato peeking out and a toothpick flag with an olive that boings on every landing. The squishiest snack."""
    c = Pal("Stacky")
    c.box((1.0, 1.0, 0.25), 0.11, "D27A26>F2A54A", pos=(0, 0, -0.375), name="BunLow", nr=3, smooth=0.45)
    c.box((1.06, 1.06, 0.16), 0.07, "4E220E>7A3E1E", pos=(0, 0, -0.18), name="Patty", nr=3, smooth=0.35)
    ch = soft_box((1.1, 1.1, 0.035), 0.02, nr=2, nf=1)
    bmesh.ops.rotate(ch, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(9), 3, 'Z'), verts=ch.verts[:])
    at(ch, (0, 0, -0.085)); c.add(ch, "FFB80E>FFD84A", name="Cheese", smooth=0.6)
    for (x, y, h) in ((-0.458, -0.631, 0.13), (0.631, -0.458, 0.17), (0.08, -0.56, 0.1)):
        c.box((0.09, 0.05, h), 0.04, "FFB80E>FFD84A", pos=(x, y, -0.085 - h / 2 + 0.01), name="Drip", nr=2)
    let = ring(-0.03, 0.07, 0.1, body_r=0.14, half=0.5, half_z=0.6)
    for v in let.verts:
        v.co.z += 0.022 * math.sin(math.atan2(v.co.y, v.co.x) * 14)
    c.add(let, "34B82A>78E04A", name="Lettuce", smooth=0.5)
    for (x, y) in ((0.32, -0.3), (-0.35, 0.3)):
        c.box((0.5, 0.5, 0.05), 0.08, "D81E2E>FF5A4A", pos=(x, y, 0.025), name="Tomato", nr=2)
    c.box((1.0, 1.0, 0.46), 0.2, "E0832A>FFB65A", pos=(0, 0, 0.27), name="BunTop", nr=4, nf=2, smooth=0.5, bulge=0.025)
    rnd = np.random.default_rng(7)
    for (x, y) in ((-0.25, -0.2), (0.05, -0.3), (0.3, -0.12), (-0.1, 0.05), (0.22, 0.22), (-0.3, 0.25), (0.0, 0.35), (0.35, 0.4),
                   (-0.38, -0.38), (0.12, -0.05)):
        c.ball(0.042, "FFF6DC>FFFFFF", pos=(x, y, 0.515), scale=(1.0, 0.6, 0.35), rot=(0, 0, float(rnd.uniform(0, 180))), segs=8, rings=5,
               name="Seed", smooth=0.7)
    c.fy = -0.52
    c.eyes(xs=(-0.175, 0.175), z=0.29, w=0.125, h=0.145, outline="8A3A0A", ow=0.026, pupil=PUPIL, gaze=(0.04, 0.2), look=(0.5, 0.35, 0.35))
    c.cheeks("FF6F8A", xs=(-0.34, 0.34), z=0.16, w=0.06, h=0.035)
    c.mouth(dmouth(0.075, 0.06, smile=0.4), col="4A1006", tongue="FF6F91", pos=(0, None, 0.13), closed=0.3)
    c.bone("Jiggle_1", V3(0.12, 0.08, 0.5), V3(0.13, 0.08, 0.9), "Head")
    pick, _ = tube([V3(0.12, 0.08, 0.42), V3(0.125, 0.08, 0.66), V3(0.13, 0.08, 0.88)], [0.016, 0.014, 0.012], sides=6, tip=False)
    c.add(pick, "F2D6A0>FFF0D0", bone="Jiggle_1", name="Pick")
    c.add(slab([(0.0, 0.0), (0.2, 0.03), (0.17, 0.09), (0.2, 0.15), (0.0, 0.14)], 0.012, (0, -1, 0), (1, 0, 0), V3(0.13, 0.08, 0.72)),
          "FF3B4E>FF6F7A", bone="Jiggle_1", name="Flag", smooth=0.4)
    c.ball(0.055, "6BBF2E>9BE85A", pos=(0.12, 0.08, 0.57), bone="Jiggle_1", segs=12, rings=8, name="Olive")
    return c.finish_pal(build_stacky.__doc__, juice=dict(squish=0.85))


# ============================================================================================ the Pal Squad (original heroes)
@pal
def build_volt():
    """Volt (Pal Squad): an armoured inventor hero - pearl-white plates with teal panels, a wide glowing amber visor, a hex
    power core pulsing on its chest, floating gauntlets with glowing palms that jab on every tap, swept helmet fins and jets."""
    c = Pal("Volt")
    c.body("C9D4E4>FFFFFF", r=0.18, smooth=0.85)
    c.box((0.12, 0.72, 0.06), 0.03, "0FA89C>3FE0D0", pos=(0, 0.02, 0.51), name="Crest", metal=0.35)
    for sgn in (-1, 1):
        c.box((0.05, 0.66, 0.56), 0.05, "0FA89C>3FE0D0", pos=(0.5 * sgn, 0.04, -0.08), name="Panel", smooth=0.8, metal=0.35)
        fin = [(p[0], p[1] * sgn) for p in [(0.0, 0.0), (0.32, 0.0), (0.44, 0.22), (0.12, 0.1)]]
        c.add(slab(fin, 0.04, (sgn, 0, 0), (0, 1, 0), V3(0.52 * sgn, -0.1, 0.24)), "0FA89C>3FE0D0", name="Fin", metal=0.35, smooth=0.8)
    c.stick(rrect(0.45, 0.15, 5.0), "2A3448>46526E", depth=0.015, at_=(0, None, 0.1), name="VisorFrame", smooth=0.8)
    c.stick(rrect(0.41, 0.115, 5.0), "FF8A1A>FFC04A!0.7", depth=0.026, at_=(0, None, 0.1), name="Visor", smooth=0.95)
    c.eyes(xs=(-0.17, 0.17), z=0.1, w=0.11, h=0.085, depth=0.03, face_d=0.526, outline="FFD27A!0.8", ow=0.012, white="FFF6D8!0.9",
           pupil="FF7A00>7A2A00", pw=0.55, ph=0.6, gaze=(0.0, 0.1), look=(0.45, 0.3, 0.3))
    for x in (-0.08, 0.0, 0.08):
        c.stick(rrect(0.022, 0.012, 4.0, 16), "6A7894", depth=0.01, at_=(x, None, -0.1), name="Grill", smooth=0.6)
    c.stick(ngon(0.15, 6, rot=math.pi / 6), "2A3448>46526E", depth=0.02, at_=(0, None, -0.28), name="CoreRim", smooth=0.8)
    c.bone("Pulse_1", V3(0, -0.5, -0.28), V3(0, -0.62, -0.28), "Head", roll=(0, 0, 1))
    c.add(sticker(ngon(0.1, 6, rot=math.pi / 6), 0.04, (0, -1, 0), (1, 0, 0), V3(0, -0.5, -0.28), 2, 0.02), "3FE0FF>C8FBFF!1.0",
          bone="Pulse_1", name="Core", smooth=0.95)
    for sgn, side in ((1, "L"), (-1, "R")):
        g = V3(0.66 * sgn, -0.14, -0.14)
        c.bone("Punch_" + side, g + V3(0, 0.12, 0), g, "Head")
        c.box((0.24, 0.3, 0.24), 0.08, "C9D4E4>FFFFFF", pos=g, bone="Punch_" + side, name="Gauntlet", smooth=0.85, nr=3, metal=0.3)
        c.box((0.26, 0.1, 0.26), 0.04, "0FA89C>3FE0D0", pos=g + V3(0, 0.13, 0), bone="Punch_" + side, name="Cuff", metal=0.35)
        c.add(sticker(ngon(0.065, 12), 0.015, (0, -1, 0), (1, 0, 0), g + V3(0, -0.15, 0), 2, 0.02), "FFC04A!1.0", bone="Punch_" + side, name="Palm", smooth=0.95)
        c.add(oriented(cone(0.09, 0.11, 0.12, 12), V3(0.2 * sgn, 0.56, -0.18), (0, 1, 0)), "46526E>8A98B0", metal=0.6, name="Jet")
        c.add(sticker(ngon(0.075, 12), 0.012, (0, 1, 0), (-1, 0, 0), V3(0.2 * sgn, 0.625, -0.18), 2, 0.02), "FF8A1A>FFE08A!1.0", name="JetGlow", smooth=0.9)
    shine(c, x=-0.34, z=0.37, w=0.04, h=0.06)
    return c.finish_pal(build_volt.__doc__, juice=dict(squish=0.3))


@pal
def build_bulwark():
    """Bulwark (Pal Squad): the shield captain - an emerald block in a gold crested helmet with cheek guards and a streaming
    orange plume, brave brows and a hero grin, and a big hexagonal sun-shield that wobbles as it runs and spins like a saw
    blade on every 8th coin."""
    c = Pal("Bulwark")
    c.body("0C8A58>2FD18A", r=0.22)
    c.add(ring(0.3, 0.1, 0.05, body_r=0.22, half=0.51), "E8A400>FFDC5A", metal=0.8, smooth=0.9, name="HelmRim")
    c.box((0.9, 0.9, 0.12), 0.1, "E8A400>FFDC5A", pos=(0, 0, 0.5), metal=0.8, smooth=0.9, name="HelmCap", nr=3)
    for sgn in (-1, 1):
        c.box((0.06, 0.2, 0.42), 0.03, "E8A400>FFDC5A", pos=(0.51 * sgn, -0.36, 0.1), metal=0.8, smooth=0.9, name="CheekGuard")
    for k in range(5):
        y = -0.28 + 0.15 * k
        chain_tube(c, [V3(0, y, 0.55), V3(0, y + 0.08, 0.78 - 0.02 * k), V3(0, y + 0.3, 0.86 - 0.06 * k)], [0.075, 0.085, 0.08, 0.06, 0.03],
                   "FF6A10>FFC04A", sides=6, flat=0.5, name="Plume", n=5)
    c.eyes(xs=(-0.17, 0.17), z=0.03, w=0.13, h=0.15, outline="07502F", ow=0.026, pupil="2F8BFF>0A1A52", gaze=(0.03, 0.18),
           brow="07502F", brow_tilt=10, brow_lift=-0.04, look=(0.5, 0.35, 0.35))
    c.cheeks("FF7F9A", xs=(-0.33, 0.33), z=-0.13, w=0.05, h=0.03)
    c.mouth(dmouth(0.11, 0.06, smile=0.55), col="3A0A12", tongue=None, pos=(0, None, -0.24), closed=0.35)
    c.add(sticker(rrect(0.08, 0.018, 5.0, 24), 0.026, (0, -1, 0), (1, 0, 0), V3(0, -0.5, -0.255), 2, 0.02), "FFFFFF=", bone="Mouth", name="Teeth", smooth=0.6)
    g = V3(0.62, -0.02, -0.08)
    c.bone("Swing_1", g, g + V3(0.0, 0.0, 0.25), "Head")
    c.add(slab(ngon(0.4, 6, rot=math.pi / 2), 0.05, (1, 0, 0), (0, 1, 0), g), "E8A400>FFDC5A", bone="Swing_1", metal=0.8, smooth=0.9, name="ShieldRim")
    c.add(slab(ngon(0.34, 6, rot=math.pi / 2), 0.05, (1, 0, 0), (0, 1, 0), g + V3(0.02, 0, 0)), "0A6E46>23C47E", bone="Swing_1", metal=0.3,
          smooth=0.75, name="ShieldFace")
    c.add(sticker(ngon(0.1, 20), 0.02, (1, 0, 0), (0, 1, 0), g + V3(0.045, 0, 0), 2, 0.02), "FFD84A>FFF2A8!0.3", bone="Swing_1", metal=0.7,
          name="Sun", smooth=0.9)
    for i in range(8):
        a = 2 * math.pi * i / 8; ca, sa = math.cos(a), math.sin(a)
        ray = [(0.13 * ca - 0.035 * sa, 0.13 * sa + 0.035 * ca), (0.13 * ca + 0.035 * sa, 0.13 * sa - 0.035 * ca), (0.25 * ca, 0.25 * sa)]
        c.add(sticker(ray, 0.016, (1, 0, 0), (0, 1, 0), g + V3(0.045, 0, 0), 2, 0.02), "FFD84A>FFF2A8!0.3", bone="Swing_1", metal=0.7,
              name="Ray", smooth=0.9)
    feet(c, "E8A400", size=(0.18, 0.21, 0.06))
    shine(c, x=-0.34, z=0.2, w=0.035, h=0.05)
    return c.finish_pal(build_bulwark.__doc__, juice=dict(squish=0.45))


@pal
def build_boulder():
    """Boulder (Pal Squad): the gentle giant - a craggy granite block with magma glowing through its cracks, teal crystals
    growing from its head, a heavy brow, a big toothy grin and two huge floating rock fists that pound on every tap."""
    c = Pal("Boulder")
    c.body("6A6478>A39CB2", r=0.12, smooth=0.3)
    for (x, y, z, s, rot) in ((0.36, -0.2, 0.42, 0.2, (12, -8, 20)), (-0.38, 0.1, 0.4, 0.22, (-10, 6, 35)), (0.1, 0.32, 0.44, 0.18, (8, 14, -15)),
                              (-0.42, -0.34, -0.36, 0.16, (6, -12, 28)), (0.44, 0.3, -0.3, 0.18, (-14, 10, 12))):
        c.box((s, s * 0.9, s * 0.8), 0.04, "5E5870>8F88A2", pos=(x, y, z), rot=rot, name="Crag", nr=2, smooth=0.3)
    crack(c, (0, -1, 0), (1, 0, 0), V3(0, -0.5, 0), [(-0.33, -0.08, 0.06, 62), (-0.3, -0.18, 0.055, -48), (-0.35, -0.29, 0.05, 70),
                                                    (0.34, 0.3, 0.05, -60), (0.38, 0.2, 0.045, 40)])
    for sgn in (-1, 1):
        crack(c, (sgn, 0, 0), side_right(sgn), V3(0.5 * sgn, 0, 0), [(-0.1, 0.05, 0.07, 55), (0.0, -0.06, 0.07, -35), (0.12, -0.12, 0.06, 50),
                                                                  (0.05, 0.25, 0.05, -20)])
    for (x, y, h, lean) in ((0.18, 0.05, 0.34, -12), (0.31, 0.2, 0.22, -26), (0.05, 0.24, 0.2, 12)):
        cr = cone(0.075, 0.0, h, 6); at(cr, (0, 0, h / 2))
        bmesh.ops.transform(cr, matrix=Matrix.Translation(V3(x, y, 0.42)) @ Matrix.Rotation(math.radians(lean), 4, 'Y'), verts=cr.verts[:])
        c.add(cr, "1FB8A0>8AFFE8!0.35", name="Crystal", smooth=0.9, metal=0.2)
    c.box((0.84, 0.1, 0.1), 0.04, "5A5468>7D7690", pos=(0, -0.54, 0.25), name="BrowRidge", smooth=0.3)
    c.eyes(xs=(-0.17, 0.17), z=0.07, w=0.12, h=0.13, outline="3A3448", ow=0.024, pupil="FF9A1A>7A2A00", gaze=(0.03, 0.15),
           look=(0.5, 0.3, 0.35))
    c.cheeks("FF8A7A", xs=(-0.34, 0.34), z=-0.1, w=0.05, h=0.03)
    c.mouth(dmouth(0.2, 0.09, smile=0.5), col="2A1408", tongue=None, pos=(0, None, -0.22), closed=0.6)
    for k in range(5):
        x = -0.12 + 0.06 * k
        c.add(sticker(rrect(0.024, 0.024, 4.0, 16), 0.026, (0, -1, 0), (1, 0, 0), V3(x, -0.5, -0.222 + 0.045 * (x / 0.2) ** 2 - 0.02), 2, 0.02),
              "FFFFFF=", bone="Mouth", name="Tooth", smooth=0.5)
    for sgn, side in ((1, "L"), (-1, "R")):
        g = V3(0.7 * sgn, -0.12, -0.16)
        c.bone("Punch_" + side, g + V3(0, 0.12, 0), g, "Head")
        c.box((0.36, 0.36, 0.34), 0.08, "6A6478>A39CB2", pos=g, bone="Punch_" + side, name="Fist", smooth=0.3, nr=2)
        for k in range(4):
            c.box((0.075, 0.07, 0.08), 0.025, "5E5870>8F88A2", pos=g + V3((0.12 - 0.08 * k) * sgn, -0.19, 0.08), bone="Punch_" + side, name="Knuckle")
        crack(c, (sgn, 0, 0), side_right(sgn), g + V3(0.18 * sgn, 0, 0), [(0.0, 0.0, 0.06, 30), (0.06, -0.07, 0.04, -40)], bone="Punch_" + side)
    return c.finish_pal(build_boulder.__doc__, juice=dict(squish=0.35))


@pal
def build_nightpaw():
    """Nightpaw (Pal Squad): the stealth cat - a midnight-blue block with a gold domino mask, pointed ears with gold insides,
    glowing lime cat eyes, gold whisker stripes, a gold collar with a star charm and a long curling tail that flicks on coins."""
    c = Pal("Nightpaw")
    c.body("15214E>2C4596", r=0.22)
    mask = [(-0.44, 0.07), (-0.34, 0.16), (-0.1, 0.14), (0, 0.09), (0.1, 0.14), (0.34, 0.16), (0.44, 0.07), (0.38, -0.05), (0.22, -0.11),
            (0.08, -0.07), (0, -0.03), (-0.08, -0.07), (-0.22, -0.11), (-0.38, -0.05)]
    c.stick(mask, "E8A400>FFDC5A", depth=0.022, at_=(0, None, 0.08), name="Mask", smooth=0.85)
    c.eyes(xs=(-0.18, 0.18), z=0.08, w=0.125, h=0.105, face_d=0.522, outline="2A1A00", ow=0.018, white="E8FF8A!0.5",
           pupil="1A3A0A>0A140A", pw=0.32, ph=0.86, gaze=(0.02, 0.0), tilt=10, look=(0.45, 0.25, 0.25))
    for sgn in (-1, 1):
        jn = "Jiggle_" + ("1" if sgn > 0 else "2")
        c.bone(jn, V3(0.3 * sgn, 0.0, 0.45), V3(0.32 * sgn, 0.0, 0.75), "Head")
        taper_ear(c, (0.3 * sgn, 0.0, 0.42), (0.24, 0.1, 0.28), "15214E>2C4596", inner="E8A400>FFDC5A", bone=jn, lean=(-14 * sgn, 0), taper=0.12, r=0.035)
        for k in range(3):
            c.add(sticker(oval(0.065, 0.01, 10, 0, 0, (k - 1) * 0.22 * sgn), 0.01, (0, -1, 0), (1, 0, 0), V3(0.31 * sgn, -0.5, -0.12 - 0.04 * k), 2, 0.01),
                  "FFD24A", name="Whisker", smooth=0.5)
    c.add(sticker(tri(0.035, 0.025, 0, 0, down=True), 0.02, (0, -1, 0), (1, 0, 0), V3(0, -0.5, -0.1), 2, 0.02), "FFB0C8>FFD6E2", name="Nose", smooth=0.7)
    c.mouth(dmouth(0.055, 0.04, smile=0.6), col="0A0A1A", tongue="FF7F9A", pos=(0, None, -0.18), closed=0.3)
    c.add(ring(-0.36, 0.06, 0.04, body_r=0.22, half=0.508), "E8A400>FFDC5A", metal=0.8, smooth=0.9, name="Collar")
    c.add(sticker(star(0.06, 0.026, 5), 0.016, (0, -1, 0), (1, 0, 0), V3(0, -0.545, -0.42), 2, 0.02), "FFF2A8!0.8", metal=0.6, name="Charm", smooth=0.9)
    c.bone("Wag_1", V3(0, 0.48, -0.3), V3(0, 0.72, -0.25), "Head")
    tail = polyline(V3(0, 0.48, -0.3), V3(0, 0.72, -0.25), V3(0.05, 0.9, 0.0), V3(0.02, 0.86, 0.25), V3(-0.08, 0.76, 0.3), n=12)
    bm, _ = tube(tail, [0.05 - 0.0015 * i for i in range(12)], sides=6)
    c.add(bm, "15214E>2C4596", bone="Wag_1", name="Tail")
    c.ball(0.05, "E8A400>FFDC5A", pos=tuple(tail[-1]), bone="Wag_1", segs=10, rings=7, name="TailTip", smooth=0.8)
    feet(c, "0E163A", size=(0.18, 0.21, 0.06))
    shine(c, x=-0.34, z=0.36, w=0.035, h=0.05)
    return c.finish_pal(build_nightpaw.__doc__, juice=dict(squish=0.55))


@pal
def build_zip():
    """Zip (Pal Squad): the speedster - a coral block with windswept platinum hair streaming back, chunky aviator goggles
    pushed up on its forehead, a mint scarf whose tails whip behind, speed chevrons down its sides and mint sneakers."""
    c = Pal("Zip")
    c.body("FF4A5E>FF8A7A", r=0.22)
    for k in range(7):
        x = -0.36 + 0.12 * k
        chain_tube(c, [V3(x, -0.32, 0.46), V3(x * 1.1, -0.05, 0.63), V3(x * 1.15, 0.4, 0.6 - 0.04 * abs(k - 3))],
                   [0.1, 0.11, 0.1, 0.08, 0.05, 0.015], "F2E6B8>FFFFF0", sides=6, flat=0.55, name="Hair", n=6)
    c.add(ring(0.33, 0.07, 0.04, body_r=0.22, half=0.505), "2A2A3A>4A4A5E", name="GoggleStrap", smooth=0.4)
    for sgn in (-1, 1):
        cup = cone(0.115, 0.1, 0.09, 16); at(cup, (0, 0, 0.045)); oriented(cup, V3(0.17 * sgn, -0.5, 0.33), (0, -1, 0))
        c.add(cup, "C9A24A>FFE08A", metal=0.8, smooth=0.9, name="GoggleCup")
        c.add(sticker(ngon(0.085, 16), 0.02, (0, -1, 0), (1, 0, 0), V3(0.17 * sgn, -0.59, 0.33), 2, 0.02), "3FD8FF>C8F6FF!0.25", name="Lens", smooth=1.0)
        for j, cy in enumerate((0.1, -0.08)):
            cx = -0.05 + 0.15 * j
            for (dy, ang) in ((0.045, -45 * sgn), (-0.045, 45 * sgn)):
                c.add(sticker(oval(0.065, 0.02, 12, cx, cy + dy, math.radians(ang)), 0.012, (sgn, 0, 0), side_right(sgn), V3(0.5 * sgn, 0, 0), 2, 0.02,
                              centre=(cx, cy + dy)), "1FD8A8>7BFFD8", name="Chevron", smooth=0.6)
    c.eyes(xs=(-0.175, 0.175), z=0.03, w=0.13, h=0.155, outline="B81E3A", ow=0.028, pupil="1FD8A8>05463A", gaze=(0.05, 0.2), look=(0.5, 0.35, 0.35))
    c.cheeks("FFB0B8", xs=(-0.34, 0.34), z=-0.13, w=0.05, h=0.03)
    c.mouth(dmouth(0.08, 0.05, smile=0.6), col="5A0A1A", tongue="FF8FA0", pos=(0, None, -0.18), closed=0.3)
    c.add(ring(-0.34, 0.13, 0.06, body_r=0.22, half=0.505), "1FD8A8>7BFFD8", name="Scarf", smooth=0.3)
    for x in (0.14, 0.3):
        p0 = V3(x, 0.53, -0.34); p1 = V3(x + 0.02, 0.72, -0.36); p2 = V3(x + 0.04, 0.92, -0.4)
        bm = soft_box((0.13, 0.04, 0.4), 0.018, nr=2, nf=1); at(bm, (0, 0, 0.19)); oriented(bm, p0, p2 - p0)
        c.chain_part(bm, "1FD8A8>7BFFD8", [p0, p1, p2], name="ScarfTail", smooth=0.3)
    feet(c, "1FD8A8", size=(0.19, 0.22, 0.065))
    for x in (-0.2, 0.2):
        c.box((0.195, 0.05, 0.025), 0.01, "FFFFFF=", pos=(x, -0.43, -0.45), name="Stripe")
    shine(c, x=-0.34, z=0.2, w=0.035, h=0.05)
    return c.finish_pal(build_zip.__doc__, juice=dict(squish=0.6))


# ============================================================================================ round 3 (2026-12-07): cars
# Three original car buddies (no real makes, badges or race liveries). Wheels ride Wheel_<pos>_<radius cm> bones that PalJuice
# rolls at the run speed; spoilers on Jiggle_ bones boing on taps / landings; exhaust flames and lamps on Pulse_ bones.

def car_wheel(c, tag, pos, r, w, sgn, tire="2A2A3A>4A4A5E", rim="F4F6FA>FFFFFF", hub="FF2440", lugs=0, whitewall=False):
    """a chunky round toy wheel on its own Wheel_ bone: a fat donut tyre, a rim disc, a 5-point hub star (so the spin
    reads), a hub cap; optional whitewall ring and tread lugs. Bottom = centre z - r (keep it >= -0.5)."""
    pos = V3(*pos)
    name = "Wheel_%s_%d" % (tag, round(r * 100))
    c.bone(name, pos, pos + V3(0.2 * sgn, 0, 0), "Head")
    minor = w * 0.5
    t = torus(r - minor, minor, 22 if lugs else 28, 8 if lugs else 10); oriented(t, pos, (1, 0, 0))
    c.add(t, tire, bone=name, name="Tire", smooth=0.5)
    rr = (r - minor) * 1.02
    rm = cone(rr, rr, w * 0.96, 24); oriented(rm, pos, (1, 0, 0))
    c.add(rm, rim, bone=name, name="Rim", metal=0.5, smooth=0.85)
    face = pos + V3(sgn * w * 0.48, 0, 0)
    c.add(sticker(star(rr * 0.82, rr * 0.34, 5), 0.014, (sgn, 0, 0), side_right(sgn), face, 2, 0.02), hub, bone=name, name="Hub", smooth=0.8)
    c.ball(rr * 0.3, "E8ECF4>FFFFFF", pos=tuple(face + V3(sgn * 0.012, 0, 0)), scale=(0.5, 1, 1), bone=name, segs=10, rings=6, name="HubCap", smooth=0.9)
    if whitewall:
        ww = torus(r - minor * 0.95, 0.016, 28, 5); oriented(ww, pos + V3(sgn * minor * 0.78, 0, 0), (1, 0, 0))
        c.add(ww, "FFFFFF=", bone=name, name="Whitewall", smooth=0.6)
    for k in range(lugs):
        a = 2 * math.pi * k / lugs
        c.box((w * 0.92, 0.07, 0.075), 0.012, tire, pos=tuple(pos + V3(0, (r - 0.015) * math.cos(a), (r - 0.015) * math.sin(a))),
              rot=(math.degrees(a), 0, 0), bone=name, name="Lug", nr=1)


def flame_pts(s=1.0, flip=False, swap=False):
    """a three-tongue flame, base at -x, tongues streaming to +x; flip mirrors x, swap exchanges the axes. Returns (pts,
    centre): the centre sits in the flame base, from where the outline is star-shaped (sticker fans from it)."""
    pts = [(-0.32, -0.02), (-0.2, -0.11), (0.0, -0.12), (0.3, -0.06), (0.1, -0.035), (0.36, 0.03), (0.09, 0.02), (0.27, 0.11),
           (0.0, 0.08), (-0.2, 0.08)]
    def tf(x, y):
        x, y = x * s * (-1 if flip else 1), y * s
        return (y, x) if swap else (x, y)
    return [tf(x, y) for (x, y) in pts], tf(-0.25, 0.0)


def seg_rect(p0, p1, hw):
    """a straight bar from p0 to p1, half width hw (convex: a clean sticker)."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]; ln = math.hypot(dx, dy); nx, ny = -dy / ln * hw, dx / ln * hw
    return [(p0[0] + nx, p0[1] + ny), (p0[0] - nx, p0[1] - ny), (p1[0] - nx, p1[1] - ny), (p1[0] + nx, p1[1] + ny)]


@pal
def build_vroom():
    """Vroom: a candy-red racer block - twin white racing stripes over the roof, a tall white rear wing on struts that boings
    on every tap, glowing exhaust flames that pump to the beat, a lucky 7 on its doors, a cheeky grin over a carbon splitter
    and four chunky wheels with red star hubs that roll at the run speed."""
    c = Pal("Vroom")
    c.body("FF2440>FF6A5A", r=0.22)
    c.add(sticker(rrect(0.36, 0.11, 5.0), 0.014, (0, 0, 1), (1, 0, 0), V3(0, -0.23, 0.5), 2, 0.02), "28386A>5A7AC8", name="Windshield", smooth=0.95)
    c.add(sticker(oval(0.1, 0.018, 12, 0, 0, 0.5), 0.02, (0, 0, 1), (1, 0, 0), V3(-0.14, -0.23, 0.5), 2, 0.02), "FFFFFF!0.3", name="Glare", smooth=1.0)
    for x in (-0.1, 0.1):
        c.add(sticker(rrect(0.05, 0.2, 6.0), 0.012, (0, 0, 1), (1, 0, 0), V3(x, 0.12, 0.5), 2, 0.02), "FFFFFF=", name="Stripe", smooth=0.5)
        c.add(sticker(rrect(0.05, 0.28, 6.0), 0.012, (0, 1, 0), (-1, 0, 0), V3(x, 0.5, 0.05), 2, 0.02), "FFFFFF=", name="StripeBack", smooth=0.5)
    # the rear wing: struts + a tilted white blade + red end plates, all on a spring
    c.bone("Jiggle_1", V3(0, 0.36, 0.5), V3(0, 0.36, 0.78), "Head")
    for x in (-0.22, 0.22):
        c.box((0.05, 0.1, 0.24), 0.02, "1E1E26>3A3A48", pos=(x, 0.38, 0.6), bone="Jiggle_1", name="Strut")
    c.box((1.04, 0.27, 0.055), 0.025, "F2F4FA>FFFFFF", pos=(0, 0.42, 0.73), rot=(-9, 0, 0), bone="Jiggle_1", name="Wing", smooth=0.8)
    c.box((0.9, 0.05, 0.02), 0.008, "FF2440", pos=(0, 0.3, 0.755), rot=(-9, 0, 0), bone="Jiggle_1", name="WingLip")
    for x in (-0.53, 0.53):
        c.box((0.04, 0.32, 0.2), 0.02, "FF2440>FF6A5A", pos=(x, 0.43, 0.7), bone="Jiggle_1", name="EndPlate")
    # face: big confident eyes, cheeks, headlights, a toothy grin, a carbon splitter
    c.eyes(xs=(-0.18, 0.18), z=0.12, w=0.13, h=0.155, outline="8A0A1A", ow=0.028, pupil=PUPIL, gaze=(0.03, 0.18),
           brow="8A0A1A", brow_tilt=12, brow_lift=-0.02, look=(0.5, 0.35, 0.35))
    c.cheeks("FFB0C0", xs=(-0.34, 0.34), z=-0.05, w=0.05, h=0.03)
    for x in (-0.36, 0.36):
        c.stick(rrect(0.065, 0.04, 4.0, 20), "FFF6C8>FFFFFF!0.6", depth=0.02, at_=(x, None, -0.27), name="Headlight", smooth=0.9)
    c.mouth(dmouth(0.15, 0.08, smile=0.55), col="3A0A12", tongue="FF6F91", pos=(0, None, -0.24), closed=0.4)
    c.add(sticker(rrect(0.11, 0.017, 5.0, 24), 0.026, (0, -1, 0), (1, 0, 0), V3(0, -0.5, -0.257), 2, 0.02), "FFFFFF=", bone="Mouth", name="Teeth", smooth=0.6)
    c.box((0.86, 0.12, 0.04), 0.015, "1E1E26>3A3A48", pos=(0, -0.53, -0.47), name="Splitter")
    for sgn in (-1, 1):
        c.add(sticker(ngon(0.12, 28), 0.012, (sgn, 0, 0), side_right(sgn), V3(0.5 * sgn, 0.0, 0.14), 2, 0.02), "FFFFFF=", name="Roundel", smooth=0.5)
        for bar in (seg_rect((-0.055, 0.068), (0.06, 0.068), 0.018), seg_rect((0.05, 0.06), (-0.015, -0.085), 0.019)):   # a lucky 7
            c.add(sticker(bar, 0.02, (sgn, 0, 0), side_right(sgn), V3(0.5 * sgn, 0.0, 0.14), 2, 0.02), "1E1E26", name="Seven", smooth=0.5)
        car_wheel(c, "F" + ("L" if sgn > 0 else "R"), (0.5 * sgn, -0.3, -0.33), 0.17, 0.15, sgn, hub="FF2440")
        car_wheel(c, "B" + ("L" if sgn > 0 else "R"), (0.5 * sgn, 0.3, -0.33), 0.17, 0.15, sgn, hub="FF2440")
    for i, x in enumerate((-0.2, 0.2)):
        pipe = cone(0.05, 0.05, 0.12, 14); oriented(pipe, V3(x, 0.54, -0.3), (0, 1, 0))
        c.add(pipe, "B8C4D8>EEF2FA", metal=0.85, smooth=0.9, name="Exhaust")
        pn = "Pulse_%d" % (i + 1)
        c.bone(pn, V3(x, 0.6, -0.3), V3(x, 0.78, -0.3), "Head")
        fl = cone(0.045, 0.0, 0.17, 12); at(fl, (0, 0, 0.085)); oriented(fl, V3(x, 0.6, -0.3), (0, 1, 0))
        c.add(fl, "FF6A1A>FFE08A!1.0", bone=pn, name="Flame", smooth=0.8)
    shine(c, x=-0.34, z=0.37, w=0.035, h=0.05)
    return c.finish_pal(build_vroom.__doc__, juice=dict(squish=0.5))


@pal
def build_rumble():
    """Rumble: a purple monster-truck block on four giant lugged tyres - a roof light bar that flashes to the beat, chrome
    exhaust stacks puffing smoke rings, a whip antenna with an orange flag that boings, a chrome bull bar, big white star
    decals on its doors and the goofiest grin in the garage. The bounciest ride."""
    c = Pal("Rumble")
    c.body("7A2CFF>A86BFF", r=0.24)
    c.eyes(xs=(-0.19, 0.19), z=0.14, w=0.145, h=0.17, outline="3A1280", ow=0.03, pupil=PUPIL, gaze=(0.03, 0.22),
           brow="3A1280", brow_tilt=-10, brow_lift=0.02, look=(0.5, 0.4, 0.35))
    c.cheeks("FF8AC0", xs=(-0.35, 0.35), z=-0.04, w=0.055, h=0.032)
    c.mouth(dmouth(0.19, 0.11, smile=0.7), col="2A0A3A", tongue="FF6F91", pos=(0, None, -0.19), closed=0.45)
    c.add(sticker(rrect(0.14, 0.018, 5.0, 24), 0.026, (0, -1, 0), (1, 0, 0), V3(0, -0.5, -0.207), 2, 0.02), "FFFFFF=", bone="Mouth", name="Teeth", smooth=0.6)
    bar, _ = tube(polyline(V3(-0.36, -0.5, -0.47), V3(-0.37, -0.6, -0.41), V3(0.37, -0.6, -0.41), V3(0.36, -0.5, -0.47), n=14), [0.03] * 14, sides=7, tip=False)
    c.add(bar, "B8C4D8>EEF2FA", metal=0.85, smooth=0.9, name="BullBar")
    for x in (-0.18, 0.18):
        c.box((0.04, 0.1, 0.06), 0.015, "B8C4D8>EEF2FA", pos=(x, -0.56, -0.41), metal=0.85, name="BullPost")
    # roof light bar (lamps pump on the beat)
    c.box((0.72, 0.13, 0.08), 0.03, "2A2A36>4A4A5A", pos=(0, -0.22, 0.55), name="LightBar")
    c.bone("Pulse_1", V3(0, -0.29, 0.56), V3(0, -0.29, 0.7), "Head")
    for x in (-0.25, -0.083, 0.083, 0.25):
        c.box((0.13, 0.04, 0.06), 0.02, "FFE14A>FFF6B0!0.8", pos=(x, -0.29, 0.555), bone="Pulse_1", name="Lamp")
    # exhaust stacks + puffs
    for i, sgn in enumerate((-1, 1)):
        st, _ = tube([V3(0.34 * sgn, 0.5, -0.05), V3(0.34 * sgn, 0.54, 0.35), V3(0.34 * sgn, 0.54, 0.68)], [0.045, 0.045, 0.05], sides=10, tip=False)
        c.add(st, "B8C4D8>EEF2FA", metal=0.85, smooth=0.9, name="Stack")
        pn = "Pulse_%d" % (i + 2)
        c.bone(pn, V3(0.34 * sgn, 0.54, 0.7), V3(0.34 * sgn, 0.54, 0.9), "Head")
        c.ball(0.075, "EEE6FF>FFFFFF", pos=(0.34 * sgn, 0.56, 0.8), bone=pn, segs=12, rings=8, name="Puff", smooth=0.7)
        c.ball(0.05, "EEE6FF>FFFFFF", pos=(0.36 * sgn, 0.62, 0.9), bone=pn, segs=10, rings=6, name="Puff", smooth=0.7)
    # whip antenna + flag
    c.bone("Jiggle_1", V3(-0.3, 0.3, 0.5), V3(-0.31, 0.32, 0.96), "Head")
    ant, _ = tube([V3(-0.3, 0.3, 0.48), V3(-0.305, 0.31, 0.72), V3(-0.31, 0.32, 0.96)], [0.016, 0.013, 0.01], sides=6, tip=False)
    c.add(ant, "2A2A36>4A4A5A", bone="Jiggle_1", name="Antenna")
    c.add(slab([(0.0, 0.0), (0.2, -0.045), (0.0, -0.1)], 0.014, (1, 0, 0), (0, 1, 0), V3(-0.31, 0.32, 0.96)), "FF7A1A>FFB84A",
          bone="Jiggle_1", name="Flag", smooth=0.4)
    for sgn in (-1, 1):
        at0 = V3(0.5 * sgn, 0.0, 0.3)
        c.add(sticker(ngon(0.13, 28), 0.012, (sgn, 0, 0), side_right(sgn), at0, 2, 0.02), "FFFFFF=", name="StarDisc", smooth=0.5)
        c.add(sticker(star(0.1, 0.042, 5, rot=90), 0.02, (sgn, 0, 0), side_right(sgn), at0, 2, 0.02), "9BFF2A>D8FF7A", name="Star", smooth=0.5)
        for (tag, y) in (("F", -0.3), ("B", 0.3)):
            car_wheel(c, tag + ("L" if sgn > 0 else "R"), (0.57 * sgn, y, -0.2), 0.28, 0.26, sgn, rim="9BFF2A>D8FF7A", hub="7A2CFF", lugs=11)
    shine(c, x=-0.34, z=0.38, w=0.035, h=0.05)
    return c.finish_pal(build_rumble.__doc__, juice=dict(squish=0.8))


@pal
def build_hotshot():
    """Hotshot: a turquoise hot-rod block - a chrome supercharger with an orange scoop throbbing on its hood, hot flames licking
    over the hood and down the sides, zoomie exhaust pipes that spit fire on the beat, a chrome grille grin, a cocky brow and
    raked whitewall wheels (big ones at the back)."""
    c = Pal("Hotshot")
    c.body("0FB8C0>4FEFE6", r=0.22)
    for x in (-0.3, 0.3):     # hood flames streaming back over the roof (+Y), either side of the blower
        pts, cen = flame_pts(0.75, swap=True)
        c.add(sticker(pts, 0.014, (0, 0, 1), (1, 0, 0), V3(x, -0.12, 0.5), 2, 0.02, centre=cen), "FF6A1A>FFD23A", name="HoodFlame", smooth=0.5)
    for sgn in (-1, 1):       # side flames streaming back on both sides (the -X face right axis points forward, so mirror it)
        pts, cen = flame_pts(0.8, flip=sgn < 0)
        c.add(sticker(pts, 0.014, (sgn, 0, 0), side_right(sgn), V3(0.5 * sgn, -0.05, 0.0), 2, 0.02, centre=cen), "FF6A1A>FFD23A", name="SideFlame", smooth=0.5)
    # the blower (throbs on the beat) with a scoop
    c.bone("Pulse_1", V3(0, -0.05, 0.5), V3(0, -0.05, 0.8), "Head")
    c.box((0.36, 0.3, 0.16), 0.04, "B8C4D8>F2F6FF", pos=(0, -0.05, 0.58), bone="Pulse_1", metal=0.85, smooth=0.9, name="Blower")
    for k in range(4):
        c.box((0.38, 0.025, 0.02), 0.008, "8A98B0", pos=(0, -0.17 + 0.08 * k, 0.665), bone="Pulse_1", metal=0.7, name="Fin")
    c.box((0.28, 0.22, 0.09), 0.035, "FF7A1A>FFC04A", pos=(0, -0.08, 0.71), bone="Pulse_1", name="Scoop", smooth=0.6)
    c.add(sticker(rrect(0.1, 0.025, 5.0, 20), 0.012, (0, -1, 0), (1, 0, 0), V3(0, -0.19, 0.715), 2, 0.02), "1A1A24", bone="Pulse_1", name="ScoopMouth", smooth=0.5)
    # zoomie pipes: three each side angling back and up, flames on the tips
    for sgn in (-1, 1):
        pn = "Pulse_%d" % (2 if sgn > 0 else 3)
        c.bone(pn, V3(0.6 * sgn, -0.02, 0.36), V3(0.7 * sgn, 0.06, 0.45), "Head")
        for y in (-0.24, -0.1, 0.04):
            p0 = V3(0.47 * sgn, y, 0.2); p1 = V3(0.6 * sgn, y + 0.12, 0.36)
            pp, _ = tube([p0, (p0 + p1) / 2, p1], [0.034, 0.034, 0.038], sides=8, tip=False)
            c.add(pp, "B8C4D8>EEF2FA", metal=0.85, smooth=0.9, name="Zoomie")
            fl = cone(0.034, 0.0, 0.12, 10); at(fl, (0, 0, 0.06)); oriented(fl, p1, p1 - p0)
            c.add(fl, "FF6A1A>FFE08A!1.0", bone=pn, name="ZoomieFlame", smooth=0.8)
        car_wheel(c, "F" + ("L" if sgn > 0 else "R"), (0.5 * sgn, -0.32, -0.35), 0.15, 0.13, sgn, rim="FF7A1A>FFC04A", hub="FFFFFF", whitewall=True)
        car_wheel(c, "B" + ("L" if sgn > 0 else "R"), (0.5 * sgn, 0.3, -0.29), 0.21, 0.17, sgn, rim="FF7A1A>FFC04A", hub="FFFFFF", whitewall=True)
    c.eyes(xs=(-0.18, 0.18), z=0.1, w=0.13, h=0.14, outline="06585C", ow=0.028, pupil=PUPIL, gaze=(0.06, 0.12),
           brow="06585C", brow_tilt=16, brow_lift=-0.03, look=(0.5, 0.35, 0.35))
    c.cheeks("FF9AB0", xs=(-0.34, 0.34), z=-0.07, w=0.05, h=0.03)
    c.mouth(dmouth(0.15, 0.1, smile=0.35), col="1A1A24", tongue=None, pos=(0, None, -0.22), closed=0.55)
    for x in (-0.1, -0.05, 0.0, 0.05, 0.1):
        c.add(sticker(rrect(0.011, 0.04, 4.0, 12), 0.026, (0, -1, 0), (1, 0, 0), V3(x, -0.5, -0.262), 2, 0.02), "D8E2F2>FFFFFF", bone="Mouth",
              metal=0.7, name="GrilleBar", smooth=0.8)
    c.box((0.84, 0.1, 0.05), 0.02, "B8C4D8>EEF2FA", pos=(0, -0.53, -0.45), metal=0.85, name="Bumper")
    shine(c, x=-0.34, z=0.36, w=0.035, h=0.05)
    return c.finish_pal(build_hotshot.__doc__, juice=dict(squish=0.55))


# ============================================================================================ build
def build(names=None, export_too=False, x0=40.0, step=2.6):
    out = {}
    want = ORDER if not names else [n.strip() for n in names.split(",")]
    for i, n in enumerate(want):
        c = BUILD[n]()
        bpy.data.objects[n].location = (x0 + ORDER.index(n) * step, 0, 0)
        out[n] = dict(tris=c["tris"], bones=c["bones"], chains=c["chains"], swatches=c["swatches"])
        if export_too:
            out[n].update(export_pal(n))
    return out
