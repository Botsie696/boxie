"""
F1 team cars for Bloop (2026-12-04): the two Tripo F1 cubes kept AS THEY ARE (shape, colours, stripes, carbon, numbers),
with only the real sponsor logos painted out, the triangles optimised and our eyeball + lids in place of the painted lens.
  Midnight = Source_F1Navy_60k  (navy / red / yellow car)
  Rosso    = Source_F1Red_45k   (red car, white / yellow stripes)
Reuses every step of f1_racers.py (prep, maps, eye, rig, anim) in its own namespace per car; only the texture step
(logo scrub instead of a new livery) and the export names differ.

Run from the command line (works while the tuner file is open elsewhere; the tuner file is only READ):
  blender -b BlenderFileCharacterTuner.blend --python f1_teams.py -- [Midnight|Rosso|all]
Writes Assets/Characters/BoxyCharacters/F1Racers/Teams/<name>.fbx + textures, and saves the work file F1TeamCars.blend in
the project root (never Assets).
"""
import bpy, os, sys, math, json
import numpy as np
from mathutils import Vector

ROOT = r"C:\Users\Harshil\My project (1)"
HERE = os.path.dirname(os.path.abspath(__file__))
RACERS = os.path.join(HERE, "f1_racers.py")
OUT = os.path.join(ROOT, r"Assets\Characters\BoxyCharacters\F1Racers\Teams")

CARS = {
    "Midnight": dict(
        src="Source_F1Navy_60k",
        img={"base": "raceCarRedBul_basecolor.jpg", "normal": "raceCarRedBul_normal.jpg",
             "metal": "raceCarRedBul_metallic.jpg", "rough": "raceCarRedBul_roughness.jpg"},
        # lens measured on the source (lens.py): centre x +0.011 / z +0.016 vs the red car, plane 7 mm further out, ~10 % smaller
        eye_x=0.0154, eye_z=0.244, lens_y=-0.325, aperture=0.118,
        side_cut=0.155,                 # source z: above this the sidepods carry logos (bull, sun, Mobil, Honda); below = stripes
        livery=dict(name="Midnight", primary="1E2650", secondary="E3122C", accent="FFC21A", dark="0E1224", top="1E2650",
                    iris=("B45309", "FCD34D"), emblem="none", grad=None),
        blue_is_logo=False, frontwing_red_is_logo=True, rearwing_white_is_logo=True, swoosh=True),
    "Rosso": dict(
        src="Source_F1Red_45k",
        img={"base": "racing_car_3d_model_basecolor.jpg", "normal": "racing_car_3d_model_normal.jpg",
             "metal": "racing_car_3d_model_metallic.jpg", "rough": "racing_car_3d_model_roughness.jpg"},
        eye_x=0.0154, eye_z=0.228, lens_y=-0.318, aperture=0.14,
        side_cut=0.19,                  # above: Shell, Pirelli, number badge; below: the white / yellow stripes
        livery=dict(name="Rosso", primary="D7141A", secondary="FFFFFF", accent="FFD21F", dark="1A0E10", top="D7141A",
                    iris=("C2410C", "FFB22E"), emblem="none", grad=None),
        blue_is_logo=True, frontwing_red_is_logo=False, rearwing_white_is_logo=False, swoosh=False),
}
TARGET_TRIS = 14000      # optimised, but more than the 9k racers: these keep their original detail
TEX = 1024


def car_ns(name):
    """f1_racers.py loaded into its own namespace, re-pointed at this car (globals of its functions = this dict)."""
    car = CARS[name]
    ns = {"__name__": "f1_racers_" + name}
    exec(compile(open(RACERS, encoding="utf-8").read(), RACERS, "exec"), ns)
    ns.update(SRC=car["src"], SRC_IMG=car["img"], N="F1" + name, COLL="F1" + name, TARGET_TRIS=TARGET_TRIS, TEX=TEX,
              EXPORT_DIR=OUT, LIVERIES=[car["livery"]])
    S = ns["S"]; OFF = ns["OFF"]
    EYE_C = Vector((car["eye_x"], 0.0, car["eye_z"] * S - 0.5))
    APERTURE = car["aperture"] * S
    LENS_Y = (car["lens_y"] - OFF.y) * S
    PROUD = 0.052 * S * car["aperture"] / 0.14
    EYE_R = (APERTURE ** 2 + PROUD ** 2) / (2 * PROUD)
    EYE_C.y = LENS_Y - PROUD + EYE_R
    ns.update(EYE_C=EYE_C, APERTURE=APERTURE, LENS_Y=LENS_Y, PROUD=PROUD, EYE_R=EYE_R, LID_R=EYE_R + 0.022)
    return ns


