# Things on the walls of one country: letter boxes, electricity meters, menus, bills, notices. The picture (korean_signs.py, country_signs.py) is laid
# straight onto the front; the sides take its edge. Back at y = 0, front to -y (Unity +Z), hung by the bottom middle.
# usage: blender --background --python make_korean_signs.py -- <dir with the pictures> <out dir> [names]
import bpy, bmesh, math, os, shutil, sys

TEX, OUT = sys.argv[sys.argv.index("--") + 1:][:2]  # (full paths: Blender does not load pictures from relative ones)


def boxes(*b): return [("box", *q) for q in b]
# name: width, height, parts ("box", x0, x1, z0, z1, front, back[, tilt]) or ("disc", x, z, radius, front, back)
SIGNS = {
    "mailbox": (.96, .72, boxes((-.48, .48, 0, .72, .12, 0)) + boxes(*((-.48 + c * .24 + .012, -.48 + c * .24 + .228, r * .24 + .012, r * .24 + .228, .134, .115) for r in range(3) for c in range(4)))),
    "meters": (.96, .42, boxes((-.48, .48, 0, .42, .03, 0)) + [q for c in range(4) for q in (("box", -.48 + c * .24 + .017, -.48 + c * .24 + .222, .02, .398, .075, .025), ("disc", -.36 + c * .24, .287, .088, .135, .07))]),
    "menu": (.92, .69, boxes((-.46, .46, 0, .69, .035, 0))),
    "flyers": (.66, .50, boxes((-.33, -.112, 0, .50, .004, 0), (-.108, .108, 0, .50, .006, 0), (.112, .33, 0, .50, .004, 0))),
    "notice": (.36, .48, boxes((-.18, .18, 0, .48, .006, 0))),
    "nocredit": (.36, .24, boxes((-.18, .18, 0, .24, .006, 0))),
    # Japan
    "jp_menu": (.92, .69, boxes((-.46, .46, 0, .69, .03, 0))),
    "jp_keys": (.80, .40, boxes((-.40, .40, 0, .40, .022, 0)) + [("box", -.30 + k % 4 * .20 - .044, -.30 + k % 4 * .20 + .044, .212 - k // 4 * .20, .350 - k // 4 * .20, .040, .018) for k in range(8) if k != 5]),
    "jp_fire": (.20, .80, boxes((-.10, .10, 0, .80, .012, 0))),
    "jp_notice": (.36, .48, boxes((-.18, .18, 0, .48, .006, 0))),
    "jp_exit": (.56, .28, boxes((-.28, .28, 0, .28, .07, 0))),
    "jp_sake": (.45, .60, boxes((-.225, .225, 0, .60, .018, 0))),
    "jp_yu": (1.0, .75, boxes((-.50, .50, .71, .75, .05, 0), *((-.50 + k * .252, -.50 + k * .252 + .244, .02 * (k % 2), .715, .016 + .010 * (k % 2), .006 + .010 * (k % 2)) for k in range(4)))),
    # China
    "cn_fu": (.44, .44, [("turned", 0, .22, .22, .006, 0)]),
    "cn_verses": (.60, .80, boxes((-.285, -.015, 0, .80, .006, 0), (.015, .285, 0, .80, .006, 0))),
    "cn_menu": (.92, .69, boxes((-.46, .46, 0, .69, .035, 0))),
    "cn_bills": (.72, .45, boxes((-.36, .36, 0, .45, .006, 0))),
    "cn_pawn": (.60, .80, boxes((-.30, .30, 0, .80, .05, 0))),
    "cn_nosmoke": (.48, .24, boxes((-.24, .24, 0, .24, .010, 0))),
    "cn_mailbox": (.96, .72, boxes((-.48, .48, 0, .72, .12, 0)) + boxes(*((-.48 + c * .24 + .012, -.48 + c * .24 + .228, r * .24 + .012, r * .24 + .228, .134, .115) for r in range(3) for c in range(4)))),
    # the USA
    "us_menu": (.92, .69, boxes((-.46, .46, 0, .69, .03, 0))),
    "us_exit": (.46, .20, boxes((-.23, .23, 0, .20, .08, 0))),
    "us_soda": (.80, .50, boxes((-.40, .40, 0, .50, .016, 0))),
    "us_road": (.60, .60, [("turned", 0, .30, .30, .012, 0)]),
    "us_lost": (.33, .44, boxes((-.165, .165, 0, .44, .006, 0))),
    "us_plates": (.72, .54, boxes(*((-.36 + c * .36 + .008, -.36 + c * .36 + .352, r * .18 + .008, r * .18 + .172, .010, 0) for r in range(3) for c in range(2)))),
    "us_danger": (.42, .28, boxes((-.21, .21, 0, .28, .010, 0))),
}
ONLY = sys.argv[sys.argv.index("--") + 3].split(",") if len(sys.argv) > sys.argv.index("--") + 3 else None
for name, (w, h, parts) in SIGNS.items():
    if ONLY and name not in ONLY: continue
    bpy.ops.wm.read_factory_settings(use_empty=True); bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    for p in parts:
        if p[0] == "box": _, x0, x1, z0, z1, f, b = p; ring = [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
        elif p[0] == "turned": _, x, z, r, f, b = p; ring = [(x, z - r), (x + r, z), (x, z + r), (x - r, z)]
        else: _, x, z, r, f, b = p; ring = [(x + r * math.cos(k * math.pi / 8), z + r * math.sin(k * math.pi / 8)) for k in range(16)]
        A, B = ([bm.verts.new((x, -y, z)) for x, z in ring] for y in (f, b)); n = len(ring)
        for face in [bm.faces.new(A), bm.faces.new(B[::-1])] + [bm.faces.new((A[k], B[k], B[(k + 1) % n], A[(k + 1) % n])) for k in range(n)]:
            for l in face.loops: l[uv].uv = (l.vert.co.x / w + .5, l.vert.co.z / h)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); d = f"{OUT}/kr_{name}"; os.makedirs(d, exist_ok=True); shutil.copy(f"{TEX}/{name}.png", f"{d}/kr_{name}.png")
    m = bpy.data.materials.new("kr_" + name); m.use_nodes = True; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f"{d}/kr_{name}.png"); m.node_tree.links.new(t.outputs[0], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"]); me.materials.append(m)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f"{d}/kr_{name}.fbx", use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    print("SIGN", name, len(me.polygons))
