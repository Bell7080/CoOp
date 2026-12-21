# The v0.25 shop (2026-12-21 plan): low-poly PS1 props made from primitives, one FBX each, plus the HUD icons of the
# new consumables. Same conventions as make_shop.py / make_shop_items.py (front faces Blender -Y, origin under the
# model's centre unless said otherwise, material slots mapped by ElecMoleShop.cs ShopMat).
#   Item*            the shelf goods: 10 character upgrades, 9 monster counters, 4 ship upgrades
#   GadgetMat        the overvoltage mat laid out on the floor
#   CasinoBulb       one marquee bulb (only its glass: Unity lights each one on its own)
#   CasinoRouletteStand / Pegs / Flap / Button   the spinning wheel's stand, the pegs and hub that turn with the
#                    wheel (origin at the wheel's centre), the pointer flap (origin at its hinge), a bet button cap
#   CasinoSlotBody / Reel / Lever                the 777 machine; the reel's origin is its axle centre, the lever's
#                    its pivot. Reel stops: symbol k faces the window when the reel turns k * 18 degrees (SlotMachine.cs)
#   CasinoPusherBody / Plate / Cell              the battery-cell pusher, its moving plate, one button cell
# usage: blender --background --python make_casino.py -- <model_dir> <icon_dir>
import sys, os, math
from mathutils import Vector, Matrix
here = os.path.dirname(os.path.abspath(__file__))
source = open(os.path.join(here, "make_shop_items.py"), encoding="utf-8").read()
exec(compile(source[:source.index("# ---- big tank")], "make_shop_items.py", "exec"))

def turn(first, angle, axis="X", about=(0, 0, 0)):
    """Rotate every part made since parts[first] about a world axis through `about`."""
    pivot = Matrix.Translation(Vector(about))
    m = pivot @ Matrix.Rotation(angle, 4, axis) @ pivot.inverted()
    for ob in parts[first:]:
        ob.matrix_world = m @ ob.matrix_world

def seven(loc, h, m):
    """A chunky 7 facing -Y, `h` tall."""
    x, y, z = loc
    box((x, y, z + h * 0.4), (h * 0.62, h * 0.12, h * 0.2), m)
    box((x + h * 0.04, y, z - h * 0.08), (h * 0.2, h * 0.12, h * 0.82), m, rot=(0, math.radians(-24), 0))

def cherry(loc, h, m="Red"):
    x, y, z = loc
    for s in (-1, 1): sphere((x + s * h * 0.2, y, z - h * 0.18), h * 0.24, m, seg=8, rings=5)
    for s in (-1, 1): cyl((x + s * h * 0.1, y, z + h * 0.15), h * 0.035, h * 0.5, "Green", rot=(0, s * math.radians(22), 0), verts=5)
    box((x + h * 0.06, y, z + h * 0.42), (h * 0.28, h * 0.06, h * 0.1), "Green", rot=(0, math.radians(-15), 0))

def bell(loc, h, m="Gold"):
    x, y, z = loc
    cone((x, y, z + h * 0.08), h * 0.38, h * 0.62, m, verts=10, r2=h * 0.16)
    sphere((x, y, z + h * 0.38), h * 0.17, m, seg=8, rings=5)
    cyl((x, y, z - h * 0.25), h * 0.42, h * 0.06, m, verts=10)
    sphere((x, y, z - h * 0.34), h * 0.08, "Dark", seg=6, rings=4)

def cell_battery(loc, h, m="Green"):
    x, y, z = loc
    box((x, y, z - h * 0.05), (h * 0.36, h * 0.16, h * 0.72), m, bevel=h * 0.03)
    box((x, y, z + h * 0.36), (h * 0.16, h * 0.16, h * 0.1), "Chrome")
    box((x, y - h * 0.09, z - h * 0.05), (h * 0.36, h * 0.02, h * 0.14), "Label")

def bar(loc, h):
    x, y, z = loc
    box((x, y, z), (h * 0.8, h * 0.12, h * 0.36), "Dark", bevel=h * 0.04)
    box((x, y - h * 0.065, z), (h * 0.62, h * 0.02, h * 0.12), "White")

