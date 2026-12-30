# The shop's own furniture (2026-12-30 우성: "진열대나 에셋 배치 예쁘게", then "우리 게임 분위기는 살리면 좋겠어"): workshop
# pieces of dark iron, chipped green paint and worn planks, at home between the ruined houses and the ship.
# Conventions as in make_shop.py: metres, front faces Blender -Y, the import turns (x, y, z) into Unity's (-x, z, -y).
#   ShopArcCase      the display counter: a crescent open to the player. The goods stand on a circle of radius GOODS_R about
#                    (0, -GOODS_R); ShopShelfItem.ShowRadius must match (origin: floor under the middle good)
#   ShopPad          the little stand under each good (its top is z 0)                  ShopPriceTag  the price in front of it
#   ShopTill         the checkout counter                                               ShopPendant   hangs from z 0
#   ShopWallUnit     1.6 m of wall shelving, cupboards below (origin: floor at the wall; shelves: UNIT_LEVELS)
#   ShopStock*       0.7 m of goods for one of its shelves (origin: middle of the run, on the shelf)
# usage: blender --background --python make_store.py -- <model_dir> [names to export, comma separated]
import sys, os, math, random
here = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[sys.argv.index("--") + 1:]
source = open(os.path.join(here, "make_machines.py"), encoding="utf-8").read()
exec(compile(source[:source.index("# ============================================================== capsule machine")], "make_machines.py", "exec"), globals())
only = set(argv[1].split(",")) if len(argv) > 1 else None
COLORS.update({"Iron": (0.16, 0.15, 0.14), "ChipGreen": (0.12, 0.25, 0.17), "Plank": (0.3, 0.2, 0.12), "Bare": (0.34, 0.33, 0.31), "Cream": (0.7, 0.66, 0.55),
               "Opal": (1, 0.93, 0.78), "TinRed": (0.4, 0.1, 0.07), "TinTeal": (0.12, 0.27, 0.27), "TinMustard": (0.5, 0.36, 0.12), "TinNavy": (0.12, 0.15, 0.22),
               "Kraft": (0.4, 0.3, 0.2), "Amber": (0.4, 0.2, 0.05)})
GOODS_R = 2.87

def mesh(bm, name, m):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return add(ob, m)

def sweep(outline, a0, a1, m, n=28, about=(0, -GOODS_R)):
    """A (radius, height) outline carried round `about` from a0 to a1 degrees (0 = away from the player); closed at both ends."""
    bm = bmesh.new(); rings = []
    for k in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * k / n)
        rings.append([bm.verts.new((about[0] + r * math.sin(a), about[1] + r * math.cos(a), z)) for r, z in outline])
    c = len(outline)
    for p, q in zip(rings, rings[1:]):
        for j in range(c): bm.faces.new((p[j], p[(j + 1) % c], q[(j + 1) % c], q[j]))
    bm.faces.new(rings[0]); bm.faces.new(rings[-1])
    return mesh(bm, "sweep", m)

def rect(r0, r1, z0, z1): return [(r0, z0), (r1, z0), (r1, z1), (r0, z1)]
def around(first, degrees, about=(0, -GOODS_R, 0)): turn(first, -math.radians(degrees), "Z", about)
def disc(r, z0, z1, m, seg=48, at=(0, 0)): cyl((at[0], at[1], (z0 + z1) / 2), r, z1 - z0, m, verts=seg)

def panel(x, z, w, h, y, rim="Iron", field="ChipGreen"):
    """A sheet of painted steel in an angle-iron rim, bolted at its corners, standing in front of y."""
    t = 0.035
    frame(x, z, w - t * 2, h - t * 2, y - 0.008, t, 0.016, rim)
    box((x, y - 0.002, z), (w - t * 2, 0.004, h - t * 2), field)
    for sx in (-1, 1):
        for sz in (-1, 1): cyl((x + sx * (w / 2 - t / 2), y - 0.018, z + sz * (h / 2 - t / 2)), 0.009, 0.008, "Bare", rot=LIE, verts=6)

def globe(loc, r): sphere(loc, r, "Opal", seg=12, rings=8)

# ============================================================== the display counter
# Low: a mole's eyes are 0.98 m up, so the goods are looked down on and the gambling corner shows over the back.
reset()
E = 57
sweep(rect(2.64, 3.16, 0, 0.1), -E + 1, E - 1, "Onyx")
sweep(rect(2.60, 3.20, 0.1, 0.125), -E + 0.4, E - 0.4, "Bare")
sweep(rect(2.62, 3.18, 0.125, 0.66), -E, E, "Iron")
bays = 8; step = 2 * E / bays
for k in range(bays):                                                              # panelled front and back
    a = -E + step * (k + 0.5)
    for side, r in ((1, 2.62), (-1, 3.18)):
        first = len(parts); w = 2 * r * math.tan(math.radians(step / 2)) - 0.075
        panel(0, 0.392, w, 0.45, 0)
        if side < 0: turn(first, math.pi, "Z")
        for ob in parts[first:]: ob.matrix_world = Matrix.Translation((0, r * math.cos(math.radians(step / 2)) * (1 if side > 0 else 1) - GOODS_R + (0 if side > 0 else 0.014), 0)) @ ob.matrix_world
        around(first, a)
