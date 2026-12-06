# Cuts the doors, drawers, lids and flaps out of a single-mesh furniture or appliance prop (one converted by
# cc0_to_prop.py / make_appliances.py) so the game can open them the R.E.P.O. way (OpenableRig.cs), and hollows the
# space behind them so things can be stored inside and players can hide in the big ones.
# usage: blender --background --python tools/blender/split_openables.py -- tools/blender/openables.json [model ...]
# jobs.json: [{"src": fbx (relative to the repo), "out": fbx? (default <src>_open.fbx), "parts": [...], "cavities": [...]?}]
#   Fractions are of the model's bounding box seen from the front: x 0 = left, z 0 = floor, y 0 = front, 1 = back.
#   (The props face Unity +Z, which is Blender -Y here.)
#   part: {"node": name, "x": [a, b], "z": [a, b]}
#     node starts with "door" (hinged at a side), "drawer" (slides out), "lid" (hinged at the back, lifts up) or
#     "flap" (hinged at the bottom, drops forward). Doors and drawers take what lies in the front slab of their
#     window (the panel and the knobs on it); a lid takes everything above z[0] (inside x / "y" if given).
#     "ellipse": true  - the window is the ellipse inside x / z (round doors)
#     "proud": true    - only what stands proud of the panel (a porthole ring on a flat front)
#     "slab": metres   - how deep behind the panel's front it still takes (default 0.06: carved panels sit back in their frame)
#     "plane": "front" - measure from the frontmost face in the window (glass doors: the panel is mostly frame)
#     "ymax": f        - take everything in the window in front of this depth (doors the model left ajar)
#     "ymin": f        - nothing in front of this depth belongs to it (a booth's porch step)
#     "straighten": false - leave it as modelled (louvres and the like fool the ajar-door check)
#     "hinge": "left" | "right" - doors: the side its hinges are on, seen from the front (opposite the handle).
#                      The node is written as "<node>_hingeL" / "<node>_hingeR" and OpenableRig hangs it there
#                      (without it a door hinges on the edge away from the model's middle). A door the model left
#                      ajar is shut about that edge, its angle read from the slab's own long axis (louvres or a
#                      handle cannot fool that), even with "straighten": false.
#     "cavity": false  - no hollow of its own behind it (an explicit cavity covers it, or nothing should)
#     "depth": f       - drawers: how far back their tray and slot go (fraction of the depth, default 0.85)
#   cavity: {"x": [a, b], "z": [a, b], "y": [front, back]?}: emptied and lined (interior faces looking inwards).
#     Without "y" it runs from just behind the panels in front of it to 0.96. A lid's cavity is open at the top.
# Everything that moves is given a back (solidified), so an open door is not see-through from behind.
import bpy, bmesh, json, sys
from mathutils import Vector

import os
args = sys.argv[sys.argv.index("--") + 1:]
jobs = json.load(open(args[0], encoding="utf8"))
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
only = set(args[1:])          # optional: just these models (file names without .fbx)
for job in jobs:
    job["src"] = job["src"] if os.path.isabs(job["src"]) else os.path.join(ROOT, job["src"])
    job.setdefault("out", job["src"][:-4] + "_open.fbx")
jobs = [j for j in jobs if not only or os.path.basename(j["src"])[:-4] in only]

LINER = (0.16, 0.13, 0.1)   # inside of a cabinet: dark, so the eye reads depth


def interior_material():
    m = bpy.data.materials.get("Interior") or bpy.data.materials.new("Interior")
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    if b: b.inputs["Base Color"].default_value = (*LINER, 1.0)
    m.diffuse_color = (*LINER, 1.0)
    return m


def bounds(ob):
    cs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    return Vector([min(c[i] for c in cs) for i in range(3)]), Vector([max(c[i] for c in cs) for i in range(3)])