def symbol(kind, loc, h):
    if kind == "Seven": seven(loc, h, "Red")
    elif kind == "Cherry": cherry(loc, h)
    elif kind == "Bell": bell(loc, h)
    elif kind == "Battery": cell_battery(loc, h)
    elif kind == "Bolt": bolt(loc, h * 0.9, "Yellow")
    else: bar(loc, h)

def lamp_dot(loc, r):
    sphere(loc, r, "LampA", seg=8, rings=5)

# ============================================================== character upgrades
# ---- turbo suction motor: a motor with a fan cage and a bolt badge ----
reset()
cyl((0, 0.02, 0.09), 0.07, 0.13, "Steel", rot=LIE, verts=12, bevel=0.006)
for k in range(5): torus((0, -0.02 + k * 0.022, 0.09), 0.072, 0.004, "Dark", rot=LIE, seg=12, minor_seg=4)
cyl((0, -0.06, 0.09), 0.064, 0.012, "Chrome", rot=LIE, verts=12)
for k in range(6):                                                                 # fan blades in a cage
    first = len(parts)
    box((0, -0.072, 0.09 + 0.032), (0.022, 0.006, 0.06), "Red")
    turn(first, math.tau * k / 6, "Y", (0, -0.072, 0.09))
torus((0, -0.075, 0.09), 0.064, 0.004, "Chrome", rot=LIE, seg=14, minor_seg=4)
box((0, 0.02, 0.018), (0.12, 0.1, 0.036), "Dark", bevel=0.004)                      # feet
box((0, 0.02, 0.17), (0.05, 0.05, 0.03), "Yellow", bevel=0.004)
bolt((0, -0.004, 0.17), 0.026, "Dark")
export("ItemTurbo")

# ---- stretchy nose: a pink nose on a coiled spring, on a little stand ----
reset()
cyl((0, 0.04, 0.012), 0.06, 0.024, "Dark", verts=12)
box((0, 0.04, 0.06), (0.024, 0.024, 0.08), "Steel")
for k in range(8): torus((0, -0.005 - k * 0.012, 0.11), 0.028, 0.004, "Chrome", rot=LIE, seg=10, minor_seg=4)
cone((0, 0.03, 0.11), 0.03, 0.05, "Skin", rot=LIE, verts=10, r2=0.036)
cone((0, -0.115, 0.11), 0.03, 0.04, "Skin", rot=LIE, verts=10, r2=0.022)
sphere((0, -0.14, 0.11), 0.026, "Pink", seg=10, rings=6)
export("ItemLongNose")

# ---- mole eyes: night goggles with green lenses ----
reset()
box((0, 0.02, 0.03), (0.16, 0.08, 0.02), "Dark", bevel=0.004)                      # the strap, folded
for s in (-1, 1):
    cyl((s * 0.045, -0.01, 0.075), 0.034, 0.05, "Dark", rot=LIE, verts=12, bevel=0.004)
    cyl((s * 0.045, -0.04, 0.075), 0.027, 0.012, "Green", rot=LIE, verts=12)
    torus((s * 0.045, -0.036, 0.075), 0.03, 0.004, "Chrome", rot=LIE, seg=12, minor_seg=4)
box((0, -0.01, 0.075), (0.03, 0.03, 0.02), "Dark")
box((0, 0.01, 0.11), (0.05, 0.04, 0.018), "Steel", bevel=0.003)
lamp_dot((0, -0.012, 0.11), 0.007)
export("ItemMoleEyes")

# ---- high-beam flashlight: standing on its tail, a wide head ----
reset()
cyl((0, 0, 0.07), 0.026, 0.14, "Dark", verts=12, bevel=0.003)
for k in range(4): torus((0, 0, 0.03 + k * 0.025), 0.027, 0.003, "Rubber", seg=12, minor_seg=4)
cone((0, 0, 0.165), 0.028, 0.05, "Steel", verts=12, r2=0.046)
cyl((0, 0, 0.196), 0.048, 0.014, "Chrome", verts=14)
cyl((0, 0, 0.204), 0.042, 0.004, "LampA", verts=14)
box((0, -0.028, 0.1), (0.016, 0.01, 0.024), "Yellow")
export("ItemTorch")

