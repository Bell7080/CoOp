# The other gambling machines in the prize wheel's style (2026-12-22 우성: "다른 도박 기계들도 퀄리티 높여봐"): lacquered
# mahogany, brass, buttoned velvet, seated bulbs, clear glass. No writing but the pachinko's pocket numbers.
# Conventions as in make_shop.py: front faces Blender -Y, metres, origin on the floor under the machine unless said
# otherwise; the import turns (x, y, z) into Unity's (-x, z, -y). Bulbs driven by the scripts are placed by
# ElecMoleCasino.cs in the brass seats modelled here (ARCH_BULBS, the gacha's collar).
#   ShopGacha / Crank / Heap / CapsuleTop / CapsuleBottom / Prize    the capsule machine; the heap (origin at the
#                        globe's centre) churns when the crank turns; the capsule opens at its seam; the prize gem
#   ShopPachinko / PachinkoMill / PachinkoHandle / PachinkoPocket / PachinkoNumber50,6,2,1,0    the board layout
#                        (pins, pockets) must match PachinkoMachine.cs; a pocket plate per pocket lights up on its own
#   CasinoSlotBody / Reel / Lever / Arrow    three rows show in the window; reel stops as in SlotMachine.cs
#   CasinoPusherBody / Plate / Cell / Pile   the pile is the cells behind the two rows that can fall
# usage: blender --background --python make_machines.py -- <model_dir> [names to export, comma separated]
import sys, os, math, random
here = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[sys.argv.index("--") + 1:]
names = set(argv[1].split(",")) if len(argv) > 1 else None
def borrow(file, start, end):
    source = open(os.path.join(here, file), encoding="utf-8").read()
    a = source.index(start) if start else 0
    exec(compile(source[a:source.index(end)], file, "exec"), globals())
borrow("make_roulette.py", None, "# ---------------- the stand")
from mathutils import Vector, Matrix
borrow("make_shop_items.py", "def bolt(", "def icon(")
borrow("make_casino.py", "def turn(", "# ============================================================== character")
only = names
COLORS.update({"Onyx": (0.05, 0.04, 0.05), "CaseGlass": (0.8, 0.9, 1), "GemBlue": (0.03, 0.15, 0.6), "GemPink": (0.8, 0.1, 0.35),
               "LacqBlue": (0.04, 0.16, 0.6), "LacqNavy": (0.02, 0.07, 0.3), "Pocket": (0.5, 0.5, 0.5), "Label": (0.92, 0.9, 0.8)})

def upright(profile, m, seg=24, at=(0, 0, 0)):
    """A (radius, height) outline turned about the vertical axis."""
    ob = lathe(profile, m, seg=seg)
    ob.rotation_euler = (math.pi / 2, 0, 0)
    ob.location = at
    return ob

