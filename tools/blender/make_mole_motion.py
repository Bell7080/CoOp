# The player mole's motion v2 (2026-12-28): a waddle that reads. Mesh, bones and skinning stay exactly as they are
# (so the welded meshes and baked hulls next to the model still fit); only the clips are made new.
#   python make_mole_motion.py -- <MoleAlien.fbx> <out.fbx>          (needs the bpy module), or
#   blender --background --python tools/blender/make_mole_motion.py -- <MoleAlien.fbx> <out.fbx>
# The body is one firm egg (all of it rides on Spine), so it never bends: it rocks, hops and turns as a whole. The legs are
# stubs: a planted foot stays where it is on the floor while the body passes over it (the leg slides in the belly),
# and between two steps the mole is in the air for a moment, which is what makes such short legs keep up.
# Front is -Y, up +Z, its left +X. pitch + leans forward, roll + tips to its left, yaw + turns to its left.
import bpy, math, sys
from mathutils import Matrix, Quaternion, Vector

FPS = 30
BODY_SCALE = 0.75            # FirstPersonController.BodyScale: metres in game per metre of model
WALK_CYCLE = 1.45            # metres in game per clip cycle (two steps); PlayerFoley sounds the same distances
RUN_CYCLE = 1.8
CRAWL_CYCLE = 1.2            # (two small gait cycles in the clip)
PIVOT = Vector((0, 0.08, 0.30))
rad, sin, cos, pi = math.radians, math.sin, math.cos, math.pi


def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def ramp(t, *keys):
    """Smooth curve through (time, value) keys."""
    if t <= keys[0][0]: return keys[0][1]
    for (a, x), (b, y) in zip(keys, keys[1:]):
        if t <= b: return x + (y - x) * smooth((t - a) / (b - a))
    return keys[-1][1]


class Pose:
    """One frame: the body's place and tilt, the feet (metres from where they rest, on the floor), the arms' directions."""
    def __init__(self):
        self.x = self.y = self.z = self.pitch = self.roll = self.yaw = 0.0
        self.feet = {"L": [0.0, 0.0, 0.0, 0.0], "R": [0.0, 0.0, 0.0, 0.0]}      # x out, y, z, foot pitch (toes down +)
        self.arms = {"L": ((0.62, 0.3, -0.72), 25), "R": ((0.62, 0.3, -0.72), 25)}   # (out, forward, up), elbow bend

    def arm(self, side, out, forward, up, bend=25):
        self.arms[side] = ((out, forward, up), bend)


def gait(t, cycle, duty, lift, hop, dip, roll, yaw, sway, lean):
    """Left foot down at t = 0, right at 0.5. Returns the pose and where in the step it is."""
    p = Pose()
    travel = cycle / BODY_SCALE * duty
    for side, start in (("L", 0.0), ("R", 0.5)):
        u = (t - start) % 1.0
        foot = p.feet[side]
        if u < duty:
            foot[1] = -travel / 2 + travel * u / duty
        else:
            q = (u - duty) / (1 - duty)
            foot[1] = travel / 2 - travel * smooth(q)
            foot[2] = lift * sin(pi * q) ** 0.8
            foot[3] = 38 * sin(pi * min(1, q * 1.5)) * (1 - q)
    h = (t % 0.5) / 0.5
    on = 2 * duty
    p.z = -dip * sin(pi * h / on) if h < on else hop * 4 * ((h - on) / (1 - on)) * (1 - (h - on) / (1 - on))
    side = cos(2 * pi * (t - duty / 2))          # 1 over the left foot, -1 over the right
    p.roll, p.x = roll * side, sway * side
    p.yaw = yaw * sin(2 * pi * (t - duty / 2))
    p.pitch = lean
    return p, side