# ==================================================================================================== logo scrub
def _dilate_mask(m, n):
    out = m.copy()
    for _ in range(n):
        o = out.copy()
        o[1:] |= out[:-1]; o[:-1] |= out[1:]; o[:, 1:] |= out[:, :-1]; o[:, :-1] |= out[:, 1:]
        out = o
    return out

def _hsv(C):
    mx = C.max(-1); mn = C.min(-1); d = mx - mn + 1e-5
    r, g, b = C[..., 0], C[..., 1], C[..., 2]
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) / 6.0
    return h, (mx - mn) / (mx + 1e-4), mx

def scrub(ns, car, P, Nm, cov, C):
    """Original colours everywhere; logo areas repainted in the surrounding livery colour (shaded by the surface)."""
    S = ns["S"]
    zc = lambda z_src: z_src * S - 0.5            # source z -> normalised z
    x, y, z = P[..., 0], P[..., 1], P[..., 2]
    nx, nz = Nm[..., 0], Nm[..., 2]
    h, s, v = _hsv(C)
    navy_like = (h > 0.55) & (h < 0.78) & (v < 0.5) & (s > 0.2)
    red_like = ((h < 0.035) | (h > 0.965)) & (s > 0.55) & (v > 0.35)
    base_like = navy_like if car["src"].endswith("Navy_60k") else red_like
    light = (v > 0.6) & (s < 0.35)                 # white lettering
    painted = (s > 0.35) & (v > 0.3)               # coloured logo parts (bull, sun, shell, badges)
    blue = (h > 0.52) & (h < 0.72) & (s > 0.45) & (v > 0.35)

    body = cov & (np.abs(x) < 0.56) & (y > -0.66) & (y < 0.5)
    side = body & (np.abs(nx) > 0.55) & (np.abs(x) > 0.38) & (z < 0.47)
    top = body & (nz > 0.55) & (z > 0.3)
    logo = np.zeros_like(cov)
    # sidepods: everything above the stripe band
    logo |= side & (z > zc(car["side_cut"]))
    # engine cover / airbox / nose top: coloured + white marks in the middle strip
    logo |= top & (np.abs(x) < 0.3) & (painted | light) & ~base_like
    logo |= cov & (z > 0.47) & (np.abs(x) < 0.25) & (y > -0.5) & (y < 0.45) & (painted | light) & ~base_like
    if car["blue_is_logo"]:
        logo |= cov & blue
        logo |= side & light                       # Pirelli-style white text left on the sides
    if car["rearwing_white_is_logo"]:
        wing = cov & (y > 0.4) & (z > 0.45)
        yellow = (h > 0.09) & (h < 0.19) & (s > 0.45) & (v > 0.45)
        logo |= wing & ~yellow                    # the whole wing surface (lettering in several greys), yellow edges kept
        # this livery has no white paint at all: any white above the floor is lettering
        r_eye = np.hypot(x - ns["EYE_C"].x, z - ns["EYE_C"].z)
        logo |= cov & light & (z > -0.3) & (r_eye > 0.42)
    if car["frontwing_red_is_logo"]:
        fw = cov & (z < -0.28) & (y < -0.6) & (np.abs(x) > 0.09)
        logo |= fw & red_like
        logo |= fw & light
    logo = _dilate_mask(logo, 2) & cov

    def med(mask, fallback):
        m = mask & base_like
        return np.median(C[m], 0) if m.sum() > 50 else fallback
    fb = ns["hexc"](car["livery"]["primary"])
    base_side, base_top = med(side, fb), med(top, fb)
    wing_dark = np.median(C[cov & (v < 0.3)], 0) if (cov & (v < 0.3)).sum() > 50 else ns["hexc"](car["livery"]["dark"])

    out = C.copy()
    shade = (0.92 + 0.12 * np.clip(nz, -1, 1) + 0.06 * ns["sstep"](-0.4, 0.4, z))[..., None]
    fill = np.where((np.abs(nx) > 0.55)[..., None], base_side, base_top) * shade
    if car["frontwing_red_is_logo"]:
        fw_m = (z < -0.28)[..., None]
        fill = np.where(fw_m, wing_dark, fill)
    if car["rearwing_white_is_logo"]:
        rw_m = ((y > 0.45) & (z > 0.5))[..., None]
        fill = np.where(rw_m, base_top * 0.9, fill)
    out[logo] = fill[logo]
    if car.get("swoosh"):
        # our own lines on the sidepods where the logos were: a red band with yellow pinstripes rising to the tail
        hexc, sstep = ns["hexc"], ns["sstep"]
        w = 0.008
        u = y; vv = z
        sw0 = zc(car["side_cut"]) + 0.07 + 0.22 * np.clip(u + 0.55, 0, 1.1)
        sw1 = sw0 + 0.075
        band = sstep(sw0 - w, sw0 + w, vv) * (1 - sstep(sw1 - w, sw1 + w, vv))
        pin = sstep(sw1 + 0.02 - w, sw1 + 0.02 + w, vv) * (1 - sstep(sw1 + 0.036 - w, sw1 + 0.036 + w, vv))
        pin2 = sstep(sw0 - 0.036 - w, sw0 - 0.036 + w, vv) * (1 - sstep(sw0 - 0.02 - w, sw0 - 0.02 + w, vv))
        fade = sstep(-0.62, -0.5, u) * (1 - sstep(0.36, 0.46, u))
        sm = (side & logo).astype(np.float32)
        red, yel = hexc(car["livery"]["secondary"]), hexc(car["livery"]["accent"])
        for col, m in ((red, band), (yel, pin + pin2)):
            k = np.clip(m * fade * sm, 0, 1)[..., None]
            out = out * (1 - k) + (col * shade) * k
    return np.clip(out, 0, 1), logo


