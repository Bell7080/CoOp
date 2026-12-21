# The shop's items (2026-12-20 우성): low-poly PS1 props made from primitives, one FBX each, plus the HUD icons of
# the consumables. Same conventions as make_shop.py (front faces Blender -Y, origin under the model's centre,
# material slots mapped by ElecMoleShop.cs ShopMat; new slots here: Fur, Skin, Bulb, Label).
#   ItemBigTank     a fat yellow battery tank with a carry handle and a level window
#   ItemFur         a tuft of insulating fur standing in a rubber cuff
#   ItemShocker     a mole-nose sleeve with a copper coil and two electrodes
#   ItemMultimeter  a hand multimeter with a dial and two test leads
#   ItemPouch       a belt pouch with two full pockets
#   ItemBulb        the decoy bulb in its socket with a battery foot
#   ItemBulbFoot / ItemBulbGlass   the same in two parts (the thrown one lights its glass up)
#   ItemCassette    the decoy cassette player, a tape behind its window (also the thrown one)
#   ItemDefib       two defibrillator paddles on their charger
# usage: blender --background --python make_shop_items.py -- <model_dir> <icon_dir>
import sys, os, math
from mathutils import Vector
here = os.path.dirname(os.path.abspath(__file__))
icon_dir = sys.argv[sys.argv.index("--") + 2]
os.makedirs(icon_dir, exist_ok=True)
# the helpers of make_shop.py, without its models
source = open(os.path.join(here, "make_shop.py"), encoding="utf-8").read()
exec(compile(source[:source.index("# ---------------- gacha machine")], "make_shop.py", "exec"))
COLORS.update({"Fur": (0.62, 0.36, 0.14), "Skin": (0.86, 0.45, 0.42), "Bulb": (1.0, 0.9, 0.62), "Label": (0.92, 0.9, 0.8)})
LIE = (math.pi / 2, 0, 0)   # a cylinder pointing along Y

def cone(loc, r, depth, m, rot=(0, 0, 0), verts=5, r2=0.0):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=depth, location=loc, rotation=rot)
    return add(bpy.context.object, m)

def bolt(loc, h, m):
    """A lightning bolt facing -Y, `h` tall."""
    pts = [(0.12, 0.5), (-0.28, -0.06), (-0.04, -0.06), (-0.14, -0.5), (0.28, 0.1), (0.04, 0.1)]
    bm = bmesh.new()
    front = [bm.verts.new((x * h, -0.004, z * h)) for x, z in pts]
    back = [bm.verts.new((x * h, 0.004, z * h)) for x, z in pts]
    bm.faces.new(front); bm.faces.new(back[::-1])
    for i in range(6): bm.faces.new((front[i], back[i], back[(i + 1) % 6], front[(i + 1) % 6]))
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("bolt"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("bolt", me)
    bpy.context.collection.objects.link(ob)
    ob.location = loc
    return add(ob, m)

def cable(points, r, m):
    """A lead through the given points: short cylinders with ball joints."""
    for a, b in zip(points, points[1:]):
        a, b = Vector(a), Vector(b)
        d = b - a
        cyl(tuple((a + b) / 2), r, d.length, m, rot=tuple(d.to_track_quat("Z", "Y").to_euler()), verts=6)
    for p in points[1:-1]: sphere(p, r, m, seg=6, rings=4)

def icon(name):
    """A 192 px transparent picture of the model just exported."""
    scene = bpy.context.scene
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ v.co for o in scene.objects if o.type == "MESH" for v in o.data.vertices]
    lo = Vector([min(c[k] for c in corners) for k in range(3)])
    hi = Vector([max(c[k] for c in corners) for k in range(3)])
    mid = (lo + hi) / 2
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = max(hi - lo) * 1.3
    away = Vector((0.45, -1, 0.5)).normalized()
    cam.location = mid + away * 2
    cam.rotation_euler = away.to_track_quat("Z", "Y").to_euler()
    scene.camera = cam
    for at, power in (((1.2, -1.6, 1.8), 110), ((-1.5, -1.0, 0.6), 45)):
        light = bpy.data.objects.new("l", bpy.data.lights.new("l", "POINT"))
        light.data.energy = power
        light.location = mid + Vector(at)
        scene.collection.objects.link(light)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 32
    scene.cycles.device = "CPU"
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x = scene.render.resolution_y = 192
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.filepath = os.path.join(icon_dir, name + ".png")
    bpy.ops.render.render(write_still=True)

