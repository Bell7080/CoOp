# The ship's main energy tank (2026-12-09 응태): a big caged tank against the rear hull with its glowing core
# visible between the bars, a red nose socket at chest height on the front, two transformer units at its
# sides, and thick cables running up from the cap and along the ceiling into the cabin.
# The glowing core itself (which fills with the stored power), the step lamps, the intake point and the
# monitor stay Unity objects driven by Transmitter; this is the body around them.
# Front faces Blender -Y (Unity +Z), origin at the floor under the tank's axis, the rear hull at y = +1.0.
# Material slots: Hull / Dark / Pipe / Red / Cable.
# usage: blender --background --python make_energy_tank.py -- <out_dir>
import bpy, sys, os, math

out_dir = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, rgb):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*rgb, 1)
    return m

M = {
    "Hull": mat("Hull", (0.42, 0.45, 0.5)),
    "Dark": mat("Dark", (0.1, 0.1, 0.1)),
    "Pipe": mat("Pipe", (0.4, 0.38, 0.32)),
    "Red": mat("Red", (0.75, 0.08, 0.06)),
    "Cable": mat("Cable", (0.05, 0.05, 0.05)),
}
parts = []

def add(ob, m, bevel=0.0):
    if bevel > 0:
        mod = ob.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 1
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=mod.name)
    ob.data.materials.append(M[m])
    parts.append(ob)
    return ob

def box(loc, size, m, rot=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    ob = bpy.context.object
    ob.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return add(ob, m, bevel)

def cyl(loc, r, depth, m, rot=(0, 0, 0), verts=16, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    return add(bpy.context.object, m, bevel)

def cone(loc, r1, r2, depth, m, verts=16):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=loc)
    return add(bpy.context.object, m)

def torus(loc, R, r, m, rot=(0, 0, 0), seg=20):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=seg, minor_segments=6, location=loc, rotation=rot)
    return add(bpy.context.object, m)

def cable(points, radius, m="Cable"):
    curve = bpy.data.curves.new("cable", "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = 1
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for i, p in enumerate(points):
        spline.points[i].co = (*p, 1)
    ob = bpy.data.objects.new("cable", curve)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.convert(target="MESH")
    ob = bpy.context.object
    ob.select_set(False)
    return add(ob, m)

def arc(start, end, sag, steps=6):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        x = start[0] + (end[0] - start[0]) * t
        y = start[1] + (end[1] - start[1]) * t
        z = start[2] + (end[2] - start[2]) * t - math.sin(t * math.pi) * sag
        pts.append((x, y, z))
    return pts

R = 0.9          # cage radius
BOT, TOP = 0.6, 2.95

# base: a stepped octagonal plinth with a dark skirt and a collar the cage stands on
cyl((0, 0, 0.08), 1.05, 0.16, "Dark", verts=8, bevel=0.02)
cyl((0, 0, 0.32), 0.98, 0.32, "Hull", verts=8, bevel=0.03)
cyl((0, 0, 0.53), 1.0, 0.1, "Dark", verts=16)
# the cage: twelve bars with a gap at the front for the socket panel, three ring bands
for k in range(12):
    a = -math.pi / 2 + k * math.pi / 6
    if k == 0: continue  # front gap
    box((math.cos(a) * R, math.sin(a) * R, (BOT + TOP) / 2), (0.07, 0.07, TOP - BOT), "Hull", rot=(0, 0, a), bevel=0.01)
for z in (BOT + 0.02, 1.75, TOP - 0.02):
    torus((0, 0, z), R, 0.045, "Hull")
# a dark rear shell inside the cage so the core reads against black, not the wall
bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=R - 0.12, depth=TOP - BOT, location=(0, 0, (BOT + TOP) / 2))
shell = bpy.context.object
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="DESELECT")
bpy.ops.object.mode_set(mode="OBJECT")
for f in shell.data.polygons:
    if f.center.y < 0.05: f.select = True   # drop the front half and the caps facing the front
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.delete(type="FACE")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.flip_normals()
bpy.ops.object.mode_set(mode="OBJECT")
add(shell, "Dark")
# the central rod the core sleeves around, with clamps
cyl((0, 0, (BOT + TOP) / 2), 0.08, TOP - BOT, "Dark", verts=8)

