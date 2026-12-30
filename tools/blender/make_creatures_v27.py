"""The three creatures v0.27 added, modelled, painted, rigged and animated here (no third-party parts):

    PowerStrip    a power strip standing on eight plug-tipped cables
    BlanketGhost  a floating electric blanket with a face pushed up through it and two hands
    KettleWalker  an enamel kettle with lips and eyes on two bare legs

    blender -b --factory-startup -P tools/blender/make_creatures_v27.py -- <out dir> [preview dir] [Name ...]

PS1 look: big faces, a 256 px atlas of 64 px swatches. Metres, front -Y (Unity +Z), feet at z = 0. Slot 0 is the
painted skin, slot 1 whatever glows. Every rigid piece has a bone of its own, because the hitboxes are one convex
hull per bone (SkinnedHitboxes): a handle or a row of fingers in one bone would be a solid block.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT, PREVIEW, ONLY = ARGS[0], (ARGS + [None])[1], ARGS[2:]
FPS = 30
V = Vector


# ---------------------------------------------------------------- paint
class Atlas:
    """256 x 256, sixteen 64 px cells; painted top-left first."""
    def __init__(self, seed):
        self.px = np.zeros((256, 256, 3))
        self.r = np.random.default_rng(seed)

    def cell(self, cx, cy, w=1, h=1):
        return self.px[cy * 64:(cy + h) * 64, cx * 64:(cx + w) * 64]

    def fill(self, cx, cy, color, w=1, h=1, grain=0.05, blotch=0.06):
        c = self.cell(cx, cy, w, h)
        n = self.r.standard_normal(c.shape[:2]) * grain
        coarse = np.kron(self.r.standard_normal((h * 8, w * 8)), np.ones((8, 8))) * blotch
        c[:] = np.array(color)[None, None] * (1 + n + coarse)[..., None]
        return c

    def spots(self, c, color, count, size, soft=0.6):
        hh, ww = c.shape[:2]
        for _ in range(count):
            y, x, r = self.r.integers(hh), self.r.integers(ww), self.r.uniform(*size)
            yy, xx = np.mgrid[0:hh, 0:ww]
            m = ((xx - x) ** 2 + (yy - y) ** 2 < r * r) & (self.r.random((hh, ww)) < soft)
            c[m] = c[m] * 0.35 + np.array(color) * 0.65

    def save(self, name, path):
        img = bpy.data.images.new(name, 256, 256, alpha=False)
        out = np.ones((256, 256, 4))
        out[..., :3] = np.clip(self.px[::-1], 0, 1)
        img.pixels = out.astype(np.float32).ravel()
        img.filepath_raw, img.file_format = path, "PNG"
        img.save()
        return img


# ---------------------------------------------------------------- mesh
class Model:
    def __init__(self, name):
        self.name, self.verts, self.faces, self.uvs, self.slots, self.w = name, [], [], [], [], []

    def v(self, p, bone):
        self.verts.append(tuple(p))
        self.w.append({bone: 1.0} if isinstance(bone, str) else bone)
        return len(self.verts) - 1

    def face(self, ids, uv, slot=0):
        self.faces.append(ids); self.uvs.append(uv); self.slots.append(slot)

    @staticmethod
    def uv(cell, u, v):
        cx, cy, w, h = (*cell, 1, 1)[:4] if len(cell) == 2 else cell
        m = 0.012
        return ((cx + m + (w - 2 * m) * u) / 4, 1 - (cy + m + (h - 2 * m) * (1 - v)) / 4)

    def loft(self, rings, bone, cell, slot=0, caps=(True, True), capcell=None, close=True):
        """rings: lists of points, all the same length, going counter-clockwise seen from the end they grow to."""
        n, k = len(rings[0]), len(rings)
        ids = [[self.v(p, bone if isinstance(bone, str) else bone[i]) for p in ring] for i, ring in enumerate(rings)]
        steps = n if close else n - 1
        for i in range(k - 1):
            for j in range(steps):
                a, b = j, (j + 1) % n
                q = [ids[i][a], ids[i][b], ids[i + 1][b], ids[i + 1][a]]
                self.face(q, [self.uv(cell, *c) for c in ((j / steps, i / (k - 1)), ((j + 1) / steps, i / (k - 1)), ((j + 1) / steps, (i + 1) / (k - 1)), (j / steps, (i + 1) / (k - 1)))], slot)
        for on, ring, flip in ((caps[0], ids[0], True), (caps[1], ids[-1], False)):
            if not on: continue
            uv = [self.uv(capcell or cell, 0.5 + 0.45 * math.cos(2 * math.pi * j / n), 0.5 + 0.45 * math.sin(2 * math.pi * j / n)) for j in range(n)]
            self.face(ring[::-1] if flip else list(ring), uv[::-1] if flip else uv, slot)

    def tube(self, points, radii, sides, bone, cell, slot=0, twist=0.0, squash=1.0, caps=(True, True)):
        points = [V(p) for p in points]
        rings, up = [], None
        for i, p in enumerate(points):
            d = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            if up is None: up = V((0, 0, 1)) if abs(d.z) < 0.9 else V((0, 1, 0))
            side = d.cross(up).normalized(); up = side.cross(d).normalized()
            r = radii[i] if isinstance(radii, (list, tuple)) else radii
            rings.append([p + side * (r * math.cos(a)) + up * (r * squash * math.sin(a)) for a in (twist + 2 * math.pi * j / sides for j in range(sides))])
        self.loft([r[::-1] for r in rings], bone, cell, slot, caps)

    def limb(self, points, radii, sides, bones, cell, **kw):
        """A tube in stiff pieces, one bone each: the pieces share their joint ring, so there is no gap."""
        for i, bone in enumerate(bones):
            r = radii if not isinstance(radii, (list, tuple)) else radii[i:i + 2]
            self.tube(points[i:i + 2], r, sides, bone, cell, **kw)
        for i, bone in enumerate(bones[1:], 1):       # a knuckle at each joint hides the seam when it bends
            r = (radii if not isinstance(radii, (list, tuple)) else radii[i]) * 1.02
            self.ball(points[i], (r, r, r), 6, 3, bone, cell)

    def ball(self, c, r, sides, rows, bone, cell, slot=0, axis=None):
        rot = V((0, 0, 1)).rotation_difference(V(axis)) if axis else Quaternion()
        rings = []
        for i in range(rows + 1):
            a = -math.pi / 2 + math.pi * i / rows
            rr = max(math.cos(a), 0.06)
            rings.append([V(c) + rot @ V((r[0] * rr * math.cos(b), r[1] * rr * math.sin(b), r[2] * math.sin(a))) for b in (2 * math.pi * j / sides for j in range(sides))])
        self.loft(rings, bone, cell, slot)

    def box(self, centre, size, bone, cell, slot=0, rot=None, chamfer=0.0, taper=1.0, fronts=None):
        """fronts: another cell for the face towards -Y."""
        x, y, z = (s / 2 for s in size)
        c = min(chamfer, x * 0.9, y * 0.9)
        out = [(-x + c, -y), (x - c, -y), (x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c)] if c else [(-x, -y), (x, -y), (x, y), (-x, y)]
        m = (rot or Matrix.Identity(3))
        rings = [[V(centre) + m @ V((px * s, py * s, pz)) for px, py in out] for pz, s in ((-z, 1.0), (z, taper))]
        start = len(self.faces)
        self.loft(rings, bone, cell, slot)
        if fronts is not None:
            self.uvs[start] = [self.uv(fronts, *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))]
        return m


# ---------------------------------------------------------------- rig, clips, export
AX = {"pitch": V((1, 0, 0)), "roll": V((0, 1, 0)), "yaw": V((0, 0, 1))}


def build(model, atlas, bones, clips):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    folder = os.path.join(OUT, model.name)
    os.makedirs(folder, exist_ok=True)
    img = atlas.save(model.name + "_Albedo", os.path.join(folder, model.name + "_Albedo.png"))

    me = bpy.data.meshes.new(model.name)
    me.from_pydata(model.verts, [], model.faces)
    layer = me.uv_layers.new(name="UVMap")
    i = 0
    for p, uv, slot in zip(me.polygons, model.uvs, model.slots):
        p.material_index = slot
        for c in uv:
            layer.data[i].uv = c; i += 1
    for k, name in enumerate(("Skin", "Glow")):
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image, tex.interpolation = img, "Closest"
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        mat.node_tree.links.new(tex.outputs[0], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 1.0
        if k:
            mat.node_tree.links.new(tex.outputs[0], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 2.5
        if k == 0 or 1 in model.slots: me.materials.append(mat)
    mesh = bpy.data.objects.new(model.name, me)
    scene.collection.objects.link(mesh)

    data = bpy.data.armatures.new(model.name + "_Rig")
    arm = bpy.data.objects.new(model.name + "_Rig", data)
    scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for name, head, tail, parent in bones:
        b = data.edit_bones.new(name)
        b.head, b.tail = V(head), V(tail)
        if (b.tail - b.head).length < 0.02: b.tail = b.head + V((0, 0, 0.05))
        if parent: b.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    used = {b for w in model.w for b in w}
    missing = used - {b[0] for b in bones}
    assert not missing, missing
    for b in bones:
        if b[0] in used: mesh.vertex_groups.new(name=b[0])
    for i, w in enumerate(model.w):
        for b, x in w.items(): mesh.vertex_groups[b].add([i], x, "REPLACE")
    mesh.parent = arm
    mesh.modifiers.new("Armature", "ARMATURE").object = arm

    for pb in arm.pose.bones: pb.rotation_mode = "QUATERNION"

    def rest():
        for pb in arm.pose.bones:
            pb.rotation_quaternion, pb.location, pb.scale = Quaternion(), V(), V((1, 1, 1))

    def pose(items):
        rest()
        for bone, rots, loc in items:
            pb = arm.pose.bones[bone]
            inv = pb.bone.matrix_local.to_3x3().inverted()
            q = Quaternion()
            for axis, deg in rots:
                a = AX[axis] if isinstance(axis, str) else V(axis)
                q = Quaternion((inv @ a).normalized(), math.radians(deg)) @ q
            pb.rotation_quaternion, pb.location = q, inv @ V(loc)

    arm.animation_data_create()
    for name, (seconds, fn) in clips.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        arm.animation_data.action = act
        frames = max(2, round(seconds * FPS))
        for f in list(range(0, frames, 3)) + [frames]:
            pose(fn((f % frames) / frames))
            for pb in arm.pose.bones:
                pb.keyframe_insert("rotation_quaternion", frame=f)
                pb.keyframe_insert("location", frame=f)
        act.frame_range = (0, frames)
        track = arm.animation_data.nla_tracks.new()
        track.name = name
        track.strips.new(name, 0, act).name = name
        arm.animation_data.action = None
    rest()
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True); mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm
    fbx = os.path.join(folder, model.name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", add_leaf_bones=False, bake_anim=True, bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
        path_mode="COPY", embed_textures=False, mesh_smooth_type="FACE")
    print("BUILT", model.name, len(me.vertices), "verts", len(me.polygons), "faces", len(bones), "bones", list(clips))
    for track in arm.animation_data.nla_tracks: track.mute = True
    if PREVIEW: preview(model.name, pose, clips, scene)


def preview(name, pose, clips, scene):
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light, scene.display.shading.color_type = "STUDIO", "TEXTURE"
    scene.display.shading.show_cavity = True
    scene.render.resolution_x = scene.render.resolution_y = 480
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.lens = 42
    shots = [("front", (1.1, -2.9, 1.7), None, 0), ("side", (3.0, -0.3, 1.1), None, 0), ("back", (-1.6, 2.6, 1.8), None, 0)]
    shots += [("face", (0.25, -1.5, 1.75), None, 0)]
    shots += [(c, (1.6, -2.7, 1.5), c, 0.3) for c in clips if c != "Idle"]
    for tag, at, clip, t in shots:
        pose(clips[clip][1](t) if clip else [])
        cam.location = at
        cam.rotation_euler = (V((0, 0, 0.75)) - V(at)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW, f"{name}_{tag}.png")
        bpy.ops.render.render(write_still=True)


def bump(t, a, b):
    """0 outside a..b, one smooth hump inside."""
    return math.sin(math.pi * (t - a) / (b - a)) if a < t < b else 0.0


# ---------------------------------------------------------------- the power strip
def power_strip():
    A = Atlas(3)
    cream = (0.72, 0.67, 0.53)
    c = A.fill(0, 0, cream, 2, 2); A.spots(c, (0.42, 0.34, 0.22), 60, (1, 5), 0.25)
    c[:, :3] *= 0.8; c[:, -3:] *= 0.8
    o = A.fill(2, 0, (0.76, 0.71, 0.57))                          # one outlet
    yy, xx = np.mgrid[0:64, 0:64]
    d = np.maximum(np.maximum(abs(xx - 31.5), abs(yy - 31.5)), (abs(xx - 31.5) + abs(yy - 31.5)) * 0.74)
    o[(d > 24) & (d < 28)] *= 0.55
    for x in (21, 39): o[16:34, x:x + 5] = (0.07, 0.06, 0.05)
    o[42:51, 28:36] = (0.07, 0.06, 0.05); o[50:53, 30:34] = (0.07, 0.06, 0.05)
    s = A.fill(3, 0, (0.95, 0.16, 0.07), grain=0.08); s[:32] *= 1.25; s[30:34] *= 0.45; s[:4] = s[-4:] = 0.1
    A.fill(2, 1, (0.55, 0.55, 0.54), grain=0.1)                   # prongs
    p = A.fill(3, 1, (0.66, 0.6, 0.46)); p[8:56, 8:12] *= 0.6; p[8:56, 52:56] *= 0.6; p[8:12, 8:56] *= 0.6; p[52:56, 8:56] *= 0.6; p[20:44, 20:44] *= 0.85
    A.fill(0, 2, (0.1, 0.09, 0.08))
    CREAM, OUTLET, RED, METAL, PLUG, DARK = (0, 0, 2, 2), (2, 0), (3, 0), (2, 1), (3, 1), (0, 2)

    m = Model("PowerStrip")
    bones = [("Root", (0, 0, 0), (0, 0, 0.1), None), ("Body", (0, 0, 0.4), (0, 0.1, 1.5), "Root")]
    lean = Matrix.Rotation(math.radians(-9), 3, "X")              # leaning back a little
    base = V((0, 0.02, 0.4))
    at = lambda x, y, z: base + lean @ V((x, y, z))
    m.box(at(0, 0, 0.56), (0.31, 0.2, 1.12), "Body", CREAM, rot=lean, chamfer=0.035)
    for i in range(5): m.box(at(0, -0.105, 0.13 + i * 0.172), (0.2, 0.016, 0.158), "Body", CREAM, rot=lean, fronts=OUTLET)
    m.box(at(0, -0.105, 1.01), (0.19, 0.02, 0.13), "Body", DARK, rot=lean)
    m.box(at(0, -0.121, 1.01), (0.14, 0.024, 0.085), "Body", RED, slot=1, rot=lean @ Matrix.Rotation(math.radians(8), 3, "X"))
    stump = [at(0, 0.02, 1.11), at(0, 0.03, 1.24), at(0, 0.14, 1.31), at(0, 0.24, 1.2), at(0, 0.26, 1.06)]
    names = ["Cord%d" % i for i in range(4)]
    m.limb(stump, 0.032, 4, names, CREAM)
    for i, n in enumerate(names): bones.append((n, stump[i], stump[i + 1], names[i - 1] if i else "Body"))

    legs = []
    for i in range(8):
        a = math.radians(-90 + 22.5 + i * 45)
        d = V((math.cos(a), math.sin(a), 0))
        s = 0.94 + 0.12 * (i % 3 == 1)
        pts = [V((0, 0.02, 0.43)) + d * 0.08, d * 0.33 * s + V((0, 0, 0.56)), d * 0.55 * s + V((0, 0, 0.2)), d * 0.62 * s + V((0, 0, 0.075))]
        n = ["Leg%d%s" % (i, k) for k in "ABC"]
        m.limb(pts, 0.031, 4, n, CREAM, twist=math.pi / 4)
        yaw = Matrix.Rotation(a + math.pi / 2, 3, "Z")
        m.box(pts[3] + d * 0.065, (0.105, 0.14, 0.095), n[2] + "Plug", PLUG, rot=yaw, chamfer=0.02)
        for k in (-1, 1): m.box(pts[3] + d * 0.17 + yaw @ V((k * 0.026, 0, 0)), (0.01, 0.075, 0.034), n[2] + "Pin%d" % (k > 0), METAL, rot=yaw)
        bones += [(n[0], pts[0], pts[1], "Body"), (n[1], pts[1], pts[2], n[0]), (n[2], pts[2], pts[3], n[1]), (n[2] + "Plug", pts[3], pts[3] + d * 0.13, n[2])]
        bones += [(n[2] + "Pin%d" % k, pts[3] + d * 0.13, pts[3] + d * 0.2, n[2] + "Plug") for k in (0, 1)]
        legs.append((n, d, V((-d.y, d.x, 0))))
    # `side` is the axis that lifts a leg: turning about it by a negative angle raises the tip

    def crawl(t, lift, swing, bob, tilt):
        out = [("Body", [("roll", tilt * math.sin(2 * math.pi * t)), ("pitch", -tilt)], (0, 0, bob * abs(math.sin(2 * math.pi * t))))]
        for i, (n, d, side) in enumerate(legs):
            ph = (t + (0.5 if i % 2 else 0)) % 1
            up = max(0.0, math.sin(2 * math.pi * ph))
            turn = swing * math.cos(2 * math.pi * ph) * (1 if d.x > 0 else -1)
            out += [(n[0], [("yaw", turn), (side, -lift * up)], (0, 0, 0)), (n[1], [(side, lift * 0.5 * up)], (0, 0, 0))]
        return out

    def idle(t):
        s = math.sin(2 * math.pi * t)
        out = [("Body", [("roll", 2.5 * s), ("yaw", 4 * math.sin(2 * math.pi * t + 1))], (0, 0, 0.012 * s))]
        for i, (n, d, side) in enumerate(legs):
            k = bump((t + i * 0.37) % 1, 0, 0.18)
            out.append((n[1], [(side, -14 * k)], (0, 0, 0)))
        return out

    def attack(t):
        k = bump(t, 0.1, 0.8)
        out = [("Body", [("pitch", 26 * k)], (0, -0.12 * k, 0.05 * k))]
        for i in (0, 7):
            n, d, side = legs[i]
            out += [(n[0], [(side, -55 * k)], (0, 0, 0)), (n[1], [(side, -45 * k)], (0, 0, 0))]
        return out

    def plug(t):                                                  # two front plugs up in a socket, sucking
        s = math.sin(2 * math.pi * t)
        out = [("Body", [("pitch", 8 + 3 * s), ("roll", 3 * math.sin(4 * math.pi * t))], (0, -0.05, 0.02 * s))]
        for i in (0, 7):
            n, d, side = legs[i]
            out += [(n[0], [(side, -48 + 3 * s)], (0, 0, 0)), (n[1], [(side, -52)], (0, 0, 0)), (n[2], [(side, -15 + 4 * s)], (0, 0, 0))]
        return out

    build(m, A, bones, {"Idle": (2.4, idle), "Walk": (0.9, lambda t: crawl(t, 34, 16, 0.02, 3)), "Chase": (0.5, lambda t: crawl(t, 44, 22, 0.05, 7)),
                        "Attack": (0.7, attack), "Plug": (0.8, plug)})


# ---------------------------------------------------------------- the blanket
def blanket_ghost():
    A = Atlas(5)
    yy, xx = np.mgrid[0:128, 0:128]
    red, light, dark = np.array((0.5, 0.09, 0.08)), np.array((0.74, 0.64, 0.47)), np.array((0.3, 0.05, 0.05))
    band = lambda q: np.where((q // 16) % 2 == 0, 1.0, 0.0)
    mix = (band(xx) + band(yy)) / 2
    c = A.cell(0, 0, 2, 2)
    c[:] = red + (light - red) * mix[..., None]
    c[((xx % 32) == 7) | ((yy % 32) == 7)] = dark
    c[((xx % 32) == 24) | ((yy % 32) == 24)] *= 1.18
    c *= (1 + A.r.standard_normal((128, 128)) * 0.07)[..., None]
    A.spots(c, (0.25, 0.14, 0.1), 14, (2, 6), 0.25)
    s = A.fill(2, 0, (0.72, 0.5, 0.42), grain=0.05); A.spots(s, (0.55, 0.28, 0.25), 12, (2, 6), 0.3)
    A.fill(3, 0, (1.0, 0.36, 0.14), grain=0.04, blotch=0.03)
    A.fill(2, 1, (0.66, 0.6, 0.48))
    b = A.fill(3, 1, (0.6, 0.55, 0.44)); b[8:30, 8:34] = (0.09, 0.09, 0.08); b[12:26, 12:18] = b[12:26, 23:29] = (0.75, 0.2, 0.1)
    kx, ky = np.mgrid[0:64, 0:64][::-1]; b[(kx - 46) ** 2 + (ky - 38) ** 2 < 110] = (0.25, 0.24, 0.23); b[28:38, 45:47] = 0.8
    u = A.fill(0, 2, (0.5, 0.42, 0.33), 2, 2); u[:] *= (0.85 + 0.15 * band(np.mgrid[0:128, 0:128][1] // 2))[..., None]
    CLOTH, SKIN, WIRE, CORD, DIAL, UNDER = (0, 0, 2, 2), (2, 0), (3, 0), (2, 1), (3, 1), (0, 2, 2, 2)

    m = Model("BlanketGhost")
    HX, HY, Z = 0.72, 0.56, 0.92
    NX, NY = 20, 16
    CX, CY = 5, 4                                                 # bones across the cloth
    g = lambda x, y, a, b, sx, sy: math.exp(-((x - a) / sx) ** 2 - ((y - b) / sy) ** 2)

    def relief(x, y):
        h = 0.085 * g(x, y, 0, -0.2, 0.036, 0.07) + 0.04 * g(x, y, 0, -0.08, 0.14, 0.035)            # nose, brow
        h -= 0.055 * (g(x, y, 0.078, -0.145, 0.045, 0.035) + g(x, y, -0.078, -0.145, 0.045, 0.035))  # sockets
        h += 0.045 * (g(x, y, 0, -0.29, 0.08, 0.018) + g(x, y, 0, -0.345, 0.07, 0.018)) - 0.035 * g(x, y, 0, -0.318, 0.07, 0.012)
        return h + 0.05 * g(x, y, 0, -0.41, 0.07, 0.035)

    def height(x, y):
        """The face looks up and forward: brow, nose, mouth and chin come down the front slope of the dome."""
        h = 0.25 * g(x, y, 0, -0.02, 0.26, 0.27) + relief(x / 1.25, y / 1.2)
        edge = max(abs(x) / HX, abs(y) / HY)
        h += 0.05 * math.sin(x * 7 + 1) * edge * edge + 0.045 * math.sin(y * 8 + x * 3) * edge * edge
        h += 0.13 * max(0, abs(x) / HX + abs(y) / HY - 1.25) - 0.05 * edge
        return Z + h

    # the folds' own shadows, painted in: the check pattern would swallow the face otherwise
    q, e = lambda a, b: relief(a / 1.25, b / 1.2), 0.02
    for row in range(128):
        for col in range(128):
            x, y = -HX + (col + 0.5) / 128 * 2 * HX, HY - (row + 0.5) / 128 * 2 * HY
            hollow = (q(x - e, y) + q(x + e, y) + q(x, y - e) + q(x, y + e)) / 4 - q(x, y)
            slope = q(x, y + e) - q(x, y - e)                     # what faces the front edge lies in its own shade
            c[row, col] *= max(0.2, min(1.35, 1 - 34 * hollow - 5 * slope - 9 * max(0, -q(x, y))))

    name = lambda i, j: "Cloth%d%d" % (i, j)
    cx = lambda i: -HX + (i + 0.5) * 2 * HX / CX
    cy = lambda j: -HY + (j + 0.5) * 2 * HY / CY

    def weights(x, y):
        fx, fy = (x + HX) / (2 * HX) * CX - 0.5, (y + HY) / (2 * HY) * CY - 0.5
        i, j = max(0, min(CX - 2, math.floor(fx))), max(0, min(CY - 2, math.floor(fy)))
        # smooth where it bends, but most of each patch stays with its own bone (tight hulls)
        k = lambda q: max(0.0, min(1.0, (q - 0.5) * 2.2 + 0.5))
        tx, ty = k(fx - i), k(fy - j)
        w = {(i, j): (1 - tx) * (1 - ty), (i + 1, j): tx * (1 - ty), (i, j + 1): (1 - tx) * ty, (i + 1, j + 1): tx * ty}
        return {name(*q): v for q, v in w.items() if v > 0.02}

    px = lambda i: -HX + 2 * HX * i / NX
    # rows are packed tighter over the face
    ys = [-HY, -0.525, -0.49, -0.455, -0.414, -0.382, -0.348, -0.306, -0.258, -0.204, -0.15, -0.096, 0.0, 0.1, 0.22, 0.38, HY]
    xs = [-HX, -0.62, -0.5, -0.38, -0.28, -0.23, -0.165, -0.105, -0.055, -0.022, 0.022, 0.055, 0.105, 0.165, 0.23, 0.28, 0.38, 0.5, 0.62, HX]
    top = [[m.v((x, y, height(x, y)), weights(x, y)) for x in xs] for y in ys]
    low = [[m.v((x, y, height(x, y) - 0.022), weights(x, y)) for x in xs] for y in ys]
    uv = lambda x, y, cell: Model.uv(cell, (x + HX) / (2 * HX), (y + HY) / (2 * HY))
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            q = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))
            m.face([top[b][a] for a, b in q], [uv(xs[a], ys[b], CLOTH) for a, b in q])
            m.face([low[b][a] for a, b in q[::-1]], [uv(xs[a], ys[b], UNDER) for a, b in q[::-1]])
    rim = [(i, 0) for i in range(len(xs) - 1)] + [(len(xs) - 1, j) for j in range(len(ys) - 1)] + [(i, len(ys) - 1) for i in range(len(xs) - 1, 0, -1)] + [(0, j) for j in range(len(ys) - 1, 0, -1)]
    for k, (a, b) in enumerate(rim):
        c2, d2 = rim[(k + 1) % len(rim)]
        m.face([low[b][a], low[d2][c2], top[d2][c2], top[b][a]], [uv(xs[a], ys[b], CLOTH)] * 4)
    # the heating wire, sewn in along the edge
    ins = 0.06
    line = [(x, -HY + ins) for x in np.linspace(-HX + ins, HX - ins, 13)] + [(HX - ins, y) for y in np.linspace(-HY + ins, HY - ins, 11)[1:]]
    line += [(-x, -y) for x, y in line[1:]]
    line = [p for k, p in enumerate(line) if k == 0 or p != line[k - 1]]
    if line[-1] == line[0]: line.pop()
    for k, p in enumerate(line):
        q = line[(k + 1) % len(line)]
        d = V((q[0] - p[0], q[1] - p[1])).normalized() * 0.011
        ids = [m.v((x, y, height(x, y) + 0.006), weights(x, y)) for x, y in ((p[0] + d.y, p[1] - d.x), (q[0] + d.y, q[1] - d.x), (q[0] - d.y, q[1] + d.x), (p[0] - d.y, p[1] + d.x))]
        m.face(ids, [Model.uv(WIRE, *c) for c in ((0, 0), (1, 0), (1, 1), (0, 1))], 1)

    bones = [("Root", (0, 0, 0), (0, 0, 0.1), None), ("Body", (0, 0, Z), (0, 0, Z + 0.2), "Root")]
    for i in range(CX):
        for j in range(CY):
            h = V((cx(i), cy(j), height(cx(i), cy(j))))
            bones.append((name(i, j), h, h + V((0, 0, 0.1)), "Body"))
    for s, side in ((1, "L"), (-1, "R")):
        w = V((s * 0.38, -0.05, height(s * 0.38, -0.05) + 0.045))
        d = V((s * 0.12, -1, -0.12)).normalized()
        rot = Matrix.Rotation(math.radians(s * 7), 3, "Z") @ Matrix.Rotation(math.radians(9), 3, "X")
        hand = "Hand" + side
        m.box(w + d * 0.027, (0.1, 0.12, 0.06), hand, SKIN, rot=rot, chamfer=0.012)
        m.box(w + d * 0.128, (0.155, 0.14, 0.054), hand, SKIN, rot=rot, chamfer=0.014)
        bones.append((hand, w, w + d * 0.12, "Body"))
        right = rot @ V((1, 0, 0))
        for f in range(5):
            thumb = f == 4
            off = right * ((-0.058 + f * 0.0385) if not thumb else -s * 0.084)
            dd = (d + right * ((f - 1.5) * 0.13 if not thumb else -s * 0.95)).normalized()
            p0 = w + off + d * (0.19 if not thumb else 0.1)
            ln = (0.115, 0.135, 0.13, 0.108, 0.1)[f if s < 0 else (3 - f if f < 4 else 4)]
            p1, p2 = p0 + dd * ln * 0.55 + V((0, 0, 0.016)), p0 + dd * ln + V((0, 0, -0.04))
            n = "%sF%d" % (hand, f)
            m.limb([p0, p1, p2], [0.021, 0.0195, 0.015], 5, [n + "A", n + "B"], SKIN)
            bones += [(n + "A", p0, p1, hand), (n + "B", p1, p2, n + "A")]
    cord = [V((0.1, -0.2, height(0.1, -0.2) - 0.12)), V((0.12, -0.24, 0.7)), V((0.17, -0.32, 0.42)), V((0.22, -0.42, 0.24))]
    n = ["Cord0", "Cord1", "Cord2"]
    m.limb(cord, 0.016, 5, n, CORD)
    m.box(cord[3] + V((0.02, -0.07, -0.05)), (0.13, 0.19, 0.075), "Dial", CORD, chamfer=0.012)
    # (the dial's picture lies on its top face)
    m.uvs[-1] = [Model.uv(DIAL, 0.5 + 0.5 * x, 0.5 + 0.5 * y) for x, y in ((-0.8, -1), (0.8, -1), (1, -0.85), (1, 0.85), (0.8, 1), (-0.8, 1), (-1, 0.85), (-1, -0.85))]
    bones += [(n[0], cord[0], cord[1], "Body"), (n[1], cord[1], cord[2], n[0]), (n[2], cord[2], cord[3], n[1]), ("Dial", cord[3], cord[3] + V((0, -0.1, -0.05)), n[2])]

    def wave(t, amount, speed=1, lean=0.0, lift=0.04):
        s = 2 * math.pi * t
        out = [("Body", [("pitch", lean), ("roll", 3 * math.sin(s))], (0, 0, lift * math.sin(s)))]
        for i in range(CX):
            for j in range(CY):
                x, y = cx(i), cy(j)
                e = (abs(x) / HX) ** 2 + (abs(y) / HY) ** 2
                ph = s * speed + x * 3 + y * 4
                out.append((name(i, j), [("roll", amount * 9 * e * math.cos(ph)), ("pitch", amount * 7 * e * math.sin(ph))], (0, 0, amount * 0.05 * e * math.sin(ph))))
        for k, c in enumerate(n): out.append((c, [("pitch", 7 * math.sin(s - k)), ("roll", 6 * math.cos(s - k))], (0, 0, 0)))
        for h, q in (("HandL", 0), ("HandR", 2)): out.append((h, [("pitch", 5 * math.sin(s * speed + q))], (0, 0, 0)))
        return out

    def attack(t):
        k = bump(t, 0.05, 0.9)
        out = wave(t, 1.2, 2, 30 * k)
        for h in ("HandL", "HandR"): out.append((h, [("pitch", -40 * k)], (0, -0.1 * k, 0.12 * k)))
        return out

    def wrap(t):
        """Thrown over somebody: the middle stays on top, the edges hang down round them and squeeze."""
        s = math.sin(2 * math.pi * t)
        out = []
        for i in range(CX):
            for j in range(CY):
                x, y = cx(i), cy(j)
                r, a = math.hypot(x, y), math.atan2(y, x)
                over = max(0.0, r - 0.26)
                fall = min(1.0, over / 0.2)
                rr = min(r, 0.26 + over * 0.42) + 0.012 * s * fall
                target = V((math.cos(a) * rr, math.sin(a) * rr, Z + 0.1 - over * 1.35))
                out.append((name(i, j), [((-math.sin(a), math.cos(a), 0), 74 * fall)], target - V((x, y, height(x, y)))))
        for h, sx in (("HandL", 1), ("HandR", -1)): out.append((h, [("pitch", 70 + 8 * s), ("yaw", -14 * sx)], (-0.12 * sx, -0.24, -0.16)))
        for k, c in enumerate(n): out.append((c, [("pitch", 5 * math.sin(2 * math.pi * t - k))], (0, -0.18 if k == 0 else 0, 0)))
        return out

    build(m, A, bones, {"Idle": (2.8, lambda t: wave(t, 1)), "Walk": (1.4, lambda t: wave(t, 1.5, 1, 9)), "Chase": (0.8, lambda t: wave(t, 2, 1, 18)),
                        "Attack": (0.7, attack), "Wrap": (0.9, wrap)})


# ---------------------------------------------------------------- the kettle
def kettle_walker():
    A = Atlas(9)
    c = A.fill(0, 0, (0.62, 0.55, 0.45), 2, 2, grain=0.07, blotch=0.08)
    A.spots(c, (0.45, 0.3, 0.18), 110, (1, 3), 0.7)
    ramp = np.linspace(0, 1, 128)[:, None]
    rust = A.r.random((128, 128)) < np.clip((ramp - 0.62) * 1.7, 0, 0.8) * np.kron(A.r.random((1, 16)), np.ones((128, 8)))
    c[rust] = c[rust] * 0.35 + np.array((0.36, 0.17, 0.07)) * 0.65
    for x in A.r.integers(0, 120, 7): c[int(A.r.integers(60, 90)):, x:x + 5] *= np.array((0.75, 0.58, 0.45))
    c[-5:] *= 0.4
    s = A.fill(2, 0, (0.62, 0.38, 0.31), grain=0.08); A.spots(s, (0.45, 0.2, 0.18), 24, (1, 5), 0.35)
    l = A.fill(3, 0, (0.72, 0.28, 0.27), grain=0.07); l[28:36] *= 0.75
    w = A.fill(2, 1, (0.2, 0.2, 0.2), grain=0.06); w[:22] *= 1.35; w[20:23] = 0.42; w[44:] *= 0.75
    e = A.fill(3, 1, (0.78, 0.7, 0.62), grain=0.03)
    ey, ex = np.mgrid[0:64, 0:64]; d = np.hypot(ex - 31.5, ey - 31.5)
    vein = (d > 14) & (np.sin(np.arctan2(ey - 31.5, ex - 31.5) * 9 + d * 0.3) > 0.88); e[vein] = (0.65, 0.22, 0.18)
    e[d < 15] = (0.32, 0.36, 0.35); e[(d > 13) & (d < 15)] = (0.12, 0.13, 0.13); e[d < 7] = 0.02; e[25:29, 34:38] = 0.95
    A.fill(0, 2, (0.13, 0.09, 0.07)); h = A.fill(1, 2, (0.5, 0.46, 0.42), grain=0.09); A.spots(h, (0.38, 0.26, 0.17), 12, (1, 4), 0.5)
    n = A.fill(2, 2, (0.7, 0.52, 0.42))
    ENAMEL, SKIN, LIP, WINDOW, EYE, DARK, GREY, NAIL = (0, 0, 2, 2), (2, 0), (3, 0), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2)

    m = Model("KettleWalker")
    circle = lambda r, z, k=14, y=0.0: [V((r * math.cos(2 * math.pi * (j + 0.5) / k - math.pi / 2), r * math.sin(2 * math.pi * (j + 0.5) / k - math.pi / 2) + y, z)) for j in range(k)]
    Z0, Z1, R0, R1 = 0.56, 1.2, 0.325, 0.245
    m.loft([circle(R0 - 0.05, Z0 - 0.045), circle(R0, Z0)], "Body", DARK)
    m.loft([circle(R0 + (R1 - R0) * k / 4, Z0 + (Z1 - Z0) * k / 4) for k in range(5)], "Body", ENAMEL, caps=(False, True))
    m.loft([circle(R1 + 0.012, Z1), circle(R1 + 0.012, Z1 + 0.022)], "Lid", DARK)
    m.loft([circle(R1, Z1 + 0.022), circle(R1 * 0.84, Z1 + 0.08), circle(R1 * 0.52, Z1 + 0.122), circle(0.05, Z1 + 0.142)], "Lid", ENAMEL)
    m.loft([circle(0.032, Z1 + 0.14, 8), circle(0.034, Z1 + 0.168, 8), circle(0.062, Z1 + 0.18, 8), circle(0.058, Z1 + 0.205, 8)], "Knob", ENAMEL)
    # the spout: a wedge poured forward out of the wall, its lip dark inside
    rad = lambda z: R0 + (R1 - R0) * (z - Z0) / (Z1 - Z0)
    back = [V((x, -rad(z) + 0.05, z)) for x, z in ((-0.11, 1.19), (0.11, 1.19), (0.075, 1.02), (0, 0.93), (-0.075, 1.02))]
    tip = [V((x, y, z)) for x, y, z in ((-0.045, -0.42, 1.205), (0.045, -0.42, 1.205), (0.032, -0.395, 1.165), (0, -0.375, 1.13), (-0.032, -0.395, 1.165))]
    m.loft([back, tip], "Spout", ENAMEL, caps=(False, True), capcell=DARK)
    m.loft([[p + V((0, 0.004, 0.012)) for p in (V((-0.034, -0.41, 1.196)), V((0.034, -0.41, 1.196)), V((0.09, -0.25, 1.192)), V((-0.09, -0.25, 1.192)))], [p + V((0, 0.004, 0.016)) for p in (V((-0.03, -0.405, 1.196)), V((0.03, -0.405, 1.196)), V((0.085, -0.25, 1.192)), V((-0.085, -0.25, 1.192)))]], "Spout", DARK)
    # lips, pouting out under it: a fat ring in four pieces, so the hulls leave the mouth open
    mouth = V((0, -0.35, 0.93))
    for q, bone in enumerate(("LipTop", "LipL", "LipLow", "LipR")):
        rings = []
        for k in range(4):
            a = math.radians(45 + q * 90 - (0 if k else 0) + k * 30)
            dirv = V((math.cos(a), 0, math.sin(a)))
            fat = 0.034 if q in (0, 2) else 0.026
            dip = -0.012 if (q == 0 and k in (1, 2)) else 0.0
            c0 = mouth + V((dirv.x * 0.07, -0.02, dirv.z * 0.048 + dip * 0.5))
            rings.append([c0 + dirv * (fat * math.cos(b)) + V((0, -1, 0)) * (fat * 1.15 * math.sin(b)) for b in (2 * math.pi * j / 6 for j in range(6))])
        m.loft(rings, bone, LIP)
    m.loft([[mouth + V((x, y, z)) for x, z in ((-0.085, 0.0), (-0.05, -0.055), (0.05, -0.055), (0.085, 0.0), (0.05, 0.055), (-0.05, 0.055))] for y in (0.1, 0.005)], "Muzzle", SKIN, capcell=DARK)
    # a water window on each side with an eye floating in it
    for s, side in ((1, "L"), (-1, "R")):
        z0, z1 = 0.68, 1.1
        out = [(-0.06, z0 + 0.03), (-0.035, z0), (0.035, z0), (0.06, z0 + 0.03), (0.06, z1 - 0.05), (0.035, z1), (-0.035, z1), (-0.06, z1 - 0.05)]
        face = lambda y, z, o, k: V((s * (rad(z) + o), y * k - 0.02, 0.89 + (z - 0.89) * k))
        frame = [[face(y, z, o, k) for y, z in out] for o, k in ((-0.03, 1.12), (0.008, 1.12))]
        pane = [[face(y, z, o, k) for y, z in out] for o, k in ((0.0, 1.0), (0.012, 1.0))]
        if s > 0: frame, pane = frame, pane
        else: frame, pane = [r[::-1] for r in frame], [r[::-1] for r in pane]
        m.loft(frame, "Window" + side, DARK)
        st = len(m.uvs)
        m.loft(pane, "Window" + side, WINDOW)
        ring = out if s > 0 else out[::-1]
        m.uvs[-1] = [Model.uv(WINDOW, 0.5 + y / 0.13, (z - z0) / (z1 - z0)) for y, z in ring]
        z = 0.87
        look = V((s, -0.35, 0)).normalized()
        cen = V((s * (rad(z) - 0.008), -0.02, z))
        m.ball(cen, (0.068, 0.068, 0.068), 10, 6, "Eye" + side, EYE, axis=look)
        # the iris is painted on the pole that looks out: planar UVs from that way
        rot = V((0, 0, 1)).rotation_difference(look)
        rx, ry = rot @ V((1, 0, 0)), rot @ V((0, 1, 0))
        for k in range(len(m.faces) - (6 * 10 + 2), len(m.faces)):
            m.uvs[k] = [Model.uv(EYE, 0.5 + (V(m.verts[i]) - cen).dot(rx) / 0.15, 0.5 + (V(m.verts[i]) - cen).dot(ry) / 0.15) for i in m.faces[k]]
    grip = [V((0, 0.24, 1.13)), V((0, 0.37, 1.15)), V((0, 0.45, 1.05)), V((0, 0.45, 0.86)), V((0, 0.4, 0.73)), V((0, 0.28, 0.67))]
    gn = ["Grip%d" % i for i in range(5)]
    m.limb(grip, [0.036, 0.04, 0.042, 0.04, 0.036, 0.034], 7, gn, GREY)
    bones = [("Root", (0, 0, 0), (0, 0, 0.1), None), ("Body", (0, 0, Z0), (0, 0, Z1), "Root"), ("Lid", (0, 0.2, Z1), (0, 0, Z1 + 0.1), "Body"), ("Knob", (0, 0, Z1 + 0.14), (0, 0, Z1 + 0.2), "Lid"),
             ("Spout", (0, -0.25, 1.08), (0, -0.42, 1.2), "Body"), ("Muzzle", mouth + V((0, 0.1, 0)), mouth, "Body")]
    bones += [(q, mouth, mouth + V((0, -0.05, 0)), "Muzzle") for q in ("LipTop", "LipL", "LipLow", "LipR")]
    for s, side in ((1, "L"), (-1, "R")):
        bones += [("Window" + side, (s * 0.25, -0.02, 0.7), (s * 0.25, -0.02, 1.0), "Body"), ("Eye" + side, (s * 0.27, -0.02, 0.87), (s * 0.33, -0.04, 0.87), "Window" + side)]
    bones += [(g, grip[i], grip[i + 1], "Body") for i, g in enumerate(gn)]
    for s, side in ((1, "L"), (-1, "R")):
        hip, knee, ankle = V((s * 0.13, 0.0, 0.56)), V((s * 0.2, -0.045, 0.31)), V((s * 0.215, 0.03, 0.085))
        n0, n1, n2 = "Thigh" + side, "Shin" + side, "Foot" + side
        m.tube([hip, hip.lerp(knee, 0.35), knee], [0.088, 0.075, 0.05], 7, n0, SKIN)
        m.ball(knee + V((0, -0.012, 0)), (0.052, 0.056, 0.055), 7, 4, n1, SKIN)
        m.tube([knee, knee.lerp(ankle, 0.35) + V((0, 0.018, 0)), ankle], [0.047, 0.052, 0.033], 7, n1, SKIN)
        toe = V((s * 0.05, -1, 0)).normalized()
        sd = V((1, 0.05 * s, 0))
        m.loft([[ankle + V((0, 0.045, -0.04)) + sd * x + V((0, 0, z)) for x, z in ((0.036, -0.044), (0.03, 0.035), (-0.03, 0.035), (-0.036, -0.044))],
                [ankle + V((0, -0.03, -0.04)) + sd * x + V((0, 0, z)) for x, z in ((0.042, -0.044), (0.034, 0.045), (-0.034, 0.045), (-0.042, -0.044))],
                [ankle + toe * 0.14 + V((0, 0, -0.04)) + sd * x + V((0, 0, z)) for x, z in ((0.062, -0.044), (0.052, -0.006), (-0.052, 0.0), (-0.062, -0.044))]], n2, SKIN)
        bones += [(n0, hip, knee, "Body"), (n1, knee, ankle, n0), (n2, ankle, ankle + toe * 0.15, n1)]
        for f in range(5):
            big = f == 0
            x = -s * (0.047 - f * 0.024)
            r = 0.0195 if big else 0.0135 - 0.0008 * f
            p = ankle + toe * 0.135 + sd * x + V((0, 0, -0.085 + r + 0.002))
            ln = (0.06, 0.056, 0.05, 0.043, 0.034)[f]
            tn = "%sT%d" % (n2, f)
            m.tube([p, p + toe * ln * 0.7, p + toe * ln], [r, r, r * 0.6], 5, tn, SKIN)
            m.box(p + toe * ln * 0.72 + V((0, 0, r * 0.92)), (r * 1.2, 0.018, 0.005), tn, NAIL)
            bones.append((tn, p, p + toe * ln, n2))

    def step(t, stride, hop, sway, lean, lid=0.0):
        s, c = math.sin(2 * math.pi * t), math.cos(2 * math.pi * t)
        out = [("Body", [("roll", sway * s), ("pitch", lean)], (0, 0, hop * abs(c) - hop * 0.6)), ("Lid", [("pitch", -lid * abs(s))], (0, 0, 0))]
        for q, side in ((1, "L"), (-1, "R")):
            k = q * s
            up = max(0.0, q * c)
            out += [("Thigh" + side, [("pitch", -stride * k - 14 * up - lean)], (0, 0, 0)), ("Shin" + side, [("pitch", 34 * up + 4)], (0, 0, 0)), ("Foot" + side, [("pitch", stride * 0.6 * k - 12 * up)], (0, 0, 0))]
        return out

    def idle(t):
        s = math.sin(2 * math.pi * t)
        out = [("Body", [("roll", 2.5 * s)], (0, 0, 0.008 * s)), ("Lid", [("pitch", -3 * bump(t, 0.4, 0.55))], (0, 0, 0))]
        out += [("FootL", [("pitch", -10 * bump(t, 0.1, 0.3))], (0, 0, 0)), ("LipLow", [("pitch", 5 * s)], (0, 0, 0)), ("ThighL", [("roll", -2 * s)], (0, 0, 0)), ("ThighR", [("roll", -2 * s)], (0, 0, 0))]
        return out

    def boil(t):                                                  # shaking, lid rattling, mouth wide: the whistle
        s = math.sin(2 * math.pi * t)
        return [("Body", [("roll", 4 * math.sin(6 * math.pi * t)), ("pitch", -8 + 2 * s)], (0, 0, 0.02 * abs(math.sin(4 * math.pi * t)))), ("Lid", [("pitch", -11 * abs(math.sin(8 * math.pi * t)))], (0, 0, 0.02)),
                ("LipTop", [], (0, -0.012, 0.016)), ("LipLow", [], (0, -0.012, -0.018)), ("LipL", [], (0.012, -0.01, 0)), ("LipR", [], (-0.012, -0.01, 0))]

    build(m, A, bones, {"Idle": (2.2, idle), "Walk": (0.8, lambda t: step(t, 26, 0.03, 5, 4, 4)), "Chase": (0.5, lambda t: step(t, 40, 0.05, 8, 10, 10)), "Attack": (0.6, boil), "Boil": (0.6, boil)})


if __name__ == "__main__":                                        # make_creatures_v36.py borrows the tools above
    for name, make in (("PowerStrip", power_strip), ("BlanketGhost", blanket_ghost), ("KettleWalker", kettle_walker)):
        if not ONLY or name in ONLY: make()
