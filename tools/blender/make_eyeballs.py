# Round, rolling eyes for the player mole (like the big cartoon eyes of current VR monkey games).
#
# The rigged MoleAlien.fbx has both painted eyes in one MoleEyes patch. This script makes, per eye:
# - MoleSocketL / MoleSocketR: the body's own eye hole filled, its rim the hole's edge vertex for vertex (no
#   seam from any side, in any pose), its skin sloping in like an eyelid onto the ball and closing behind it, and every UV on one
#   plain skin texel taken just above the eye, so Unity draws it in the player's skin colour. Unity skins it to
#   the face around it (ElecMoleEyeballs).
# - MoleEyeL / MoleEyeR: a black eyeball sphere filling that hole: the smallest ball that holds the whole
#   rim, so the face's edge lies on the ball all round and the eye looks set into the face. Its origin is at the
#   sphere's centre and its pupil (the sphere's pole, painted white on black in MoleEyeWhite.png) looking straight ahead.
#   Spheres can roll and grow (never shrink) without the face coming apart from them. Unity carries them with their
#   sockets' rims and MoleEyeballs.cs rolls them where the player looks.
#
# usage: blender --background --python make_eyeballs.py -- <MoleAlien.fbx> <MoleEyeballs.fbx> <MoleEyeWhite.png> [preview_dir]
import bpy, sys, os, json, math
import bmesh
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src_fbx, out_fbx, out_png = argv[0], argv[1], argv[2]
preview = argv[3] if len(argv) > 3 else None
TEX = 256
HUG_IN = 0.003      # the skin collar ends this far under the ball's surface (m), so they never flicker
RINGS = 4           # steps of the collar from the face's edge to the ball
EYE_RADIUS = 0.094   # eyeball radius (m): just over the smallest ball that holds either hole's whole rim (0.093)
PUPIL = 0.13        # pupil size: share of the sphere from the front pole (0.13 ~ a third of the eye)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src_fbx)
eyes = bpy.data.objects["MoleEyes"]
body = bpy.data.objects["MoleAlien"]
me = eyes.data
assert np.allclose(np.array(eyes.matrix_world), np.eye(4), atol=1e-5), "MoleEyes is expected at the model origin"

# body vertices and one UV per vertex, to pick a skin texel near the eye
bme = body.data
bco = np.array([v.co[:] for v in bme.vertices])
buv = np.zeros((len(bco), 2))
for loop in bme.loops:
    buv[loop.vertex_index] = bme.uv_layers.active.data[loop.index].uv


tex = next(n.image for n in body.data.materials[0].node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
tw, th = tex.size
tpx = np.array(tex.pixels[:]).reshape(th, tw, tex.channels)


def albedo(uv):
    px = tpx[min(th - 1, max(0, int(uv[1] * th))), min(tw - 1, max(0, int(uv[0] * tw))), :3]
    return float(px @ [0.299, 0.587, 0.114])


meta = {}
made = []
for side, sname, ename in ((1, "MoleSocketL", "MoleEyeL"), (-1, "MoleSocketR", "MoleEyeR")):   # +X: the mole's left
    # where the painted eye sat
    pv = np.array([v.co[:] for v in me.vertices])
    pv = pv[np.sign(pv[:, 0]) == side]
    lo, hi = pv.min(0), pv.max(0)
    centre = (lo + hi) / 2
    # The socket is cut to the body's own hole there: the hole's edge loop is filled with new faces (oriented
    # like the face around them), so its rim is exactly the face's edge, vertex for vertex: watertight from
    # every side, in every pose. (The painted patch did not cover the hole exactly; the dark paint hid it.)
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)   # the import splits it along UV seams
    lo3, hi3 = Vector(lo) - Vector((0.03,) * 3), Vector(hi) + Vector((0.03,) * 3)
    inside = lambda co: all(lo3[k] < co[k] < hi3[k] for k in range(3))
    edges = [e for e in bm.edges if e.is_boundary and all(inside(v.co) for v in e.verts)]
    old = list(bm.faces)
    caps = bmesh.ops.holes_fill(bm, edges=edges, sides=0)["faces"]
    assert caps, "no hole in the body at " + sname
    bmesh.ops.delete(bm, geom=old, context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    rim_pts = np.array([v.co[:] for v in bm.verts])
    rc = rim_pts.mean(0)
    # The ball fills the hole: centred where the smallest ball holding the whole rim sits, so the face's edge lies
    # on the ball (all round, from every side) and the eye looks set into the face, never apart from it.
    radius = EYE_RADIUS
    best = None
    for back in np.linspace(0.0, 0.06, 31):
        for up in np.linspace(-0.03, 0.03, 13):
            c = rc + np.array([0.0, back, up])
            r = float(np.linalg.norm(rim_pts - c, axis=1).max())
            if best is None or r < best[0]:
                best = (r, c)
    assert best[0] <= radius, "%s: the hole needs a ball of %.4f m" % (sname, best[0])
    ec = Vector(best[1])
    # The skin wraps the ball like an eyelid: from every rim vertex it slopes in (RINGS steps) to the ball's
    # surface, just under it, and closes behind the ball. No gap between face and ball shows from any side;
    # a rim vertex already inside the ball stays where it is.
    face = max(bm.faces, key=lambda f: len(f.verts))
    assert len(bm.faces) == 1, "the hole at %s did not fill as one face" % sname
    loop = list(face.verts)
    hug = radius - HUG_IN
    rings = [loop]
    for k in range(1, RINGS + 1):
        s = k / RINGS
        s = s * s * (3 - 2 * s)
        ring = []
        for v in loop:
            d = v.co - ec
            contact = ec + d * (hug / d.length) if d.length > hug else v.co.copy()
            ring.append(bm.verts.new(v.co.lerp(contact, s)))
        rings.append(ring)
    back = bm.verts.new(ec)
    bmesh.ops.delete(bm, geom=[face], context="FACES_ONLY")
    n = len(loop)
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    for i in range(n):
        bm.faces.new((rings[-1][i], rings[-1][(i + 1) % n], back))
    bmesh.ops.remove_doubles(bm, verts=[v for r in rings[1:] for v in r] + [back], dist=1e-5)
    print("SOCKET", sname, len(rim_pts), "rim vertices,", len(bm.faces), "faces")
    new = bpy.data.meshes.new(sname)
    sock = bpy.data.objects.new(sname, new)
    bpy.context.scene.collection.objects.link(sock)
    # one skin texel: of the body vertices near a spot a little above the eye, one on a typical skin texel
    # (70th brightness percentile: not painted eye or shadow, not a white speckle); one vertex's own UV,
    # never a mix across UV islands
    spot = np.array([centre[0], lo[1] + 0.02, hi[2] + 0.04])
    near = sorted(np.argsort(np.linalg.norm(bco - spot, axis=1))[:40], key=lambda i: albedo(buv[i]))
    skin_uv = buv[near[int(len(near) * 0.7)]]
    print("SKIN texel", sname, skin_uv.round(4), "luminance", round(albedo(skin_uv), 3))
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        f.smooth = True
        for loop in f.loops:
            loop[uv].uv = skin_uv
    bm.normal_update()
    bm.to_mesh(new)
    bm.free()
    for g in list(sock.vertex_groups):
        sock.vertex_groups.remove(g)
    made.append(sock)

    # the eyeball sphere, pupil pole (UV v = 0, the -Z pole) turned to face front (-Y)
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=20, radius=radius, calc_uvs=True)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))
    for f in bm.faces:
        f.smooth = True
    emesh = bpy.data.meshes.new(ename)
    bm.to_mesh(emesh)
    bm.free()
    eye = bpy.data.objects.new(ename, emesh)
    eye.location = ec
    bpy.context.scene.collection.objects.link(eye)
    made.append(eye)
    meta[ename] = {"centre": [round(float(x), 4) for x in ec], "radius": round(float(radius), 4),
                   "socket": [round(float(x), 4) for x in (hi - lo)], "skin_uv": [round(float(x), 4) for x in skin_uv]}
    print("EYE", ename, meta[ename])

