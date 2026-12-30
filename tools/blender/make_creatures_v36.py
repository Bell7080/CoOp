"""The four creatures v0.36 added, made here from scratch like the v0.27 three (no third-party parts):

    SnapCamera       an instant camera with an eye for a lens, teeth in its photo slot and six fingers for legs
    MicrowaveWalker  a microwave on two bare legs, a grinning head going round inside
    VacuumBeast      a canister vacuum on four bare legs, its hose a neck and its nozzle a grin
    ClockMan         a grandfather clock on two bare legs, a face in the dial, a cage where the pendulum hangs

    blender -b --factory-startup -P tools/blender/make_creatures_v36.py -- <out dir> [preview dir] [Name ...]

Same rules as make_creatures_v27.py, whose tools this borrows: metres, front -Y (Unity +Z), feet at z = 0, slot 0 the
painted skin, slot 1 what glows, and a bone for every rigid piece, since the hitboxes are one convex hull per bone.
Anything hollow (the oven, the clock's case, a mouth) is built from separate walls for the same reason.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_creatures_v27 as kit
from make_creatures_v27 import Atlas, Model, build, bump

V, PI = Vector, math.pi
SKIN_TONE = (0.66, 0.43, 0.36)
rx = lambda deg: Matrix.Rotation(math.radians(deg), 3, "X")
ry = lambda deg: Matrix.Rotation(math.radians(deg), 3, "Y")
rz = lambda deg: Matrix.Rotation(math.radians(deg), 3, "Z")


def preview(name, pose, clips, scene):
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light, scene.display.shading.color_type = "STUDIO", "TEXTURE"
    scene.display.shading.show_cavity = True
    scene.render.resolution_x = scene.render.resolution_y = 480
    scene.world = bpy.data.worlds.new("Grey"); scene.world.color = (0.12, 0.12, 0.12)
    scene.display.shading.background_type = "WORLD"
    top = max(max(v.co.z for v in o.data.vertices) for o in scene.objects if o.type == "MESH")
    mid, far = V((0, 0, top * 0.5)), max(1.0, top) * 1.45
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.lens = 42
    views = [("front", (0.45, -1, 0.3), None, 0), ("side", (1, -0.1, 0.15), None, 0), ("back", (-0.6, 1, 0.4), None, 0)]
    views += [("%s%d" % (c, k), (0.7, -0.9, 0.3), c, t) for c in clips for k, t in enumerate((0.25, 0.6)) if c != "Idle"]
    for tag, d, clip, t in views:
        pose(clips[clip][1](t) if clip else [])
        cam.location = mid + V(d).normalized() * far
        cam.rotation_euler = (mid - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(kit.PREVIEW, f"{name}_{tag}.png")
        bpy.ops.render.render(write_still=True)


kit.preview = preview


# ---------------------------------------------------------------- shared parts
def skin(A, cx, cy, tone=SKIN_TONE):
    s = A.fill(cx, cy, tone, grain=0.06)
    A.spots(s, (0.5, 0.2, 0.18), 22, (1, 5), 0.3)
    s[:8] *= (1.0, 0.82, 0.8); s[-8:] *= (1.0, 0.82, 0.8)         # redder at the joints
    return s


def teeth(m, bone, cell, x0, x1, n, y, z, h, up, depth=0.03, bow=0.0):
    """A row of separate teeth; bow bends the row's middle back."""
    w = (x1 - x0) / n
    for i in range(n):
        x = x0 + (i + 0.5) * w
        k = (2 * i + 1) / n - 1
        tall = h * (0.86 + 0.14 * ((i * 7) % 3))
        m.box((x, y + bow * k * k, z + (tall / 2 if up else -tall / 2)), (w * 0.9, depth, tall), bone, cell, taper=0.8 if up else 1.0)


def plan(m, cell, faces, centre, size, fits=lambda c: True, axes=(0, 2)):
    """Paints the last `faces` faces flat from the front: x across, z up."""
    for k in range(len(m.faces) - faces, len(m.faces)):
        ps = [V(m.verts[i]) for i in m.faces[k]]
        if fits(sum(ps, V()) / len(ps)):
            m.uvs[k] = [Model.uv(cell, min(1, max(0, 0.5 + (p[axes[0]] - centre[0]) / size[0])), min(1, max(0, 0.5 + (p[axes[1]] - centre[1]) / size[1]))) for p in ps]


def leg(m, bones, tag, parent, hip, knee, ankle, r, skin_cell, nail_cell, toe, foot=1.0):
    """A bare human leg: thigh, shin, foot, five toes. r: hip, knee and ankle radius."""
    n0, n1, n2 = "Thigh" + tag, "Shin" + tag, "Foot" + tag
    f = foot
    s = 1 if hip.x > 0 else -1
    m.tube([hip, hip.lerp(knee, 0.35), knee], [r[0], r[0] * 0.86, r[1]], 7, n0, skin_cell)
    m.ball(knee + toe * 0.01, (r[1] * 1.06, r[1] * 1.12, r[1] * 1.1), 7, 4, n1, skin_cell)
    m.tube([knee, knee.lerp(ankle, 0.35) - toe * r[1] * 0.35, ankle], [r[1] * 0.94, r[1] * 1.06, r[2]], 7, n1, skin_cell)
    side = V((-toe.y, toe.x, 0)).normalized()
    down = V((0, 0, -ankle.z))
    ring = lambda at, w, lo, hi: [ankle + at + side * x + V((0, 0, z)) for x, z in ((w, lo), (w * 0.84, hi), (-w * 0.84, hi), (-w, lo))]
    floor = -ankle.z + 0.001
    m.loft([ring(-toe * 0.045 * f, 0.036 * f, floor, -0.005 * f), ring(toe * 0.03 * f, 0.042 * f, floor, 0.005 * f), ring(toe * 0.14 * f, 0.06 * f, floor, floor + 0.034 * f)], n2, skin_cell)
    bones += [(n0, hip, knee, parent), (n1, knee, ankle, n0), (n2, ankle, ankle + toe * 0.15 * f, n1)]
    for q in range(5):
        x = -s * (0.047 - q * 0.024) * f
        rr = (0.0195 if q == 0 else 0.0135 - 0.0008 * q) * f
        p = ankle + toe * 0.135 * f + side * x + down + V((0, 0, rr + 0.001))
        ln = (0.06, 0.056, 0.05, 0.043, 0.034)[q] * f
        tn = "%sT%d" % (n2, q)
        m.tube([p, p + toe * ln * 0.7, p + toe * ln], [rr, rr, rr * 0.6], 5, tn, skin_cell)
        m.box(p + toe * ln * 0.72 + V((0, 0, rr * 0.92)), (rr * 1.2, 0.018 * f, 0.005 * f), tn, nail_cell, rot=Matrix.Rotation(math.atan2(toe.x, -toe.y), 3, "Z"))
        bones.append((tn, p, p + toe * ln, n2))
    return n0, n1, n2


def stride(t, reach, hop, sway, lean):
    """Two legs walking ("L" and "R"): the body's part first."""
    s, c = math.sin(2 * PI * t), math.cos(2 * PI * t)
    out = [("Body", [("roll", sway * s), ("pitch", lean)], (0, 0, hop * abs(c) - hop * 0.6))]
    for q, side in ((1, "L"), (-1, "R")):
        k, up = q * s, max(0.0, q * c)
        out += [("Thigh" + side, [("pitch", -reach * k - 16 * up - lean)], (0, 0, 0)), ("Shin" + side, [("pitch", 42 * up + 4)], (0, 0, 0)),
                ("Foot" + side, [("pitch", reach * 0.6 * k - 14 * up)], (0, 0, 0))]
    return out


