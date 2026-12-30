# Models with plain flat colours look like toys next to the rest of the map. This unwraps them afresh and bakes one
# small texture per model: their own colours, contact shadows, blotchy dirt that gathers low down and in corners, and
# worn edges. Objects stay separate (doors keep working).
# usage: blender --background --python grime_bake.py -- <in dir> <out dir> [name,name,...] ; in/<name>/<name>.fbx
# A name may say what it is made of ("pg_piano:wood"): wood gets a grain, stone a rough mottle, cloth a weave, metal chips and rust.
import bpy, math, os, sys
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = args[0], args[1]
names = args[2].split(",") if len(args) > 2 else sorted(os.listdir(SRC))
for name in names:
    name, _, kind = name.partition(":")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{SRC}/{name}/{name}.fbx")
    sc = bpy.context.scene
    obs = [o for o in sc.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM"); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    cs = [v.co for o in obs for v in o.data.vertices]
    lo, hi = [Vector([f(c[k] for c in cs) for k in range(3)]) for f in (min, max)]
    size = max(hi - lo); tall = hi.z - lo.z
    tris = sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons)
    px = 512 if tris > 4000 or len(obs) > 1 else 256
    old = {}
    for o in obs:
        old[o] = next((l.name for l in o.data.uv_layers if l.active_render), None)
        o.data.uv_layers.new(name="Bake"); o.data.uv_layers["Bake"].active = True; o.data.uv_layers["Bake"].active_render = True
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.6 / px, margin_method="FRACTION", area_weight=0.0, correct_aspect=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    img = bpy.data.images.new(name, px, px)

    done = set()
    for o in obs:
        for m in o.data.materials:
            if m is None or m in done: continue
            done.add(m); t = m.node_tree; N, L = t.nodes, t.links
            b = next(n for n in N if n.type == "BSDF_PRINCIPLED")
            def node(kind, **kw):
                n = N.new(kind)
                for k, v in kw.items(): setattr(n, k, v)
                return n
            def math_(op, a, c, clamp=True):
                n = node("ShaderNodeMath", operation=op, use_clamp=clamp)
                for i, v in enumerate((a, c)):
                    if hasattr(v, "links"): L.new(v, n.inputs[i])
                    else: n.inputs[i].default_value = v
                return n.outputs[0]
            def mix(f, a, c):
                n = node("ShaderNodeMix", data_type="RGBA")
                if hasattr(f, "links"): L.new(f, n.inputs[0])
                else: n.inputs[0].default_value = f
                for i, v in ((6, a), (7, c)):
                    if hasattr(v, "links"): L.new(v, n.inputs[i])
                    else: n.inputs[i].default_value = (*v, 1)
                return n.outputs[2]
            inp = b.inputs["Base Color"]
            if inp.links:
                base = inp.links[0].from_socket
                inp.links[0].from_node.interpolation = "Closest"  # palettes: never blend two neighbours
                uv = node("ShaderNodeUVMap", uv_map=old[o]); L.new(uv.outputs[0], inp.links[0].from_node.inputs[0])
            else: base = tuple(inp.default_value[:3])
            geo, obj = node("ShaderNodeNewGeometry"), node("ShaderNodeNewGeometry")
            def noise(scale, detail=4.0):
                n = node("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail
                L.new(geo.outputs["Position"], n.inputs["Vector"]); return n.outputs[0]
            ao = node("ShaderNodeAmbientOcclusion", samples=16); ao.inputs["Distance"].default_value = size * 0.12
            shade = math_("MULTIPLY_ADD", ao.outputs["AO"], 0.62); shade.node.inputs[2].default_value = 0.38
            if kind:
                def rough(scale, detail, a, b, stretch=(1, 1, 1)):
                    v = node("ShaderNodeVectorMath", operation="MULTIPLY"); L.new(geo.outputs["Position"], v.inputs[0]); v.inputs[1].default_value = stretch
                    n = node("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; L.new(v.outputs[0], n.inputs["Vector"])
                    return math_("DIVIDE", math_("SUBTRACT", n.outputs[0], a, False), b - a)
                def times(f, a, k): n = node("ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY"); L.new(f, n.inputs[0]); [L.new(a, n.inputs[6]) if hasattr(a, "links") else setattr(n.inputs[6], "default_value", (*a, 1))]; n.inputs[7].default_value = (k, k * .96, k * .9, 1); return n.outputs[2]
                span = hi - lo; far = max(range(3), key=lambda k: span[k]); along = tuple(.07 if k == far else 1.0 for k in range(3))
                if kind == "wood": base = times(rough(30 / size, 5, .38, .62, along), base, .42); base = times(rough(85 / size, 2, .50, .66, along), base, .60)
                elif kind == "stone": base = times(rough(24 / size, 6, .40, .62), base, .50); base = times(rough(110 / size, 2, .52, .62), base, .62)
                elif kind == "cloth": base = times(rough(12 / size, 3, .40, .68), base, .52); base = times(rough(190 / size, 1, .42, .60), base, .74)
                elif kind == "metal": base = times(rough(7 / size, 4, .42, .70), base, .58); base = mix(rough(30 / size, 6, .60, .65), base, (.115, .045, .018))
            # dirt: blotches + low down + in corners
            sep = node("ShaderNodeSeparateXYZ"); L.new(geo.outputs["Position"], sep.inputs[0])
            low = math_("SUBTRACT", 1.0, math_("DIVIDE", math_("SUBTRACT", sep.outputs[2], lo.z, False), max(0.02, min(tall, size) * 0.45)))
            blot = math_("MULTIPLY", math_("SUBTRACT", noise(4.5 / size), 0.42), 3.0)
            dirt = math_("ADD", math_("MULTIPLY", blot, 0.30), math_("MULTIPLY", low, math_("MULTIPLY", noise(11 / size), 0.75)))
            dirt = math_("ADD", dirt, math_("MULTIPLY", math_("SUBTRACT", 1.0, ao.outputs["AO"]), 0.35))
            col = mix(math_("MULTIPLY", dirt, 0.75), base, (0.055, 0.040, 0.024))
            # faded and slightly yellowed all over, so the colours sit together
            col = mix(0.14, col, (0.20, 0.17, 0.11))
            # worn edges: where a rounded normal differs from the real one
            bev = node("ShaderNodeBevel", samples=8); bev.inputs["Radius"].default_value = size * 0.007
            dot = node("ShaderNodeVectorMath", operation="DOT_PRODUCT"); L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
            edge = math_("MULTIPLY", math_("SUBTRACT", 0.97, dot.outputs["Value"]), 4.0)
            edge = math_("MULTIPLY", math_("MULTIPLY", edge, math_("MULTIPLY", math_("SUBTRACT", noise(16 / size), 0.45), 6.0)), math_("MULTIPLY", ao.outputs["AO"], 0.45))
            col = mix(edge, col, (0.42, 0.39, 0.34))
            col = mix(shade, (0.0, 0.0, 0.0), col)
            em = node("ShaderNodeEmission"); L.new(col, em.inputs[0])
            L.new(em.outputs[0], next(n for n in N if n.type == "OUTPUT_MATERIAL").inputs[0])
            tex = node("ShaderNodeTexImage", image=img); uv2 = node("ShaderNodeUVMap", uv_map="Bake"); L.new(uv2.outputs[0], tex.inputs[0]); N.active = tex
    # doors stand apart while baking, or what is behind them would be black
    away = {o: Vector((0, -3.0 * i * size, 0)) for i, o in enumerate(sorted(obs, key=lambda o: "door" in o.name.lower()))}
    for o, d in away.items(): o.location = d
    sc.render.engine = "CYCLES"; sc.cycles.samples = 12; sc.cycles.device = "CPU"; sc.render.threads_mode = "FIXED"; sc.render.threads = 4
    sc.render.bake.margin = 3; sc.render.bake.use_clear = True
    bpy.ops.object.bake(type="EMIT")
    for o in away: o.location = (0, 0, 0)
    os.makedirs(f"{OUT}/{name}", exist_ok=True)
    img.filepath_raw = f"{OUT}/{name}/{name}.png"; img.file_format = "PNG"; img.save()
    mat = bpy.data.materials.new(name); mat.use_nodes = True
    n = mat.node_tree.nodes.new("ShaderNodeTexImage"); n.image = img
    mat.node_tree.links.new(n.outputs[0], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    for o in obs:
        o.data.materials.clear(); o.data.materials.append(mat)
        for p in o.data.polygons: p.material_index = 0
        for l in [l.name for l in o.data.uv_layers if l.name != "Bake"]: o.data.uv_layers.remove(o.data.uv_layers[l])
        o.data.uv_layers[0].name = "UVMap"
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/{name}/{name}.fbx", use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    print("BAKED", name, tris, px)
