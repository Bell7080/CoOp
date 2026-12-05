# Any CC0 model (glTF / GLB / FBX) -> low-poly static prop FBX for Unity in the game's PS1 look. The batch version of
# polyhaven_to_prop.py for packs that are less tidy (itch.io): one Blender run converts a whole list, can take only
# some of a file's objects, finds the base colour texture lying next to an FBX, scales to a real height and turns the
# model so its front is Unity +Z (Blender -Y).
# usage: blender --background --python cc0_to_prop.py -- <list.json> <out dir>
# list.json: [{"name", "src", "objects": ["substring", ...]?, "height": metres?, "width": metres?, "yaw": degrees?,
#              ("=name" takes exactly that object) "skip": ["glass"]?, "max_x": metres? (drops what stands to the right of it), "tris": 2500?, "tex": 128?, "hang": true? (pivot at the top: things that hang from a ceiling)}]
import bpy, bmesh, json, math, os, sys, glob
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
jobs = json.load(open(args[0], encoding="utf8"))
out_root = args[1]


def bounds(me):
    cs = [v.co for v in me.vertices]
    return (Vector([min(c[i] for c in cs) for i in range(3)]), Vector([max(c[i] for c in cs) for i in range(3)]))


def side_texture(folder, material):
    """The base colour map next to an FBX whose material came without one."""
    files = [f for f in glob.glob(os.path.join(glob.escape(folder), "**", "*.*"), recursive=True)
             if f.lower().endswith((".png", ".jpg", ".tga"))]
    named = [f for f in files if any(k in os.path.basename(f).lower() for k in ("base_color", "basecolor", "basemap", "albedo", "diffuse", "_color"))]
    files = named or (files if len(files) == 1 else [])
    if not files: return None
    words = material.lower().replace(" ", "_")
    files.sort(key=lambda f: (not os.path.basename(f).lower().startswith(words), len(f)))
    return files[0]


def plain(mat):
    """The plain colour of a material (linear): glTF puts baseColorFactor in a mix node when there are vertex colours."""
    b = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if mat and mat.node_tree else None
    if b is None: return (1.0, 1.0, 1.0)
    inp = b.inputs["Base Color"]
    if not inp.links: return tuple(inp.default_value[:3])
    node, c = inp.links[0].from_node, (1.0, 1.0, 1.0)
    if node.type == "MIX":
        for i in node.inputs:
            if i.type == "RGBA" and not i.links: c = tuple(a * k for a, k in zip(c, i.default_value[:3]))
    return c


