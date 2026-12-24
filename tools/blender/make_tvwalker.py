# TV walker v2 (2026-12-24): two matching legs that stand under the set, joints where the joints are, and every
# clip made with foot placement (inverse kinematics), so soles stay on the floor and strides really alternate.
#   blender --background --python tools/blender/make_tvwalker.py -- <old TvWalker.fbx> <albedo.png> <out.fbx>
# Reads the first model (Tripo), keeps its cabinet and its good right leg, throws the crooked left one away.
# Front is -Y, up +Z, feet at z = 0. Rotations: pitch + leans forward, roll + tips to its left, yaw + turns left.
import bpy, bmesh, math, sys, os
import numpy as np
from mathutils import Vector, Matrix, Quaternion

SRC, TEX, OUT = sys.argv[sys.argv.index("--") + 1:][:3]
LIFT = 0.12                      # the cabinet goes up this much: room for real knees
HALF = 0.24                      # each leg this far from the middle
LEG_Y = 0.07                     # ankles under the set's weight
ANKLE, KNEE, HIP = 0.12, 0.53, 0.82
BALL = -0.17                     # the ball of the foot, in front of the ankle
rad = math.radians

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
bpy.ops.import_scene.fbx(filepath=SRC)
source = next(o for o in bpy.data.objects if o.type == "MESH")
image = bpy.data.images.load(TEX)
W, H = image.size
pixels = np.array(image.pixels).reshape(H, W, -1)[:, :, :3]
whole = bmesh.new()
whole.from_mesh(source.data)
bmesh.ops.remove_doubles(whole, verts=whole.verts, dist=1e-5)
whole.verts.layers.deform.remove(whole.verts.layers.deform.active)     # (the old skinning)
whole.faces.ensure_lookup_table()
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)


# ---------- taking the old model apart ----------
def seg(p, a, b):
    ab = b - a
    return (a + ab * max(0, min(1, (p - a).dot(ab) / ab.length_squared)) - p).length


def grow(axis, radius, top, start):
    ok = {f for f in whole.faces if (c := f.calc_center_median()).z < top and min(seg(c, axis[i], axis[i + 1]) for i in range(3)) < radius}
    first = min(ok, key=lambda f: (f.calc_center_median() - start).length)
    out, stack = {first}, [first]
    while stack:
        for e in stack.pop().edges:
            for g in e.link_faces:
                if g in ok and g not in out:
                    out.add(g); stack.append(g)
    return out


V = Vector
right = grow([V((-.31, -.10, .66)), V((-.31, -.25, .40)), V((-.33, -.42, .13)), V((-.33, -.70, .17))], .17, .60, V((-.33, -.42, .2)))
left = grow([V((.25, .10, .62)), V((.17, .38, .38)), V((.12, .62, .17)), V((.17, .38, .03))], .20, .545, V((.12, .6, .2)))


def only(faces):
    keep = {f.index for f in faces}
    b = whole.copy()
    bmesh.ops.delete(b, geom=[f for f in b.faces if f.index not in keep], context="FACES")
    return b


leg = only(right)
cab = only(set(whole.faces) - right - left)
uv = cab.loops.layers.uv.active


def mean_uv(f): return sum((l[uv].uv for l in f.loops), V((0, 0))) / len(f.loops)


def colour(f):
    u = mean_uv(f)
    return pixels[int(u.y * (H - 1)) % H, int(u.x * (W - 1)) % W]


def stub(f):
    c = f.calc_center_median()
    if c.z > .70: return False
    q = colour(f)
    skin = q[0] > .2 and q[0] > q[2] * 1.25
    return (math.hypot(c.x + .32, (c.y + .10) * .8) < .19 or math.hypot(c.x - .21, c.y - .22) < .2) and (skin or abs(f.normal.z) < .6)


bmesh.ops.delete(cab, geom=[f for f in cab.faces if stub(f)], context="FACES")
seen, parts = set(), []
for f in cab.faces:
    if f in seen: continue
    part, stack = [f], [f]
    seen.add(f)
    while stack:
        for e in stack.pop().edges:
            for g in e.link_faces:
                if g not in seen: seen.add(g); stack.append(g); part.append(g)
    parts.append(part)
for part in sorted(parts, key=len)[:-1]: bmesh.ops.delete(cab, geom=part, context="FACES")
bmesh.ops.delete(cab, geom=[v for v in cab.verts if not v.link_faces], context="VERTS")
dark = mean_uv(max((f for f in cab.faces if f.calc_center_median().z < .6 and f.normal.z < -.9), key=lambda f: f.calc_area()))

