"""
Lively character kit - procedural one-eyed characters for Bloop, built in BlenderFileCharacterTuner.blend.

Every character:
  - body around the runner's 1x1x1 cube (Blender: front -Y, Z up, cube -0.5..0.5), one mesh, one material, one 512 atlas
  - ONE eye: eyeball + upper / lower eyelid shells on an EyeSwivel bone. Unity's LivelyEye turns the swivel toward the
    player's camera (rolling round a round body, spinning a periscope, swinging in a socket) - the body never moves.
  - Hair_NN_1..3 bone chains for anything that should blow in the wind and hang with gravity (hair, tentacles, braids,
    lures, flags, tassels) - driven in Unity by CubeCharacterControl (wind) + CubeHero (gravity), no other code.
  - Bones: Root > Head > EyeSwivel > Eye, Lid_Upper(+_Closed), Lid_Lower(+_Closed); Hair_*; Prop (spinner) optional.

Atlas (512): u 0..0.5 v 0.5..1 = the eye (planar front projection), u 0.5..1 = 4 x 8 colour swatches (64 px, lit from the top:
a vertical gradient so every part shades like the totem's bevels), u 0..0.5 v 0..0.5 = spare.

Usage (blender-mcp):  g = {}; exec(open(KIT).read(), g); exec(open(CHARS).read(), g); g["build"]("Frizz")
"""
import bpy, bmesh, math, os, json, random
import numpy as np
from mathutils import Vector, Matrix, Quaternion

ROOT = r"C:\Users\Harshil\My project (1)"
EXPORT_DIR = os.path.join(ROOT, r"Assets\Characters\BoxyCharacters\Lively")
ATLAS = 512
TAU = 2 * math.pi


def hexc(h):
    return [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]


def sstep(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def V(*a):
    return Vector(a)


def coll(name, parent=None):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    par = parent or bpy.context.scene.collection
    if c.name not in [x.name for x in par.children]:
        par.children.link(c)
    return c


def activate(o):
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    for x in bpy.context.view_layer.objects:
        x.select_set(False)
    o.hide_set(False); o.select_set(True); bpy.context.view_layer.objects.active = o


# ============================================================================================ primitives (bmesh)
def bm_xform(bm, M):
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
    return bm


def rounded_box(size, radius, cuts=5):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
    h = Vector(size) * 0.5
    for v in bm.verts:
        p = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        r = min(radius, h.x, h.y, h.z)
        inner = Vector((max(-h.x + r, min(h.x - r, p.x)), max(-h.y + r, min(h.y - r, p.y)), max(-h.z + r, min(h.z - r, p.z))))
        d = p - inner
        v.co = inner + d.normalized() * r if d.length > 1e-6 else p
    return bm


def sphere(radius, segs=16, rings=10, scale=(1, 1, 1)):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius)
    if scale != (1, 1, 1):
        bm_xform(bm, Matrix.Diagonal(Vector(scale)).to_4x4())
    return bm


def ico(radius, subdiv=1):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    return bm


def cone(r1, r2, depth, segs=10, caps=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=caps, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=depth)
    return bm


def torus(R, r, segs=24, sides=8, arc=TAU):
    bm = bmesh.new(); rings = []
    closed = arc >= TAU - 1e-4
    n = segs if closed else segs + 1
    for i in range(n):
        a = arc * i / segs
        c = Vector((math.cos(a) * R, math.sin(a) * R, 0)); out = Vector((math.cos(a), math.sin(a), 0))
        rings.append([bm.verts.new(c + out * (r * math.cos(TAU * j / sides)) + Vector((0, 0, r * math.sin(TAU * j / sides))))
                      for j in range(sides)])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for j in range(sides):
            bm.faces.new((a[j], a[(j + 1) % sides], b[(j + 1) % sides], b[j]))
    return bm