for k in range(bays + 1):                                                          # posts between them
    first = len(parts); a = -E + step * k; a = max(-E + 0.9, min(E - 0.9, a))
    for y in (2.612, 3.188): box((0, y - GOODS_R, 0.392), (0.06, 0.03, 0.53), "Iron", bevel=0.004)
    around(first, a)
sweep([(2.53, 0.668), (2.54, 0.658), (3.26, 0.658), (3.27, 0.668), (3.27, 0.695), (3.26, 0.705), (2.54, 0.705), (2.53, 0.695)], -E - 1.2, E + 1.2, "Plank")
sweep(rect(2.522, 2.534, 0.664, 0.7), -E - 1.0, E + 1.0, "Hazard")
sweep(rect(2.60, 3.045, 0.704, 0.712), -E + 0.6, E - 0.6, "Plank")
for r in (2.594, 3.045): sweep(rect(r, r + 0.008, 0.704, 0.714), -E + 0.4, E - 0.4, "Bare")
sweep([(3.08, 0.704), (3.22, 0.704), (3.22, 0.75), (3.205, 0.765), (3.095, 0.765), (3.08, 0.75)], -E, E, "Iron")    # the gallery at the back
sweep(rect(3.09, 3.21, 0.764, 0.772), -E + 0.2, E - 0.2, "Bare")
for z in (0.86,): sweep([(3.15 + 0.009 * math.cos(t), z + 0.009 * math.sin(t)) for t in (math.tau * j / 6 for j in range(6))], -E + 1, E - 1, "Bare")
for k in range(bays + 1):
    first = len(parts); y = 3.15 - GOODS_R
    cyl((0, y, 0.78), 0.024, 0.02, "Bare", verts=10)
    cyl((0, y, 0.83), 0.011, 0.11, "Bare", verts=8)
    around(first, max(-E + 1, min(E - 1, -E + step * k)))
sweep([(2.50 + 0.016 * math.cos(t), 0.2 + 0.016 * math.sin(t)) for t in (math.tau * j / 7 for j in range(7))], -E + 1, E - 1, "Bare")  # foot rail
for k in range(bays + 1):
    first = len(parts); box((0, 2.56 - GOODS_R, 0.2), (0.02, 0.13, 0.02), "Bare"); around(first, max(-E + 1.5, min(E - 1.5, -E + step * k)))
export("ShopArcCase")

reset()                                                                             # the stand under a good (top at 0)
cyl((0, 0, -0.026), 0.15, 0.008, "Bare", verts=24, bevel=0.002)
cyl((0, 0, -0.013), 0.14, 0.022, "Iron", verts=24, bevel=0.004)
cyl((0, 0, -0.007), 0.128, 0.008, "Bare", verts=24)
cyl((0, 0, -0.002), 0.121, 0.004, "Plank", verts=24)
export("ShopPad")

reset()                                                                             # the price: a dark face in a brass frame (text at y -0.03)
box((0, 0, 0.006), (0.15, 0.056, 0.012), "Bare", bevel=0.003)
box((0, 0.002, 0.036), (0.136, 0.03, 0.052), "Iron", bevel=0.004)
box((0, -0.018, 0.036), (0.122, 0.012, 0.046), "Screen")
frame(0, 0.036, 0.122, 0.046, -0.02, 0.007, 0.016, "Bare")
export("ShopPriceTag")

# ============================================================== the checkout counter: 2.7 x 0.74, top at 1.0
reset()
W = 2.7
box((0, 0.02, 0.05), (W - 0.12, 0.58, 0.1), "Onyx"); box((0, 0, 0.112), (W - 0.04, 0.66, 0.024), "Bare", bevel=0.005)
box((0, 0, 0.535), (W - 0.06, 0.62, 0.83), "Iron", bevel=0.006)
for k in range(5): panel((k - 2) * 0.52, 0.53, 0.49, 0.7, -0.31)
for s in (-1, 1):
    first = len(parts); panel(0, 0.53, 0.54, 0.7, -(W - 0.06) / 2); turn(first, s * math.pi / 2, "Z")
for k in range(6): box(((k - 2.5) * 0.52, -0.312, 0.53), (0.04, 0.03, 0.8), "Iron", bevel=0.004)
box((0, -0.01, 0.975), (W + 0.04, 0.74, 0.05), "Plank", bevel=0.01, segments=2); box((0, -0.381, 0.975), (W + 0.02, 0.008, 0.034), "Hazard")
cyl((0, -0.42, 0.2), 0.017, W - 0.1, "Bare", rot=(0, math.pi / 2, 0), verts=8)
for k in range(4): box(((k - 1.5) * 0.82, -0.365, 0.2), (0.02, 0.12, 0.02), "Bare")
export("ShopTill")

# ============================================================== wall shelving
UNIT_LEVELS = (0.84, 1.16, 1.47, 1.78)
reset()
W, D, T = 1.6, 0.42, 0.30
box((0, -D / 2 + 0.02, 0.05), (W, D - 0.04, 0.1), "Onyx")
box((0, -D / 2, 0.45), (W, D, 0.7), "Iron", bevel=0.004)
for s in (-1, 1):
    panel(s * 0.39, 0.45, 0.74, 0.62, -D)
    sphere((s * 0.05, -D - 0.032, 0.5), 0.016, "Bare", seg=8, rings=6); cyl((s * 0.05, -D - 0.018, 0.5), 0.007, 0.02, "Bare", rot=LIE, verts=6)