def human_face(c, tone, wide=1.0, brow=0.0):
    """Paints a grinning face over a square cell (rows go down)."""
    n = c.shape[0]
    y, x = np.mgrid[0:n, 0:n] / (n - 1)
    x = (x - 0.5) / wide + 0.5
    e = lambda cx, cy, a, b: ((x - cx) / a) ** 2 + ((y - cy) / b) ** 2
    shade = lambda mask, k: c.__setitem__(mask, c[mask] * k)
    for s in (-1, 1):
        shade(e(0.5 + s * 0.17, 0.41, 0.14, 0.1) < 1, (0.62, 0.52, 0.52))
        shade(e(0.5 + s * 0.25, 0.6, 0.09, 0.07) < 1, (1.08, 0.82, 0.8))
        c[e(0.5 + s * 0.17, 0.42, 0.095, 0.05) < 1] = (0.86, 0.82, 0.74)
        c[e(0.5 + s * 0.17, 0.42, 0.04, 0.047) < 1] = (0.2, 0.13, 0.08)
        c[e(0.5 + s * 0.17, 0.42, 0.018, 0.022) < 1] = (0.01, 0.01, 0.01)
        c[(abs(y - 0.31 + brow * s * (x - 0.5) - 0.6 * (x - 0.5 - s * 0.17) ** 2 * 3) < 0.017) & (abs(x - 0.5 - s * 0.17) < 0.11)] = np.array(tone) * 0.35
    shade((abs(x - 0.5) < 0.035) & (y > 0.4) & (y < 0.58), (0.86, 0.8, 0.8))
    # the grin: a crescent, teeth in it
    upper, lower = 0.655 - 1.1 * (x - 0.5) ** 2, 0.8 - 1.9 * (x - 0.5) ** 2
    lips = (y > upper - 0.03) & (y < lower + 0.03) & (abs(x - 0.5) < 0.27)
    c[lips] = (0.5, 0.17, 0.15)
    mouth = (y > upper) & (y < lower) & (abs(x - 0.5) < 0.25)
    c[mouth] = (0.8, 0.73, 0.55)
    c[mouth & (((x * 22) % 1) < 0.14)] = (0.25, 0.14, 0.1)
    c[mouth & (abs(y - (upper + lower) / 2) < 0.012)] = (0.12, 0.04, 0.04)