def idle(t):
    p = Pose()
    a, b = 2 * pi * t, 4 * pi * t                 # one slow shift of weight, two breaths
    p.z = 0.010 * sin(b); p.pitch = 1.6 * sin(b); p.roll = 2.2 * sin(a); p.x = 0.012 * sin(a)
    for side, s in (("L", 1), ("R", -1)):
        p.arm(side, 0.62 + 0.05 * sin(b), 0.3 + 0.05 * sin(a + s), -0.72 + 0.10 * sin(b), 25 + 6 * sin(b + 0.6))
    return p


def walk(t):
    p, side = gait(t, WALK_CYCLE, 0.22, 0.075, 0.045, 0.012, 8, 9, 0.03, 4)
    for name, s in (("L", 1), ("R", -1)):         # held out like a penguin's, dipping as the body rocks
        p.arm(name, 0.85, 0.25 - 0.28 * s * sin(2 * pi * (t - 0.11)), -0.42 - 0.22 * s * side, 28)
    return p


def run(t):
    p, side = gait(t, RUN_CYCLE, 0.17, 0.12, 0.075, 0.018, 9, 12, 0.03, 11)
    for name, s in (("L", 1), ("R", -1)):         # up in the air, flapping
        w = sin(4 * pi * t + (0 if s > 0 else 1.6))
        p.arm(name, 0.62 + 0.22 * w, 0.22, 0.72 - 0.1 * w, 32 + 22 * w)
    return p


def crouch(t):
    p = Pose()                                     # (as low as before: it has to fit under the furniture)
    s = sin(2 * pi * t)
    p.z = -0.040 + 0.006 * s; p.pitch = 4 + 0.6 * s
    for side in "LR":
        p.feet[side] = [0.03, 0.0, 0.0, 0.0]
        p.arm(side, 0.72, 0.62, -0.05, 20)
    return p


def crouch_walk(t):
    p = crouch(0)
    g = (t * 2) % 1.0
    small, side = gait(g, CRAWL_CYCLE / 2, 0.5, 0.035, 0, 0, 5, 7, 0.02, 0)
    p.roll, p.yaw, p.x = small.roll, small.yaw, small.x
    for name, s in (("L", 1), ("R", -1)):
        f = small.feet[name]
        p.feet[name] = [0.03, f[1], f[2], f[3] * 0.5]
        reach = -s * sin(2 * pi * (g - 0.25))       # digging along with the paws, against the feet
        p.arm(name, 0.62, 0.62 + 0.3 * reach, 0.05 + 0.2 * max(0, reach), 20)
    return p


def jump(t):
    p = Pose()
    k = smooth(t / 0.45)
    p.pitch = -9 * k; p.z = 0.03 * k
    for side, s in (("L", 1), ("R", -1)):
        p.feet[side] = [0, 0.05 * k + 0.03 * s * k, 0.03 * k, 42 * k]     # legs trailing, toes down
        p.arm(side, 0.62, 0.3, -0.72 + 1.55 * k, 25)
    return p


def fall(t):
    p = Pose()
    a = 2 * pi * t
    p.pitch = 7 + 2 * sin(a); p.roll = 4 * sin(a); p.z = 0.03
    for side, s in (("L", 1), ("R", -1)):
        p.feet[side] = [0.02, 0.10 * s * sin(a), 0.035 + 0.02 * s * cos(a), 14]
        w = sin(2 * a + (0 if s > 0 else 0.7))
        p.arm(side, 0.85, 0.15, 0.35 + 0.5 * w, 18 + 14 * w)               # flapping for its life
    return p


def land(t):
    p = Pose()
    down = ramp(t, (0, 0.55), (0.22, 1), (0.6, -0.25), (1, 0))
    p.z = -0.045 * down; p.pitch = 9 * down
    for side in "LR":
        p.feet[side][0] = 0.035 * ramp(t, (0, 1), (0.6, 1), (1, 0))
        lift = ramp(t, (0, 0.75), (0.25, -0.05), (1, 0))
        p.arm(side, 0.62 + 0.25 * lift, 0.3, -0.72 + 0.9 * lift, 25)
    return p