def tube(pts, radii, sides=7, flat=1.0, tip=True, base_cap=True):
    """tube along a polyline; returns (bm, t per vertex 0 root .. 1 tip)."""
    pts = [Vector(p) for p in pts]; n = len(pts)
    T = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    up = Vector((0, 0, 1)) if abs(T[0].z) < 0.9 else Vector((1, 0, 0))
    Nn = T[0].cross(up).normalized()
    L = [0.0]
    for i in range(1, n):
        L.append(L[-1] + (pts[i] - pts[i - 1]).length)
    tot = max(L[-1], 1e-6)
    bm = bmesh.new(); rings = []; ts = []
    for i in range(n):
        if i > 0:
            b = T[i - 1].cross(T[i])
            if b.length > 1e-6:
                Nn = Matrix.Rotation(T[i - 1].angle(T[i]), 3, b.normalized()) @ Nn
        B = T[i].cross(Nn).normalized()
        last = tip and i == n - 1
        if last:
            rings.append([bm.verts.new(pts[i])]); ts.append(1.0); continue
        ring = []
        for j in range(sides):
            a = TAU * j / sides
            ring.append(bm.verts.new(pts[i] + (Nn * math.cos(a) + B * math.sin(a) * flat) * radii[i])); ts.append(L[i] / tot)
        rings.append(ring)
    for i in range(n - 1):
        a, b = rings[i], rings[i + 1]
        for j in range(sides):
            if len(b) == 1:
                bm.faces.new((a[j], a[(j + 1) % sides], b[0]))
            else:
                bm.faces.new((a[j], a[(j + 1) % sides], b[(j + 1) % sides], b[j]))
    if base_cap:
        bm.faces.new(list(reversed(rings[0])))
    if not tip:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm, ts


