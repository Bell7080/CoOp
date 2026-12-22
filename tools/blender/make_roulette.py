# The gambling corner's prize wheel, second pass (2026-12-22 우성: "퀄리티좀 높여봐 너무 싼티나"). A lacquered mahogany and
# brass machine: a round case with a brass-lined velvet ring for the bulbs, a wheel with brass dividers, ball-headed
# pins and a turned brass turret like a casino roulette's, a sunburst over the pointer, a sloped console with three
# gem buttons and inlaid chips (one, two, three: the bigger the bet), a buttoned velvet front.
# Conventions as in make_shop.py: front faces Blender -Y; metres; material slots mapped by ElecMoleShop.cs ShopMat.
#   CasinoRouletteStand     everything that stands still (origin on the floor, the wheel's centre at z 1.7)
#   CasinoRoulettePegs      what turns: backing disc, rim, pins, dividers, turret (origin at the wheel's centre).
#                           The coloured slices lie over its disc; Unity builds them from RouletteWheel's numbers
#   CasinoRouletteFlap      the pointer (origin at its hinge)
#   CasinoBetButtonA/B/C    a gem button (origin in its seat, pressed down along its own axis)
#   CasinoLabelJackpot/X2/X5  raised letters of a paying slice, upright at the top (origin at the wheel's centre);
#                           Unity puts one on every slice that pays that much. Font: Do Hyeon (OFL, in the project)
# usage: blender --background --python make_roulette.py -- <model_dir>
import sys, os, math
here = os.path.dirname(os.path.abspath(__file__))
sys.argv = sys.argv[:sys.argv.index("--") + 2]
source = open(os.path.join(here, "make_shop.py"), encoding="utf-8").read()
exec(compile(source[:source.index("# ---------------- gacha machine")], "make_shop.py", "exec"))
COLORS.update({"Mahogany": (0.2, 0.06, 0.04), "Brass": (0.85, 0.6, 0.25), "Velvet": (0.3, 0.02, 0.05), "Ivory": (0.95, 0.9, 0.78),
               "Ink": (0.12, 0.01, 0.01), "GemRed": (0.8, 0.03, 0.05), "GemGreen": (0.05, 0.6, 0.2), "GemAmber": (0.95, 0.55, 0.05)})
FONT = os.path.join(here, "..", "..", "Assets", "_Game", "Resources", "Fonts", "Korean", "DoHyeon-Regular.ttf")
LIE = (math.pi / 2, 0, 0)
WHEEL_Z = 1.7

def cone(loc, r, depth, m, rot=(0, 0, 0), verts=5, r2=0.0):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=depth, location=loc, rotation=rot)
    return add(bpy.context.object, m)