# ---------------------------------------------------------------- the camera
def snap_camera():
    A = Atlas(21)
    c = A.fill(0, 0, (0.76, 0.72, 0.6), 2, 1, grain=0.04); A.spots(c, (0.45, 0.36, 0.22), 30, (1, 4), 0.35); c[:3] *= 0.7; c[-3:] *= 0.7
    d = A.fill(2, 0, (0.1, 0.1, 0.1), grain=0.12); d[:3] = d[-3:] = 0.2
    skin(A, 3, 0, (0.72, 0.42, 0.38))
    e = A.fill(0, 1, (0.8, 0.72, 0.66), grain=0.03)
    yy, xx = np.mgrid[0:64, 0:64]
    r, a = np.hypot(xx - 31.5, yy - 31.5), np.arctan2(yy - 31.5, xx - 31.5)
    e[(r > 15) & (np.sin(a * 11 + r * 0.25) > 0.8)] = (0.66, 0.16, 0.14)
    e[r > 26] = (0.6, 0.3, 0.28)
    e[r < 15] = np.array((0.42, 0.2, 0.13)) * (1 + 0.35 * np.sin(a[r < 15] * 14))[:, None]
    e[(r > 13) & (r < 15.5)] = (0.12, 0.06, 0.05); e[r < 7] = 0.01; e[22:27, 35:40] = 0.97
    p = A.fill(1, 1, (0.82, 0.79, 0.7), grain=0.03)               # the photo: somebody, too dark to tell
    p[5:48, 6:58] = np.array((0.27, 0.24, 0.16)) * (1 + A.r.standard_normal((43, 52)) * 0.2)[..., None]
    p[((xx - 30) / 9) ** 2 + ((yy - 23) / 11) ** 2 < 1] = (0.09, 0.07, 0.05); p[(yy > 33) & (yy < 48) & (abs(xx - 30) < 17)] = (0.1, 0.08, 0.06)
    b = A.cell(2, 1)                                              # rainbow
    for i, col in enumerate(((0.2, 0.42, 0.62), (0.3, 0.52, 0.25), (0.86, 0.68, 0.16), (0.84, 0.42, 0.12), (0.72, 0.16, 0.13))): b[:, i * 13:(i + 1) * 13] = col
    A.fill(3, 1, (0.78, 0.7, 0.5), grain=0.08)                    # teeth
    A.fill(0, 2, (0.72, 0.16, 0.12)); f = A.fill(1, 2, (1.0, 0.97, 0.85), grain=0.03); f[::8] *= 0.82; f[:, ::8] *= 0.82
    g = A.fill(2, 2, (0.2, 0.24, 0.27), grain=0.1); g[8:30, 8:30] = (0.45, 0.52, 0.55)
    A.fill(3, 2, (0.3, 0.08, 0.08)); A.fill(0, 3, (0.8, 0.6, 0.5))
    CREAM, BLACK, SKIN, EYE, PHOTO, RAINBOW, TOOTH, RED, FLASH, GLASS, GUM, NAIL = (0, 0, 2, 1), (2, 0), (3, 0), (0, 1), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2), (0, 3)

    m = Model("SnapCamera")
    m.box((0, 0.07, 0.72), (0.56, 0.27, 0.42), "Body", BLACK, chamfer=0.03)
    m.box((0, 0.235, 0.68), (0.42, 0.1, 0.28), "Hump", BLACK, chamfer=0.03)
    m.box((0, 0.05, 0.945), (0.2, 0.14, 0.032), "Top", BLACK, taper=0.85)
    m.box((0, -0.095, 0.795), (0.55, 0.07, 0.27), "Face", CREAM, chamfer=0.012)
    prof = [(-0.062, 0.665), (-0.132, 0.665), (-0.262, 0.592), (-0.262, 0.565), (-0.062, 0.565)]
    m.loft([[V((x, y, z)) for y, z in prof] for x in (-0.28, 0.28)], "Chin", CREAM)
    m.box((0.055, -0.199, 0.631), (0.075, 0.146, 0.006), "Chin", RAINBOW, rot=rx(29.3))
    m.uvs[-1] = [Model.uv(RAINBOW, *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))]
    m.box((0.045, -0.133, 0.7), (0.075, 0.006, 0.07), "Face", RAINBOW, fronts=RAINBOW)
    # the mouth under it: gums, two rows of teeth, a jaw that drops
    m.box((0, -0.15, 0.556), (0.5, 0.17, 0.018), "Gum", GUM)
    teeth(m, "TeethUp", TOOTH, -0.24, 0.24, 11, -0.225, 0.548, 0.036, False)
    m.box((0, -0.1, 0.43), (0.56, 0.32, 0.05), "Jaw", BLACK, chamfer=0.02)
    teeth(m, "TeethLow", TOOTH, -0.24, 0.24, 11, -0.22, 0.455, 0.032, True)
    for s, k in ((1, "L"), (-1, "R")): m.box((s * 0.268, -0.1, 0.51), (0.026, 0.3, 0.108), "Cheek" + k, BLACK)
    tilt = rx(24)
    m.box((0.035, -0.37, 0.442), (0.24, 0.3, 0.007), "Photo", PHOTO, rot=tilt)
    m.uvs[-1] = [Model.uv(PHOTO, *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))]
    # what looks at you
    cen = V((0.0, -0.13, 0.81))
    ring = lambda rad, y: [V((cen.x + rad * math.cos(PI / 8 + 2 * PI * j / 8), y, cen.z + rad * math.sin(PI / 8 + 2 * PI * j / 8))) for j in range(8)]
    m.loft([ring(0.125, -0.12), ring(0.125, -0.165), ring(0.1, -0.185)], "Lens", BLACK)
    m.ball((cen.x, -0.18, cen.z), (0.082, 0.04, 0.078), 12, 6, "Eye", EYE)
    plan(m, EYE, 12 * 6 + 2, (cen.x, cen.z), (0.18, 0.17))
    m.box((0.205, -0.14, 0.865), (0.1, 0.03, 0.1), "FlashBox", BLACK)
    m.box((0.205, -0.158, 0.865), (0.078, 0.012, 0.078), "Flash", FLASH, slot=1, fronts=FLASH)
    m.box((-0.2, -0.137, 0.85), (0.11, 0.02, 0.05), "Finder", GLASS, fronts=GLASS)
    m.tube([(0.2, -0.125, 0.745), (0.2, -0.175, 0.745)], [0.032, 0.028], 8, "Knob", BLACK)
    m.tube([(-0.2, -0.125, 0.75), (-0.2, -0.165, 0.75)], [0.04, 0.036], 8, "Button", RED)

    bones = [("Root", (0, 0, 0), (0, 0, 0.1), None), ("Body", (0, 0.05, 0.6), (0, 0.05, 0.9), "Root")]
    bones += [(n, p, V(p) + V((0, -0.06, 0)), "Body") for n, p in (("Hump", (0, 0.2, 0.68)), ("Top", (0, 0.05, 0.93)), ("Face", (0, -0.06, 0.8)), ("Chin", (0, -0.06, 0.6)), ("Gum", (0, -0.07, 0.556)), ("TeethUp", (0, -0.2, 0.548)),
              ("CheekL", (0.268, 0.05, 0.51)), ("CheekR", (-0.268, 0.05, 0.51)), ("Jaw", (0, 0.05, 0.44)), ("Lens", (0, -0.12, 0.81)), ("FlashBox", (0.205, -0.12, 0.865)), ("Finder", (-0.2, -0.12, 0.85)), ("Knob", (0.2, -0.12, 0.745)), ("Button", (-0.2, -0.12, 0.75)))]
    bones += [("TeethLow", (0, -0.2, 0.455), (0, -0.22, 0.49), "Jaw"), ("Photo", (0.035, -0.23, 0.5), (0.035, -0.5, 0.38), "Body"), ("Eye", cen, cen + V((0, -0.06, 0)), "Lens"), ("Flash", (0.205, -0.15, 0.865), (0.205, -0.17, 0.865), "FlashBox")]

    legs = []
    for i, (s, y, deg) in enumerate(((1, -0.1, -38), (1, 0.08, 2), (1, 0.2, 40), (-1, 0.2, 140), (-1, 0.08, 178), (-1, -0.1, 218))):
        d = V((math.cos(math.radians(deg)), math.sin(math.radians(deg)), 0))
        h = V((s * 0.25, y, 0.6))
        pts = [h, h + d * 0.24 + V((0, 0, 0.1)), h + d * 0.4 + V((0, 0, -0.27)), h + d * 0.43 + V((0, 0, -0.572))]
        n = ["Leg%d%s" % (i, k) for k in "ABC"]
        m.limb(pts, [0.045, 0.049, 0.043, 0.027], 6, n, SKIN)
        m.box(pts[3] + d * 0.027 + V((0, 0, 0.03)), (0.034, 0.012, 0.05), n[2], NAIL, rot=rz(deg + 90))
        bones += [(n[0], pts[0], pts[1], "Body"), (n[1], pts[1], pts[2], n[0]), (n[2], pts[2], pts[3], n[1])]
        legs.append((n, d, V((-d.y, d.x, 0))))

    def crawl(t, lift, swing, bob, tilt, jaw):
        s2 = math.sin(4 * PI * t)
        out = [("Body", [("roll", tilt * math.sin(2 * PI * t)), ("pitch", tilt)], (0, 0, bob * abs(s2))), ("Jaw", [("pitch", jaw * abs(s2))], (0, 0, 0)), ("Photo", [("pitch", 5 * s2)], (0, 0, 0))]
        for i, (n, d, side) in enumerate(legs):
            ph = (t + 0.5 * (i % 2)) % 1
            up = max(0.0, math.sin(2 * PI * ph))
            out += [(n[0], [("yaw", swing * math.cos(2 * PI * ph) * (1 if d.x > 0 else -1)), (side, -lift * up)], (0, 0, 0)), (n[1], [(side, lift * 0.45 * up)], (0, 0, 0))]
        return out

    def idle(t):
        s = math.sin(2 * PI * t)
        out = [("Body", [("roll", 1.5 * s)], (0, 0, 0.012 * s)), ("Jaw", [("pitch", 3 + 3 * s)], (0, 0, 0)), ("Photo", [("pitch", 3 * s)], (0, 0, 0)),
               ("Eye", [("yaw", 13 * math.sin(2 * PI * t + 0.7)), ("pitch", 6 * math.sin(4 * PI * t))], (0, 0, 0))]
        return out + [(n[1], [(side, -16 * bump((t + i * 0.31) % 1, 0, 0.14))], (0, 0, 0)) for i, (n, d, side) in enumerate(legs)]

    def aim(t):                                                   # rears up, eye wide, shivering while the flash charges
        q = math.sin(8 * PI * t)
        out = [("Body", [("pitch", -13), ("roll", 0.8 * q)], (0, 0.03, 0.05)), ("Lens", [], (0, -0.028 + 0.003 * q, 0)), ("Jaw", [("pitch", 16)], (0, 0, 0)), ("Photo", [("pitch", -8)], (0, 0.1, 0.02))]
        for i in (0, 5): out += [(legs[i][0][0], [(legs[i][2], -30 + 2 * q)], (0, 0, 0)), (legs[i][0][1], [(legs[i][2], -20)], (0, 0, 0))]
        return out

    def snap(t):                                                  # the shutter: kicks back, spits the picture out
        k, o = bump(t, 0.0, 0.5), bump(t, 0.15, 1.0)
        return [("Body", [("pitch", -16 * k + 10 * o)], (0, 0.07 * k - 0.04 * o, 0.02 * k)), ("Jaw", [("pitch", 20 * o)], (0, 0, 0)), ("Photo", [("pitch", 14 * o)], (0, 0.12 * k - 0.07 * o, 0)), ("Button", [], (0, 0.02 * k, 0))]

    build(m, A, bones, {"Idle": (2.6, idle), "Walk": (0.9, lambda t: crawl(t, 30, 15, 0.015, 2, 5)), "Chase": (0.5, lambda t: crawl(t, 40, 22, 0.03, 4, 14)), "Attack": (0.6, snap), "Aim": (0.6, aim)})