class Frame:
    """Fractions of the front view -> Blender coordinates (front = -Y)."""
    def __init__(self, mn, mx): self.mn, self.mx = mn, mx
    def x(self, f): return self.mn.x + (self.mx.x - self.mn.x) * f
    def z(self, f): return self.mn.z + (self.mx.z - self.mn.z) * f
    def y(self, f): return self.mn.y + (self.mx.y - self.mn.y) * f


def centroid(f): return f.calc_center_median()


def in_window(c, fr, part, pad=0.0):
    x0, x1 = fr.x(part["x"][0]), fr.x(part["x"][1])
    z0, z1 = fr.z(part["z"][0]), fr.z(part["z"][1])
    if part.get("ellipse"):
        cx, cz, rx, rz = (x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0) / 2 + pad, (z1 - z0) / 2 + pad
        return ((c.x - cx) / rx) ** 2 + ((c.z - cz) / rz) ** 2 <= 1.0
    return x0 - pad <= c.x <= x1 + pad and z0 - pad <= c.z <= z1 + pad


def panel_plane(bm, fr, part):
    """y of the panel's face inside the window: the frontmost spread of front-facing surface (within 4 cm in
    depth, so a slightly ajar door still counts as one) that covers a good part of the window. The back wall
    seen through glass or gaps can be bigger than a carved panel's flat face, so the biggest is not the one."""
    faces = []
    for f in bm.faces:
        if f.normal.y > -0.7: continue
        c = centroid(f)
        if in_window(c, fr, part) and c.y >= fr.y(part.get("ymin", 0.0)): faces.append((c.y, f.calc_area()))
    if not faces: return fr.mn.y
    faces.sort()
    area = (fr.x(part["x"][1]) - fr.x(part["x"][0])) * (fr.z(part["z"][1]) - fr.z(part["z"][0]))
    j = 0; acc = 0.0
    for i, (y, a) in enumerate(faces):
        acc += a
        while faces[j][0] < y - 0.04: acc -= faces[j][1]; j += 1
        if acc >= 0.15 * area: return faces[j][0]
    return max(faces, key=lambda t: t[1])[0]


def straighten_about(part, hinge):
    """Shut an ajar door about the given edge ("left" / "right" seen from the front: Blender -X / +X): the slab's
    long axis in plan (the principal axis of its vertices) is turned back onto X."""
    import math
    from mathutils import Matrix
    me = part.data
    pts = [v.co for v in me.vertices]
    mx = sum(p.x for p in pts) / len(pts); my = sum(p.y for p in pts) / len(pts)
    sxx = sum((p.x - mx) ** 2 for p in pts); syy = sum((p.y - my) ** 2 for p in pts)
    sxy = sum((p.x - mx) * (p.y - my) for p in pts)
    yaw = 0.5 * math.atan2(2 * sxy, sxx - syy)   # the long axis' angle from +X
    xs = [p.x for p in pts]
    edge = max(xs) if hinge == "right" else min(xs)
    near = [p.y for p in pts if abs(p.x - edge) < 0.03]
    pivot = Vector((edge, sum(near) / len(near), 0))
    if abs(yaw) >= math.radians(4):   # (a shut door's knobs tip the axis a degree or two: leave those)
        me.transform(Matrix.Translation(pivot) @ Matrix.Rotation(-yaw, 4, "Z") @ Matrix.Translation(-pivot))
        # the open door's window also caught bits of the frame inside the opening: shut, they would stand out
        # behind the door into the hollow (and swing with it) - drop them
        bm = bmesh.new(); bm.from_mesh(me)
        stray = [f for f in bm.faces if any(v.co.y > pivot.y + 0.04 for v in f.verts)]
        bmesh.ops.delete(bm, geom=stray, context="FACES")
        bm.to_mesh(me); bm.free()
        if stray: print("STRAIGHTEN", part.name, "dropped", len(stray), "frame faces behind it")
    print("STRAIGHTEN", part.name, round(math.degrees(yaw), 1), "deg about the", hinge, "edge")