# ---------- the eyeball texture, reversed: black all over, a round white pupil around the front pole (v = 0) ----------
y, x = (np.mgrid[0:TEX, 0:TEX] + 0.5) / TEX
pupil = np.clip((PUPIL - y) / 0.012 + 0.5, 0.0, 1.0)
col = np.ones((TEX, TEX, 3)) * np.array([0.02, 0.02, 0.025])
col = col * (1 - pupil[..., None]) + np.array([0.96, 0.96, 0.94]) * pupil[..., None]
img = bpy.data.images.new("MoleEyeWhite", TEX, TEX)
img.pixels[:] = np.concatenate([col, np.ones((TEX, TEX, 1))], axis=2).ravel().tolist()
img.filepath_raw = out_png
img.file_format = "PNG"
img.save()

# ---------- export: the same settings as rig_animate.py / paint_mole.py / rig_mole_firm.py ----------
bpy.ops.object.select_all(action="DESELECT")
for o in made:
    o.select_set(True)
bpy.context.view_layer.objects.active = made[0]
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={"MESH"},
    apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
    path_mode="STRIP", embed_textures=False, mesh_smooth_type="FACE", bake_anim=False)   # Unity sets the materials
print("EYEBALLS", out_fbx, out_png)

# ---------- optional preview: the face, eyes looking around ----------
if preview:
    with open(os.path.join(preview, "eyeballs_meta.json"), "w") as f:
        json.dump(meta, f, indent=1)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.light = "STUDIO"
    scene.render.resolution_x, scene.render.resolution_y = 640, 480
    eyes.hide_render = True
    for o in bpy.data.objects:
        if o.type == "ARMATURE":
            o.data.pose_position = "REST"
    skin_mat = body.data.materials[0]
    white = bpy.data.materials.new("EyeWhite")
    white.use_nodes = True
    node = white.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    white.node_tree.nodes.active = node
    for o in made:
        o.data.materials.clear()
        o.data.materials.append(white if o.name.startswith("MoleEye") else skin_mat)
    cam_data = bpy.data.cameras.new("C")
    cam_data.lens = 50
    cam = bpy.data.objects.new("C", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    target = Vector((0, -0.18, 0.92))
    views = (("front", Vector((0.0, -1.6, 0.1))), ("side", Vector((1.2, -1.1, 0.15))), ("profile", Vector((1.6, -0.2, 0.05))))
    # Blender: looking up = about +X, to the mole's left (+X) = about +Z
    looks = (("rest", 0, 0), ("left", 0, 25), ("up", 20, 0), ("down", -20, 0))
    for vtag, off in views:
        cam.location = target + off
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        for ltag, rx, rz in looks:
            if vtag != "front" and ltag != "rest":
                continue
            for o in made:
                if o.name.startswith("MoleEye"):
                    o.rotation_euler = (math.radians(rx), 0, math.radians(rz))
            scene.render.filepath = os.path.join(preview, f"eyes_{vtag}_{ltag}.png")
            bpy.ops.render.render(write_still=True)