# ---------------------------------------------------------------- the microwave
def microwave_walker():
    A = Atlas(22)
    c = A.fill(0, 0, (0.6, 0.53, 0.44), 2, 1, grain=0.07); A.spots(c, (0.32, 0.1, 0.06), 26, (1, 5), 0.5)
    for x in A.r.integers(4, 120, 7): c[int(A.r.integers(0, 14)):int(A.r.integers(26, 60)), x:x + 3] *= (0.62, 0.36, 0.32)
    c[:3] *= 0.55; c[-3:] *= 0.55
    A.fill(2, 0, (0.1, 0.09, 0.08), grain=0.12)
    skin(A, 3, 0)
    f = A.fill(0, 1, (0.68, 0.46, 0.33), 2, 2, grain=0.04, blotch=0.04); human_face(f, (0.6, 0.4, 0.3)); f[:22] = np.array((0.2, 0.12, 0.07)) * (1 + A.r.standard_normal((22, 128)) * 0.25)[..., None]
    p = A.fill(2, 1, (0.52, 0.46, 0.39), 1, 2, grain=0.06)        # keypad, seen tall
    p[8:26, 8:56] = (0.04, 0.05, 0.04); p[12:22, 14:19] = p[12:22, 24:29] = p[12:22, 36:41] = p[12:22, 45:50] = (0.1, 0.55, 0.2)
    for r in range(5):
        for k in range(3): p[34 + r * 12:43 + r * 12, 9 + k * 16:22 + k * 16] = np.array((0.2, 0.18, 0.18)) * (0.8 + 0.4 * A.r.random())
    p[98:122, 10:54] = (0.62, 0.55, 0.46); p[98, 10:54] = p[121, 10:54] = p[98:122, 10] = p[98:122, 53] = (0.25, 0.2, 0.17)
    A.spots(p, (0.32, 0.1, 0.06), 8, (1, 4), 0.5)
    y, x = np.mgrid[0:64, 0:64] / 63.0                            # the lit wall behind the head
    g = A.cell(3, 1); g[:] = np.array((0.95, 0.72, 0.14)) * (1.05 - 0.75 * np.hypot(x - 0.5, y - 0.3))[..., None] * (1 + A.r.standard_normal((64, 64)) * 0.06)[..., None]
    A.fill(3, 2, (0.17, 0.1, 0.06), grain=0.3); A.fill(0, 3, (0.52, 0.47, 0.32)); A.fill(1, 3, (0.7, 0.52, 0.42)); A.fill(2, 3, (0.5, 0.36, 0.1), grain=0.08)
    SHELL, DARK, SKIN, FACE, KEYS, LIT, HAIR, PLATE, NAIL, INSIDE = (0, 0, 2, 1), (2, 0), (3, 0), (0, 1, 2, 2), (2, 1, 1, 2), (3, 1), (3, 2), (0, 3), (1, 3), (2, 3)

    m = Model("MicrowaveWalker")
    Z0, Z1, X0, X1, Y0, Y1 = 0.9, 1.4, -0.41, 0.41, -0.24, 0.24
    PX = 0.19                                                     # the keypad starts here
    walls = {"WallTop": ((0, 0, Z1 - 0.025), (X1 - X0, Y1 - Y0, 0.05)), "WallLow": ((0, 0, Z0 + 0.03), (X1 - X0, Y1 - Y0, 0.06)),
             "WallR": ((X0 + 0.02, 0, 1.155), (0.04, Y1 - Y0, 0.39)), "WallBack": (((X0 + PX) / 2 + 0.02, Y1 - 0.02, 1.155), (PX - X0 - 0.04, 0.04, 0.39))}
    for n, (at, size) in walls.items(): m.box(at, size, n, SHELL)
    m.box(((PX + X1) / 2, 0, 1.155), (X1 - PX, Y1 - Y0, 0.39), "Panel", SHELL)
    m.box(((PX + X1) / 2, Y0 - 0.004, 1.15), (X1 - PX - 0.02, 0.012, 0.42), "Panel", KEYS, fronts=KEYS)
    m.box((0, 0.0, Z1 + 0.012), (0.72, 0.4, 0.024), "Cap", SHELL, taper=0.94)
    m.box((0, 0, Z0 - 0.014), (0.7, 0.4, 0.028), "Under", DARK)
    # the window: a dark frame, nothing in it, and a lit box behind
    cx = (X0 + PX) / 2
    for n, at, size in (("FrameT", (cx, Y0 - 0.008, 1.335), (0.57, 0.03, 0.05)), ("FrameB", (cx, Y0 - 0.008, 0.975), (0.57, 0.03, 0.05)),
                        ("FrameR", (X0 + 0.047, Y0 - 0.008, 1.155), (0.055, 0.03, 0.31)), ("FrameL", (PX - 0.025, Y0 - 0.008, 1.155), (0.055, 0.03, 0.31))):
        m.box(at, size, n, DARK)
    m.box((cx + 0.02, Y1 - 0.045, 1.155), (0.55, 0.008, 0.385), "WallBack", LIT, slot=1, fronts=LIT)
    m.box((cx + 0.02, 0, Z1 - 0.053), (0.3, 0.2, 0.008), "WallTop", LIT, slot=1)
    m.box((cx + 0.02, -0.01, 0.964), (0.55, 0.4, 0.006), "WallLow", INSIDE)
    # a head on the turntable
    hc = V((cx + 0.015, -0.02, 1.15))
    m.tube([hc + V((0, 0, -0.175)), hc + V((0, 0, -0.16))], [0.185, 0.19], 14, "Plate", PLATE)
    prof = ((-0.158, 0.04, 0.045), (-0.135, 0.07, 0.078), (-0.09, 0.09, 0.098), (-0.03, 0.105, 0.112), (0.04, 0.112, 0.122), (0.1, 0.1, 0.115), (0.14, 0.07, 0.082), (0.158, 0.025, 0.03))
    K = 12
    m.loft([[hc + V((a * math.cos(2 * PI * (j + 0.5) / K), b * math.sin(2 * PI * (j + 0.5) / K) * (1.0 if j >= K / 2 else 0.95), z)) for j in range(K)] for z, a, b in prof], "Head", HAIR)
    plan(m, FACE, K * 7 + 2, (hc.x, hc.z), (0.26, 0.33), lambda q: q.y < hc.y - 0.012 and q.z > hc.z - 0.156)
    plan(m, SKIN, K * 7 + 2, (hc.x, hc.z), (0.5, 0.6), lambda q: q.y >= hc.y - 0.012 and q.z < hc.z - 0.03)
    m.loft([[hc + V(q) for q in ((-0.024, -0.1, -0.022), (0.024, -0.1, -0.022), (0.013, -0.1, 0.045), (-0.013, -0.1, 0.045))], [hc + V(q) for q in ((-0.015, -0.14, -0.018), (0.015, -0.14, -0.018), (0.006, -0.124, 0.03), (-0.006, -0.124, 0.03))]], "Nose", SKIN)
    for s, k in ((1, "L"), (-1, "R")): m.box(hc + V((s * 0.116, 0.0, 0.01)), (0.02, 0.045, 0.07), "Ear" + k, SKIN, chamfer=0.008)

    bones = [("Root", (0, 0, 0), (0, 0, 0.1), None), ("Body", (0, 0, Z0), (0, 0, Z1), "Root")]
    bones += [(n, V(at), V(at) + V((0, 0, 0.05)), "Body") for n, (at, _) in walls.items()]
    bones += [(n, (0, 0, z), (0, 0, z + 0.05), "Body") for n, z in (("Panel", 1.15), ("Cap", Z1), ("Under", Z0), ("FrameT", 1.33), ("FrameB", 0.97), ("FrameL", 1.15), ("FrameR", 1.15))]
    bones += [("Plate", hc + V((0, 0, -0.175)), hc + V((0, 0, -0.1)), "Body"), ("Head", hc + V((0, 0, -0.16)), hc, "Plate"), ("Nose", hc + V((0, -0.1, 0)), hc + V((0, -0.14, 0)), "Head")]
    bones += [("Ear" + k, hc + V((s * 0.11, 0, 0)), hc + V((s * 0.13, 0, 0)), "Head") for s, k in ((1, "L"), (-1, "R"))]
    for s, k in ((1, "L"), (-1, "R")):
        leg(m, bones, k, "Body", V((s * 0.15, 0, 0.9)), V((s * 0.215, -0.05, 0.49)), V((s * 0.23, 0.04, 0.095)), (0.098, 0.056, 0.036), SKIN, NAIL, V((s * 0.18, -1, 0)).normalized(), 1.12)

    turn = lambda t, rounds=1: ("Plate", [("yaw", 360 * rounds * t)], (0, 0, 0))

    def idle(t):
        s = math.sin(2 * PI * t)
        return [("Body", [("roll", 1.6 * s)], (0, 0, 0.008 * s)), turn(t), ("ThighL", [("roll", -1.6 * s)], (0, 0, 0)), ("ThighR", [("roll", -1.6 * s)], (0, 0, 0)), ("FootR", [("pitch", -12 * bump(t, 0.55, 0.7))], (0, 0, 0))]

    def cook(t):                                                  # planted wide, humming, the head glued to whoever it looks at
        q = math.sin(6 * PI * t)
        return [("Body", [("pitch", 5), ("roll", 0.9 * q)], (0, 0, -0.035 + 0.004 * q)), ("Head", [("pitch", 8 + 3 * q)], (0, 0, 0)),
                ("ThighL", [("roll", -10), ("pitch", -20)], (0, 0, 0)), ("ThighR", [("roll", 10), ("pitch", -20)], (0, 0, 0)), ("ShinL", [("pitch", 30), ("roll", 5)], (0, 0, 0)), ("ShinR", [("pitch", 30), ("roll", -5)], (0, 0, 0)), ("FootL", [("pitch", -15), ("roll", 5)], (0, 0, 0)), ("FootR", [("pitch", -15), ("roll", -5)], (0, 0, 0))]

    def ding(t):
        k = bump(t, 0.0, 0.6)
        return [("Body", [("pitch", 24 * k)], (0, -0.08 * k, 0.05 * k)), turn(t), ("Head", [("pitch", 14 * k)], (0, -0.03 * k, 0)), ("ThighL", [("pitch", -24 * k)], (0, 0, 0)), ("ThighR", [("pitch", -24 * k)], (0, 0, 0))]

    build(m, A, bones, {"Idle": (3.0, idle), "Walk": (1.0, lambda t: stride(t, 24, 0.03, 4, 3) + [turn(t)]), "Chase": (0.62, lambda t: stride(t, 34, 0.05, 6, 8) + [turn(t)]), "Attack": (0.7, ding), "Cook": (0.8, cook)})