def arc_tube(r, tube, y, zc, m, a0=0.0, a1=math.pi, seg=24, minor=6):
    """A bent bar in the XZ plane, angles from +X over the top."""
    bm = bmesh.new()
    rings = []
    for k in range(seg + 1):
        a = a0 + (a1 - a0) * k / seg
        rings.append([bm.verts.new(((r + tube * math.cos(t)) * math.cos(a), y + tube * math.sin(t), zc + (r + tube * math.cos(t)) * math.sin(a)))
                      for t in (math.tau * j / minor for j in range(minor))])
    for a, b in zip(rings, rings[1:]):
        for j in range(minor): bm.faces.new((a[j], a[(j + 1) % minor], b[(j + 1) % minor], b[j]))
    bm.faces.new(rings[0]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("arc"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("arc", me)
    bpy.context.collection.objects.link(ob)
    return add(ob, m)

def plate(points, y, depth, m):
    """A flat (x, z) outline facing -Y at `y`, `depth` thick."""
    bm = bmesh.new()
    f = bm.faces.new([bm.verts.new((x, y, z)) for x, z in points])
    for v in bmesh.ops.extrude_face_region(bm, geom=[f])["geom"]:
        if isinstance(v, bmesh.types.BMVert): v.co.y += depth
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("plate"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("plate", me)
    bpy.context.collection.objects.link(ob)
    return add(ob, m)

def frame(x, z, w, h, y, bar_w, depth, m="Brass"):
    """Four bevelled bars round a w x h opening."""
    for s in (-1, 1):
        box((x, y, z + s * (h + bar_w) / 2), (w + bar_w * 2, depth, bar_w), m, bevel=min(bar_w, depth) * 0.25)
        box((x + s * (w + bar_w) / 2, y, z), (bar_w, depth, h), m, bevel=min(bar_w, depth) * 0.25)

def velvet(x, z, w, h, y, gap=0.09, clear=0.0):
    """A buttoned velvet panel in a brass frame, its face at `y`; no studs within `clear` of the middle."""
    box((x, y + 0.01, z), (w, 0.02, h), "Velvet", bevel=0.005)
    frame(x, z, w, h, y, 0.022, 0.024)
    rows = max(1, int((h - 0.05) / gap))
    for r in range(rows):
        n = max(1, int((w - 0.05) / gap)) - r % 2
        for c in range(n):
            px, pz = (c - (n - 1) / 2) * gap, (r - (rows - 1) / 2) * gap
            if math.hypot(px, pz) < clear: continue
            sphere((x + px, y - 0.002, z + pz), 0.009, "Brass", seg=6, rings=4)

def columns(x, y, z0, z1, r=0.026):
    for s in (-1, 1):
        cyl((s * x, y, (z0 + z1) / 2), r, z1 - z0, "Mahogany", verts=10)
        for k in range(3):
            a = math.radians(-45 + 45 * k)
            box((s * x + r * math.sin(a), y - r * math.cos(a), (z0 + z1) / 2), (0.006, 0.006, z1 - z0 - 0.1), "Brass", rot=(0, 0, a))
        for z, rr in ((z0 + 0.012, r * 1.4), (z0 + 0.036, r * 1.2), (z1 - 0.036, r * 1.2), (z1 - 0.012, r * 1.4)):
            cyl((s * x, y, z), rr, 0.024, "Brass", verts=10, bevel=0.004)

def seat(x, y, z, r=0.026): cyl((x, y, z), r, 0.016, "Brass", rot=LIE, verts=8)

def rays(zc, y, r0, r1, n=9, spread=20):
    for k in range(n):
        ob = radial(r0, r1 if k % 2 == 0 else r0 + (r1 - r0) * 0.7, math.radians((k - (n - 1) / 2) * spread), 0.026 if k % 2 == 0 else 0.016, y, 0.01, "Brass", taper=0.4)
        ob.location.z += zc

def arch(r, zc, y0, y1, ring):
    """The rounded top: a mahogany half drum, a velvet face between two brass arcs with seats for 11 bulbs at `ring`."""
    half_drum((0, (y0 + y1) / 2, zc), r, y1 - y0, "Mahogany")
    half_drum((0, y0 - 0.004, zc), r - 0.02, 0.012, "Velvet")
    arc_tube(r - 0.008, 0.017, y0 - 0.006, zc, "Brass")
    arc_tube(r - 0.008, 0.012, y1 - 0.02, zc, "Brass")
    arc_tube(ring - 0.05, 0.011, y0 - 0.01, zc, "Brass", seg=20)
    box((0, y0 - 0.008, zc + 0.006), (r * 2, 0.03, 0.022), "Brass", bevel=0.005)
    for k in range(11):
        a = math.radians(10 + 16 * k)
        seat(ring * math.cos(a), y0 - 0.014, zc + ring * math.sin(a))

def finial(z, y=0.0):
    upright([(0, -0.02), (0.05, -0.02), (0.052, 0.0), (0.03, 0.012), (0.018, 0.03), (0.0, 0.032)], "Brass", seg=12, at=(0, y, z))
    sphere((0, y, z + 0.045), 0.026, "GemRed", seg=8, rings=6)

def medal(x, y, z, r, dark=False):
    first = len(parts)
    lathe([(0.0, 0.0), (r, 0.0), (r, -0.01), (r * 0.86, -0.018), (r * 0.8, -0.008), (0.0, -0.008)], "Brass", seg=20)
    parts[first].location = (x, y, z)
    if dark: cyl((x, y - 0.0085, z), r * 0.8, 0.003, "Onyx", rot=LIE, verts=20)

def seven(loc, h, m):
    ob = plate([(-0.32 * h, 0.5 * h), (0.34 * h, 0.5 * h), (0.34 * h, 0.3 * h), (0.04 * h, -0.5 * h), (-0.2 * h, -0.5 * h), (0.09 * h, 0.27 * h), (-0.32 * h, 0.27 * h)], -0.06 * h, 0.12 * h, m)
    ob.location = loc

def jewel(first):
    """The borrowed symbols in this set's glossy colours."""
    swap = {"Red": "GemRed", "Gold": "GemAmber", "Yellow": "GemAmber", "Green": "GemGreen", "Dark": "Onyx", "White": "GemAmber", "Label": "Ivory", "Chrome": "Brass"}
    for ob in parts[first:]:
        slot = ob.data.materials[0].name
        if slot in swap: ob.data.materials[0] = M[swap[slot]]

# ============================================================== capsule machine
# crank boss at (0, -0.285, 0.56), the chute's tray at z 0.2 - 0.27: GachaMachine / ElecMoleCasino expect them there
GLOBE_Z = 1.18
reset()
box((0, 0, 0.05), (0.56, 0.5, 0.07), "Dark", bevel=0.01)
for sx in (-1, 1):
    for sy in (-1, 1): sphere((sx * 0.23, sy * 0.2, 0.02), 0.03, "Brass", seg=8, rings=6, scale=(1, 1, 0.66))
box((0, 0, 0.095), (0.545, 0.485, 0.02), "Brass", bevel=0.005)
box((0, 0, 0.49), (0.5, 0.44, 0.78), "Mahogany", bevel=0.012)
columns(0.245, -0.212, 0.105, 0.875)
box((0, 0, 0.885), (0.55, 0.49, 0.024), "Brass", bevel=0.007)
velvet(0, 0.6, 0.38, 0.42, -0.226, gap=0.075, clear=0.135)
lathe([(0.0, 0.0), (0.118, 0.0), (0.118, -0.014), (0.1, -0.026), (0.092, -0.016), (0.075, -0.016), (0.07, -0.05), (0.0, -0.05)], "Brass", seg=24, y0=-0.232)
parts[-1].location.z = 0.56
for k in range(12):                                                                # the ratchet's studs round the boss
    a = math.tau * k / 12
    sphere((0.109 * math.sin(a), -0.254, 0.56 + 0.109 * math.cos(a)), 0.007, "Ivory", seg=6, rings=4)
box((0.145, -0.24, 0.75), (0.055, 0.03, 0.085), "Brass", bevel=0.007)              # coin slot
box((0.145, -0.2565, 0.75), (0.009, 0.004, 0.05), "Onyx")
box((0, -0.222, 0.275), (0.2, 0.014, 0.13), "Onyx")                                # the chute's mouth
frame(0, 0.275, 0.19, 0.12, -0.232, 0.02, 0.03)
box((0, -0.3, 0.206), (0.23, 0.15, 0.018), "Brass", bevel=0.004)                   # tray
box((0, -0.37, 0.228), (0.23, 0.012, 0.05), "Brass", bevel=0.004)
for s in (-1, 1): box((s * 0.11, -0.3, 0.228), (0.012, 0.15, 0.05), "Brass", bevel=0.004)
box((0, -0.3, 0.2165), (0.2, 0.125, 0.004), "Velvet")
for s in (-1, 1):                                                                  # a star medallion on each side
    first = len(parts)
    medal(0, 0, 0, 0.12); star((0, -0.01, 0), 0.085, 0.01, "Ivory"); sphere((0, -0.022, 0), 0.02, "GemRed", seg=8, rings=5)
    for ob in parts[first:]:
        ob.matrix_world = Matrix.Translation((s * 0.25, 0.0, 0.52)) @ Matrix.Rotation(s * math.pi / 2, 4, "Z") @ ob.matrix_basis
upright([(0, 0.895), (0.262, 0.895), (0.268, 0.91), (0.262, 0.945), (0.215, 0.962), (0.18, 0.99), (0.16, 0.99), (0.14, 0.965), (0, 0.962)], "Brass", seg=28)
for k in range(12):
    a = math.tau * (k + 0.5) / 12
    cyl((0.262 * math.sin(a), -0.262 * math.cos(a), 0.928), 0.02, 0.014, "Brass", rot=(math.pi / 2, 0, a), verts=8)
sphere((0, 0, GLOBE_Z), 0.235, "CaseGlass", seg=24, rings=14)
for a in (45, 135): torus((0, 0, GLOBE_Z), 0.24, 0.0055, "Brass", rot=(math.pi / 2, 0, math.radians(a)), seg=32, minor_seg=5)
upright([(0, 1.385), (0.11, 1.385), (0.118, 1.4), (0.1, 1.418), (0.05, 1.436), (0.03, 1.462), (0, 1.464)], "Brass", seg=20)
sphere((0, 0, 1.484), 0.034, "GemRed", seg=10, rings=7)
export("ShopGacha")

reset()                                                                             # the crank, axis along Y
cyl((0, -0.012, 0), 0.062, 0.024, "Brass", rot=LIE, verts=20, bevel=0.005)
box((0, -0.036, 0), (0.2, 0.026, 0.036), "Brass", bevel=0.009, segments=2)
sphere((0, -0.052, 0), 0.02, "GemRed", seg=8, rings=5, scale=(1, 0.6, 1))
for s in (-1, 1):
    cyl((s * 0.082, -0.06, 0), 0.012, 0.03, "Brass", rot=LIE, verts=8)
    sphere((s * 0.082, -0.084, 0), 0.023, "Ivory", seg=10, rings=6)
export("ShopGachaCrank")

GEMS = ["GemRed", "GemBlue", "GemAmber", "GemGreen", "GemPink"]
def capsule(p, r, m, tilt, top=True, bottom=True, seg=10, rings=6):
    first = len(parts)
    if bottom: hemisphere((0, 0, 0), r, m, up=False, seg=seg, rings=rings)
    if top: hemisphere((0, 0, 0), r, "Ivory", up=True, seg=seg, rings=rings)
    if bottom: cyl((0, 0, -0.002), r * 1.05, 0.006, "Brass", verts=seg)
    m4 = Matrix.Translation(Vector(p)) @ Matrix.Rotation(tilt[0], 4, "X") @ Matrix.Rotation(tilt[1], 4, "Y")
    for ob in parts[first:]: ob.matrix_world = m4 @ ob.matrix_basis

reset()                                                                             # the heap, origin at the globe's centre
random.seed(11)
R, r = 0.226, 0.04
placed = []
for i in range(40):                                                                 # each capsule takes the lowest free place it finds
    best = None
    for t in range(1500):
        d = random.uniform(0, 1) ** 0.5 * (R - r); a = random.uniform(0, math.tau)
        z = random.uniform(-(R - r), 0.03)
        p = (d * math.cos(a), d * math.sin(a), z)
        if math.sqrt(d * d + z * z) > R - r - 0.002 or (best and z >= best[2]): continue
        if all((p[0] - q[0]) ** 2 + (p[1] - q[1]) ** 2 + (p[2] - q[2]) ** 2 > (2 * r * 1.04) ** 2 for q in placed): best = p
    if best is None: break
    placed.append(best)
    capsule(best, r, GEMS[i % 5], (random.uniform(-1.4, 1.4), random.uniform(-1.4, 1.4)))
print("HEAP", len(placed))
export("ShopGachaHeap")
reset(); capsule((0, 0, 0), 0.045, "GemRed", (0, 0), top=False, seg=14, rings=8)
parts[0].data.materials.clear(); parts[0].data.materials.append(M["Prize"])
export("ShopGachaCapsuleBottom")
reset(); hemisphere((0, 0, 0), 0.045, "Ivory", up=True, seg=14, rings=8); export("ShopGachaCapsuleTop")
reset(); cone((0, 0, 0.008), 0.024, 0.016, "Pocket", verts=8, r2=0.014); cone((0, 0, -0.014), 0.0, 0.028, "Pocket", verts=8, r2=0.024); export("ShopGachaPrize")

# ============================================================== pachinko
# Board: front face at y -0.18, centre x 0 / z 1.33, 0.6 x 0.78. Pins: 8 rows, row i has i+1 pins at
# x = (j - i/2) * 0.06, z = 1.6 - i * 0.055. 9 pockets at x = (k - 4) * 0.06 between dividers, z 1.06 .. 1.16.
# Glass in front at y -0.237 (the ball runs at y -0.205).
BOARD_Y = -0.18
reset()
box((0, 0, 0.05), (0.82, 0.54, 0.1), "Dark", bevel=0.01)
box((0, 0, 0.11), (0.8, 0.53, 0.022), "Brass", bevel=0.006)
box((0, 0, 0.45), (0.76, 0.5, 0.68), "Mahogany", bevel=0.012)
columns(0.365, -0.24, 0.12, 0.79)
velvet(0, 0.42, 0.56, 0.42, -0.256, clear=0.15)
medal(0, -0.258, 0.42, 0.13)
star((0, -0.268, 0.42), 0.095, 0.01, "Ivory")
sphere((0, -0.28, 0.42), 0.026, "GemRed", seg=8, rings=6)
box((0, 0.06, 1.33), (0.78, 0.38, 1.08), "Mahogany", bevel=0.012)                  # the case
for s in (-1, 1):
    for z in (0.95, 1.71): box((s * 0.391, 0.06, z), (0.012, 0.3, 0.018), "Brass")  # inlaid lines on the sides
    for y in (-0.08, 0.2): box((s * 0.391, y, 1.33), (0.012, 0.018, 0.76), "Brass")
box((0, BOARD_Y + 0.02, 1.33), (0.62, 0.04, 0.84), "LacqBlue")                     # the playfield, a sunburst in two blues
def to_edge(a):
    dx, dz = math.sin(a), math.cos(a)
    return min(0.31 / abs(dx) if abs(dx) > 1e-6 else 9, 0.56 / dz if dz > 1e-6 else 9)
for k in range(-7, 8, 2):
    a0, a1 = math.radians(k * 11.2 - 5.6), math.radians(k * 11.2 + 5.6)
    pts = [(0.03 * math.sin(a0), 1.17 + 0.03 * math.cos(a0))] + [(to_edge(a) * math.sin(a), 1.17 + to_edge(a) * math.cos(a)) for a in (a0, (a0 + a1) / 2, a1)] + [(0.03 * math.sin(a1), 1.17 + 0.03 * math.cos(a1))]
    plate(pts, BOARD_Y - 0.0015, 0.003, "LacqNavy")
for s in (-1, 1):                                                                   # side bezels: velvet with chasing bulbs
    box((s * 0.352, -0.19, 1.33), (0.076, 0.12, 0.94), "Mahogany")
    box((s * 0.352, -0.252, 1.33), (0.05, 0.008, 0.9), "Velvet")
    for x in (0.319, 0.385): box((s * x, -0.25, 1.33), (0.014, 0.022, 0.94), "Brass", bevel=0.004)
    for i in range(7):
        z = 0.96 + i * 0.1235
        cyl((s * 0.352, -0.258, z), 0.021, 0.012, "Brass", rot=LIE, verts=8)
        sphere((s * 0.352, -0.27, z), 0.017, "LampA" if i % 2 == 0 else "LampB", seg=8, rings=5)
for z in (0.875, 1.785): box((0, -0.2, z), (0.78, 0.12, 0.05), "Brass", bevel=0.01)
box((0, -0.237, 1.33), (0.624, 0.004, 0.86), "CaseGlass")
for i in range(8):                                                                  # ball-headed pins
    for j in range(i + 1):
        x, z = (j - i / 2) * 0.06, 1.6 - i * 0.055
        cyl((x, BOARD_Y - 0.0165, z), 0.0045, 0.033, "Brass", rot=LIE, verts=6)
        sphere((x, BOARD_Y - 0.035, z), 0.008, "Brass", seg=6, rings=4)
for s in (-1, 1): cyl((s * 0.21, BOARD_Y - 0.002, 1.52), 0.041, 0.004, "Brass", rot=LIE, verts=16)   # behind the windmills
for k in range(10):                                                                 # pocket walls with ball tops
    x = (k - 4.5) * 0.06
    box((x, BOARD_Y - 0.0175, 1.1), (0.006, 0.035, 0.12), "Brass")
    cyl((x, BOARD_Y - 0.0175, 1.162), 0.007, 0.035, "Brass", rot=LIE, verts=6)
box((0, BOARD_Y - 0.0175, 1.035), (0.6, 0.035, 0.012), "Brass")
box((0, BOARD_Y - 0.003, 0.965), (0.6, 0.006, 0.1), "Velvet")                      # below the pockets
for k in range(3): star(((k - 1) * 0.17, BOARD_Y - 0.006, 0.965), 0.036, 0.004, "Brass")
arc_tube(0.186, 0.006, BOARD_Y - 0.018, 0, "Brass", 0, math.pi * 0.62, seg=16)      # the launch rail follows the ball's way
for v in parts[-1].data.vertices: v.co.z *= 0.68
parts[-1].location = (0.074, 0, 1.62)
box((0.26, BOARD_Y - 0.0175, 1.405), (0.01, 0.035, 0.43), "Brass")
cyl((0.236, BOARD_Y - 0.001, 1.2), 0.02, 0.004, "Onyx", rot=LIE, verts=12)          # where the ball comes out
upright([(0, 0.8), (0.31, 0.8), (0.33, 0.815), (0.335, 0.858), (0.318, 0.862), (0.305, 0.835), (0, 0.832)], "Brass", seg=28, at=(0, -0.25, 0))   # the ball bowl
for v in parts[-1].data.vertices: v.co.z *= 0.56                                    # an oval (its Z becomes -Y)
random.seed(3)
balls = []
while len(balls) < 34:
    x, y = random.uniform(-0.2, 0.2), random.uniform(-0.35, -0.29)
    if any(math.hypot(x - a, y - b) < 0.0245 for a, b in balls): continue
    balls.append((x, y)); sphere((x, y, 0.844), 0.012, "Chrome", seg=8, rings=5)
cyl((0.3, -0.29, 0.72), 0.058, 0.09, "Brass", rot=LIE, verts=16, bevel=0.008)       # the launcher's boss (front at y -0.335)
box((0, -0.02, 1.895), (0.82, 0.46, 0.05), "Mahogany", bevel=0.008)
box((0, -0.02, 1.868), (0.8, 0.45, 0.018), "Brass", bevel=0.005)
arch(0.4, 1.92, -0.235, 0.2, 0.33)
rays(1.95, -0.248, 0.08, 0.245)
medal(0, -0.244, 2.03, 0.095, dark=True)
star((0, -0.254, 2.03), 0.075, 0.012, "GemAmber")
finial(2.335)
export("ShopPachinko")
reset()                                                                             # a windmill, axle along Y
for k in range(6):
    first = len(parts)
    plate([(0, 0.004), (0.012, 0.012), (0.012, 0.034), (0, 0.036)], -0.003, 0.004, "GemRed" if k % 2 else "Ivory")
    turn(first, math.tau * k / 6, "Y")
cyl((0, -0.003, 0), 0.008, 0.01, "Brass", rot=LIE, verts=8)
export("PachinkoMill")
reset()                                                                             # the launcher's knob, turning about Y
cyl((0, -0.015, 0), 0.046, 0.03, "GemRed", rot=LIE, verts=16, bevel=0.006)
for k in range(3):
    first = len(parts)
    box((0, -0.018, 0.05), (0.024, 0.024, 0.036), "Brass", bevel=0.006)
    turn(first, math.radians(-70 + 70 * k), "Y")
cyl((0, -0.034, 0), 0.026, 0.012, "Brass", rot=LIE, verts=12, bevel=0.003)
export("PachinkoHandle")
reset(); box((0, -0.004, 0), (0.054, 0.008, 0.12), "Pocket"); export("PachinkoPocket")
for n in ("50", "6", "2", "1", "0"):
    reset(); letters(n, 0.036, 0, "Ivory", y=-0.0085, depth=0.003, width=0.043 if n == "50" else 0.014 if n == "1" else 0.024); export("PachinkoNumber" + n)

# ============================================================== 777 slot machine: the reels' axle at (0, 0.035, 1.17)
REEL_Z, REEL_R = 1.17, 0.235
reset()
box((0, 0.03, 0.05), (0.7, 0.64, 0.1), "Dark", bevel=0.01)
box((0, 0.03, 0.11), (0.69, 0.62, 0.022), "Brass", bevel=0.006)
box((0, 0.03, 0.46), (0.64, 0.6, 0.7), "Mahogany", bevel=0.012)
columns(0.31, -0.265, 0.12, 0.79)
velvet(0, 0.56, 0.48, 0.3, -0.276, clear=0.16)
box((0, -0.281, 0.56), (0.37, 0.012, 0.15), "Onyx", bevel=0.004)                    # the best three lines, as pictures
frame(0, 0.56, 0.36, 0.14, -0.287, 0.012, 0.014)
first = len(parts)
for k, kind in enumerate(("Seven", "Bolt", "Bell")): symbol(kind, (-0.115 + k * 0.115, -0.3, 0.56), 0.1)
jewel(first)
box((0, -0.272, 0.285), (0.4, 0.012, 0.1), "Onyx")                                  # the coin tray
frame(0, 0.285, 0.39, 0.09, -0.28, 0.018, 0.026)
box((0, -0.34, 0.2), (0.46, 0.15, 0.018), "Brass", bevel=0.004)
box((0, -0.41, 0.228), (0.46, 0.014, 0.06), "Brass", bevel=0.005)
for s in (-1, 1): box((s * 0.224, -0.34, 0.228), (0.014, 0.15, 0.06), "Brass", bevel=0.005)
box((0, -0.34, 0.2105), (0.43, 0.125, 0.004), "Velvet")
prism([(-0.37, 0.8), (-0.37, 0.832), (-0.27, 0.9), (0.33, 0.9), (0.33, 0.8)], -0.35, 0.35, "Mahogany", bevel=0.006)    # the ledge
box((0, -0.37, 0.816), (0.71, 0.02, 0.036), "Brass", bevel=0.005)
for s in (-1, 1):
    box((s * 0.3, 0.04, 1.17), (0.06, 0.58, 0.54), "Mahogany")                      # the reels' housing
    box((s * 0.268, 0.04, 1.17), (0.006, 0.56, 0.52), "Onyx")
box((0, 0.31, 1.17), (0.6, 0.04, 0.54), "Onyx")
box((0, 0.03, 1.47), (0.66, 0.6, 0.06), "Mahogany")
box((0, -0.2575, 1.375), (0.66, 0.025, 0.14), "Mahogany"); box((0, -0.2575, 0.97), (0.66, 0.025, 0.14), "Mahogany")    # the face round the window
for s in (-1, 1): box((s * 0.275, -0.2575, 1.1725), (0.11, 0.025, 0.265), "Mahogany")
frame(0, 1.1725, 0.44, 0.265, -0.272, 0.022, 0.032)
for s in (-1, 1): box((s * 0.07, -0.262, 1.1725), (0.012, 0.022, 0.265), "Brass")
box((0, -0.253, 1.1725), (0.44, 0.003, 0.265), "CaseGlass")
frame(0, 1.1725, 0.6, 0.5, -0.27, 0.014, 0.014)
for s in (-1, 1):
    for z in (0.965, 1.38): sphere((s * 0.262, -0.272, z), 0.013, "Brass", seg=8, rings=5)
    for k in range(5): sphere((-0.18 + k * 0.09, -0.271, 1.375), 0.009, "Ivory" if k % 2 else "GemRed", seg=6, rings=4)
box((0.17, -0.276, 0.97), (0.085, 0.016, 0.055), "Brass", bevel=0.005)              # the coin slot
box((0.17, -0.285, 0.97), (0.05, 0.004, 0.009), "Onyx")
box((0, 0.03, 1.512), (0.7, 0.62, 0.028), "Brass", bevel=0.008)
box((0, 0.045, 1.56), (0.68, 0.53, 0.07), "Mahogany", bevel=0.006)
arch(0.33, 1.59, -0.225, 0.29, 0.262)
rays(1.62, -0.238, 0.07, 0.2)
medal(0, -0.234, 1.69, 0.08, dark=True)
bolt((0, -0.248, 1.69), 0.14, "GemAmber")
finial(1.935, 0.03)
cyl((0.345, 0.05, 1.0), 0.055, 0.05, "Brass", rot=(0, math.pi / 2, 0), verts=14, bevel=0.008)    # lever boss
export("CasinoSlotBody")
STRIP = ["Cherry", "Bar", "Bell", "Battery", "Seven", "Cherry", "Bolt", "Battery", "Bar", "Cherry",
         "Bell", "Battery", "Bar", "Cherry", "Bolt", "Battery", "Bell", "Bar", "Cherry", "Bar"]
reset()                                                                            # one reel, axle along X at the origin
cyl((0, 0, 0), REEL_R, 0.12, "Ivory", rot=(0, math.pi / 2, 0), verts=20)
for s in (-1, 1): cyl((s * 0.0625, 0, 0), REEL_R * 1.01, 0.007, "Brass", rot=(0, math.pi / 2, 0), verts=20)
turn(0, math.pi / 20, "X")                                                          # flats centred on each stop
face_y = -REEL_R * math.cos(math.pi / 20)
for k, kind in enumerate(STRIP):
    first = len(parts)
    symbol(kind, (0, face_y - 0.004, 0), 0.064)
    jewel(first)
    turn(first, -math.radians(18 * k), "X")
export("CasinoSlotReel")
reset()                                                                            # lever: pivot at the origin, up and forward
cyl((0.03, 0, 0), 0.034, 0.06, "Brass", rot=(0, math.pi / 2, 0), verts=12, bevel=0.005)
cyl((0.06, 0, 0.16), 0.0125, 0.32, "Brass", verts=8)
for z in (0.03, 0.3): upright([(0, -0.012), (0.018, -0.012), (0.021, 0), (0.018, 0.012), (0, 0.012)], "Brass", seg=10, at=(0.06, 0, z))
sphere((0.06, 0, 0.345), 0.042, "GemRed", seg=12, rings=8)
export("CasinoSlotLever")
reset(); plate([(0, 0), (0.03, 0.021), (0.03, -0.021)], -0.012, 0.012, "Pocket"); export("CasinoSlotArrow")   # points to -X

# ============================================================== battery-cell pusher: the shelf top at 1.0, its front edge
# at y -0.2; the cells fall off it down a glass-fronted chute (y -0.2 .. -0.3) into the tray (floor top 0.6)
reset()
box((0, 0.03, 0.05), (0.94, 0.78, 0.1), "Dark", bevel=0.01)
box((0, 0.03, 0.11), (0.93, 0.76, 0.022), "Brass", bevel=0.006)
box((0, 0.05, 0.335), (0.88, 0.7, 0.43), "Mahogany", bevel=0.012)
velvet(0, 0.335, 0.7, 0.3, -0.306, clear=0.13)
medal(0, -0.308, 0.335, 0.115, dark=True)
cell_battery((0, -0.327, 0.33), 0.13, "GemGreen")
box((0, 0.1, 0.745), (0.88, 0.6, 0.39), "Mahogany")
box((0, -0.203, 0.77), (0.76, 0.006, 0.33), "Velvet")                              # behind the falling cells
for s in (-1, 1): box((s * 0.41, -0.25, 0.745), (0.06, 0.1, 0.39), "Mahogany")
box((0, -0.36, 0.575), (0.8, 0.2, 0.05), "Brass", bevel=0.006)
box((0, -0.36, 0.602), (0.76, 0.16, 0.006), "Velvet")
box((0, -0.455, 0.625), (0.8, 0.018, 0.07), "Brass", bevel=0.006)
for s in (-1, 1): box((s * 0.392, -0.36, 0.625), (0.016, 0.2, 0.07), "Brass", bevel=0.005)
box((0, -0.3, 0.83), (0.76, 0.004, 0.32), "CaseGlass")
box((0, 0.05, 0.97), (0.76, 0.5, 0.06), "Onyx")                                    # the shelf (top at 1.0)
box((0, -0.2, 0.985), (0.76, 0.008, 0.026), "Brass")
for s in (-1, 1): box((s * 0.41, 0.05, 1.38), (0.06, 0.7, 0.88), "Mahogany")
box((0, 0.38, 1.38), (0.88, 0.06, 0.88), "Mahogany")
box((0, 0.345, 1.26), (0.76, 0.008, 0.52), "Velvet")                               # the back wall with brass rays
for k in range(-4, 5):
    ob = radial(0.1, 0.32, math.radians(k * 20), 0.02, 0.337, 0.008, "Brass", taper=0.4); ob.location.z += 1.1
box((0, -0.293, 1.25), (0.76, 0.004, 0.5), "CaseGlass")
for s in (-1, 1):
    box((s * 0.392, -0.302, 1.09), (0.026, 0.018, 0.86), "Brass", bevel=0.005)
    for k in range(5): sphere((s * 0.428, -0.302, 0.75 + k * 0.17), 0.009, "Ivory" if k % 2 else "GemRed", seg=6, rings=4)
box((0, -0.302, 0.995), (0.76, 0.02, 0.02), "Brass", bevel=0.005)
box((0, -0.275, 1.65), (0.76, 0.05, 0.3), "Mahogany")
frame(0, 1.655, 0.72, 0.25, -0.302, 0.016, 0.016)
for x in (-0.19, -0.08, 0.03): cell_battery((x, -0.308, 1.655), 0.15, ("GemGreen", "GemAmber", "GemRed")[round((x + 0.19) / 0.11)])
box((0.26, -0.312, 1.655), (0.12, 0.03, 0.15), "Brass", bevel=0.01)                 # the coin slot
box((0.26, -0.329, 1.67), (0.012, 0.006, 0.06), "Onyx")
box((0, 0.05, 1.835), (0.94, 0.76, 0.03), "Brass", bevel=0.008)
box((0, 0.05, 1.88), (0.9, 0.7, 0.06), "Mahogany", bevel=0.006)
arch(0.42, 1.905, -0.27, 0.34, 0.345)
rays(1.93, -0.283, 0.08, 0.26)
medal(0, -0.279, 2.02, 0.1, dark=True)
bolt((0, -0.292, 2.02), 0.17, "GemAmber")
finial(2.34, 0.03)
export("CasinoPusherBody")
reset()                                                                            # the pusher plate: origin at its front middle
box((0, 0.06, 0.048), (0.74, 0.12, 0.09), "Brass", bevel=0.007)
box((0, -0.001, 0.048), (0.7, 0.006, 0.056), "Onyx")
for k in range(9): box((-0.3 + k * 0.075, -0.005, 0.048), (0.026, 0.005, 0.066), "GemAmber", rot=(0, math.radians(30), 0))
export("CasinoPusherPlate")
def button_cell(x, y, z, turn_z=0.0):
    first = len(parts)
    cyl((0, 0, 0.0045), 0.034, 0.009, "Chrome", verts=14, bevel=0.0015)
    cyl((0, 0, 0.0098), 0.028, 0.002, "Brass", verts=14)
    box((0, 0, 0.0112), (0.02, 0.005, 0.0012), "Onyx"); box((0, 0, 0.0112), (0.005, 0.02, 0.0012), "Onyx")
    m4 = Matrix.Translation((x, y, z)) @ Matrix.Rotation(turn_z, 4, "Z")
    for ob in parts[first:]: ob.matrix_world = m4 @ ob.matrix_basis
reset(); button_cell(0, 0, 0); export("CasinoCell")
reset()                                                                            # the cells behind the falling rows, origin on the shelf's middle
random.seed(5)
for row, y in enumerate((-0.015, 0.055, 0.12)):
    for j in range(8): button_cell(-0.32 + 0.0885 * j + (row % 2) * 0.02, y + random.uniform(-0.002, 0.002), 0, random.uniform(0, 3))
for row, y in enumerate((0.02, 0.09)):
    for j in range(7):
        if random.random() < 0.72: button_cell(-0.27 + 0.0885 * j + random.uniform(-0.008, 0.008), y, 0.0119, random.uniform(0, 3))
for x in (-0.18, 0.09, 0.17): button_cell(x, 0.06, 0.0238, random.uniform(0, 3))
export("CasinoCellPile")
print("MACHINES DONE")