def straighten(part, fr):
    """Some models leave a door ajar: turn it shut about its hinge edge, so the game's rest pose is closed."""
    import math
    from mathutils import Matrix
    me = part.data
    nx = ny = 0.0
    for f in me.polygons:
        if f.normal.y < -0.5 and abs(f.normal.z) < 0.3:
            nx += f.normal.x * f.area; ny += f.normal.y * f.area
    if ny == 0.0: return
    yaw = math.atan2(nx, -ny)            # 0 when it faces straight out
    if abs(yaw) < math.radians(2): return
    # the hinge: the outer vertical edge (doors in pairs hinge at the cabinet's sides); a lone centred door
    # hinges on the edge nearer the front (its free edge was swung out or in from there)
    xs = [v.co.x for v in me.vertices]
    ends = []
    for edge in (min(xs), max(xs)):
        near = [v.co.y for v in me.vertices if abs(v.co.x - edge) < 0.02]
        ends.append((sum(near) / len(near) if near else 0.0, edge))
    middle = (fr.mn.x + fr.mx.x) / 2
    offset = (min(xs) + max(xs)) / 2 - middle
    if abs(offset) < 0.05 * (fr.mx.x - fr.mn.x): y, edge = min(ends)
    else: y, edge = ends[0] if offset < 0 else ends[1]
    pivot = Vector((edge, y, 0))
    me.transform(Matrix.Translation(pivot) @ Matrix.Rotation(-yaw, 4, "Z") @ Matrix.Translation(-pivot))
    print("STRAIGHTEN", part.name, round(math.degrees(yaw), 1), "deg")


def kind(node):
    for k in ("door", "drawer", "lid", "flap"):
        if node.lower().startswith(k): return k
    raise ValueError(node)


def bisect(bm, co, no):
    geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
    bmesh.ops.bisect_plane(bm, geom=geom, dist=0.0005, plane_co=co, plane_no=no)


def quad(bm, a, b, c, d, mat, uv_layer):
    vs = [bm.verts.new(p) for p in (a, b, c, d)]
    f = bm.faces.new(vs)
    f.material_index = mat
    for loop, uv in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uv_layer].uv = uv
    return f


def box_inward(bm, lo, hi, mat, uvl, open_front=True, open_top=False):
    """Faces of the box lo..hi looking inwards (front = low y). (Counter-clockwise seen from inside.)"""
    x0, y0, z0 = lo; x1, y1, z1 = hi
    V = Vector
    quad(bm, V((x0, y1, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x0, y1, z1)), mat, uvl)          # back, faces -y
    quad(bm, V((x0, y0, z0)), V((x0, y1, z0)), V((x0, y1, z1)), V((x0, y0, z1)), mat, uvl)          # left, faces +x
    quad(bm, V((x1, y0, z0)), V((x1, y0, z1)), V((x1, y1, z1)), V((x1, y1, z0)), mat, uvl)          # right, faces -x
    quad(bm, V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y1, z0)), V((x0, y1, z0)), mat, uvl)          # floor, faces +z
    if not open_top:
        quad(bm, V((x0, y0, z1)), V((x0, y1, z1)), V((x1, y1, z1)), V((x1, y0, z1)), mat, uvl)      # ceiling, faces -z
    if not open_front:
        quad(bm, V((x0, y0, z0)), V((x0, y0, z1)), V((x1, y0, z1)), V((x1, y0, z0)), mat, uvl)


