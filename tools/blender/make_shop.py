# The between-stages shop (2026-12-11 우성; second pass the same night: "R.E.P.O. 상점처럼 퀄리티 올려"): a worn
# convenience store the ship docks at after a stage, with a gambling corner inside it. The machines and the
# fittings that no free pack has are made here in Blender from primitives (no paid generation); the room's
# furniture and clutter are free CC0 / CC BY packs placed by ElecMoleShop.cs. Each model is exported on its own
# to <out_dir>/<Name>.fbx:
#   ShopGacha          capsule-toy machine body (rounded cabinet, chrome corners, bulb ring, glass globe of capsules)
#   ShopGachaCrank     its turning handle (origin on the turning axis, which points to the front)
#   ShopGachaCapsule   one capsule (top White, bottom slot "Prize" recoloured per result in Unity)
#   ShopPachinko       pachinko cabinet: pin board behind glass, 9 prize slots, chasing bulbs, arched marquee,
#                      speaker grilles, a tray of balls, launch handle
#   ShopCase           R.E.P.O.-style display counter: steel body, grate top, glass hood at the back and ends
#   ShopPriceTag       small LCD price unit that stands in front of a product
#   ShopBattery        the stamina booster: a chunky green battery pack
#   ShopDepartPodium   the depart console (the dome lamp on top is ShopDepartDome)
#   ShopDepartDome     its big red push dome
#   ShopMoneyScreen    the team-money screen on a stand with two warning lamps (text drawn in Unity)
#   ShopBulbFrame      an arch (3.36 x 2.42 m) of bulbs that goes round the gambling corner's neon sign
# Front faces Blender -Y (Unity +Z); origin on the floor under the model's centre (crank, capsule, dome: their
# own centre). The pachinko board layout (pins, slots) must match PachinkoMachine.cs.
# UVs are cube-projected at 1 m, so the photo surfaces in Unity (tiled per metre) keep their real scale.
# Material slots (mapped to Unity materials by ElecMoleShop.cs ShopMat): Red White Yellow Dark Glass Chrome Wood
# Board Green Blue Pink Gold Prize Steel LampA LampB Screen Rubber Hazard.
# usage: blender --background --python make_shop.py -- <out_dir>
import bpy, bmesh, sys, os, math, random

out_dir = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out_dir, exist_ok=True)

COLORS = {
    "Red": (0.78, 0.1, 0.08), "White": (0.9, 0.88, 0.84), "Yellow": (0.95, 0.78, 0.12), "Dark": (0.08, 0.08, 0.09),
    "Glass": (0.7, 0.85, 0.9), "Chrome": (0.6, 0.62, 0.65), "Wood": (0.42, 0.26, 0.14), "Board": (0.1, 0.18, 0.45),
    "Green": (0.15, 0.6, 0.2), "Blue": (0.15, 0.35, 0.85), "Pink": (0.9, 0.35, 0.6), "Gold": (0.95, 0.65, 0.1),
    "Prize": (0.85, 0.2, 0.2), "Steel": (0.5, 0.52, 0.54), "LampA": (1, 0.85, 0.4), "LampB": (1, 0.85, 0.4),
    "Screen": (0.05, 0.1, 0.2), "Rubber": (0.03, 0.03, 0.03), "Hazard": (0.95, 0.75, 0.1),
}

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    global M, parts
    M = {}
    for name, rgb in COLORS.items():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*rgb, 1)
        M[name] = m
    parts = []

def add(ob, m, bevel=0.0, segments=1):
    if bevel > 0:
        mod = ob.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = segments
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=mod.name)
    ob.data.materials.append(M[m])
    parts.append(ob)
    return ob

def box(loc, size, m, rot=(0, 0, 0), bevel=0.0, segments=1):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    ob = bpy.context.object
    ob.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return add(ob, m, bevel, segments)

def cyl(loc, r, depth, m, rot=(0, 0, 0), verts=16, bevel=0.0, segments=1):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    return add(bpy.context.object, m, bevel, segments)

def sphere(loc, r, m, seg=16, rings=8, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings, radius=r, location=loc, scale=scale)
    ob = bpy.context.object
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return add(ob, m)

def torus(loc, major, minor, m, rot=(0, 0, 0), seg=24, minor_seg=8):
    bpy.ops.mesh.primitive_torus_add(location=loc, rotation=rot, major_radius=major, minor_radius=minor,
                                     major_segments=seg, minor_segments=minor_seg)
    return add(bpy.context.object, m)