# cap: a thick lid, a dome and a stack of coil rings under the ceiling
cyl((0, 0, TOP + 0.15), 1.0, 0.3, "Hull", verts=16, bevel=0.03)
cone((0, 0, TOP + 0.4), 0.92, 0.45, 0.2, "Dark")
for i in range(3):
    torus((0, 0, TOP + 0.53 + i * 0.07), 0.38 - i * 0.05, 0.03, "Pipe", seg=16)
# bolts around the lid
for k in range(16):
    a = k * math.pi / 8
    cyl((math.cos(a) * 0.93, math.sin(a) * 0.93, TOP + 0.31), 0.03, 0.03, "Dark", verts=6)

# the nose socket panel in the front gap: a raised plate with a red housing and a dark mouth
FRONT = -R - 0.02
box((0, FRONT, 1.1), (0.5, 0.06, 1.0), "Hull", bevel=0.015)
cyl((0, FRONT - 0.05, 1.1), 0.2, 0.08, "Red", rot=(math.pi / 2, 0, 0), verts=16, bevel=0.01)
torus((0, FRONT - 0.09, 1.1), 0.17, 0.03, "Red", rot=(math.pi / 2, 0, 0), seg=16)
cyl((0, FRONT - 0.09, 1.1), 0.12, 0.02, "Dark", rot=(math.pi / 2, 0, 0), verts=12)
for x, z in ((-0.19, 0.66), (0.19, 0.66), (-0.19, 1.54), (0.19, 1.54)):
    cyl((x, FRONT - 0.04, z), 0.025, 0.03, "Dark", rot=(math.pi / 2, 0, 0), verts=6)
# red warning chevrons over the socket
for i in range(2):
    box((0, FRONT - 0.035, 1.42 + i * 0.06), (0.36, 0.015, 0.025), "Red")

# transformer units at both sides, tied to the tank with a pipe and cables
for side in (-1, 1):
    x = side * 1.55
    box((x, 0.55, 0.65), (0.7, 0.7, 1.3), "Hull", bevel=0.03)
    box((x, 0.55, 1.33), (0.76, 0.76, 0.06), "Dark")
    for i in range(6):                                           # cooling fins on the front
        box((x, 0.18, 0.3 + i * 0.16), (0.6, 0.05, 0.05), "Dark")
    cyl((x, 0.17, 1.15), 0.1, 0.03, "Dark", rot=(math.pi / 2, 0, 0), verts=12)   # a gauge
    cyl((x, 0.15, 1.15), 0.08, 0.02, "Red", rot=(math.pi / 2, 0, 0), verts=12)
    cyl((side * 1.05, 0.55, 1.0), 0.07, 0.5, "Pipe", rot=(0, math.pi / 2, 0), verts=10)
    for dz in (-0.08, 0.08):
        cable(arc((x, 0.75, 0.4 + dz), (side * 0.75, 0.75, 0.4 + dz), -0.1), 0.035)
    # conduit from the unit down into the floor and along the hull
    cable([(x, 0.95, 0.9), (x, 0.97, 0.05), (x + side * 0.4, 0.97, 0.03)], 0.05)

# heavy cables from the cap up to the ceiling and forward into the cabin (towards -Y)
for i, x in enumerate((-0.25, 0.0, 0.25)):
    z = 3.48 - i * 0.04
    cable([(x, 0.15, TOP + 0.3), (x, 0.1, 3.3), (x, -0.2, z), (x, -1.4, z + 0.02), (x * 1.3, -2.6, z), (x * 1.6, -3.8, z + 0.02)], 0.05)
# a ceiling junction box where they end
box((0, -3.9, 3.55), (0.7, 0.35, 0.3), "Dark", bevel=0.02)
box((0, -3.9, 3.38), (0.5, 0.3, 0.06), "Red")
# hangers holding them up
for y in (-1.4, -2.6):
    box((0, y, 3.62), (0.9, 0.05, 0.04), "Hull")
    for x in (-0.42, 0.42):
        box((x, y, 3.75), (0.03, 0.03, 0.3), "Hull")

bpy.ops.object.select_all(action="DESELECT")
for ob in parts: ob.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
tank = bpy.context.object
tank.name = "ShipEnergyTank"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.cube_project(cube_size=1.0)
bpy.ops.object.mode_set(mode="OBJECT")
folder = os.path.join(out_dir, "ShipEnergyTank")
os.makedirs(folder, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(folder, "ShipEnergyTank.fbx"), use_selection=True, object_types={"MESH"},
                         apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         bake_anim=False, mesh_smooth_type="FACE")
print("EXPORT ShipEnergyTank", len(tank.data.polygons))