# ---- crouch charge: a padded knee cushion with a charging plug ----
reset()
box((0, 0, 0.03), (0.17, 0.12, 0.05), "Blue", bevel=0.018, segments=2)
for k in range(3): box((-0.05 + k * 0.05, -0.061, 0.035), (0.03, 0.006, 0.03), "Dark")
box((0, 0, 0.06), (0.12, 0.08, 0.012), "Dark", bevel=0.004)
bolt((0, -0.004, 0.072), 0.05, "Yellow")
cable([(0.085, 0, 0.03), (0.11, 0.02, 0.02), (0.12, 0.06, 0.012)], 0.004, "Rubber")
box((0.12, 0.075, 0.012), (0.02, 0.026, 0.016), "White")
export("ItemCrouchCharge")

# ---- sprint legs: a running shoe with a lightning stripe ----
reset()
box((0, 0, 0.016), (0.09, 0.22, 0.026), "White", bevel=0.008)                      # sole
box((0, 0.02, 0.055), (0.08, 0.17, 0.06), "Red", bevel=0.02, segments=2)
box((0, 0.07, 0.1), (0.076, 0.07, 0.05), "Red", bevel=0.012)                      # the heel collar
sphere((0, -0.075, 0.04), 0.042, "Red", seg=10, rings=6, scale=(1, 1.1, 0.7))     # toe
for s in (-1, 1): bolt((s * 0.041, 0.01, 0.06), 0.045, "Yellow"); parts[-1].rotation_euler = (0, 0, s * math.pi / 2)
for k in range(3): box((0, -0.03 + k * 0.028, 0.088), (0.05, 0.008, 0.006), "White")
export("ItemSprintLegs")

# ---- rubber soles: a pair of soft black insoles ----
reset()
for s in (-1, 1):
    first = len(parts)
    box((s * 0.05, 0, 0.012), (0.075, 0.2, 0.02), "Rubber", bevel=0.009, segments=2)
    for k in range(5): box((s * 0.05, -0.08 + k * 0.04, 0.024), (0.06, 0.012, 0.006), "Dark")
    turn(first, s * math.radians(8), "Z", (s * 0.05, 0, 0))
box((0, 0, 0.035), (0.05, 0.03, 0.03), "Label", bevel=0.004)
export("ItemRubberSoles")

# ---- radio antenna: a handheld radio with a long antenna and a map screen ----
reset()
box((0, 0, 0.08), (0.07, 0.04, 0.15), "Dark", bevel=0.008)
box((0, -0.021, 0.115), (0.052, 0.006, 0.04), "Screen")
lamp_dot((0.015, -0.025, 0.12), 0.006)
for k in range(6): box((0, -0.021, 0.04 + k * 0.009), (0.04, 0.004, 0.003), "Steel")
cyl((0.022, 0, 0.21), 0.004, 0.13, "Chrome", verts=6)
sphere((0.022, 0, 0.278), 0.008, "Red", seg=6, rings=4)
cyl((-0.02, 0, 0.165), 0.007, 0.02, "Yellow", verts=8)
export("ItemAntenna")

# ---- static fur: a puffed-up ball of fur crackling with sparks ----
reset()
random.seed(9)
cyl((0, 0, 0.012), 0.06, 0.024, "Rubber", verts=12)
sphere((0, 0, 0.09), 0.055, "Fur", seg=10, rings=6)
for k in range(26):
    a = random.uniform(0, math.tau); e = random.uniform(-0.6, 1.3)
    d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
    cone(tuple(Vector((0, 0, 0.09)) + d * 0.07), 0.012, 0.05, "Fur" if k % 3 else "Wood", rot=tuple(d.to_track_quat("Z", "Y").to_euler()), verts=4)
for k, (x, z) in enumerate(((-0.07, 0.15), (0.07, 0.12), (0.0, 0.18))):
    bolt((x, -0.03, z), 0.04, "Yellow")
export("ItemStaticFur")

# ---- nose to nose: two noses joined by a cable ----
reset()
box((0, 0, 0.01), (0.2, 0.1, 0.02), "Dark", bevel=0.004)
for s in (-1, 1):
    first = len(parts)
    cone((s * 0.05, 0, 0.06), 0.032, 0.06, "Skin", verts=10, r2=0.022)
    sphere((s * 0.05, 0, 0.1), 0.024, "Pink", seg=10, rings=6)
cable([(-0.05, 0.01, 0.04), (-0.03, 0.05, 0.03), (0.03, 0.05, 0.03), (0.05, 0.01, 0.04)], 0.005, "Yellow")
bolt((0, -0.052, 0.03), 0.03, "Yellow")
export("ItemNoseToNose")