def prism(profile, x0, x1, m, bevel=0.0):
    """A (y, z) outline drawn out along X."""
    bm = bmesh.new()
    a = [bm.verts.new((x0, y, z)) for y, z in profile]
    b = [bm.verts.new((x1, y, z)) for y, z in profile]
    bm.faces.new(a); bm.faces.new(b[::-1])
    n = len(profile)
    for i in range(n): bm.faces.new((a[i], b[i], b[(i + 1) % n], a[(i + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("prism"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("prism", me)
    bpy.context.collection.objects.link(ob)
    return add(ob, m, bevel)

def lathe(profile, m, seg=24, y0=0.0):
    """A (radius, y) outline turned about the Y axis through the origin (the wheel's axle)."""
    bm = bmesh.new()
    rings = []
    for r, y in profile:
        if r < 1e-5: rings.append([bm.verts.new((0, y + y0, 0))])
        else: rings.append([bm.verts.new((r * math.sin(math.tau * k / seg), y + y0, r * math.cos(math.tau * k / seg))) for k in range(seg)])
    for a, b in zip(rings, rings[1:]):
        for k in range(seg):
            j = (k + 1) % seg
            if len(a) == 1: bm.faces.new((a[0], b[k], b[j]))
            elif len(b) == 1: bm.faces.new((a[k], b[0], a[j]))
            else: bm.faces.new((a[k], b[k], b[j], a[j]))
    for ring in (rings[0], rings[-1]):
        if len(ring) > 1: bm.faces.new(ring)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("lathe"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("lathe", me)
    bpy.context.collection.objects.link(ob)
    return add(ob, m)

def radial(r0, r1, angle, width, y, depth, m, taper=1.0):
    """A bar from radius r0 to r1 at `angle` clockwise from the top (as seen from the front)."""
    first = len(parts)
    box((0, y, (r0 + r1) / 2), (width, depth, r1 - r0), m)
    ob = parts[first]
    for v in ob.data.vertices:
        if v.co.z < 0: v.co.x *= taper
    ob.location = ((r0 + r1) / 2 * math.sin(angle), y, (r0 + r1) / 2 * math.cos(angle))
    ob.rotation_euler = (0, angle, 0)
    return ob

def letters(text, height, z, m, y=-0.031, depth=0.006, wide=1.0, width=0.0):
    """Raised text facing -Y, `height` tall and centred on x 0 / z; `width` stretches it to that width."""
    curve = bpy.data.curves.new("text", "FONT")
    curve.body = text
    curve.font = bpy.data.fonts.load(FONT, check_existing=True)
    curve.extrude = depth / 2
    curve.resolution_u = 2
    ob = bpy.data.objects.new("text", curve)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob)
    bpy.data.objects.remove(ob)
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
    s = height / (max(ys) - min(ys))
    if width: wide = width / ((max(xs) - min(xs)) * s)
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    for v in me.vertices:
        x, h, d = (v.co.x - cx) * s * wide, (v.co.y - cy) * s, v.co.z
        v.co = (x, y - d, z + h)
    me.materials.clear()
    ob = bpy.data.objects.new("letters", me)
    bpy.context.collection.objects.link(ob)
    return add(ob, m)

def chip(x, y, z, m):
    """An inlaid chip facing -Y."""
    cyl((x, y, z), 0.042, 0.016, m, rot=LIE, verts=16)
    for k in range(6):
        a = math.tau * k / 6
        box((x + 0.036 * math.sin(a), y - 0.0085, z + 0.036 * math.cos(a)), (0.012, 0.003, 0.012), "Ivory", rot=(0, a, 0))
    cyl((x, y - 0.009, z), 0.021, 0.004, "Ivory", rot=LIE, verts=12)

# ---------------- the stand ----------------
reset()
# the round case on the wall, a velvet channel for the bulbs between two brass rings
cyl((0, 0.15, WHEEL_Z), 0.8, 0.09, "Mahogany", rot=LIE, verts=48, bevel=0.012)
cyl((0, 0.1, WHEEL_Z), 0.775, 0.02, "Velvet", rot=LIE, verts=48)
torus((0, 0.095, WHEEL_Z), 0.775, 0.024, "Brass", rot=LIE, seg=48, minor_seg=6)
torus((0, 0.08, WHEEL_Z), 0.662, 0.026, "Brass", rot=LIE, seg=48, minor_seg=6)
cyl((0, 0.09, WHEEL_Z), 0.09, 0.09, "Steel", rot=LIE, verts=14)                    # the axle
for k in range(28):                                                                # bulb seats
    a = (k + 0.5) / 28 * math.tau
    if abs(math.degrees((a + math.pi) % math.tau - math.pi)) < 16: continue
    cyl((0.72 * math.sin(a), 0.085, WHEEL_Z + 0.72 * math.cos(a)), 0.03, 0.02, "Brass", rot=LIE, verts=8)
# the cabinet: plinth, body, corner columns
box((0, 0.0, 0.05), (1.2, 0.42, 0.1), "Dark", bevel=0.012)
box((0, 0.0, 0.112), (1.17, 0.4, 0.024), "Brass", bevel=0.006)
box((0, 0.0, 0.5), (1.08, 0.36, 0.78), "Mahogany", bevel=0.012)
for s in (-1, 1):
    x = s * 0.53
    cyl((x, -0.17, 0.5), 0.042, 0.66, "Mahogany", verts=12)
    for k in range(5):                                                              # brass flutes on the front
        a = math.radians(-60 + 30 * k)
        box((x + 0.042 * math.sin(a), -0.17 - 0.042 * math.cos(a), 0.5), (0.007, 0.007, 0.56), "Brass", rot=(0, 0, a))
    for z, r in ((0.145, 0.058), (0.18, 0.05), (0.82, 0.05), (0.855, 0.058)):
        cyl((x, -0.17, z), r, 0.034, "Brass", verts=12, bevel=0.006)
# the front: buttoned velvet in a brass frame with a medallion
box((0, -0.182, 0.42), (0.82, 0.02, 0.46), "Velvet", bevel=0.006)
for z in (0.18, 0.66): box((0, -0.19, z), (0.88, 0.028, 0.026), "Brass", bevel=0.006)
for s in (-1, 1): box((s * 0.427, -0.19, 0.42), (0.026, 0.028, 0.454), "Brass", bevel=0.006)
for row in range(4):
    for col in range(8 if row % 2 == 0 else 7):
        x = (col - (3.5 if row % 2 == 0 else 3)) * 0.1
        z = 0.27 + row * 0.1
        if math.hypot(x, z - 0.42) < 0.17: continue
        sphere((x, -0.193, z), 0.011, "Brass", seg=6, rings=4)
first = len(parts)
lathe([(0.0, 0.0), (0.15, 0.0), (0.15, -0.014), (0.128, -0.024), (0.118, -0.012), (0.0, -0.012)], "Brass", seg=24, y0=-0.19)
for ob in parts[first:]: ob.location.z += 0.42
star((0, -0.2, 0.42), 0.105, 0.012, "Ivory")
sphere((0, -0.212, 0.42), 0.032, "GemRed", seg=8, rings=6, scale=(1, 0.6, 1))
# the chips under the buttons: one, two, three
for x, n, m in ((0.3, 3, "GemRed"), (0.0, 2, "GemAmber"), (-0.3, 1, "GemGreen")):
    for k in range(n): chip(x + (k - (n - 1) / 2) * 0.062, -0.186 - (k % 2) * 0.004, 0.765, m)
# the sloped console: mahogany with a brass lip; the buttons' seats
SLOPE = math.atan2(0.12, 0.27)
prism([(-0.36, 0.885), (-0.36, 0.93), (-0.09, 1.05), (0.02, 1.05), (0.02, 0.885)], -0.6, 0.6, "Mahogany", bevel=0.008)
box((0, -0.36, 0.907), (1.22, 0.022, 0.056), "Brass", bevel=0.006)
box((0, -0.17, 0.878), (1.16, 0.38, 0.02), "Brass", bevel=0.004)
box((0, -0.225, 0.992), (0.98, 0.2, 0.008), "Velvet", rot=(SLOPE, 0, 0))
for x in (-0.3, 0, 0.3):
    cyl((x, -0.225, 0.996), 0.086, 0.022, "Brass", rot=(SLOPE, 0, 0), verts=20, bevel=0.007)
for s in (-1, 1):
    for y, z in ((-0.315, 0.956), (-0.135, 1.036)): sphere((s * 0.54, y, z), 0.014, "Brass", seg=8, rings=4)
# the crown: the pointer's housing and a sunburst
for k in range(-4, 5):
    a = math.radians(k * 17)
    length = 0.3 if k % 2 == 0 else 0.2
    ob = radial(0.06, length, a, 0.05 if k % 2 == 0 else 0.034, 0.12, 0.024, "Brass", taper=0.45)
    ob.location.z += 2.5
    sphere((length * math.sin(a), 0.12, 2.5 + length * math.cos(a)), 0.024 if k % 2 == 0 else 0.017, "Ivory" if k % 2 else "GemRed", seg=8, rings=5)
box((0, 0.03, 2.49), (0.27, 0.19, 0.12), "Brass", bevel=0.026, segments=2)
box((0, -0.066, 2.49), (0.19, 0.01, 0.07), "Mahogany", bevel=0.004)
sphere((0, -0.072, 2.49), 0.034, "GemRed", seg=8, rings=6, scale=(1.3, 0.6, 0.8))
export("CasinoRouletteStand")

# ---------------- the wheel (what turns) ----------------
reset()
cyl((0, 0.005, 0), 0.6, 0.04, "Dark", rot=LIE, verts=48)                            # the disc behind the slices
lathe([(0.585, 0.03), (0.63, 0.03), (0.632, -0.02), (0.618, -0.04), (0.6, -0.036), (0.585, -0.018), (0.585, 0.03)], "Brass", seg=48)
for k in range(24):
    a = math.tau * (k + 0.5) / 24                                                   # between the slices
    radial(0.2, 0.588, a, 0.011, -0.021, 0.012, "Brass", taper=0.6)
    cyl((0.6 * math.sin(a), -0.05, 0.6 * math.cos(a)), 0.007, 0.045, "Chrome", rot=LIE, verts=6)
    sphere((0.6 * math.sin(a), -0.075, 0.6 * math.cos(a)), 0.0135, "Chrome", seg=6, rings=4)
# the turned middle and its turret with four handles
lathe([(0.0, 0.0), (0.215, 0.0), (0.215, -0.026), (0.2, -0.036), (0.185, -0.03)], "Brass", seg=32)
lathe([(0.0, -0.02), (0.188, -0.02), (0.188, -0.03), (0.1, -0.052), (0.0, -0.056)], "Mahogany", seg=24)
for k in range(8):
    a = math.tau * k / 8 + math.tau / 16
    sphere((0.145 * math.sin(a), -0.043, 0.145 * math.cos(a)), 0.011, "Ivory", seg=6, rings=4)
lathe([(0.0, -0.05), (0.088, -0.05), (0.088, -0.06), (0.055, -0.072), (0.042, -0.095), (0.055, -0.112), (0.046, -0.13), (0.024, -0.14), (0.0, -0.142)], "Brass", seg=16)
for k in range(4):
    a = math.tau * k / 4
    x, z = math.sin(a), math.cos(a)
    cyl((x * 0.08, -0.1, z * 0.08), 0.0115, 0.09, "Brass", rot=(0, a, 0), verts=8)
    sphere((x * 0.132, -0.1, z * 0.132), 0.024, "Brass", seg=8, rings=6)
sphere((0, -0.145, 0), 0.024, "GemRed", seg=8, rings=6)
export("CasinoRoulettePegs")

# ---------------- the pointer ----------------
reset()
cyl((0, -0.066, 0), 0.024, 0.034, "Brass", rot=LIE, verts=12, bevel=0.004)
def blade(w, top, tip, y, depth, m):
    bm = bmesh.new()
    pts = [(-w, top), (0, top + w * 0.5), (w, top), (w * 0.75, (top + tip) / 2), (0, tip), (-w * 0.75, (top + tip) / 2)]
    f = bm.faces.new([bm.verts.new((x, y, z)) for x, z in pts])
    for v in bmesh.ops.extrude_face_region(bm, geom=[f])["geom"]:
        if isinstance(v, bmesh.types.BMVert): v.co.y -= depth
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("blade"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("blade", me)
    bpy.context.collection.objects.link(ob)
    return add(ob, m)
blade(0.04, -0.016, -0.128, -0.062, 0.016, "Brass")
blade(0.027, -0.026, -0.108, -0.078, 0.008, "GemRed")
export("CasinoRouletteFlap")

# ---------------- the buttons ----------------
for name, m in (("CasinoBetButtonA", "GemGreen"), ("CasinoBetButtonB", "GemAmber"), ("CasinoBetButtonC", "GemRed")):
    reset()
    cyl((0, 0, 0.012), 0.068, 0.024, m, verts=16, bevel=0.006)
    hemisphere((0, 0, 0.022), 0.056, m, up=True, seg=16, rings=6)
    for v in parts[-1].data.vertices: v.co.z = 0.022 + (v.co.z - 0.022) * 0.45
    export(name)

# ---------------- the letters on the paying slices ----------------
reset()
z = 0.566
for k, c in enumerate("JACKPOT"):                                                   # from the rim inwards, smaller and smaller
    h = 0.053 - 0.0036 * k
    letters(c, h, z - h / 2, "Ink", width=(z - h / 2) * 0.262 * (0.56 if c == "J" else 0.62))   # as broad as the slice allows
    z -= h + 0.0065
export("CasinoLabelJackpot")
for n in ("2", "5"):
    reset()
    letters("×" + n, 0.082, 0.5, "Ivory", width=0.1)
    box((0, -0.03, 0.445), (0.07, 0.006, 0.007), "Brass")
    export("CasinoLabelX" + n)
