"""
F1 Racer characters for Bloop (Unity cube-rail runner), built in BlenderFileCharacterTuner.blend.

Source: the Tripo "racing car" cube (Source_F1Red_45k in the Sources collection, 45k tris, painted lens eye, real sponsor
logos - never shipped as is; its textures are packed in the .blend).
Output:  ONE rigged mesh (f1racer.fbx) shared by every livery + per-livery BaseColor textures, written to
         Assets/Characters/BoxyCharacters/F1Racers/ (the only thing that ever goes into Assets).

Steps (run in the open tuner file through the Blender MCP:  exec(open(SCRIPT).read()); run('all')  or run('prep') ...):
  prep    copy the source, drop the painted lens, decimate for mobile, normalise (box body 1 wide, centred, floor at -0.5)
  maps    bake object-space position + normal maps in the source UVs (Cycles, 1 sample) for the livery painter
  eye     real eyeball dome (Eye bone) + two mechanical eyelid shells (Lid_Upper / Lid_Lower, rest = open) in the ring
  rig     armature Root / Head / Eye / Lid_* (+ *_Closed markers) -> same contract as boxy_kit cube characters
  tex     per-livery BaseColor 1024 (logos painted out, original carbon / bolts kept), shared Normal + MetallicSmoothness 512
  anim    Blink / LookAround / RaceIdle actions (Blender preview; Unity drives the eye procedurally)
  show    preview materials + static livery line-up in the tuner file
  export  FBX + textures + f1racer_info.json into Assets

Coordinates: Blender, character faces -Y, Z up. Unity gets +Z forward through the boxy_kit export settings.
"""
import bpy, bmesh, math, os, json, colorsys
import numpy as np
from mathutils import Vector, Matrix, Quaternion

ROOT = r"C:\Users\Harshil\My project (1)"
EXPORT_DIR = os.path.join(ROOT, r"Assets\Characters\BoxyCharacters\F1Racers")
SRC = "Source_F1Red_45k"      # the Tripo car (was tripo_node_868084e7); Source_F1Navy_60k = the second Tripo car, decimated
SRC_IMG = {"base": "racing_car_3d_model_basecolor.jpg", "normal": "racing_car_3d_model_normal.jpg",
           "metal": "racing_car_3d_model_metallic.jpg", "rough": "racing_car_3d_model_roughness.jpg"}
N = "F1Racer"
COLL = "F1Racer"
TARGET_TRIS = 9000
TEX = 1024            # BaseColor per livery
TEX_SHARED = 512      # Normal / MetallicSmoothness shared by all liveries
ATLAS_U = 0.8         # body UVs are squeezed into u 0..0.8; the eye + lids own the column u 0.8..1

# --- normalisation: source box body x +-0.26, y -0.285..0.24, z 0.09..0.495, floor z 0 ----------------------------
S = 1.0 / 0.52
OFF = Vector((0.0, -0.022, 0.0))
def norm_pt(p): return Vector(((p[0] - OFF.x) * S, (p[1] - OFF.y) * S, p[2] * S - 0.5))

# --- eye (normalised coords) ----------------------------------------------------------------------------------------
EYE_C = Vector((0.0154, 0.0, 0.0))     # x / z of the lens axis; y = sphere centre (filled in below)
EYE_C.z = 0.228 * S - 0.5
APERTURE = 0.14 * S                      # radius where the dome meets the lens plane, tucked under the rubber ring
LENS_Y = (-0.318 - OFF.y) * S
PROUD = 0.052 * S                        # how far the dome bulges out of the lens plane
EYE_R = (APERTURE ** 2 + PROUD ** 2) / (2 * PROUD)
EYE_C.y = LENS_Y - PROUD + EYE_R
EYE_CAP = math.radians(62)               # eyeball cap (polar angle from forward) - edge never shows at +-15 deg look
LID_R = EYE_R + 0.022
LID_YAW = math.radians(54)
LID_MEET = math.radians(-6)
LID_OPEN_UP = math.radians(70)           # upper lid swings up into the body when open
LID_OPEN_DN = math.radians(62)
LOOK_MAX = dict(left=15.0, right=15.0, up=12.0, down=14.0)

# --- liveries: original designs (no real teams / sponsors) -----------------------------------------------------------
# colours are sRGB hex; iris = (outer, inner); emblem: flame | bolt | chevron | star
LIVERIES = [
    dict(name="Blaze",  primary="E3122C", secondary="FFFFFF", accent="FFC21A", dark="2A1416", top="C40E24",
         iris=("C2410C", "FFB22E"), emblem="flame", grad=None),
    dict(name="Nitro",  primary="1458FF", secondary="2CE6FF", accent="FFE21A", dark="111A33", top="0E44D6",
         iris=("0E7490", "5EEAD4"), emblem="bolt", grad=None),
    dict(name="Viper",  primary="6FE01E", secondary="141414", accent="FF2BD6", dark="141A12", top="58C214",
         iris=("7C1FD1", "E879F9"), emblem="chevron", grad=None),
    dict(name="Sunset", primary="FF7A1A", secondary="FFFFFF", accent="8B2CFF", dark="2A1433", top="FF3D7F",
         iris=("0F766E", "34D3B8"), emblem="star", grad="FF2E88"),
]