# ============================================================== monster counters
def mat_pad(w, d):
    box((0, 0, 0.008), (w, d, 0.016), "Rubber", bevel=0.004)
    for k in range(int(w / 0.07)):                                                  # hazard border
        x = -w / 2 + 0.035 + k * 0.07
        for y in (-d / 2 + 0.02, d / 2 - 0.02): box((x, y, 0.017), (0.035, 0.028, 0.004), "Hazard")
    box((0, 0, 0.018), (w * 0.7, d * 0.6, 0.004), "Steel")
    for k in range(5): box((-w * 0.28 + k * w * 0.14, 0, 0.021), (0.01, d * 0.5, 0.003), "Chrome")
    box((w / 2 - 0.05, -d / 2 + 0.06, 0.03), (0.06, 0.05, 0.03), "Dark", bevel=0.004)  # the charge box
    box((w / 2 - 0.05, -d / 2 + 0.034, 0.03), (0.03, 0.004, 0.012), "LampA")

# ---- overvoltage mat: rolled up on the shelf ----
reset()
cyl((0, 0, 0.05), 0.05, 0.22, "Rubber", rot=(0, math.pi / 2, 0), verts=12)
for s in (-1, 1): torus((s * 0.08, 0, 0.05), 0.05, 0.006, "Hazard", rot=(0, math.pi / 2, 0), seg=12, minor_seg=4)
box((0, -0.03, 0.05), (0.1, 0.05, 0.06), "Hazard")
box((0, -0.04, 0.11), (0.05, 0.04, 0.03), "Dark", bevel=0.004)
box((0, -0.061, 0.11), (0.025, 0.004, 0.012), "LampA")
export("ItemMat"); icon("Mat")
reset(); mat_pad(0.7, 0.5); export("GadgetMat")

# ---- EMP grenade: a fat canister with a blue window and a pin ----
reset()
cyl((0, 0, 0.055), 0.04, 0.09, "Dark", verts=12, bevel=0.006)
for k in range(3): torus((0, 0, 0.025 + k * 0.03), 0.041, 0.004, "Blue", seg=12, minor_seg=4)
cyl((0, 0, 0.11), 0.022, 0.024, "Steel", verts=10)
box((0.024, 0, 0.11), (0.03, 0.012, 0.01), "Chrome")
torus((0.042, 0, 0.11), 0.012, 0.003, "Chrome", rot=LIE, seg=10, minor_seg=4)
box((0, -0.038, 0.055), (0.03, 0.01, 0.04), "LampA")
export("ItemEmp"); icon("Emp")

# ---- wind-up clamp: a spring clamp with a winding key ----
reset()
box((0, 0, 0.012), (0.14, 0.08, 0.024), "Dark", bevel=0.004)
for s in (-1, 1):
    box((s * 0.04, 0, 0.075), (0.016, 0.03, 0.11), "Steel", rot=(0, s * math.radians(12), 0))
    box((s * 0.03, 0, 0.13), (0.03, 0.034, 0.014), "Rubber")
torus((0, 0, 0.05), 0.024, 0.006, "Chrome", rot=(0, math.pi / 2, 0), seg=12, minor_seg=4)
cyl((0, 0.03, 0.05), 0.005, 0.04, "Gold", rot=LIE, verts=6)
for s in (-1, 1): box((s * 0.018, 0.055, 0.05), (0.026, 0.006, 0.02), "Gold")
export("ItemClamp"); icon("Clamp")

# ---- electronic door lock: a keypad box with a deadbolt ----
reset()
box((0, 0, 0.09), (0.09, 0.04, 0.16), "Steel", bevel=0.006)
box((0, -0.021, 0.125), (0.06, 0.004, 0.03), "Screen")
for i in range(3):
    for j in range(3): box((-0.02 + i * 0.02, -0.022, 0.065 + j * 0.02), (0.014, 0.006, 0.014), "White")
box((0.06, 0, 0.09), (0.04, 0.022, 0.03), "Chrome")
lamp_dot((0.025, -0.023, 0.15), 0.006)
export("ItemDoorLock"); icon("DoorLock")

