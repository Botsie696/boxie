"""
Emoji Squad - boxy one-eyed emoji characters for the curve RESCUE quest (exec after lively_kit.py).

Every character is a rounded emoji cube (mostly yellow, red for the angry ones) whose WHOLE body sits on the EyeSwivel bone,
so Unity's LivelyEye (fullTurn) turns the face to the player. One big eye (eyeball + lids, lids set to the mood), and face
bones that EmojiFace (Unity) animates all the time:
  Mouth      opens / closes (scale on the up axis): laughing bursts, gritted rattle, crying wobble, grin breathing
  Brow       bobs and tilts (angry twitch, sad droop)
  Tongue     wags (Zany)            Blower   party horn unrolls (Partyo)
  Tear_1..4  tears roll down (Sobby) / tears of joy fly out (Giggles)
  Steam_1..2 steam puffs rise (Fury)            Spark_1..3  twinkles / electric crackle (Starry, Volt)
  Hand_L/R   floating gloved hands (bob, wave, punch, clap)     Hat  bounces and tilts     Prop  spins (LivelySpin)
Bone frame (Blender): every face bone points out of the face (-Y) with Z up, so local Z = up, local Y = out.

Usage: g = {"__name__": "emoji"}; exec(lively_kit.py, g); exec(emoji_chars.py, g); g["build"]("Grinny,Fury", export_too=False)
"""
import bpy, bmesh, math, os, json
import numpy as np
from mathutils import Vector, Matrix, Quaternion

EXPORT_DIR = os.path.join(ROOT, r"Assets\Characters\BoxyCharacters\Emoji")
FACE_Y = -0.48          # the front face of the body
BODY = (1.0, 0.96, 0.96)

INK = "4A2A10"          # brows / lips on yellow
CAV = "3B0A14"          # mouth inside
TOOTH = "FFFDF4"
TONGUE = "FF5D7A"
TEAR = "62C6FF"
GLOVE = "FFFFFF"


class EChar(Char):
    """A Char that lives in the Emoji collection."""
    def __init__(self, name, **kw):
        super().__init__(name, **kw)
        lv = bpy.data.collections.get("Lively")
        if lv and self.coll.name in [c.name for c in lv.children]:
            lv.children.unlink(self.coll)
        em = coll("Emoji")
        if self.coll.name not in [c.name for c in em.children]:
            em.children.link(self.coll)

    def face_bone(self, name, at, parent="EyeSwivel"):
        at = Vector(at)
        return self.bone(name, at, at + Vector((0, -0.1, 0)), parent)


def _dark(h, k=0.78):
    c = hexc(h)
    return "".join("%02X" % int(max(0, min(255, round(255 * x * k)))) for x in c)


# ------------------------------------------------------------------------------------------------ face parts
def body(c, col, socket=None, radius=0.17, metal=0.0, smooth=0.45):
    c.add(rounded_box(BODY, radius, 6), col, bone="EyeSwivel", name="Body", smooth=smooth, metal=metal)