# the holes the legs left in its floor, and the crumpled bits round them: cut clean, closed flat
worn = [f for f in cab.faces if (c := f.calc_center_median()).z < .68 and f.normal.y > -.6
        and (math.hypot(c.x + .32, c.y + .06) < .23 or math.hypot(c.x - .19, c.y - .27) < .27)]
bmesh.ops.delete(cab, geom=worn, context="FACES")
bmesh.ops.delete(cab, geom=[v for v in cab.verts if not v.link_faces], context="VERTS")
new = bmesh.ops.triangle_fill(cab, use_beauty=True, use_dissolve=False, edges=[e for e in cab.edges if e.is_boundary])["geom"]
for f in new:
    if isinstance(f, bmesh.types.BMFace):
        for l in f.loops: l[uv].uv = dark
bmesh.ops.recalc_face_normals(cab, faces=cab.faces)

# the glass: its own material (the picture is a texture now, not paint), laid out 0..1 over the pane
pane = [f for f in cab.faces if (c := f.calc_center_median()) and -.56 < c.x < .315 and .80 < c.z < 1.37 and f.normal.y < -.35
        and (q := colour(f)).min() > .17 and q.max() - q.min() < .075]
start = min(pane, key=lambda f: (f.calc_center_median() - V((-.1, -.35, 1.08))).length)
glass, stack, ok = {start}, [start], set(pane)
while stack:
    for e in stack.pop().edges:
        for g in e.link_faces:
            if g in ok and g not in glass: glass.add(g); stack.append(g)
for _ in range(4):              # the odd dark pixel in the pane, and its corners in the frame's painted shadow
    for f in cab.faces:
        c = f.calc_center_median()
        if f in glass or f.normal.y > -.35 or not (-.53 < c.x < .30 and .82 < c.z < 1.345): continue
        touching = sum(any(g in glass for g in e.link_faces if g is not f) for e in f.edges)
        flat = any(g in glass and g.normal.angle(f.normal) < rad(16) for e in f.edges for g in e.link_faces)
        if touching >= 2 or (touching and flat): glass.add(f)
xs = [v.co.x for f in glass for v in f.verts]; zs = [v.co.z for f in glass for v in f.verts]
x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)
print("GLASS", len(glass), [round(v, 3) for v in (x0, x1, z0, z1)], "open", sum(e.is_boundary for e in cab.edges))
for f in glass:
    f.material_index = 1
    for l in f.loops: l[uv].uv = ((l.vert.co.x - x0) / (x1 - x0), (l.vert.co.z - z0) / (z1 - z0))
for f in cab.faces:
    if f not in glass: f.material_index = 0
for v in cab.verts: v.co.z += LIFT

# the leg, stood up straight: shin upright, sole flat, ankle at the origin
at = V((-.33, -.43, .15))
leg.transform(Matrix.Translation(at) @ Matrix.Rotation(rad(27.5), 4, "X") @ Matrix.Translation(-at))
low = min(v.co.z for v in leg.verts)
leg.transform(Matrix.Translation(V((-at.x, -at.y, -low))))
CUT = .50
bmesh.ops.bisect_plane(leg, geom=leg.verts[:] + leg.edges[:] + leg.faces[:], plane_co=(0, 0, CUT), plane_no=(0, 0, 1), clear_outer=True)
# the thigh the first model never had: the calf mirrored upwards (its skin runs on without a seam), fuller towards the hip
calf = leg.copy()
bmesh.ops.bisect_plane(calf, geom=calf.verts[:] + calf.edges[:] + calf.faces[:], plane_co=(0, 0, .29), plane_no=(0, 0, -1), clear_outer=True)
for v in calf.verts:
    up = CUT - v.co.z
    full = 1 + .22 * min(1, up / .2)
    v.co = V(((v.co.x - .01) * full + .01, (v.co.y - .05) * full + .05, CUT + up * 1.75))
for v in calf.verts:            # rounded off at the hip, so nothing shows when a thigh swings out from under the set
    over = max(0, (v.co.z - (HIP - .06)) / .12)
    round_off = math.sqrt(max(.0, 1 - min(1, over) ** 2))
    v.co = V((v.co.x * round_off + .01 * (1 - round_off), .04 + (v.co.y - .04) * round_off, min(v.co.z, HIP + .06)))
bmesh.ops.reverse_faces(calf, faces=calf.faces)
tmp = bpy.data.meshes.new("calf"); calf.to_mesh(tmp); leg.from_mesh(tmp)
bmesh.ops.remove_doubles(leg, verts=leg.verts, dist=.002)
skin = leg.loops.layers.uv.active
top = [e for e in leg.edges if e.is_boundary and e.verts[0].co.z > HIP]
if top:
    for f in bmesh.ops.triangle_fill(leg, use_beauty=True, edges=top)["geom"]:
        if isinstance(f, bmesh.types.BMFace):
            for l in f.loops: l[skin].uv = next(o[skin].uv for o in l.vert.link_loops if o.face is not f)
