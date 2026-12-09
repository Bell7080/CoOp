# Cut the mole's two painted eyes into separate eyes that can look around, without changing the face.
#
# The rigged MoleAlien.fbx has both eyes in one MoleEyes patch, painted on Tripo's texture atlas, so nothing in
# them can move. This script copies each eye patch into its own object (MoleEyeL / MoleEyeR) with exactly the
# same vertices (the eye outline and its join to the face stay as they are, from every side) and gives it its
# own UVs: a flat front projection over the eye, 0..1 across it. With those UVs the eye gets its own texture
# (MoleEye.png, made here: a dark eyeball with an iris, pupil and catchlights), and Unity rolls the iris by
# sliding that texture inside the fixed eye outline. Unity (ElecMoleEyeballs) skins the two eyes with the
# MoleEyes vertices' own bone weights, so they move with the body exactly as before.
#
# usage: blender --background --python make_eyeballs.py -- <MoleAlien.fbx> <MoleEyeballs.fbx> <MoleEye.png> [preview_dir]
import bpy, sys, os, json
import bmesh
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src_fbx, out_fbx, out_png = argv[0], argv[1], argv[2]
preview = argv[3] if len(argv) > 3 else None
TEX = 256

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src_fbx)
eyes = bpy.data.objects["MoleEyes"]
me = eyes.data
co = np.array([v.co[:] for v in me.vertices])
assert np.allclose(np.array(eyes.matrix_world), np.eye(4), atol=1e-5), "MoleEyes is expected at the model origin"

meta = {}
made = []
for side, name in ((1, "MoleEyeL"), (-1, "MoleEyeR")):   # the mole's own left is +X in Blender (ArmL1)
    new = me.copy()
    new.name = name
    obj = bpy.data.objects.new(name, new)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    bm.from_mesh(new)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if np.sign(v.co.x) != side], context="VERTS")
    # flat front projection (the eye looks along -Y): u across (+X), v up (+Z), 0..1 over the eye
    pts = np.array([v.co[:] for v in bm.verts])
    lo, hi = pts.min(0), pts.max(0)
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        f.smooth = True
        for loop in f.loops:
            p = loop.vert.co
            loop[uv].uv = ((p.x - lo[0]) / (hi[0] - lo[0]), (p.z - lo[2]) / (hi[2] - lo[2]))
    bm.to_mesh(new)
    bm.free()
    for g in list(obj.vertex_groups):
        obj.vertex_groups.remove(g)
    made.append(obj)
    meta[name] = {"verts": len(new.vertices), "faces": len(new.polygons),
                  "width": round(float(hi[0] - lo[0]), 4), "height": round(float(hi[2] - lo[2]), 4)}
    print("EYE", name, meta[name])

# ---------- the eye texture: dark eyeball, navy iris, darker pupil, two catchlights ----------
# Unity slides it by up to ~0.12 in UV, so the edges are plain eyeball colour (clamped texture).
y, x = (np.mgrid[0:TEX, 0:TEX] + 0.5) / TEX


def disc(cx, cy, r, soft):
    d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2)
    return np.clip((r - d) / soft + 0.5, 0.0, 1.0)


ball = np.array([0.035, 0.035, 0.05])
col = np.ones((TEX, TEX, 3)) * ball
d = np.sqrt((x - 0.5) ** 2 + (y - 0.5) ** 2)
iris = disc(0.5, 0.5, 0.34, 0.03)
iris_col = np.array([0.09, 0.11, 0.2])[None, None, :] * (0.75 + 0.5 * np.clip(0.5 - (y - 0.5), 0, 1))[..., None]
col = col * (1 - iris[..., None]) + iris_col * iris[..., None]
pupil = disc(0.5, 0.5, 0.2, 0.03)
col = col * (1 - pupil[..., None]) + np.array([0.01, 0.01, 0.015]) * pupil[..., None]
for cx, cy, r in ((0.37, 0.67, 0.085), (0.62, 0.37, 0.04)):
    hl = disc(cx, cy, r, 0.025)
    col = col * (1 - hl[..., None]) + np.array([0.97, 0.97, 1.0]) * hl[..., None]
img = bpy.data.images.new("MoleEye", TEX, TEX)
img.pixels[:] = np.concatenate([col, np.ones((TEX, TEX, 1))], axis=2).ravel().tolist()
img.filepath_raw = out_png
img.file_format = "PNG"
img.save()

mat = bpy.data.materials.new("MoleEye")
mat.use_nodes = True
node = mat.node_tree.nodes.new("ShaderNodeTexImage")
node.image = img
node.extension = "EXTEND"
mat.node_tree.nodes.active = node
for o in made:
    o.data.materials.clear()
    o.data.materials.append(mat)

# ---------- export: the same settings as rig_animate.py / paint_mole.py / rig_mole_firm.py ----------
bpy.ops.object.select_all(action="DESELECT")
for o in made:
    o.select_set(True)
bpy.context.view_layer.objects.active = made[0]
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={"MESH"},
    apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
    path_mode="STRIP", embed_textures=False, mesh_smooth_type="FACE", bake_anim=False)   # Unity sets the material
print("EYEBALLS", out_fbx, out_png, meta)

# ---------- optional preview: the face with the eyes looking around (UVs slid as Unity does) ----------
if preview:
    with open(os.path.join(preview, "eyeballs_meta.json"), "w") as f:
        json.dump(meta, f, indent=1)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.light = "STUDIO"
    scene.render.resolution_x, scene.render.resolution_y = 640, 400
    eyes.hide_render = True   # the eye copies replace it
    for o in bpy.data.objects:
        if o.type == "ARMATURE":
            o.data.pose_position = "REST"
    cam_data = bpy.data.cameras.new("C")
    cam_data.lens = 60
    cam = bpy.data.objects.new("C", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    base = {o.name: [l.uv.copy() for l in o.data.uv_layers.active.data] for o in made}
    views = (("front", Vector((0.0, -1.3, 0.12))), ("side", Vector((0.9, -0.95, 0.15))), ("high", Vector((0.3, -0.9, 0.8))))
    looks = (("rest", 0, 0), ("right", 0.12, 0), ("left", -0.12, 0), ("up", 0, -0.12), ("down", 0, 0.12))
    target = Vector((0, -0.18, 0.96))
    for vtag, off in views:
        cam.location = target + off
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        for ltag, du, dv in looks:
            if vtag != "front" and ltag not in ("rest", "right"):
                continue
            for o in made:   # Unity's texture offset: sample uv + offset
                for l, b in zip(o.data.uv_layers.active.data, base[o.name]):
                    l.uv = (b.x + du, b.y + dv)
            scene.render.filepath = os.path.join(preview, f"eyes_{vtag}_{ltag}.png")
            bpy.ops.render.render(write_still=True)