# ---- breaker remote: a remote with a big red button and a short antenna ----
reset()
box((0, 0, 0.018), (0.07, 0.14, 0.03), "Yellow", bevel=0.008)
cyl((0, 0.02, 0.038), 0.022, 0.016, "Red", verts=12)
box((0, -0.04, 0.034), (0.04, 0.02, 0.006), "Dark")
for s in (-1, 1): box((s * 0.016, -0.04, 0.038), (0.01, 0.01, 0.004), "LampA")
cyl((0.022, 0.07, 0.05), 0.004, 0.06, "Chrome", rot=(math.radians(-50), 0, 0), verts=6)
box((0, -0.025, 0.004), (0.06, 0.03, 0.008), "Dark")
export("ItemBreaker"); icon("Breaker")

# ---- portable battery: a green cell with a carry handle (also the thrown one) ----
reset()
box((0, 0, 0.075), (0.11, 0.07, 0.13), "Green", bevel=0.012, segments=2)
box((0, 0, 0.012), (0.115, 0.075, 0.024), "Dark", bevel=0.004)
for s in (-1, 1): cyl((s * 0.03, 0, 0.148), 0.012, 0.016, "Chrome", verts=8)
for s in (-1, 1): box((s * 0.045, 0, 0.16), (0.01, 0.016, 0.04), "Dark")
box((0, 0, 0.18), (0.1, 0.02, 0.014), "Rubber", bevel=0.004)
box((0, -0.036, 0.08), (0.06, 0.004, 0.07), "Dark")
for k in range(4): box((0, -0.04, 0.054 + k * 0.017), (0.044, 0.004, 0.01), "LampA")
export("ItemPortableBattery"); icon("Battery")

# ---- transformer adapter: a box with two coils and plug prongs ----
reset()
box((0, 0, 0.05), (0.13, 0.09, 0.09), "Dark", bevel=0.008)
for s in (-1, 1):
    cyl((s * 0.035, 0, 0.12), 0.026, 0.05, "Gold", verts=12)
    for k in range(4): torus((s * 0.035, 0, 0.1 + k * 0.012), 0.027, 0.004, "Red", seg=12, minor_seg=4)
for s in (-1, 1): box((s * 0.02, -0.055, 0.05), (0.008, 0.03, 0.02), "Chrome")
box((0, -0.046, 0.075), (0.06, 0.004, 0.02), "Label")
bolt((0, -0.05, 0.075), 0.018, "Red")
export("ItemTransformer")

# ---- fake appliance: an ordinary 1500 W electric kettle (also the trap on the floor) ----
reset()
cyl((0, 0, 0.012), 0.085, 0.024, "Dark", verts=14)                                 # base plate
cone((0, 0, 0.11), 0.078, 0.17, "White", verts=14, r2=0.058)
cyl((0, 0, 0.2), 0.058, 0.014, "Dark", verts=14)
sphere((0, 0, 0.21), 0.014, "Dark", seg=8, rings=4)
cone((0, -0.085, 0.16), 0.018, 0.07, "White", rot=(math.radians(60), 0, 0), verts=6, r2=0.008)   # spout
box((0, 0.085, 0.12), (0.024, 0.025, 0.15), "Dark", bevel=0.006)                  # handle
box((0, 0.07, 0.19), (0.024, 0.04, 0.02), "Dark")
box((0, 0.07, 0.05), (0.024, 0.04, 0.02), "Dark")
box((0, 0.07, 0.035), (0.012, 0.012, 0.008), "LampA")                               # the switch light
box((0.05, -0.05, 0.11), (0.004, 0.02, 0.09), "Glass", rot=(0, 0, math.radians(-40)))  # water window
export("ItemFakeKettle"); icon("FakeKettle")

# ---- return beacon: a tripod beacon with an antenna and a dome lamp ----
reset()
for k in range(3):
    a = math.tau * k / 3 + 0.3
    box((0.04 * math.cos(a), 0.04 * math.sin(a), 0.03), (0.012, 0.012, 0.07), "Dark", rot=(math.sin(a) * 0.4, -math.cos(a) * 0.4, 0))
cyl((0, 0, 0.08), 0.035, 0.05, "Steel", verts=12)
hemisphere((0, 0, 0.105), 0.03, "LampA", seg=10, rings=4)
cyl((0.025, 0, 0.16), 0.003, 0.1, "Chrome", verts=6)
box((0, -0.036, 0.08), (0.03, 0.004, 0.02), "Label")
star((0, -0.04, 0.08), 0.008, 0.004, "Red")
export("ItemBeacon"); icon("Beacon")

