"""
Pals kit (2026-12-07) - Paper.io-style boxy buddies for Bloop, built in BlenderFileCharacterTuner.blend.
Exec lively_kit.py FIRST (this reuses its primitives, Char, save_png), then this file, then pals_chars.py.

Look: a soft toy cube (rounded vinyl body, saturated two-tone gradient), BIG cartoon eyes on the front face (white dome +
thick outline ring + glossy pupil with highlights), stickers for cheeks / mouths / spots, boxy parts for ears, beaks, gloves.

Bones (all read by Unity's PalJuice by NAME - no other wiring):
  Root > Head (body)
  Blink_L/R/C   at each eye's face point: scaled flat along the character's up = blink / squint / wink / wide eyes
    Pupil_L/R/C child of Blink_*, head at the eye-dome's sphere centre: rotating it slides pupil + highlights over the white
  Brow_L/R      raised on surprise, dipped on a blink          Mouth   scaled open (rest = fully open shape)
  Jaw           opens by rotating about the character's right   Tongue  scaled out along its own direction
  Hair_NN_1..3  wind + gravity chains (CubeHero)                Jiggle_N   spring-lag parts (ears, antennae, cherry, bell)
  Flap_L/R_N    flap about the forward axis (flippers, wings)   Wag_N   wag about up (tails)    Swing_N  pendulum + twirl
  Spin_N        spin about its own axis (propellers)            Punch_L/R  jab forward (gloves)
  Bob_N         float up / down                                 Pulse_N  scale pulse (speaker, heart)

Atlas (512): 8 x 8 swatches of 64 px over the whole texture. Colour spec strings for parts:
  "RRGGBB"          the kit's lit-from-the-top ramp (darker foot, brighter crown)
  "RRGGBB>RRGGBB"   bottom -> top gradient       "RRGGBB="   flat
  suffix "!0.8"     emission (mask G) - glows in the PalToy shader (pumpkin face, runes, flames)
Mask (128): R metal, G emission, A smoothness.
"""
import bpy, bmesh, math, os, json
import numpy as np
from mathutils import Vector, Matrix

PAL_DIR = os.path.join(ROOT, r"Assets\Characters\BoxyCharacters\Pals")
GRID = 8


# ============================================================================================ primitives
def coords(h, r, nr=4, nf=2):
    """grid positions along one axis of a soft box: dense on the rounded edges."""
    out = [-h + r * (1 - math.cos(math.pi / 2 * i / nr)) for i in range(nr + 1)]
    inner = h - r
    out += [-inner + 2 * inner * i / nf for i in range(1, nf)]
    out += [h - r * (1 - math.cos(math.pi / 2 * i / nr)) for i in range(nr, -1, -1)]
    res = []
    for v in out:
        if not res or abs(v - res[-1]) > 1e-6:
            res.append(v)
    return res


def soft_box(size, r, nr=4, nf=2, taper=1.0, taper_y=None, bulge=0.0):
    """rounded box, smooth corners with few polygons. taper: top (z) footprint scale. bulge: belly the faces outward."""
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    r = min(r, hx, hy, hz) * 0.999
    C = [coords(hx, r, nr, nf), coords(hy, r, nr, nf), coords(hz, r, nr, nf)]
    H = (hx, hy, hz)
    bm = bmesh.new(); cache = {}

    def vert(p):
        key = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        v = cache.get(key)
        if v is None:
            P = Vector(p)
            inner = Vector((max(-hx + r, min(hx - r, P.x)), max(-hy + r, min(hy - r, P.y)), max(-hz + r, min(hz - r, P.z))))
            d = P - inner
            q = inner + d.normalized() * r if d.length > 1e-7 else P
            if bulge:
                for a in range(3):
                    others = [b for b in range(3) if b != a]
                    k = 1.0
                    for b in others:
                        k *= max(0.0, 1 - (q[b] / H[b]) ** 2)
                    q[a] += math.copysign(bulge * k, q[a]) if abs(q[a]) > H[a] - r * 0.5 else 0.0
            t = (q.z + hz) / (2 * hz)
            s = 1 + (taper - 1) * t
            q.x *= s; q.y *= s if taper_y is None else 1 + (taper_y - 1) * t
            v = bm.verts.new(q); cache[key] = v
        return v

    for a in range(3):
        u_ax, v_ax = [(1, 2), (2, 0), (0, 1)][a]
        for s in (-1, 1):
            U, Vv = C[u_ax], C[v_ax]
            for i in range(len(U) - 1):
                for j in range(len(Vv) - 1):
                    quad = []
                    for (ii, jj) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                        p = [0.0, 0.0, 0.0]; p[a] = s * H[a]; p[u_ax] = U[ii]; p[v_ax] = Vv[jj]
                        quad.append(vert(p))
                    if s < 0:
                        quad.reverse()
                    try:
                        bm.faces.new(quad)
                    except ValueError:
                        pass
    return bm