def eye(c, col, R=0.21, z=0.11, lid_open=(75, 65), socket=True, pop=0.55):
    """pop = how far the eyeball stands out of the face, in eye radii. Emoji: a gentle dome (0.55; a kids game - a bulging
    eye reads scary). The crew use 0.8: big, round and friendly."""
    cy = FACE_Y - (pop - 1.0) * R
    c.eye(center=(0, cy, z), R=R, pivot=(0, 0, 0), lid_col=col, socket=None, lid_open=lid_open, look=(10, 7, 8))
    if socket:
        d = cy - FACE_Y                                      # + = the eye centre sits behind the face plane
        rr = math.sqrt(max(0.0, R * R - d * d)) if abs(d) < R else R
        bm = torus(rr * 1.04 + 0.012, 0.024, 32, 8)
        bm_xform(bm, Matrix.Translation((0, FACE_Y - 0.008, z)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
        c.add(bm, _dark(col, 0.82), bone="EyeSwivel", name="Socket", smooth=0.5)
    c.meta.update(swivel=dict(yaw=180, up=0, down=0, share=1.0))


def prism(outline, y0, y1):
    """a convex outline in the XZ plane (list of (x, z)) extruded from y0 (front) to y1 (back)."""
    bm = bmesh.new()
    f = [bm.verts.new((x, y0, z)) for x, z in outline]
    b = [bm.verts.new((x, y1, z)) for x, z in outline]
    bm.faces.new(f); bm.faces.new(list(reversed(b)))
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((f[i], f[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def d_outline(w, h, zc, arch=0.0, flip=False, n=18):
    """a D: a flat (or arched) top edge, a half-ellipse below. flip = upside down (a crying / shouting mouth)."""
    pts = []
    for i in range(n + 1):                       # bottom curve, right -> left
        a = math.pi * i / n
        pts.append((w * math.cos(a), -h * math.sin(a)))
    for i in range(1, 6):                        # the top edge, left -> right
        x = -w + 2 * w * i / 6
        pts.append((x, arch * (1 - (x / w) ** 2)))
    top = max(z for _, z in pts)
    pts = [(x, (z - top) + h * 0.5) for x, z in pts]          # centred-ish on the mouth box
    if flip:
        pts = [(x, -z) for x, z in reversed(pts)]
    return [(x, zc + z) for x, z in pts]


def round_outline(w, h, zc, n=20, squish=0.0):
    return [(w * math.cos(TAU * i / n), zc + h * math.sin(TAU * i / n) * (1 - squish * (math.sin(TAU * i / n) > 0))) for i in range(n)]


def mouth(c, outline, zc, teeth_top=0, teeth_bot=0, tongue=True, lip=INK, gold_tooth=-1, tooth_h=0.05):
    """the mouth on the Mouth bone: dark inside, a lip rim, teeth rows, tongue."""
    c.face_bone("Mouth", (0, FACE_Y - 0.02, zc))
    c.add(prism(outline, FACE_Y - 0.012, FACE_Y + 0.05), CAV, bone="Mouth", name="MouthIn", grad=False, smooth=0.6)
    pts = [Vector((x, FACE_Y - 0.014, z)) for x, z in outline] + [Vector((outline[0][0], FACE_Y - 0.014, outline[0][1]))]
    bm, _ = tube(pts, [0.016] * len(pts), 6, flat=0.8, tip=False, base_cap=False)
    c.add(bm, lip, bone="Mouth", name="Lip", smooth=0.6)
    xs = [x for x, _ in outline]; zs = [z for _, z in outline]
    x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)

    def row(n, top):
        if n <= 0: return
        w = (x1 - x0) * 0.8
        tw = w / n
        for i in range(n):
            x = x0 + (x1 - x0) * 0.1 + tw * (i + 0.5)
            # fit inside the outline at this x
            lim = [z for (px, z) in outline if abs(px - x) < (x1 - x0) / len(outline) * 2.5]
            zt = (min(z1, max(lim)) - 0.012) if top else (max(z0, min(lim)) + 0.012)
            h = tooth_h
            zz = zt - h / 2 if top else zt + h / 2
            bm = rounded_box((tw * 0.86, 0.03, h), 0.012, 2)
            bm_xform(bm, Matrix.Translation((x, FACE_Y - 0.02, zz)))
            c.add(bm, "FFC94A" if i == gold_tooth else TOOTH, bone="Mouth", name="Tooth", smooth=0.85,
                  metal=0.7 if i == gold_tooth else 0.0, grad=False)
    row(teeth_top, True); row(teeth_bot, False)
    if tongue:
        bm = sphere(1.0, 14, 8, ((x1 - x0) * 0.26, 0.03, (z1 - z0) * 0.3))
        bm_xform(bm, Matrix.Translation(((x0 + x1) * 0.5 + 0.02, FACE_Y - 0.016, z0 + (z1 - z0) * 0.26)))
        c.add(bm, TONGUE, bone="Mouth", name="Tongue", smooth=0.7)


def brow(c, pts, col=INK, r=0.03, at=None):
    pts = [Vector(p) for p in pts]
    mid = at or sum(pts, Vector()) / len(pts)
    c.face_bone("Brow", mid)
    p = polyline(*pts, n=12)
    bm, _ = tube(p, [r * (0.55 + 0.45 * math.sin(math.pi * i / 11)) + 0.006 for i in range(12)], 7, flat=0.7)
    c.add(bm, col, bone="Brow", name="Brow", smooth=0.5)


def glove(c, side, pos, col=GLOVE, cuff=None, s=1.0, boxing=False):
    nm = "Hand_" + ("L" if side < 0 else "R")
    pos = Vector(pos)
    c.face_bone(nm, pos)
    r = (0.16 if boxing else 0.12) * s
    bm = sphere(r, 16, 10, (1.0, 0.85, 1.08)); bm_xform(bm, Matrix.Translation(pos))
    c.add(bm, col, bone=nm, name="Palm", smooth=0.75)
    bm = sphere(r * 0.42, 10, 8); bm_xform(bm, Matrix.Translation(pos + Vector((-side * r * 0.75, -r * 0.35, r * 0.35))))
    c.add(bm, col, bone=nm, name="Thumb", smooth=0.75)
    bm = torus(r * 0.62, r * 0.24, 18, 8)
    bm_xform(bm, Matrix.Translation(pos + Vector((-side * r * 0.95, 0, -r * 0.15))) @ Matrix.Rotation(math.radians(90), 4, 'Y'))
    c.add(bm, cuff or _dark(col, 0.86), bone=nm, name="Cuff", smooth=0.6)
    if not boxing:
        for k in (-1, 0, 1):    # the cartoon glove's three stitch lines on the back
            p = pos + Vector((side * r * 0.2, -r * 0.82, r * 0.28 * k))
            bm, _ = tube([p, p + Vector((side * r * 0.5, 0.0, 0))], [0.008, 0.008], 4, tip=False)
            c.add(bm, _dark(col, 0.7), bone=nm, name="Stitch")


def tear(c, k, pos, s=1.0):
    nm = "Tear_%d" % k
    pos = Vector(pos)
    c.face_bone(nm, pos)
    bm = sphere(0.05 * s, 12, 8, (1.0, 0.75, 1.0)); bm_xform(bm, Matrix.Translation(pos))
    c.add(bm, TEAR, bone=nm, name="Tear", smooth=0.95, grad=False)
    bm = cone(0.046 * s, 0.0, 0.07 * s, 10); bm_xform(bm, Matrix.Translation(pos + Vector((0, 0, 0.045 * s))))
    c.add(bm, TEAR, bone=nm, name="TearTip", smooth=0.95, grad=False)


def steam(c, k, pos):
    nm = "Steam_%d" % k
    pos = Vector(pos)
    c.face_bone(nm, pos)
    for j, (dx, dz, r) in enumerate(((0, 0, 0.08), (0.06, 0.06, 0.06), (-0.05, 0.07, 0.055))):
        bm = sphere(r, 12, 8); bm_xform(bm, Matrix.Translation(pos + Vector((dx, 0, dz))))
        c.add(bm, "F4F6FF", bone=nm, name="Puff", smooth=0.9)


def spark(c, k, pos, col="FFF3A8", s=1.0, metal=0.0):
    """a 4-point star (flat, double sided) on Spark_k."""
    nm = "Spark_%d" % k
    pos = Vector(pos)
    c.face_bone(nm, pos)
    pts = []
    for i in range(8):
        a = TAU * i / 8 + math.pi / 2
        r = (0.09 if i % 2 == 0 else 0.03) * s
        pts.append((pos.x + r * math.cos(a), pos.z + r * math.sin(a)))
    bm = prism(pts, pos.y - 0.012, pos.y + 0.012)
    c.add(bm, col, bone=nm, name="Spark", smooth=0.9, metal=metal, grad=False)


def hat_bone(c, at):
    c.face_bone("Hat", at)


# ------------------------------------------------------------------------------------------------ the squad
def build_grinny():
    """the classic: a wide toothy grin and a cheeky raised brow - happy just to be here."""
    Y = "FFCC33"
    c = EChar("Grinny", iris=("3B2314", "8A5A2B")); body(c, Y)
    eye(c, Y, lid_open=(78, 58))
    brow(c, [(-0.2, FACE_Y - 0.03, 0.37), (0.0, FACE_Y - 0.035, 0.43), (0.2, FACE_Y - 0.03, 0.41)])
    mouth(c, d_outline(0.27, 0.17, -0.2, arch=0.025), -0.2, teeth_top=6, tongue=True)
    return c


def build_giggles():
    """tears of joy: can't stop laughing, squinting, gloves clutching its sides, tears flying."""
    Y = "FFD447"
    c = EChar("Giggles", iris=("3B2314", "8A5A2B")); body(c, Y)
    eye(c, Y, lid_open=(70, 22))
    brow(c, [(-0.2, FACE_Y - 0.03, 0.36), (0.0, FACE_Y - 0.035, 0.42), (0.2, FACE_Y - 0.03, 0.36)])
    mouth(c, d_outline(0.29, 0.2, -0.2, arch=0.04), -0.2, teeth_top=7, tongue=True)
    for k, (x, z) in enumerate(((-0.27, 0.06), (0.27, 0.06), (-0.31, 0.0), (0.31, 0.0))):
        tear(c, k + 1, (x, FACE_Y - 0.03, z), 1.0 if k < 2 else 0.8)
    glove(c, -1, (-0.6, -0.12, -0.18)); glove(c, 1, (0.6, -0.12, -0.18))
    return c


def build_fury():
    """hopping mad: red hot, gritted teeth, a furious V brow, boxing gloves up and steam out of the top."""
    R = "F0493A"
    c = EChar("Fury", iris=("5A0B0B", "E2402B")); body(c, R)
    eye(c, R, lid_open=(42, 62))
    brow(c, [(-0.24, FACE_Y - 0.04, 0.44), (0.0, FACE_Y - 0.05, 0.33), (0.24, FACE_Y - 0.04, 0.44)], col="5A0E0A", r=0.045,
         at=(0, FACE_Y - 0.04, 0.38))
    mouth(c, [(x, z) for x, z in round_outline(0.25, 0.1, -0.24, 16)], -0.24, teeth_top=6, teeth_bot=6, tongue=False,
          lip="7A140D", tooth_h=0.075)
    glove(c, -1, (-0.6, -0.22, -0.05), col="E0182B", cuff="FFFFFF", boxing=True)
    glove(c, 1, (0.6, -0.22, -0.05), col="E0182B", cuff="FFFFFF", boxing=True)
    steam(c, 1, (-0.24, 0.0, 0.6)); steam(c, 2, (0.24, 0.0, 0.6))
    return c


def build_sobby():
    """a big softie: a wobbly upside-down mouth, a sad brow and a waterfall of tears."""
    Y = "FFD960"
    c = EChar("Sobby", iris=("0B3A6B", "4AA3FF")); body(c, Y)
    eye(c, Y, lid_open=(56, 60))
    brow(c, [(-0.22, FACE_Y - 0.03, 0.34), (0.0, FACE_Y - 0.035, 0.42), (0.22, FACE_Y - 0.03, 0.34)], r=0.028)
    mouth(c, d_outline(0.2, 0.15, -0.24, arch=0.0, flip=True), -0.24, teeth_top=4, tongue=True)
    for k, (x, z) in enumerate(((-0.2, -0.02), (0.2, -0.02), (-0.24, -0.1), (0.24, -0.1))):
        tear(c, k + 1, (x, FACE_Y - 0.035, z), 1.25)
    return c


def build_zany():
    """totally zany: a wild wide eye, tongue flapping out of a goofy grin, a propeller beanie spinning on top."""
    Y = "FFB627"
    c = EChar("Zany", iris=("7A2E00", "FF8A1F")); body(c, Y)
    eye(c, Y, R=0.23, lid_open=(86, 74))
    brow(c, [(-0.2, FACE_Y - 0.03, 0.44), (0.02, FACE_Y - 0.035, 0.47), (0.22, FACE_Y - 0.03, 0.4)])
    mouth(c, d_outline(0.26, 0.15, -0.22, arch=0.03), -0.22, teeth_top=4, tongue=False)
    # the tongue hanging out (its own bone: it wags)
    c.face_bone("Tongue", (0.1, FACE_Y - 0.03, -0.3))
    pts = polyline((0.1, FACE_Y - 0.01, -0.28), (0.12, FACE_Y - 0.08, -0.36), (0.14, FACE_Y - 0.1, -0.46), n=8)
    bm, _ = tube(pts, [0.075, 0.08, 0.08, 0.078, 0.074, 0.068, 0.06, 0.04], 10, flat=0.5)
    c.add(bm, TONGUE, bone="Tongue", name="Tongue", smooth=0.7)
    # propeller beanie
    hat_bone(c, (0, 0, 0.5))
    bm = sphere(0.3, 20, 12, (1.0, 1.0, 0.55))
    for f in [f for f in bm.faces if f.calc_center_median().z < -0.01]: bm.faces.remove(f)
    for v in [v for v in bm.verts if not v.link_faces]: bm.verts.remove(v)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.02); bm_xform(bm, Matrix.Translation((0, 0, 0.47)))
    c.add(bm, "E63946", bone="Hat", name="Beanie", smooth=0.55)
    bm = torus(0.3, 0.035, 24, 6); bm_xform(bm, Matrix.Translation((0, 0, 0.48))); c.add(bm, "3A86FF", bone="Hat", name="Band")
    bm, _ = tube([(0, 0, 0.62), (0, 0, 0.72)], [0.02, 0.02], 6, tip=False); c.add(bm, "FFE14D", bone="Hat", name="Stem")
    c.bone("Prop", (0, 0, 0.72), (0, 0, 0.8), "Hat")
    for s in (-1, 1):
        bm = rounded_box((0.3, 0.07, 0.015), 0.03, 2); bm_xform(bm, Matrix.Translation((0.17 * s, 0, 0.73)) @ Matrix.Rotation(0.25 * s, 4, 'X'))
        c.add(bm, "3A86FF" if s < 0 else "2EC4B6", bone="Prop", name="Blade", smooth=0.6)
    return c


def build_partyo():
    """party animal: a striped party hat, a horn that unrolls with every toot, confetti hands up."""
    Y = "FFCF40"
    c = EChar("Partyo", iris=("4A1D6B", "B57BFF")); body(c, Y)
    eye(c, Y, lid_open=(80, 40))
    brow(c, [(-0.2, FACE_Y - 0.03, 0.38), (0.0, FACE_Y - 0.035, 0.44), (0.2, FACE_Y - 0.03, 0.38)])
    mouth(c, round_outline(0.11, 0.09, -0.22, 16), -0.22, teeth_top=0, tongue=True)
    # the horn from the mouth (Blower bone: it unrolls)
    c.bone("Blower", (0.02, FACE_Y - 0.04, -0.22), (0.02, FACE_Y - 0.2, -0.28), "Mouth")
    pts = polyline((0.02, FACE_Y - 0.02, -0.22), (0.1, FACE_Y - 0.14, -0.26), (0.24, FACE_Y - 0.24, -0.32), (0.36, FACE_Y - 0.3, -0.36), n=10)
    bm, _ = tube(pts, [0.03, 0.03, 0.032, 0.035, 0.04, 0.045, 0.05, 0.06, 0.075, 0.09], 10, tip=False)
    c.add(bm, "FF4FA3", bone="Blower", name="Horn", smooth=0.6)
    for k in (3, 6):
        bm = torus(0.042 + k * 0.005, 0.012, 14, 5)
        d = (pts[k + 1] - pts[k]).normalized()
        bm_xform(bm, Matrix.Translation(pts[k]) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4())
        c.add(bm, "FFE14D", bone="Blower", name="HornBand")
    # the hat
    hat_bone(c, (0.08, 0, 0.5))
    H = Matrix.Translation((0.08, 0.02, 0.7)) @ Matrix.Rotation(math.radians(-14), 4, 'Y')
    bm = cone(0.21, 0.01, 0.46, 18); bm_xform(bm, H); c.add(bm, "7C4DFF", bone="Hat", name="Cone", smooth=0.5)
    for k, (zz, rr) in enumerate(((-0.14, 0.17), (0.0, 0.11), (0.13, 0.055))):
        bm = torus(rr, 0.018, 18, 5); bm_xform(bm, H @ Matrix.Translation((0, 0, zz)))
        c.add(bm, ("FFE14D", "33E1FF", "FF4FA3")[k], bone="Hat", name="Stripe")
    bm = sphere(0.07, 12, 8); bm_xform(bm, H @ Matrix.Translation((0, 0, 0.25))); c.add(bm, "FFE14D", bone="Hat", name="Pom", smooth=0.3)
    glove(c, -1, (-0.6, -0.1, 0.2)); glove(c, 1, (0.6, -0.1, 0.2))
    return c


def build_howdy():
    """howdy partner: a big cowboy hat with a curled brim, a sunny grin and leather gloves."""
    Y = "FFC53D"
    c = EChar("Howdy", iris=("3B2314", "8A5A2B")); body(c, Y)
    eye(c, Y, lid_open=(66, 50))
    brow(c, [(-0.2, FACE_Y - 0.03, 0.34), (0.0, FACE_Y - 0.035, 0.38), (0.2, FACE_Y - 0.03, 0.34)])
    mouth(c, d_outline(0.27, 0.16, -0.21, arch=0.03), -0.21, teeth_top=6, tongue=True)
    hat_bone(c, (0, 0, 0.5))
    T = "B5651D"
    bm = cone(0.47, 0.47, 0.03, 32)
    for v in bm.verts:
        v.co.z += 0.32 * (abs(v.co.x) / 0.47) ** 3 * 0.47
        v.co.y *= 0.92
    bm_xform(bm, Matrix.Translation((0, 0, 0.52))); c.add(bm, T, bone="Hat", name="Brim", smooth=0.5)
    bm = rounded_box((0.46, 0.4, 0.28), 0.12, 4)
    for v in bm.verts:
        if v.co.z > 0.1: v.co.z -= 0.05 * (1 - (v.co.x / 0.23) ** 2)     # the dent
    bm_xform(bm, Matrix.Translation((0, 0, 0.67))); c.add(bm, T, bone="Hat", name="Crown", smooth=0.5)
    bm = torus(0.235, 0.03, 24, 6, ); bm_xform(bm, Matrix.Translation((0, 0, 0.58)) @ Matrix.Diagonal((1, 0.87, 1, 1)))
    c.add(bm, "5A2D0C", bone="Hat", name="Band")
    glove(c, -1, (-0.6, -0.1, -0.2), col="9A5B2A"); glove(c, 1, (0.6, -0.1, -0.2), col="9A5B2A")
    return c


def build_imp():
    """a little devil: red, horned, a sly smirk with one fang and a scheming brow."""
    R = "E5334B"
    c = EChar("Imp", iris=("3D0A4A", "C026D3"), pupil="slit"); body(c, R)
    eye(c, R, lid_open=(52, 48))
    brow(c, [(-0.24, FACE_Y - 0.04, 0.45), (0.0, FACE_Y - 0.05, 0.35), (0.24, FACE_Y - 0.04, 0.42)], col="4A0716", r=0.04,
         at=(0, FACE_Y - 0.04, 0.39))
    out = d_outline(0.2, 0.07, -0.22, arch=0.05)
    out = [(x, z + 0.045 * (x / 0.2)) for x, z in out]            # a crooked smirk
    mouth(c, out, -0.22, teeth_top=0, tongue=False, lip="6B0A1E")
    bm = cone(0.03, 0.0, 0.07, 8); bm_xform(bm, Matrix.Translation((0.1, FACE_Y - 0.03, -0.15)) @ Matrix.Rotation(math.pi, 4, 'X'))
    c.add(bm, TOOTH, bone="Mouth", name="Fang", smooth=0.8)
    hat_bone(c, (0, 0, 0.48))
    for s in (-1, 1):
        pts = polyline((0.27 * s, -0.04, 0.42), (0.36 * s, -0.06, 0.58), (0.33 * s, -0.08, 0.74), (0.24 * s, -0.1, 0.82), n=10)
        bm, _ = tube(pts, [0.085 * (1 - i / 9) + 0.004 for i in range(10)], 10)
        c.add(bm, "7A0A25", bone="Hat", name="Horn", smooth=0.7)
    return c


def build_starry():
    """star-struck: star pupil, a huge open smile, hands on its cheeks and sparkles all round."""
    Y = "FFD43B"
    c = EChar("Starry", iris=("B45309", "FFD84D"), pupil="star"); body(c, Y)
    eye(c, Y, R=0.23, lid_open=(86, 66))
    brow(c, [(-0.2, FACE_Y - 0.03, 0.42), (0.0, FACE_Y - 0.035, 0.47), (0.2, FACE_Y - 0.03, 0.42)])
    mouth(c, d_outline(0.25, 0.19, -0.22, arch=0.02), -0.22, teeth_top=6, tongue=True)
    glove(c, -1, (-0.47, -0.38, -0.18), col="FFC21A"); glove(c, 1, (0.47, -0.38, -0.18), col="FFC21A")
    for k, p in enumerate(((-0.5, -0.3, 0.5), (0.55, -0.25, 0.42), (0.38, -0.3, 0.66))):
        spark(c, k + 1, p, col="FFF06A", s=1.0 - 0.15 * k)
    return c


def build_bling():
    """money talks: a gold-banded top hat, a monocle, a gold tooth in a rich grin, white gloves."""
    Y = "FFC83A"
    c = EChar("Bling", iris=("0F5132", "34D17A")); body(c, Y)
    eye(c, Y, lid_open=(68, 56))
    brow(c, [(-0.2, FACE_Y - 0.03, 0.4), (0.0, FACE_Y - 0.035, 0.44), (0.2, FACE_Y - 0.03, 0.38)])
    mouth(c, d_outline(0.25, 0.14, -0.22, arch=0.03), -0.22, teeth_top=6, tongue=False, gold_tooth=4)
    bm = torus(0.245, 0.022, 32, 6)
    bm_xform(bm, Matrix.Translation((0, FACE_Y - 0.11, 0.11)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    c.add(bm, "FFC94A", bone="EyeSwivel", name="Monocle", smooth=0.9, metal=0.75)
    pts = polyline((0.24, FACE_Y - 0.1, 0.06), (0.3, FACE_Y - 0.08, -0.12), (0.4, FACE_Y + 0.02, -0.3), n=8)
    bm, _ = tube(pts, [0.008] * 8, 4, tip=False); c.add(bm, "FFC94A", bone="EyeSwivel", name="Chain", metal=0.75)
    hat_bone(c, (0, 0, 0.5))
    bm = cone(0.36, 0.36, 0.03, 30); bm_xform(bm, Matrix.Translation((0, 0, 0.5))); c.add(bm, "1E1B2E", bone="Hat", name="Brim")
    bm = cone(0.22, 0.24, 0.44, 24); bm_xform(bm, Matrix.Translation((0, 0, 0.73))); c.add(bm, "1E1B2E", bone="Hat", name="Topper", smooth=0.7)
    bm = torus(0.235, 0.035, 24, 6); bm_xform(bm, Matrix.Translation((0, 0, 0.57))); c.add(bm, "FFC94A", bone="Hat", name="Band", metal=0.7)
    glove(c, -1, (-0.6, -0.12, -0.2)); glove(c, 1, (0.6, -0.12, -0.2))
    return c


def build_volt():
    """SUPER RARE. A gold storm-cube: a crown of lightning bolts, an electric slit-eye, black gloves and crackling sparks."""
    G = "FFCF2E"
    c = EChar("Volt", iris=("0369A1", "7DF9FF"), pupil="slit")
    body(c, G, metal=0.45, smooth=0.75)
    eye(c, G, R=0.22, lid_open=(62, 54))
    # a zig-zag bolt brow
    brow(c, [(-0.24, FACE_Y - 0.04, 0.38), (-0.08, FACE_Y - 0.045, 0.44), (0.02, FACE_Y - 0.045, 0.37), (0.24, FACE_Y - 0.04, 0.43)],
         col="1B1F3B", r=0.032)
    mouth(c, d_outline(0.26, 0.16, -0.22, arch=0.03), -0.22, teeth_top=6, tongue=True, lip="5A3A00")
    hat_bone(c, (0, 0, 0.5))
    bm = torus(0.34, 0.04, 28, 6); bm_xform(bm, Matrix.Translation((0, 0, 0.5)) @ Matrix.Diagonal((1, 0.95, 1, 1)))
    c.add(bm, "1B1F3B", bone="Hat", name="CrownRing", smooth=0.7)
    for k in range(5):
        a = TAU * k / 5 + math.pi / 2
        base = Vector((0.33 * math.cos(a), 0.31 * math.sin(a), 0.52))
        out = Vector((math.cos(a), math.sin(a), 0)) * 0.03
        zig = [base, base + out + Vector((0.035, 0, 0.1)), base + out * 1.5 + Vector((-0.03, 0, 0.14)), base + out * 2 + Vector((0.02, 0, 0.27))]
        bm, _ = tube(zig, [0.05, 0.045, 0.04, 0.0], 6, flat=0.5)
        c.add(bm, "7DF9FF", bone="Hat", name="Bolt", smooth=0.8)
    glove(c, -1, (-0.6, -0.12, -0.12), col="1B1F3B", cuff="FFCF2E"); glove(c, 1, (0.6, -0.12, -0.12), col="1B1F3B", cuff="FFCF2E")
    for k, p in enumerate(((-0.55, -0.2, 0.5), (0.58, -0.2, 0.38), (-0.4, -0.3, -0.45))):
        spark(c, k + 1, p, col="9EFBFF", s=0.9)
    return c


CHARS = [("Grinny", build_grinny), ("Giggles", build_giggles), ("Fury", build_fury), ("Sobby", build_sobby),
         ("Zany", build_zany), ("Partyo", build_partyo), ("Howdy", build_howdy), ("Imp", build_imp),
         ("Starry", build_starry), ("Bling", build_bling), ("Volt", build_volt)]

MOODS = dict(Grinny="grin", Giggles="laugh", Fury="rage", Sobby="cry", Zany="zany", Partyo="party", Howdy="grin",
             Imp="smirk", Starry="star", Bling="grin", Volt="volt")


# ------------------------------------------------------------------------------------------------ Blender preview motion
def animate_face(name):
    """adds the face motion EmojiFace plays in Unity to the character's Idle action (Blender preview only)."""
    arm = bpy.data.objects[name]; act = arm.animation_data.action
    mood = MOODS.get(name, "grin")
    pbs = arm.pose.bones
    for f in range(LOOP + 1):
        t = f / LOOP
        def key(bn, loc=None, sc=None, rot=None):
            if bn not in pbs: return
            pb = pbs[bn]
            if loc is not None: pb.location = loc; pb.keyframe_insert("location", frame=f + 1, group=bn)
            if sc is not None: pb.scale = sc; pb.keyframe_insert("scale", frame=f + 1, group=bn)
            if rot is not None:
                pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = rot; pb.keyframe_insert("rotation_quaternion", frame=f + 1, group=bn)
        ph = TAU * t
        if mood == "laugh": m = 0.75 + 0.35 * abs(math.sin(ph * 8))
        elif mood == "rage": m = 1.0 + 0.06 * math.sin(ph * 22)
        elif mood == "cry": m = 0.9 + 0.2 * math.sin(ph * 6) + 0.05 * math.sin(ph * 17)
        elif mood == "party": m = 0.7 + 0.45 * max(0, math.sin(ph * 4))
        else: m = 0.92 + 0.12 * math.sin(ph * 2)
        key("Mouth", sc=(1 + (0.05 if mood == "rage" else 0) * math.sin(ph * 30), 1, m))
        bz = (0.025 * math.sin(ph * 2)) if mood not in ("rage", "smirk") else 0.012 * math.sin(ph * 16)
        key("Brow", loc=(0, 0, bz), rot=Quaternion((0, 1, 0), 0.08 * math.sin(ph * 2)))
        key("Tongue", rot=Quaternion((0, 1, 0), 0.35 * math.sin(ph * 6)))
        key("Blower", sc=(1, 0.4 + 0.6 * max(0, math.sin(ph * 4)), 1))
        for k in range(1, 5):
            u = (t * 2 + k * 0.27) % 1.0
            if mood == "laugh":
                side = -1 if k % 2 else 1
                key("Tear_%d" % k, loc=(side * 0.25 * u, 0, 0.1 * math.sin(math.pi * u) - 0.1 * u), sc=[1 - u * 0.6] * 3)
            else:
                key("Tear_%d" % k, loc=(0, 0, -0.38 * u), sc=[min(1, u * 5) * (1 - 0.3 * u)] * 3)
        for k in (1, 2):
            u = (t * 2 + k * 0.5) % 1.0
            key("Steam_%d" % k, loc=(0, 0, 0.3 * u), sc=[0.4 + 0.9 * u if u < 0.85 else (1.0 - u) * 8] * 3)
        for k in (1, 2, 3):
            u = math.sin(ph * 3 + k * 2.1)
            key("Spark_%d" % k, sc=[0.4 + 0.6 * abs(u)] * 3, rot=Quaternion((0, 1, 0), ph * 2 * (1 if k % 2 else -1)))
        for s, bn in ((-1, "Hand_L"), (1, "Hand_R")):
            if mood == "rage":
                key(bn, loc=(0, 0.12 * max(0, math.sin(ph * 4 + (s > 0) * math.pi)), 0.02 * math.sin(ph * 8)))
            elif mood == "party":
                key(bn, loc=(0, 0, 0.06 * math.sin(ph * 4 + s)), rot=Quaternion((0, 1, 0), 0.4 * math.sin(ph * 4 + s)))
            else:
                key(bn, loc=(0, 0, 0.04 * math.sin(ph * 2 + s * 0.8)))
        key("Hat", loc=(0, 0, 0.02 * abs(math.sin(ph * 2))), rot=Quaternion((0, 1, 0), 0.06 * math.sin(ph * 2)))
        # the whole body rides EyeSwivel: a gentle sway here (in Unity LivelyEye turns it to the player)
        sv = arm.data.bones["EyeSwivel"].matrix_local.to_3x3().inverted()
        key("EyeSwivel", rot=Quaternion((sv @ Vector((0, 0, 1))).normalized(), math.radians(8) * math.sin(ph)))
    for pb in pbs:
        pb.location = (0, 0, 0); pb.scale = (1, 1, 1)


# ------------------------------------------------------------------------------------------------ build / preview
def build(names=None, export_too=True):
    global EXPORT_DIR
    os.makedirs(EXPORT_DIR, exist_ok=True)
    out = {}
    lst = [n for n, _ in CHARS] if names is None else names.split(",")
    for i, (n, fn) in enumerate(CHARS):
        if n not in lst: continue
        ch = fn()
        meta = ch.finish(display_x=1.9 * (i % 6))
        ch.arm.location = (1.9 * (i % 6), 2.4 * (i // 6), 0)
        clips = animate(n)
        animate_face(n)
        res = dict(tris=meta["tris"], clips=clips)
        if export_too:
            res["export"] = export(n, dict(idea=fn.__doc__ or ""))
        out[n] = res
    return out


def lineup(path, names=None, view="three", cell=300, cols=4, ortho=2.1):
    """one cell per character (rows of `cols`), from one view: front / three / game."""
    sc = bpy.context.scene
    sc.view_settings.view_transform = 'Standard'
    sc.render.engine = 'BLENDER_EEVEE'
    w = sc.world or bpy.data.worlds.new("World"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    if bg: bg.inputs[0].default_value = (0.2, 0.17, 0.34, 1); bg.inputs[1].default_value = 0.6
    cam = bpy.data.objects.get("_PalCam") or bpy.data.objects.new("_PalCam", bpy.data.cameras.new("_PalCam"))
    if cam.name not in coll("_Preview").objects: coll("_Preview").objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
    sun = bpy.data.objects.get("_PalSun") or bpy.data.objects.new("_PalSun", bpy.data.lights.new("_PalSun", 'SUN'))
    if sun.name not in coll("_Preview").objects: coll("_Preview").objects.link(sun)
    sun.data.energy = 5.0; sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    sc.camera = cam; sc.render.resolution_x = sc.render.resolution_y = cell; sc.render.film_transparent = False
    d = dict(front=Vector((0.15, -1, 0.2)), three=Vector((-0.65, -0.85, 0.45)), game=Vector((0.58, -0.58, 0.57)))[view].normalized()
    names = names or [n for n, _ in CHARS]
    shown = {o.name: o.hide_render for o in sc.objects}
    for o in sc.objects: o.hide_render = True
    sc.frame_set(1)
    acts = {}
    for n in names:
        a = bpy.data.objects[n]
        acts[n] = a.animation_data.action if a.animation_data else None
        if a.animation_data: a.animation_data.action = None
        for pb in a.pose.bones:
            pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
    tmp = os.path.join(os.path.dirname(path), "_tile.png"); tiles = []
    for n in names:
        arm = bpy.data.objects[n]; bodyo = bpy.data.objects[n + "_Body"]
        loc0 = arm.location.copy(); arm.location = (0, 0, 0); bodyo.hide_render = False
        cam.location = Vector((0, 0, 0.12)) + d * 10
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = tmp; bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(tmp, check_existing=False)
        tiles.append(np.array(img.pixels[:], np.float32).reshape(cell, cell, 4)); bpy.data.images.remove(img)
        bodyo.hide_render = True; arm.location = loc0
    while len(tiles) % cols: tiles.append(np.ones_like(tiles[0]) * np.array([0.2, 0.17, 0.34, 1.0], np.float32))
    rows = [np.concatenate(tiles[r * cols:(r + 1) * cols], 1) for r in range(len(tiles) // cols)]
    sheet = np.concatenate(list(reversed(rows)), 0)
    for o in sc.objects:
        if o.name in shown: o.hide_render = shown[o.name]
    for n, a in acts.items():
        if a is not None: bpy.data.objects[n].animation_data.action = a
    h, wd = sheet.shape[:2]
    img = bpy.data.images.new("_sheet", wd, h, alpha=True)
    img.pixels[:] = sheet.ravel(); img.filepath_raw = path; img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img)
    return path


# ------------------------------------------------------------------------------------------------ the Gadget Crew (originals)
def _sprouts(c, roots, col, leaf_col=None, curl=0.0):
    """wobbly hair sprouts (Hair chains: wind + gravity in Unity)."""
    for k, (x, y) in enumerate(roots):
        s = 1 if x >= 0 else -1
        pts = polyline((x, y, 0.46), (x + 0.04 * s, y, 0.6), (x + (0.1 + curl) * s, y - 0.02, 0.72), (x + (0.16 + curl * 1.6) * s, y - 0.03, 0.74), n=9)
        names = c.chain(pts, parent="EyeSwivel")
        bm, ts = tube(pts, [0.03 * (1 - 0.5 * i / 8) for i in range(9)], 6, tip=False)
        c.add(bm, col, chain=names, ts=ts, name="Sprout", smooth=0.5)
        if leaf_col:
            bm = sphere(0.055, 10, 7, (1.3, 0.6, 0.8)); bm_xform(bm, Matrix.Translation(pts[-1]))
            c.add(bm, leaf_col, chain=names, ts=1.0, name="SproutTip", smooth=0.6)


def blush(c, z=-0.12, x=0.3, col="FF8FB1"):
    """rosy cheeks: soft flattened discs on the face either side of the smile."""
    for s in (-1, 1):
        bm = sphere(0.075, 14, 8, (1.25, 0.18, 0.75)); bm_xform(bm, Matrix.Translation((x * s, FACE_Y - 0.004, z)))
        c.add(bm, col, bone="EyeSwivel", name="Blush", smooth=0.2, grad=False)


def cute_body(c, col):
    """chubby and soft: a little wider than tall, very round edges."""
    c.add(rounded_box((1.04, 0.96, 0.9), 0.3, 7), col, bone="EyeSwivel", name="Body", smooth=0.35)


def build_pip():
    """crew: a mint cube with a HUGE eye behind round tortoiseshell specs, two leafy sprouts and a red bow tie."""
    M = "6EE7B7"
    c = EChar("Pip", iris=("5B3A1A", "C08A4A")); cute_body(c, M)
    eye(c, M, R=0.29, z=0.09, lid_open=(86, 72), pop=0.8)
    bm = torus(0.33, 0.035, 32, 8); bm_xform(bm, Matrix.Translation((0, FACE_Y - 0.1, 0.09)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    c.add(bm, "7A3E12", bone="EyeSwivel", name="Specs", smooth=0.85)
    for s in (-1, 1):
        bm, _ = tube([(0.33 * s, FACE_Y - 0.09, 0.11), (0.5 * s, FACE_Y + 0.05, 0.13), (0.52 * s, FACE_Y + 0.3, 0.13)], [0.02] * 3, 5, tip=False)
        c.add(bm, "7A3E12", bone="EyeSwivel", name="Arm")
    mouth(c, d_outline(0.12, 0.08, -0.31, arch=0.015), -0.31, teeth_top=0, tongue=True, lip="1F6B4F")
    blush(c, z=-0.24, x=0.3)
    _sprouts(c, [(-0.08, 0.0), (0.09, 0.02)], "2F9E6E", leaf_col="9BF06A")
    # bow tie at the bottom of the face
    c.face_bone("Hat", (0, FACE_Y - 0.03, -0.44))
    for s in (-1, 1):
        bm = cone(0.075, 0.02, 0.11, 4); bm_xform(bm, Matrix.Translation((0.06 * s, FACE_Y - 0.04, -0.44)) @ Matrix.Rotation(-s * math.pi / 2, 4, 'Y'))
        c.add(bm, "E5383B", bone="Hat", name="Bow", smooth=0.5)
    bm = sphere(0.035, 10, 7); bm_xform(bm, Matrix.Translation((0, FACE_Y - 0.05, -0.44))); c.add(bm, "B5172A", bone="Hat", name="Knot")
    glove(c, -1, (-0.6, -0.12, -0.2), col="FFFFFF"); glove(c, 1, (0.6, -0.12, -0.2), col="FFFFFF")
    return c


def build_nib():
    """crew: a lilac tinkerer - a big copper welding goggle, a striped knit hat with a pompom and a giggle."""
    L = "B9A5FF"
    c = EChar("Nib", iris=("3A2A7A", "8B7BFF")); cute_body(c, L)
    eye(c, L, R=0.28, z=0.06, lid_open=(84, 40), pop=0.8)
    bm = torus(0.32, 0.05, 32, 10); bm_xform(bm, Matrix.Translation((0, FACE_Y - 0.07, 0.06)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    c.add(bm, "C8742E", bone="EyeSwivel", name="Goggle", smooth=0.9, metal=0.65)
    for s in (-1, 1):
        bm = rounded_box((0.22, 0.06, 0.08), 0.03, 2); bm_xform(bm, Matrix.Translation((0.42 * s, -0.36, 0.06)))
        c.add(bm, "4A3B2A", bone="EyeSwivel", name="Strap")
    mouth(c, d_outline(0.13, 0.09, -0.31, arch=0.02), -0.31, teeth_top=0, tongue=True, lip="5B3FA8")
    blush(c, z=-0.24, x=0.31)
    hat_bone(c, (0, 0, 0.5))
    bm = sphere(0.44, 22, 12, (1.1, 1.06, 0.9))
    for f in [f for f in bm.faces if f.calc_center_median().z < 0.02]: bm.faces.remove(f)
    for v in [v for v in bm.verts if not v.link_faces]: bm.verts.remove(v)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.025); bm_xform(bm, Matrix.Translation((0, 0, 0.36)))
    c.add(bm, "FF8FAB", bone="Hat", name="Knit", smooth=0.3)
    for k, z in enumerate((0.42, 0.52)):
        bm = torus(0.47 - 0.07 * k, 0.03, 28, 6); bm_xform(bm, Matrix.Translation((0, 0, z)) @ Matrix.Diagonal((1.06, 1.02, 1, 1)))
        c.add(bm, ("FFFFFF", "5EEAD4")[k], bone="Hat", name="Stripe", smooth=0.3)
    c.bone("Pom", (0, 0, 0.62), (0, 0, 0.75), "Hat")
    names = c.chain([(0, 0, 0.62), (0, 0, 0.66), (0, 0, 0.7)], parent="Hat")
    bm = sphere(0.1, 12, 8); bm_xform(bm, Matrix.Translation((0, 0, 0.72))); c.add(bm, "FFFFFF", chain=names, ts=1.0, name="Pompom", smooth=0.2)
    glove(c, -1, (-0.6, -0.12, -0.22), col="FFD166"); glove(c, 1, (0.6, -0.12, -0.22), col="FFD166")
    return c


def build_tock():
    """crew: a coral cube with aviator goggles pushed up, a giant bare eye, two curly sprouts and a striped scarf."""
    C = "FF9F80"
    c = EChar("Tock", iris=("0E5A61", "3FD8C8")); cute_body(c, C)
    eye(c, C, R=0.29, z=0.03, lid_open=(86, 74), pop=0.8)
    # goggles up on the forehead (two lenses)
    for s in (-1, 1):
        bm = torus(0.11, 0.03, 22, 8); bm_xform(bm, Matrix.Translation((0.14 * s, FACE_Y - 0.03, 0.4)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
        c.add(bm, "6B4F3A", bone="EyeSwivel", name="Aviator", smooth=0.8)
        bm = sphere(0.1, 14, 8, (1, 0.4, 1)); bm_xform(bm, Matrix.Translation((0.14 * s, FACE_Y - 0.03, 0.4)))
        c.add(bm, "7DD3FC", bone="EyeSwivel", name="Lens", smooth=0.95, grad=False)
    bm = rounded_box((1.04, 1.0, 0.07), 0.03, 3); bm_xform(bm, Matrix.Translation((0, 0, 0.4))); c.add(bm, "6B4F3A", bone="EyeSwivel", name="Band")
    mouth(c, d_outline(0.12, 0.08, -0.32, arch=0.015), -0.32, teeth_top=0, tongue=True, lip="A8452A")
    blush(c, z=-0.25, x=0.31, col="FF6F91")
    _sprouts(c, [(-0.1, 0.06), (0.1, 0.06)], "3B2A20", curl=0.06)
    # scarf round the bottom, one tail flapping (a hair chain)
    bm = rounded_box((1.06, 1.02, 0.12), 0.05, 3); bm_xform(bm, Matrix.Translation((0, 0, -0.42))); c.add(bm, "2EC4B6", bone="EyeSwivel", name="Scarf")
    pts = polyline((0.3, -0.5, -0.42), (0.42, -0.56, -0.5), (0.5, -0.56, -0.62), n=7)
    names = c.chain(pts, parent="EyeSwivel")
    bm = rounded_box((0.14, 0.03, 0.26), 0.02, 3); bm_xform(bm, Matrix.Translation((0.44, -0.55, -0.55)) @ Matrix.Rotation(0.4, 4, 'Y'))
    c.add(bm, "FFD166", chain=names, ts=0.7, name="ScarfTail")
    glove(c, -1, (-0.6, -0.12, -0.15), col="FFFFFF"); glove(c, 1, (0.6, -0.12, -0.15), col="FFFFFF")
    return c


CHARS += [("Pip", build_pip), ("Nib", build_nib), ("Tock", build_tock)]
MOODS.update(Pip="grin", Nib="laugh", Tock="star")