def hemisphere(loc, r, m, up=True, seg=16, rings=8):
    """A closed half sphere (dome with a flat cap), dome up or down."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=r)
    cut = [v for v in bm.verts if (v.co.z < -1e-5 if up else v.co.z > 1e-5)]
    bmesh.ops.delete(bm, geom=cut, context="VERTS")
    edges = [e for e in bm.edges if e.is_boundary]
    bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    me = bpy.data.meshes.new("hemi")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("hemi", me)
    bpy.context.collection.objects.link(ob)
    ob.location = loc
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    return add(ob, m)

def half_drum(loc, r, depth, m, verts=32):
    """A drum lying along Y, only its upper half (closed flat at the cut)."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=r, radius2=r, depth=depth)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=__import__("mathutils").Matrix.Rotation(math.pi / 2, 3, "X"))
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, 0), plane_no=(0, 0, -1), clear_outer=True)
    edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("drum")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("drum", me)
    bpy.context.collection.objects.link(ob)
    ob.location = loc
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    return add(ob, m)

def star(loc, r, depth, m, rot=(math.pi / 2, 0, 0)):
    """A flat five-pointed star, its face towards -Y by default."""
    bm = bmesh.new()
    pts = []
    for i in range(10):
        a = math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.45
        pts.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), 0)))
    face = bm.faces.new(pts)
    ext = bmesh.ops.extrude_face_region(bm, geom=[face])
    for v in ext["geom"]:
        if isinstance(v, bmesh.types.BMVert): v.co.z += depth
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("star")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("star", me)
    bpy.context.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = rot
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=False)
    return add(ob, m)

def bulb(loc, r, i, socket=True, axis="y"):
    """A bulb on a little chrome socket; even i lights with LampA, odd with LampB (Unity chases them)."""
    if socket:
        rot = (math.pi / 2, 0, 0) if axis == "y" else (0, 0, 0)
        off = (0, r * 0.6, 0) if axis == "y" else (0, 0, -r * 0.6)
        cyl((loc[0] + off[0], loc[1] + off[1], loc[2] + off[2]), r * 0.75, r * 0.8, "Chrome", rot=rot, verts=8)
    sphere(loc, r, "LampA" if i % 2 == 0 else "LampB", seg=8, rings=5)

def export(name):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts: ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    me = ob.data
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0001)
    bpy.ops.uv.cube_project(cube_size=1.0)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.material_slot_remove_unused()
    bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_anim=False, mesh_smooth_type="FACE")
    print("EXPORT", name, len(me.polygons), [s.material.name for s in ob.material_slots])

# ---------------- gacha machine ----------------
# 0.52 x 0.46 cabinet, 0.9 m tall, a 0.25 m glass globe on top. Crank boss at (0, front - 0.03, 0.56) and the
# chute tray at z 0.2 - 0.27 must stay where GachaMachine / ElecMoleShop expect them.
GACHA_W, GACHA_D, GACHA_H = 0.52, 0.46, 0.9
FRONT = -GACHA_D / 2
reset()
box((0, 0, 0.035), (GACHA_W + 0.03, GACHA_D + 0.03, 0.07), "Dark", bevel=0.01)       # plinth
for sx in (-1, 1):
    for sy in (-1, 1):
        cyl((sx * 0.22, sy * 0.19, 0.008), 0.025, 0.016, "Rubber", verts=10)       # feet
box((0, 0, 0.07 + (GACHA_H - 0.07) / 2), (GACHA_W, GACHA_D, GACHA_H - 0.07), "Red", bevel=0.035, segments=3)
for sx in (-1, 1):
    for sy in (-1, 1):
        cyl((sx * (GACHA_W / 2 - 0.01), sy * (GACHA_D / 2 - 0.01), 0.07 + (GACHA_H - 0.07) / 2), 0.018, GACHA_H - 0.1, "Chrome", verts=10)