def step_tex_team(ns, car):
    P = ns["img_np"](bpy.data.images["_PosMap"])[..., :3]
    Nm = ns["img_np"](bpy.data.images["_NrmMap"])[..., :3]
    cov = ns["img_np"](bpy.data.images["_CovMap"])[..., 0] > 0.5
    C = ns["resize"](ns["img_np"](bpy.data.images[car["img"]["base"]])[..., :3], TEX, TEX)
    L = car["livery"]; name = L["name"]
    body, logo = scrub(ns, car, P, Nm, cov, C)
    n = int(logo.sum())
    body = ns["dilate"](body, cov, 8)
    a = ns["squeeze_u"](body, TEX)
    AU = ns["ATLAS_U"]
    x0 = int(round(TEX * AU)); wcol = TEX - x0
    a[:, x0:] = ns["hexc"](L["primary"])
    e = ns["resize"](ns["_paint_eye"](L, 512), wcol, int(TEX * 0.2))
    a[int(TEX * 0.8):int(TEX * 0.8) + e.shape[0], x0:] = e[:TEX - int(TEX * 0.8)]
    l = ns["resize"](ns["_paint_lid"](L, 512), wcol, int(TEX * 0.2))
    a[int(TEX * 0.58):int(TEX * 0.58) + l.shape[0], x0:] = l
    tdir = os.path.join(OUT, "Textures"); os.makedirs(tdir, exist_ok=True)
    ns["save_png"](a, os.path.join(tdir, "F1%s_BaseColor.png" % name))
    TS = 512
    nsrc = ns["img_np"](bpy.data.images[car["img"]["normal"]])[..., :3]
    nfull = ns["resize"](nsrc, TEX, TEX)
    nfull[_dilate_mask(logo, 3)] = (0.5, 0.5, 1.0)     # the source normal map has the logos embossed: flatten them too
    nb = ns["resize"](ns["squeeze_u"](ns["resize"](nfull, TS * 2, TS * 2), TS * 2), TS, TS)
    xs = int(round(TS * AU)); nb[:, xs:] = (0.5, 0.5, 1.0)
    ns["save_png"](nb, os.path.join(tdir, "F1%s_Normal.png" % name), srgb=False)
    met = ns["img_np"](bpy.data.images[car["img"]["metal"]])[..., :1]
    rou = ns["img_np"](bpy.data.images[car["img"]["rough"]])[..., :1]
    ms = np.concatenate([met, np.zeros_like(met), np.zeros_like(met), 1 - rou], -1)
    ms = ns["resize"](ns["squeeze_u"](ns["resize"](ms, TS * 2, TS * 2), TS * 2), TS, TS)
    ms[:, xs:] = (0.0, 0, 0, 0.55)
    ms[int(TS * 0.8):, xs:] = (0.0, 0, 0, 0.92)
    ns["save_png"](ms, os.path.join(tdir, "F1%s_MetallicSmoothness.png" % name), srgb=False)
    return dict(logo_texels=n)


