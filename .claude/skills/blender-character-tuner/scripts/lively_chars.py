"""
The Lively roster (exec after lively_kit.py). One function per character; CHARS holds the order / display slot.
Every character: one eye on an EyeSwivel, bright saturated palette, Hair_ chains for anything that should move.
"""

def _rng(seed):
    return random.Random(seed)


# ----------------------------------------------------------------------------------------------------------- Frizz
def build_frizz():
    """hot-pink fluffball under a towering cotton-candy afro; the eye rolls round its round body to find you."""
    c = Char("Frizz", iris=("0F9D8A", "7CFFE4"), pupil="round")
    PINK, LILAC, BABY, CANDY = "FF3FA4", "C79BFF", "8FD8FF", "FF9AD5"
    c.add(rounded_box((0.96, 0.92, 0.9), 0.36, 6), PINK, name="Body")
    # cheeks / tummy patch
    bm = sphere(0.3, 16, 10, (1.0, 0.35, 0.8)); bm_xform(bm, Matrix.Translation((0, -0.39, -0.22)))
    c.add(bm, "FFC2E3", name="Tummy")
    # sneakers
    for sx in (-1, 1):
        bm = rounded_box((0.26, 0.36, 0.16), 0.07, 3); bm_xform(bm, Matrix.Translation((0.25 * sx, -0.08, -0.47)))
        c.add(bm, "FFE14D", name="Shoe")
        bm = rounded_box((0.27, 0.12, 0.05), 0.02, 2); bm_xform(bm, Matrix.Translation((0.25 * sx, -0.25, -0.53)))
        c.add(bm, "FFFFFF", name="Sole")
    # afro: lumps in chains (each chain sways as one lock of fluff)
    R = _rng(3); cols = [CANDY, LILAC, BABY, CANDY, "FFB8E6"]
    nch = 10
    for k in range(nch):
        a = TAU * k / nch + 0.2
        root = Vector((0.33 * math.cos(a), 0.30 * math.sin(a) + 0.04, 0.36))
        tip = Vector((0.62 * math.cos(a), 0.55 * math.sin(a) + 0.08, 0.92 + 0.12 * R.random()))
        mid = root.lerp(tip, 0.5) + Vector((0.12 * math.cos(a), 0.12 * math.sin(a), 0.05))
        pts = polyline(root, mid, tip, n=4)
        names = c.chain(pts)
        for j, p in enumerate(pts[1:]):
            t = (j + 1) / (len(pts) - 1)
            r = 0.17 + 0.06 * R.random() - 0.03 * t
            off = Vector((R.uniform(-1, 1), R.uniform(-1, 1), R.uniform(-0.6, 0.8))) * 0.05
            bm = sphere(r, 12, 8); bm_xform(bm, Matrix.Translation(p + off))
            c.add(bm, cols[(k + j) % len(cols)], chain=names, ts=t, name="Fluff", smooth=0.3)
    # crown puff that fills the middle
    bm = sphere(0.36, 18, 12); bm_xform(bm, Matrix.Translation((0, 0.06, 0.62)) @ Matrix.Diagonal((1.3, 1.2, 0.85, 1)))
    c.add(bm, CANDY, name="Crown", smooth=0.3)
    # frizz flyaways: thin springy curls poking out
    for k in range(8):
        a = TAU * k / 8 + 0.5
        root = Vector((0.45 * math.cos(a), 0.42 * math.sin(a) + 0.05, 0.75))
        tip = root + Vector((0.42 * math.cos(a), 0.42 * math.sin(a), 0.3 + 0.1 * (k % 3)))
        pts = helix(polyline(root, root.lerp(tip, 0.5) + Vector((0, 0, 0.08)), tip, n=16), 0.035, 3.5, k)
        names = c.chain(pts)
        bm, ts = tube(pts, [0.022 * (1 - 0.5 * i / 15) for i in range(16)], sides=5)
        c.add(bm, LILAC if k % 2 else BABY, chain=names, ts=ts, name="Curl", smooth=0.3)
    c.eye(center=(0, -0.43, 0.02), R=0.27, pivot=(0, 0, 0.0), lid_col=PINK, look=(14, 10, 14))
    c.meta.update(swivel=dict(yaw=140, up=25, down=10, share=1.0))
    return c


def _orient(n):
    """4x4 rotation taking +Z to direction n."""
    return Vector(n).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()