box((0, FRONT - 0.004, 0.6), (0.42, 0.012, 0.4), "White", bevel=0.02, segments=2)  # front panel
box((0, FRONT - 0.012, 0.76), (0.32, 0.006, 0.075), "Yellow")                      # price sticker (text in Unity)
cyl((0, FRONT - 0.03, 0.56), 0.095, 0.05, "Chrome", rot=(math.pi / 2, 0, 0), verts=24, bevel=0.008, segments=2)
torus((0, FRONT - 0.052, 0.56), 0.095, 0.008, "Gold", rot=(math.pi / 2, 0, 0), seg=24, minor_seg=6)
box((0.165, FRONT - 0.02, 0.66), (0.05, 0.03, 0.09), "Chrome", bevel=0.006)        # coin slot plate
box((0.165, FRONT - 0.036, 0.66), (0.01, 0.004, 0.05), "Dark")
box((0, FRONT - 0.006, 0.27), (0.22, 0.014, 0.15), "Dark", bevel=0.01)              # chute mouth
box((0, FRONT - 0.07, 0.205), (0.24, 0.13, 0.02), "Chrome")                        # tray floor
box((0, FRONT - 0.13, 0.235), (0.24, 0.01, 0.07), "Chrome", bevel=0.004)           # tray lip
for s in (-1, 1):
    box((s * 0.115, FRONT - 0.07, 0.235), (0.01, 0.13, 0.07), "Chrome")
for s in (-1, 1):                                                                   # stars on the sides
    star((s * (GACHA_W / 2 + 0.002), 0, 0.55), 0.09, 0.004, "Gold", rot=(math.pi / 2, 0, s * math.pi / 2))
    star((s * (GACHA_W / 2 + 0.002), 0.1, 0.3), 0.045, 0.004, "Yellow", rot=(math.pi / 2, 0, s * math.pi / 2))
cyl((0, 0, GACHA_H + 0.03), 0.25, 0.06, "Chrome", verts=28, bevel=0.01)             # collar
for i in range(16):                                                                 # bulb ring on the collar
    a = i / 16 * math.tau
    bulb((0.255 * math.cos(a), 0.255 * math.sin(a), GACHA_H + 0.03), 0.014, i, socket=False)
sphere((0, 0, GACHA_H + 0.06 + 0.22), 0.235, "Glass", seg=28, rings=14)            # the globe
cyl((0, 0, GACHA_H + 0.06 + 0.45), 0.1, 0.05, "Red", verts=24, bevel=0.01)          # cap
sphere((0, 0, GACHA_H + 0.06 + 0.5), 0.045, "Gold", seg=14, rings=7)               # knob
random.seed(7)
cap_colors = ["Red", "Blue", "Yellow", "Green", "Pink"]
placed = []
cz0 = GACHA_H + 0.06 + 0.22
for i in range(120):
    if len(placed) >= 26: break
    r = random.uniform(0.0, 0.18)
    a = random.uniform(0, math.tau)
    p = (r * math.cos(a), r * math.sin(a), cz0 - 0.17 + random.uniform(0, 0.17))
    if (p[0] ** 2 + p[1] ** 2 + (p[2] - cz0) ** 2) ** 0.5 > 0.235 - 0.048: continue
    if any(((p[0]-q[0])**2 + (p[1]-q[1])**2 + (p[2]-q[2])**2) ** 0.5 < 0.083 for q in placed): continue
    placed.append(p)
    hemisphere((p[0], p[1], p[2]), 0.041, "White", up=True, seg=10, rings=6)
    hemisphere((p[0], p[1], p[2]), 0.041, random.choice(cap_colors), up=False, seg=10, rings=6)
export("ShopGacha")

reset()                                                                             # the crank, axis along Y
cyl((0, -0.015, 0), 0.07, 0.03, "Chrome", rot=(math.pi / 2, 0, 0), verts=20, bevel=0.006)
box((0, -0.045, 0), (0.18, 0.03, 0.035), "Chrome", bevel=0.008, segments=2)
for s in (-1, 1):
    cyl((s * 0.08, -0.075, 0), 0.02, 0.04, "Red", rot=(math.pi / 2, 0, 0), verts=12, bevel=0.005)
export("ShopGachaCrank")

reset()                                                                             # one capsule
hemisphere((0, 0, 0), 0.045, "White", up=True, seg=14, rings=8)
hemisphere((0, 0, 0), 0.045, "Prize", up=False, seg=14, rings=8)
export("ShopGachaCapsule")