# ==================================================================================================== helpers
def hexc(h): return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)
def sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def coll(name, parent=None):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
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

def img_np(img):
    w, h = img.size
    return np.array(img.pixels[:], np.float32).reshape(h, w, 4)

def resize(a, W, H):
    """box / bilinear resample (H, W, C) -> (H2, W2, C), numpy only."""
    h, w = a.shape[:2]
    ys = (np.arange(H) + 0.5) * h / H - 0.5; xs = (np.arange(W) + 0.5) * w / W - 0.5
    if h >= 2 * H and w >= 2 * W:   # downscale: average blocks first
        fy, fx = h // H, w // W
        a = a[:H * fy, :W * fx].reshape(H, fy, W, fx, -1).mean((1, 3)); return a
    y0 = np.clip(np.floor(ys).astype(int), 0, h - 1); x0 = np.clip(np.floor(xs).astype(int), 0, w - 1)
    y1 = np.clip(y0 + 1, 0, h - 1); x1 = np.clip(x0 + 1, 0, w - 1)
    fy = np.clip(ys - y0, 0, 1)[:, None, None]; fx = np.clip(xs - x0, 0, 1)[None, :, None]
    return (a[y0][:, x0] * (1 - fy) * (1 - fx) + a[y0][:, x1] * (1 - fy) * fx + a[y1][:, x0] * fy * (1 - fx) + a[y1][:, x1] * fy * fx)

def save_png(a, path, srgb=True):
    h, w = a.shape[:2]
    if a.shape[2] == 3:
        a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    img = bpy.data.images.new("_save", w, h, alpha=True)
    img.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
    img.pixels[:] = np.clip(a, 0, 1).ravel()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.filepath_raw = path; img.file_format = 'PNG'; img.save()
    bpy.data.images.remove(img)

def dilate(a, valid, n=6):
    """push colours out of the UV islands so mips / compression never pull black seams."""
    a = a.copy(); v = valid.copy()
    for _ in range(n):
        acc = np.zeros_like(a); cnt = np.zeros(v.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            sv = np.roll(np.roll(v, dy, 0), dx, 1); sa = np.roll(np.roll(a, dy, 0), dx, 1)
            acc += sa * sv[..., None]; cnt += sv
        grow = (~v) & (cnt > 0)
        a[grow] = acc[grow] / cnt[grow][:, None]; v = v | grow
    return a

def squeeze_u(a, W):
    """body texture (any size, full UV square) -> W wide, body squeezed into u 0..ATLAS_U."""
    H = a.shape[0] * W // a.shape[1]
    body = resize(a, int(round(W * ATLAS_U)), H)
    out = np.zeros((H, W, a.shape[2]), np.float32); out[:, :body.shape[1]] = body
    return out


# ==================================================================================================== prep
def step_prep():
    src = bpy.data.objects[SRC]
    c = coll(COLL)
    old = bpy.data.objects.get(N + "_Body")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    me = src.data.copy(); me.name = N + "_Body"
    body = bpy.data.objects.new(N + "_Body", me); c.objects.link(body)
    body.matrix_world = Matrix.Identity(4)
    # normalise
    co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    co[:, 0] = (co[:, 0] - OFF.x) * S; co[:, 1] = (co[:, 1] - OFF.y) * S; co[:, 2] = co[:, 2] * S - 0.5
    me.vertices.foreach_set('co', co.ravel()); me.update()
    # drop the painted lens inside the rubber ring (the eyeball dome replaces it)
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    kill = []
    for f in bm.faces:
        p = f.calc_center_median()
        r = math.hypot(p.x - EYE_C.x, p.z - EYE_C.z)
        if r < 0.125 * S and p.y < (-0.30 - OFF.y) * S and f.normal.y < -0.2:
            kill.append(f)
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.to_mesh(me); bm.free()
    # decimate (UV seams kept by the collapse decimator)
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    activate(body)
    md = body.modifiers.new("Decimate", 'DECIMATE'); md.ratio = min(1.0, TARGET_TRIS / max(1, tris))
    md.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=md.name)
    for p in me.polygons:
        p.use_smooth = True
    me.materials.clear()
    src.hide_set(True); src.hide_render = True
    return dict(lens_faces=len(kill), src_tris=tris, tris=sum(len(p.vertices) - 2 for p in me.polygons),
                verts=len(me.vertices), dims=list(body.dimensions))