def hang(t):
    p = Pose()
    a = 2 * pi * t
    p.pitch = -24 + 2 * sin(a); p.roll = 5 * sin(a); p.yaw = 6 * cos(a)     # nose up, dangling
    for side, s in (("L", 1), ("R", -1)):
        k = sin(2 * a + (0 if s > 0 else pi))
        p.feet[side] = [0, -0.02 + 0.11 * k, 0.03 + 0.03 * max(0, k), 30]   # pedalling at nothing
        p.arm(side, 0.45, 0.42, 0.72 + 0.14 * k, 14)
    return p


def climb(t):
    p = Pose()
    p.pitch = ramp(t, (0, -24), (0.55, 14), (1, 0)); p.roll = 9 * sin(4 * pi * t) * (1 - t)
    for side, s in (("L", 1), ("R", -1)):
        k = sin(4 * pi * t + (0 if s > 0 else pi)) * (1 - smooth((t - 0.7) / 0.3))
        p.feet[side] = [0, 0.10 * k, 0.05 * max(0, k), 20 * (1 - t)]
        p.arm(side, 0.45, 0.55, ramp(t, (0, 0.8), (0.55, -0.1), (1, -0.72)) + 0.3 * k, 20)
    return p


def revive(t):
    p = Pose()
    up = ramp(t, (0, 0), (0.28, 1), (0.5, 0), (1, 0))                       # pops up, comes down, shakes itself
    p.z = 0.13 * up - 0.04 * ramp(t, (0, 1), (0.2, 0), (0.45, 0), (0.55, 1), (0.7, 0))
    shake = ramp(t, (0.55, 0), (0.65, 1), (0.8, 1), (1, 0))
    p.yaw = 13 * sin(2 * pi * 5 * t) * shake; p.roll = 5 * sin(2 * pi * 5 * t + 1) * shake
    p.pitch = -10 * up
    for side, s in (("L", 1), ("R", -1)):
        p.feet[side] = [0.02 * up, 0, 0.10 * up, 30 * up]
        p.arm(side, 0.62 + 0.3 * shake, 0.3, -0.72 + 1.5 * up + 0.35 * shake, 25)
    return p


CLIPS = {"Idle": (4.0, idle), "Walk": (0.8, walk), "Run": (0.8, run), "Crouch": (1.6, crouch), "CrouchWalk": (1.6, crouch_walk),
         "Jump": (0.4, jump), "Fall": (0.6, fall), "Land": (0.4, land), "Hang": (1.2, hang), "Climb": (0.6, climb), "Revive": (1.2, revive)}


