# Low-poly ship cabin dressing (2026-12-09 응태: the cabin read as a plain box):
#   ShipPorthole - a sealed porthole: bolted ring frame, dark glass, two blast plates bolted across it
#   ShipPillar   - a chamfered corner column with a plinth, rib bands and a top bracket
#   ShipRiser    - a floor-to-ceiling riser pipe with bolted flanges and wall clamps
# Front faces Blender -Y (Unity +Z after export), back flat at y = 0 against the wall, origin at the floor
# (pillar, riser) or at the wall centre (porthole). Material slots are named Hull / Dark / Glass / Pipe;
# the Unity builder swaps them for the cabin's own materials.
# usage: blender --background --python make_ship_dressing.py -- <out_dir>
import bpy, sys, os, math

out_dir = sys.argv[sys.argv.index("--") + 1]
TOP = 3.9

def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*rgb, 1)
    return m

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    return {
        "Hull": mat("Hull", (0.42, 0.45, 0.5)),
        "Dark": mat("Dark", (0.1, 0.1, 0.1)),
        "Glass": mat("Glass", (0.04, 0.06, 0.08)),
        "Pipe": mat("Pipe", (0.4, 0.38, 0.32)),
    }

def finish(ob, material, bevel=0.0, segments=1):
    if bevel > 0:
        mod = ob.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = segments
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=mod.name)
    ob.data.materials.append(material)
    return ob

def box(loc, size, material, rot=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    ob = bpy.context.object
    ob.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(ob, material, bevel)

def cyl(loc, radius, depth, material, rot=(0, 0, 0), verts=12, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    return finish(bpy.context.object, material, bevel)

def ring(loc, outer, inner, depth, material, rot=(0, 0, 0), verts=16):
    outer_ob = cyl(loc, outer, depth, material, rot, verts)
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=inner, depth=depth * 3, location=loc, rotation=rot)
    cutter = bpy.context.object
    mod = outer_ob.modifiers.new("Hole", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.object = cutter
    bpy.context.view_layer.objects.active = outer_ob
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter)
    return outer_ob

def export(name, parts):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts: ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=1.0)
    bpy.ops.object.mode_set(mode="OBJECT")
    folder = os.path.join(out_dir, name)
    os.makedirs(folder, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_anim=False, mesh_smooth_type="FACE")
    print("EXPORT", name, len(ob.data.polygons))

FACE = (math.pi / 2, 0, 0)  # cylinder axis along Y (out of the wall)

# ---------- sealed porthole ----------
m = reset()
p = []
p.append(box((0, -0.015, 0), (1.0, 0.03, 1.0), m["Hull"], bevel=0.012))               # backing plate
p.append(ring((0, -0.07, 0), 0.42, 0.31, 0.09, m["Dark"], FACE, 20))                  # frame ring
p.append(cyl((0, -0.035, 0), 0.32, 0.02, m["Glass"], FACE, 20))                       # dark glass, set back
for k in range(8):
    a = k * math.pi / 4 + math.pi / 8
    p.append(cyl((math.cos(a) * 0.37, -0.12, math.sin(a) * 0.37), 0.022, 0.03, m["Hull"], FACE, 6))
for z, tilt, h in ((0.12, 0.0, 0.2), (-0.13, -0.07, 0.18)):                           # two blast plates
    p.append(box((0, -0.15, z), (0.9, 0.035, h), m["Hull"], rot=(0, tilt, 0), bevel=0.01))
    for x in (-0.38, 0.38):
        zz = z + math.sin(-tilt) * x
        p.append(cyl((x, -0.175, zz), 0.03, 0.03, m["Dark"], FACE, 6))
export("ShipPorthole", p)

# ---------- corner pillar ----------
m = reset()
p = []
p.append(box((0, -0.2, TOP / 2), (0.4, 0.4, TOP), m["Hull"], bevel=0.05))              # chamfered column
p.append(box((0, -0.2, 0.12), (0.5, 0.5, 0.24), m["Dark"], bevel=0.03))                # plinth
p.append(box((0, -0.2, TOP - 0.15), (0.5, 0.5, 0.3), m["Dark"], bevel=0.03))           # capital / bracket
for z in (1.1, 2.3):
    p.append(box((0, -0.2, z), (0.44, 0.44, 0.08), m["Dark"], bevel=0.015))            # rib bands
p.append(box((0, -0.41, TOP / 2), (0.1, 0.03, TOP - 0.8), m["Dark"]))                  # front groove strip
export("ShipPillar", p)

# ---------- riser pipe ----------
m = reset()
p = []
y = -0.16  # pipe axis 16 cm off the wall
p.append(cyl((0, y, TOP / 2), 0.07, TOP, m["Pipe"], verts=10))
for z in (0.35, 1.9, 3.45):                                                            # bolted flanges
    p.append(cyl((0, y, z), 0.11, 0.05, m["Dark"], verts=10))
    for k in range(6):
        a = k * math.pi / 3
        p.append(cyl((math.cos(a) * 0.09, y + math.sin(a) * 0.09, z + 0.035), 0.012, 0.02, m["Hull"], verts=6))
for z in (1.1, 2.7):                                                                   # wall clamps
    p.append(box((0, y, z), (0.18, 0.18, 0.05), m["Dark"], bevel=0.01))
    p.append(box((0, y / 2, z), (0.06, abs(y), 0.05), m["Dark"]))
    p.append(box((0, -0.01, z), (0.2, 0.02, 0.14), m["Hull"]))
export("ShipRiser", p)
