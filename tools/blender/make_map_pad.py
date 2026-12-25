# The Tab map's handheld pad and the paw that holds it (PlayerMapView.Pad.cs), modelled here and written to
# Assets/_Game/Resources/MapPad.bytes: a few meshes in Unity's axes, with vertex colours (baked ambient occlusion
# times each part's colour; alpha 1 marks skin that takes the player's colour). Written for this project.
# usage: blender --background --python make_map_pad.py -- <out.bytes> [preview_dir]
#
# Pad space (Blender): X right, Z up, the screen faces -Y (towards the player). Units are metres.
# The glass itself is not modelled: Unity lays the map on a quad (GLASS_* below must match PlayerMapView.Pad.cs).
import bpy, bmesh, sys, math, struct, os
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index("--") + 1:]
OUT = args[0]
PREVIEW = args[1] if len(args) > 1 else None

W, H, D = 0.30, 0.25, 0.036          # case
GLASS_W, GLASS_H, GLASS_UP = 0.216, 0.162, 0.018
FRONT = -D / 2

KHAKI = (0.36, 0.37, 0.27, 0.0)
CHARCOAL = (0.075, 0.078, 0.072, 0.0)
RUBBER = (0.04, 0.042, 0.04, 0.0)
METAL = (0.55, 0.56, 0.55, 0.0)
DARK = (0.012, 0.014, 0.012, 0.0)
SKIN = (0.93, 0.93, 0.93, 1.0)
CLAW = (0.88, 0.84, 0.74, 0.0)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def active(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def apply_all(o):
    active(o)
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)


def paint(o, color):
    me = o.data
    a = me.color_attributes.get("Base") or me.color_attributes.new("Base", "FLOAT_COLOR", "POINT")
    for i in range(len(me.vertices)):
        a.data[i].color = color
    return o