# ---------------------------------------------------------------- the vacuum
def vacuum_beast():
    A = Atlas(23)
    c = A.fill(0, 0, (0.55, 0.12, 0.1), 2, 1, grain=0.06); A.spots(c, (0.28, 0.07, 0.06), 34, (1, 5), 0.35); A.spots(c, (0.72, 0.4, 0.34), 10, (1, 2), 0.6)
    g = A.fill(2, 0, (0.36, 0.35, 0.34), grain=0.08); A.spots(g, (0.2, 0.17, 0.15), 14, (1, 5), 0.4)
    skin(A, 3, 0)
    h = A.fill(0, 1, (0.44, 0.42, 0.39), 1, 1, grain=0.06); yy = np.mgrid[0:64, 0:64][0]; h[(yy % 16) < 5] *= 0.42; h[(yy % 16) == 9] *= 1.25
    A.fill(1, 1, (0.08, 0.07, 0.07)); A.fill(2, 1, (0.8, 0.74, 0.55), grain=0.08); A.fill(3, 1, (0.56, 0.16, 0.15), grain=0.08)
    A.fill(0, 2, (0.7, 0.52, 0.42)); A.fill(1, 2, (1.0, 0.25, 0.08), grain=0.04)
    w = A.fill(2, 2, (0.2, 0.2, 0.2)); rr = np.hypot(yy - 31.5, yy.T - 31.5); w[rr < 22] = (0.42, 0.41, 0.4); w[rr < 7] = (0.14, 0.13, 0.13)
    RED, GREY, SKIN, HOSE, DARK, TOOTH, LIP, NAIL, LAMP, WHEEL = (0, 0, 2, 1), (2, 0), (3, 0), (0, 1), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2)

    m = Model("VacuumBeast")
    out8 = [(1, -0.5), (1, 0.4), (0.62, 1), (-0.62, 1), (-1, 0.4), (-1, -0.5), (-0.7, -1), (0.7, -1)]
    sect = lambda y, w, zc, h: [V((x * w, y, zc + z * h)) for x, z in out8]
    m.loft([sect(0.42, 0.17, 0.6, 0.1), sect(0.33, 0.25, 0.62, 0.15), sect(0.02, 0.29, 0.64, 0.18), sect(-0.26, 0.26, 0.6, 0.14), sect(-0.4, 0.17, 0.55, 0.075)], "Body", RED)
    m.loft([sect(0.46, 0.2, 0.47, 0.05), sect(0.34, 0.3, 0.47, 0.06), sect(-0.3, 0.31, 0.47, 0.06), sect(-0.47, 0.2, 0.47, 0.045)], "Tray", GREY)
    m.loft([sect(0.41, 0.15, 0.735, 0.035), sect(0.14, 0.17, 0.835, 0.035)], "Cover", GREY)
    for i in range(4): m.box((0, 0.045 - i * 0.045, 0.822), (0.26, 0.02, 0.02), "Vent%d" % i, DARK)
    m.box((0.13, 0.25, 0.835), (0.06, 0.05, 0.024), "Lamp", LAMP, slot=1, rot=rx(-20))
    for s, k in ((1, "L"), (-1, "R")):
        m.tube([(s * 0.27, 0.27, 0.6), (s * 0.345, 0.27, 0.6)], 0.15, 12, "Wheel" + k, WHEEL)
        plan(m, WHEEL, 2, (0.27, 0.6), (0.32, 0.32), axes=(1, 2))
    m.tube([(0, -0.25, 0.7), (0, -0.265, 0.79)], [0.095, 0.085], 8, "Collar", GREY)
    pts = [V(p) for p in ((0, -0.262, 0.77), (0, -0.25, 0.89), (0, -0.2, 1.0), (0, -0.14, 1.11), (0, -0.115, 1.23), (0, -0.155, 1.345), (0, -0.25, 1.42), (0, -0.37, 1.43), (0, -0.47, 1.38))]
    neck = ["Neck%d" % i for i in range(8)]
    m.limb(pts, [0.066, 0.064, 0.062, 0.06, 0.058, 0.057, 0.056, 0.055, 0.054], 8, neck, HOSE)
    # the nozzle: a roof, a jaw, a grin between them that bows up at the ends
    flat = lambda y, w, z0, z1, lift=0.0: [V((x, y, z)) for x, z in ((-w, z0 + lift), (-w * 0.4, z0), (w * 0.4, z0), (w, z0 + lift), (w * 0.92, z1), (w * 0.35, z1 + 0.025), (-w * 0.35, z1 + 0.025), (-w * 0.92, z1))]
    N = V((0, -0.47, 1.36))
    m.loft([flat(-0.45, 0.06, 1.335, 1.4), flat(-0.6, 0.2, 1.345, 1.42), flat(-0.74, 0.285, 1.345, 1.385, 0.012)], "Head", GREY)
    m.loft([[V((x, y, z)) for x, z in ((-w, z0), (w, z0), (w * 0.95, z1), (-w * 0.95, z1))] for y, w, z0, z1 in ((-0.47, 0.06, 1.24, 1.27), (-0.6, 0.18, 1.2, 1.23), (-0.72, 0.255, 1.195, 1.225))], "Jaw", GREY)
    m.box((0, -0.5, 1.302), (0.17, 0.03, 0.085), "Throat", DARK)
    m.box((0, -0.735, 1.339), (0.5, 0.03, 0.02), "LipUp", LIP, chamfer=0.006); m.box((0, -0.715, 1.231), (0.47, 0.03, 0.02), "LipLow", LIP, chamfer=0.006)
    teeth(m, "TeethUp", TOOTH, -0.225, 0.225, 10, -0.722, 1.331, 0.046, False, 0.022, 0.03)
    teeth(m, "TeethLow", TOOTH, -0.21, 0.21, 10, -0.704, 1.239, 0.04, True, 0.022, 0.03)
    for s, k in ((1, "L"), (-1, "R")):
        m.box((s * 0.235, -0.71, 1.285), (0.022, 0.03, 0.1), "Corner" + k, LIP)
        a, b = V((s * 0.075, -0.49, 0)), V((s * 0.225, -0.695, 0))
        t = (b - a).cross(V((0, 0, 1))).normalized() * 0.008
        m.loft([[p + q + V((0, 0, z)) for p, q in ((a, -t), (b, -t), (b, t), (a, t))] for z in (1.235, 1.345)], "Cheek" + k, DARK)

    bones = [("Root", (0, 0, 0), (0, 0, 0.1), None), ("Body", (0, 0, 0.5), (0, 0, 0.8), "Root")]
    bones += [(n, p, V(p) + V((0, 0, 0.05)), "Body") for n, p in (("Tray", (0, 0, 0.45)), ("Cover", (0, 0.3, 0.76)), ("Lamp", (0.13, 0.25, 0.83)), ("WheelL", (0.3, 0.27, 0.6)), ("WheelR", (-0.3, 0.27, 0.6)), ("Collar", (0, -0.25, 0.7)))]
    bones += [("Vent%d" % i, (0, 0.045 - i * 0.045, 0.8), (0, 0.045 - i * 0.045, 0.85), "Body") for i in range(4)]
    bones += [(n, pts[i], pts[i + 1], neck[i - 1] if i else "Body") for i, n in enumerate(neck)]
    bones += [("Head", N, N + V((0, -0.2, 0)), neck[-1]), ("Throat", (0, -0.5, 1.3), (0, -0.55, 1.3), "Head"), ("Jaw", (0, -0.48, 1.28), (0, -0.7, 1.21), "Head"), ("LipUp", (0, -0.73, 1.34), (0, -0.78, 1.34), "Head"), ("LipLow", (0, -0.71, 1.23), (0, -0.76, 1.23), "Jaw"),
              ("TeethUp", (0, -0.72, 1.33), (0, -0.72, 1.28), "Head"), ("TeethLow", (0, -0.7, 1.24), (0, -0.7, 1.28), "Jaw"), ("CornerL", (0.235, -0.68, 1.33), (0.235, -0.68, 1.25), "Head"), ("CornerR", (-0.235, -0.68, 1.33), (-0.235, -0.68, 1.25), "Head"),
              ("CheekL", (0.15, -0.6, 1.33), (0.15, -0.6, 1.25), "Head"), ("CheekR", (-0.15, -0.6, 1.33), (-0.15, -0.6, 1.25), "Head")]
    legs = []
    for i, (s, f) in enumerate(((1, 1), (-1, 1), (1, -1), (-1, -1))):            # f: front pair
        tag = "%s%s" % ("F" if f > 0 else "B", "L" if s > 0 else "R")
        hip, knee, ankle = V((s * 0.22, -0.24 * f, 0.49)), V((s * 0.47, -0.36 * f, 0.47)), V((s * 0.5, -0.4 * f, 0.075))
        d = V((s * 0.25, -0.12 * f, 0)).normalized()
        n = leg(m, bones, tag, "Body", hip, knee, ankle, (0.074, 0.05, 0.034), SKIN, NAIL, V((s * 0.45, -1, 0)).normalized(), 0.95)
        legs.append((n, d, V((-d.y, d.x, 0))))

    def swan(t, sway):                                            # the neck drifting like a snake's
        return [(n, [("yaw", sway * math.sin(2 * PI * t - i * 0.55)), ("pitch", 1.6 * math.sin(2 * PI * t - i * 0.4))], (0, 0, 0)) for i, n in enumerate(neck)]

    def trot(t, lift, swing, bob, sway, jaw):
        s2 = math.sin(4 * PI * t)
        out = [("Body", [("roll", 3 * math.sin(2 * PI * t)), ("yaw", 3 * math.cos(2 * PI * t))], (0, 0, bob * abs(s2))), ("Jaw", [("pitch", jaw * abs(s2))], (0, 0, 0))] + swan(t, sway)
        for i, (n, d, side) in enumerate(legs):
            ph = (t + (0.5 if i in (1, 2) else 0)) % 1
            up = max(0.0, math.sin(2 * PI * ph))
            out += [(n[0], [("yaw", swing * math.cos(2 * PI * ph) * (1 if d.x > 0 else -1)), (side, -lift * up)], (0, 0, 0)), (n[1], [(side, lift * 0.7 * up)], (0, 0, 0))]
        return out

    def idle(t):
        s = math.sin(2 * PI * t)
        return [("Body", [("roll", 1.2 * s)], (0, 0, 0.008 * s)), ("Jaw", [("pitch", 3 + 3 * s)], (0, 0, 0)), ("Head", [("roll", 7 * math.sin(2 * PI * t + 1))], (0, 0, 0))] + swan(t, 4)

    def reach(k, q):                                              # the neck thrown down and out, mouth open
        bend = (26, 30, 20, 4, -14, -24, -24, -14)
        return [(n, [("pitch", b * k), ("yaw", 2.5 * q)], (0, 0, 0)) for n, b in zip(neck, bend)] + [("Head", [("pitch", -6 * k), ("roll", 4 * q)], (0, 0, 0)), ("Jaw", [("pitch", 26 * k + 4 * q)], (0, 0, 0))]

    def suck(t):
        q = math.sin(6 * PI * t)
        return [("Body", [("pitch", 5), ("roll", 1.2 * q)], (0, -0.02 + 0.008 * q, 0))] + reach(1.0, q)

    def bite(t):
        k = bump(t, 0.05, 0.75)
        return [("Body", [("pitch", 9 * k)], (0, -0.1 * k, 0))] + reach(0.75 * k, 0)

    build(m, A, bones, {"Idle": (2.8, idle), "Walk": (0.95, lambda t: trot(t, 22, 17, 0.015, 5, 4)), "Chase": (0.55, lambda t: trot(t, 30, 25, 0.03, 8, 14)), "Attack": (0.65, bite), "Suck": (0.7, suck)})


