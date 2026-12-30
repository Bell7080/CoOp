# Some scanned models come with crumbs that lie apart from the body (a scrap a metre beside the coffee cart). The game makes
# everything it draws solid, so they are taken off: groups of loose parts that touch nothing and are smaller than <most> corners.
# usage: blender --background --python drop_strays.py -- <most corners> <model.fbx> ... (written back in place)
import bpy, bmesh, sys
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
for f in a[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); parts = []
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for n, o in enumerate(obs):
        p = list(range(len(o.data.vertices)))
        def root(i):
            while p[i] != i: p[i] = p[p[i]]; i = p[i]
            return i
        for e in o.data.edges: p[root(e.vertices[0])] = root(e.vertices[1])
        d = {}
        for v in o.data.vertices: d.setdefault(root(v.index), []).append(v.index)
        for ids in d.values():
            c = [o.matrix_world @ o.data.vertices[i].co for i in ids]; parts.append((n, ids, [min(q[k] for q in c) for k in range(3)], [max(q[k] for q in c) for k in range(3)]))
    g = max(max(x[3][k] for x in parts) - min(x[2][k] for x in parts) for k in range(3)) * .012; q = list(range(len(parts)))
    def top(i):
        while q[i] != i: i = q[i]
        return i
    for i in range(len(parts)):
        for j in range(i):
            if all(parts[i][2][k] <= parts[j][3][k] + g and parts[j][2][k] <= parts[i][3][k] + g for k in range(3)): q[top(i)] = top(j)
    groups = {}
    for i in range(len(parts)): groups.setdefault(top(i), []).append(i)
    big = max(groups.values(), key=lambda c: sum(len(parts[i][1]) for i in c)); gone = 0
    for n, o in enumerate(obs):
        kill = {v for c in groups.values() if c is not big and sum(len(parts[i][1]) for i in c) < int(a[0]) for i in c if parts[i][0] == n for v in parts[i][1]}; gone += len(kill)
        bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in kill], context="VERTS"); bm.to_mesh(o.data); bm.free()
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=f, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    print("DROPPED", gone, "corners of", f)