print("LEG open", sum(e.is_boundary for e in leg.edges))
# knee: a little cap over the joint
for v in leg.verts:
    if v.co.y < .05: v.co.y -= .022 * math.exp(-((v.co.z - KNEE) / .05) ** 2)

mesh = bpy.data.meshes.new("TvWalker")
body = bmesh.new()
part = body.verts.layers.int.new("part")     # 0 cabinet, 1 left leg, 2 right leg
tmp = bpy.data.meshes.new("cab"); cab.to_mesh(tmp); body.from_mesh(tmp)
for side in (1, 2):
    b = leg.copy()
    if side == 1:
        b.transform(Matrix.Scale(-1, 4, (1, 0, 0)))
        bmesh.ops.reverse_faces(b, faces=b.faces)
    b.transform(Matrix.Translation(V((HALF if side == 1 else -HALF, LEG_Y, 0))))
    tmp = bpy.data.meshes.new("leg"); b.to_mesh(tmp)
    count = len(body.verts)
    body.from_mesh(tmp)
    body.verts.ensure_lookup_table()
    for i in range(count, len(body.verts)): body.verts[i][part] = side
for f in body.faces: f.smooth = True
body.to_mesh(mesh)
which = [d.value for d in mesh.attributes["part"].data]
mesh.attributes.remove(mesh.attributes["part"])
for n in ("Set", "Screen"): mesh.materials.append(bpy.data.materials.new(n))
model = bpy.data.objects.new("TvWalker", mesh)
scene.collection.objects.link(model)
mesh.set_sharp_from_angle(angle=rad(38))

# ---------- bones ----------
data = bpy.data.armatures.new("TvWalker_Rig")
arm = bpy.data.objects.new("TvWalker_Rig", data)
scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
PIVOT = V((0, .09, .98 + LIFT))
SPEC = [("Root", (0, 0, 0), (0, 0, .4), None), ("Body", PIVOT, PIVOT + V((0, 0, .3)), "Root"),
        ("AntennaL", (.07, .115, 1.49 + LIFT), (.36, .115, 1.86 + LIFT), "Body"), ("AntennaR", (-.07, .115, 1.49 + LIFT), (-.32, .115, 1.86 + LIFT), "Body")]
for s, x in (("L", HALF), ("R", -HALF)):
    SPEC += [("Thigh" + s, (x, LEG_Y + .03, HIP), (x, LEG_Y + .01, KNEE), "Body"), ("Shin" + s, (x, LEG_Y + .01, KNEE), (x, LEG_Y, ANKLE), "Thigh" + s),
             ("Foot" + s, (x, LEG_Y, ANKLE), (x, LEG_Y + BALL, .035), "Shin" + s), ("Toe" + s, (x, LEG_Y + BALL, .035), (x, LEG_Y + BALL - .13, .035), "Foot" + s)]
for name, head, tail, parent in SPEC:
    b = data.edit_bones.new(name)
    b.head, b.tail, b.roll = V(head), V(tail), 0
    if parent: b.parent = data.edit_bones[parent]
bpy.ops.object.mode_set(mode="OBJECT")
for name, *_ in SPEC: model.vertex_groups.new(name=name)