# ============================================================== ship upgrades (models of the ship parts)
# ---- rescue teleporter: a round pad with a ring of emitters ----
reset()
cyl((0, 0, 0.015), 0.11, 0.03, "Steel", verts=16, bevel=0.004)
cyl((0, 0, 0.032), 0.085, 0.006, "Blue", verts=16)
for k in range(6):
    a = math.tau * k / 6
    cyl((0.1 * math.cos(a), 0.1 * math.sin(a), 0.06), 0.008, 0.06, "Chrome", verts=6)
    lamp_dot((0.1 * math.cos(a), 0.1 * math.sin(a), 0.095), 0.009)
torus((0, 0, 0.14), 0.07, 0.006, "Blue", seg=16, minor_seg=4)
export("ItemShipTeleporter")

# ---- horn: a big air horn on a bracket ----
reset()
box((0, 0.03, 0.03), (0.08, 0.1, 0.06), "Dark", bevel=0.006)
cyl((0, 0.02, 0.09), 0.03, 0.08, "Red", verts=10)
cone((0, -0.07, 0.1), 0.02, 0.14, "Chrome", rot=LIE, verts=12, r2=0.07)
torus((0, -0.14, 0.1), 0.07, 0.006, "Chrome", rot=LIE, seg=16, minor_seg=4)
export("ItemShipHorn")

# ---- fast delivery: a parcel with little wings ----
reset()
box((0, 0, 0.06), (0.14, 0.12, 0.11), "Wood", bevel=0.006)
box((0, 0, 0.06), (0.03, 0.124, 0.114), "Yellow")
for s in (-1, 1):
    first = len(parts)
    box((s * 0.11, 0.0, 0.1), (0.09, 0.05, 0.01), "White", bevel=0.004)
    turn(first, s * math.radians(25), "Y", (s * 0.07, 0, 0.1))
box((0, -0.061, 0.06), (0.06, 0.004, 0.04), "Label")
bolt((0, -0.065, 0.06), 0.03, "Red")
export("ItemShipDelivery")

# ---- efficient exchanger: a coin machine fed by a cable ----
reset()
box((0, 0, 0.09), (0.12, 0.1, 0.18), "Gold", bevel=0.008)
box((0, -0.051, 0.13), (0.08, 0.004, 0.05), "Screen")
box((0, -0.051, 0.06), (0.04, 0.008, 0.008), "Dark")                               # the coin slot
for k in range(3): cyl((-0.03 + k * 0.03, -0.06, 0.025), 0.012, 0.006, "Yellow", rot=LIE, verts=10)
cable([(0.06, 0.02, 0.05), (0.09, 0.04, 0.02), (0.1, 0.08, 0.01)], 0.005, "Rubber")
export("ItemShipExchanger")

# ============================================================== casino
reset(); sphere((0, 0, 0), 0.03, "LampA", seg=8, rings=5); export("CasinoBulb")

# ---- roulette: a floor stand against the wall; the wheel's centre at (0, -0.0, 1.7) ----
WHEEL_Z = 1.7
reset()
box((0, 0.16, 1.65), (1.5, 0.08, 1.75), "Wood", bevel=0.01)                        # back board, against the wall
box((0, 0.11, 1.65), (1.4, 0.02, 1.65), "Red")
torus((0, 0.08, WHEEL_Z), 0.66, 0.035, "Gold", rot=LIE, seg=32, minor_seg=6)       # the outer ring
cyl((0, 0.1, WHEEL_Z), 0.07, 0.06, "Steel", rot=LIE, verts=12)                     # the axle boss
box((0, 0.03, 0.5), (1.0, 0.34, 1.0), "Dark", bevel=0.01)                          # the pedestal (front at y -0.14)
box((0, -0.06, 1.01), (1.04, 0.3, 0.02), "Gold")                                   # the button shelf (top at 1.02)
for k, x in enumerate((-0.3, 0, 0.3)):                                             # button rims
    cyl((x, -0.075, 1.025), 0.07, 0.01, "Chrome", verts=14)