def at(bm, pos=(0, 0, 0), rot=(0, 0, 0), scale=None):
    """move a bmesh: optional scale, then XYZ euler degrees, then translate."""
    M = Matrix.Translation(Vector(pos)) @ Matrix.Rotation(math.radians(rot[2]), 4, 'Z') @ \
        Matrix.Rotation(math.radians(rot[1]), 4, 'Y') @ Matrix.Rotation(math.radians(rot[0]), 4, 'X')
    if scale is not None:
        M = M @ Matrix.Diagonal(Vector(scale if not isinstance(scale, (int, float)) else (scale,) * 3)).to_4x4()
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
    return bm


def basis(fwd, right):
    f = Vector(fwd).normalized(); r = Vector(right).normalized()
    r = (r - f * r.dot(f)).normalized()
    return f, r, f.cross(r)


def sphere_patch(centre, R, aw, ah, yaw0=0.0, pitch0=0.0, fwd=(0, -1, 0), right=(1, 0, 0), rings=5, segs=26,
                 skirt_plane=None, inset=0.008, shape=None):
    """a cap of the sphere (centre, R) around the direction fwd (turned yaw0 / pitch0 rad), angular half sizes aw x ah.
    The rim is skirted back: into a plane (skirt_plane = (point, normal along fwd)) or radially inward by inset.
    shape(a) -> radial factor at polar angle a (None = ellipse) for non-oval patches."""
    f, r, u = basis(fwd, right)
    c = Vector(centre)

    def d(th, ph):
        return (f * (math.cos(th) * math.cos(ph)) + r * (math.sin(th) * math.cos(ph)) + u * math.sin(ph)).normalized()
    bm = bmesh.new()
    tip = bm.verts.new(c + d(yaw0, pitch0) * R)
    rings_v = []
    for k in range(1, rings + 1):
        ring = []
        for j in range(segs):
            a = 2 * math.pi * j / segs
            kk = k / rings * (shape(a) if shape else 1.0)
            ring.append(bm.verts.new(c + d(yaw0 + aw * kk * math.cos(a), pitch0 + ah * kk * math.sin(a)) * R))
        rings_v.append(ring)
    for j in range(segs):
        bm.faces.new((tip, rings_v[0][j], rings_v[0][(j + 1) % segs]))
    for k in range(rings - 1):
        A, B = rings_v[k], rings_v[k + 1]
        for j in range(segs):
            bm.faces.new((A[j], B[j], B[(j + 1) % segs], A[(j + 1) % segs]))
    rim = rings_v[-1]
    back = []
    for v in rim:
        p = v.co.copy()
        if skirt_plane is not None:
            q0, n = Vector(skirt_plane[0]), Vector(skirt_plane[1]).normalized()
            p = p - n * (p - q0).dot(n)
        else:
            p = c + (p - c).normalized() * (R - inset)
        back.append(bm.verts.new(p))
    for j in range(segs):
        bm.faces.new((rim[j], back[j], back[(j + 1) % segs], rim[(j + 1) % segs]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def cap_radius(m, depth, rim_frac):
    """sphere radius whose cap is `depth` proud at the centre and rim_frac * depth proud at lateral distance m."""
    s = (1 - rim_frac) * depth
    return (m * m + s * s) / (2 * s)


def sticker(pts, depth=0.02, fwd=(0, -1, 0), right=(1, 0, 0), at_=(0, -0.5, 0), rings=4, back=0.03, centre=None):
    """a flat 2D shape (pts = [(u, v)...] in the face's right / up axes, star-shaped round centre) on a face, domed
    by depth, its edge skirted back into the body. Mouths, cheeks, spots, belly panels, carved faces."""
    f, r, u = basis(fwd, right)
    o = Vector(at_)
    P = [Vector(p) for p in pts]
    cen = Vector(centre) if centre else sum(P, Vector((0, 0))) / len(P)
    bm = bmesh.new()
    def to3(p2, h):
        return o + r * p2.x + u * p2.y + f * h
    tip = bm.verts.new(to3(cen, depth))
    rings_v = []
    for k in range(1, rings + 1):
        t = k / rings
        h = depth * (1 - 0.7 * t * t)
        rings_v.append([bm.verts.new(to3(cen + (p - cen) * t, h)) for p in P])
    n = len(P)
    for j in range(n):
        bm.faces.new((tip, rings_v[0][j], rings_v[0][(j + 1) % n]))
    for k in range(rings - 1):
        A, B = rings_v[k], rings_v[k + 1]
        for j in range(n):
            bm.faces.new((A[j], B[j], B[(j + 1) % n], A[(j + 1) % n]))
    rim = rings_v[-1]
    bk = [bm.verts.new(to3(P[j], -back)) for j in range(n)]
    for j in range(n):
        bm.faces.new((rim[j], bk[j], bk[(j + 1) % n], rim[(j + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


# ---- 2D outlines for stickers
def oval(w, h, n=24, cx=0.0, cy=0.0, rot=0.0):
    c, s = math.cos(rot), math.sin(rot)
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n; x, y = w * math.cos(a), h * math.sin(a)
        out.append((cx + x * c - y * s, cy + x * s + y * c))
    return out


def heart(sz, n=32, cx=0.0, cy=0.0):
    out = []
    for i in range(n):
        t = 2 * math.pi * i / n
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        out.append((cx + x / 17 * sz, cy + (y + 2) / 17 * sz))
    return list(reversed(out))


def star(ro, ri, k=5, cx=0.0, cy=0.0, rot=90.0):
    out = []
    for i in range(2 * k):
        a = math.radians(rot) + math.pi * i / k
        rr = ro if i % 2 == 0 else ri
        out.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    return out


def dmouth(w, h, n=18, cx=0.0, cy=0.0, smile=0.25):
    """open smile: a flat-ish top lip curving up at the corners, a round bottom."""
    out = []
    for i in range(n + 1):
        a = math.pi + math.pi * i / n            # bottom half, left -> right
        out.append((cx + w * math.cos(a), cy + h * math.sin(a)))
    for i in range(1, n):
        x = w - 2 * w * i / n
        out.append((cx + x, cy + smile * h * (x / w) ** 2))
    return out


def blob(r, n=22, seed=1, rough=0.22, cx=0.0, cy=0.0, sx=1.0, sy=1.0):
    rnd = np.random.default_rng(seed)
    k = rnd.uniform(0, 2 * math.pi, 3)
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n
        rr = r * (1 + rough * (0.5 * math.sin(2 * a + k[0]) + 0.3 * math.sin(3 * a + k[1]) + 0.2 * math.sin(5 * a + k[2])))
        out.append((cx + rr * math.cos(a) * sx, cy + rr * math.sin(a) * sy))
    return out


def tri(w, h, cx=0.0, cy=0.0, down=False, n=6):
    """rounded-ish triangle outline (carved pumpkin eyes)."""
    pts = [(-w, -h), (w, -h), (0, h)] if not down else [(-w, h), (w, h), (0, -h)]
    out = []
    for i in range(3):
        a, b = Vector(pts[i]), Vector(pts[(i + 1) % 3])
        for k in range(n):
            p = a.lerp(b, k / n); out.append((cx + p.x, cy + p.y))
    return out


def ring(z=0.0, height=0.12, thick=0.035, body_r=0.24, half=0.5, half_z=0.5, sink=0.03, seg=7, prof=10, grow=0.0):
    """a band hugging a rounded body (scarves, collars, stripes, headbands, helmet rims): the body's rounded-rect outline
    at height z (corner radius shrinks in the top / bottom rounding), swept with a rounded profile height x thick."""
    dz = max(0.0, abs(z) - (half_z - body_r))
    Rz = math.sqrt(max(1e-6, body_r * body_r - dz * dz))
    h = (half - body_r) + Rz + grow
    R = Rz + grow
    path = []
    for (cx, cy, a0) in ((h - R, h - R, 0), (-h + R, h - R, 90), (-h + R, -h + R, 180), (h - R, -h + R, 270)):
        for k in range(seg + 1):
            a = math.radians(a0 + 90 * k / seg)
            n = Vector((math.cos(a), math.sin(a), 0))
            path.append((Vector((cx, cy, 0)) + n * R, n))
    bm = bmesh.new(); rows = []
    for (p, n) in path:
        row = []
        for j in range(prof):
            th = 2 * math.pi * j / prof
            out = (thick - sink) / 2 + (thick + sink) / 2 * math.cos(th)
            row.append(bm.verts.new(p + n * out + Vector((0, 0, z + height / 2 * math.sin(th)))))
        rows.append(row)
    N = len(rows)
    for i in range(N):
        A, B = rows[i], rows[(i + 1) % N]
        for j in range(prof):
            bm.faces.new((A[j], B[j], B[(j + 1) % prof], A[(j + 1) % prof]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def slab(pts, thick=0.025, fwd=(0, 0, 1), right=(1, 0, 0), at_=(0, 0, 0)):
    """a flat 2D outline (pts in the plane's right / up axes) given thickness along fwd: wings, fins, flukes, leaves."""
    f, r, u = basis(fwd, right)
    o = Vector(at_)
    bm = bmesh.new()
    A = [bm.verts.new(o + r * p[0] + u * p[1] + f * (thick / 2)) for p in pts]
    B = [bm.verts.new(o + r * p[0] + u * p[1] - f * (thick / 2)) for p in pts]
    bm.faces.new(A); bm.faces.new(list(reversed(B)))
    n = len(pts)
    for j in range(n):
        bm.faces.new((A[j], B[j], B[(j + 1) % n], A[(j + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def squircle(n=4.0):
    return lambda a: 1.0 / ((abs(math.cos(a)) ** n + abs(math.sin(a)) ** n) ** (1.0 / n))


def ts_along(bm, p0, p1):
    """per-vertex 0..1 along p0 -> p1 (for hair-chain weights)."""
    a, b = Vector(p0), Vector(p1); d = b - a; L2 = max(d.length_squared, 1e-9)
    return [min(1.0, max(0.0, (v.co - a).dot(d) / L2)) for v in bm.verts]


# ============================================================================================ the character
class Pal(Char):
    def __init__(self, name):
        self.name = name; self.iris = ("000000", "000000"); self.pupil = "round"; self.sclera = "FFFFFF"
        self.parts = []; self.bones = {}; self.order = []; self.swatches = []; self.nchain = 0; self.meta = {}
        self.coll = coll(name, coll("Pals"))
        for o in list(self.coll.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        self.bone("Root", (0, 0, -0.5), (0, 0, -0.35), None, deform=False)
        self.bone("Head", (0, 0, -0.5), (0, 0, 0.5), "Root")
        self.counts = {}
        self.meta["eyes"] = []
        self.fy = -0.5          # the front face plane (body() moves it out for a plump body)

    def nb(self, prefix):
        """next free bone name Prefix_N."""
        self.counts[prefix] = self.counts.get(prefix, 0) + 1
        return "%s_%d" % (prefix, self.counts[prefix])

    # ---- swatches: 8 x 8 over the whole atlas, spec strings (see the module doc)
    def sw(self, hexcol, smooth=0.45, metal=0.0):
        key = (hexcol, round(smooth, 2), round(metal, 2))
        if key not in self.swatches:
            self.swatches.append(key)
        i = self.swatches.index(key)
        assert i < GRID * GRID, "max 64 swatches"
        return i

    def cell_uv(self, i, t):
        cx, cy = i % GRID, i // GRID
        return (cx + 0.5) / GRID, (cy + 0.07 + t * 0.86) / GRID

    def paint(self):
        N = ATLAS; cs = N // GRID
        A = np.zeros((N, N, 3), np.float32)
        M = np.zeros((N // 4, N // 4, 4), np.float32); M[..., 3] = 0.4
        t = (np.arange(cs) + 0.5) / cs
        tt = np.clip((t - 0.07) / 0.86, 0, 1)
        for i, (spec, sm, mt) in enumerate(self.swatches):
            cx, cy = i % GRID, i // GRID
            col, emit = (spec.split("!") + ["0"])[:2]
            emit = float(emit)
            if ">" in col:
                a, b = col.split(">")
                block = np.array(hexc(a), np.float32)[None, :] * (1 - tt[:, None]) + np.array(hexc(b), np.float32)[None, :] * tt[:, None]
            elif col.endswith("="):
                block = np.repeat(np.array(hexc(col[:-1]), np.float32)[None, :], cs, 0)
            else:
                block = np.array(hexc(col), np.float32)[None, :] * (0.80 + 0.32 * tt)[:, None]
            A[cy * cs:(cy + 1) * cs, cx * cs:(cx + 1) * cs] = block[:, None, :]
            m = cs // 4
            M[cy * m:(cy + 1) * m, cx * m:(cx + 1) * m] = (mt, emit, 0, sm)
        os.makedirs(os.path.join(PAL_DIR, "Textures"), exist_ok=True)
        pb = os.path.join(PAL_DIR, "Textures", self.name + "_BaseColor.png")
        pm = os.path.join(PAL_DIR, "Textures", self.name + "_Mask.png")
        save_png(A, pb, True); save_png(M, pm, False)
        return pb

    # ---- body helpers
    def body(self, col, size=(1, 1, 1), r=0.22, pos=(0, 0, 0), smooth=0.55, **kw):
        self.fy = -(size[1] / 2 + 0.8 * kw.get("bulge", 0.0)) + pos[1]
        return self.add(at(soft_box(size, r, **kw), pos), col, smooth=smooth, name="Body")

    def box(self, size, r, col, pos=(0, 0, 0), rot=(0, 0, 0), bone="Head", smooth=0.5, metal=0.0, name="box", nr=2, nf=1, **kw):
        """a small soft box (few polygons: nr 2)."""
        return self.add(at(soft_box(size, r, nr=nr, nf=nf, **kw), pos, rot), col, bone=bone, smooth=smooth, metal=metal, name=name)

    def ball(self, rad, col, pos=(0, 0, 0), scale=(1, 1, 1), bone="Head", segs=14, rings=9, smooth=0.6, name="ball", rot=(0, 0, 0)):
        return self.add(at(sphere(rad, segs, rings, scale), pos, rot), col, bone=bone, smooth=smooth, name=name)

    def stick(self, pts, col, depth=0.015, at_=(0, None, 0), fwd=(0, -1, 0), right=(1, 0, 0), bone="Head", smooth=0.5,
              name="sticker", back=0.03, rings=3, centre=None):
        """at_ y None = on the front face."""
        a = Vector((at_[0], self.fy if at_[1] is None else at_[1], at_[2]))
        return self.add(sticker(pts, depth, fwd, right, a, rings, back, centre), col, bone=bone, smooth=smooth, name=name)

    def chain_part(self, bm, col, pts, parent="Head", smooth=0.5, name="hair"):
        """a part bent by a new Hair chain through pts (root -> tip)."""
        names = self.chain(pts, parent)
        ts = ts_along(bm, pts[0], pts[-1])
        return self.add(bm, col, chain=names, ts=ts, smooth=smooth, name=name), names

    # ---- the eyes
    def eyes(self, xs=(-0.2, 0.2), z=0.02, w=0.17, h=0.215, depth=0.055, outline="E0F0FF", ow=0.035,
             pupil="2F6BFF>0B1A52", pw=0.58, ph=0.62, gaze=(0.0, 0.22), white="FFFFFF=", face_d=None,
             fwd=(0, -1, 0), right=(1, 0, 0), lashes=None, brow=None, brow_tilt=0.0, brow_lift=0.0, hl=True,
             pupil_shape=None, tilt=0.0, look=(0.55, 0.45, 0.4), white_smooth=0.8, pupil_smooth=0.95, ring_smooth=0.6):
        """Paper.io eyes. xs: eye centres along the face's right axis (one value = a cyclops); z: height on the face.
        face_d: how far the face plane is out along fwd. gaze: rest pupil offset as a share of the white's half size
        (+x the viewer's right, +y up). look: how far (share of the white) PalJuice may slide the pupils side / up / down.
        tilt: deg, the eye ovals lean (outer ends up > 0). brow: colour -> Brow_* bars, brow_tilt deg (> 0 = angry)."""
        f, r, u = basis(fwd, right)
        if face_d is None:
            face_d = -self.fy if f.y < -0.99 else 0.5
        for x in xs:
            side = "C" if abs(x) < 1e-4 else ("L" if x > 0 else "R")   # +X = the character's left (it faces -Y)
            sgn = 1 if x >= 0 else -1
            c0 = r * x + u * z + f * face_d
            m = max(w, h)
            rc = cap_radius(m, depth, 0.45)
            S = c0 - f * (rc - depth)
            lean = math.radians(tilt) * sgn
            rr = (r * math.cos(lean) + u * math.sin(lean)).normalized()
            blink = "Blink_" + side; pupil_b = "Pupil_" + side
            self.bone(blink, c0, c0 + f * 0.12, "Head", roll=tuple(u))
            self.bone(pupil_b, S, S + f * (rc + 0.04), blink, roll=tuple(u))
            plane = (c0 - f * 0.025, f)
            # outline ring (a lower, flatter dome) under the white
            mo = m + ow; do = depth * 0.55; rco = cap_radius(mo, do, 0.3)
            So = c0 - f * (rco - do)
            self.add(sphere_patch(So, rco, math.asin(min(0.98, (w + ow) / rco)), math.asin(min(0.98, (h + ow) / rco)),
                                  fwd=f, right=rr, rings=3, segs=28, skirt_plane=plane), outline, bone=blink, smooth=ring_smooth, name="EyeRing")
            self.add(sphere_patch(S, rc, math.asin(min(0.98, w / rc)), math.asin(min(0.98, h / rc)), fwd=f, right=rr,
                                  rings=5, segs=28, skirt_plane=plane), white, bone=blink, smooth=white_smooth, name="EyeWhite")
            # pupil + highlights on the same sphere, a hair proud
            gx = gaze[0] * w / rc * 0.5; gy = gaze[1] * h / rc * 0.5
            aw, ah = math.asin(min(0.9, pw * w / rc)), math.asin(min(0.9, ph * h / rc))
            self.add(sphere_patch(S, rc + 0.003, aw, ah, gx, gy, fwd=f, right=rr, rings=4, segs=24, inset=0.012, shape=pupil_shape),
                     pupil, bone=pupil_b, smooth=pupil_smooth, name="Pupil")
            if hl:
                self.add(sphere_patch(S, rc + 0.0065, aw * 0.34, ah * 0.3, gx - aw * 0.3, gy + ah * 0.38, fwd=f, right=rr,
                                      rings=2, segs=14, inset=0.01), "FFFFFF=", bone=pupil_b, smooth=0.9, name="Glint")
                self.add(sphere_patch(S, rc + 0.0065, aw * 0.15, ah * 0.14, gx + aw * 0.36, gy - ah * 0.34, fwd=f, right=rr,
                                      rings=2, segs=10, inset=0.01), "FFFFFF=", bone=pupil_b, smooth=0.9, name="Glint2")
            if lashes:
                for k, (ang, ln) in enumerate(((30, 0.07), (55, 0.085), (80, 0.07))):
                    a = math.radians(ang)
                    base = c0 + rr * (sgn * (w + ow * 0.5) * math.cos(a)) + u * ((h + ow * 0.5) * math.sin(a)) + f * (depth * 0.3)
                    out = (rr * (sgn * math.cos(a)) + u * math.sin(a)).normalized()
                    tip = base + out * ln + u * 0.02 + f * 0.015
                    bm, ts = tube([base, base.lerp(tip, 0.6) + u * 0.012, tip], [0.017, 0.011, 0.004], sides=5)
                    self.add(bm, lashes, bone=blink, smooth=0.5, name="Lash")
            if brow:
                bc = c0 + u * (h + ow + 0.055 + brow_lift) + f * 0.025 - rr * (sgn * 0.01)
                bn = "Brow_" + side
                self.bone(bn, bc, bc + f * 0.1, "Head", roll=tuple(u))
                bm = soft_box((w * 1.3, 0.05, 0.052), 0.024)
                # soft_box is built along world X / Y / Z: map to (right, fwd, up) of this face, tilt round fwd
                Mb = Matrix(((rr.x, f.x, u.x, 0), (rr.y, f.y, u.y, 0), (rr.z, f.z, u.z, 0), (0, 0, 0, 1)))
                Mt = Matrix.Rotation(math.radians(brow_tilt) * sgn, 4, f)
                bmesh.ops.transform(bm, matrix=Matrix.Translation(bc) @ Mt @ Mb, verts=bm.verts[:])
                self.add(bm, brow, bone=bn, smooth=0.5, name="Brow")
            self.meta["eyes"].append(dict(side=side, centre=list(c0), sphere=list(S), rc=rc, w=w, h=h))
        self.meta["look"] = dict(side=look[0], up=look[1], down=look[2])
        self.meta["eye_w"] = w; self.meta["eye_h"] = h

    def mouth(self, pts, col="5A1030", tongue="FF6F91", pos=(0, None, -0.2), depth=0.02, closed=0.28, fwd=(0, -1, 0),
              right=(1, 0, 0), tongue_pts=None):
        """open-mouth sticker on the Mouth bone (Unity squeezes it to `closed` along up and opens it on a coin / a wow)."""
        f, r, u = basis(fwd, right)
        c = Vector((pos[0], self.fy if pos[1] is None else pos[1], pos[2]))
        self.bone("Mouth", c, c + f * 0.1, "Head", roll=tuple(u))
        self.add(sticker(pts, depth, fwd, right, c, 3, 0.03), col, bone="Mouth", smooth=0.4, name="Mouth")
        if tongue:
            tp = tongue_pts or oval(0.5 * max(p[0] for p in pts), 0.42 * max(abs(p[1]) for p in pts), 16, 0, -0.45 * max(abs(p[1]) for p in pts))
            self.add(sticker(tp, depth + 0.006, fwd, right, c, 2, 0.01), tongue, bone="Mouth", smooth=0.6, name="Tongue")
        self.meta["mouth_closed"] = closed

    def cheeks(self, col="FF7FA8", xs=(-0.33, 0.33), z=-0.17, w=0.075, h=0.045, face_y=None, shape="oval"):
        face_y = self.fy if face_y is None else face_y
        for x in xs:
            pts = oval(w, h, 18, 0, 0) if shape == "oval" else heart(w, 24)
            self.add(sticker(pts, 0.008, (0, -1, 0), (1, 0, 0), (x, face_y, z), 2, 0.02), col, smooth=0.3, name="Cheek")

    def finish(self, display_x=0.0):
        """join the parts, rig, preview material (the kit's finish without the eyelid markers)."""
        for o in self.parts:
            o.hide_set(False)
        activate(self.parts[0])
        for o in self.parts[1:]:
            o.select_set(True)
        bpy.ops.object.join()
        body = bpy.context.view_layer.objects.active
        body.name = self.name + "_Body"; body.data.name = self.name + "_Body"
        arm = bpy.data.objects.get(self.name)
        if arm is None or arm.type != "ARMATURE":
            arm = bpy.data.objects.new(self.name, bpy.data.armatures.new(self.name + "_Rig")); self.coll.objects.link(arm)
        elif arm.name not in self.coll.objects:
            self.coll.objects.link(arm)
        arm.location = (0, 0, 0)
        activate(arm); bpy.ops.object.mode_set(mode="EDIT"); ad = arm.data
        for eb in list(ad.edit_bones):
            ad.edit_bones.remove(eb)
        for n in self.order:
            b = self.bones[n]; eb = ad.edit_bones.new(n); eb.head = b["head"]; eb.tail = b["tail"]; eb.use_deform = b["deform"]
        for n in self.order:
            b = self.bones[n]; eb = ad.edit_bones[n]
            if b["parent"]:
                eb.parent = ad.edit_bones[b["parent"]]
            eb.align_roll(b["roll"])
        bpy.ops.object.mode_set(mode="OBJECT")
        ad.display_type = "STICK"; arm.show_in_front = True
        body.parent = arm; body.matrix_parent_inverse.identity()
        md = body.modifiers.get("Armature") or body.modifiers.new("Armature", "ARMATURE"); md.object = arm
        pb = self.paint()
        mat = bpy.data.materials.get("M_" + self.name) or bpy.data.materials.new("M_" + self.name)
        mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial"); bs = nt.nodes.new("ShaderNodeBsdfPrincipled"); tx = nt.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(pb, check_existing=True); img.reload(); tx.image = img; tx.interpolation = "Closest"
        nt.links.new(tx.outputs[0], bs.inputs["Base Color"]); nt.links.new(tx.outputs[0], bs.inputs["Emission Color"])
        bs.inputs["Emission Strength"].default_value = 0.3; bs.inputs["Roughness"].default_value = 0.35
        nt.links.new(bs.outputs[0], out.inputs[0])
        body.data.materials.clear(); body.data.materials.append(mat)
        arm.location = (display_x, 0, 0)
        self.arm, self.body = arm, body
        tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
        self.meta.update(tris=tris, verts=len(body.data.vertices), bones=len(self.order), chains=self.nchain, swatches=len(self.swatches))
        arm["meta"] = json.dumps(self.meta)
        return self.meta

    def finish_pal(self, idea="", juice=None):
        meta = self.finish()
        meta["idea"] = idea
        if juice: meta["juice"] = juice
        self.arm["meta"] = json.dumps(meta)
        return meta


# ============================================================================================ export
def export_pal(name):
    arm = bpy.data.objects[name]; body = bpy.data.objects[name + "_Body"]
    loc0 = arm.location.copy(); arm.location = (0, 0, 0)
    if arm.animation_data: arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
    activate(arm); body.select_set(True)
    os.makedirs(PAL_DIR, exist_ok=True)
    fbx = os.path.join(PAL_DIR, name.lower() + ".fbx")
    try:
        bpy.ops.export_scene.fbx(
            filepath=fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
            apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', use_space_transform=True,
            use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=False, use_triangles=True,
            add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
            use_armature_deform_only=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    finally:
        arm.location = loc0
    meta = json.loads(arm["meta"])
    info = dict(name=name, fbx=name.lower() + ".fbx", tris=meta["tris"], verts=meta["verts"], bones=meta["bones"],
                hair_chains=meta["chains"], eyes=meta.get("eyes", []), look=meta.get("look"), mouth_closed=meta.get("mouth_closed"),
                textures=dict(albedo="Textures/%s_BaseColor.png" % name, mask="Textures/%s_Mask.png" % name,
                              trail="Trails/Trail_%s.png" % name),
                design=meta.get("idea", ""), juice=meta.get("juice", {}),
                notes="Pals kit: body round the 1x1x1 runner cube, faces Unity +Z. Bones by name drive PalJuice (Blink_/Pupil_/"
                      "Brow_/Mouth/Jaw/Tongue/Flap_/Wag_/Swing_/Spin_/Punch_/Bob_/Pulse_/Jiggle_), Hair_NN_k = wind + gravity "
                      "(CubeHero). Source: BlenderFileCharacterTuner.blend + .claude/skills/blender-character-tuner/scripts/pals_*.py")
    with open(os.path.join(PAL_DIR, name.lower() + "_info.json"), "w") as fh:
        json.dump(info, fh, indent=2)
    return dict(fbx=os.path.basename(fbx), kb=round(os.path.getsize(fbx) / 1024), tris=meta["tris"])


# ============================================================================================ preview renders
def preview(names, path, views=("front", "three", "top"), cell=360, spacing=2.4, ortho=2.25, aim_z=0.12):
    """renders each pal (rows) from a few views (columns) into one PNG. Standard view transform, flat world."""
    sc = bpy.context.scene
    sc.view_settings.view_transform = 'Standard'
    sc.render.engine = 'BLENDER_EEVEE'
    w = sc.world or bpy.data.worlds.new("World"); sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    if bg: bg.inputs[0].default_value = (0.32, 0.55, 0.95, 1); bg.inputs[1].default_value = 1.0
    cam = bpy.data.objects.get("_PalCam")
    if cam is None:
        cam = bpy.data.objects.new("_PalCam", bpy.data.cameras.new("_PalCam")); coll("_Preview").objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
    sun = bpy.data.objects.get("_PalSun")
    if sun is None:
        sun = bpy.data.objects.new("_PalSun", bpy.data.lights.new("_PalSun", 'SUN')); coll("_Preview").objects.link(sun)
    sun.data.energy = 3.2
    sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    sc.camera = cam
    sc.render.resolution_x = sc.render.resolution_y = cell
    dirs = dict(front=Vector((0.18, -1, 0.22)), three=Vector((-0.75, -0.8, 0.55)), top=Vector((0.5, -0.45, 0.95)),
                back=Vector((0.6, 1, 0.5)), game=Vector((0.58, 0.58, 0.57)))
    # hide every other collection's objects
    shown = {}
    pals = coll("Pals")
    for o in sc.objects:
        shown[o.name] = o.hide_render
        o.hide_render = True
    tiles = []
    tmp = os.path.join(os.path.dirname(path), "_tile.png")
    for n in names:
        arm = bpy.data.objects[n]; body = bpy.data.objects[n + "_Body"]
        loc0 = arm.location.copy(); arm.location = (0, 0, 0)
        body.hide_render = False
        row = []
        for v in views:
            d = dirs[v].normalized()
            cam.location = Vector((0, 0, aim_z)) + d * 10
            cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            sc.render.filepath = tmp
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(tmp, check_existing=False)
            px = np.array(img.pixels[:], np.float32).reshape(cell, cell, 4)
            bpy.data.images.remove(img)
            row.append(px)
        tiles.append(np.concatenate(row, 1))
        body.hide_render = True; arm.location = loc0
    sheet = np.concatenate(list(reversed(tiles)), 0)
    for o in sc.objects:
        if o.name in shown: o.hide_render = shown[o.name]
    h, wd = sheet.shape[:2]
    img = bpy.data.images.new("_sheet", wd, h, alpha=True)
    img.pixels[:] = sheet.ravel(); img.filepath_raw = path; img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img)
    return path