for job in jobs:
    name, src = job["name"], job["src"]
    out_dir = os.path.join(out_root, name)
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try:
        if src.lower().endswith(".fbx"): bpy.ops.import_scene.fbx(filepath=src)
        else: bpy.ops.import_scene.gltf(filepath=src)
    except Exception as e:
        print("PROPFAIL", name, e); continue
    want = [w.lower() for w in job.get("objects", [])]
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.polygons) > 0
              and (not want or any(o.name.strip().lower() == w[1:] if w[0] == "=" else w in o.name.lower() for w in want))
             and not any(w.lower() in o.name.lower() for w in job.get("skip", []))]
    if not meshes:
        print("PROPFAIL", name, "no mesh", [o.name for o in bpy.context.scene.objects]); continue
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.hide_set(False); o.hide_viewport = False; o.select_set(True)
        if o.data.users > 1: o.data = o.data.copy()
        if o.data.shape_keys: o.shape_key_clear()
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name; ob.data.name = name
    for o in list(bpy.context.scene.objects):
        if o is not ob: bpy.data.objects.remove(o, do_unlink=True)
    for m in list(ob.modifiers): ob.modifiers.remove(m)
    me = ob.data

    if "max_x" in job:
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.x > job["max_x"] for v in f.verts)], context="FACES")
        bm.to_mesh(me); bm.free()
    if job.get("yaw"): me.transform(Matrix.Rotation(math.radians(job["yaw"]), 4, "Z"))
    mn, mx = bounds(me)
    size = mx - mn
    scale = job["height"] / size.z if job.get("height") else job["width"] / size.x if job.get("width") else 1.0
    top = job.get("hang", False)
    me.transform(Matrix.Scale(scale, 4) @ Matrix.Translation(-Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mx.z if top else mn.z))))
    size = size * scale

    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    budget = job.get("tris", 2500)
    if tris > budget:
        mod = ob.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = max(0.005, budget / tris)
        bpy.ops.object.modifier_apply(modifier=mod.name)
    me = ob.data
    me.update()

    # models coloured by vertex colours alone (Polyfork): every face gets a texel of a small palette instead
    has_map = any(m and m.node_tree and any(n.type == "TEX_IMAGE" for n in m.node_tree.nodes) for m in me.materials)
    if not has_map and me.color_attributes:
        attr = me.color_attributes[0]
        tints = [plain(m) for m in me.materials] or [(1, 1, 1)]
        srgb = lambda c: 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055
        cells, side = {}, 32
        if not me.uv_layers: me.uv_layers.new(name="UVMap")
        uv = me.uv_layers[0].data
        for p in me.polygons:
            cols = [attr.data[li if attr.domain == "CORNER" else me.loops[li].vertex_index].color for li in p.loop_indices]
            tint = tints[p.material_index]
            key = tuple(round(srgb(max(0, min(1, sum(c[k] for c in cols) / len(cols) * tint[k]))) * 40) for k in range(3))
            if key not in cells and len(cells) >= side * side: key = min(cells, key=lambda o: sum((a - b) ** 2 for a, b in zip(o, key)))
            cell = cells.setdefault(key, len(cells))
            for li in p.loop_indices: uv[li].uv = ((cell % side + 0.5) / side, (cell // side + 0.5) / side)
        img = bpy.data.images.new(name + "_palette", side, side)
        px = [0.0, 0.0, 0.0, 1.0] * (side * side)
        for key, cell in cells.items(): px[cell * 4:cell * 4 + 3] = [k / 40 for k in key]
        img.pixels = px
        mat = bpy.data.materials.new(name); mat.use_nodes = True
        node = mat.node_tree.nodes.new("ShaderNodeTexImage"); node.image = img
        mat.node_tree.links.new(node.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
        me.materials.clear(); me.materials.append(mat)
        for p in me.polygons: p.material_index = 0
        while me.color_attributes: me.color_attributes.remove(me.color_attributes[0])

    # only the base colour is kept, small
    tex = job.get("tex", 128)
    if not any(me.materials):  # some FBX files carry no material at all, only textures lying next to them
        me.materials.clear(); me.materials.append(bpy.data.materials.new(name))
        for p in me.polygons: p.material_index = 0
    done = {}
    for mi, mat in enumerate(me.materials):
        if mat is None: continue
        mat.use_nodes = True
        tree = mat.node_tree
        bsdf = next((n for n in tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is None: continue
        for inp in list(bsdf.inputs):
            if inp.name != "Base Color":
                for link in list(inp.links): tree.links.remove(link)
        link = bsdf.inputs["Base Color"].links[0] if bsdf.inputs["Base Color"].links else None
        node = link.from_node if link else None
        while node is not None and node.type != "TEX_IMAGE":
            node = next((i.links[0].from_node for i in node.inputs if i.links), None)
        if node is None or node.image is None or node.image.size[0] == 0:
            path = side_texture(os.path.dirname(src), mat.name) if src.lower().endswith(".fbx") else None
            if path is None:
                node = next((n for n in tree.nodes if n.type == "TEX_IMAGE" and n.image is not None and "diff" in n.image.name.lower()), None)
                if node is None: continue
            else:
                node = tree.nodes.new("ShaderNodeTexImage"); node.image = bpy.data.images.load(path)
        place = node.inputs["Vector"].links[0].from_node if node.inputs["Vector"].links else None
        if place is not None and place.type == "MAPPING":  # KHR_texture_transform: FBX cannot carry it, put it in the UVs
            (ox, oy, _), (sx, sy, _) = place.inputs["Location"].default_value, place.inputs["Scale"].default_value
            r = place.inputs["Rotation"].default_value[2]
            uv = me.uv_layers[0].data
            for p in me.polygons:
                if p.material_index != mi: continue
                for li in p.loop_indices:
                    u, v = uv[li].uv[0] * sx, uv[li].uv[1] * sy
                    uv[li].uv = (u * math.cos(r) - v * math.sin(r) + ox, u * math.sin(r) + v * math.cos(r) + oy)
            for link in list(node.inputs["Vector"].links): tree.links.remove(link)
        tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        img = node.image
        mat.name = f"{name}_{mi}" if len(me.materials) > 1 else name
        if img.name in done: continue
        w, h = img.size
        if max(w, h) > tex:
            s = tex / max(w, h); img.scale(max(1, int(w * s)), max(1, int(h * s)))
        img.filepath_raw = os.path.join(out_dir, f"{name}_{mi}.png")
        img.file_format = "PNG"
        img.save()
        done[img.name] = True

    # CAD-like models (SimReady) come with dozens of materials: one per picture, and one small palette for all plain colours
    srgb = lambda c: 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055
    flat, first, moved = {}, {}, {}
    for mi, mat in enumerate(me.materials):
        b = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if mat and mat.node_tree else None
        if b is None: continue
        if b.inputs["Base Color"].links and b.inputs["Base Color"].links[0].from_node.type == "TEX_IMAGE":
            img = b.inputs["Base Color"].links[0].from_node.image
            moved[mi] = first.setdefault(img.name, mi)
        else: flat[mi] = tuple(round(srgb(c), 2) for c in plain(mat))
    if len(me.materials) > 1 or flat:
        cells = {c: i for i, c in enumerate(sorted(set(flat.values())))}
        slot = None
        if cells:
            img = bpy.data.images.new(name + "_flat", 8, 8)
            px = [0.0, 0.0, 0.0, 1.0] * 64
            for c, i in cells.items(): px[i % 64 * 4:i % 64 * 4 + 3] = c
            img.pixels = px
            img.filepath_raw = os.path.join(out_dir, name + "_flat.png"); img.file_format = "PNG"; img.save()
            mat = bpy.data.materials.new(name + "_flat"); mat.use_nodes = True
            node = mat.node_tree.nodes.new("ShaderNodeTexImage"); node.image = img
            mat.node_tree.links.new(node.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
            me.materials.append(mat); slot = len(me.materials) - 1
            if not me.uv_layers: me.uv_layers.new(name="UVMap")
        for p in me.polygons:
            if p.material_index in flat:
                i = cells[flat[p.material_index]] % 64
                for li in p.loop_indices: me.uv_layers[0].data[li].uv = ((i % 8 + 0.5) / 8, (i // 8 + 0.5) / 8)
                p.material_index = slot
            else: p.material_index = moved.get(p.material_index, p.material_index)
        used = sorted({p.material_index for p in me.polygons})
        idx = [used.index(p.material_index) for p in me.polygons]
        keep = [me.materials[i] for i in used]
        me.materials.clear()
        for m in keep: me.materials.append(m)
        for p, i in zip(me.polygons, idx): p.material_index = i

    dst = os.path.join(out_dir, name + ".fbx")
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    print("PROP", name, tris, "->", sum(len(p.vertices) - 2 for p in me.polygons), "tris", tuple(round(c, 2) for c in size), "textures", len(done), "materials", len(me.materials))
