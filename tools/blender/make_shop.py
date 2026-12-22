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
#   ShopLongCase       the same counter 3.4 m long: the one the visit's random goods stand on (v0.26)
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
# usage: blender --background --python make_shop.py -- <out_dir> [names to export, comma separated; default all]
import bpy, bmesh, sys, os, math, random

out_dir = sys.argv[sys.argv.index("--") + 1]
only = set(sys.argv[sys.argv.index("--") + 2].split(",")) if len(sys.argv) > sys.argv.index("--") + 2 else None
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
    if only and name not in only: return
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
# (the capsule machine and the pachinko are made by make_machines.py; the line above marks the end of the helpers)

# ---------------- display case (R.E.P.O. style) ----------------
# 1.8 (3.4 the long one) x 0.75, the grate top at 0.92 m (products stand on it); a glass hood rises 0.32 m at the back and ends.
CASE_D, TOP = 0.75, 0.92
def display_case(name, CASE_L):
    reset()
    box((0, 0, 0.05), (CASE_L - 0.2, CASE_D - 0.1, 0.1), "Rubber")                     # recessed kick
    box((0, 0, 0.1 + (TOP - 0.13) / 2), (CASE_L - 0.24, CASE_D, TOP - 0.13), "Steel", bevel=0.02, segments=2)
    for s in (-1, 1):                                                                  # rounded end caps
        box((s * (CASE_L / 2 - 0.08), 0, (TOP + 0.02) / 2), (0.16, CASE_D + 0.02, TOP + 0.02), "Dark", bevel=0.05, segments=4)
    box((0, -CASE_D / 2 - 0.004, 0.55), (CASE_L - 0.5, 0.01, 0.32), "Dark", bevel=0.005)  # front vent panel
    for k in range(9):
        box((0, -CASE_D / 2 - 0.011, 0.43 + k * 0.03), (CASE_L - 0.56, 0.006, 0.008), "Steel")
    for i, x in enumerate((0.28 - CASE_L / 2, 0.34 - CASE_L / 2)):                                          # little status lamps
        bulb((x, -CASE_D / 2 - 0.01, 0.22), 0.012, i)
    box((CASE_L / 2 - 0.35, -CASE_D / 2 - 0.006, 0.22), (0.12, 0.01, 0.07), "Screen")
    box((0, 0, TOP - 0.04), (CASE_L - 0.26, CASE_D - 0.02, 0.02), "Dark")              # tray under the grate
    for k in range(round((CASE_L - 0.24) / 0.06) + 1):                                                                # grate slats (top at TOP)
        x = 0.12 - CASE_L / 2 + k * 0.06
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
    export(name)

display_case("ShopCase", 1.8)
display_case("ShopLongCase", 3.4)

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
