# The hinged doors of the Korean map, one fbx per kind of room (SwingDoor.Looks, ElecMoleDoors.RefitDoors):
# Door_home (cherry wood with coloured stickers), Door_steel (fire door), Door_shop (aluminium and film), Door_work (planks).
# Objects: DoubleA, DoubleB, Single = leaves, origin at the hinge; FrameDouble; FrameSingle with the fixed panel beside a
# single leaf. Sizes are the prefabs' (ElecMoleDoors.BuildSwingDoor): opening 2 x 2.4 m, wall 0.4 m, panel 0.86 m.
# Blender X = Unity -X, Blender -Y = Unity +Z. A leaf stays within 0.068 m of its middle (SwingDoor.HalfThick + Skin).
# The other countries' doors (country_doors.py paints them) are Door_<country>_<kind>: the same four kinds, cut after their
# own patterns (CUTS).
# usage: blender --background --python make_doors.py -- <textures from korean_doors.py, country_doors.py> <out dir> [kind,...]
import bpy, bmesh, math, os, shutil, sys

TEX, OUT = (os.path.abspath(p) for p in sys.argv[sys.argv.index("--") + 1:][:2])
os.makedirs(OUT, exist_ok=True)
HALF, FILL, WALL, TOP = 1.0, 0.86, 0.2, 2.4     # half the opening, the fixed panel, half the wall, the opening's height
Z0, Z1, T = 0.02, 2.325, 0.025                  # a leaf: bottom, top, half its board
JAMB, LEAFGAP = 0.03, 0.034                     # how far a jamb stands into the opening, where a leaf starts
LEAF, PANEL, STRIP = (1, 242, 1.1), (249, 436, 0.86), (443, 505)
def grid(x0, x1, z0, z1, nx, nz, bar=.02): a, b = (x1 - x0 + bar) / nx, (z1 - z0 + bar) / nz; return [(x0 + i * a, x0 + (i + 1) * a - bar, z0 + j * b, z0 + (j + 1) * b - bar) for i in range(nx) for j in range(nz)]


# what is sunk into the leaf (metres on a leaf 1.1 m wide) and into the fixed panel (0.86 m), as country_doors.py paints it
CUTS = {
    "jp_home": ([(.10, 1.0, .12, .56), *grid(.10, 1.0, .68, 2.20, 3, 5)], [(.09, .77, .12, .56), *grid(.09, .77, .68, 2.20, 2, 5)], 0),
    "jp_shop": ([(.10, 1.0, .10, .60), *grid(.10, 1.0, .72, 2.18, 7, 1)], [(.09, .77, .10, .60), *grid(.09, .77, .72, 2.18, 5, 1)], 0),
    "cn_home": ([(.14, .96, .16, .74), (.14, .96, .84, 1.04), *grid(.14, .96, 1.14, 2.18, 4, 5, .028)], [(.09, .77, .16, .74), (.09, .77, .84, 1.04), *grid(.09, .77, 1.14, 2.18, 3, 5, .028)], 0),
    "us_home": ([(.13, .52, .18, .84), (.58, .97, .18, .84), (.13, .52, 1.02, 1.72), (.58, .97, 1.02, 1.72), (.13, .52, 1.82, 2.16), (.58, .97, 1.82, 2.16)], [(.12, .74, .18, .84), (.12, .74, 1.02, 2.16)], .045),
}
PLAIN = ["steel", "iron", "dark", "brass", "red", "paper", "rust", "green"]