# ---- big tank: 0.24 wide, 0.29 tall ----
reset()
box((0, 0, 0.115), (0.23, 0.16, 0.19), "Yellow", bevel=0.022, segments=2)
box((0, 0, 0.012), (0.24, 0.17, 0.024), "Dark", bevel=0.005)
box((0, 0, 0.215), (0.24, 0.17, 0.022), "Dark", bevel=0.005)
for s in (-1, 1):
    cyl((s * 0.085, 0, 0.235), 0.02, 0.024, "Chrome", verts=10)                   # terminals
    box((s * 0.045, 0.0, 0.25), (0.014, 0.022, 0.06), "Dark")                     # handle posts
box((0, 0, 0.28), (0.104, 0.026, 0.02), "Rubber", bevel=0.006)
box((-0.04, -0.081, 0.115), (0.1, 0.008, 0.13), "Dark", bevel=0.003)
bolt((-0.04, -0.088, 0.115), 0.1, "White")
box((0.068, -0.081, 0.115), (0.034, 0.008, 0.14), "Dark")                         # the level window: full
for k in range(5): box((0.068, -0.087, 0.063 + k * 0.026), (0.024, 0.006, 0.018), "Green")
export("ItemBigTank")

# ---- insulating fur: a tuft in a rubber cuff ----
reset()
random.seed(4)
cyl((0, 0, 0.02), 0.085, 0.04, "Rubber", verts=12, bevel=0.006)
torus((0, 0, 0.04), 0.076, 0.012, "Dark", seg=14, minor_seg=5)
box((0, -0.087, 0.021), (0.05, 0.006, 0.026), "Label")
bolt((0, -0.092, 0.021), 0.022, "Red")
for ring, (count, radius, length) in enumerate(((1, 0.0, 0.2), (6, 0.03, 0.19), (11, 0.058, 0.165))):
    for k in range(count):
        a = math.tau * (k + 0.5 * ring) / count + random.uniform(-0.15, 0.15)
        lean = 0.1 + radius * 5.5 + random.uniform(-0.08, 0.08)
        l = length * random.uniform(0.85, 1.12)
        base = (radius * math.cos(a), radius * math.sin(a), 0.035)
        d = (math.sin(lean) * math.cos(a), math.sin(lean) * math.sin(a), math.cos(lean))
        centre = tuple(b + x * l / 2 for b, x in zip(base, d))
        cone(centre, 0.024, l, "Fur" if k % 3 else "Wood", rot=(0, lean, a), verts=5)
export("ItemFur")

# ---- discharge nose: a nose sleeve on a stand, coil and electrodes at the front ----
reset()
box((0, 0.03, 0.01), (0.13, 0.16, 0.02), "Dark", bevel=0.004)
box((0, 0.05, 0.055), (0.03, 0.05, 0.08), "Steel")
cone((0, 0.03, 0.125), 0.044, 0.19, "Skin", rot=LIE, verts=12, r2=0.062)          # narrows towards the front
for k in range(4): torus((0, 0.098 - k * 0.038, 0.125), 0.058 - k * 0.0036, 0.009, "Skin", rot=LIE, seg=12, minor_seg=5)
for k in range(5): torus((0, -0.045 - k * 0.013, 0.125), 0.047, 0.0055, "Gold", rot=LIE, seg=12, minor_seg=5)
cyl((0, -0.07, 0.125), 0.042, 0.075, "Dark", rot=LIE, verts=12)
sphere((0, -0.112, 0.125), 0.032, "Pink", seg=10, rings=6)
for s in (-1, 1):
    cyl((s * 0.034, -0.125, 0.15), 0.006, 0.06, "Chrome", rot=LIE, verts=6)
    sphere((s * 0.034, -0.158, 0.15), 0.011, "LampA", seg=8, rings=5)