def box_both(bm, lo, hi, mat, uvl, open_top=True):
    """A thin-walled tray (drawers): every wall drawn on both sides."""
    x0, y0, z0 = lo; x1, y1, z1 = hi
    V = Vector
    walls = [
        (V((x0, y1, z0)), V((x0, y1, z1)), V((x1, y1, z1)), V((x1, y1, z0))),
        (V((x0, y0, z0)), V((x0, y0, z1)), V((x0, y1, z1)), V((x0, y1, z0))),
        (V((x1, y0, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x1, y0, z1))),
        (V((x0, y0, z0)), V((x0, y1, z0)), V((x1, y1, z0)), V((x1, y0, z0))),
    ]
    for a, b, c, d in walls:
        quad(bm, a, b, c, d, mat, uvl)
        quad(bm, d, c, b, a, mat, uvl)


def ring(bm, outer, inner, y, mat, uvl, normal_front=True):
    """Front-facing frame between two rectangles (x0, z0, x1, z1) at depth y."""
    (ox0, oz0, ox1, oz1), (ix0, iz0, ix1, iz1) = outer, inner
    V = Vector
    pieces = [((ox0, oz0), (ox1, iz0)), ((ox0, iz1), (ox1, oz1)), ((ox0, iz0), (ix0, iz1)), ((ix1, iz0), (ox1, iz1))]
    for (ax, az), (bx, bz) in pieces:
        if bx - ax < 0.002 or bz - az < 0.002: continue
        if normal_front: quad(bm, V((ax, y, az)), V((bx, y, az)), V((bx, y, bz)), V((ax, y, bz)), mat, uvl)
        else: quad(bm, V((ax, y, az)), V((ax, y, bz)), V((bx, y, bz)), V((bx, y, az)), mat, uvl)


def ring_top(bm, outer, inner, z, mat, uvl):
    """Upward-facing rim between two rectangles (x0, y0, x1, y1) at height z (the top edge of a chest's walls)."""
    (ox0, oy0, ox1, oy1), (ix0, iy0, ix1, iy1) = outer, inner
    V = Vector
    pieces = [((ox0, oy0), (ox1, iy0)), ((ox0, iy1), (ox1, oy1)), ((ox0, iy0), (ix0, iy1)), ((ix1, iy0), (ox1, iy1))]
    for (ax, ay), (bx, by) in pieces:
        if bx - ax < 0.002 or by - ay < 0.002: continue
        quad(bm, V((ax, ay, z)), V((bx, ay, z)), V((bx, by, z)), V((ax, by, z)), mat, uvl)