# ---------------- pachinko ----------------
# Board: front face at y = -0.18, centre x 0 / z 1.33, 0.6 x 0.78. Pins: 8 rows, row i has i+1 pins at
# x = (j - i/2) * 0.06, z = 1.6 - i * 0.055. 9 slots at x = (k - 4) * 0.06 between dividers, z 1.06 .. 1.16.
# Glass in front at y = -0.237 (the ball runs at y = -0.205).
BOARD_Y = -0.18
reset()
box((0, 0, 0.4), (0.78, 0.5, 0.8), "Dark", bevel=0.02, segments=2)                 # lower cabinet
box((0, -0.255, 0.42), (0.66, 0.02, 0.56), "Steel", bevel=0.01)                    # lower door
for s in (-1, 1):                                                                  # speaker grilles
    cyl((s * 0.19, -0.27, 0.5), 0.09, 0.02, "Rubber", rot=(math.pi / 2, 0, 0), verts=20)
    torus((s * 0.19, -0.275, 0.5), 0.09, 0.01, "Chrome", rot=(math.pi / 2, 0, 0), seg=20, minor_seg=6)
    for k in range(-3, 4):
        box((s * 0.19, -0.282, 0.5 + k * 0.022), (0.15 - abs(k) * 0.018, 0.004, 0.006), "Dark")
star((0, -0.268, 0.5), 0.07, 0.006, "Gold")                                        # centre badge
box((0, -0.26, 0.2), (0.5, 0.02, 0.06), "Chrome")                                  # payout chute
box((0, -0.27, 0.17), (0.4, 0.04, 0.012), "Dark")
box((0, 0.06, 1.33), (0.78, 0.38, 1.06), "Pink", bevel=0.015, segments=2)          # machine frame
box((0, BOARD_Y + 0.02, 1.33), (0.62, 0.04, 0.8), "Board")                         # the playfield board
for s in (-1, 1):                                                                  # chrome bezel round the glass
    box((s * 0.35, -0.225, 1.33), (0.08, 0.05, 1.0), "Chrome", bevel=0.01)
box((0, -0.225, 1.795), (0.78, 0.05, 0.07), "Chrome", bevel=0.01)
box((0, -0.225, 0.86), (0.78, 0.05, 0.07), "Chrome", bevel=0.01)
for s_ in (-1, 1):
    box((s_ * 0.36, -0.17, 1.33), (0.06, 0.08, 1.0), "Pink")                        # side cheeks
for i in range(12):                                                                 # chasing bulbs on the bezel sides
    z = 0.93 + i * 0.075
    for s in (-1, 1):
        bulb((s * 0.35, -0.256, z), 0.014, i + (0 if s < 0 else 1))
box((0, -0.237, 1.33), (0.62, 0.006, 0.86), "Glass")                               # front glass
for i in range(8):                                                                  # pins
    for j in range(i + 1):
        x = (j - i / 2) * 0.06
        z = 1.6 - i * 0.055
        cyl((x, BOARD_Y - 0.0175, z), 0.006, 0.035, "Chrome", rot=(math.pi / 2, 0, 0), verts=6)
for s in (-1, 1):                                                                   # decorative windmills
    cyl((s * 0.21, BOARD_Y - 0.006, 1.52), 0.035, 0.012, "Gold", rot=(math.pi / 2, 0, 0), verts=12)
    star((s * 0.21, BOARD_Y - 0.013, 1.52), 0.03, 0.004, "Red")
slot_mat = ["Gold", "Green", "Red", "Dark", "White", "Dark", "Red", "Green", "Gold"]
for k in range(9):
    x = (k - 4) * 0.06
    box((x, BOARD_Y - 0.004, 1.09), (0.052, 0.008, 0.08), slot_mat[k])              # slot colour plates
for k in range(10):
    x = (k - 4.5) * 0.06
    box((x, BOARD_Y - 0.0175, 1.1), (0.008, 0.035, 0.12), "Chrome")                # slot dividers
box((0, BOARD_Y - 0.0175, 1.035), (0.6, 0.035, 0.01), "Chrome")                   # slot floor ledge
for i in range(10):                                                                 # launch rail
    a = i / 9 * math.pi / 2
    box((0.18 * math.cos(a) + 0.08, BOARD_Y - 0.0175, 1.62 + 0.12 * math.sin(a)), (0.012, 0.035, 0.03), "Chrome", rot=(0, -a, 0))