box((0, 0.035, 0.196), (0.05, 0.075, 0.034), "Yellow", bevel=0.004)               # the capacitor box on its back
bolt((0, -0.006, 0.196), 0.028, "Dark")
export("ItemShocker")

# ---- multimeter: leaning on its own prop, the leads laid out beside it ----
reset()
tilt = math.radians(-14)
def face(x, z, y=-0.021):
    """A point on the tilted front face (x across, z up from its centre)."""
    c, s = math.cos(tilt), math.sin(tilt)
    return (x, y * c - z * s, 0.118 + y * s + z * c)
def plate(x, z, size, m, y=-0.021): box(face(x, z, y), size, m, rot=(tilt, 0, 0))
box((0, 0, 0.118), (0.125, 0.04, 0.22), "Yellow", rot=(tilt, 0, 0), bevel=0.012, segments=2)
plate(0, 0, (0.105, 0.008, 0.2), "Dark")
plate(0, 0.06, (0.088, 0.008, 0.05), "Green", -0.025)
for k, w in enumerate((0.016, 0.008, 0.016)): plate(-0.022 + k * 0.022, 0.06, (w, 0.006, 0.032), "Screen", -0.028)
cyl(face(0, -0.015, -0.028), 0.033, 0.014, "Steel", rot=(math.pi / 2 + tilt, 0, 0), verts=14)
plate(0, -0.004, (0.009, 0.01, 0.034), "Red", -0.037)
for k in range(8):
    a = math.tau * k / 8
    plate(0.043 * math.cos(a), -0.015 + 0.043 * math.sin(a), (0.005, 0.006, 0.005), "White", -0.026)
box((0, 0.062, 0.07), (0.07, 0.012, 0.15), "Dark", rot=(math.radians(14), 0, 0))  # the prop
for s, m in ((-1, "Red"), (1, "Rubber")):
    start = face(s * 0.03, -0.078, -0.03)
    cyl(start, 0.009, 0.014, m, rot=(math.pi / 2 + tilt, 0, 0), verts=8)
    cable([start, (s * 0.045, -0.085, 0.02), (s * 0.085, -0.075, 0.008), (s * 0.1, -0.02, 0.008), (s * 0.1, 0.01, 0.01)], 0.004, m)
    cyl((s * 0.1, 0.045, 0.011), 0.0085, 0.075, m, rot=LIE, verts=8)
    cyl((s * 0.1, 0.095, 0.011), 0.0028, 0.03, "Chrome", rot=LIE, verts=6)
export("ItemMultimeter")

# ---- slot pouch: a belt with two pockets and a plus badge ----
reset()
box((0, 0.045, 0.115), (0.3, 0.014, 0.05), "Dark", bevel=0.003)                   # the belt
box((0, 0.03, 0.1), (0.25, 0.02, 0.2), "Wood", bevel=0.006)                       # back board
for s in (-1, 1):
    x = s * 0.063
    box((x, -0.012, 0.065), (0.108, 0.07, 0.13), "Wood", bevel=0.012, segments=2)
    box((x, -0.012, 0.128), (0.114, 0.076, 0.014), "Dark", bevel=0.003)           # rim
    box((x, -0.05, 0.07), (0.026, 0.008, 0.08), "Dark")                           # strap
    box((x, -0.056, 0.085), (0.034, 0.006, 0.026), "Gold")                        # buckle
cyl((-0.063, -0.012, 0.16), 0.022, 0.07, "Green", verts=10)                       # things in the pockets
cyl((-0.063, -0.012, 0.2), 0.009, 0.012, "Chrome", verts=8)
box((0.063, -0.012, 0.16), (0.06, 0.026, 0.07), "Red", bevel=0.004)
box((0, 0.016, 0.178), (0.05, 0.01, 0.05), "Label", bevel=0.003)
box((0, 0.009, 0.178), (0.034, 0.006, 0.01), "Green")
box((0, 0.009, 0.178), (0.01, 0.006, 0.034), "Green")
export("ItemPouch")