box((0, -0.141, 0.55), (0.8, 0.004, 0.5), "Red")                                   # front panel
star((0, -0.146, 0.62), 0.14, 0.01, "Gold")
for s in (-1, 1): box((s * 0.52, 0.03, 0.5), (0.04, 0.36, 1.0), "Gold")
box((0, 0.1, 2.48), (0.3, 0.12, 0.12), "Gold", bevel=0.02)                         # pointer housing
box((0, 0.17, 2.55), (1.5, 0.06, 0.04), "Gold")
export("CasinoRouletteStand")
reset()                                                                            # pegs and hub (turn with the wheel)
for k in range(24):
    a = math.tau * k / 24 + math.tau / 48                                          # between the slices
    cyl((0.6 * math.sin(a), -0.02, 0.6 * math.cos(a)), 0.009, 0.05, "Chrome", rot=LIE, verts=6)
cyl((0, 0.0, 0), 0.6, 0.03, "Dark", rot=LIE, verts=48)                             # the backing disc behind the face
cyl((0, -0.03, 0), 0.08, 0.05, "Gold", rot=LIE, verts=12)
star((0, -0.058, 0), 0.06, 0.012, "Red")
export("CasinoRoulettePegs")
reset()                                                                            # the flap: hinge at the origin, pointing down
box((0, -0.02, -0.05), (0.03, 0.012, 0.1), "Red")
cone((0, -0.02, -0.11), 0.02, 0.03, "Red", rot=(math.pi, 0, 0), verts=4)
cyl((0, -0.02, 0), 0.01, 0.04, "Chrome", rot=(0, math.pi / 2, 0), verts=8)
export("CasinoRouletteFlap")
for name, m in (("CasinoBetButtonA", "Green"), ("CasinoBetButtonB", "Yellow"), ("CasinoBetButtonC", "Red")):
    reset(); cyl((0, 0, 0), 0.055, 0.04, m, verts=14, bevel=0.008); export(name)

# ---- 777 slot machine: 0.66 wide, reels' axle at (0, ~0.05, 1.15) ----
REEL_Z, REEL_R = 1.15, 0.2
reset()
box((0, 0.05, 0.42), (0.66, 0.56, 0.84), "Red", bevel=0.01)                         # lower cabinet
box((0, -0.24, 0.2), (0.5, 0.06, 0.14), "Chrome", bevel=0.01)                      # coin tray
box((0, -0.27, 0.16), (0.44, 0.02, 0.06), "Dark")
for s in (-1, 1): box((s * 0.3, 0.05, 1.15), (0.06, 0.56, 0.62), "Red", bevel=0.01)  # sides around the reels
box((0, 0.3, 1.15), (0.6, 0.06, 0.62), "Dark")                                     # back
box((0, 0.05, 0.87), (0.66, 0.56, 0.06), "Gold")                                   # below the window
box((0, 0.05, 1.49), (0.66, 0.56, 0.06), "Gold")                                   # above it
for s in (-1, 1): box((s * 0.28, -0.215, 1.17), (0.02, 0.02, 0.58), "Gold")      # the window's side frame
box((0, -0.2, 1.17), (0.54, 0.005, 0.54), "Glass")
box((0, -0.215, 0.9), (0.6, 0.02, 0.02), "Gold")
box((0, -0.215, 1.43), (0.6, 0.02, 0.02), "Gold")
for s in (-1, 1): box((s * 0.07, -0.218, 1.17), (0.004, 0.006, 0.5), "Dark")    # thin dividers between the reels
box((0, -0.212, 1.15), (0.56, 0.004, 0.012), "Red")                                # the pay line
box((0, 0.05, 1.75), (0.7, 0.5, 0.46), "Blue", bevel=0.02)                         # marquee
box((0, -0.2, 1.75), (0.56, 0.02, 0.3), "Dark")
for k in range(2): box((0, -0.212, 1.66 + k * 0.18), (0.6, 0.004, 0.02), "Gold")
box((0, -0.22, 0.65), (0.4, 0.02, 0.2), "Dark")                                    # pay table plate
for k, kind in enumerate(("Seven", "Bolt", "Bell")): symbol(kind, (-0.12 + k * 0.12, -0.235, 0.66), 0.07)
box((0.36, 0.05, 1.0), (0.06, 0.12, 0.12), "Chrome", bevel=0.01)                   # lever boss
export("CasinoSlotBody")
STRIP = ["Cherry", "Bar", "Bell", "Battery", "Seven", "Cherry", "Bolt", "Battery", "Bar", "Cherry",
         "Bell", "Battery", "Bar", "Cherry", "Bolt", "Battery", "Bell", "Bar", "Cherry", "Bar"]