# ---------- on the skeleton ----------
class Skeleton:
    def __init__(self, arm):
        self.arm = arm
        self.A = arm.matrix_world.copy()
        self.rest = {b.name: self.A @ b.matrix_local for b in arm.data.bones}
        self.parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
        self.order = [b.name for b in arm.data.bones]             # parents first

    def head(self, n): return self.rest[n].translation.copy()

    def basis(self, p):
        turn = Matrix.Rotation(rad(p.yaw), 4, "Z") @ Matrix.Rotation(rad(p.roll), 4, "Y") @ Matrix.Rotation(rad(p.pitch), 4, "X")
        body = Matrix.Translation(PIVOT + Vector((p.x, p.y, p.z))) @ turn @ Matrix.Translation(-PIVOT)
        world = {"Hips": body @ self.rest["Hips"]}
        for side, s in (("L", 1), ("R", -1)):
            leg, foot = "Leg" + side, "Foot" + side
            hip, ankle = self.head(leg), self.head(foot)
            out, y, z, tip = p.feet[side]
            # toes down turns the foot about its toes while it is on the floor, so the sole never digs in
            turned = Matrix.Rotation(rad(tip), 4, "X")
            goal = ankle + Vector((s * out, y, z)) + Vector((0, 0, 0.14 * max(0.0, sin(rad(tip)))))
            joint = body @ hip
            swing = (ankle - hip).rotation_difference(goal - joint)
            swing = Quaternion().slerp(swing, min(1.0, rad(30) / max(1e-6, swing.angle)))
            # the leg turns as far as it can and slides in the belly for the rest
            world[leg] = Matrix.Translation(goal) @ swing.to_matrix().to_4x4() @ Matrix.Translation(-ankle) @ self.rest[leg]
            world[foot] = Matrix.Translation(goal) @ turned @ Matrix.Translation(-ankle) @ self.rest[foot]
            a1, a2, end = "Arm%s1" % side, "Arm%s2" % side, self.arm.data.bones["Arm%s2" % side]
            (o, f, u), bend = p.arms[side]
            d1 = Vector((s * o, -f, u)).normalized()
            fwd = Vector((0, -1, 0))
            d2 = d1.slerp(fwd, min(1.0, rad(bend) / max(1e-3, d1.angle(fwd))))
            h1, h2 = self.head(a1), self.head(a2)
            tip2 = self.A @ end.tail_local
            q1 = (h2 - h1).rotation_difference(d1).to_matrix().to_4x4()
            m1 = Matrix.Translation(h1) @ q1 @ Matrix.Translation(-h1)
            q2 = (tip2 - h2).rotation_difference(d2).to_matrix().to_4x4()
            m2 = Matrix.Translation(m1 @ h2) @ q2 @ Matrix.Translation(-h2)
            world[a1], world[a2] = body @ m1 @ self.rest[a1], body @ m2 @ self.rest[a2]
        out = {}
        for n in self.order:
            up = self.parent[n]
            local = self.rest[up].inverted() @ self.rest[n] if up else self.rest[n]
            if n not in world: world[n] = (world[up] @ local) if up else self.rest[n]
            out[n] = (local.inverted() @ (world[up].inverted() if up else Matrix()) @ world[n]) if up else Matrix()
        return out


def make(src, dst):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    bpy.ops.import_scene.fbx(filepath=src, automatic_bone_orientation=False)
    arm = next(o for o in scene.objects if o.type == "ARMATURE")
    # The tips the first export added ("..._end") come back as real bones. Exported as such they join the skin's bone
    # list and shift it (31 -> 45), and the welded meshes hang on the wrong bones: dropped here, added again as tips below.
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for b in [b for b in arm.data.edit_bones if b.name.endswith("_end")]: arm.data.edit_bones.remove(b)
    bpy.ops.object.mode_set(mode="OBJECT")
    skeleton = Skeleton(arm)
    arm.animation_data_clear()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for b in arm.pose.bones: b.rotation_mode = "QUATERNION"
    arm.animation_data_create()
    keyed = [n for n in skeleton.order if not n.startswith("Nose")]
    for name, (seconds, f) in CLIPS.items():
        action = bpy.data.actions.new(name)
        arm.animation_data.action = action
        frames = round(seconds * FPS)
        last = {}
        for k in range(frames + 1):
            basis = skeleton.basis(f(k / frames))
            for n in keyed:
                at, turn, _ = basis[n].decompose()
                if n in last and last[n].dot(turn) < 0: turn.negate()
                last[n] = turn
                b = arm.pose.bones[n]
                b.location, b.rotation_quaternion, b.scale = at, turn, (1, 1, 1)
                b.keyframe_insert("location", frame=k); b.keyframe_insert("rotation_quaternion", frame=k); b.keyframe_insert("scale", frame=k)
        slot = arm.animation_data.action_slot
        arm.animation_data.action = None
        track = arm.animation_data.nla_tracks.new(); track.name = name
        strip = track.strips.new(name, 0, action); strip.name = name
        if slot is not None: strip.action_slot = slot
    for b in arm.pose.bones: b.matrix_basis = Matrix()
    bpy.ops.object.select_all(action="DESELECT")
    objs = [arm] + [o for o in scene.objects if o.type == "MESH" and o.parent == arm]
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", add_leaf_bones=True, bake_anim=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="COPY", embed_textures=False, mesh_smooth_type="FACE")
    print("MOLE_MOTION", dst, list(CLIPS))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    make(a[0], a[1])