# ---- decoy bulb: battery foot, socket, glass ----
def bulb_foot():
    cyl((0, 0, 0.018), 0.052, 0.036, "Red", verts=12, bevel=0.005)
    cyl((0, 0, 0.04), 0.044, 0.008, "Dark", verts=12)
    box((0, -0.052, 0.018), (0.03, 0.012, 0.018), "Yellow")                       # the switch
    cyl((0, 0, 0.066), 0.027, 0.05, "Chrome", verts=12)
    for k in range(3): torus((0, 0, 0.054 + k * 0.013), 0.027, 0.004, "Chrome", seg=12, minor_seg=4)
def bulb_glass():
    cone((0, 0, 0.108), 0.025, 0.04, "Bulb", verts=12, r2=0.05)
    sphere((0, 0, 0.162), 0.066, "Bulb", seg=12, rings=8)
reset(); bulb_foot(); bulb_glass(); export("ItemBulb"); icon("DecoyBulb")
reset(); bulb_foot(); export("ItemBulbFoot")
reset(); bulb_glass(); export("ItemBulbGlass")

# ---- decoy cassette player: standing, the tape behind its window ----
reset()
box((0, 0, 0.073), (0.21, 0.06, 0.13), "Blue", bevel=0.008)
box((0, 0, 0.073), (0.216, 0.04, 0.136), "Dark", bevel=0.004)
box((-0.03, -0.031, 0.085), (0.13, 0.008, 0.08), "Dark", bevel=0.002)             # cassette door
box((-0.03, -0.036, 0.085), (0.112, 0.006, 0.066), "Label")                       # the tape
box((-0.03, -0.04, 0.108), (0.1, 0.004, 0.012), "Red")
box((-0.03, -0.04, 0.08), (0.074, 0.004, 0.026), "Screen")
for s in (-1, 1): cyl((-0.03 + s * 0.024, -0.043, 0.08), 0.0105, 0.006, "White", rot=LIE, verts=8)
for k in range(3): cyl((0.07, -0.032, 0.05 + k * 0.026), 0.0105, 0.008, "Chrome", rot=LIE, verts=10)   # knobs
for k in range(5):                                                                  # piano keys
    box((-0.068 + k * 0.026, -0.034, 0.026), (0.021, 0.014, 0.018), "Red" if k == 4 else "Chrome")
for s in (-1, 1): box((s * 0.085, 0, 0.155), (0.012, 0.018, 0.04), "Dark")
box((0, 0, 0.176), (0.182, 0.022, 0.014), "Chrome", bevel=0.004)                  # handle
export("ItemCassette"); icon("DecoyCassette")

# ---- defibrillator: two paddles in front of their charger ----
reset()
box((0, 0.05, 0.075), (0.2, 0.08, 0.15), "White", bevel=0.01)
box((0, 0.009, 0.1), (0.15, 0.006, 0.07), "Dark")
bolt((-0.035, 0.004, 0.1), 0.055, "Yellow")
box((0.04, 0.004, 0.1), (0.05, 0.006, 0.014), "Red")
box((0.04, 0.004, 0.1), (0.014, 0.006, 0.05), "Red")
box((0, 0.05, 0.153), (0.11, 0.03, 0.012), "Dark")
for s in (-1, 1):
    x = s * 0.082
    cyl((x, -0.062, 0.006), 0.042, 0.012, "Chrome", verts=14)                     # the plate
    cyl((x, -0.062, 0.024), 0.046, 0.026, "Red", verts=14, bevel=0.004)
    for e in (-1, 1): box((x, -0.062 + e * 0.028, 0.054), (0.018, 0.012, 0.04), "Red")
    box((x, -0.062, 0.078), (0.022, 0.074, 0.018), "Dark", bevel=0.005)           # the grip
    cable([(x, -0.03, 0.05), (s * 0.105, -0.005, 0.07), (s * 0.108, 0.03, 0.06), (s * 0.098, 0.05, 0.05)], 0.005, "Rubber")
export("ItemDefib"); icon("Defib")