for job in jobs:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=job["src"])
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    for o in list(bpy.context.scene.objects):
        if o is not ob: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    base = ob.name
    me = ob.data
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    imat = interior_material()
    me.materials.append(imat)
    IM = len(me.materials) - 1
    mn, mx = bounds(ob)
    fr = Frame(mn, mx)
    parts, cavities = job["parts"], job.get("cavities", [])

    # 1. cut the mesh along every window edge, so no face straddles a door's outline
    bm = bmesh.new(); bm.from_mesh(me)
    for p in parts:
        k = kind(p["node"])
        if k == "lid":
            bisect(bm, Vector((0, 0, fr.z(p["z"][0]))), Vector((0, 0, 1)))
            for fx in p.get("x", []): bisect(bm, Vector((fr.x(fx), 0, 0)), Vector((1, 0, 0)))
            continue
        if p.get("ellipse") or p.get("proud"): continue
        for fx in p["x"]: bisect(bm, Vector((fr.x(fx), 0, 0)), Vector((1, 0, 0)))
        for fz in p["z"]: bisect(bm, Vector((0, 0, fr.z(fz))), Vector((0, 0, 1)))
    bm.to_mesh(me); bm.free()

    # 2. where each panel's face is (measured before anything moves)
    bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
    planes = {}
    for p in parts:
        if kind(p["node"]) == "lid": continue
        if p.get("plane") == "front":
            ys = [centroid(f).y for f in bm.faces if in_window(centroid(f), fr, p)]
            planes[p["node"]] = min(ys) if ys else fr.mn.y
        else: planes[p["node"]] = panel_plane(bm, fr, p)
    bm.free()

    def selects(p, c):
        k = kind(p["node"])
        if k == "lid":
            if c.z < fr.z(p["z"][0]) - 0.0005: return False
            if "x" in p and not (fr.x(p["x"][0]) <= c.x <= fr.x(p["x"][1])): return False
            if "y" in p and not (fr.y(p["y"][0]) <= c.y <= fr.y(p["y"][1])): return False
            return True
        if not in_window(c, fr, p): return False
        plane = planes[p["node"]]
        if p.get("proud"): return c.y < plane - 0.003
        if "ymax" in p: return c.y <= fr.y(p["ymax"])
        return c.y <= plane + p.get("slab", 0.06)

    def selects_face(p, f):
        """Every corner inside: a long face that only starts in the window (a shelf running back) stays."""
        if not selects(p, centroid(f)): return False
        if kind(p["node"]) == "lid": return True
        plane = planes[p["node"]]
        limit = fr.y(p["ymax"]) if "ymax" in p else plane + (-0.003 if p.get("proud") else p.get("slab", 0.06)) + 0.002
        floor = fr.y(p.get("ymin", 0.0)) - 0.002
        return all(floor <= v.co.y <= limit and in_window(v.co, fr, p, pad=0.003) for v in f.verts)

    # 3. separate each part into its own object
    made = []
    for p in parts:
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True); bpy.context.view_layer.objects.active = ob
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="DESELECT")   # (an import leaves every vertex selected)
        bm = bmesh.from_edit_mesh(me)
        n = 0
        for f in bm.faces:
            if selects_face(p, f): f.select_set(True); n += 1
        bm.select_flush_mode()
        bmesh.update_edit_mesh(me)
        if n == 0:
            bpy.ops.object.mode_set(mode="OBJECT")
            print("SPLITWARN", base, p["node"], "nothing in its window"); continue
        bpy.ops.mesh.separate(type="SELECTED")
        bpy.ops.object.mode_set(mode="OBJECT")
        new = [o for o in bpy.context.selected_objects if o is not ob][0]
        name = p["node"] + {"left": "_hingeL", "right": "_hingeR"}.get(p.get("hinge"), "")
        new.name = name; new.data.name = name
        if kind(p["node"]) == "door" and p.get("hinge"): straighten_about(new, p["hinge"])
        elif kind(p["node"]) == "door" and p.get("straighten", True): straighten(new, fr)
        made.append((p, new, n))

    # 4. hollow: explicit cavities, then one behind every part that has none
    bm = bmesh.new(); bm.from_mesh(me)
    uvl = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    boxes = []
    for cav in cavities:
        x0, x1 = fr.x(cav["x"][0]), fr.x(cav["x"][1])
        z0, z1 = fr.z(cav["z"][0]), fr.z(cav["z"][1])
        over = [p for p in parts if kind(p["node"]) != "lid" and not (fr.x(p["x"][1]) < x0 or fr.x(p["x"][0]) > x1 or fr.z(p["z"][1]) < z0 or fr.z(p["z"][0]) > z1)]
        lid = [p for p in parts if kind(p["node"]) == "lid"]
        if "y" in cav: y0, y1 = fr.y(cav["y"][0]), fr.y(cav["y"][1])
        else:
            y0 = (max(planes[p["node"]] for p in over) + 0.025) if over else fr.y(0.04)
            y1 = fr.y(0.96)
        open_top = bool(lid) and not over
        boxes.append(((x0, y0, z0), (x1, y1, z1), over, open_top))
    for p in parts:
        k = kind(p["node"])
        if k == "lid" or p.get("proud") or p.get("cavity", True) is False: continue
        x0, x1 = fr.x(p["x"][0]) + 0.006, fr.x(p["x"][1]) - 0.006
        z0, z1 = fr.z(p["z"][0]) + 0.006, fr.z(p["z"][1]) - 0.006
        y0 = planes[p["node"]] + 0.025
        y1 = fr.y(p.get("depth", 0.85) + 0.05) if k == "drawer" else fr.y(0.96)
        boxes.append(((x0, y0, z0), (x1, y1, z1), [p], False))
    # empty them (whatever the model had in there), then line them
    doomed = []
    for f in bm.faces:
        c = centroid(f)
        for lo, hi, _, _ in boxes:
            if lo[0] + 0.002 < c.x < hi[0] - 0.002 and lo[1] + 0.002 < c.y < hi[1] - 0.002 and lo[2] + 0.002 < c.z < hi[2] - 0.002:
                doomed.append(f); break
    bmesh.ops.delete(bm, geom=doomed, context="FACES")
    for lo, hi, over, open_top in boxes:
        box_inward(bm, lo, hi, IM, uvl, open_front=True, open_top=open_top)
        if over:
            # the frame between the panels' window and the hollow, just behind the panels
            ox0 = min(fr.x(p["x"][0]) for p in over); ox1 = max(fr.x(p["x"][1]) for p in over)
            oz0 = min(fr.z(p["z"][0]) for p in over); oz1 = max(fr.z(p["z"][1]) for p in over)
            ring(bm, (ox0, oz0, ox1, oz1), (lo[0], lo[2], hi[0], hi[2]), lo[1], IM, uvl)
        elif open_top:
            ring_top(bm, (fr.mn.x + 0.004, fr.mn.y + 0.004, fr.mx.x - 0.004, fr.mx.y - 0.004), (lo[0], lo[1], hi[0], hi[1]), hi[2], IM, uvl)
    bm.normal_update()
    bm.to_mesh(me); bm.free()

    # 5. give the moving parts a back, and drawers a tray
    for p, part_ob, n in made:
        k = kind(p["node"])
        part_ob.data.materials.clear()
        for m in me.materials: part_ob.data.materials.append(m)
        if k == "drawer":
            pm = part_ob.data
            pbm = bmesh.new(); pbm.from_mesh(pm)
            puv = pbm.loops.layers.uv.active or pbm.loops.layers.uv.new("UVMap")
            x0, x1 = fr.x(p["x"][0]) + 0.02, fr.x(p["x"][1]) - 0.02
            z0 = fr.z(p["z"][0]) + 0.012
            z1 = z0 + (fr.z(p["z"][1]) - fr.z(p["z"][0])) * 0.7
            y0 = planes[p["node"]] + 0.02
            y1 = fr.y(p.get("depth", 0.85))
            box_both(pbm, (x0, y0, z0), (x1, y1, z1), IM, puv)
            pbm.to_mesh(pm); pbm.free()
        # its back: a flipped copy of the panel set a few mm inwards (a Solidify modifier throws metre-long spikes
        # off the decimated meshes' degenerate faces)
        inward = Vector((0, 0, -0.004)) if k == "lid" else Vector((0, 0.004, 0))
        pm = part_ob.data
        pbm = bmesh.new(); pbm.from_mesh(pm)
        faces = list(pbm.faces)
        dup = bmesh.ops.duplicate(pbm, geom=faces)
        new_faces = [g for g in dup["geom"] if isinstance(g, bmesh.types.BMFace)]
        new_verts = [g for g in dup["geom"] if isinstance(g, bmesh.types.BMVert)]
        bmesh.ops.reverse_faces(pbm, faces=new_faces)
        for v in new_verts: v.co += inward
        pbm.to_mesh(pm); pbm.free()
        print("SPLIT", base, p["node"], n, "faces")

    # 6. write it next to its source
    bpy.ops.object.select_all(action="DESELECT")
    ob.name = "Carcass"; ob.data.name = "Carcass"   # (never "..._body": a model called "..._drawer_..." would read as a drawer)
    ob.select_set(True)
    for _, o, _ in made: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=job["out"], use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    print("SPLITDONE", job["out"], len(made), "parts", len(boxes), "hollows")