box((0, -D / 2 - 0.01, 0.82), (W, D + 0.02, 0.04), "Plank", bevel=0.006); box((0, -D - 0.022, 0.82), (W, 0.006, 0.014), "Bare")
box((0, -0.012, 1.46), (W, 0.024, 1.24), "ChipGreen")
for s in (-1, 1): box((s * (W / 2 - 0.02), -T / 2, 1.46), (0.04, T, 1.24), "Iron", bevel=0.003)
for z in UNIT_LEVELS[1:]:
    box((0, -T / 2, z - 0.013), (W - 0.08, T, 0.026), "Iron"); box((0, -T - 0.003, z - 0.013), (W - 0.08, 0.006, 0.02), "Bare")
    cyl((0, -T + 0.012, z + 0.045), 0.005, W - 0.08, "Bare", rot=(0, math.pi / 2, 0), verts=6)                      # the little rail before the goods
    for k in range(5): cyl(((k - 2) * 0.36, -T + 0.012, z + 0.022), 0.004, 0.046, "Bare", verts=5)
box((0, -T / 2 - 0.02, 2.1), (W, T + 0.04, 0.05), "Iron", bevel=0.004); box((0, -T / 2, 2.03), (W, 0.03, 0.09), "Iron")
box((0, -T + 0.03, 2.068), (W - 0.14, 0.03, 0.014), "Opal")                         # a light strip under the cornice
export("ShopWallUnit")

# ============================================================== goods for the shelves (0.7 m, at most 0.25 tall, 0.2 deep)
RUN = 0.7
def run(name, n, one, seed=1):
    reset(); random.seed(seed)
    for k in range(n): one(k, (k - (n - 1) / 2) * RUN / n)
    export("ShopStock" + name)
def tin(k, x):
    m = ("TinRed", "TinRed", "TinRed", "TinTeal", "TinTeal", "TinTeal", "TinMustard", "TinMustard")[k % 8]
    for z in (0, 0.112) if k % 4 != 3 else (0,):
        cyl((x, 0, z + 0.055), 0.037, 0.108, m, verts=12); cyl((x, 0, z + 0.055), 0.0378, 0.044, "Cream", verts=12); cyl((x, 0, z + 0.108), 0.0375, 0.006, "Chrome", verts=12); cyl((x, 0, z + 0.003), 0.0375, 0.006, "Chrome", verts=12)