box((0.26, BOARD_Y - 0.0175, 1.3), (0.012, 0.035, 0.62), "Chrome")
# ball tray (with a heap of balls), launch handle
box((0, -0.33, 0.83), (0.64, 0.18, 0.05), "Chrome", bevel=0.015, segments=2)
box((0, -0.33, 0.858), (0.58, 0.13, 0.012), "Dark")
random.seed(3)
for i in range(26):
    sphere((random.uniform(-0.25, 0.05), -0.33 + random.uniform(-0.05, 0.05), 0.872 + random.uniform(0, 0.012)), 0.012, "Chrome", seg=8, rings=4)
cyl((0.3, -0.33, 0.72), 0.06, 0.08, "Chrome", rot=(math.pi / 2, 0, 0), verts=20, bevel=0.008)
cyl((0.3, -0.38, 0.72), 0.04, 0.05, "Red", rot=(math.pi / 2, 0, 0), verts=14, bevel=0.008)
box((0.3, -0.41, 0.72), (0.09, 0.02, 0.02), "Red", bevel=0.005)
# arched marquee: a half drum across the top, a title plate (text in Unity) and bulbs along the arch
box((0, -0.03, 1.9), (0.82, 0.42, 0.14), "Pink", bevel=0.015)                     # marquee base over the bezel
half_drum((0, -0.03, 1.97), 0.41, 0.42, "Yellow")                                  # the arch (top 2.38)
box((0, -0.245, 2.06), (0.6, 0.012, 0.15), "Red", bevel=0.006)                     # title plate
for i in range(13):
    a = math.pi * i / 12
    bulb((0.37 * math.cos(a), -0.25, 1.99 + 0.37 * math.sin(a)), 0.016, i)
for s in (-1, 1):
    star((s * 0.28, -0.256, 1.92), 0.035, 0.005, "Gold")
export("ShopPachinko")

# ---------------- display case (R.E.P.O. style) ----------------
# 1.8 x 0.75, the grate top at 0.92 m (products stand on it); a glass hood rises 0.32 m at the back and ends.
CASE_L, CASE_D, TOP = 1.8, 0.75, 0.92
reset()
box((0, 0, 0.05), (CASE_L - 0.2, CASE_D - 0.1, 0.1), "Rubber")                     # recessed kick
box((0, 0, 0.1 + (TOP - 0.13) / 2), (CASE_L - 0.24, CASE_D, TOP - 0.13), "Steel", bevel=0.02, segments=2)
for s in (-1, 1):                                                                  # rounded end caps
    box((s * (CASE_L / 2 - 0.08), 0, (TOP + 0.02) / 2), (0.16, CASE_D + 0.02, TOP + 0.02), "Dark", bevel=0.05, segments=4)
box((0, -CASE_D / 2 - 0.004, 0.55), (CASE_L - 0.5, 0.01, 0.32), "Dark", bevel=0.005)  # front vent panel
for k in range(9):
    box((0, -CASE_D / 2 - 0.011, 0.43 + k * 0.03), (CASE_L - 0.56, 0.006, 0.008), "Steel")
for i, x in enumerate((-0.62, -0.56)):                                             # little status lamps
    bulb((x, -CASE_D / 2 - 0.01, 0.22), 0.012, i)
box((0.55, -CASE_D / 2 - 0.006, 0.22), (0.12, 0.01, 0.07), "Screen")
box((0, 0, TOP - 0.04), (CASE_L - 0.26, CASE_D - 0.02, 0.02), "Dark")              # tray under the grate
for k in range(27):                                                                # grate slats (top at TOP)
    x = -0.78 + k * 0.06
    box((x, 0, TOP - 0.015), (0.012, CASE_D - 0.06, 0.03), "Chrome")
for y in (-0.3, 0, 0.3):
    box((0, y, TOP - 0.02), (CASE_L - 0.26, 0.015, 0.02), "Chrome")
box((0, -CASE_D / 2 + 0.01, TOP - 0.005), (CASE_L - 0.24, 0.025, 0.02), "Chrome")  # front rail
box((0, CASE_D / 2 - 0.02, TOP + 0.16), (CASE_L - 0.28, 0.012, 0.32), "Glass")   # glass back
box((0, CASE_D / 2 - 0.13, TOP + 0.33), (CASE_L - 0.28, 0.24, 0.012), "Glass", rot=(math.radians(-12), 0, 0))
for s in (-1, 1):
    box((s * (CASE_L / 2 - 0.15), CASE_D / 2 - 0.15, TOP + 0.17), (0.012, 0.28, 0.34), "Glass")
    box((s * (CASE_L / 2 - 0.15), CASE_D / 2 - 0.02, TOP + 0.17), (0.03, 0.03, 0.36), "Chrome")