def material(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(f"{OUT}/{name}.png")
    m.node_tree.links.new(n.outputs["Color"], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    return m


class Shape:
    """Closed solids only, so that normals come out right. `side`: +1 a leaf reaching to +X from its hinge, -1 to -X."""
    def __init__(self, name, side=1): self.name, self.s, self.bm = name, side, bmesh.new(); self.uv = self.bm.loops.layers.uv.new("UVMap"); self.n = 0

    def paint(self, faces, look, length=2):
        self.n += 1
        for f in faces:
            f.normal_update(); n = f.normal; axis = max(range(3), key=lambda k: abs(n[k]))
            for l in f.loops:
                c = l.vert.co
                if look in PLAIN: k = PLAIN.index(look); uv = (442 + k % 4 * 16 + 8, 456 + k // 4 * 24 + 6 + 10 * (1 - min(1, max(0, c.z / 2.4))))
                elif isinstance(look, tuple):                                       # painted face: x from the hinge, z
                    a, b, wide, w0, w = look; uv = (a + (b - a) * min(1, max(0, (abs(c.x) - w0) / w)), 6 + 505 * (1 - min(1, max(0, c.z / 2.33))))
                else:
                    cross = next((k for k in (0, 1, 2) if k not in (length, axis)), 0)   # the strip's grain runs along `length`
                    off = c[cross] - f.calc_center_median()[cross]
                    uv = (STRIP[0] + 31 + max(-30, min(30, off * 214)), 8 + (c[length] + (1.2 if length == 0 else 0)) / 2.5 * 434)
                l[self.uv].uv = (uv[0] / 512, 1 - uv[1] / 512)

    def box(self, x0, x1, y0, y1, z0, z1, look="strip", length=2, chamfer=0.0, slot=0, only=None):
        bm, s = self.bm, self.s
        v = [bm.verts.new((s * x, y, z)) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
        faces = [bm.faces.new([v[i] for i in q]) for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5))]
        bmesh.ops.recalc_face_normals(bm, faces=faces)
        if chamfer:
            r = bmesh.ops.bevel(bm, geom=list({e for f in faces for e in f.edges}), offset=chamfer, segments=1, affect="EDGES", profile=0.5)
            faces = list({f for q in r["verts"] for f in q.link_faces} | {f for f in faces if f.is_valid})
        self.paint(faces, look, length)
        return faces

    def both(self, x0, x1, y, z0, z1, look, **k):
        """The same thing on either face of a leaf, from the board out to y."""
        for q in (-1, 1): self.box(x0, x1, *sorted((q * (T - 0.002), q * y)), z0, z1, look, **k)

    def prism(self, outline, y0, y1, look, length=2):
        bm = self.bm; a, b = ([bm.verts.new((self.s * x, y, z)) for x, z in outline] for y in (y0, y1)); n = len(a)
        faces = [bm.faces.new(a), bm.faces.new(b[::-1])] + [bm.faces.new((a[k], b[k], b[(k + 1) % n], a[(k + 1) % n])) for k in range(n)]
        bmesh.ops.recalc_face_normals(bm, faces=faces); self.paint(faces, look, length)

    def bar(self, p, q, r, look, sides=8):
        """A round bar standing up or lying along X."""
        up = abs(p[2] - q[2]) > abs(p[0] - q[0]); bm = self.bm; ring = []
        for c in (p, q): ring.append([bm.verts.new((self.s * (c[0] + (math.cos(a) * r if up else 0)), c[1] + math.sin(a) * r, c[2] + (0 if up else math.cos(a) * r))) for a in (2 * math.pi * k / sides for k in range(sides))])
        a, b = ring; faces = [bm.faces.new(a), bm.faces.new(b[::-1])] + [bm.faces.new((a[k], b[k], b[(k + 1) % sides], a[(k + 1) % sides])) for k in range(sides)]
        bmesh.ops.recalc_face_normals(bm, faces=faces); self.paint(faces, look)

    def board(self, x0, x1, z0, z1, t, region, fields, w0, w):
        """A door board with sunk fields (x0, x1, z0, z1, depth, how far a raised middle lies in, 0: none) cut into both faces."""
        look = (*region, w0, w); x0, x1, z0, z1 = (round(q, 4) for q in (x0, x1, z0, z1)); fields = [(*(round(q, 4) for q in f[:4]), *f[4:]) for f in fields]; xs = sorted({x0, x1, *(q for f in fields for q in f[:2])}); zs = sorted({z0, z1, *(q for f in fields for q in f[2:4])})
        inside = lambda x, z: next((f for f in fields if f[0] < x < f[1] and f[2] < z < f[3]), None); bm = self.bm; verts = {}
        def v(x, y, z): return verts.setdefault((round(x, 5), round(y, 5), round(z, 5)), None) or verts.__setitem__((round(x, 5), round(y, 5), round(z, 5)), bm.verts.new((self.s * x, y, z))) or verts[(round(x, 5), round(y, 5), round(z, 5))]
        faces = []; quad = lambda *q: faces.append(bm.faces.new([v(*c) for c in q]))
        for y in (-t, t):
            for a, b in zip(xs, xs[1:]):
                for c, d in zip(zs, zs[1:]):
                    if not inside((a + b) / 2, (c + d) / 2): quad((a, y, c), (b, y, c), (b, y, d), (a, y, d))
            for a, b, c, d, deep, rim in fields:
                k = y - math.copysign(deep, y); gx, gz = [q for q in xs if a <= q <= b], [q for q in zs if c <= q <= d]; e = 0.006
                loops = [(a, b, c, d, y), (a + e, b - e, c + e, d - e, k)]
                if rim: loops += [(a + rim, b - rim, c + rim, d - rim, k), (a + rim + .014, b - rim - .014, c + rim + .014, d - rim - .014, y - math.copysign(deep * .3, y))]
                rim_pts = [(q, c) for q in gx] + [(b, q) for q in gz[1:]] + [(q, d) for q in gx[::-1][1:]] + [(a, q) for q in gz[::-1][1:-1]]
                put = lambda L: [v(min(max(px, L[0]), L[1]) if px not in (a, b) else (L[0] if px == a else L[1]), L[4], min(max(pz, L[2]), L[3]) if pz not in (c, d) else (L[2] if pz == c else L[3])) for px, pz in rim_pts]
                rings = [put(L) for L in loops]
                for p, q in zip(rings, rings[1:]):
                    for i in range(len(p)): faces.append(bm.faces.new((p[i], p[(i + 1) % len(p)], q[(i + 1) % len(p)], q[i])))
                faces.append(bm.faces.new(rings[-1]))
        edge = []
        for a, b in zip(xs, xs[1:]):
            for z in (z0, z1): edge.append(bm.faces.new([v(*c) for c in ((a, -t, z), (b, -t, z), (b, t, z), (a, t, z))]))
        for c, d in zip(zs, zs[1:]):
            for x in (x0, x1): edge.append(bm.faces.new([v(*q) for q in ((x, -t, c), (x, -t, d), (x, t, d), (x, t, c))]))
        bmesh.ops.recalc_face_normals(bm, faces=faces + edge); self.paint(faces, look); self.paint(edge, "strip")
        bmesh.ops.triangulate(bm, faces=[f for f in faces if len(f.verts) > 4])

    def sign(self, x, z, w, h, cell, y=None):
        """A printed plate on both faces, readable from either side. cell: pixels in door_signs.png."""
        for q in (-1, 1):
            y1 = q * (y or T + 0.005); faces = self.box(x - w / 2, x + w / 2, *sorted((q * (T - 0.003), y1)), z - h / 2, z + h / 2, "paper")
            for f in faces:
                f.normal_update()
                if f.normal.y * q < 0.9: continue
                f.material_index = 1; mid = self.s * x
                for l in f.loops: c = l.vert.co; u = (c.x - mid) / w * -q + 0.5; l[self.uv].uv = ((cell[0] + 1 + u * (cell[2] - 2)) / 256, 1 - (cell[1] + 1 + (0.5 - (c.z - z) / h) * (cell[3] - 2)) / 128)

    def object(self):
        me = bpy.data.meshes.new(self.name); self.bm.to_mesh(me); self.bm.free()
        me.materials.append(FACE); me.materials.append(SIGNS)
        ob = bpy.data.objects.new(self.name, me); bpy.context.scene.collection.objects.link(ob); return ob


def hinges(b, look, zs, long=0.0):
    for z in zs:
        b.bar((LEAFGAP - 0.004, 0, z - 0.06), (LEAFGAP - 0.004, 0, z + 0.06), T + 0.012, look)
        if long: b.both(LEAFGAP, LEAFGAP + long, T + 0.007, z - 0.024, z + 0.024, look, chamfer=0.003)


def lever(b, w, look, plate=(0.024, 0.11)):
    x = w - 0.085
    b.both(x - plate[0], x + plate[0], T + 0.005, 1.02 - plate[1], 1.02 + plate[1], look, chamfer=0.003)
    b.both(x - 0.011, x + 0.011, T + 0.034, 1.034, 1.056, look)
    b.both(x - 0.115, x + 0.013, T + 0.041, 1.033, 1.057, look, chamfer=0.007)
    b.both(x - 0.007, x + 0.007, T + 0.008, 0.945, 0.975, "dark")


def leaf(b, w, kind, main, single):
    x0, x1 = LEAFGAP, w - 0.006; k = (x1 - x0) / 1.1; X = lambda q: x0 + q * k; f = []
    if kind == "home": f = [(X(a), X(c), z, y, 0.011, 0.045) for a, z, c, y in ((.17, .20, .93, .86), (.17, 1.16, .51, 2.12), (.59, 1.16, .93, 2.12))]
    if kind == "steel": f = [(X(.42), X(.84), 1.50, 2.02, 0.014, 0)]
    if kind == "shop": f = [(X(.09), X(1.01), .30, 2.20, 0.014, 0), (X(.09), X(1.01), .08, .24, 0.008, 0)]
    if kind == "work": f = [(X(1.1 * q / 7) - .004, X(1.1 * q / 7) + .004, Z0 + .012, Z1 - .012, 0.009, 0) for q in range(1, 7)]
    if NAME in CUTS: f = [(X(a), X(c), z, y, 0.013 if i else 0.010, CUTS[NAME][2]) for i, (a, c, z, y) in enumerate(CUTS[NAME][0])]
    b.board(x0, x1, Z0, Z1, T, LEAF, f, x0, x1 - x0)
    if kind == "home":
        hinges(b, "brass", (0.28, 1.15, 2.05)); lever(b, w, "brass")
        if single: b.sign(X(.55), {"cn": 1.94, "jp": .34}.get(NAME[:2], 1.60) if NAME != KIND else 1.60, 0.20, 0.10, (128, 64, 128, 64), T + 0.006)
    if kind == "steel":
        hinges(b, "iron", (0.26, 1.15, 2.08)); lever(b, w, "steel", (0.03, 0.13))
        g = 0.026                                                                # the wired window's frame
        for a, c, z, y in ((.42, .84, 1.50 - g, 1.50), (.42, .84, 2.02, 2.02 + g)): b.both(X(a) - g, X(c) + g, T + 0.009, z, y, "iron")
        for a in (X(.42) - g, X(.84)): b.both(a, a + g, T + 0.009, 1.50, 2.02, "iron")
        b.both(x0 + 0.03, x1 - 0.03, T + 0.004, 0.05, 0.20, "steel")
        b.box(x0 + 0.05, x0 + 0.29, -T - 0.041, -T + 0.002, 2.20, 2.26, "iron", chamfer=0.006)   # closer and its arm
        b.box(x0 + 0.27, x0 + 0.50, -T - 0.022, -T - 0.010, 2.222, 2.238, "steel"); b.box(x0 + 0.48, x0 + 0.50, -T - 0.022, -T + 0.002, 2.215, 2.245, "steel")
        if main: b.sign(X(.55), 1.23, 0.36, 0.18, (0, 0, 128, 64))
    if kind == "shop":
        hinges(b, "iron", (0.20, 2.12)); x = w - 0.085
        for q in (-1, 1):
            b.bar((x, q * (T + 0.028), 0.86), (x, q * (T + 0.028), 1.34), 0.013, "steel")
            for z in (0.90, 1.30): b.box(x - 0.009, x + 0.009, *sorted((q * (T - 0.002), q * (T + 0.026))), z - 0.009, z + 0.009, "steel")
        b.both(w / 2 - 0.05, w / 2 + 0.05, T + 0.006, 0.24, 0.30, "iron", chamfer=0.003)
        b.sign(x - 0.13, 1.12, 0.10, 0.10, (0, 64, 64, 64) if main else (64, 64, 64, 64), T - 0.008)
    if kind == "work":
        hinges(b, "iron", (0.36, 1.98), 0.42)
        for q in (0.24, 1.86): b.box(x0 + 0.012, x1 - 0.012, T - 0.002, T + 0.020, q, q + 0.10, "strip", length=0, chamfer=0.003)
        a, c, z, y = x0 + 0.03, x1 - 0.03, 0.34, 1.86                            # the brace, down to the hinge
        b.prism([(a, z), (a + 0.11, z), (c, y), (c - 0.11, y)], T - 0.002, T + 0.020, "strip")
        x = w - 0.075; b.both(x - 0.035, x + 0.035, T + 0.005, 0.98, 1.12, "rust", chamfer=0.003)
        for q in (-1, 1):
            b.bar((x, q * (T + 0.030), 0.99), (x, q * (T + 0.030), 1.11), 0.010, "iron")
            for zz in (0.995, 1.105): b.box(x - 0.008, x + 0.008, *sorted((q * (T - 0.002), q * (T + 0.030))), zz - 0.008, zz + 0.008, "iron")
        if main: b.sign(X(.5), 1.55, 0.36, 0.18, (128, 0, 128, 64))


def frame(b, single):
    d, c = WALL + 0.03, 0.004                                                   # lining, casing on both sides of the wall
    for q in (-1, 1):
        b.box(*sorted((q * (HALF - JAMB), q * (HALF + 0.004))), -d + 0.002, d - 0.002, 0, TOP + 0.002, chamfer=0.004)
        for y in (-1, 1): b.box(*sorted((q * (HALF - JAMB), q * (HALF + 0.085))), *sorted((y * (WALL - 0.004), y * d)), 0, TOP - 0.052, chamfer=c)
    b.box(-HALF + JAMB, HALF - JAMB, -d + 0.002, d - 0.002, Z1 + 0.010, TOP + 0.004, length=0)
    for y in (-1, 1): b.box(-HALF - 0.10, HALF + 0.10, *sorted((y * (WALL - 0.004), y * (d + 0.004))), Z1 + 0.012, TOP + 0.075, length=0, chamfer=c)
    b.box(-HALF + JAMB, HALF - JAMB, -0.09, 0.09, 0.0, 0.007, "steel" if KIND in ("steel", "shop") else "iron")   # threshold
    if not single: return
    # the fixed panel on Blender -X (Unity +X) and the post the leaf hangs on
    a, e = HALF - FILL, HALF - JAMB
    b.box(-a - 0.075, -a + 0.026, -0.10, 0.10, 0.0, Z1 + 0.012, chamfer=0.005)
    f = {"home": [(.10, .76, .12, .80, .010, .05), *((.10 + q * .34, .42 + q * .34, .92 + j * .43, 1.32 + j * .43, .012, 0) for q in range(2) for j in range(3))],
         "steel": [(.09, .77, .10, 1.02, .008, 0), (.09, .77, 1.14, 2.18, .008, 0)], "shop": [(.07, .79, .62, 2.20, .014, 0), (.07, .79, .08, .54, .008, 0)],
         "work": [(.172 * q - .004, .172 * q + .004, .03, 2.29, .009, 0) for q in range(1, 5)]}[KIND]
    if NAME in CUTS: f = [(*q, 0.012, CUTS[NAME][2]) for q in CUTS[NAME][1]]
    x0, x1 = a + 0.070, e + 0.004; k = (x1 - x0) / 0.86; b.s = -1
    b.board(x0, x1, 0.0, Z1 + 0.012, 0.035, PANEL, [(x0 + p[0] * k, x0 + p[1] * k, *p[2:]) for p in f], x0, x1 - x0)
    if KIND == "work":
        for z in (0.24, 1.86): b.box(x0, x1, 0.033, 0.055, z, z + 0.10, length=0, chamfer=0.003)
    b.s = 1


KINDS = ("home", "steel", "shop", "work")
for NAME in (sys.argv[sys.argv.index("--") + 3].split(",") if len(sys.argv) > sys.argv.index("--") + 3 else KINDS):
    KIND, LETTERS = NAME.split("_")[-1], "door_signs" + ("_" + NAME[:2] if "_" in NAME else "")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for f in (f"door_{NAME}.png", LETTERS + ".png"): shutil.copy(f"{TEX}/{f}", OUT)
    FACE, SIGNS = material(f"door_{NAME}"), material(LETTERS); obs = []
    for name, s, w, single in (("DoubleA", 1, HALF, False), ("DoubleB", -1, HALF, False), ("Single", 1, 2 * HALF - FILL, True)):
        b = Shape(name, s); leaf(b, w, KIND, name != "DoubleB", single); obs.append(b.object())
    for name in ("FrameDouble", "FrameSingle"): b = Shape(name); frame(b, name == "FrameSingle"); obs.append(b.object())
    print("DOOR", NAME, [(o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), [round(q, 3) for q in o.dimensions]) for o in obs])
    for o in obs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/Door_{NAME}.fbx", use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    # a look at them, without the game
    if os.environ.get("DOOR_SHOTS"):
        from mathutils import Vector
        place = {"DoubleA": (-HALF, 0), "DoubleB": (HALF, 0), "FrameDouble": (0, 0), "Single": (3.0 - (HALF - FILL), 0), "FrameSingle": (3.0, 0)}
        for o in obs: o.location.x = place[o.name][0]
        for m in (FACE, SIGNS):
            n = m.node_tree; n.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
            for q in n.nodes:
                if q.type == "TEX_IMAGE": q.interpolation = "Closest"
        sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = False; sc.render.resolution_x, sc.render.resolution_y = 1000, 640
        sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True; sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.32, .32, .34, 1)
        l = bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA")); l.data.energy = 90; l.data.size = 1; l.location = (0.4, -3, 2.7); l.rotation_euler = (math.radians(60), 0, 0); sc.collection.objects.link(l)
        cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); cam.data.lens = 30; cam.location = (0.6, -4.6, 1.6); sc.collection.objects.link(cam); sc.camera = cam
        cam.rotation_euler = (Vector((1.5, 0, 1.15)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        next(o for o in obs if o.name == "DoubleB").rotation_euler.z = math.radians(55)
        sc.render.filepath = f"{os.environ['DOOR_SHOTS']}/door_{NAME}.png"; bpy.ops.render.render(write_still=True)
