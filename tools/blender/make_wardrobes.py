# The walk-in wardrobes players hide in (ElecMoleDoors.BuildWardrobe), one per country, hollow, with two real door
# leaves: Wardrobe_KR / JP / CN / US.fbx, each with the objects Body, LeafA and LeafB. China and the USA use the doors
# of CC0 Poly Haven cabinets (chinese_cabinet, GothicCabinet_01); the rest is built here around the same sizes as the
# colliders. Origin = middle of the floor, front = Blender -Y (Unity +Z). LeafA hangs on Blender -X = Unity +X.
# Wardrobe_KS is the steel locker of Korean offices, workshops and stores (SwingDoor.SteelLook).
# usage: [WARDROBE_ONLY=KS] blender --background --python make_wardrobes.py -- <folder with the Poly Haven glTF> <wardrobe textures> <out dir>
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector

SRC, TEX, OUT = sys.argv[sys.argv.index("--") + 1:][:3]
W, D, H = 1.4, 1.05, 2.1                    # SwingDoor.WardrobeWidth / WardrobeDepth / WardrobeHeight
SIDE, T = 0.035, 0.035                      # carcass boards, door leaves
Z0, Z1 = 0.075, 1.985                       # bottom and top of the leaves
LW = W / 2 - SIDE - 0.004                   # one leaf
os.makedirs(OUT, exist_ok=True)