def rbox(name, w, d, h, r, er, at=(0, 0, 0), seg=8):
    """A box w (X) by d (Y) by h (Z): corners round by r seen from the front, every edge softened by er."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * w, v.co.y * d, v.co.z * h))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    o.location = at
    if r > 0:
        weight = me.attributes.new("bevel_weight_edge", "FLOAT", "EDGE")
        for e in me.edges:
            a, b = me.vertices[e.vertices[0]].co, me.vertices[e.vertices[1]].co
            weight.data[e.index].value = 1.0 if abs(a.x - b.x) < 1e-6 and abs(a.z - b.z) < 1e-6 else 0.0
        m = o.modifiers.new("round", "BEVEL")
        m.limit_method = "WEIGHT"
        m.width = min(r, w / 2 - 1e-4, h / 2 - 1e-4)
        m.segments = seg
    if er > 0:
        m = o.modifiers.new("soft", "BEVEL")
        m.limit_method = "ANGLE"
        m.angle_limit = math.radians(40)
        m.width = er
        m.segments = 3
    apply_all(o)
    return o


def cyl(name, radius, depth, at, axis="Y", verts=32, er=0.0, ridges=0):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=radius, radius2=radius, depth=depth)
    if ridges:
        for v in bm.verts:
            ang = math.atan2(v.co.y, v.co.x)
            rr = Vector((v.co.x, v.co.y)).length
            if rr > radius * 0.99:
                k = 1.0 - 0.07 * (0.5 + 0.5 * math.cos(ang * ridges))
                v.co.x *= k
                v.co.y *= k
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    if axis == "Y":
        o.rotation_euler = (math.radians(90), 0, 0)
    elif axis == "X":
        o.rotation_euler = (0, math.radians(90), 0)
    o.location = at
    if er > 0:
        m = o.modifiers.new("soft", "BEVEL")
        m.limit_method = "ANGLE"
        m.width = er
        m.segments = 2
    apply_all(o)
    active(o)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return o


def cut(target, cutter):
    m = target.modifiers.new("cut", "BOOLEAN")
    m.object = cutter
    m.operation = "DIFFERENCE"
    m.solver = "EXACT"
    apply_all(target)
    bpy.data.objects.remove(cutter, do_unlink=True)


def join(objs, name):
    active(objs[0])
    for o in objs:
        o.select_set(True)
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    o.data.name = name
    active(o)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o


# ---------------- the pad ----------------
parts = []
case = rbox("Case", W, D, H, 0.034, 0.006)
cut(case, rbox("CaseWell", GLASS_W + 0.026, 0.02, GLASS_H + 0.026, 0.016, 0.0, at=(0, FRONT, GLASS_UP)))
parts.append(paint(case, KHAKI))

# the dark face frame round the screen, standing a little proud of the case
frame = rbox("Frame", GLASS_W + 0.04, 0.004, GLASS_H + 0.04, 0.022, 0.0015, at=(0, FRONT - 0.0012, GLASS_UP))
cut(frame, rbox("FrameHole", GLASS_W + 0.012, 0.02, GLASS_H + 0.012, 0.012, 0.0, at=(0, FRONT, GLASS_UP)))
parts.append(paint(frame, CHARCOAL))
# the well floor behind the glass
parts.append(paint(rbox("WellFloor", GLASS_W + 0.024, 0.002, GLASS_H + 0.024, 0.015, 0.0, at=(0, FRONT + 0.0085, GLASS_UP)), DARK))

# rubber grips down both sides, ribbed
for side in (-1, 1):
    grip = rbox("Grip", 0.012, D + 0.004, 0.15, 0.005, 0.002, at=(side * (W / 2 - 0.003), 0, -0.012))
    parts.append(paint(grip, RUBBER))
    for k in range(9):
        parts.append(paint(rbox("Rib", 0.004, D - 0.004, 0.006, 0.0, 0.0012,
                                at=(side * (W / 2 + 0.0035), 0, -0.012 - 0.064 + k * 0.016)), RUBBER))

# screws in the four corners of the face
chin_z = (-H / 2 + (GLASS_UP - GLASS_H / 2 - 0.02)) / 2
for sx in (-1, 1):
    for sz in (-1, 1):
        at = (sx * 0.134, FRONT - 0.0008, 0.11) if sz > 0 else (sx * 0.135, FRONT - 0.0008, chin_z)
        head = cyl("Screw", 0.0042, 0.0024, at, er=0.0008, verts=20)
        slot = rbox("Slot", 0.006, 0.004, 0.0011, 0.0, 0.0, at=(at[0], at[1] - 0.0014, at[2]))
        slot.rotation_euler = (0, math.radians(35 * sx * sz), 0)
        apply_all(slot)
        active(slot)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
        cut(head, slot)
        parts.append(paint(head, METAL))

# the chin: two knurled knobs, a speaker grille, a recessed lamp socket
for side in (-1, 1):
    x = side * 0.104
    parts.append(paint(cyl("KnobBase", 0.019, 0.003, (x, FRONT - 0.0012, chin_z), verts=40, er=0.0008), CHARCOAL))
    parts.append(paint(cyl("Knob", 0.0155, 0.011, (x, FRONT - 0.0075, chin_z), verts=48, er=0.0012, ridges=24), RUBBER))
    parts.append(paint(cyl("KnobCap", 0.009, 0.002, (x, FRONT - 0.0135, chin_z), verts=32, er=0.0006), METAL))
    mark = rbox("KnobMark", 0.0022, 0.003, 0.009, 0.0, 0.0004, at=(x, FRONT - 0.0128, chin_z + 0.0095))
    mark.rotation_euler = (0, math.radians(-40 * side), 0)
    apply_all(mark)
    parts.append(paint(mark, METAL))
plate = rbox("Grille", 0.085, 0.002, 0.03, 0.006, 0.0006, at=(0.012, FRONT - 0.0008, chin_z))
holes = []
for gx in range(9):
    for gz in range(3):
        holes.append(cyl("Hole", 0.0021, 0.01, (0.012 - 0.036 + gx * 0.009, FRONT, chin_z - 0.009 + gz * 0.009), verts=12))
holder = join(holes, "Holes")
cut(plate, holder)
parts.append(paint(plate, CHARCOAL))
parts.append(paint(cyl("LampRing", 0.0065, 0.003, (-0.058, FRONT - 0.0012, chin_z), verts=24, er=0.0007), METAL))

# top: a telescopic antenna on the right, a toggle on the left
ax, az = W / 2 - 0.04, H / 2
parts.append(paint(cyl("AntennaFoot", 0.008, 0.012, (ax, 0.002, az + 0.004), axis="Z", verts=24, er=0.001), CHARCOAL))
tilt = Matrix.Rotation(math.radians(-14), 4, "Y")
for i, (r, l) in enumerate(((0.0038, 0.06), (0.0029, 0.055), (0.0021, 0.05))):
    base = sum(x[1] for x in ((0, 0.0), (0, 0.06), (0, 0.055))[: i + 1]) - (0.004 * i)
    c = cyl("Antenna", r, l, (0, 0, 0), axis="Z", verts=16, er=0.0004)
    c.data.transform(Matrix.Translation((0, 0, base + l / 2 + 0.008)))
    c.data.transform(tilt)
    c.data.transform(Matrix.Translation((ax, 0.002, az)))
    parts.append(paint(c, METAL))
tip = cyl("AntennaTip", 0.0045, 0.006, (0, 0, 0), axis="Z", verts=16, er=0.0018)
tip.data.transform(Matrix.Translation((0, 0, 0.165 + 0.008)))
tip.data.transform(tilt)
tip.data.transform(Matrix.Translation((ax, 0.002, az)))
parts.append(paint(tip, METAL))
parts.append(paint(rbox("ToggleBase", 0.022, 0.016, 0.006, 0.003, 0.001, at=(-0.075, 0.0, az + 0.002)), CHARCOAL))
lever = cyl("Toggle", 0.0022, 0.016, (0, 0, 0), axis="Z", verts=12, er=0.0005)
lever.data.transform(Matrix.Translation((0, 0, 0.009)))
lever.data.transform(Matrix.Rotation(math.radians(20), 4, "Y"))
lever.data.transform(Matrix.Translation((-0.075, 0.0, az + 0.004)))
parts.append(paint(lever, METAL))

# back: a battery door outline and a strap lug
parts.append(paint(rbox("Door", 0.16, 0.003, 0.1, 0.01, 0.001, at=(0, D / 2 + 0.0008, -0.01)), (0.3, 0.31, 0.23, 0.0)))
parts.append(paint(rbox("Lug", 0.014, 0.012, 0.03, 0.004, 0.002, at=(-W / 2 - 0.004, 0.006, H / 2 - 0.045)), CHARCOAL))

pad = join(parts, "Pad")

lamp = cyl("Lamp", 0.0042, 0.006, (-0.058, FRONT - 0.003, chin_z), verts=20, er=0.0022)
active(lamp)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)   # it is written on its own, not joined
paint(lamp, (1.0, 1.0, 1.0, 0.0))

# ---------------- the right paw (the left one is its mirror) ----------------
mb = bpy.data.metaballs.new("PawBalls")
mb.resolution = 0.0035
mb.render_resolution = 0.0035
mb.threshold = 0.6
paw_obj = bpy.data.objects.new("PawBalls", mb)
scene.collection.objects.link(paw_obj)


def ball(at, radius, kind="BALL", size=(1, 1, 1), along=None):
    e = mb.elements.new()
    e.type = kind
    e.co = Vector(at)
    e.radius = radius
    if kind in ("ELLIPSOID",):
        e.size_x, e.size_y, e.size_z = size
    if kind == "CAPSULE":
        e.size_x = size[0]
    if along is not None:
        e.rotation = Vector((1, 0, 0)).rotation_difference(Vector(along).normalized())
    return e


def bone(a, b, radius):
    a, b = Vector(a), Vector(b)
    mid = (a + b) / 2
    ball(mid, radius, "CAPSULE", ((b - a).length / 2, 1, 1), along=b - a)


sx = W / 2
# forearm: from the player's body (below the eye, behind the camera) out to the heel of the hand
bone((sx + 0.11, -0.26, -0.27), (sx + 0.035, 0.02, -0.07), 0.064)
ball((sx + 0.03, 0.025, -0.065), 0.058)
# palm round the side edge, mostly behind
ball((sx + 0.012, 0.03, -0.035), 0.062, "ELLIPSOID", (0.75, 0.85, 1.25))
# four fingers flat on the back, curling in
for k, z in enumerate((0.05, 0.022, -0.006, -0.034)):
    bone((sx - 0.005, D / 2 + 0.017, z), (sx - 0.06 + k * 0.004, D / 2 + 0.014, z - 0.006), 0.026)
# the thumb over the front edge, pressing on the frame beside the screen
ball((sx + 0.006, FRONT - 0.004, -0.048), 0.044, "ELLIPSOID", (0.8, 0.7, 1.0))
bone((sx + 0.002, FRONT - 0.009, -0.04), (sx - 0.02, FRONT - 0.014, -0.012), 0.036)
ball((sx - 0.022, FRONT - 0.0145, -0.009), 0.033, "ELLIPSOID", (1.0, 0.75, 1.0))

active(paw_obj)
bpy.ops.object.convert(target="MESH")
paw = bpy.context.view_layer.objects.active
paw.name = "Paw"
m = paw.modifiers.new("smooth", "SMOOTH")
m.factor = 0.6
m.iterations = 4
m = paw.modifiers.new("lighter", "DECIMATE")
m.ratio = 0.45
apply_all(paw)
paint(paw, SKIN)

claws = []
def claw(tip_at, direction, length=0.016, width=0.006):
    c = cyl("Claw", width, length, (0, 0, 0), axis="Z", verts=12)
    for v in c.data.vertices:
        t = (v.co.z / length) + 0.5                   # 0 root .. 1 tip
        v.co.x *= (1.0 - t * 0.85)
        v.co.y *= (1.0 - t * 0.85) * 0.55
        v.co.y -= t * t * 0.004                       # hooked a little
    d = Vector(direction).normalized()
    c.data.transform(Matrix.Translation((0, 0, -length / 2)))
    c.data.transform(Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4())
    c.data.transform(Matrix.Translation(Vector(tip_at)))
    claws.append(paint(c, CLAW))

claw((sx - 0.046, FRONT - 0.019, 0.013), (-0.6, -0.25, 0.76), 0.02, 0.0075)
for k, z in enumerate((0.05, 0.022, -0.006, -0.034)):
    claw((sx - 0.083 + k * 0.004, D / 2 + 0.012, z - 0.008), (-1, 0.1, -0.15), 0.014, 0.005)
paw = join([paw] + claws, "Paw")

# ---------------- ambient occlusion, baked into the colours ----------------
scene.render.engine = "CYCLES"
scene.cycles.samples = 48
scene.cycles.device = "CPU"
scene.world = bpy.data.worlds.new("W")
scene.world.light_settings.distance = 0.03
mat = bpy.data.materials.new("Bake")
for o in (pad, paw, lamp):
    o.data.materials.clear()
    o.data.materials.append(mat)
    active(o)
    bpy.ops.object.shade_smooth()
for o in (pad, paw):
    other = paw if o is pad else None
    if other is not None:
        other.hide_render = True    # the left paw is a mirror made in Unity: no shadow of one paw only
    me = o.data
    ao = me.color_attributes.new("AO", "FLOAT_COLOR", "POINT")
    me.color_attributes.active_color = ao
    active(o)
    # the paw shades the pad too: bake each with the other in place
    bpy.ops.object.bake(type="AO", target="VERTEX_COLORS")
    if other is not None:
        other.hide_render = False


def write_mesh(f, o):
    me = o.data
    me.calc_loop_triangles()
    base = me.color_attributes.get("Base")
    ao = me.color_attributes.get("AO")
    normals = me.corner_normals
    verts, index, tris = [], {}, []
    for tri in me.loop_triangles:
        ids = []
        for corner, vi in zip(tri.loops, tri.vertices):
            p = me.vertices[vi].co
            n = normals[corner].vector
            c = base.data[vi].color
            occ = ao.data[vi].color[0] if ao is not None else 1.0
            shade = 0.3 + 0.7 * occ
            key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3))
            if key not in index:
                index[key] = len(verts)
                # Blender X right, Z up, -Y front  ->  Unity X right, Y up, -Z front
                verts.append(((p.x, p.z, p.y), (n.x, n.z, n.y), (c[0] * shade, c[1] * shade, c[2] * shade, c[3])))
            ids.append(index[key])
        tris.append((ids[0], ids[2], ids[1]))   # the axis swap mirrors: turn the winding round
    name = o.name.encode("utf-8")
    f.write(struct.pack("<i", len(name)))
    f.write(name)
    f.write(struct.pack("<i", len(verts)))
    for p, n, c in verts:
        f.write(struct.pack("<3f3f4f", *p, *n, *c))
    f.write(struct.pack("<i", len(tris)))
    for t in tris:
        f.write(struct.pack("<3i", *t))
    print("MESH", o.name, len(verts), "verts", len(tris), "tris")


os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, "wb") as f:
    f.write(struct.pack("<i", 3))
    for o in (pad, paw, lamp):
        write_mesh(f, o)
print("WROTE", OUT)

if PREVIEW:
    # a look with the left paw mirrored in, from about where the player's eye is
    left = paw.copy()
    left.data = paw.data.copy()
    left.scale = (-1, 1, 1)
    scene.collection.objects.link(left)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "VERTEX"
    for o in (pad, paw, left):
        o.data.color_attributes.active_color = o.data.color_attributes["Base"]
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(75)
    scene.collection.objects.link(cam)
    scene.camera = cam
    for i, (eye, look) in enumerate((((0, -0.29, 0.13), (0, 0, -0.04)), ((0.25, -0.25, 0.1), (0, 0, 0)), ((0.1, 0.35, 0.05), (0, 0, 0)))):
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(look) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW, f"pad_{i}.png")
        bpy.ops.render.render(write_still=True)
