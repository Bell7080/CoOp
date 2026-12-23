"""Cuts the Korean desk fan's blades out of its one Tripo mesh, so they can turn (v0.27, ApplianceReaction).

    blender -b --factory-startup -P tools/blender/split_fan.py -- <KrFan.fbx> <KrFanSplit.fbx> [preview.png]

The two objects of the result, KrFanBody and KrFanBlades, lie exactly where the original mesh does and share its
UVs and texture; the blades' origin is the hub, their axle is Y (Blender) = the mesh's own Y in Unity.
"""
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

SRC, OUT = sys.argv[sys.argv.index('--') + 1:][:2]
PREVIEW = (sys.argv[sys.argv.index('--') + 1:] + [None])[2]
HUB = Vector((0.0, -0.06, 0.68))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
fan = next(o for o in bpy.data.objects if o.type == 'MESH')
bpy.context.view_layer.objects.active = fan
fan.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

bm = bmesh.new()
bm.from_mesh(fan.data)
bm.faces.ensure_lookup_table()


def candidate(f):
    c = f.calc_center_median()
    r = math.hypot(c.x - HUB.x, c.z - HUB.z)
    ys = [v.co.y for v in f.verts]
    if r < 0.075 or r > 0.285 or max(ys) > 0.0:
        return False
    if abs(c.x) < 0.05 and c.z < 0.6:      # the pole under the motor
        return False
    return min(ys) > -0.098 or (f.calc_area() > 0.0012 and min(ys) > -0.116)


blades = {f for f in bm.faces if candidate(f)}
# faces that touch in space (the mesh is split along its UV seams), as clusters: the rods of the guard go back
key = lambda v: (round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4))
at = {}
for f in blades:
    for v in f.verts:
        at.setdefault(key(v), []).append(f)
seen, keep = set(), set()
for f in blades:
    if f in seen:
        continue
    stack, group = [f], []
    seen.add(f)
    while stack:
        g = stack.pop()
        group.append(g)
        for v in g.verts:
            for n in at[key(v)]:
                if n not in seen:
                    seen.add(n)
                    stack.append(n)
    area = sum(g.calc_area() for g in group)
    if area > 0.006:
        keep.update(group)
        print('BLADE', len(group), round(area, 4))
marks = [f.index for f in keep]
bm.free()


def part(name, wanted):
    mesh = fan.data.copy()
    b = bmesh.new()
    b.from_mesh(mesh)
    b.faces.ensure_lookup_table()
    chosen = set(marks)
    bmesh.ops.delete(b, geom=[f for f in b.faces if (f.index in chosen) != wanted], context='FACES')
    b.to_mesh(mesh)
    b.free()
    mesh.name = name
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    return o


body, spin = part('KrFanBody', False), part('KrFanBlades', True)
spin.data.transform(Matrix.Translation(-HUB))
spin.location = HUB
bpy.data.objects.remove(fan)
for o in (body, spin):
    o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', bake_anim=False, path_mode='RELATIVE', embed_textures=False, mesh_smooth_type='FACE')
print('SPLIT', len(body.data.polygons), len(spin.data.polygons))

if PREVIEW:
    red = bpy.data.materials.new('r')
    red.diffuse_color = (1, 0.2, 0.1, 1)
    grey = bpy.data.materials.new('g')
    grey.diffuse_color = (0.6, 0.6, 0.6, 1)
    for o, m in ((body, grey), (spin, red)):
        o.data.materials.clear()
        o.data.materials.append(m)
    spin.rotation_euler.y = math.radians(35)
    scene = bpy.context.scene
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c'))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 0.85
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'MATERIAL'
    scene.render.resolution_x = scene.render.resolution_y = 480
    for i, (loc, z) in enumerate((((0, -3, 0.62), 0), ((0, 3, 0.62), math.pi))):
        cam.location = loc
        cam.rotation_euler = (math.pi / 2, 0, z)
        scene.render.filepath = PREVIEW.replace('.png', f'{i}.png')
        bpy.ops.render.render(write_still=True)