run("Tins", 8, tin)
def bulb_box(k, x):
    m = ("TinMustard", "TinNavy")[(k // 3) % 2]
    for i, z in enumerate((0, 0.112)):
        if i and k == 4: continue
        box((x, 0, z + 0.054), (0.098, 0.1, 0.106), m, bevel=0.003); box((x, -0.0505, z + 0.054), (0.076, 0.003, 0.084), "Cream")
        sphere((x, -0.052, z + 0.062), 0.024, "Opal", seg=10, rings=6, scale=(1, 0.3, 1)); box((x, -0.053, z + 0.029), (0.02, 0.006, 0.02), "Bare")
run("Bulbs", 6, bulb_box)
def jar(k, x):
    fill = ("Amber", "TinRed", "GemGreen", "Cream", "TinMustard")[k]
    cyl((x, 0, 0.08), 0.054, 0.16, "Glass", verts=14, bevel=0.01); cyl((x, 0, 0.065), 0.046, 0.12, fill, verts=12); cyl((x, 0, 0.17), 0.045, 0.024, "Bare", verts=14, bevel=0.004); sphere((x, 0, 0.192), 0.013, "Bare", seg=8, rings=5)
    box((x, -0.054, 0.07), (0.05, 0.006, 0.04), "Cream")
run("Jars", 5, jar)
def radio(k, x):
    m = ("Plank", "TinTeal", "Cream")[k]; w = 0.2
    box((x, 0, 0.082), (w, 0.13, 0.15), m, bevel=0.022, segments=3); [cyl((x + s * 0.07, 0.0, 0.005), 0.012, 0.01, "Onyx", verts=8) for s in (-1, 1)]
    cyl((x - 0.045, -0.066, 0.09), 0.045, 0.008, "Bare", rot=LIE, verts=16); cyl((x - 0.045, -0.069, 0.09), 0.039, 0.008, "Kraft", rot=LIE, verts=16)
    for j in range(5): box((x - 0.045, -0.074, 0.066 + j * 0.012), (0.066, 0.004, 0.004), "Bare")
    box((x + 0.05, -0.066, 0.115), (0.064, 0.006, 0.034), "Opal"); box((x + 0.042, -0.07, 0.115), (0.003, 0.004, 0.03), "TinRed")
    for j in (0.032, 0.068): cyl((x + j, -0.07, 0.06), 0.013, 0.016, "Bare", rot=LIE, verts=10)
run("Radios", 3, radio)
def bottle(k, x):
    m = ("GemGreen", "Amber", "Amber", "GemGreen", "GemBlue", "GemBlue", "Amber")[k]
    upright([(0, 0), (0.036, 0), (0.037, 0.01), (0.037, 0.12), (0.03, 0.142), (0.014, 0.17), (0.013, 0.215), (0, 0.215)], m, seg=12, at=(x, 0, 0)); cyl((x, 0, 0.222), 0.015, 0.022, "Bare", verts=10); cyl((x, 0, 0.075), 0.0378, 0.06, "Cream", verts=12)
run("Bottles", 7, bottle)
def parcel(k, x):
    h = (0.2, 0.14, 0.23, 0.17)[k]; box((x, 0, h / 2), (0.158, 0.17, h), "Kraft", bevel=0.004); box((x, 0, h / 2), (0.018, 0.174, h + 0.004), "TinRed"); box((x, 0, h * 0.55), (0.162, 0.174, 0.018), "TinRed")
run("Parcels", 4, parcel)
def reel(k, x):
    m = ("TinRed", "Onyx", "TinTeal", "TinMustard", "Onyx")[k]
    for s in (-1, 1): cyl((x + s * 0.05, 0, 0.075), 0.075, 0.01, "Plank", rot=(0, math.pi / 2, 0), verts=18)
    cyl((x, 0, 0.075), 0.05, 0.1, m, rot=(0, math.pi / 2, 0), verts=16)
    for j in range(5): torus((x - 0.036 + j * 0.018, 0, 0.075), 0.05, 0.0085, m, rot=(0, math.pi / 2, 0), seg=16, minor_seg=5)
run("Reels", 5, reel)
def fuse_box(k, x):
    m = ("TinNavy", "TinNavy", "TinTeal", "TinTeal", "TinRed", "TinRed", "TinMustard")[k]
    h = 0.21 if k % 2 == 0 else 0.19
    box((x, 0, h / 2), (0.09, 0.13, h), m, bevel=0.003); box((x, -0.066, h * 0.62), (0.062, 0.004, 0.07), "Cream"); bolt((x, -0.071, h * 0.62), 0.05, "TinRed"); box((x, -0.066, h * 0.2), (0.07, 0.004, 0.012), "Bare")
run("Boxes", 7, fuse_box)

# ============================================================== lamps
def shade(z, r0, r1, h, m="ChipGreen"):
    upright([(r0, z), (r1, z - h), (r1 - 0.008, z - h), (r0 - 0.008, z - 0.008), (r0, z)], m, seg=24)
    torus((0, 0, z - h), r1 - 0.003, 0.008, "Bare", seg=24, minor_seg=5)
reset()                                                                             # pendant: green enamel, opal globe, 0.72 long
cyl((0, 0, -0.012), 0.07, 0.024, "Bare", verts=16, bevel=0.005); cyl((0, 0, -0.23), 0.008, 0.42, "Bare", verts=8)
upright([(0, -0.42), (0.028, -0.42), (0.045, -0.455), (0.05, -0.50), (0, -0.50)], "Bare", seg=16)
upright([(0.05, -0.49), (0.12, -0.53), (0.21, -0.62), (0.225, -0.65), (0.215, -0.65), (0.2, -0.622), (0.115, -0.54), (0.045, -0.50), (0.05, -0.49)], "ChipGreen", seg=28)
torus((0, 0, -0.65), 0.22, 0.008, "Bare", seg=28, minor_seg=5); globe((0, 0, -0.62), 0.085)
export("ShopPendant")

# ============================================================== the hall: a workshop under a 4.2 m steel roof
#   ShopTruss      a roof girder, 12 m wall to wall (origin: under the roof, middle)      ShopColumn / ShopCorbel   what carries it at the wall
#   ShopWindow     a high steel window, 2.2 x 0.8 (origin: its middle, on the wall)       ShopDuct / ShopPipes      3.6 m runs under the girders
#   ShopTubeLamp   a tube fitting on chains (origin: the roof; the tubes are Unity's)     ShopTvWall                a rack of old sets, some still on
#   ShopCage       the bars on the till (origin: the till's)                              ShopBolt                  the neon over the gambling corner
#   ShopSwitchboard  the shop's own supply                                                ShopBulbString / ShopCardTable   for the gambling corner
COLORS.update({"Galv": (0.4, 0.42, 0.43), "NightGlass": (0.12, 0.17, 0.2), "Static": (0.5, 0.55, 0.6), "DeadScreen": (0.04, 0.05, 0.05), "NeonYellow": (1, 0.85, 0.3),
               "NeonRed": (1, 0.2, 0.12), "Copper": (0.6, 0.3, 0.15), "Baize": (0.05, 0.2, 0.1), "CagePaint": (0.16, 0.24, 0.2)})
H = 4.2
ALONG = (0, math.pi / 2, 0)
def bar(a, b, w, d, m):
    """A flat bar from a to b (x, z), d deep along y."""
    dx, dz = b[0] - a[0], b[1] - a[1]
    return box(((a[0] + b[0]) / 2, 0, (a[1] + b[1]) / 2), (math.hypot(dx, dz), d, w), m, rot=(0, -math.atan2(dz, dx), 0))
def hose(points, r, m, sides=7):
    """A cable along the points (three-space)."""
    c = bpy.data.curves.new("hose", "CURVE"); c.dimensions = "3D"; c.bevel_depth = r; c.bevel_resolution = max(0, sides // 4 - 1); c.resolution_u = 4; c.use_fill_caps = True
    s = c.splines.new("BEZIER"); s.bezier_points.add(len(points) - 1)
    for p, q in zip(s.bezier_points, points): p.co = q; p.handle_left_type = p.handle_right_type = "AUTO"
    ob = bpy.data.objects.new("hose", c); bpy.context.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob; bpy.ops.object.convert(target="MESH")
    return add(bpy.context.object, m)

reset()
for z, t in ((-0.03, 0.06), (-0.5, 0.05)):
    box((0, 0, z), (12, 0.14, 0.016), "Iron"); box((0, 0, z - (0.03 if t > 0.055 else -0.03)), (12, 0.02, 0.05), "Iron")
box((0, 0, -0.012), (12, 0.14, 0.012), "Iron")
n = 12
for k in range(n):
    x0 = -6 + k; a, b = ((x0 + 0.06, -0.5), (x0 + 0.5, -0.06)); bar(a, b, 0.045, 0.03, "Iron"); bar((x0 + 0.5, -0.06), (x0 + 0.94, -0.5), 0.045, 0.03, "Iron")
for k in range(n + 1):
    x = max(-5.9, min(5.9, -6 + k)); box((x, 0, -0.45), (0.2, 0.036, 0.13), "Iron")
    for sx in (-1, 1):
        for sy in (-1, 1): cyl((x + sx * 0.06, sy * 0.021, -0.45), 0.012, 0.008, "Bare", rot=LIE, verts=6)
export("ShopTruss")

def ibeam(z0, z1):
    h = z1 - z0; z = (z0 + z1) / 2
    box((0, -0.10, z), (0.016, 0.18, h), "Iron"); box((0, -0.195, z), (0.18, 0.014, h), "Iron"); box((0, -0.008, z), (0.18, 0.016, h), "Iron")
def knee():
    box((0, -0.12, H - 0.01), (0.26, 0.24, 0.02), "Iron")
    first = len(parts); plate([(0.0, 3.35), (0.0, 3.62), (0.34, 3.7), (0.34, 3.66)], 0, 0.02, "Iron"); turn(first, -math.pi / 2, "Z", (0, 0, 0))
    for ob in parts[first:]: ob.matrix_world = Matrix.Translation((0.01, -0.2, 0)) @ ob.matrix_world
reset(); ibeam(0, H); knee()
box((0, -0.11, 0.012), (0.3, 0.26, 0.024), "Iron")
for sx in (-1, 1): cyl((sx * 0.12, -0.2, 0.03), 0.016, 0.02, "Bare", verts=6)
for z in (0.25,): box((0, -0.2035, z), (0.184, 0.004, 0.42), "Hazard")
for z in (1.2, 2.4, 3.5):
    for sx in (-1, 1): cyl((sx * 0.055, -0.205, z), 0.012, 0.008, "Bare", rot=LIE, verts=6)
export("ShopColumn")
reset(); ibeam(2.55, H); knee(); box((0, -0.1, 2.54), (0.22, 0.2, 0.02), "Iron")
for z in (2.7, 3.5):
    for sx in (-1, 1): cyl((sx * 0.055, -0.205, z), 0.012, 0.008, "Bare", rot=LIE, verts=6)
export("ShopCorbel")

reset()
frame(0, 0, 2.12, 0.72, -0.035, 0.05, 0.07, "Iron")
box((0, -0.012, 0), (2.12, 0.012, 0.72), "NightGlass")
for k in (-1, 0, 1): box((k * 0.53, -0.035, 0), (0.026, 0.045, 0.72), "Iron")
box((0, -0.036, 0.0), (2.12, 0.04, 0.026), "Iron")
box((0, -0.06, -0.42), (2.3, 0.12, 0.035), "Bare")
box((0.79, -0.07, 0.03), (0.62, 0.02, 0.15), "Plank", rot=(0, 0.12, 0)); box((0.8, -0.09, -0.16), (0.6, 0.02, 0.13), "Plank", rot=(0, -0.09, 0))      # one pane is boarded up
export("ShopWindow")

reset()
cyl((0, 0, 0), 0.2, 3.6, "Galv", rot=ALONG, verts=16)
for x in (-1.79, -0.6, 0.6, 1.79): cyl((x, 0, 0), 0.222, 0.03 if abs(x) < 1 else 0.02, "Galv", rot=ALONG, verts=16)
for x in (-1.2, 1.2):
    cyl((x, 0, 0), 0.207, 0.04, "Iron", rot=ALONG, verts=16)
    for s in (-1, 1): box((x, s * 0.2, 0.4), (0.03, 0.006, 0.78), "Iron")
box((0, -0.05, -0.2), (0.5, 0.26, 0.1), "Galv"); frame(0, 0, 0.44, 0.2, 0, 0.02, 0.02, "Iron")
for ob in parts[-4:]: ob.matrix_world = Matrix.Translation((0, -0.05, -0.255)) @ Matrix.Rotation(math.pi / 2, 4, "X") @ ob.matrix_world
for k in range(6): box((-0.18 + k * 0.072, -0.05, -0.252), (0.03, 0.18, 0.006), "Iron")
export("ShopDuct")

reset()
for y, z, r, m in ((-0.13, 0, 0.045, "Galv"), (0.0, 0.02, 0.06, "CagePaint"), (0.14, 0, 0.03, "Copper")):
    cyl((0, y, z), r, 3.6, m, rot=ALONG, verts=10)
    for x in (-1.78, 0.9): cyl((x, y, z), r + 0.014, 0.04, "Iron", rot=ALONG, verts=10)
for x in (-1.2, 0.3, 1.5):
    box((x, 0, -0.07), (0.04, 0.44, 0.03), "Iron")
    for s in (-1, 1): cyl((x, s * 0.2, 0.31), 0.007, 0.76, "Bare", verts=6)
cyl((-0.5, 0, 0.02), 0.085, 0.16, "Iron", rot=ALONG, verts=10); cyl((-0.5, 0, -0.1), 0.014, 0.18, "Bare", verts=8); torus((-0.5, 0, -0.19), 0.085, 0.012, "TinRed", seg=16, minor_seg=6)
for a in (0, math.pi / 2): box((-0.5, 0, -0.19), (0.17, 0.014, 0.01), "TinRed", rot=(0, 0, a))
export("ShopPipes")

reset()                                                                             # the tubes: Unity, at z -1.135, y +-0.07
for s in (-1, 1):
    for j in range(13): torus((s * 0.5, 0, -0.04 - j * 0.078), 0.02, 0.0045, "Bare", rot=(math.pi / 2, 0, math.pi / 2 if j % 2 else 0), seg=8, minor_seg=4)
    box((s * 0.66, 0, -1.12), (0.03, 0.24, 0.075), "Iron")
box((0, 0, -1.05), (1.35, 0.1, 0.05), "Iron", bevel=0.006)
for s in (-1, 1): box((0, s * 0.105, -1.09), (1.35, 0.125, 0.008), "ChipGreen", rot=(-s * 0.5, 0, 0))
export("ShopTubeLamp")

# ---------------- the rack of sets
def tv(x, z, w, h, d, shell, face, on, y=-0.24, tilt=0.0):
    first = len(parts)
    box((0, 0, h / 2), (w, d * 0.55, h), shell, bevel=0.012); box((0, d * 0.36, h / 2 + 0.01), (w * 0.72, d * 0.3, h * 0.7), "Onyx", bevel=0.02)
    sw = w * 0.68; sh = h * 0.72; cx = -w * 0.12
    box((0, -d * 0.275 - 0.003, h / 2), (w * 0.94, 0.012, h * 0.9), face, bevel=0.004)
    frame(cx, h / 2, sw - 0.03, sh - 0.03, -d * 0.275 - 0.014, 0.022, 0.016, "Onyx")
    first_s = len(parts); sphere((cx, -d * 0.275 - 0.004, h / 2), 0.5, on, seg=14, rings=10, scale=(sw * 0.98, 0.045, sh * 0.98))
    kx = w * 0.355
    for j, r in enumerate((0.026, 0.02)): cyl((kx, -d * 0.275 - 0.018, h * (0.76 - j * 0.17)), r * w / 0.55, 0.022, "Bare", rot=LIE, verts=10)
    for j in range(4): box((kx, -d * 0.275 - 0.01, h * (0.2 + j * 0.055)), (w * 0.14, 0.006, 0.006), "Onyx")
    for s in (-1, 1): box((s * w * 0.36, 0, 0.0), (0.04, d * 0.4, 0.012), "Onyx")
    if tilt: turn(first, tilt, "Z")
    for ob in parts[first:]: ob.matrix_world = Matrix.Translation((x, y, z + 0.006)) @ ob.matrix_world
def aerial(x, z, y=-0.2):
    cyl((x, y, z + 0.012), 0.035, 0.024, "Onyx", verts=10)
    for s in (-1, 1): cyl((x + s * 0.09, y, z + 0.17), 0.004, 0.34, "Bare", rot=(0, s * 0.52, 0), verts=5)
reset()
W = 3.0; levels = (0.12, 0.72, 1.3, 1.86)
for x in (-W / 2 + 0.02, 0, W / 2 - 0.02):
    for y in (-0.47, -0.03): box((x, y, 1.2), (0.04, 0.04, 2.4), "Iron")
for z in levels:
    box((0, -0.25, z - 0.012), (W, 0.46, 0.024), "Plank"); box((0, -0.482, z - 0.02), (W, 0.014, 0.05), "Iron")
box((0, -0.03, 2.39), (W, 0.04, 0.04), "Iron")
bar((-1.46, 0.75), (-0.04, 2.3), 0.03, 0.01, "Iron"); bar((0.04, 2.3), (1.46, 0.75), 0.03, 0.01, "Iron")
for ob in parts[-2:]: ob.matrix_world = Matrix.Translation((0, -0.008, 0)) @ ob.matrix_world
sets = [(-1.12, 0.12, .62, .50, .44, "Plank", "Cream", "DeadScreen", 0), (-0.42, 0.12, .58, .47, .44, "Onyx", "Galv", "Static", .05), (0.46, 0.12, .7, .53, .46, "Plank", "Onyx", "DeadScreen", 0), (1.16, 0.12, .5, .42, .42, "TinRed", "Cream", "DeadScreen", -.12),
        (-1.1, 0.72, .66, .5, .46, "Onyx", "Cream", "Static", 0), (-0.4, 0.72, .52, .42, .42, "TinTeal", "Cream", "DeadScreen", .1), (0.42, 0.72, .62, .5, .46, "Plank", "Cream", "Static", -.04), (1.1, 0.72, .6, .46, .44, "Onyx", "Galv", "Static", 0),
        (-1.14, 1.3, .54, .44, .42, "Cream", "Onyx", "DeadScreen", 0), (-0.48, 1.3, .68, .5, .46, "Plank", "Onyx", "Static", 0), (0.38, 1.3, .54, .43, .42, "TinMustard", "Cream", "DeadScreen", .06), (1.08, 1.3, .66, .5, .46, "Plank", "Cream", "DeadScreen", -.05),
        (-1.06, 1.86, .6, .46, .44, "Plank", "Cream", "Static", .06), (0.62, 1.86, .56, .44, .42, "Onyx", "Cream", "Static", -.08)]
for s in sets: tv(*s[:8], tilt=s[8])
aerial(-1.06, 2.33); aerial(0.62, 2.31)
hose([(-0.3, -0.1, 1.9), (-0.2, -0.46, 1.875), (-0.05, -0.5, 1.72), (0.02, -0.505, 1.4), (0.0, -0.505, 0.9)], 0.007, "Onyx"); hose([(1.0, -0.3, 1.87), (1.2, -0.5, 1.8), (1.32, -0.51, 1.4), (1.42, -0.5, 1.0)], 0.007, "Onyx")
export("ShopTvWall")

# ---------------- the till's bars: 2.7 wide, from the top (1.0) to 2.35, a hatch in the middle
reset()
y = -0.27
for x in (-1.32, -0.45, 0.45, 1.32): box((x, y, 1.675), (0.045, 0.045, 1.35), "CagePaint", bevel=0.003)
box((0, y, 2.33), (2.7, 0.06, 0.06), "CagePaint", bevel=0.003); box((0, y, 1.02), (2.7, 0.05, 0.04), "CagePaint"); box((0, y, 1.6), (2.68, 0.03, 0.03), "CagePaint")
for k in range(25):
    x = -1.2 + k * 0.1
    if abs(abs(x) - 0.45) < 0.03: continue
    low = 1.6 if abs(x) < 0.44 else 1.02
    cyl((x, y, (low + 2.31) / 2), 0.0075, 2.31 - low, "Bare", verts=6)
for s in (-1, 1): box((s * 1.32, 0.0, 2.33), (0.04, 0.5, 0.04), "CagePaint")
box((0, y - 0.036, 2.33), (0.9, 0.012, 0.09), "Hazard")
export("ShopCage")

# ---------------- neon: a bolt in a ring, 1.3 across (origin: its middle, on the wall)
reset()
cyl((0, -0.03, 0), 0.66, 0.06, "Iron", rot=LIE, verts=32); cyl((0, -0.062, 0), 0.62, 0.01, "Onyx", rot=LIE, verts=32)
torus((0, -0.1, 0), 0.585, 0.028, "NeonRed", rot=LIE, seg=40, minor_seg=6)
pts = [(0.10, 0.46), (-0.24, -0.03), (-0.03, -0.03), (-0.12, -0.46), (0.25, 0.08), (0.03, 0.08)]
for scale, m in ((1.0, "NeonYellow"),):
    q = [(x * scale, z * scale) for x, z in pts]
    for a, b in zip(q, q[1:] + q[:1]):
        L = math.hypot(b[0] - a[0], b[1] - a[1]); cyl(((a[0] + b[0]) / 2, -0.1, (a[1] + b[1]) / 2), 0.024, L, m, rot=(0, math.atan2(b[0] - a[0], b[1] - a[1]), 0), verts=6)
    for p in q: sphere((p[0], -0.1, p[1]), 0.024, m, seg=6, rings=4)
for a in (0.4, 1.6, 2.7, 3.9, 5.2): cyl((0.585 * math.cos(a), -0.075, 0.585 * math.sin(a)), 0.012, 0.05, "Bare", rot=LIE, verts=6)
export("ShopBolt")

# ---------------- the switchboard: 1.7 x 0.34, 2.05 tall, its pipes up to 4.2
reset()
box((0, -0.15, 0.05), (1.6, 0.26, 0.1), "Onyx"); box((0, -0.15, 1.075), (1.7, 0.3, 1.95), "Iron", bevel=0.01)
for k, x in enumerate((-0.56, 0, 0.56)): panel(x, 0.42, 0.52, 0.56, -0.3)
box((0, -0.306, 1.38), (1.6, 0.014, 1.26), "ChipGreen")
for k, x in enumerate((-0.52, 0, 0.52)):                                            # dials
    cyl((x, -0.32, 1.8), 0.125, 0.03, "Onyx", rot=LIE, verts=24); cyl((x, -0.337, 1.8), 0.108, 0.006, "Cream", rot=LIE, verts=24)
    a = (-0.7, 0.35, 0.9)[k]; box((x + 0.035 * math.sin(a), -0.343, 1.8 + 0.035 * math.cos(a)), (0.007, 0.004, 0.09), "TinRed", rot=(0, a, 0))
    for j in range(7): b = -1.2 + j * 0.4; box((x + 0.088 * math.sin(b), -0.3415, 1.8 + 0.088 * math.cos(b)), (0.006, 0.003, 0.02), "Onyx", rot=(0, b, 0))
for r in range(2):                                                                  # two rows of breakers
    z = 1.46 - r * 0.25; box((-0.22, -0.322, z), (1.06, 0.022, 0.16), "Onyx", bevel=0.004)
    for j in range(10):
        off = (r * 7 + j) in (3, 12, 13); box((-0.67 + j * 0.1, -0.34, z), (0.07, 0.024, 0.11), "Bare", bevel=0.003); box((-0.67 + j * 0.1, -0.362, z + (-0.025 if off else 0.025)), (0.03, 0.03, 0.035), "TinRed" if off else "Onyx")
for j in range(6): sphere((0.45 + (j % 3) * 0.1, -0.322, 1.52 - (j // 3) * 0.11), 0.024, ("GemGreen", "GemAmber", "GemRed", "GemGreen", "GemGreen", "GemAmber")[j], seg=10, rings=6)
box((0.55, -0.325, 1.02), (0.34, 0.03, 0.5), "Onyx", bevel=0.004)                   # the big knife switch
for x in (0.47, 0.55, 0.63):
    for z in (0.86, 1.02): box((x, -0.35, z), (0.03, 0.03, 0.04), "Copper")
    box((x, -0.372, 0.98), (0.016, 0.03, 0.26), "Copper")
cyl((0.55, -0.4, 1.13), 0.014, 0.24, "TinRed", rot=ALONG, verts=8); box((-0.22, -0.32, 0.88), (1.06, 0.02, 0.24), "Hazard")
for x, r, m in ((-0.65, 0.045, "Galv"), (-0.5, 0.03, "Copper"), (-0.1, 0.045, "Galv"), (0.35, 0.03, "Galv"), (0.6, 0.055, "CagePaint")):
    cyl((x, -0.12, (2.05 + H) / 2), r, H - 2.05, m, verts=10); cyl((x, -0.12, 2.07), r + 0.018, 0.05, "Iron", verts=10)
for z in (2.7, 3.5): box((0, -0.075, z), (1.5, 0.03, 0.04), "Iron")
hose([(0.84, -0.2, 0.7), (1.0, -0.22, 0.4), (1.05, -0.35, 0.05), (1.3, -0.5, 0.02), (1.7, -0.45, 0.02)], 0.02, "Onyx", 9); hose([(0.84, -0.12, 0.9), (1.06, -0.12, 0.5), (1.12, -0.2, 0.05), (1.4, -0.3, 0.02), (1.65, -0.6, 0.02)], 0.02, "TinRed", 9)
export("ShopSwitchboard")

# ---------------- the gambling corner
reset()                                                                             # 4 m of bulbs between two hooks (origin: the ceiling, middle)
drop = lambda x: -0.05 - 0.24 * (1 - (x / 2) ** 2)
hose([(-2 + k * 0.5, 0, drop(-2 + k * 0.5)) for k in range(9)], 0.006, "Onyx")
for s in (-1, 1): cyl((s * 2, 0, -0.03), 0.008, 0.06, "Bare", verts=6)
for k in range(11):
    x = -1.8 + k * 0.36; z = drop(x); cyl((x, 0, z - 0.03), 0.015, 0.05, "Onyx", verts=8); sphere((x, 0, z - 0.08), 0.034, "LampA" if k % 2 == 0 else "LampB", seg=8, rings=6)
export("ShopBulbString")
reset()                                                                             # a card table, a hand left lying on it
cyl((0, 0, 0.02), 0.3, 0.04, "Iron", verts=20); cyl((0, 0, 0.37), 0.045, 0.66, "Iron", verts=12); cyl((0, 0, 0.715), 0.58, 0.05, "Plank", verts=28, bevel=0.01); cyl((0, 0, 0.742), 0.5, 0.008, "Baize", verts=28)
torus((0, 0, 0.74), 0.545, 0.03, "TinRed", seg=28, minor_seg=6)
random.seed(4)
for a0 in (0.3, 2.4, 4.4):
    for j in range(5): a = a0 + (j - 2) * 0.13; box((0.36 * math.cos(a), 0.36 * math.sin(a), 0.7475 + j * 0.0012), (0.062, 0.09, 0.0012), "Cream" if j % 2 else "Label", rot=(0, 0, a + math.pi / 2))
    a = a0 + 0.62
    for t in range(3):
        for j in range(2 + (t * 2 + int(a0)) % 5): cyl((0.33 * math.cos(a + t * 0.17), 0.33 * math.sin(a + t * 0.17), 0.749 + j * 0.0062), 0.02, 0.006, ("TinRed", "TinNavy", "Cream")[t], verts=12)
for j in range(4): box((-0.05 + j * 0.055, 0.02 - j * 0.012, 0.7475 + j * 0.001), (0.062, 0.09, 0.0012), "Cream", rot=(0, 0, 0.2 * j - 0.3))
export("ShopCardTable")