def leaf(length, width, segs=6, curl=0.0):
    """flat double-sided leaf / fin along +Y, base at origin."""
    bm = bmesh.new(); rows = []
    for i in range(segs + 1):
        t = i / segs; w = width * math.sin(math.pi * min(1.0, t * 1.1)) * (1 - 0.15 * t)
        y = length * t; z = curl * t * t
        rows.append([bm.verts.new((-w, y, z)), bm.verts.new((0, y, z + 0.01 * length)), bm.verts.new((w, y, z))])
    for i in range(segs):
        a, b = rows[i], rows[i + 1]
        bm.faces.new((a[0], a[1], b[1], b[0])); bm.faces.new((a[1], a[2], b[2], b[1]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.012)
    return bm


def merge(*bms):
    out = bmesh.new()
    for b in bms:
        me = bpy.data.meshes.new("_tmp"); b.to_mesh(me); out.from_mesh(me); bpy.data.meshes.remove(me); b.free()
    return out


def polyline(*ctrl, n=12):
    """Catmull-Rom through control points -> n points."""
    P = [Vector(c) for c in ctrl]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    segs = len(P) - 3
    for k in range(n):
        u = k / (n - 1) * segs; i = min(int(u), segs - 1); t = u - i
        p0, p1, p2, p3 = P[i], P[i + 1], P[i + 2], P[i + 3]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return out


def helix(pts, amp, turns, phase=0.0):
    """wiggle a polyline into a frizzy curl."""
    pts = [Vector(p) for p in pts]; n = len(pts); out = []
    for i, p in enumerate(pts):
        T = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        A = T.cross(Vector((0, 0, 1)) if abs(T.z) < 0.9 else Vector((1, 0, 0))).normalized(); B = T.cross(A)
        a = phase + TAU * turns * i / (n - 1); k = amp * min(1.0, i / 2.0)
        out.append(p + (A * math.cos(a) + B * math.sin(a)) * k)
    return out


# ============================================================================================ character
class Char:
    def __init__(self, name, iris=("0E7490", "5EEAD4"), pupil="round", sclera="FFFDF6"):
        self.name = name; self.iris = iris; self.pupil = pupil; self.sclera = sclera
        self.parts = []; self.bones = {}; self.order = []; self.swatches = []; self.nchain = 0
        self.coll = coll(name, coll("Lively"))
        for o in list(self.coll.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        self.bone("Root", (0, 0, -0.5), (0, 0, -0.35), None, deform=False)
        self.bone("Head", (0, 0, -0.5), (0, 0, 0.5), "Root")
        self.meta = {}

    # ---- bones
    def bone(self, name, head, tail, parent, deform=True, roll=(0, 0, 1)):
        self.bones[name] = dict(head=Vector(head), tail=Vector(tail), parent=parent, deform=deform, roll=Vector(roll))
        if name not in self.order:
            self.order.append(name)
        return name

    def chain(self, pts, parent="Head"):
        """3 bones along a polyline (root -> tip). Returns the bone names."""
        self.nchain += 1
        pts = [Vector(p) for p in pts]
        L = [0.0]
        for i in range(1, len(pts)):
            L.append(L[-1] + (pts[i] - pts[i - 1]).length)
        def at(t):
            d = t * L[-1]
            for i in range(1, len(pts)):
                if L[i] >= d:
                    f = (d - L[i - 1]) / max(1e-9, L[i] - L[i - 1]); return pts[i - 1].lerp(pts[i], f)
            return pts[-1]
        names = []; par = parent
        for s in range(3):
            nm = "Hair_%02d_%d" % (self.nchain, s + 1)
            h, t = at(s / 3), at((s + 1) / 3)
            if (t - h).length < 0.01:
                t = h + Vector((0, 0, 0.02))
            self.bone(nm, h, t, par); par = nm; names.append(nm)
        return names

    # ---- colours
    def sw(self, hexcol, smooth=0.45, metal=0.0):
        key = (hexcol, round(smooth, 2), round(metal, 2))
        if key not in self.swatches:
            self.swatches.append(key)
        i = self.swatches.index(key)
        assert i < 32, "max 32 swatches"
        return i

    def cell_uv(self, i, t):
        cx, cy = i % 4, i // 4
        u = 0.5 + (cx + 0.5) * 0.125
        v = cy * 0.125 + 0.012 + t * (0.125 - 0.024)
        return u, v

    # ---- parts
    def add(self, bm, col, bone="Head", chain=None, ts=None, grad=True, smooth=0.45, metal=0.0, name="part", uv=None,
            shade=True, keep_uv=False):
        """bm -> object in the character collection. col: hex. bone: one bone, or chain=(names) with ts per vertex
        (0 root .. 1 tip) blended over the chain's three bones (and the Head at the very root)."""
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        me = bpy.data.meshes.new(self.name + "_" + name)
        if not keep_uv:
            for l in list(bm.loops.layers.uv):
                bm.loops.layers.uv.remove(l)
        bm.to_mesh(me); bm.free()
        for p in me.polygons:
            p.use_smooth = shade
        ob = bpy.data.objects.new(me.name, me); self.coll.objects.link(ob)
        if not keep_uv:
            uvl = me.uv_layers.new(name="UVMap")
            i = self.sw(col, smooth, metal)
            zs = [v.co.z for v in me.vertices]; z0, z1 = min(zs), max(zs)
            data = []
            for l in me.loops:
                z = me.vertices[l.vertex_index].co.z
                t = (z - z0) / (z1 - z0) if (grad and z1 - z0 > 1e-4) else 0.6
                data.extend(self.cell_uv(i, t))
            uvl.data.foreach_set("uv", data)
        # weights
        nv = len(me.vertices)
        if chain is None:
            g = ob.vertex_groups.new(name=bone); g.add(list(range(nv)), 1.0, 'REPLACE')
        else:
            root = self.bones[chain[0]]["parent"]
            groups = {n: ob.vertex_groups.new(name=n) for n in list(chain) + [root]}
            for vi in range(nv):
                t = ts[vi] if not isinstance(ts, (int, float)) else ts
                h = sstep(0.0, 0.12, t)
                segf = t * 3 - 0.5
                ws = []
                for s in range(3):
                    w = max(0.0, 1 - abs(segf - s))
                    if s == 0 and segf < 0: w = 1.0
                    if s == 2 and segf > 2: w = 1.0
                    ws.append(w)
                tot = sum(ws) or 1.0
                if 1 - h > 1e-3:
                    groups[root].add([vi], 1 - h, 'REPLACE')
                for s in range(3):
                    if ws[s] > 1e-3:
                        groups[chain[s]].add([vi], h * ws[s] / tot, 'REPLACE')
        self.parts.append(ob)
        return ob

    # ---- the eye
    def eye(self, center, R, pivot, lid_col, lid_smooth=0.5, rest_dir=(0, -1, 0), socket=None, lid_open=(75, 65),
            look=(14, 12, 14)):
        """eyeball (Eye) + lids (Lid_*) on EyeSwivel at pivot. The eye faces -Y at rest."""
        c = Vector(center)
        self.bone("EyeSwivel", pivot, Vector(pivot) + (c - Vector(pivot)).normalized() * 0.15 if (c - Vector(pivot)).length > 0.01
                  else Vector(pivot) + Vector((0, -0.15, 0)), "Head")
        self.bone("Eye", c, c + Vector((0, -0.3, 0)), "EyeSwivel")
        # eyeball, UVs = planar front projection into the eye square; the back half maps to the sclera rim
        bm = sphere(R, 28, 18); uvl = bm.loops.layers.uv.new("UVMap")
        for f in bm.faces:
            for l in f.loops:
                x, y, z = l.vert.co
                if y > 0.15 * R:
                    d = math.hypot(x, z) or 1.0; x, z = x / d * R, z / d * R
                l[uvl].uv = (0.25 + x / R * 0.235, 0.75 + z / R * 0.235)
        bm_xform(bm, Matrix.Translation(c))
        self.add(bm, "FFFFFF", bone="Eye", name="Eyeball", keep_uv=True)
        # lids: lat-long shells about X through the eye centre, built closed then swung open (rest = open)
        LR = R * 1.07; yaw = math.radians(88); meet = math.radians(-8)
        for nm, e0, e1, rr, open_a in (("Lid_Upper", meet - math.radians(3), math.radians(100), LR + 0.004, -math.radians(lid_open[0])),
                                         ("Lid_Lower", math.radians(-100), meet + math.radians(3), LR, math.radians(lid_open[1]))):
            bm = bmesh.new(); COLS, ROWS = 20, 8; grid = []
            for r in range(ROWS + 1):
                e = e0 + (e1 - e0) * r / ROWS; row = []
                for k in range(COLS + 1):
                    a = -yaw + 2 * yaw * k / COLS
                    d = Vector((math.sin(a), -math.cos(a) * math.cos(e), math.cos(a) * math.sin(e)))
                    row.append(bm.verts.new(Matrix.Rotation(open_a, 3, 'X') @ (d * rr)))
                grid.append(row)
            for r in range(ROWS):
                for k in range(COLS):
                    bm.faces.new((grid[r][k], grid[r][k + 1], grid[r + 1][k + 1], grid[r + 1][k]))
            for f in bm.faces:
                if f.normal.dot(f.calc_center_median()) < 0: f.normal_flip()
            bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.02 * R / 0.25)
            bm_xform(bm, Matrix.Translation(c))
            self.add(bm, lid_col, bone=nm, name=nm, smooth=lid_smooth)
            for bn, ang, deform in ((nm, 0.0, True), (nm + "_Closed", -open_a, False)):
                tail = c + 0.15 * (Matrix.Rotation(ang, 3, 'X') @ Vector((0, -1, 0)))
                self.bone(bn, c, tail, "EyeSwivel", deform=deform, roll=Matrix.Rotation(ang, 3, 'X') @ Vector((0, 0, 1)))
        if socket:
            bm = torus(R * 1.02, R * 0.12, 28, 8)
            bm_xform(bm, Matrix.Translation(c + Vector((0, R * 0.42, 0))) @ Matrix.Rotation(math.radians(90), 4, 'X'))
            self.add(bm, socket, bone="EyeSwivel", name="Socket", smooth=0.5)
        self.meta.update(eye_center=list(c), eye_r=R, pivot=list(pivot), look=dict(side=look[0], up=look[1], down=look[2]))

    # ---- texture
    def paint(self):
        A = np.zeros((ATLAS, ATLAS, 3), np.float32); M = np.zeros((ATLAS // 4, ATLAS // 4, 4), np.float32); M[..., 3] = 0.4
        # swatches: lit from the top (the totem's bevel look) - darker foot, brighter crown, a touch of saturation up top
        cs = ATLAS // 8
        for i, (h, sm, mt) in enumerate(self.swatches):
            cx, cy = i % 4, i // 4
            x0 = ATLAS // 2 + cx * cs; y0 = cy * cs
            col = np.array(hexc(h), np.float32)
            t = (np.arange(cs) + 0.5) / cs
            k = 0.80 + 0.32 * t
            block = col[None, :] * k[:, None]
            A[y0:y0 + cs, x0:x0 + cs] = block[:, None, :]
            mx0, my0 = x0 // 4, y0 // 4; mcs = cs // 4
            M[my0:my0 + mcs, mx0:mx0 + mcs] = (mt, 0, 0, sm)
        # eye square
        n = ATLAS // 2
        s = (np.arange(n) + 0.5) / n * 2 - 1
        X, Z = np.meshgrid(s, s); X = X * (0.25 / 0.235); Z = Z * (0.25 / 0.235)   # in eye radii
        r = np.hypot(X, Z); ang = np.arctan2(Z, X)
        col = np.ones((n, n, 3), np.float32) * np.array(hexc(self.sclera), np.float32)
        col *= (1 - 0.18 * np.clip((Z - 0.45) / 0.5, 0, 1))[..., None]
        col *= (1 - 0.15 * np.clip((r - 0.75) / 0.3, 0, 1))[..., None]
        io, ii = np.array(hexc(self.iris[0]), np.float32), np.array(hexc(self.iris[1]), np.float32)
        RI, RP = 0.5, 0.23
        t = np.clip((r - RP) / (RI - RP), 0, 1)[..., None]
        iris = ii * (1 - t) + io * t
        iris *= (0.84 + 0.16 * np.cos(ang * 11) ** 2)[..., None]
        iris *= (0.78 + 0.32 * np.clip(-Z / RI * 0.5 + 0.5, 0, 1))[..., None]
        m = r < RI; col[m] = iris[m]
        ring = (r > RI - 0.035) & (r < RI + 0.01); col[ring] = io * 0.45
        if self.pupil == "slit":
            pm = (np.abs(X) < 0.09 * np.sqrt(np.clip(1 - (Z / 0.42) ** 2, 0, 1)) + 0.0) & (np.abs(Z) < 0.42)
        elif self.pupil == "hslit":
            pm = (np.abs(Z) < 0.085 * np.sqrt(np.clip(1 - (X / 0.4) ** 2, 0, 1))) & (np.abs(X) < 0.4)
        elif self.pupil == "star":
            rs = RP * (0.72 + 0.28 * np.cos(ang * 5)); pm = r < rs
        elif self.pupil == "heart":
            xx, zz = X / 0.27, Z / 0.27 + 0.15
            pm = (xx ** 2 + zz ** 2 - 1) ** 3 - xx ** 2 * zz ** 3 < 0
        else:
            pm = r < RP
        col[pm] = (0.03, 0.03, 0.06)
        h1 = ((X + 0.2) / 0.17) ** 2 + ((Z - 0.2) / 0.12) ** 2 < 1
        h2 = np.hypot(X - 0.17, Z + 0.16) < 0.065
        col[h1] = 1.0; col[h2] = 0.96
        A[n:, :n] = col
        M[ATLAS // 8:, :ATLAS // 8] = (0, 0, 0, 0.92)
        os.makedirs(os.path.join(EXPORT_DIR, "Textures"), exist_ok=True)
        pb = os.path.join(EXPORT_DIR, "Textures", self.name + "_BaseColor.png")
        pm_ = os.path.join(EXPORT_DIR, "Textures", self.name + "_Mask.png")
        save_png(A, pb, True); save_png(M, pm_, False)
        return pb

    # ---- assemble
    def finish(self, display_x=0.0):
        """join parts, rig, material, preview location."""
        for o in self.parts:
            o.hide_set(False)
        activate(self.parts[0])
        for o in self.parts[1:]:
            o.select_set(True)
        bpy.ops.object.join()
        body = bpy.context.view_layer.objects.active
        body.name = self.name + "_Body"; body.data.name = self.name + "_Body"
        # merge only exactly coincident verts per part (keeps seams), clear custom normals
        arm = bpy.data.objects.get(self.name)
        if arm is None or arm.type != 'ARMATURE':
            arm = bpy.data.objects.new(self.name, bpy.data.armatures.new(self.name + "_Rig")); self.coll.objects.link(arm)
        elif arm.name not in self.coll.objects:
            self.coll.objects.link(arm)
        arm.location = (0, 0, 0)
        activate(arm); bpy.ops.object.mode_set(mode='EDIT'); ad = arm.data
        for eb in list(ad.edit_bones):
            ad.edit_bones.remove(eb)
        for n in self.order:
            b = self.bones[n]; eb = ad.edit_bones.new(n); eb.head = b["head"]; eb.tail = b["tail"]
            eb.use_deform = b["deform"]
        for n in self.order:
            b = self.bones[n]; eb = ad.edit_bones[n]
            if b["parent"]:
                eb.parent = ad.edit_bones[b["parent"]]
            eb.align_roll(b["roll"])
        bpy.ops.object.mode_set(mode='OBJECT')
        ad.display_type = 'STICK'; arm.show_in_front = True
        arm["lid_close"] = json.dumps([(n, round(self.bones[n + "_Closed"]["roll"].z, 4)) for n in ("Lid_Upper", "Lid_Lower")])
        body.parent = arm; body.matrix_parent_inverse.identity()
        md = body.modifiers.get("Armature") or body.modifiers.new("Armature", 'ARMATURE'); md.object = arm
        # material (preview only; Unity builds its own)
        pb = self.paint()
        mat = bpy.data.materials.get("M_" + self.name) or bpy.data.materials.new("M_" + self.name)
        mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear()
        out = nt.nodes.new('ShaderNodeOutputMaterial'); bs = nt.nodes.new('ShaderNodeBsdfPrincipled'); tx = nt.nodes.new('ShaderNodeTexImage')
        img = bpy.data.images.load(pb, check_existing=True); img.reload(); tx.image = img; tx.interpolation = 'Closest'
        nt.links.new(tx.outputs[0], bs.inputs['Base Color']); nt.links.new(tx.outputs[0], bs.inputs['Emission Color'])
        bs.inputs['Emission Strength'].default_value = 0.22; bs.inputs['Roughness'].default_value = 0.4
        nt.links.new(bs.outputs[0], out.inputs[0])
        body.data.materials.clear(); body.data.materials.append(mat)
        arm.location = (display_x, 0, 0)
        self.arm, self.body = arm, body
        tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
        self.meta.update(tris=tris, verts=len(body.data.vertices), bones=len(self.order),
                         chains=self.nchain, swatches=len(self.swatches))
        arm["meta"] = json.dumps(self.meta)
        return self.meta


def save_png(a, path, srgb=True):
    h, w = a.shape[:2]
    if a.shape[2] == 3:
        a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    img = bpy.data.images.new("_save", w, h, alpha=True)
    img.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
    img.pixels[:] = np.clip(a, 0, 1).ravel()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.filepath_raw = path; img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img)


# ============================================================================================ animation (Blender preview clips)
FPS, LOOP = 30, 120


def _blink(f, at, dur=7):
    t = (f - at) / float(dur)
    if t < 0 or t > 1: return 0.0
    return math.sin(math.pi * 0.5 * t / 0.4) if t < 0.4 else math.cos(math.pi * 0.5 * (t - 0.4) / 0.6)


def animate(name):
    arm = bpy.data.objects[name]
    def act(nm):
        a = bpy.data.actions.get(nm)
        if a: bpy.data.actions.remove(a)
        a = bpy.data.actions.new(nm); a.use_fake_user = True; return a
    def key_clip(nm, frames, blinks=(), hair=True, look=True):
        a = act(nm); ad = arm.animation_data_create(); ad.action = a
        if ad.action_slot is None and len(a.slots): ad.action_slot = a.slots[0]
        for pb in arm.pose.bones:
            pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0)
        for f in range(frames + 1):
            b = max([_blink(f, t) for t in blinks] + [0.0])
            for ln in ("Lid_Upper", "Lid_Lower"):
                pb = arm.pose.bones[ln]
                Mr = arm.data.bones[ln].matrix_local.to_3x3(); Mc = arm.data.bones[ln + "_Closed"].matrix_local.to_3x3()
                q = (Mr.inverted() @ Mc).to_quaternion()
                pb.rotation_quaternion = Quaternion((1, 0, 0, 0)).slerp(q, b)
                pb.keyframe_insert('rotation_quaternion', frame=f + 1, group=ln)
            if look:
                sv = arm.pose.bones["EyeSwivel"]; M = arm.data.bones["EyeSwivel"].matrix_local.to_3x3().inverted()
                yaw = math.radians(55) * math.sin(TAU * f / frames) ; pit = math.radians(10) * math.sin(TAU * 2 * f / frames)
                sv.rotation_quaternion = Quaternion((M @ Vector((0, 0, 1))).normalized(), yaw) @ Quaternion((M @ Vector((1, 0, 0))).normalized(), pit)
                sv.keyframe_insert('rotation_quaternion', frame=f + 1, group="EyeSwivel")
            if hair:
                for pb in arm.pose.bones:
                    if not pb.name.startswith("Hair_"): continue
                    k, s = (int(x) for x in pb.name.split("_")[1:])
                    ph = k * 0.618 * TAU + s * 0.8
                    amp = (0.06 + 0.05 * s)
                    pb.rotation_quaternion = Quaternion((1, 0, 0), amp * math.sin(TAU * 2 * f / frames - ph)) @ \
                                             Quaternion((0, 0, 1), 0.6 * amp * math.sin(TAU * 3 * f / frames - 1.3 * ph))
                    pb.keyframe_insert('rotation_quaternion', frame=f + 1, group=pb.name)
            if "Prop" in arm.pose.bones:
                pb = arm.pose.bones["Prop"]; pb.rotation_quaternion = Quaternion((0, 1, 0), TAU * 4 * f / frames)
                pb.keyframe_insert('rotation_quaternion', frame=f + 1, group="Prop")
        a.use_frame_range = True; a.frame_start, a.frame_end = 1, frames + 1; a.use_cyclic = frames > 20
        for pb in arm.pose.bones: pb.rotation_quaternion = (1, 0, 0, 0)
        return a
    key_clip(name + "_Blink", 10, blinks=(1,), hair=False, look=False)
    idle = key_clip(name + "_Idle", LOOP, blinks=(34, 97))
    arm.animation_data.action = idle
    return [name + "_Blink", name + "_Idle"]


# ============================================================================================ export
def export(name, cfg):
    arm = bpy.data.objects[name]; body = bpy.data.objects[name + "_Body"]
    loc0 = arm.location.copy(); arm.location = (0, 0, 0)
    act0 = arm.animation_data.action if arm.animation_data else None
    if arm.animation_data: arm.animation_data.action = None
    for pb in arm.pose.bones: pb.rotation_quaternion = (1, 0, 0, 0)
    activate(arm); body.select_set(True)
    fbx = os.path.join(EXPORT_DIR, name.lower() + ".fbx")
    try:
        bpy.ops.export_scene.fbx(
            filepath=fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
            apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', use_space_transform=True,
            use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=False, use_triangles=True,
            add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
            use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
            bake_anim_step=1.0, bake_anim_simplify_factor=0.0, path_mode='STRIP', embed_textures=False)
    finally:
        arm.location = loc0
        if arm.animation_data: arm.animation_data.action = act0
    meta = json.loads(arm["meta"])
    info = dict(name=name, fbx=name.lower() + ".fbx", tris=meta["tris"], verts=meta["verts"], bones=meta["bones"],
                hair_chains=meta["chains"], eye_bones=["Eye"], swivel="EyeSwivel", lid_bones=["Lid_Lower", "Lid_Upper"],
                eye_look_max_deg=meta["look"], textures=dict(albedo="Textures/%s_BaseColor.png" % name, mask="Textures/%s_Mask.png" % name),
                design=cfg.get("idea", ""),
                notes="Body around the 1x1x1 runner cube, centred, faces Unity +Z. EyeSwivel carries eyeball + lids and is turned "
                      "toward the camera by LivelyEye; Hair_NN_1..3 = wind (CubeCharacterControl) + gravity (CubeHero). "
                      "Source: BlenderFileCharacterTuner.blend, .claude/skills/blender-character-tuner/scripts/lively_*.py")
    with open(os.path.join(EXPORT_DIR, name.lower() + "_info.json"), "w") as fh:
        json.dump(info, fh, indent=2)
    return dict(fbx=fbx, kb=round(os.path.getsize(fbx) / 1024), tris=meta["tris"])