# ---------------------------------------------------------------- the clock
def clock_man():
    A = Atlas(24)
    yy, xx = np.mgrid[0:64, 0:128]
    c = A.fill(0, 0, (0.27, 0.13, 0.075), 2, 1, grain=0.08, blotch=0.05); c *= (1 + 0.16 * np.sin(xx * 0.55 + 2.2 * np.sin(yy * 0.07 + xx * 0.04)))[..., None]; A.spots(c, (0.12, 0.06, 0.04), 10, (1, 4), 0.5)
    c[:3] *= 1.5; c[-3:] *= 0.5
    A.fill(2, 0, (0.13, 0.065, 0.04), grain=0.12); skin(A, 3, 0, (0.7, 0.52, 0.45))
    f = A.fill(0, 1, (0.73, 0.68, 0.53), 2, 2, grain=0.035, blotch=0.04)         # the dial, the face in the middle of it
    y, x = (np.mgrid[0:128, 0:128] - 63.5) / 63.5
    r, a = np.hypot(x, y), np.arctan2(y, x)
    f[(r > 0.76) & (r < 0.9) & (abs(((a / (2 * PI) * 12) + 0.5) % 1 - 0.5) < 0.07)] = (0.08, 0.06, 0.05)
    f[(r > 0.93)] = (0.42, 0.33, 0.14)
    inner = f[22:106, 22:106]; q = r[22:106, 22:106] < 0.62; inner[q] = np.array((0.74, 0.6, 0.5)) * (1 + A.r.standard_normal(int(q.sum())) * 0.03)[:, None]
    human_face(inner, (0.6, 0.45, 0.38), 0.92)
    A.fill(2, 1, (0.5, 0.38, 0.15), grain=0.1)                    # brass
    u = A.fill(3, 1, (0.3, 0.19, 0.13), grain=0.18); A.spots(u, (0.45, 0.2, 0.09), 24, (1, 4), 0.5)
    A.fill(2, 2, (1.0, 0.74, 0.32), grain=0.04); A.fill(3, 2, (0.72, 0.56, 0.47)); A.fill(0, 3, (0.4, 0.24, 0.12), grain=0.1)
    WOOD, DARK, SKIN, DIAL, BRASS, RUST, LAMP, NAIL, LINING = (0, 0, 2, 1), (2, 0), (3, 0), (0, 1, 2, 2), (2, 1), (3, 1), (2, 2), (3, 2), (0, 3)

    m = Model("ClockMan")
    m.box((0, 0, 0.6), (0.62, 0.42, 0.1), "Plinth", WOOD, taper=0.94); m.box((0, 0, 0.67), (0.56, 0.38, 0.05), "Plinth", WOOD, taper=0.94)
    m.box((0, 0, 0.545), (0.5, 0.32, 0.02), "Under", DARK)
    lo, hi = 0.695, 1.345
    mid, tall = (lo + hi) / 2, hi - lo
    # the case: four walls and a door, so there is room for somebody inside
    m.box((0, 0.155, mid), (0.5, 0.03, tall), "CaseBack", WOOD); m.box((0, 0.137, mid), (0.44, 0.006, tall), "CaseBack", LINING)
    for s, k in ((1, "L"), (-1, "R")): m.box((s * 0.237, 0, mid), (0.026, 0.28, tall), "Case" + k, WOOD)
    door = {"DoorT": ((0, -0.155, hi - 0.035), (0.5, 0.03, 0.07)), "DoorB": ((0, -0.155, lo + 0.035), (0.5, 0.03, 0.07)), "DoorL": ((0.218, -0.155, mid), (0.064, 0.03, tall - 0.14)), "DoorR": ((-0.218, -0.155, mid), (0.064, 0.03, tall - 0.14))}
    for n, (at, size) in door.items(): m.box(at, size, n, WOOD)
    m.ball((-0.215, -0.18, mid), (0.014, 0.014, 0.014), 6, 4, "Pull", BRASS)
    bars = [("Bar%d" % i, -0.13 + i * 0.065) for i in range(5)]
    for n, x in bars: m.tube([(x, -0.12, lo + 0.01), (x, -0.12, hi - 0.01)], 0.0085, 5, n, RUST)
    for n, z in (("RailT", hi - 0.17), ("RailB", lo + 0.14)): m.box((0, -0.12, z), (0.44, 0.012, 0.022), n, RUST)
    m.box((0.1, -0.133, lo + 0.27), (0.055, 0.022, 0.07), "Lock", RUST)
    m.box((0, 0.02, hi - 0.012), (0.12, 0.08, 0.02), "Bulb", LAMP, slot=1)
    m.box((0, 0.09, 1.16), (0.012, 0.008, 0.32), "Rod", BRASS)
    m.tube([(0, 0.103, 0.98), (0, 0.08, 0.98)], 0.062, 10, "Bob", BRASS)
    # the hood
    m.box((0, 0, 1.365), (0.66, 0.44, 0.045), "Shelf", WOOD, taper=0.96)
    m.box((0, 0.02, 1.6), (0.54, 0.34, 0.43), "Hood", WOOD)
    m.box((0, 0, 1.83), (0.66, 0.44, 0.035), "Cornice", WOOD)
    roof = [(-0.34, 1.847), (0.34, 1.847), (0.33, 1.885), (0.2, 1.955), (0.0, 2.02), (-0.2, 1.955), (-0.33, 1.885)]
    m.loft([[V((x, y, z)) for x, z in roof] for y in (0.2, -0.21)], "Roof", WOOD)
    for s, k in ((1, "L"), (-1, "R")):
        x = s * 0.29
        m.tube([(x, -0.175, 1.387), (x, -0.175, 1.43), (x, -0.175, 1.45), (x, -0.175, 1.6), (x, -0.175, 1.76), (x, -0.175, 1.785), (x, -0.175, 1.813)], [0.03, 0.03, 0.02, 0.025, 0.02, 0.03, 0.03], 8, "Column" + k, WOOD)
    fc = V((0, -0.15, 1.605))
    disc = lambda rad, y, n=20: [V((fc.x + rad * math.cos(2 * PI * j / n), y, fc.z + rad * math.sin(2 * PI * j / n))) for j in range(n)]
    m.loft([disc(0.205, -0.14), disc(0.205, -0.172), disc(0.195, -0.176)], "Dial", BRASS)
    m.uvs[-1] = [Model.uv(DIAL, 0.5 + 0.5 * math.cos(2 * PI * j / 20), 0.5 + 0.5 * math.sin(2 * PI * j / 20)) for j in range(20)]
    m.loft([disc(0.128, -0.17), disc(0.118, -0.196), disc(0.08, -0.212), disc(0.03, -0.218)], "Visage", DIAL)
    plan(m, DIAL, 20 * 3 + 2, (fc.x, fc.z), (0.41, 0.41))
    m.loft([[fc + V(q) for q in ((-0.021, -0.055, -0.026), (0.021, -0.055, -0.026), (0.011, -0.055, 0.03), (-0.011, -0.055, 0.03))], [fc + V(q) for q in ((-0.013, -0.094, -0.021), (0.013, -0.094, -0.021), (0.005, -0.076, 0.02), (-0.005, -0.076, 0.02))]], "Nose", SKIN)
    hands = (("Hour", 108, 0.17), ("Minute", 202, 0.27), ("Second", -14, 0.27))
    for i, (n, deg, ln) in enumerate(hands):
        rot, yy0 = ry(-deg), -0.181 - 0.0
        u0 = rot @ V((1, 0, 0))
        start = 0.132                                             # they grow out from beside the face, like thorns
        at = lambda d: V((fc.x, yy0 - 0.006 * i, fc.z)) + u0 * d
        m.box(at(start + (ln - start) / 2), (ln - start, 0.008, 0.013), n, RUST, rot=rot)
        up = rot @ V((0, 0, 1))
        m.loft([[at(ln - 0.005) + up * w + V((0, y, 0)) for w, y in ((-0.026, -0.005), (0.026, -0.005), (0.026, 0.005), (-0.026, 0.005))][::-1], [at(ln + 0.065) + up * w + V((0, y, 0)) for w, y in ((-0.002, -0.003), (0.002, -0.003), (0.002, 0.003), (-0.002, 0.003))][::-1]], n + "Tip", RUST)
    # one arm out of the hood, its hand over the mouth
    arm = [V((-0.2, -0.13, 1.46)), V((-0.255, -0.36, 1.415)), V((-0.105, -0.315, 1.5))]
    m.tube([arm[0], arm[0].lerp(arm[1], 0.5), arm[1]], [0.04, 0.04, 0.033], 7, "ArmUp", SKIN)
    m.ball(arm[1], (0.035, 0.035, 0.035), 7, 4, "ArmLow", SKIN)
    m.tube([arm[1], arm[1].lerp(arm[2], 0.4), arm[2]], [0.033, 0.034, 0.024], 7, "ArmLow", SKIN)
    d = V((0.72, 0.22, 0.42)).normalized()
    across = V((-0.5, 0, 0.86)); across = (across - d * across.dot(d)).normalized()
    out = across.cross(d).normalized()
    if out.y > 0: out = -out
    basis = Matrix((across, d, across.cross(d))).transposed()
    m.box(arm[2] + d * 0.042, (0.07, 0.095, 0.03), "Hand", SKIN, rot=basis, chamfer=0.01)
    fingers = []
    for i in range(5):
        thumb = i == 4
        dd = (d + across * ((i - 1.5) * 0.12 if not thumb else 0.95)).normalized()
        p0 = arm[2] + (d * 0.085 + across * (i - 1.5) * 0.0185 if not thumb else d * 0.03 + across * 0.034)
        ln = (0.07, 0.082, 0.086, 0.076, 0.062)[i]
        p1, p2 = p0 + dd * ln * 0.55 + out * 0.008, p0 + dd * ln - out * 0.004
        n = "F%d" % i
        m.limb([p0, p1, p2], [0.0105, 0.0098, 0.0075], 5, [n + "A", n + "B"], SKIN)
        fingers.append((n, p0, p1, p2))

    bones = [("Root", (0, 0, 0), (0, 0, 0.1), None), ("Body", (0, 0, 0.55), (0, 0, 1.3), "Root")]
    solid = {"Plinth": 0.6, "Under": 0.54, "CaseBack": 1.0, "CaseL": 1.0, "CaseR": 1.0, "Bulb": 1.33, "Shelf": 1.36, "RailT": 1.1, "RailB": 0.8, "Lock": 0.95}
    bones += [(n, (0, 0, z), (0, 0, z + 0.05), "Body") for n, z in solid.items()] + [(n, (x, -0.12, lo), (x, -0.12, hi), "Body") for n, x in bars]
    bones += [("Door", (0.25, -0.14, lo), (0.25, -0.14, hi), "Body")] + [(n, V(at), V(at) + V((0, 0, 0.05)), "Door") for n, (at, _) in door.items()] + [("Pull", (-0.215, -0.17, mid), (-0.215, -0.2, mid), "DoorR")]
    bones += [("Rod", (0, 0.09, 1.32), (0, 0.09, 1.0), "Body"), ("Bob", (0, 0.09, 0.98), (0, 0.09, 0.93), "Rod")]
    bones += [("Hood", (0, 0, 1.385), (0, 0, 1.8), "Body")] + [(n, p, V(p) + V((0, 0, 0.05)), "Hood") for n, p in (("Cornice", (0, 0, 1.83)), ("Roof", (0, 0, 1.85)), ("ColumnL", (0.29, -0.175, 1.39)), ("ColumnR", (-0.29, -0.175, 1.39)), ("Dial", (0, -0.14, 1.605)))]
    bones += [("Visage", fc, fc + V((0, -0.05, 0)), "Dial"), ("Nose", fc + V((0, -0.055, 0)), fc + V((0, -0.09, 0)), "Visage")]
    for n, deg, ln in hands: bones += [(n, fc, fc + ry(-deg) @ V((0.1, 0, 0)), "Dial"), (n + "Tip", fc + ry(-deg) @ V((ln, 0, 0)), fc + ry(-deg) @ V((ln + 0.06, 0, 0)), n)]
    bones += [("ArmUp", arm[0], arm[1], "Hood"), ("ArmLow", arm[1], arm[2], "ArmUp"), ("Hand", arm[2], arm[2] + d * 0.09, "ArmLow")]
    for n, p0, p1, p2 in fingers: bones += [(n + "A", p0, p1, "Hand"), (n + "B", p1, p2, n + "A")]
    for s, k in ((1, "L"), (-1, "R")):
        leg(m, bones, k, "Body", V((s * 0.13, 0, 0.55)), V((s * 0.15, -0.035, 0.32)), V((s * 0.155, 0.035, 0.09)), (0.078, 0.052, 0.036), SKIN, NAIL, V((s * 0.2, -1, 0)).normalized(), 1.1)

    tick = lambda t, amp=11, n=1: ("Rod", [("roll", amp * math.sin(2 * PI * n * t))], (0, 0, 0))

    def grab(k, q=0.0):                                           # the arm off the mouth and out in front, fingers spread
        out = [("ArmUp", [("yaw", 12 * k), ("pitch", 14 * k)], (0, 0, 0)), ("ArmLow", [("yaw", -52 * k), ("pitch", -14 * k + 3 * q)], (0, 0, 0)), ("Hand", [("yaw", -20 * k), ("pitch", 10 * q)], (0, 0, 0))]
        return out + [(n + "B", [("yaw", (-26 + 12 * q) * k)], (0, 0, 0)) for n, *_ in fingers]

    def idle(t):
        s = math.sin(2 * PI * t)
        return [("Body", [("roll", 0.7 * s)], (0, 0, 0)), tick(t, 11, 2), ("Second", [("roll", 5 * math.sin(4 * PI * t))], (0, 0, 0)), ("F1B", [("yaw", 5 * s)], (0, 0, 0)), ("F2B", [("yaw", 5 * s)], (0, 0, 0))]

    walk = lambda t, reach, hop, sway, lean, arm_out: stride(t, reach, hop, sway, lean) + [tick(t, 18)] + grab(arm_out, math.sin(2 * PI * t))
    frozen = lambda t: [("Hood", [("yaw", -3)], (0, 0, 0)), ("Body", [("roll", 1.5)], (0, 0, 0)), ("ThighL", [("pitch", -7)], (0, 0, 0)), ("ThighR", [("pitch", 6)], (0, 0, 0))]

    def catch(t):                                                 # the door flies open and the arm hauls somebody in
        k, o = bump(t, 0.0, 0.7), bump(t, 0.1, 1.0)
        return [("Body", [("pitch", 13 * k)], (0, -0.06 * k, 0)), ("Door", [("yaw", 112 * o)], (0, 0, 0)), ("ThighL", [("pitch", -13 * k)], (0, 0, 0)), ("ThighR", [("pitch", -13 * k)], (0, 0, 0)), tick(t, 25)] + grab(1.0 - 0.6 * o)

    def jail(t):                                                  # rocking on its feet, pleased, somebody rattling the bars
        s = math.sin(2 * PI * t)
        return [("Body", [("roll", 4 * s)], (0, 0, 0.01 * abs(s))), ("ThighL", [("roll", -4 * s)], (0, 0, 0)), ("ThighR", [("roll", -4 * s)], (0, 0, 0)), tick(t, 24, 2), ("Hour", [("roll", 9 * math.sin(4 * PI * t))], (0, 0, 0)), ("Minute", [("roll", -12 * math.sin(4 * PI * t))], (0, 0, 0)), ("Door", [("yaw", 2.5 * abs(math.sin(6 * PI * t)))], (0, 0, 0))]

    build(m, A, bones, {"Idle": (2.0, idle), "Walk": (0.9, lambda t: walk(t, 30, 0.02, 6, 3, 0.5)), "Chase": (0.42, lambda t: walk(t, 44, 0.04, 9, 9, 1.0)), "Attack": (0.7, catch), "Frozen": (1.0, frozen), "Jail": (1.2, jail)})


for name, make in (("SnapCamera", snap_camera), ("MicrowaveWalker", microwave_walker), ("VacuumBeast", vacuum_beast), ("ClockMan", clock_man)):
    if not kit.ONLY or name in kit.ONLY: make()