box((0, CASE_D / 2 - 0.02, TOP + 0.355), (CASE_L - 0.28, 0.03, 0.03), "Chrome")
export("ShopCase")

reset()                                                                             # LCD price tag
box((0, 0, 0.035), (0.15, 0.05, 0.07), "Dark", bevel=0.008, segments=2)
box((0, -0.026, 0.035), (0.12, 0.004, 0.045), "Screen")
for i, x in enumerate((-0.05, 0.05)):
    bulb((x, 0.0, 0.075), 0.008, i, socket=False)
box((0, 0.01, 0.003), (0.13, 0.06, 0.006), "Chrome")
export("ShopPriceTag")

reset()                                                                             # stamina booster battery
cyl((0, 0, 0.1), 0.055, 0.17, "Green", verts=20, bevel=0.006)
cyl((0, 0, 0.012), 0.057, 0.024, "Dark", verts=20, bevel=0.004)
cyl((0, 0, 0.19), 0.057, 0.02, "Dark", verts=20, bevel=0.004)
cyl((0, 0, 0.212), 0.022, 0.024, "Chrome", verts=14, bevel=0.004)
box((0, -0.054, 0.11), (0.05, 0.006, 0.09), "Yellow")
box((0.006, -0.058, 0.125), (0.014, 0.006, 0.04), "Dark", rot=(0, math.radians(25), 0))
box((-0.006, -0.058, 0.095), (0.014, 0.006, 0.04), "Dark", rot=(0, math.radians(25), 0))
torus((0, 0, 0.165), 0.056, 0.004, "LampA", seg=20, minor_seg=4)
export("ShopBattery")

# ---------------- depart console, money screen, bulb frame ----------------
reset()
box((0, 0, 0.05), (0.62, 0.62, 0.1), "Dark", bevel=0.01)
box((0, 0, 0.1 + 0.42), (0.52, 0.52, 0.84), "Blue", bevel=0.02, segments=2)
box((0, 0, 0.85), (0.6, 0.6, 0.06), "Hazard", bevel=0.01)                          # hazard band
box((0, 0, 0.9), (0.56, 0.56, 0.04), "Steel", bevel=0.01)
cyl((0, 0, 0.935), 0.2, 0.03, "Chrome", verts=24, bevel=0.006)                     # dome collar
export("ShopDepartPodium")

reset()
hemisphere((0, 0, 0), 0.15, "Red", up=True, seg=20, rings=8)
export("ShopDepartDome")

reset()
cyl((0, 0, 0.02), 0.22, 0.04, "Dark", verts=20, bevel=0.008)                       # foot
cyl((0, 0, 1.0), 0.03, 1.96, "Gold", verts=12)                                     # stand
box((0, 0, 2.2), (1.3, 0.12, 0.5), "Dark", bevel=0.02, segments=2)                 # screen frame
box((0, -0.062, 2.2), (1.18, 0.006, 0.4), "Screen")                                # the screen (text in Unity)
for i, s in enumerate((-1, 1)):                                                    # warning lamps
    box((s * 0.75, 0, 2.2), (0.12, 0.12, 0.16), "Dark", bevel=0.01)
    box((s * 0.75, -0.062, 2.2), (0.09, 0.006, 0.12), "LampA" if i == 0 else "LampB")
export("ShopMoneyScreen")

reset()                                                                             # bulb arch round a 3.0 x 2.2 doorway
W_, H_ = 3.36, 2.42
pts = []
for i in range(17):
    pts.append((-W_ / 2, 0.12 + i * (H_ - 0.12) / 16))
for i in range(1, 25):
    pts.append((-W_ / 2 + i * W_ / 24, H_))
for i in range(1, 17):
    pts.append((W_ / 2, H_ - i * (H_ - 0.12) / 16))
for n, (x, z) in enumerate(pts):
    bulb((x, -0.01, z), 0.026, n)
for x in (-W_ / 2, W_ / 2):
    box((x, 0.015, (H_ + 0.03) / 2), (0.06, 0.03, H_ + 0.03), "Dark")
box((0, 0.015, H_), (W_ - 0.06, 0.03, 0.06), "Dark")
export("ShopBulbFrame")