def step(a, b, x):
    t = max(0, min(1, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


for v in mesh.vertices:
    p, w = v.co, {}
    if which[v.index] == 0:
        w["Body"] = 1
        if p.z > 1.525 + LIFT and abs(p.x) > .045: w = {"AntennaL" if p.x > 0 else "AntennaR": 1}
    else:
        s = "L" if which[v.index] == 1 else "R"
        thigh, foot = step(KNEE - .055, KNEE + .055, p.z), 1 - step(ANKLE - .01, ANKLE + .07, p.z + max(0, LEG_Y - .05 - p.y) * -.6)
        toe = foot * (1 - step(LEG_Y + BALL - .03, LEG_Y + BALL + .03, p.y))
        w = {"Thigh" + s: thigh, "Shin" + s: max(0, 1 - thigh - foot), "Foot" + s: foot - toe, "Toe" + s: toe}
    for n, a in w.items():
        if a > .01: model.vertex_groups[n].add([v.index], a, "REPLACE")
model.parent = arm
model.modifiers.new("Armature", "ARMATURE").object = arm

# ---------- posing ----------
REST = {b.name: b.matrix_local.copy() for b in data.bones}
PARENT = {b.name: b.parent.name if b.parent else None for b in data.bones}
ORDER = [n for n, *_ in SPEC]
SOLE = [V((0, .105, -ANKLE)), V((0, BALL, -ANKLE)), V((0, .05, -ANKLE))]
TIP = V((0, -.125, -.028))     # tip of the shoe from the ball


def turn(pitch=0, roll=0, yaw=0):
    return Matrix.Rotation(rad(yaw), 3, "Z") @ Matrix.Rotation(rad(roll), 3, "Y") @ Matrix.Rotation(rad(pitch), 3, "X")


class Foot:
    # y: how far behind (+) or ahead (-) of standing; up: the lowest point of the shoe over the floor
    # hang: 0 on the floor .. 1 hanging off the set (hy, hz from the hip, in the set's own frame)
    def __init__(self, y=0, up=0, pitch=0, x=0, toe=0, yaw=0, hang=0, hy=0, hz=-.6, hp=0):
        self.y, self.up, self.pitch, self.x, self.toe, self.yaw = y, up, pitch, x, toe, yaw
        self.hang, self.hy, self.hz, self.hp = hang, hy, hz, hp


class Pose:
    def __init__(self, at=(0, 0, 0), pitch=0, roll=0, yaw=0, L=None, R=None, ant=(0, 0), splay=0, lie=0):
        self.at, self.pitch, self.roll, self.yaw, self.L, self.R, self.ant, self.splay, self.lie = V(at), pitch, roll, yaw, L or Foot(), R or Foot(), ant, splay, lie


STRETCH = [0]
BOX = [v.co.copy() for v in mesh.vertices if which[v.index] == 0 and v.co.z < 1.52 + LIFT]


def solve(pose):
    M = {"Root": REST["Root"].copy()}
    spin = turn(pose.pitch, pose.roll, pose.yaw)
    body = Matrix.Translation(PIVOT + pose.at) @ spin.to_4x4() @ Matrix.Translation(-PIVOT)
    if pose.lie:                # lying: whatever part of the cabinet is lowest rests on the floor
        body = Matrix.Translation(V((0, 0, -pose.lie * min((body @ p).z for p in BOX)))) @ body
    M["Body"] = body @ REST["Body"]
    for s, side in (("L", 1), ("R", -1)):
        a = REST["Antenna" + s]
        head = a.translation
        lean = turn(pose.ant[0], pose.ant[1] * side + pose.splay * side)
        M["Antenna" + s] = body @ Matrix.Translation(head) @ lean.to_4x4() @ Matrix.Translation(-head) @ a
        f = pose.L if s == "L" else pose.R
        thigh, shin, foot, toe = (n + s for n in ("Thigh", "Shin", "Foot", "Toe"))
        hip = body @ REST[thigh].translation
        r = turn(f.pitch, 0, f.yaw * side)
        t = turn(f.pitch - f.toe, 0, f.yaw * side)
        lowest = min([(r @ p).z for p in SOLE] + [(r @ V((0, BALL, .035 - ANKLE)) + t @ TIP).z])
        ankle = V((side * (HALF + f.x), LEG_Y + f.y, f.up - lowest))
        if f.hang:
            local = turn(pose.pitch + f.hp, pose.roll, pose.yaw)
            ankle = ankle.lerp(hip + spin @ V((side * f.x, f.hy, f.hz)), f.hang)
            r = r.to_quaternion().slerp(local.to_quaternion(), f.hang).to_matrix()
            t = t.to_quaternion().slerp((local @ turn(-f.toe)).to_quaternion(), f.hang).to_matrix()
        l1, l2 = (REST[shin].translation - REST[thigh].translation).length, (REST[foot].translation - REST[shin].translation).length
        d = ankle - hip
        reach = d.length
        STRETCH[0] = max(STRETCH[0], reach / (l1 + l2))
        if reach > (l1 + l2) * .998:
            ankle = hip + d * ((l1 + l2) * .998 / reach)
            d = ankle - hip
            reach = d.length
        reach = max(reach, abs(l1 - l2) + .02)
        along = d.normalized()
        ahead = (spin @ V((side * .12, -1, 0)))
        ahead = (ahead - along * ahead.dot(along)).normalized()
        c = (l1 * l1 + reach * reach - l2 * l2) / (2 * l1 * reach)
        knee = hip + along * (l1 * c) + ahead * (l1 * math.sqrt(max(0, 1 - c * c)))
        for bone, p, q in ((thigh, hip, knee), (shin, knee, ankle)):
            rest = REST[bone]
            old = (REST[shin].translation - rest.translation) if bone == thigh else (REST[foot].translation - rest.translation)
            # keeps the kneecap pointing where the knee bends
            def frame(y, z):
                y = y.normalized(); x = y.cross(z).normalized(); return Matrix((x, y, x.cross(y))).transposed()
            q3 = frame(q - p, ahead) @ frame(old, V((0, -1, 0))).transposed()
            M[bone] = Matrix.Translation(p) @ (q3 @ rest.to_3x3()).to_4x4()
        M[foot] = Matrix.Translation(ankle) @ (r @ REST[foot].to_3x3()).to_4x4()
        ball = ankle + r @ (REST[toe].translation - REST[foot].translation)
        M[toe] = Matrix.Translation(ball) @ (t @ REST[toe].to_3x3()).to_4x4()
    return M


LAST = {}


def apply(M):
    for n in ORDER:
        p = PARENT[n]
        rest = REST[n] if p is None else REST[p].inverted() @ REST[n]
        basis = (rest if p is None else M[p] @ rest).inverted() @ M[n]
        pb = arm.pose.bones[n]
        pb.rotation_mode = "QUATERNION"
        loc, q, _ = basis.decompose()
        if n in LAST and LAST[n].dot(q) < 0: q.negate()
        LAST[n] = q.copy()
        pb.location, pb.rotation_quaternion = loc, q


# ---------- clips ----------
sin, cos, pi = math.sin, math.cos, math.pi


def S(t): return sin(2 * pi * t)
def C(t): return cos(2 * pi * t)
def lerp(a, b, t): return a + (b - a) * t
def bump(t, a, b): return sin(pi * (t - a) / (b - a)) if a < t < b else 0


def keys(t, *points):
    # smooth through (time, value) pairs
    if t <= points[0][0]: return points[0][1]
    for (a, x), (b, y) in zip(points, points[1:]):
        if t <= b: return lerp(x, y, step(a, b, t))
    return points[-1][1]


def tread(t, reach, stance, lift, heel, push):
    # one foot of a gait: down in front (heel first), rolls over the sole, pushes off the toe, swings through
    t %= 1
    if t < stance:
        u = t / stance
        return Foot(y=lerp(-reach, reach, u), pitch=heel * (1 - step(0, .22, u)) + push * step(.62, 1, u), toe=push * .8 * step(.62, 1, u))
    u = (t - stance) / (1 - stance)
    e = step(0, 1, u)
    # leaves the ground at the speed it was pushed and comes down already moving back with it
    return Foot(y=lerp(reach, -reach, e) + .05 * sin(2 * pi * u) * (1 - u) * 1.2 * -1, up=lift * sin(pi * u) ** 1.25,
                pitch=lerp(push, heel, step(.15, .85, u)) + 14 * sin(pi * u), toe=push * .8 * (1 - step(0, .4, u)))


def idle(t):
    # stands with its weight on one leg, then the other; the set turns to look about, a beat behind; a toe taps
    shift = keys(t, (0, 1), (.38, 1), (.5, -1), (.88, -1), (1, 1))
    look = keys(t, (0, 0), (.1, 13), (.3, 13), (.42, 0), (.6, -15), (.8, -15), (.95, 0), (1, 0))
    breath = S(t * 2)
    tap = max(bump(t, .14, .18), bump(t, .21, .25), bump(t, .28, .32))
    return Pose((.035 * shift, 0, -.035 + .007 * breath), pitch=1.2 * breath + 6, roll=2.2 * shift, yaw=look,
                L=Foot(y=-.02, x=.02, yaw=8), R=Foot(y=.03, x=.02, yaw=10, pitch=-13 * tap),
                ant=(2 * S(t * 2 - .12) - 1, 2.5 * S(t * 2 - .2)), splay=keys(t, (0, 0), (.1, 5), (.2, 0), (.6, 0), (.66, -6), (.75, 0), (1, 0)))


def walk(t, back=False):
    # a heavy box on short legs: drops onto each foot, rocks over it, the feet a little out to the sides
    k = -t if back else t
    s, c2 = S(k), cos(4 * pi * k)
    reach = .29 if not back else .24
    l, r = tread(k, reach, .6, .13, -20, 32), tread(k + .5, reach, .6, .13, -20, 32)
    l.yaw = r.yaw = 6
    l.x = r.x = -.03
    drop = cos(4 * pi * (k - .07))          # lowest just after a foot lands
    return Pose((.055 * S(k + .06), 0, -.05 - .032 * drop), pitch=(9 if not back else 0) + 2.6 * cos(4 * pi * (k - .16)), roll=5.5 * S(k + .04), yaw=5 * C(k + .02),
                L=l, R=r, ant=(7 * cos(4 * pi * (k - .24)) - 2, 5 * S(k - .1)))


def chase(t):
    # bounding run: both feet off the floor between strides, the set thrown forward over them
    l, r = tread(t, .36, .36, .24, -16, 46), tread(t + .5, .36, .36, .24, -16, 46)
    l.x = r.x = -.06
    air = cos(4 * pi * (t - .43))           # +1 mid flight, -1 with a foot under it
    up = .055 + .06 * air
    for f in (l, r): f.up += max(0, up - .02) * 0
    return Pose((.03 * S(t), -.05, up - .10), pitch=22 - 5.5 * cos(4 * pi * (t - .52)), roll=6.5 * S(t + .05), yaw=7 * C(t), L=l, R=r,
                ant=(-14 + 11 * cos(4 * pi * (t - .6)), 6 * S(t - .15)))


def charge(t):
    # head down like a bull, screen first, legs hammering
    l, r = tread(t, .36, .34, .17, -4, 50), tread(t + .5, .36, .34, .17, -4, 50)
    l.x = r.x = -.05
    return Pose((.015 * S(t), -.10, -.075 + .028 * cos(4 * pi * (t - .43))), pitch=41 + 3.5 * cos(4 * pi * (t - .5)), roll=3.5 * S(t), yaw=4 * C(t), L=l, R=r,
                ant=(-46 + 8 * cos(4 * pi * (t - .2)), 7 * S(2 * t)), splay=-8)


def notice(t):
    # caught by surprise: a hop with everything stiff, comes down low and staring
    up = .16 * bump(t, .12, .5)
    dip = keys(t, (0, 0), (.1, -.09), (.2, 0), (.48, 0), (.58, -.12), (.8, -.05), (1, -.05))
    f = dict(up=up, pitch=22 * bump(t, .12, .5), toe=0)
    return Pose((0, keys(t, (0, 0), (.3, .07), (1, -.02)), -.035 + dip + up), pitch=keys(t, (0, 6), (.12, 11), (.3, -15), (.58, 17), (.75, 12), (1, 12)),
                roll=2.5 * sin(t * 40) * bump(t, .55, 1), L=Foot(y=-.02, x=.05, yaw=8, **f), R=Foot(y=.02, x=.05, yaw=8, **f),
                ant=(keys(t, (0, 0), (.15, 14), (.35, -22), (.6, 16), (.8, -5), (1, 0)), 0), splay=keys(t, (0, 0), (.2, 0), (.35, -16), (1, -10)))


def windup(t):
    # rears back over its heels, rakes the floor twice with one foot, sinks and shivers: then it comes
    back = keys(t, (0, 0), (.22, 1), (.8, 1), (1, 1.15))
    rake = keys(t, (.2, 0), (.3, -1), (.42, 1), (.5, -1), (.62, 1), (.72, 0))
    lift = max(bump(t, .2, .31), bump(t, .41, .51), bump(t, .62, .73))
    shiver = step(.55, 1, t)
    return Pose((.045 * keys(t, (0, 0), (.2, 1), (.72, 1), (.82, 0)) + .006 * sin(t * 95) * shiver, .13 * back, -.04 - .11 * keys(t, (0, 0), (.25, .55), (.7, .6), (.92, 1.35), (1, 1.4))),
                pitch=keys(t, (0, 11), (.22, -17), (.7, -13), (.9, 22), (1, 26)), roll=1.6 * sin(t * 80) * shiver - 3 * bump(t, .18, .75), yaw=1.5 * sin(t * 60) * shiver,
                L=Foot(y=.10, x=.05, yaw=10), R=Foot(y=-.06 + .13 * rake + .2 * step(.7, .85, t), up=.09 * lift, pitch=16 * rake * (1 - step(.7, .8, t)) + 18 * step(.8, 1, t), toe=18 * step(.8, 1, t), x=.03, yaw=4),
                ant=(keys(t, (0, 0), (.25, 16), (.8, 10), (1, -26)) + 5 * sin(t * 88) * shiver, 0), splay=-12 * step(.1, .4, t))


def attack(t):
    # up close: rears back on one foot (the warning), butts with the whole set, staggers back under it
    p = keys(t, (0, 8), (.36, -25), (.44, -25), (.58, 50), (.68, 46), (1, 8))
    go = keys(t, (0, 0), (.4, .15), (.57, -.27), (.68, -.25), (1, 0))
    forward = keys(t, (.40, 0), (.54, 1), (.74, 1), (.95, 0))
    return Pose((0, go, -.04 - .05 * bump(t, .1, .45) - .085 * bump(t, .48, .85)), pitch=p, roll=2 * sin(t * 30) * bump(t, .56, .9),
                L=Foot(y=.09, x=.02, yaw=8, pitch=24 * bump(t, .46, .86), toe=20 * bump(t, .46, .86)),
                R=Foot(y=.02 - .34 * forward, up=.10 * bump(t, .40, .55) + .06 * bump(t, .74, .95), x=.02, pitch=-14 * bump(t, .4, .56)),
                ant=(keys(t, (0, 0), (.36, 20), (.52, -34), (.66, 30), (.8, -12), (1, 0)), 0))


def crash(t):
    # ran into something solid: squashed against it, bounced off, tottering back on its heels
    a = keys(t, (0, 0), (.08, 1), (.3, 0))
    stag = keys(t, (.1, 0), (.35, 1), (1, 1))
    return Pose((keys(t, (0, 0), (.35, .05), (.7, -.05), (1, 0)), keys(t, (0, -.14), (.08, -.20), (.32, .12), (.6, .02), (1, 0)), -.06 - .08 * a - .05 * step(.5, 1, t)),
                pitch=keys(t, (0, 40), (.08, 14), (.32, -29), (.6, 16), (1, 14)), roll=keys(t, (0, 0), (.1, 9), (.35, -11), (.65, 9), (1, -5)), yaw=keys(t, (0, 0), (.3, 12), (.7, -6), (1, 0)),
                L=Foot(y=keys(t, (0, -.22), (.12, -.22), (.32, .08), (1, .04)), up=.10 * bump(t, .12, .34), x=.09 * stag, yaw=12 * stag),
                R=Foot(y=keys(t, (0, .24), (.3, .24), (.5, .16), (.62, -.05), (1, -.05)), up=.09 * bump(t, .42, .63), x=.09 * stag, yaw=12 * stag, pitch=20 * (1 - step(.1, .5, t)), toe=16 * (1 - step(.1, .5, t))),
                ant=(keys(t, (0, -30), (.1, -48), (.3, 40), (.5, -24), (.75, 14), (1, 10)), 9 * sin(t * 26) * (1 - t)), splay=20 * step(.3, 1, t))


def stunned(t):
    # out on its feet: knees together, the set going round in slow circles, antennae hanging
    knock = S(t * 2)
    return Pose((.05 * S(t), .035 * C(t), -.11 + .012 * knock), pitch=14 + 9 * C(t - .05), roll=9 * S(t - .02), yaw=5 * S(t - .1),
                L=Foot(y=.04, x=.09, yaw=12 - 26), R=Foot(y=-.05, x=.09, yaw=12 - 26), ant=(10 + 6 * C(t - .15), 5 * S(t - .15)), splay=20 + 4 * knock)


def leap(t):
    # off both feet: legs trail straight behind, then come up under it for the landing
    f = lambda d: Foot(y=keys(t, (0, .10), (.25, .30), (.6, .22 + d), (1, -.10 + d)), up=keys(t, (0, 0), (.12, 0), (.4, .10), (.75, .24), (1, .2)),
                       pitch=keys(t, (0, 25), (.2, 58), (.6, 40), (1, -14)), toe=keys(t, (0, 25), (.15, 30), (.35, 0)), x=.02)
    return Pose((0, keys(t, (0, 0), (.3, -.10), (1, -.03)), keys(t, (0, -.17), (.16, .07), (.5, .10), (1, .07))), pitch=keys(t, (0, 22), (.18, -17), (.5, 18), (1, 36)),
                roll=2 * S(t), L=f(0), R=f(.09), ant=(keys(t, (0, 0), (.15, 34), (.6, -10), (1, -28)), 0), splay=-8)


def land(t):
    q = keys(t, (0, .4), (.16, 1.15), (.45, .75), (1, 0))
    return Pose((0, -.05 * q, -.04 - .18 * q), pitch=keys(t, (0, 34), (.16, 37), (.45, 16), (1, 7)), roll=3 * sin(t * 22) * (1 - t),
                L=Foot(y=-.10 * (1 - step(.6, 1, t)), x=.09 * (1 - step(.6, 1, t)), yaw=12), R=Foot(y=.05, x=.09 * (1 - step(.6, 1, t)), yaw=12),
                ant=(keys(t, (0, -20), (.18, 38), (.4, -20), (.65, 10), (1, 0)), 0), splay=8 * bump(t, 0, .6))


def peek(t):
    # something is under there: squats right down and tips the screen to the gap, looking left, then right
    d = step(0, .35, t)
    return Pose((0, .16 * d, -.05 - .24 * d), pitch=7 + 33 * d, yaw=keys(t, (.3, 0), (.5, 11), (.72, -11), (.9, 0)), roll=keys(t, (.3, 0), (.5, 8), (.72, -8), (.9, 0)),
                L=Foot(y=.02 + .06 * d, x=.13 * d, yaw=22 * d), R=Foot(y=-.04 * d, x=.13 * d, yaw=22 * d),
                ant=(keys(t, (0, 0), (.2, 18), (.45, -8), (1, -4)), 6 * S(t * 2)), splay=6 * d)


def kick(t):
    # from the squat: one leg back, then flat out under it
    k = keys(t, (0, 0), (.26, -.75), (.34, -.75), (.48, 1), (.6, 1), (1, 0))
    d = 1 - step(.7, 1, t)
    return Pose((.07 * bump(t, .05, .95), (.14 - .12 * max(0, k)) * d, -.05 - .23 * d), pitch=lerp(7, 38, d) - 50 * max(0, k), roll=-5 * bump(t, .1, .9),
                L=Foot(y=.06 * d + .02, x=.10 * d, yaw=20 * d), R=Foot(y=-.04 * d - .62 * max(0, k) + .22 * max(0, -k), up=.05 * abs(k) + .03 * bump(t, .26, .5), x=.06 * d, pitch=-32 * max(0, k) + 34 * max(0, -k), toe=20 * max(0, -k)),
                ant=(keys(t, (0, 0), (.3, -16), (.46, 32), (.62, -12), (1, 0)), 0))


def die(t):
    # the current goes: a last jolt, the knees give, and it topples over on its back, legs in the air, a last twitch
    jolt = bump(t, 0, .16)
    down = step(.10, .34, t)
    over = keys(t, (.30, 0), (.56, 1.04), (.63, .97), (.70, 1), (1, 1)) if t > .3 else 0
    legs = step(.36, .56, t)
    twitch = max(bump(t, .74, .78), .6 * bump(t, .83, .87))
    fall = keys(t, (.36, 0), (.56, 1), (.64, .6), (.74, 1))
    f = lambda d: Foot(y=-.04 + d, x=.05 * down, yaw=10, pitch=8 * down, hang=legs, hy=-.17 + d - .06 * twitch, hz=-.47 + .12 * fall - .05 * d - .08 * twitch, hp=26 * fall + 25 * twitch)
    return Pose((.02 * sin(t * 130) * jolt, .10 * down + .42 * over, .05 * jolt - .24 * down - .1 * over), pitch=8 - 14 * jolt + 6 * down - 100 * over, roll=5 * sin(t * 60) * jolt + 5 * over,
                yaw=4 * down, L=f(.02), R=f(-.07), ant=(keys(t, (0, 0), (.08, -25), (.2, 12), (.5, 20), (.58, -30), (.68, 8), (1, 0)), 0), splay=24 * down, lie=step(.4, .54, t))


# name: seconds, pose, loops, metres walked per cycle
CLIPS = {
    "Idle": (4.0, idle), "Walk": (.8, walk), "Back": (.8, lambda t: walk(t, True)), "Chase": (.54, chase), "Charge": (.4, charge),
    "Notice": (.6, notice), "Windup": (1.0, windup), "Attack": (.8, attack), "Crash": (.8, crash), "Stunned": (2.0, stunned),
    "Leap": (.6, leap), "Land": (.5, land), "Peek": (.9, peek), "Kick": (.7, kick), "Die": (1.6, die)}
LOOPS = {"Idle", "Walk", "Back", "Chase", "Charge", "Stunned"}

if __name__ == "__main__":
    arm.animation_data_create()
    for name, (seconds, fn) in CLIPS.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        arm.animation_data.action = act
        frames = round(seconds * 30)
        LAST.clear(); STRETCH[0] = 0
        for f in range(frames + 1):
            t = f / frames
            apply(solve(fn(t % 1 if name in LOOPS else t)))
            for pb in arm.pose.bones:
                pb.keyframe_insert("rotation_quaternion", frame=f)
                pb.keyframe_insert("location", frame=f)
        print("CLIP", name, frames, "reach %.2f" % STRETCH[0])
        track = arm.animation_data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 0, act)
        strip.name = name
        arm.animation_data.action = None
    for pb in arm.pose.bones: pb.location, pb.rotation_quaternion = V(), Quaternion()
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True); model.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.wm.save_as_mainfile(filepath=OUT.replace(".fbx", ".blend"))
    # (same options as rig_animate.py, so the importer settings and the old .meta still fit)
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", add_leaf_bones=True, bake_anim=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="COPY", embed_textures=False, mesh_smooth_type="FACE")
    print("DONE", len(mesh.vertices), len(mesh.polygons))