reset()                                                                            # one reel, axle along X at the origin
cyl((0, 0, 0), REEL_R, 0.12, "White", rot=(0, math.pi / 2, 0), verts=20)
for s in (-1, 1): cyl((s * 0.062, 0, 0), REEL_R * 0.98, 0.006, "Gold", rot=(0, math.pi / 2, 0), verts=20)
turn(0, math.pi / 20, "X")                                                          # flats centred on each stop
for k, kind in enumerate(STRIP):
    first = len(parts)
    face_y = -REEL_R * math.cos(math.pi / 20) - 0.006
    symbol(kind, (0, face_y, 0), 0.05)
    turn(first, -math.radians(18 * k), "X")
export("CasinoSlotReel")
reset()                                                                            # lever: pivot at the origin, up and forward
cyl((0.03, 0, 0), 0.03, 0.06, "Chrome", rot=(0, math.pi / 2, 0), verts=10)
cyl((0.06, 0, 0.17), 0.012, 0.34, "Chrome", verts=8)
sphere((0.06, 0, 0.36), 0.04, "Red", seg=10, rings=6)
export("CasinoSlotLever")

# ---- battery-cell pusher: 0.9 wide; the shelf top at 1.0, its front edge at y -0.2; the cells fall off it down a
#      glass-fronted chute (y -0.2 .. -0.3) into the tray ----
reset()
box((0, 0.05, 0.275), (0.9, 0.7, 0.55), "Blue", bevel=0.01)                         # lower cabinet (front at y -0.3)
box((0, 0.1, 0.745), (0.9, 0.6, 0.39), "Blue")                                     # upper cabinet behind the chute
for s in (-1, 1): box((s * 0.42, -0.25, 0.745), (0.06, 0.1, 0.39), "Blue")         # chute cheeks
box((0, -0.36, 0.575), (0.78, 0.18, 0.05), "Chrome", bevel=0.006)                  # the tray floor (top at 0.6)
box((0, -0.44, 0.62), (0.78, 0.02, 0.06), "Chrome")                                # its lip
box((0, -0.3, 0.8), (0.78, 0.008, 0.36), "Glass")                                  # chute glass
box((0, 0.05, 0.97), (0.78, 0.5, 0.06), "Steel")                                   # the playfield shelf (top at 1.0)
for s in (-1, 1): box((s * 0.42, 0.05, 1.35), (0.06, 0.7, 0.9), "Blue", bevel=0.01)   # sides
box((0, 0.38, 1.35), (0.9, 0.06, 0.9), "Blue")                                     # back
box((0, -0.29, 1.25), (0.78, 0.01, 0.5), "Glass")                                  # the glass front
box((0, -0.28, 1.65), (0.78, 0.03, 0.3), "Blue")                                   # the panel over the glass
box((0, 0.05, 1.82), (0.9, 0.7, 0.06), "Gold")
box((0, 0.05, 2.0), (0.9, 0.5, 0.3), "Blue", bevel=0.02)                           # the sign box
box((0, -0.2, 2.0), (0.76, 0.02, 0.2), "Dark")
box((0.26, -0.31, 1.64), (0.12, 0.04, 0.14), "Chrome", bevel=0.01)                 # the coin slot box
box((0.26, -0.332, 1.66), (0.012, 0.004, 0.05), "Dark")
for x in (-0.3, 0.3): cell_battery((x, -0.32, 0.36), 0.12)
export("CasinoPusherBody")
reset()                                                                            # the pusher plate: origin at its front middle
box((0, 0.05, 0.05), (0.7, 0.1, 0.09), "Steel", bevel=0.006)
box((0, 0.0, 0.05), (0.7, 0.012, 0.09), "Hazard")
export("CasinoPusherPlate")
reset()                                                                            # a CR2032-ish button cell, lying flat
cyl((0, 0, 0.005), 0.032, 0.01, "Chrome", verts=14, bevel=0.002)
cyl((0, 0, 0.0105), 0.026, 0.002, "Steel", verts=14)
export("CasinoCell")
print("CASINO DONE")