def material(name, image):
    m = bpy.data.materials.new(name); m.use_nodes = True
    n = m.node_tree.nodes.new("ShaderNodeTexImage")
    n.image = bpy.data.images.load(image) if isinstance(image, str) else image
    m.node_tree.links.new(n.outputs["Color"], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    return m


# plain colours: one texel each of a small palette
COLORS = {"iron": (0.10, 0.10, 0.11), "brass": (0.56, 0.42, 0.17), "brassdark": (0.36, 0.26, 0.10), "dark": (0.05, 0.035, 0.03),
          "quilt1": (0.52, 0.20, 0.22), "quilt2": (0.72, 0.66, 0.52), "quilt3": (0.24, 0.33, 0.42), "paper": (0.66, 0.60, 0.46), "steel": (0.45, 0.45, 0.46)}


class Shape:
    """A mesh put together from boxes and prisms; wood gets box-projected UVs with the grain along the board."""
    def __init__(self, name):
        self.name, self.bm, self.mats = name, bmesh.new(), []
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def slot(self, mat):
        if mat not in self.mats: self.mats.append(mat)
        return self.mats.index(mat)

    def finish_faces(self, faces, look, grain):
        seed = len(self.bm.faces) * 0.137
        for f in faces:
            f.normal_update()
            n = f.normal
            if look in COLORS:
                f.material_index = self.slot(PAL)
                i = list(COLORS).index(look)
                for l in f.loops: l[self.uv].uv = ((i % 4 + 0.5) / 4, (i // 4 + 0.5) / 4)
                continue
            f.material_index = self.slot(WOOD)
            axis = max(range(3), key=lambda k: abs(n[k]))
            for l in f.loops:
                c = l.vert.co
                u, v = {0: (c.y, c.z), 1: (c.x, c.z), 2: (c.x, c.y)}[axis]
                if grain == "x" and axis != 0: u, v = v, u
                l[self.uv].uv = (u / 0.9 + seed, v / 0.9 + seed)

    def box(self, x0, x1, y0, y1, z0, z1, look="wood", grain="z", chamfer=0.0):
        bm = self.bm
        v = [bm.verts.new((x, y, z)) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
        faces = [bm.faces.new([v[i] for i in q]) for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5))]
        if chamfer:
            r = bmesh.ops.bevel(bm, geom=list({e for f in faces for e in f.edges}), offset=chamfer, segments=1, affect="EDGES", profile=0.5)
            faces = list({f for q in r["verts"] for f in q.link_faces} | {f for f in faces if f.is_valid})
        self.finish_faces(faces, look, grain)

    def prism(self, outline, y0, y1, look="wood", grain="z"):
        """An outline in the XZ plane, pushed from y0 (front) to y1."""
        bm = self.bm
        a, b = ([bm.verts.new((x, y, z)) for x, z in outline] for y in (y0, y1))
        faces = [bm.faces.new(a), bm.faces.new(b[::-1])]
        for k in range(len(a)): faces.append(bm.faces.new((a[k], b[k], b[(k + 1) % len(a)], a[(k + 1) % len(a)])))
        bmesh.ops.recalc_face_normals(bm, faces=faces)
        bmesh.ops.triangulate(bm, faces=[f for f in faces[:2] if len(f.verts) > 4])
        self.finish_faces([f for q in a + b for f in q.link_faces], look, grain)

    def disc(self, x, z, r, y0, y1, look, sides=14, rx=None):
        self.prism([(x + math.cos(2 * math.pi * k / sides) * (rx or r), z + math.sin(2 * math.pi * k / sides) * r) for k in range(sides)], y0, y1, look)

    def rail(self, x0, x1, y, z, r, look):
        bm = self.bm
        a, b = ([bm.verts.new((x, y + math.cos(k * math.pi / 3) * r, z + math.sin(k * math.pi / 3) * r)) for k in range(6)] for x in (x0, x1))
        self.finish_faces([bm.faces.new((a[k], a[(k + 1) % 6], b[(k + 1) % 6], b[k])) for k in range(6)], look, "z")

    def add(self, ob, matrix):
        """Faces of an imported mesh, keeping its own UVs and material."""
        me = ob.data.copy(); me.transform(matrix)
        s = [self.slot(m) for m in me.materials]
        src = me.uv_layers.active.data
        vs = [self.bm.verts.new(v.co) for v in me.vertices]
        for p in me.polygons:
            try: f = self.bm.faces.new([vs[i] for i in p.vertices])
            except ValueError: continue
            f.material_index = s[p.material_index]; f.smooth = p.use_smooth
            for l, li in zip(f.loops, p.loop_indices): l[self.uv].uv = src[li].uv

    def object(self, origin=(0, 0, 0)):
        me = bpy.data.meshes.new(self.name)
        bmesh.ops.translate(self.bm, verts=self.bm.verts, vec=-Vector(origin))
        self.bm.to_mesh(me); self.bm.free()
        for m in self.mats: me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me); ob.location = origin
        bpy.context.scene.collection.objects.link(ob)
        return ob


def carcass(b, side_rails=(), quilts=("quilt2", "quilt1", "quilt3")):
    """Hollow: sides, back, floor, top, a blanket shelf and a rail, all clear of where a player stands."""
    w, d = W / 2, D / 2
    for s in (-1, 1):
        x = sorted((s * w, s * (w - SIDE)))
        b.box(x[0], x[1], -d + T + 0.004, d, 0.0, H - 0.06)
        o = sorted((s * w, s * (w + 0.012)))                                    # raised frame on the outside
        b.box(o[0], o[1], -d + T + 0.004, -d + 0.14, 0.0, H - 0.06)
        b.box(o[0], o[1], d - 0.09, d, 0.0, H - 0.06)
        for z in (0.05, *side_rails, H - 0.19): b.box(o[0], o[1], -d + 0.14, d - 0.09, z, z + 0.09, grain="z")
    b.box(-w + SIDE, w - SIDE, d - 0.025, d, 0.0, H - 0.06)
    b.box(-w + SIDE, w - SIDE, -d + T + 0.004, d - 0.025, 0.0, 0.03, grain="x")
    b.box(-w + SIDE, w - SIDE, -d + T + 0.004, d - 0.025, H - 0.11, H - 0.06, grain="x")
    b.box(-w + SIDE, w - SIDE, d - 0.40, d - 0.025, 1.70, 1.725, grain="x")     # shelf
    b.rail(-w + SIDE, w - SIDE, d - 0.30, 1.64, 0.013, "steel")
    x, z = -0.60, 1.725
    for k, q in enumerate(quilts):
        hz = (0.085, 0.07, 0.06)[k]
        b.box(x + k * 0.015, x + 0.52 - k * 0.02, d - 0.37 + k * 0.01, d - 0.04, z, z + hz, q, chamfer=0.02); z += hz + 0.002
    b.box(0.18, 0.55, d - 0.36, d - 0.06, 1.725, 1.90, "paper", chamfer=0.006)   # a box nobody opened


def moulding(b, z, steps, depth=0.0):
    """Stepped boards round the front and the sides: (height, how far it stands out)."""
    for h, out in steps:
        b.box(-W / 2 - out, W / 2 + out, -D / 2 - out, D / 2 + depth, z, z + h, grain="x", chamfer=min(0.008, h * 0.3)); z += h


def plinth(b, curve, out=0.015):
    """The board under the doors, with a shaped lower edge."""
    n, w = 14, W / 2 + out
    top = [(w, Z0 - 0.006), (-w, Z0 - 0.006)]
    low = [(-w, 0.0), (-w + 0.13, 0.0)] + [(x, curve * math.sin(math.pi * (k + 0.5) / n) ** 0.5) for k in range(n) for x in [-w + 0.13 + (2 * w - 0.26) * (k + 0.5) / n]] + [(w - 0.13, 0.0), (w, 0.0)]
    b.prism(top + low, -D / 2 - out, -D / 2 + 0.02, grain="x")


def leaf_frame(s, x0, x1, stile=0.075, rails=(), back=True):
    """Stiles and rails of a panelled door; returns the openings between them."""
    f, r = -D / 2, -D / 2 + T
    s.box(x0, x0 + stile, f, r, Z0, Z1, chamfer=0.005)
    s.box(x1 - stile, x1, f, r, Z0, Z1, chamfer=0.005)
    edges = [Z0, *rails, Z1 - stile]
    for z in edges: s.box(x0 + stile, x1 - stile, f, r, z, z + stile, grain="x", chamfer=0.005)
    return [(x0 + stile, x1 - stile, a + stile, c) for a, c in zip(edges, edges[1:])]


def raised(s, o, look="wood"):
    x0, x1, z0, z1 = o
    s.box(x0, x1, -D / 2 + 0.016, -D / 2 + T - 0.006, z0, z1, look)
    if look == "wood": s.box(x0 + 0.035, x1 - 0.035, -D / 2 + 0.004, -D / 2 + 0.018, z0 + 0.035, z1 - 0.035, look, chamfer=0.011)


def closed_door(name):
    """A door of an imported cabinet in its own space, i.e. shut (the files have them ajar)."""
    ob = bpy.data.objects[name]
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if tris > 900:
        bpy.context.view_layer.objects.active = ob
        m = ob.modifiers.new("d", "DECIMATE"); m.ratio = 900 / tris
        bpy.ops.object.modifier_apply(modifier=m.name)
    # the glTF root turns Y up into Z up; whatever else the object is turned about Z is how far it stands open
    yaw = ob.matrix_world.to_euler("XYZ").z
    ob.data.transform(Matrix.Rotation(-yaw, 4, "Z") @ ob.matrix_world); ob.matrix_world = Matrix()
    cs = [v.co for v in ob.data.vertices]
    mn, mx = (Vector([f(c[k] for c in cs) for k in range(3)]) for f in (min, max))
    print("DOOR", name, round(math.degrees(yaw), 1), [round(q, 3) for q in mx - mn])
    return ob, mn, mx


def asset(name, relief=1.0, bright=1.0):
    bpy.ops.import_scene.gltf(filepath=f"{SRC}/{name}/{name}.gltf")
    # the game has no normal maps: the carving and its shadows are painted into the colour
    import numpy as np
    grab = lambda i: np.array(i.pixels[:], dtype=np.float32).reshape(i.size[1], i.size[0], 4)
    c, n, ao = (grab(bpy.data.images.load(f"{SRC}/{name}/textures/{name}_{k}_1k.jpg")) for k in ("diff", "nor_gl", "arm"))
    lit = 1.0 + relief * ((n[..., 1] * 2 - 1) * 0.9 - (n[..., 0] * 2 - 1) * 0.5)
    c[..., :3] = np.clip(c[..., :3] * bright * (lit * (0.35 + 0.65 * ao[..., 0]))[..., None], 0, 1)
    src = bpy.data.images.new("baked", c.shape[1], c.shape[0]); src.pixels = c.ravel()
    src.scale(256, 256)
    src.filepath_raw = f"{OUT}/wardrobe_{CC.lower()}_door.png"; src.file_format = "PNG"; src.save()
    m = material(f"wardrobe_{CC.lower()}_door", src.filepath_raw)
    for o in bpy.data.objects:
        if o.type == "MESH":
            for k in range(len(o.data.materials)): o.data.materials[k] = m


def korea(b, leaves):
    carcass(b, (0.95,))
    plinth(b, 0.03)
    moulding(b, H - 0.115, ((0.045, 0.012), (0.045, 0.035), (0.025, 0.05)))
    art = material("wardrobe_kr_door", f"{TEX}/wardrobe_kr_door.png")
    for s, x0, x1, side in leaves:
        s.box(x0, x1, -D / 2 + 0.004, -D / 2 + T, Z0, Z1, chamfer=0.004)
        f = s.bm.faces.new([s.bm.verts.new((x, -D / 2, z)) for x, z in ((x0 + .004, Z0 + .004), (x1 - .004, Z0 + .004), (x1 - .004, Z1 - .004), (x0 + .004, Z1 - .004))])
        f.material_index = s.slot(art)
        u = (0.0, 0.5) if x0 < -0.1 else (0.5, 1.0)
        for l, q in zip(f.loops, ((u[0], 0), (u[1], 0), (u[1], 1), (u[0], 1))): l[s.uv].uv = q
        edge, inner = (x1, -1) if x1 < 0.1 and x0 < -0.1 else (x0, 1)
        # half of the round brass lock plate, a long pull, butterfly hinges
        half = [(edge + inner * math.sin(math.pi * k / 10) * 0.085, 1.05 + math.cos(math.pi * k / 10) * 0.085) for k in range(11)]
        s.prism(half, -D / 2 - 0.006, -D / 2 + 0.001, "brass")
        s.box(*sorted((edge + inner * 0.028, edge + inner * 0.044)), -D / 2 - 0.028, -D / 2 - 0.014, 0.985, 1.115, "brassdark", chamfer=0.004)
        for z in (1.0, 1.095): s.box(*sorted((edge + inner * 0.030, edge + inner * 0.042)), -D / 2 - 0.016, -D / 2, z, z + 0.012, "brassdark")
        hinge, hi = (x0, 1) if edge == x1 else (x1, -1)
        for z in (0.32, 1.02, 1.72):
            s.prism([(hinge, z - .03), (hinge + hi * .03, z - .012), (hinge + hi * .075, z - .04), (hinge + hi * .095, z), (hinge + hi * .075, z + .04), (hinge + hi * .03, z + .012), (hinge, z + .03)], -D / 2 - 0.004, -D / 2 + 0.001, "brass")


def japan(b, leaves):
    carcass(b, (0.7, 1.35), ("quilt3", "quilt2", "quilt2"))
    plinth(b, 0.0)
    moulding(b, H - 0.11, ((0.06, 0.004), (0.05, 0.03)))
    for s, x0, x1, side in leaves:
        low, mid, up = leaf_frame(s, x0, x1, 0.06, (0.62, 1.05))
        raised(s, low); raised(s, mid)
        ux0, ux1, uz0, uz1 = up                                                  # lattice over dark cloth
        s.box(ux0, ux1, -D / 2 + 0.020, -D / 2 + T - 0.004, uz0, uz1, "dark")
        n = 13
        for k in range(n):
            x = ux0 + (ux1 - ux0) * (k + 0.5) / n
            s.box(x - 0.011, x + 0.011, -D / 2 + 0.004, -D / 2 + 0.022, uz0, uz1)
        for z in (uz0 + (uz1 - uz0) / 3, uz0 + (uz1 - uz0) * 2 / 3): s.box(ux0, ux1, -D / 2 + 0.001, -D / 2 + 0.012, z - 0.010, z + 0.010, grain="x")
        edge, inner = (x1, -1) if x0 < -0.1 else (x0, 1)
        for x, z in ((x0, Z0), (x1, Z0), (x0, Z1), (x1, Z1)):                    # iron corners with rivets
            dx, dz = (1 if x == x0 else -1), (1 if z == Z0 else -1)
            s.prism([(x, z), (x + dx * .15, z), (x + dx * .13, z + dz * .03), (x + dx * .055, z + dz * .055), (x + dx * .03, z + dz * .13), (x, z + dz * .15)], -D / 2 - 0.004, -D / 2 + 0.002, "iron")
            for px, pz in ((.12, .015), (.02, .02), (.015, .12)): s.disc(x + dx * px, z + dz * pz, 0.006, -D / 2 - 0.009, -D / 2 - 0.003, "steel", 6)
        s.disc(edge + inner * 0.085, 0.865, 0.062, -D / 2 - 0.005, -D / 2 + 0.001, "iron", 16)
        s.disc(edge + inner * 0.085, 0.865, 0.016, -D / 2 - 0.014, -D / 2 - 0.004, "steel", 8)
        ring = [(edge + inner * 0.085 + math.cos(a) * r, 0.835 + math.sin(a) * r) for r, rng in ((0.040, range(13)), (0.029, range(12, -1, -1))) for a in [2 * math.pi * k / 12 for k in rng]]
        for k in range(12): s.prism([ring[k], ring[k + 1], ring[24 - k], ring[25 - k]], -D / 2 - 0.016, -D / 2 - 0.008, "iron")
        hinge, hi = (x0, 1) if edge == x1 else (x1, -1)
        for z in (0.655, 1.08): s.box(*sorted((hinge, hinge + hi * 0.2)), -D / 2 - 0.004, -D / 2 + 0.002, z, z + 0.035, "iron")


def china(b, leaves):
    carcass(b, (0.95,), ("quilt1", "quilt2", "quilt1"))
    plinth(b, 0.035)
    moulding(b, H - 0.115, ((0.05, 0.006), (0.03, 0.028), (0.035, 0.045)))
    asset("chinese_cabinet", 1.0, 1.25)
    for s, x0, x1, side in leaves:
        ob, mn, mx = closed_door("chinese_cabinet_door_01" if x0 < -0.1 else "chinese_cabinet_door_02")
        k = (x1 - x0) / (mx.x - mn.x)
        mid, keep, tall = (mn.z + mx.z) / 2, 0.20, Z1 - Z0                        # the round brass lock keeps its shape,
        rest = (mx.z - mn.z) / 2 - keep                                          # the wood above and below it gets longer
        grow = (tall / 2 - keep * k) / rest
        for v in ob.data.vertices:
            q = v.co.z - mid
            z = q * k if abs(q) < keep else math.copysign(keep * k + (abs(q) - keep) * grow, q)
            v.co = (x0 + (v.co.x - mn.x) * k, -D / 2 + T + (v.co.y - mx.y) * k, (Z0 + Z1) / 2 + z)
        s.add(ob, Matrix())
        s.finish_faces([f for f in s.bm.faces if f.calc_area() > 0.2], "wood", "z")  # the planks: crisp grain, not a smeared atlas
        s.box(x0 + 0.004, x1 - 0.004, -D / 2 + T - 0.012, -D / 2 + T, Z0 + 0.004, Z1 - 0.004)
        front = min(v.co.y for f in s.bm.faces if f.calc_area() > 0.2 for v in f.verts)
        for q in ((x0, x0 + 0.05, Z0, Z1), (x1 - 0.05, x1, Z0, 0.85), (x1 - 0.05, x1, 1.21, Z1)) if x0 < -0.1 else ((x1 - 0.05, x1, Z0, Z1), (x0, x0 + 0.05, Z0, 0.85), (x0, x0 + 0.05, 1.21, Z1)):
            s.box(q[0], q[1], front - 0.010, front + 0.002, q[2], q[3], chamfer=0.004)
        for z in (Z0, 0.52, 1.48, Z1 - 0.05): s.box(x0 + 0.05, x1 - 0.05, front - 0.009, front + 0.002, z, z + 0.05, grain="x", chamfer=0.004)


def usa(b, leaves):
    carcass(b, (0.95,))
    plinth(b, 0.0, 0.03)
    moulding(b, 0.0, ())
    moulding(b, H - 0.115, ((0.03, 0.012), (0.035, 0.035), (0.03, 0.06), (0.03, 0.075)))
    for x in (-W / 2 - 0.012, W / 2 - SIDE + 0.004):                              # corner posts beside the doors
        for z0, z1, o in ((0.0, 0.14, 0.022), (0.14, 1.88, 0.010), (1.88, H - 0.115, 0.022)):
            b.box(x - 0.006, x + SIDE + 0.008 + 0.006, -D / 2 - o, -D / 2 + T + 0.004, z0, z1, chamfer=0.005)
    asset("GothicCabinet_01", 1.6, 1.9)
    cut = Z0 + (Z1 - Z0) * 0.5
    for s, x0, x1, side in leaves:
        left = x0 < -0.1
        for name, z0, z1 in (("GothicCabinet_01_door1" if left else "GothicCabinet_01_door2", cut + 0.03, Z1), ("GothicCabinet_01_door3" if left else "GothicCabinet_01_door4", Z0, cut - 0.03)):
            ob, mn, mx = closed_door(name)
            kx, kz = (x1 - x0) / (mx.x - mn.x), (z1 - z0) / (mx.z - mn.z)
            s.add(ob, Matrix.Translation((x0, -D / 2 + T - 0.008, z0)) @ Matrix.Diagonal((kx, 1.0, kz, 1.0)) @ Matrix.Translation((-mn.x, -mx.y, -mn.z)))
        s.box(x0, x1, -D / 2 - 0.004, -D / 2 + T, cut - 0.034, cut + 0.034, grain="x", chamfer=0.01)
        s.box(x0 + 0.004, x1 - 0.004, -D / 2 + T - 0.012, -D / 2 + T, Z0 + 0.004, Z1 - 0.004)


def korea_steel(b, leaves):
    """A two-door steel locker: folded edges, louvres, a turning handle, card holders."""
    carcass(b, (), ("paper", "steel", "paper"))
    b.box(-W / 2 - 0.01, W / 2 + 0.01, -D / 2 - 0.004, -D / 2 + 0.02, 0.0, Z0 - 0.006, "iron")
    b.box(-W / 2 - 0.04, W / 2 + 0.04, -D / 2 - 0.02, D / 2, H - 0.11, H, chamfer=0.01)
    for s, x0, x1, side in leaves:
        left = x0 < -0.1
        s.box(x0, x1, -D / 2 + 0.006, -D / 2 + T, Z0, Z1, chamfer=0.004)
        for q in ((x0, x0 + 0.03, Z0, Z1), (x1 - 0.03, x1, Z0, Z1), (x0 + 0.03, x1 - 0.03, Z0, Z0 + 0.03), (x0 + 0.03, x1 - 0.03, Z1 - 0.03, Z1)): s.box(q[0], q[1], -D / 2, -D / 2 + 0.008, q[2], q[3])
        mid = (x0 + x1) / 2
        for z in (0.24, 1.74):
            for k in range(5): s.box(mid - 0.15, mid + 0.15, -D / 2 - 0.004, -D / 2 + 0.008, z + k * 0.032, z + k * 0.032 + 0.012, "dark"); s.box(mid - 0.155, mid + 0.155, -D / 2 - 0.010, -D / 2 + 0.008, z + k * 0.032 + 0.012, z + k * 0.032 + 0.018)
        s.box(mid - 0.075, mid + 0.075, -D / 2 - 0.004, -D / 2 + 0.008, 1.50, 1.58, "steel"); s.box(mid - 0.062, mid + 0.062, -D / 2 - 0.006, -D / 2, 1.512, 1.568, "paper")
        edge, inner = (x1, -1) if left else (x0, 1)
        s.box(*sorted((edge + inner * 0.05, edge + inner * 0.11)), -D / 2 - 0.006, -D / 2 + 0.008, 0.98, 1.16, "iron", chamfer=0.003)
        s.box(*sorted((edge + inner * 0.065, edge + inner * 0.095)), -D / 2 - 0.034, -D / 2 - 0.005, 1.00, 1.12, "steel", chamfer=0.006)
        hinge, hi = (x0, 1) if left else (x1, -1)
        for z in (0.30, 1.03, 1.76): s.box(*sorted((hinge, hinge + hi * 0.022)), -D / 2 - 0.006, -D / 2 + 0.004, z - 0.05, z + 0.05, "iron")


for CC, make in (("KS", korea_steel), ("KR", korea), ("JP", japan), ("CN", china), ("US", usa)):
    if os.environ.get("WARDROBE_ONLY", CC) != CC: continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pal = bpy.data.images.new("wardrobe_flat", 4, 4)
    px = [0.0, 0.0, 0.0, 1.0] * 16
    for i, c in enumerate(COLORS.values()): px[i * 4:i * 4 + 3] = c
    pal.pixels = px; pal.filepath_raw = f"{OUT}/wardrobe_flat.png"; pal.file_format = "PNG"; pal.save()
    import shutil
    for f in (f"wardrobe_{CC.lower()}_wood.png", *(("wardrobe_kr_door.png",) if CC != "KS" else ())): shutil.copy(f"{TEX}/{f}", OUT)
    PAL = material("wardrobe_flat", f"{OUT}/wardrobe_flat.png")
    WOOD = material(f"wardrobe_{CC.lower()}_wood", f"{OUT}/wardrobe_{CC.lower()}_wood.png")
    body, a, b2 = Shape("Body"), Shape("LeafA"), Shape("LeafB")
    hinge = W / 2 - SIDE
    make(body, ((a, -hinge, -hinge + LW, 1), (b2, hinge - LW, hinge, -1)))
    for o in [o for o in bpy.data.objects]: bpy.data.objects.remove(o, do_unlink=True)
    obs = [body.object(), a.object((-hinge, -D / 2 + T, 0)), b2.object((hinge, -D / 2 + T, 0))]
    print("WARDROBE", CC, [(o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), [m.name for m in o.data.materials], [round(q, 2) for q in o.dimensions]) for o in obs])
    for o in obs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/Wardrobe_{CC}.fbx", use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    if os.environ.get("WARDROBE_BLEND"): bpy.ops.wm.save_as_mainfile(filepath=os.environ["WARDROBE_BLEND"] + f"/{CC}.blend")