def step_export_team(ns, name):
    N = ns["N"]; arm = bpy.data.objects[N]; body = bpy.data.objects[N + "_Body"]
    if arm.animation_data: arm.animation_data.action = None
    for pb in arm.pose.bones: pb.rotation_quaternion = (1, 0, 0, 0)
    bpy.ops.object.select_all(action='DESELECT')
    ns["activate"](arm); body.select_set(True)
    os.makedirs(OUT, exist_ok=True)
    fbx = os.path.join(OUT, "f1%s.fbx" % name.lower())
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', use_space_transform=True,
        use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=False, use_triangles=True,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
        use_armature_deform_only=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    info = dict(name=N, fbx=os.path.basename(fbx), tris=tris, verts=len(body.data.vertices), bones=len(arm.data.bones),
                eye_center=list(ns["EYE_C"]), eye_r=ns["EYE_R"],
                notes="Source Tripo car kept as is (logos painted out); our eyeball + lids; script f1_teams.py.")
    with open(os.path.join(OUT, "f1%s_info.json" % name.lower()), "w") as fh: json.dump(info, fh, indent=2)
    return dict(fbx=fbx, tris=tris)


def preview(names):
    """Workbench renders (front / side / top / 3-4) of the built cars with their new textures -> scratch PNGs."""
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'FLAT'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = sc.render.resolution_y = 512
    cam = bpy.data.objects.get("TeamCam") or bpy.data.objects.new("TeamCam", bpy.data.cameras.new("TeamCam"))
    if cam.name not in sc.collection.objects: sc.collection.objects.link(cam)
    sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.0
    for o in sc.objects: o.hide_render = True
    paths = []
    for name in names:
        N = "F1" + name; body = bpy.data.objects[N + "_Body"]; body.hide_render = False
        m = bpy.data.materials.get("M_" + N) or bpy.data.materials.new("M_" + N)
        m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
        out = nt.nodes.new('ShaderNodeOutputMaterial'); bs = nt.nodes.new('ShaderNodeBsdfPrincipled'); tx = nt.nodes.new('ShaderNodeTexImage')
        img = bpy.data.images.load(os.path.join(OUT, "Textures", "F1%s_BaseColor.png" % name), check_existing=True); img.reload()
        tx.image = img; nt.links.new(tx.outputs[0], bs.inputs['Base Color']); nt.links.new(bs.outputs[0], out.inputs[0])
        body.data.materials.clear(); body.data.materials.append(m)
        for vn, d in (("front", Vector((0, -1, 0))), ("side", Vector((1, 0, 0))), ("top", Vector((0, 0, 1))), ("q", Vector((0.7, -0.7, 0.45)).normalized())):
            cam.location = d * 4
            cam.rotation_euler = (-cam.location).to_track_quat('-Z', 'Y').to_euler()
            p = os.path.join(SCRATCH, "%s_%s.png" % (N, vn)); sc.render.filepath = p
            bpy.ops.render.render(write_still=True); paths.append(p)
        body.hide_render = True
    return paths


SCRATCH = os.environ.get("TEAM_SCRATCH", OUT)

def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    which = args[0] if args else "all"
    names = list(CARS) if which == "all" else [which]
    # background mode: make sure every collection is in the view layer (step_prep hides the source)
    def unexclude(lc):
        lc.exclude = False
        for ch in lc.children: unexclude(ch)
    unexclude(bpy.context.view_layer.layer_collection)
    log = {}
    for name in names:
        car = CARS[name]; ns = car_ns(name)
        r = {}
        for st in ("prep", "maps", "eye", "rig"):
            r[st] = ns["step_" + st]()
        r["tex"] = step_tex_team(ns, car)
        r["anim"] = ns["step_anim"]()
        r["export"] = step_export_team(ns, name)
        log[name] = r
        print("TEAMCAR", name, json.dumps({k: (v if k in ("tex", "export") else "ok") for k, v in r.items()}))
    print("TEAMPREVIEW", preview(names))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "F1TeamCars.blend"), copy=True)
    print("TEAMSAVED", os.path.join(ROOT, "F1TeamCars.blend"))

main()