def _spot(c, at, normal, r, col, flat=0.3, bone="Head", name="Spot", smooth=0.5):
    bm = sphere(r, 12, 7, (1, 1, flat)); bm_xform(bm, Matrix.Translation(at) @ _orient(normal))
    c.add(bm, col, bone=bone, name=name, smooth=smooth, grad=False)


# ----------------------------------------------------------------------------------------------------------- Peeka
def build_peeka():
    """a yellow mini-submarine; its one eye rides the periscope and spins round to keep you in sight. Propeller, flag."""
    c = Char("Peeka", iris=("1D4ED8", "7DD3FC"), pupil="round")
    Y, YD, OR, GL, SL = "FFD21F", "FFB000", "FF7A1A", "7FF0FF", "4B5A78"
    c.add(rounded_box((0.94, 1.0, 0.8), 0.36, 6), Y, name="Hull", smooth=0.6)
    for sx in (-1, 1):
        for y in (-0.2, 0.2):
            bm = torus(0.12, 0.035, 20, 6); bm_xform(bm, Matrix.Translation((0.47 * sx, y, -0.05)) @ Matrix.Rotation(math.radians(90), 4, 'Y'))
            c.add(bm, OR, name="Porthole", smooth=0.6)
            _spot(c, (0.465 * sx, y, -0.05), (sx, 0, 0), 0.105, GL, 0.25, name="Glass", smooth=0.95)
    # front window + rivets
    bm = torus(0.15, 0.04, 22, 6); bm_xform(bm, Matrix.Translation((0, -0.5, -0.08)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    c.add(bm, OR, name="FrontRim", smooth=0.6)
    _spot(c, (0, -0.495, -0.08), (0, -1, 0), 0.13, GL, 0.25, name="FrontGlass", smooth=0.95)
    for k in range(10):
        a = TAU * k / 10
        _spot(c, (0.24 * math.cos(a), -0.49, -0.08 + 0.24 * math.sin(a)), (0, -1, 0), 0.025, YD, 0.6, name="Rivet")
    # fins
    bm = rounded_box((0.05, 0.3, 0.24), 0.02, 2); bm_xform(bm, Matrix.Translation((0, 0.5, 0.3)) @ Matrix.Rotation(math.radians(-20), 4, 'X'))
    c.add(bm, OR, name="TailFin")
    for sx in (-1, 1):
        bm = rounded_box((0.26, 0.24, 0.05), 0.02, 2); bm_xform(bm, Matrix.Translation((0.5 * sx, 0.38, -0.28)))
        c.add(bm, OR, name="SideFin")
    # propeller (spins on Prop)
    c.bone("Prop", (0, 0.52, -0.1), (0, 0.72, -0.1), "Head")
    bm = cone(0.09, 0.02, 0.16, 12); bm_xform(bm, Matrix.Translation((0, 0.58, -0.1)) @ Matrix.Rotation(math.radians(-90), 4, 'X'))
    c.add(bm, SL, bone="Prop", name="Hub")
    for k in range(3):
        a = TAU * k / 3
        bm = rounded_box((0.1, 0.03, 0.26), 0.012, 2)
        bm_xform(bm, Matrix.Translation((0, 0.58, -0.1)) @ Matrix.Rotation(a, 4, 'Y') @ Matrix.Translation((0, 0, 0.15)) @ Matrix.Rotation(math.radians(25), 4, 'Z'))
        c.add(bm, OR, bone="Prop", name="Blade")
    # conning tower + flag
    bm = rounded_box((0.42, 0.5, 0.26), 0.11, 3); bm_xform(bm, Matrix.Translation((0, 0.08, 0.42)))
    c.add(bm, YD, name="Tower")
    bm, _ = tube([(0.12, 0.26, 0.5), (0.12, 0.26, 0.9)], [0.015, 0.012], 6, tip=False); c.add(bm, SL, name="Pole")
    names = c.chain([(0.12, 0.27, 0.84), (0.12, 0.42, 0.84), (0.12, 0.58, 0.83)])
    bm = bmesh.new(); rows = []
    for i in range(7):
        t = i / 6; y = 0.27 + 0.32 * t; h = 0.13 * (1 - 0.35 * t)
        rows.append([bm.verts.new((0.12, y, 0.84 + h / 2)), bm.verts.new((0.12, y, 0.84 - h / 2))])
    for i in range(6):
        bm.faces.new((rows[i][0], rows[i + 1][0], rows[i + 1][1], rows[i][1]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.015)
    ts = [min(1.0, max(0.0, (v.co.y - 0.27) / 0.32)) for v in bm.verts]
    c.add(bm, "FF3B6B", chain=names, ts=ts, name="Flag", smooth=0.3)
    # periscope: tube + head turn with the eye
    bm, _ = tube([(0, 0.06, 0.5), (0, 0.06, 0.88)], [0.065, 0.065], 10, tip=False)
    c.add(bm, SL, bone="EyeSwivel", name="Scope", smooth=0.7)
    bm = rounded_box((0.38, 0.4, 0.36), 0.15, 3); bm_xform(bm, Matrix.Translation((0, 0.02, 0.94)))
    c.add(bm, OR, bone="EyeSwivel", name="ScopeHead")
    bm = torus(0.18, 0.035, 24, 6); bm_xform(bm, Matrix.Translation((0, -0.18, 0.94)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    c.add(bm, Y, bone="EyeSwivel", name="ScopeRim")
    c.eye(center=(0, -0.15, 0.94), R=0.17, pivot=(0, 0.06, 0.6), lid_col=OR, look=(12, 8, 10))
    c.meta.update(swivel=dict(yaw=180, up=0, down=0, share=1.0), spin="Prop")
    return c


# ----------------------------------------------------------------------------------------------------------- Glim
def build_glim():
    """a grinning deep-sea anglerfish in electric purple; a glowing lure bobs on its stalk, fins flap in the wind."""
    c = Char("Glim", iris=("B45309", "FDE047"), pupil="slit")
    P, PL, PK, DK, GLOW = "7B4DFF", "B9A2FF", "FF4FA3", "2A0F4D", "FFF06A"
    c.add(rounded_box((0.98, 0.96, 0.92), 0.4, 6), P, name="Body", smooth=0.55)
    bm = sphere(0.5, 18, 10, (0.85, 0.55, 0.45)); bm_xform(bm, Matrix.Translation((0, -0.12, -0.3)))
    c.add(bm, PL, name="Belly")
    # mouth + teeth
    bm = sphere(0.5, 22, 10, (0.72, 0.14, 0.24)); bm_xform(bm, Matrix.Translation((0, -0.43, -0.2)))
    c.add(bm, DK, name="Mouth", grad=False)
    for k in range(7):
        x = -0.3 + 0.1 * k
        bm = cone(0.04, 0.0, 0.1, 6); bm_xform(bm, Matrix.Translation((x, -0.5, -0.12 - 0.02 * (1 - abs(x) / 0.3))) @ Matrix.Rotation(math.pi, 4, 'X'))
        c.add(bm, "FFFFFF", name="Tooth", grad=False)
    for k in range(6):
        x = -0.25 + 0.1 * k
        bm = cone(0.035, 0.0, 0.08, 6); bm_xform(bm, Matrix.Translation((x, -0.49, -0.29)))
        c.add(bm, "FFFFFF", name="Tooth", grad=False)
    # spots
    R = _rng(5)
    for k in range(9):
        a = R.uniform(0.3, 2.8); z = R.uniform(0.0, 0.45)
        x, y = 0.49 * math.cos(a), 0.49 * math.sin(a)
        _spot(c, (x * (1 if k % 2 else -1), y, z), (x * (1 if k % 2 else -1), y, 0.3), 0.05 + 0.02 * R.random(), PL, 0.3)
    # lure on a bendy stalk (a chain: sways, droops with gravity)
    pts = polyline((0, -0.12, 0.44), (0, -0.2, 0.82), (0, -0.52, 0.92), (0, -0.7, 0.78), n=14)
    names = c.chain(pts)
    bm, ts = tube(pts, [0.035 - 0.015 * i / 13 for i in range(14)], 7, tip=False)
    c.add(bm, "4B2A99", chain=names, ts=ts, name="Stalk")
    bm = sphere(0.085, 14, 9); bm_xform(bm, Matrix.Translation(pts[-1] + Vector((0, 0, -0.06))))
    c.add(bm, GLOW, chain=names, ts=1.0, name="Bulb", smooth=0.9)
    # fins: side fins + tail + dorsal, each a little chain so they flap
    for sx in (-1, 1):
        pts = [Vector((0.48 * sx, 0.05, -0.02)), Vector((0.66 * sx, 0.18, 0.02)), Vector((0.8 * sx, 0.3, 0.06))]
        names = c.chain(pts)
        bm = leaf(0.36, 0.13, 6); bm_xform(bm, Matrix.Translation(pts[0]) @ Matrix.Rotation(math.radians(-60 * sx), 4, 'Z'))
        ts = [min(1.0, (Vector(v.co) - pts[0]).length / 0.36) for v in bm.verts]
        c.add(bm, PK, chain=names, ts=ts, name="Fin", smooth=0.3)
    pts = [Vector((0, 0.48, 0.02)), Vector((0, 0.66, 0.06)), Vector((0, 0.84, 0.1))]
    names = c.chain(pts)
    bm = leaf(0.4, 0.2, 6); bm_xform(bm, Matrix.Translation(pts[0]) @ Matrix.Rotation(math.radians(90), 4, 'Y'))
    ts = [min(1.0, (Vector(v.co) - pts[0]).length / 0.4) for v in bm.verts]
    c.add(bm, PK, chain=names, ts=ts, name="Tail", smooth=0.3)
    for k, y in enumerate((0.05, 0.22)):
        bm = cone(0.06, 0.0, 0.16, 6); bm_xform(bm, Matrix.Translation((0, y, 0.52)) @ Matrix.Rotation(math.radians(20), 4, 'X'))
        c.add(bm, PK, name="Spine")
    c.eye(center=(0, -0.38, 0.17), R=0.25, pivot=(0, -0.24, 0.17), lid_col=P, socket="4B2A99", look=(14, 12, 12))
    c.meta.update(swivel=dict(yaw=70, up=28, down=18, share=1.0))
    return c


# ----------------------------------------------------------------------------------------------------------- Knut
def build_knut():
    """a one-eyed viking: his whole head (horned helmet, bushy brow, big nose, three braided plaits) turns on his red tunic
    to look at you, like an owl; the plaits swing in the wind."""
    c = Char("Knut", iris=("1E6FD9", "8FD3FF"), pupil="round")
    SKIN, RED, STEEL, GOLD, BEARD, HORN = "FFB98F", "E8333A", "C9D6F0", "FFC83A", "FF7A1A", "FFF1D0"
    H = "EyeSwivel"   # the head turns as one with the eye
    bm = rounded_box((0.98, 0.94, 0.44), 0.2, 4); bm_xform(bm, Matrix.Translation((0, 0, -0.28)))
    c.add(bm, RED, name="Tunic")
    bm = rounded_box((1.0, 0.96, 0.08), 0.04, 3); bm_xform(bm, Matrix.Translation((0, 0, -0.36)))
    c.add(bm, "8A4B22", name="Belt")
    bm = rounded_box((0.16, 0.06, 0.12), 0.03, 2); bm_xform(bm, Matrix.Translation((0.25, -0.49, -0.36)))
    c.add(bm, GOLD, name="Buckle", smooth=0.8, metal=0.6)
    bm = rounded_box((0.88, 0.84, 0.64), 0.3, 5); bm_xform(bm, Matrix.Translation((0, 0, 0.16)))
    c.add(bm, SKIN, bone=H, name="Face")
    # helmet
    bm = sphere(0.52, 28, 14, (1.0, 1.0, 0.72))
    for v in bm.verts:
        v.co.z = max(v.co.z, -0.02)
    bm_xform(bm, Matrix.Translation((0, 0.0, 0.32)))
    c.add(bm, STEEL, bone=H, name="Helmet", smooth=0.75, metal=0.5)
    bm = torus(0.48, 0.05, 32, 8); bm_xform(bm, Matrix.Translation((0, 0, 0.32)))
    c.add(bm, GOLD, bone=H, name="Brim", smooth=0.8, metal=0.6)
    for k in range(8):
        a = math.radians(-180 + 45 * k)
        _spot(c, (0.47 * math.cos(a), 0.47 * math.sin(a), 0.39), (math.cos(a), math.sin(a), 0.2), 0.028, GOLD, 0.6, bone=H, name="Rivet")
    for sx in (-1, 1):
        pts = polyline((0.4 * sx, 0, 0.44), (0.62 * sx, -0.02, 0.52), (0.76 * sx, -0.04, 0.72), (0.72 * sx, -0.06, 0.92), n=12)
        bm, _ = tube(pts, [0.1 * (1 - i / 11) ** 0.8 + 0.008 for i in range(12)], 9)
        c.add(bm, HORN, bone=H, name="Horn", smooth=0.6)
    # brow, nose
    pts = polyline((-0.25, -0.47, 0.35), (0, -0.53, 0.39), (0.25, -0.47, 0.35), n=10)
    bm, _ = tube(pts, [0.045 + 0.025 * math.sin(math.pi * i / 9) for i in range(10)], 7, tip=False)
    c.add(bm, BEARD, bone=H, name="Brow", smooth=0.3)
    bm = sphere(0.1, 14, 9, (1.0, 0.9, 0.85)); bm_xform(bm, Matrix.Translation((0, -0.52, -0.04)))
    c.add(bm, "FF8E7A", bone=H, name="Nose", smooth=0.6)
    # beard mass + moustache
    bm = sphere(0.5, 20, 12, (0.82, 0.3, 0.36)); bm_xform(bm, Matrix.Translation((0, -0.38, -0.14)))
    c.add(bm, BEARD, bone=H, name="Beard", smooth=0.3)
    for sx in (-1, 1):
        pts = polyline((0.03 * sx, -0.54, -0.1), (0.2 * sx, -0.56, -0.12), (0.33 * sx, -0.54, -0.04), (0.35 * sx, -0.52, 0.05), n=10)
        bm, _ = tube(pts, [0.055 * (1 - 0.7 * i / 9) for i in range(10)], 7)
        c.add(bm, BEARD, bone=H, name="Stache", smooth=0.3)
    # three plaits (chains under the head): beads + gold ring
    for x in (-0.2, 0.0, 0.2):
        pts = polyline((x, -0.47, -0.2), (x * 1.08, -0.58, -0.36), (x * 1.12, -0.68, -0.5), n=8)
        names = c.chain(pts, parent=H)
        for i, p in enumerate(pts):
            t = i / 7
            bm = sphere(0.07 * (1 - 0.35 * t), 10, 7, (1, 0.8, 1.2)); bm_xform(bm, Matrix.Translation(p))
            c.add(bm, BEARD if i % 2 == 0 else "FF9A3D", chain=names, ts=t, name="Plait", smooth=0.3)
        bm = torus(0.045, 0.016, 14, 5); bm_xform(bm, Matrix.Translation(pts[-2]) @ _orient(pts[-1] - pts[-3]))
        c.add(bm, GOLD, chain=names, ts=0.85, name="Ring", smooth=0.8, metal=0.6)
    c.eye(center=(0, -0.42, 0.14), R=0.2, pivot=(0, 0, 0.0), lid_col=SKIN, socket="E89A70", look=(14, 10, 12))
    c.meta.update(swivel=dict(yaw=150, up=0, down=0, share=1.0))
    return c


# ----------------------------------------------------------------------------------------------------------- Shroom
def build_shroom():
    """a cheeky toadstool: spotted red cap with glowing spore tassels; the eye wanders round its stem."""
    c = Char("Shroom", iris=("15803D", "A3F7B5"), pupil="round")
    STEM, CAP, GILL, VINE, GLOW = "FFF1D6", "FF3B4E", "FFC2C9", "38C95A", "6FFFE9"
    bm = rounded_box((0.9, 0.9, 0.8), 0.4, 6); bm_xform(bm, Matrix.Translation((0, 0, -0.1))); c.add(bm, STEM, name="Stem", smooth=0.4)
    for sx in (-1, 1):
        bm = sphere(0.14, 12, 8, (1, 1.2, 0.6)); bm_xform(bm, Matrix.Translation((0.22 * sx, -0.12, -0.48)))
        c.add(bm, "FFD9A8", name="Foot")
    bm = sphere(0.6, 32, 16, (1.0, 1.0, 0.6))
    for v in bm.verts:
        v.co.z = max(v.co.z, 0.0)
    bm_xform(bm, Matrix.Translation((0, 0, 0.28)))
    c.add(bm, CAP, name="Cap", smooth=0.75)
    bm = cone(0.58, 0.3, 0.07, 32); bm_xform(bm, Matrix.Translation((0, 0, 0.25)))
    c.add(bm, GILL, name="Gills")
    R = _rng(11)
    spots = [(0.0, 0.0, 0.16)] + [(TAU * k / 7 + 0.3, 0.55 + 0.25 * (k % 2), 0.1) for k in range(7)]
    for a, th, r in spots:
        th = th if a else 0.0
        n = Vector((math.sin(th) * math.cos(a), math.sin(th) * math.sin(a), math.cos(th)))
        p = Vector((0, 0, 0.28)) + Vector((n.x * 0.6, n.y * 0.6, n.z * 0.36))
        _spot(c, p, Vector((n.x, n.y, n.z * 1.6)), r if a else 0.13, "FFFFFF", 0.25)
    # glowing spore tassels (chains)
    for k in range(6):
        a = TAU * k / 6 + 0.25
        root = Vector((0.52 * math.cos(a), 0.52 * math.sin(a), 0.26))
        pts = polyline(root, root + Vector((0.04 * math.cos(a), 0.04 * math.sin(a), -0.18)), root + Vector((0.06 * math.cos(a), 0.06 * math.sin(a), -0.34)), n=8)
        names = c.chain(pts)
        bm, ts = tube(pts, [0.02] * 8, 5, tip=False); c.add(bm, VINE, chain=names, ts=ts, name="Vine")
        bm = sphere(0.055, 10, 7); bm_xform(bm, Matrix.Translation(pts[-1] + Vector((0, 0, -0.03))))
        c.add(bm, GLOW, chain=names, ts=1.0, name="Spore", smooth=0.9)
    # sprout on top
    pts = polyline((0.05, 0.05, 0.62), (0.06, 0.06, 0.76), (0.12, 0.04, 0.88), n=6)
    names = c.chain(pts)
    bm, ts = tube(pts, [0.025] * 6, 5); c.add(bm, VINE, chain=names, ts=ts, name="Sprout")
    for sx in (-1, 1):
        bm = leaf(0.18, 0.07, 5, curl=0.03); bm_xform(bm, Matrix.Translation(pts[-1]) @ Matrix.Rotation(math.radians(-70 * sx), 4, 'Z'))
        c.add(bm, "4CD964", chain=names, ts=1.0, name="Leaf", smooth=0.3)
    c.eye(center=(0, -0.42, -0.1), R=0.21, pivot=(0, 0, -0.1), lid_col=STEM, look=(14, 10, 12))
    c.meta.update(swivel=dict(yaw=150, up=15, down=10, share=1.0))
    return c


# ----------------------------------------------------------------------------------------------------------- Inky
def build_inky():
    """a bubbly octopus in a sailor cap; eight curly tentacles whip in the wind, the eye rolls round the dome to you."""
    c = Char("Inky", iris=("D97706", "FDE68A"), pupil="hslit")
    P, PL, TEN, CAP = "8A3FFF", "C49BFF", "A35BFF", "FFFFFF"
    bm = sphere(0.5, 30, 18, (1.0, 1.0, 1.04)); bm_xform(bm, Matrix.Translation((0, 0, 0.05)))
    c.add(bm, P, name="Dome", smooth=0.6)
    R = _rng(21)
    for k in range(9):
        a = R.uniform(0, TAU); th = R.uniform(0.35, 1.3)
        n = Vector((math.sin(th) * math.cos(a), math.sin(th) * math.sin(a), math.cos(th)))
        if n.y < -0.5 and n.z < 0.6: continue
        _spot(c, Vector((0, 0, 0.05)) + n * 0.5, n, 0.05 + 0.03 * R.random(), PL, 0.3)
    for k in range(8):
        a = TAU * k / 8 + TAU / 16
        ca, sa = math.cos(a), math.sin(a)
        pts = polyline((0.3 * ca, 0.3 * sa, -0.3), (0.5 * ca, 0.5 * sa, -0.44), (0.72 * ca, 0.72 * sa, -0.46),
                       (0.86 * ca, 0.86 * sa, -0.34), (0.8 * ca, 0.8 * sa, -0.24), n=14)
        names = c.chain(pts)
        bm, ts = tube(pts, [0.11 * (1 - i / 13) ** 0.9 + 0.012 for i in range(14)], 8)
        c.add(bm, TEN, chain=names, ts=ts, name="Tentacle", smooth=0.55)
        for i in (3, 6, 9):
            p = pts[i]; d = (pts[i + 1] - pts[i - 1]).normalized()
            nrm = d.cross(Vector((-sa, ca, 0))).normalized()
            if nrm.z > 0: nrm = -nrm
            r = 0.11 * (1 - i / 13) ** 0.9
            _spot(c, p + nrm * r * 0.9, nrm, 0.03 * (1 - i / 16), "FFC2E3", 0.5, bone=names[min(2, i * 3 // 14)], name="Sucker")
    # sailor cap
    bm, _ = tube([(0, 0.04, 0.5), (0, 0.04, 0.62)], [0.2, 0.2], 18, tip=False)
    bm_xform(bm, Matrix.Translation((0.12, 0.0, 0.0)) @ Matrix.Rotation(math.radians(-14), 4, 'Y'))
    c.add(bm, CAP, name="Cap", smooth=0.5)
    bm = torus(0.2, 0.03, 20, 6); bm_xform(bm, Matrix.Translation((0.12, 0.04, 0.53)) @ Matrix.Rotation(math.radians(-14), 4, 'Y'))
    c.add(bm, "2B6BFF", name="CapBand")
    c.eye(center=(0, -0.44, 0.12), R=0.25, pivot=(0, 0, 0.12), lid_col=P, look=(14, 10, 12))
    c.meta.update(swivel=dict(yaw=160, up=30, down=5, share=1.0))
    return c


# ----------------------------------------------------------------------------------------------------------- Orbit
def build_orbit():
    """a little astronaut; the eye lives in a space helmet that swivels all the way round. Jetpack, bobbing antenna."""
    c = Char("Orbit", iris=("0891B2", "67E8F9"), pupil="star")
    W, OR, NAVY, GOLD, GR = "F2F6FF", "FF7A1A", "1B2350", "FFC83A", "8A96B8"
    bm = rounded_box((0.92, 0.86, 0.64), 0.24, 5); bm_xform(bm, Matrix.Translation((0, 0, -0.18)))
    c.add(bm, W, name="Suit", smooth=0.5)
    bm = rounded_box((0.42, 0.07, 0.24), 0.04, 2); bm_xform(bm, Matrix.Translation((0, -0.43, -0.16)))
    c.add(bm, OR, name="Panel")
    for k, col in enumerate(("FF3B3B", "39E65A", "3BA0FF")):
        _spot(c, (-0.12 + 0.12 * k, -0.47, -0.13), (0, -1, 0), 0.04, col, 0.6, name="Button", smooth=0.8)
    bm = rounded_box((0.3, 0.05, 0.05), 0.02, 2); bm_xform(bm, Matrix.Translation((0, -0.47, -0.23)))
    c.add(bm, "FFE14D", name="Slot")
    for sx in (-1, 1):
        bm = rounded_box((0.3, 0.36, 0.14), 0.06, 3); bm_xform(bm, Matrix.Translation((0.24 * sx, -0.04, -0.47)))
        c.add(bm, GR, name="Boot")
        bm, _ = tube([(0.18 * sx, 0.47, -0.36), (0.18 * sx, 0.47, 0.04)], [0.12, 0.12], 14, tip=False)
        c.add(bm, OR, name="Tank", smooth=0.6)
        bm = cone(0.07, 0.11, 0.1, 12); bm_xform(bm, Matrix.Translation((0.18 * sx, 0.47, -0.42)))
        c.add(bm, "3A3F55", name="Nozzle")
    bm = torus(0.34, 0.06, 28, 8); bm_xform(bm, Matrix.Translation((0, 0, 0.13)))
    c.add(bm, OR, name="Collar")
    # helmet (turns with the eye)
    bm = sphere(0.44, 30, 18)
    for f in [f for f in bm.faces if f.calc_center_median().normalized().dot(Vector((0, -1, 0))) > math.cos(math.radians(52))]:
        bm.faces.remove(f)
    for v in [v for v in bm.verts if not v.link_faces]:
        bm.verts.remove(v)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.03)
    bm_xform(bm, Matrix.Translation((0, 0, 0.42)))
    c.add(bm, W, bone="EyeSwivel", name="Helmet", smooth=0.85)
    bm = torus(0.44 * math.sin(math.radians(52)), 0.04, 30, 8)
    bm_xform(bm, Matrix.Translation((0, -0.44 * math.cos(math.radians(52)), 0.42)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    c.add(bm, GOLD, bone="EyeSwivel", name="VisorRim", smooth=0.85, metal=0.6)
    bm = sphere(0.38, 24, 14); bm_xform(bm, Matrix.Translation((0, 0.02, 0.42)))
    c.add(bm, NAVY, bone="EyeSwivel", name="Visor", smooth=0.95, grad=False)
    for k in range(5):
        a = R2 = _rng(k).uniform(0, TAU)
        _spot(c, Vector((0, 0.02, 0.42)) + Vector((0.3 * math.cos(a), -0.2, 0.25 * math.sin(a))), (0, -1, 0), 0.012, "FFFFFF", 1.0, bone="EyeSwivel", name="Star")
    # antenna on the helmet (chain under the swivel: turns with it, bobs in the wind)
    pts = polyline((0.14, 0.12, 0.82), (0.2, 0.16, 0.98), (0.26, 0.2, 1.12), n=8)
    names = c.chain(pts, parent="EyeSwivel")
    bm, ts = tube(pts, [0.016] * 8, 5, tip=False); c.add(bm, GR, chain=names, ts=ts, name="Antenna")
    bm = sphere(0.05, 12, 8); bm_xform(bm, Matrix.Translation(pts[-1])); c.add(bm, "FF3B6B", chain=names, ts=1.0, name="Tip", smooth=0.9)
    c.eye(center=(0, -0.2, 0.42), R=0.2, pivot=(0, 0, 0.42), lid_col=W, look=(14, 10, 12))
    c.meta.update(swivel=dict(yaw=180, up=0, down=0, share=1.0))
    return c


# ----------------------------------------------------------------------------------------------------------- Mopsy
def build_mopsy():
    """a shaggy mint mop-yeti with little horns; its fringe blows about and the heart-eyed peeper rolls round to find you."""
    c = Char("Mopsy", iris=("DB2777", "FFB3D9"), pupil="heart")
    BODY, A, B2, L, HORN = "5FF2D2", "2EC6FF", "8FFFE8", "B8FFF0", "FFF4D6"
    c.add(rounded_box((0.9, 0.88, 0.9), 0.38, 6), BODY, name="Body", smooth=0.3)
    cols = [BODY, A, B2, L]
    # crown + fringe locks hanging all round to just above the eye line
    nch = 14
    for k in range(nch):
        a = TAU * k / nch
        ca, sa = math.cos(a), math.sin(a)
        root = Vector((0.24 * ca, 0.24 * sa, 0.47))
        out = Vector((0.5 * ca, 0.5 * sa, 0.42))
        tip = Vector((0.6 * ca, 0.58 * sa, 0.16 + (0.04 if sa < -0.5 else 0.0)))
        pts = polyline(root, out, tip, n=10)
        names = c.chain(pts)
        for j, dz in enumerate((0.0, 0.05)):
            off = Vector((-sa, ca, 0)) * (0.07 * (j - 0.5))
            p2 = [p + off + Vector((0, 0, dz)) for p in pts]
            bm, ts = tube(p2, [0.09 * (1 - 0.75 * i / 9) for i in range(10)], 6, flat=0.55)
            c.add(bm, cols[(k + j) % 4], chain=names, ts=ts, name="Lock", smooth=0.3)
    bm = sphere(0.32, 16, 10, (1.2, 1.2, 0.6)); bm_xform(bm, Matrix.Translation((0, 0, 0.5)))
    c.add(bm, B2, name="Crown", smooth=0.3)
    # shaggy skirt at the bottom
    for k in range(10):
        a = TAU * k / 10 + 0.3
        ca, sa = math.cos(a), math.sin(a)
        pts = polyline((0.42 * ca, 0.42 * sa, -0.22), (0.5 * ca, 0.5 * sa, -0.36), (0.52 * ca, 0.52 * sa, -0.5), n=7)
        names = c.chain(pts)
        bm, ts = tube(pts, [0.1 * (1 - 0.7 * i / 6) for i in range(7)], 6, flat=0.55)
        c.add(bm, cols[k % 4], chain=names, ts=ts, name="Skirt", smooth=0.3)
    for sx in (-1, 1):
        pts = polyline((0.2 * sx, 0.02, 0.6), (0.3 * sx, 0.0, 0.74), (0.26 * sx, -0.04, 0.86), n=8)
        bm, _ = tube(pts, [0.06 * (1 - i / 7) + 0.006 for i in range(8)], 8)
        c.add(bm, HORN, name="Horn", smooth=0.6)
    c.eye(center=(0, -0.44, -0.04), R=0.22, pivot=(0, 0, -0.04), lid_col=BODY, look=(14, 10, 12))
    c.meta.update(swivel=dict(yaw=150, up=10, down=10, share=1.0))
    return c


CHARS = [("Frizz", build_frizz), ("Peeka", build_peeka), ("Glim", build_glim), ("Knut", build_knut),
         ("Shroom", build_shroom), ("Inky", build_inky), ("Orbit", build_orbit), ("Mopsy", build_mopsy)]


def build(names=None, export_too=True):
    out = {}
    lst = [n for n, _ in CHARS] if names is None else names.split(",")
    for i, (n, fn) in enumerate(CHARS):
        if n not in lst: continue
        ch = fn()
        meta = ch.finish(display_x=2.2 * i)
        clips = animate(n)
        res = dict(meta=meta, clips=clips)
        if export_too:
            res["export"] = export(n, dict(idea=fn.__doc__ or ""))
        out[n] = res
    return out