# ==================================================================================================== maps
def _bake(body, shader_out, name, res):
    img = bpy.data.images.get(name) or bpy.data.images.new(name, res, res, float_buffer=True)
    if tuple(img.size) != (res, res):
        img.scale(res, res)
    img.colorspace_settings.name = 'Non-Color'
    mat = bpy.data.materials.get("_BakeMat") or bpy.data.materials.new("_BakeMat")
    mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear()
    geo = nt.nodes.new('ShaderNodeNewGeometry'); em = nt.nodes.new('ShaderNodeEmission')
    out = nt.nodes.new('ShaderNodeOutputMaterial'); tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
    nt.links.new(geo.outputs[shader_out], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    nt.nodes.active = tex
    body.data.materials.clear(); body.data.materials.append(mat)
    sc = bpy.context.scene
    eng = sc.render.engine; sc.render.engine = 'CYCLES'; sc.cycles.samples = 1; sc.cycles.device = 'CPU'
    sc.render.bake.margin = 4; sc.render.bake.use_clear = True
    activate(body)
    bpy.ops.object.bake(type='EMIT')
    sc.render.engine = eng
    body.data.materials.clear()
    return img

def step_maps():
    body = bpy.data.objects[N + "_Body"]
    _bake(body, 'Position', "_PosMap", TEX)
    _bake(body, 'Normal', "_NrmMap", TEX)
    # coverage = where a UV island exists: bake a constant
    img = bpy.data.images.get("_CovMap") or bpy.data.images.new("_CovMap", TEX, TEX, float_buffer=True)
    mat = bpy.data.materials.get("_BakeMat"); nt = mat.node_tree; nt.nodes.clear()
    em = nt.nodes.new('ShaderNodeEmission'); em.inputs[0].default_value = (1, 1, 1, 1)
    out = nt.nodes.new('ShaderNodeOutputMaterial'); tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
    nt.links.new(em.outputs[0], out.inputs[0]); nt.nodes.active = tex
    body.data.materials.clear(); body.data.materials.append(mat)
    sc = bpy.context.scene; eng = sc.render.engine; sc.render.engine = 'CYCLES'
    sc.render.bake.margin = 0
    activate(body); bpy.ops.object.bake(type='EMIT')
    sc.render.engine = eng; body.data.materials.clear()
    return dict(baked=["_PosMap", "_NrmMap", "_CovMap"])


# ==================================================================================================== eye + lids
def _sphere_dir(e, yaw):
    """direction on a sphere: elevation e about +X (0 = straight out of the face, -Y), yaw about Z."""
    return Vector((math.sin(yaw), -math.cos(yaw) * math.cos(e), math.cos(yaw) * math.sin(e)))

def _rot_x(v, a):
    return Matrix.Rotation(a, 3, 'X') @ Vector(v)

def eye_uv(p):           # planar front projection of the eyeball into the atlas square u .8..1, v .8..1
    s = 0.1 / (EYE_R * math.sin(EYE_CAP))
    return (0.9 + (p.x - EYE_C.x) * s * -1.0 * -1.0, 0.9 + (p.z - EYE_C.z) * s)

def lid_uv(p_closed):    # planar front projection of the CLOSED lid into u .8..1, v .58..0.78
    s = 0.1 / LID_R
    return (0.9 + (p_closed.x - EYE_C.x) * s, 0.68 + (p_closed.z - EYE_C.z) * s)

def step_eye():
    c = coll(COLL)
    for nm in (N + "_Eye", N + "_LidUpper", N + "_LidLower"):
        o = bpy.data.objects.get(nm)
        if o: bpy.data.objects.remove(o, do_unlink=True)
    # --- eyeball dome: polar rings around the forward axis
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    RINGS, SEG = 16, 40
    fwd = Vector((0, -1, 0))
    tip = bm.verts.new(EYE_C + fwd * EYE_R)
    rings = []
    for i in range(1, RINGS + 1):
        th = EYE_CAP * (i / RINGS) ** 0.9
        ring = []
        for j in range(SEG):
            ph = 2 * math.pi * j / SEG
            d = Vector((math.sin(th) * math.cos(ph), -math.cos(th), math.sin(th) * math.sin(ph)))
            ring.append(bm.verts.new(EYE_C + d * EYE_R))
        rings.append(ring)
    faces = []
    for j in range(SEG):
        faces.append(bm.faces.new((tip, rings[0][(j + 1) % SEG], rings[0][j])))
    for i in range(RINGS - 1):
        for j in range(SEG):
            a, b = rings[i][j], rings[i][(j + 1) % SEG]; cc, d = rings[i + 1][(j + 1) % SEG], rings[i + 1][j]
            faces.append(bm.faces.new((a, b, cc, d)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        if f.normal.dot(f.calc_center_median() - EYE_C) < 0: f.normal_flip()
        for l in f.loops: l[uvl].uv = eye_uv(l.vert.co)
    me = bpy.data.meshes.new(N + "_Eye"); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    eye = bpy.data.objects.new(N + "_Eye", me); c.objects.link(eye)

    # --- lids: lat-long shells about X, built closed, then swung open (rest pose = open)
    def lid(name, e0, e1, radius, open_angle):
        bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
        lay = bm.verts.layers.float_vector.new("closed")   # create layers before any vertex exists
        COLS, ROWS = 28, 10
        grid = []
        for r in range(ROWS + 1):
            e = e0 + (e1 - e0) * r / ROWS
            row = []
            for k in range(COLS + 1):
                yaw = -LID_YAW + 2 * LID_YAW * k / COLS
                pc = EYE_C + _sphere_dir(e, yaw) * radius
                po = EYE_C + _rot_x(pc - EYE_C, open_angle)
                v = bm.verts.new(po); v[lay] = pc
                row.append(v)
            grid.append(row)
        for r in range(ROWS):
            for k in range(COLS):
                f = bm.faces.new((grid[r][k], grid[r][k + 1], grid[r + 1][k + 1], grid[r + 1][k]))
        for f in bm.faces:
            cen = sum((l.vert.co for l in f.loops), Vector()) / len(f.loops)
            if f.normal.dot(cen - EYE_C) < 0: f.normal_flip()
            for l in f.loops: l[uvl].uv = lid_uv(Vector(l.vert[lay]))
        # thickness inward: the meeting edge reads as a real lid
        res = bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.018)
        bm.verts.layers.float_vector.remove(lay)
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        for p in me.polygons: p.use_smooth = True
        o = bpy.data.objects.new(name, me); c.objects.link(o); return o
    # Rx(a) lowers elevation by a: upper opens with -LID_OPEN_UP, lower with +LID_OPEN_DN
    up = lid(N + "_LidUpper", LID_MEET - math.radians(2), math.radians(76), LID_R + 0.006, -LID_OPEN_UP)
    dn = lid(N + "_LidLower", math.radians(-76), LID_MEET + math.radians(2), LID_R, LID_OPEN_DN)
    return dict(eye_center=list(EYE_C), eye_r=EYE_R, lid_r=LID_R, eye_tris=len(eye.data.polygons) * 2,
                lid_tris=len(up.data.polygons) * 2 + len(dn.data.polygons) * 2)


# ==================================================================================================== rig
def step_rig():
    c = coll(COLL)
    body = bpy.data.objects[N + "_Body"]
    parts = {"Head": body, "Eye": bpy.data.objects[N + "_Eye"],
             "Lid_Upper": bpy.data.objects[N + "_LidUpper"], "Lid_Lower": bpy.data.objects[N + "_LidLower"]}
    # body UVs squeezed into u 0..ATLAS_U (texture is painted the same way)
    me = body.data
    if not me.get("u_squeezed"):
        uv = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
        uv[:, 0] = np.clip(uv[:, 0], 0, 1) * ATLAS_U
        me.uv_layers[0].data.foreach_set('uv', uv.ravel()); me["u_squeezed"] = True
    # one mesh, one material slot
    for name, o in parts.items():
        o.vertex_groups.clear(); g = o.vertex_groups.new(name=name)
        g.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
        o.parent = None; o.modifiers.clear()
        if o.data.uv_layers and o.data.uv_layers[0].name != "UVMap": o.data.uv_layers[0].name = "UVMap"
    activate(body)
    for name, o in parts.items():
        if o is not body: o.select_set(True)
    bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active; body.name = N + "_Body"; body.data.name = N + "_Body"
    # armature
    arm = bpy.data.objects.get(N)
    if arm is None:
        arm = bpy.data.objects.new(N, bpy.data.armatures.new(N + "_Rig")); c.objects.link(arm)
    arm.location = (0, 0, 0)
    activate(arm); bpy.ops.object.mode_set(mode='EDIT'); ad = arm.data
    for eb in list(ad.edit_bones): ad.edit_bones.remove(eb)
    root = ad.edit_bones.new('Root'); root.head = (0, 0, -0.5); root.tail = (0, 0, -0.35); root.use_deform = False
    hd = ad.edit_bones.new('Head'); hd.head = (0, 0, -0.5); hd.tail = (0, 0, 0.5); hd.parent = root
    eb = ad.edit_bones.new('Eye'); eb.head = EYE_C; eb.tail = EYE_C + Vector((0, -0.3, 0))
    eb.align_roll(Vector((0, 0, 1))); eb.parent = hd
    lids = [("Lid_Upper", LID_OPEN_UP), ("Lid_Lower", -LID_OPEN_DN)]
    for bn, a in lids:   # rest = open (along -Y); *_Closed = rest rotated by a about X
        for nm, ang, deform in ((bn, 0.0, True), (bn + "_Closed", a, False)):
            b = ad.edit_bones.new(nm); b.head = EYE_C; b.tail = EYE_C + 0.15 * _rot_x((0, -1, 0), ang)
            b.align_roll(_rot_x((0, 0, 1), ang)); b.parent = hd; b.use_deform = deform
    bpy.ops.object.mode_set(mode='OBJECT')
    ad.display_type = 'STICK'; arm.show_in_front = True
    arm["lid_close"] = json.dumps(lids)
    body.parent = arm; body.matrix_parent_inverse.identity()
    md = body.modifiers.get("Armature") or body.modifiers.new("Armature", 'ARMATURE'); md.object = arm
    return dict(bones=[b.name for b in ad.bones], tris=sum(len(p.vertices) - 2 for p in body.data.polygons),
                verts=len(body.data.vertices))


# ==================================================================================================== textures
def _emblem(kind, y, z):
    """signed mask 0..1 of the side emblem in side-panel coords (y forward->back, z up), centred at 0."""
    if kind == "bolt":
        # zig-zag bolt from a polygon
        pts = np.array([(-0.06, 0.17), (0.07, 0.17), (0.0, 0.03), (0.08, 0.03), (-0.07, -0.19), (-0.01, -0.03), (-0.09, -0.03)])
    elif kind == "flame":
        pts = np.array([(-0.17, -0.07), (0.06, -0.09), (0.15, -0.02), (0.02, 0.0), (0.16, 0.06), (0.0, 0.07),
                        (0.12, 0.14), (-0.06, 0.1), (-0.17, 0.05)])
    elif kind == "star":
        a = np.linspace(0, 2 * np.pi, 11)[:-1] + np.pi / 2
        rr = np.where(np.arange(10) % 2 == 0, 0.15, 0.065)
        pts = np.stack([rr * np.cos(a), rr * np.sin(a)], 1)
    else:  # chevron x3 pointing forward (-y)
        m = np.zeros_like(y)
        for k in range(3):
            yy = y - (k * 0.085 - 0.07)
            m = np.maximum(m, ((np.abs(z) * 0.9 + yy > -0.03) & (np.abs(z) * 0.9 + yy < 0.02) & (np.abs(z) < 0.13)).astype(np.float32))
        return m
    # point-in-polygon (even-odd)
    inside = np.zeros(y.shape, bool)
    n = len(pts)
    for i in range(n):
        y1, z1 = pts[i]; y2, z2 = pts[(i + 1) % n]
        cond = ((z1 > z) != (z2 > z))
        with np.errstate(divide='ignore', invalid='ignore'):
            xint = (y2 - y1) * (z - z1) / (z2 - z1 + 1e-9) + y1
        inside ^= cond & (y < xint)
    return inside.astype(np.float32)

def _paint_livery(L, P, Nm, cov, C):
    """returns (H, W, 3) sRGB colours for the body part of the texture (source UV space)."""
    H, W = cov.shape
    pri, sec, acc, dark, top = (hexc(L[k]) for k in ("primary", "secondary", "accent", "dark", "top"))
    x, y, z = P[..., 0], P[..., 1], P[..., 2]
    nx, ny, nz = Nm[..., 0], Nm[..., 1], Nm[..., 2]
    mx = C.max(-1); mn = C.min(-1); sat = (mx - mn) / (mx + 1e-4); val = mx
    lum = C @ np.array([0.299, 0.587, 0.114], np.float32)
    # base colour along the car (gradient liveries blend primary -> grad from nose to tail)
    t_len = np.clip((y + 0.5), 0, 1)[..., None]
    base = pri[None, None] * np.ones((H, W, 3), np.float32)
    if L.get("grad"):
        base = pri * (1 - sstep(0.15, 0.95, t_len)) + hexc(L["grad"]) * sstep(0.15, 0.95, t_len)
    inbox = (np.abs(x) < 0.53) & (y > -0.53) & (y < 0.52) & (z > -0.36) & (z < 0.48)
    side = cov & inbox & (np.abs(nx) > 0.55) & (np.abs(x) > 0.30)
    topf = cov & inbox & (nz > 0.75) & (z > 0.36)
    front = cov & (ny < -0.55) & (y < -0.45) & (z > -0.36) & (np.abs(x) < 0.53)
    r_eye = np.hypot(x - EYE_C.x, z - EYE_C.z)
    out = C.copy()
    # ---------- everything else: carbon / metal stays, painted parts take the livery (logos flatten out)
    hue = np.zeros_like(lum)
    with np.errstate(invalid='ignore', divide='ignore'):
        r_, g_, b_ = C[..., 0], C[..., 1], C[..., 2]
        hue = np.where(mx == r_, ((g_ - b_) / (mx - mn + 1e-5)) % 6, np.where(mx == g_, (b_ - r_) / (mx - mn + 1e-5) + 2, (r_ - g_) / (mx - mn + 1e-5) + 4)) / 6.0
    painted = (sat > 0.32) & (val > 0.22)                    # red paint, yellow / blue logo bits
    light = (val > 0.62) & (sat < 0.32)                       # white lettering / stripes
    shade = np.clip(lum / 0.42, 0.55, 1.25)[..., None]        # keep the panel shading of the paint
    other = cov & ~(side | topf | front)
    out[other & painted] = (base * shade)[other & painted]
    out[other & light] = (base * 1.1)[other & light]
    carbon = other & ~painted & ~light
    out[carbon] = (C * 0.75 + dark * 0.6 * C.mean(-1, keepdims=True) / 0.2 * 0.25)[carbon]
    # ---------- engine cover (number badge sits there): plain livery, shaded by the surface only
    cover = cov & (z > 0.44) & (y > 0.0) & (np.abs(x) < 0.3) & ~side
    out[cover] = (base * (0.82 + 0.2 * np.clip(nz, 0, 1))[..., None])[cover]
    # ---------- side panels: fully procedural (no original logo can survive), soft (anti-aliased) edges
    u = y                                   # nose -0.5 .. tail +0.5
    v = z                                   # floor -0.33 .. top 0.45
    w = 0.007
    def over(dst, col, m):
        m = np.clip(m, 0, 1)[..., None]; return dst * (1 - m) + col * m
    S_ = base.copy()
    sw0 = -0.12 + 0.30 * (u + 0.5); sw1 = sw0 + 0.11   # swoosh band rising to the tail
    band = sstep(sw0 - w, sw0 + w, v) * (1 - sstep(sw1 - w, sw1 + w, v))
    e_hi = sstep(sw1 - w, sw1 + w, v) * (1 - sstep(sw1 + 0.025 - w, sw1 + 0.025 + w, v))
    e_lo = sstep(sw0 - 0.02 - w, sw0 - 0.02 + w, v) * (1 - sstep(sw0 - w, sw0 + w, v))
    S_ = over(S_, sec, band); S_ = over(S_, acc, e_hi + e_lo)
    def emb(sc_):   # 4-tap supersampled emblem mask
        acc_m = np.zeros_like(u)
        for dy, dz in ((-0.003, -0.003), (0.003, -0.003), (-0.003, 0.003), (0.003, 0.003)):
            acc_m += _emblem(L["emblem"], (u + 0.02 + dy) * sc_, (v - 0.17 + dz) * sc_)
        return acc_m / 4
    em = emb(1.0)
    if L["emblem"] != "chevron":
        outline = sec if L["secondary"] != L["primary"] else np.array([1, 1, 1], np.float32)
        S_ = over(S_, outline, emb(0.82))
    S_ = over(S_, acc, em)
    sill = -0.25 + 0.05 * (u + 0.5)
    S_ = over(S_, dark + 0.06, 1 - sstep(sill - w, sill + w, v))   # carbon sill
    # soft top-light gradient so the flat panel is not dead flat
    S_ *= (0.9 + 0.18 * sstep(-0.35, 0.45, v))[..., None]
    out[side] = S_[side]
    # ---------- top: twin racing stripes
    T_ = (hexc(L["top"]) * 0.5 + base * 0.5) * 1.0
    dx = np.abs(np.abs(x) - 0.12)
    T_ = over(T_, acc, 1 - sstep(0.075 - w, 0.075 + w, dx))
    T_ = over(T_, sec, 1 - sstep(0.055 - w, 0.055 + w, dx))
    out[topf] = T_[topf]
    # ---------- front: livery colour, original carbon brows + bolted eye plate kept
    keep = (val < 0.3) | (r_eye < 0.40)
    F_ = base * (0.95 + 0.1 * sstep(-0.3, 0.4, z))[..., None]
    fl = front & ~keep
    out[fl] = F_[fl]
    fe = front & (r_eye < 0.40) & painted                  # red bits round the plate
    out[fe] = (base * shade)[fe]
    fb = front & ~(r_eye < 0.40) & (val < 0.3)              # brows: carbon tinted to the livery dark
    out[fb] = (C * 0.7 + dark * 0.3)[fb]
    # accent corner flashes on the front, bottom corners (echo the side swoosh)
    fc = front & (z < -0.18) & (np.abs(x) > 0.34) & ~(val < 0.3)
    out[fc] = sec
    return np.clip(out, 0, 1)

def _paint_eye(L, res=256):
    """eye square: sclera, iris with lens-aperture streaks, pupil, highlights. (res, res, 3)"""
    s = (np.arange(res) + 0.5) / res * 2 - 1
    X, Z = np.meshgrid(s, s)          # -1..1 across the square (= +-EYE_R sin(cap))
    span = EYE_R * math.sin(EYE_CAP)
    xs, zs = X * span, Z * span
    r = np.hypot(xs, zs)
    sclera = np.array([1.0, 0.97, 0.93], np.float32)
    col = np.ones((res, res, 3), np.float32) * sclera
    col *= (1 - 0.22 * sstep(0.12, 0.30, zs))[..., None]           # soft lid shadow at the top
    col *= (1 - 0.18 * sstep(0.20, 0.30, r))[..., None]             # darker towards the rubber ring
    io, ii = hexc(L["iris"][0]), hexc(L["iris"][1])
    RI, RP = 0.145, 0.066
    ang = np.arctan2(zs, xs)
    t = np.clip((r - RP) / (RI - RP), 0, 1)[..., None]
    iris = ii * (1 - t) + io * t
    iris *= (0.82 + 0.18 * np.cos(ang * 9) ** 2)[..., None] * 1.0  # aperture blades
    iris = iris * (1 - 0.35 * sstep(0.75, 1.0, t))
    iris *= (0.8 + 0.3 * sstep(0.05, -0.12, zs))[..., None]         # brighter at the bottom
    m_i = r < RI
    col[m_i] = iris[m_i]
    ring = (r > RI - 0.012) & (r < RI + 0.004)
    col[ring] = io * 0.45
    col[r < RP] = np.array([0.03, 0.03, 0.05], np.float32)
    # highlights
    h1 = ((xs + 0.055) / 0.05) ** 2 + ((zs - 0.06) / 0.035) ** 2 < 1
    h2 = np.hypot(xs - 0.05, zs + 0.045) < 0.018
    col[h1] = 1.0; col[h2] = 0.95
    return np.clip(col, 0, 1)

def _paint_lid(L, res=256):
    s = (np.arange(res) + 0.5) / res * 2 - 1
    X, Z = np.meshgrid(s, s)
    xs, zs = X * LID_R, Z * LID_R
    base = hexc(L["primary"])
    col = np.ones((res, res, 3), np.float32) * base
    col *= (0.85 + 0.25 * sstep(-0.2, 0.3, zs))[..., None]
    e = np.abs(zs - math.sin(LID_MEET) * LID_R)
    col[e < 0.016] = hexc(L["dark"]) + 0.05                          # thin dark line where the lids meet
    col[(e >= 0.05) & (e < 0.065)] = hexc(L["accent"])               # accent pinstripe on each lid
    return np.clip(col, 0, 1)

def step_tex():
    P = img_np(bpy.data.images["_PosMap"])[..., :3]
    Nm = img_np(bpy.data.images["_NrmMap"])[..., :3]
    cov = img_np(bpy.data.images["_CovMap"])[..., 0] > 0.5
    base_src = img_np(bpy.data.images[SRC_IMG["base"]])[..., :3]
    C = resize(base_src, TEX, TEX)
    tdir = os.path.join(EXPORT_DIR, "Textures"); os.makedirs(tdir, exist_ok=True)
    out = {}
    for L in LIVERIES:
        body = _paint_livery(L, P, Nm, cov, C)
        body = dilate(body, cov, 8)
        a = squeeze_u(body, TEX)
        # atlas column: eye u .8..1 v .8..1, lid u .8..1 v .58..78 (image rows run bottom-up like UV v)
        x0 = int(round(TEX * ATLAS_U)); wcol = TEX - x0
        a[:, x0:] = hexc(L["primary"])
        e = resize(_paint_eye(L, 512), wcol, int(TEX * 0.2))
        a[int(TEX * 0.8):int(TEX * 0.8) + e.shape[0], x0:] = e[:TEX - int(TEX * 0.8)]
        l = resize(_paint_lid(L, 512), wcol, int(TEX * 0.2))
        a[int(TEX * 0.58):int(TEX * 0.58) + l.shape[0], x0:] = l
        p = os.path.join(tdir, "F1%s_BaseColor.png" % L["name"]); save_png(a, p); out[L["name"]] = p
    # shared normal + metallic / smoothness (512)
    nsrc = img_np(bpy.data.images[SRC_IMG["normal"]])[..., :3]
    nb = squeeze_u(resize(nsrc, TEX_SHARED * 2, TEX_SHARED * 2), TEX_SHARED * 2)
    nb = resize(nb, TEX_SHARED, TEX_SHARED)
    x0 = int(round(TEX_SHARED * ATLAS_U)); nb[:, x0:] = (0.5, 0.5, 1.0)
    save_png(nb, os.path.join(tdir, "F1Racer_Normal.png"), srgb=False)
    met = img_np(bpy.data.images[SRC_IMG["metal"]])[..., :1]
    rou = img_np(bpy.data.images[SRC_IMG["rough"]])[..., :1]
    ms = np.concatenate([met, np.zeros_like(met), np.zeros_like(met), 1 - rou], -1)
    ms = squeeze_u(resize(ms, TEX_SHARED * 2, TEX_SHARED * 2), TEX_SHARED * 2); ms = resize(ms, TEX_SHARED, TEX_SHARED)
    ms[:, x0:int(TEX_SHARED * 1.0)] = (0.0, 0, 0, 0.55)               # lids: satin paint
    ms[int(TEX_SHARED * 0.8):, x0:] = (0.0, 0, 0, 0.92)               # eyeball: glossy
    save_png(ms, os.path.join(tdir, "F1Racer_MetallicSmoothness.png"), srgb=False)
    return dict(textures=out)


# ==================================================================================================== anim
FPS, LOOP = 30, 120
def _blink(f, at, dur=7):
    t = (f - at) / float(dur)
    if t < 0 or t > 1: return 0.0
    return math.sin(math.pi * 0.5 * t / 0.4) if t < 0.4 else math.cos(math.pi * 0.5 * (t - 0.4) / 0.6)

def _act(name):
    a = bpy.data.actions.get(name)
    if a: bpy.data.actions.remove(a)
    a = bpy.data.actions.new(name); a.use_fake_user = True; return a

def _key_clip(arm, name, frames, blinks=(), looks=(), cyclic=True):
    act = _act(name); ad = arm.animation_data_create(); ad.action = act
    if ad.action_slot is None and len(act.slots): ad.action_slot = act.slots[0]
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0)
    lids = json.loads(arm["lid_close"])
    eye = arm.pose.bones["Eye"]
    for f in range(frames + 1):
        b = max([_blink(f, t) for t in blinks] + [0.0])
        for bn, a in lids:
            pb = arm.pose.bones[bn]; M = arm.data.bones[bn].matrix_local.to_3x3()
            axis = (M.inverted() @ Vector((1, 0, 0))).normalized()
            pb.rotation_quaternion = Quaternion(axis, a * b)
            pb.keyframe_insert('rotation_quaternion', frame=f + 1, group=bn)
        if looks:
            # piecewise saccades: (frame, yaw deg (+ = character's left), pitch deg (+ = up))
            k = max(i for i, l in enumerate(looks) if l[0] <= f)
            f0, y0, p0 = looks[k]; f1, y1, p1 = looks[(k + 1) % len(looks)] if k + 1 < len(looks) else (frames, looks[0][1], looks[0][2])
            tt = min(1.0, (f - f0) / 4.0); tt = tt * tt * (3 - 2 * tt)
            py, pp = looks[k - 1][1:] if k > 0 else looks[-1][1:]
            yaw = math.radians(py + (y0 - py) * tt); pit = math.radians(pp + (p0 - pp) * tt)
            M = arm.data.bones["Eye"].matrix_local.to_3x3(); Mi = M.inverted()
            q = Quaternion((Mi @ Vector((0, 0, 1))).normalized(), -yaw) @ Quaternion((Mi @ Vector((1, 0, 0))).normalized(), pit)
            eye.rotation_quaternion = q
            eye.keyframe_insert('rotation_quaternion', frame=f + 1, group="Eye")
    act.use_frame_range = True; act.frame_start, act.frame_end = 1, frames + 1; act.use_cyclic = cyclic
    for pb in arm.pose.bones: pb.rotation_quaternion = (1, 0, 0, 0)
    return act

def step_anim():
    arm = bpy.data.objects[N]
    looks = [(0, 0, 0), (18, 12, 3), (40, 12, 3), (46, -10, -4), (70, -10, -4), (76, 0, 8), (95, 0, 8), (101, 0, 0)]
    _key_clip(arm, N + "_Blink", 10, blinks=(1,), cyclic=False)
    _key_clip(arm, N + "_LookAround", LOOP, looks=looks)
    act = _key_clip(arm, N + "_RaceIdle", LOOP, blinks=(34, 97), looks=looks)
    arm.animation_data.action = act
    sc = bpy.context.scene; sc.render.fps = FPS; sc.frame_start, sc.frame_end = 1, LOOP; sc.frame_set(1)
    return dict(clips=[N + "_Blink", N + "_LookAround", N + "_RaceIdle"])


# ==================================================================================================== preview line-up
def _preview_mat(L):
    name = "M_F1%s" % L["name"]
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bs = nt.nodes.new('ShaderNodeBsdfPrincipled')
    tx = nt.nodes.new('ShaderNodeTexImage')
    p = os.path.join(EXPORT_DIR, "Textures", "F1%s_BaseColor.png" % L["name"])
    img = bpy.data.images.load(p, check_existing=True); img.reload(); tx.image = img
    nt.links.new(tx.outputs[0], bs.inputs['Base Color'])
    bs.inputs['Roughness'].default_value = 0.35
    # a little self-light so the preview reads like the game's bright HeroTone shading
    nt.links.new(tx.outputs[0], bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value = 0.25
    nt.links.new(bs.outputs[0], out.inputs[0])
    return m

def step_show():
    body = bpy.data.objects[N + "_Body"]
    mats = [_preview_mat(L) for L in LIVERIES]
    body.data.materials.clear(); body.data.materials.append(mats[0])
    c = coll(COLL + "_Liveries")
    for o in list(c.objects): bpy.data.objects.remove(o, do_unlink=True)
    for i, (L, m) in enumerate(zip(LIVERIES, mats)):
        if i == 0: continue
        o = bpy.data.objects.new("F1%s_Preview" % L["name"], body.data); c.objects.link(o)
        o.location = (1.6 * i, 0, 0)
        o.material_slots[0].link = 'OBJECT'; o.material_slots[0].material = m
    return dict(liveries=[L["name"] for L in LIVERIES])


# ==================================================================================================== export
def step_export():
    arm = bpy.data.objects[N]; body = bpy.data.objects[N + "_Body"]
    sc = bpy.context.scene
    act0 = arm.animation_data.action if arm.animation_data else None
    if arm.animation_data: arm.animation_data.action = None
    for pb in arm.pose.bones: pb.rotation_quaternion = (1, 0, 0, 0)
    activate(arm); body.select_set(True)
    fbx = os.path.join(EXPORT_DIR, "f1racer.fbx")
    os.makedirs(EXPORT_DIR, exist_ok=True)
    try:
        bpy.ops.export_scene.fbx(
            filepath=fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
            apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', use_space_transform=True,
            use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=False, use_triangles=True,
            add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
            use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
            bake_anim_step=1.0, bake_anim_simplify_factor=0.0, path_mode='STRIP', embed_textures=False)
    finally:
        if arm.animation_data: arm.animation_data.action = act0
        sc.frame_set(1)
    info = dict(name=N, fbx="f1racer.fbx", tris=sum(len(p.vertices) - 2 for p in body.data.polygons),
                verts=len(body.data.vertices), bones=len(arm.data.bones), fps=FPS,
                clips=[N + "_Blink", N + "_LookAround", N + "_RaceIdle"], blendshapes=[],
                lid_bones=["Lid_Lower", "Lid_Upper"], eye_bones=["Eye"], eye_look_max_deg=[LOOK_MAX],
                liveries=[L["name"] for L in LIVERIES],
                textures=dict(albedo=["Textures/F1%s_BaseColor.png" % L["name"] for L in LIVERIES],
                              normal="Textures/F1Racer_Normal.png", metallic_smoothness="Textures/F1Racer_MetallicSmoothness.png"),
                notes="Box body is 1 unit wide, centred in x/y, floor at -0.5 (wings and halo stick out of the 1x1x1 cube). "
                      "Faces Unity +Z. One mesh for every livery: only the BaseColor changes. Eye bone = look, "
                      "Lid_Upper / Lid_Lower slerp rest (open) -> *_Closed. Source: BlenderFileCharacterTuner.blend "
                      "(project root, never in Assets), script .claude/skills/blender-character-tuner/scripts/f1_racers.py.")
    with open(os.path.join(EXPORT_DIR, "f1racer_info.json"), "w") as fh: json.dump(info, fh, indent=2)
    return dict(fbx=fbx, kb=round(os.path.getsize(fbx) / 1024), tris=info["tris"])


STEPS = ("prep", "maps", "eye", "rig", "tex", "anim", "show", "export")
def run(which="all"):
    names = STEPS if which == "all" else tuple(which.split(","))
    res = {}
    for s in names:
        res[s] = globals()["step_" + s]()
    return res
