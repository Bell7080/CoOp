# The attack items (2026-12-28 우성): low-poly PS1 props like the rest of the shop, one FBX each, plus the HUD icons
# of the consumables. Same conventions as make_casino.py (front faces Blender -Y, origin under the model's centre).
#   Item*                             the nine goods on the counter (thrown and set down ones use the same model)
#   HeldSwatter, HeldWaterGun, HeldHarpoon   the tool as a paw holds it: origin in the grip, pointing along -Y
#   HarpoonPlug                       the plug on the harpoon's cord, prongs along -Y
# usage: blender --background --python make_attack_items.py -- <model_dir> <icon_dir>
import sys, os, math
here = os.path.dirname(os.path.abspath(__file__))
source = open(os.path.join(here, "make_casino.py"), encoding="utf-8").read()
exec(compile(source[:source.index("# ============================================================== character upgrades")], "make_casino.py", "exec"))
only = None   # (make_shop.py takes the second argument for a list of names; here it is the icon folder)
COLORS.update({"GemBlue": (0.03, 0.15, 0.6), "Mahogany": (0.2, 0.06, 0.04), "Brass": (0.85, 0.6, 0.25)})

def shift(first, by):
    bpy.context.view_layer.update()
    m = Matrix.Translation(Vector(by))
    for ob in parts[first:]: ob.matrix_world = m @ ob.matrix_world

# ============================================================== held tools (grip at the origin, pointing along -Y)
def swatter():
    """An electric fly swatter: grip, neck, a hoop with a wire mesh. The hoop lies flat (faces up and down)."""
    box((0, 0.03, 0), (0.034, 0.15, 0.026), "Yellow", bevel=0.007)                     # grip
    for k in range(4): box((0, 0.0 + k * 0.022, 0), (0.037, 0.007, 0.029), "Rubber")
    box((0, 0.105, 0), (0.038, 0.014, 0.03), "Dark", bevel=0.004)
    box((0, -0.03, 0.015), (0.014, 0.02, 0.008), "Red")                                # the button
    lamp_dot((0, -0.052, 0.013), 0.006)
    cone((0, -0.085, 0), 0.016, 0.09, "Yellow", rot=LIE, verts=8, r2=0.01)             # neck
    for s in (-1, 1): cable([(0, -0.12, 0), (s * 0.035, -0.15, 0), (s * 0.062, -0.185, 0)], 0.0065, "Yellow")
    first = len(parts)
    torus((0, 0, 0), 0.085, 0.0085, "Yellow", seg=16, minor_seg=5)
    for z, m in ((0.004, "Chrome"), (-0.004, "Steel")):
        for k in range(-3, 4):
            x = k * 0.022
            l = 2 * math.sqrt(0.083 ** 2 - x * x)
            if z > 0: box((x, 0, z), (0.003, l, 0.003), m)
            else: box((0, x, z), (l, 0.003, 0.003), m)
    shift(first, (0, -0.245, 0))
    bolt((0, 0.03, 0.0145), 0.03, "Dark"); parts[-1].rotation_euler = (-math.pi / 2, 0, 0)

def water_gun():
    """A toy water pistol with a see-through looking tank on top and a bolt on its side."""
    box((0, -0.05, 0.045), (0.036, 0.19, 0.048), "Blue", bevel=0.009)                  # body
    box((0, 0.012, -0.012), (0.032, 0.044, 0.085), "Blue", rot=(math.radians(-14), 0, 0), bevel=0.007)   # grip
    box((0, 0.013, -0.012), (0.035, 0.026, 0.06), "Dark", rot=(math.radians(-14), 0, 0))
    torus((0, -0.034, 0.008), 0.019, 0.004, "Blue", rot=(0, math.pi / 2, 0), seg=10, minor_seg=4)        # guard
    box((0, -0.026, 0.012), (0.009, 0.007, 0.024), "Red")                              # trigger
    cyl((0, -0.155, 0.05), 0.014, 0.03, "Yellow", rot=LIE, verts=10)                   # muzzle
    cyl((0, -0.172, 0.05), 0.008, 0.012, "Red", rot=LIE, verts=8)
    cyl((0, -0.04, 0.094), 0.027, 0.105, "GemBlue", rot=LIE, verts=12, bevel=0.006)    # tank
    for y in (-0.088, 0.008): cyl((0, y, 0.094), 0.0285, 0.009, "White", rot=LIE, verts=12)
    cyl((0, 0.02, 0.094), 0.012, 0.018, "Red", rot=LIE, verts=8)                       # stopper
    for s in (-1, 1): bolt((s * 0.0195, -0.07, 0.045), 0.044, "Yellow"); parts[-1].rotation_euler = (0, 0, s * math.pi / 2)

def plug(at, m="White"):
    """A mains plug, prongs along -Y."""
    x, y, z = at
    first = len(parts)
    cyl((0, 0.0, 0), 0.022, 0.03, m, rot=LIE, verts=10, bevel=0.004)
    cone((0, 0.028, 0), 0.018, 0.03, m, rot=(-math.pi / 2, 0, 0), verts=10, r2=0.009)
    for s in (-1, 1): cyl((s * 0.0095, -0.034, 0), 0.0036, 0.042, "Chrome", rot=LIE, verts=6)
    shift(first, at)

def harpoon(loaded=True):
    """A speargun made of a cord reel, a barrel and a mains plug for a point."""
    box((0, -0.04, 0.04), (0.034, 0.24, 0.034), "Hazard", bevel=0.006)                 # barrel
    cyl((0, -0.17, 0.04), 0.024, 0.03, "Dark", rot=LIE, verts=10)
    box((0, 0.012, -0.016), (0.03, 0.042, 0.085), "Dark", rot=(math.radians(-14), 0, 0), bevel=0.006)
    torus((0, -0.034, 0.008), 0.019, 0.004, "Steel", rot=(0, math.pi / 2, 0), seg=10, minor_seg=4)
    box((0, -0.026, 0.012), (0.009, 0.007, 0.024), "Red")
    box((0, 0.105, 0.03), (0.026, 0.06, 0.05), "Wood", bevel=0.008)                    # stock
    cyl((0, -0.075, -0.005), 0.034, 0.03, "Rubber", rot=(0, math.pi / 2, 0), verts=12)  # the reel of cord
    for s in (-1, 1): cyl((s * 0.019, -0.075, -0.005), 0.042, 0.006, "Steel", rot=(0, math.pi / 2, 0), verts=12)
    cyl((0.028, -0.075, -0.005), 0.009, 0.014, "Chrome", rot=(0, math.pi / 2, 0), verts=8)
    cable([(0, -0.1, -0.03), (0, -0.14, 0.0), (0, -0.17, 0.022)], 0.0045, "Rubber")
    for s in (-1, 1): cable([(0, -0.12, 0.06), (s * 0.05, -0.095, 0.06), (0, -0.02, 0.064)], 0.003, "Red")  # the rubber
    lamp_dot((0, 0.05, 0.061), 0.007)
    if loaded: plug((0, -0.205, 0.04))

reset(); swatter(); export("HeldSwatter")
reset(); water_gun(); export("HeldWaterGun")
reset(); harpoon(False); export("HeldHarpoon")
reset(); plug((0, 0, 0)); export("HarpoonPlug")

# ============================================================== on the counter
# ---- swatter: standing in a little charging foot, its mesh to the front ----
reset()
swatter()
turn(0, math.radians(-90), "X")            # pointing up, the button to the front
turn(0, math.radians(8), "Y")
shift(0, (0, 0, 0.12))
box((0, 0, 0.014), (0.1, 0.08, 0.028), "Dark", bevel=0.006)
box((0, 0, 0.034), (0.06, 0.05, 0.016), "Steel", bevel=0.004)
export("ItemSwatter"); icon("Swatter")

# ---- water gun, harpoon: side on, on a wire stand ----
reset()
water_gun()
turn(0, math.radians(-90), "Z")
shift(0, (0.055, 0, 0.09))
box((0, 0, 0.008), (0.15, 0.08, 0.016), "Dark", bevel=0.004)
for x in (-0.03,): box((x, 0, 0.06), (0.012, 0.03, 0.1), "Steel")
export("ItemWaterGun"); icon("WaterGun")

reset()
harpoon()
turn(0, math.radians(-90), "Z")
shift(0, (0.04, 0, 0.1))
box((0, 0, 0.008), (0.26, 0.09, 0.016), "Dark", bevel=0.004)
for x in (-0.1, 0.12): box((x, 0, 0.063), (0.012, 0.03, 0.11), "Steel")
export("ItemHarpoon"); icon("Harpoon")

# ---- overload grenade: a fat capacitor wound with tape, a spoon and a ring ----
reset()
cyl((0, 0, 0.065), 0.044, 0.11, "Hazard", verts=12, bevel=0.007)
cyl((0, 0, 0.01), 0.046, 0.02, "Dark", verts=12)
cyl((0, 0, 0.118), 0.046, 0.014, "Dark", verts=12)
torus((0, 0, 0.065), 0.0445, 0.006, "LampA", seg=14, minor_seg=5)
box((0, -0.044, 0.092), (0.034, 0.008, 0.03), "Label", bevel=0.002)
bolt((0, -0.05, 0.092), 0.026, "Red")
cyl((0, 0, 0.135), 0.018, 0.024, "Chrome", verts=10)
box((0.012, 0, 0.151), (0.05, 0.018, 0.008), "Steel")                               # the spoon, down its side
box((0.05, 0, 0.115), (0.008, 0.018, 0.078), "Steel", rot=(0, math.radians(-8), 0))
torus((-0.03, 0, 0.14), 0.015, 0.0028, "Gold", rot=(math.pi / 2, 0, 0), seg=10, minor_seg=4)
for s in (-1, 1): cyl((s * 0.018, 0.02, 0.129), 0.004, 0.02, "Gold", verts=6)
export("ItemOverload"); icon("Overload")

# ---- high-voltage nose: the discharge nose's bigger sister, a stack of insulators and three electrodes ----
reset()
box((0, 0.03, 0.01), (0.15, 0.18, 0.02), "Dark", bevel=0.004)
box((0, 0.05, 0.055), (0.034, 0.05, 0.08), "Steel")
cone((0, 0.045, 0.135), 0.046, 0.17, "Skin", rot=LIE, verts=12, r2=0.064)
for k in range(3): torus((0, 0.1 - k * 0.04, 0.135), 0.06 - k * 0.004, 0.009, "Skin", rot=LIE, seg=12, minor_seg=5)
for k in range(4):                                                                   # brown insulator discs
    cyl((0, -0.048 - k * 0.022, 0.135), 0.056 - k * 0.005, 0.011, "Mahogany", rot=LIE, verts=14)
    cyl((0, -0.058 - k * 0.022, 0.135), 0.036, 0.012, "Label", rot=LIE, verts=12)
sphere((0, -0.14, 0.135), 0.032, "Red", seg=10, rings=6)
for k in range(3):
    a = math.pi / 2 + math.tau * k / 3
    x, z = 0.04 * math.cos(a), 0.135 + 0.04 * math.sin(a)
    cyl((x, -0.15, z), 0.006, 0.07, "Chrome", rot=LIE, verts=6)
    sphere((x, -0.188, z), 0.012, "LampA", seg=8, rings=5)
for s in (-1, 1):                                                                    # two fat capacitors on its back
    cyl((s * 0.03, 0.06, 0.216), 0.026, 0.09, "Blue", rot=LIE, verts=10, bevel=0.004)
    cyl((s * 0.03, 0.012, 0.216), 0.02, 0.008, "Chrome", rot=LIE, verts=10)
box((0, 0.06, 0.2), (0.1, 0.03, 0.016), "Dark")
export("ItemHighVoltage")

# ---- Tesla coil: a wound column on a box, a chrome doughnut on top (0.42 m tall: Gadget.CoilTop) ----
reset()
box((0, 0, 0.04), (0.2, 0.2, 0.08), "Dark", bevel=0.01)
box((0, -0.101, 0.045), (0.12, 0.008, 0.04), "Hazard")
bolt((0, -0.108, 0.045), 0.034, "Dark")
box((0, 0.105, 0.045), (0.05, 0.014, 0.036), "White", bevel=0.003)                   # the socket for a nose
for s in (-1, 1):
    for t in (-1, 1): cyl((s * 0.08, t * 0.08, 0.086), 0.009, 0.014, "Chrome", verts=8)
for k in range(4): torus((0, 0, 0.092 + k * 0.013), 0.074 - k * 0.004, 0.006, "Brass", seg=16, minor_seg=5)
cyl((0, 0, 0.2), 0.032, 0.25, "Label", verts=12)
for k in range(15): torus((0, 0, 0.13 + k * 0.0135), 0.0325, 0.0055, "Brass", seg=12, minor_seg=4)
cyl((0, 0, 0.335), 0.04, 0.012, "Dark", verts=12)
torus((0, 0, 0.365), 0.056, 0.024, "Chrome", seg=16, minor_seg=8)
cyl((0, 0, 0.365), 0.05, 0.02, "Steel", verts=12)
sphere((0, 0, 0.4), 0.02, "LampA", seg=8, rings=6)
export("ItemCoil"); icon("Coil")

# ---- lightning receiver: a collar with a dish and a rod, on a stand ----
reset()
cyl((0, 0.02, 0.012), 0.07, 0.024, "Dark", verts=14, bevel=0.004)
cyl((0, 0.02, 0.05), 0.012, 0.07, "Steel", verts=8)
box((0, 0.02, 0.1), (0.1, 0.07, 0.05), "Yellow", bevel=0.008)                        # the receiver
box((0, -0.017, 0.1), (0.07, 0.006, 0.03), "Dark")
for k in range(3): lamp_dot((-0.022 + k * 0.022, -0.022, 0.1), 0.006)
first = len(parts)
cone((0, 0, 0), 0.085, 0.034, "White", rot=(-math.pi / 2, 0, 0), verts=16, r2=0.026)
torus((0, -0.017, 0), 0.085, 0.006, "Steel", rot=LIE, seg=18, minor_seg=5)
cyl((0, -0.05, 0), 0.006, 0.09, "Chrome", rot=LIE, verts=6)
sphere((0, -0.1, 0), 0.014, "Red", seg=8, rings=6)
turn(first, math.radians(-28), "X")
shift(first, (0, 0.01, 0.205))
box((0, 0.03, 0.145), (0.02, 0.02, 0.08), "Steel")
for s in (-1, 1):                                                                    # a forked rod each side
    cyl((s * 0.066, 0.03, 0.17), 0.004, 0.16, "Chrome", verts=6)
    bolt((s * 0.066, 0.03, 0.262), 0.05, "Yellow")
export("ItemLightning")

# ---- high-voltage mine: a flat drum with a pressure plate and three stubs ----
reset()
cyl((0, 0, 0.018), 0.135, 0.036, "Dark", verts=16, bevel=0.007)
cyl((0, 0, 0.04), 0.112, 0.012, "Hazard", verts=16)
cyl((0, 0, 0.051), 0.074, 0.014, "Red", verts=14, bevel=0.004)
bolt((0, 0, 0.061), 0.07, "Yellow"); parts[-1].rotation_euler = (-math.pi / 2, 0, 0)
for k in range(3):
    a = -math.pi / 2 + math.tau * k / 3
    cyl((0.093 * math.cos(a), 0.093 * math.sin(a), 0.052), 0.009, 0.016, "Chrome", verts=8)
    lamp_dot((0.093 * math.cos(a), 0.093 * math.sin(a), 0.063), 0.008)
for k in range(6):
    a = math.tau * (k + 0.5) / 6
    cyl((0.126 * math.cos(a), 0.126 * math.sin(a), 0.036), 0.006, 0.008, "Steel", verts=6)
export("ItemMine"); icon("Mine")

# ---- overdrive nozzle: a brass turbine funnel that goes over the nose, with a gauge ----
reset()
cyl((0, 0, 0.01), 0.07, 0.02, "Dark", verts=14, bevel=0.004)
cone((0, 0, 0.055), 0.062, 0.07, "Brass", verts=14, r2=0.038)
torus((0, 0, 0.022), 0.062, 0.007, "Rubber", seg=16, minor_seg=5)
cyl((0, 0, 0.115), 0.04, 0.055, "Red", verts=14, bevel=0.004)
for k in range(3): torus((0, 0, 0.098 + k * 0.017), 0.041, 0.004, "Chrome", seg=14, minor_seg=4)
cone((0, 0, 0.162), 0.04, 0.04, "Brass", verts=14, r2=0.052)
torus((0, 0, 0.182), 0.05, 0.007, "Rubber", seg=16, minor_seg=5)
cyl((0, 0, 0.17), 0.043, 0.02, "Dark", verts=14)
for k in range(5):                                                                    # the turbine in its mouth
    first = len(parts)
    box((0.02, 0, 0.183), (0.036, 0.012, 0.005), "Chrome", rot=(math.radians(25), 0, 0))
    turn(first, math.tau * k / 5, "Z")
cyl((0, -0.046, 0.115), 0.02, 0.014, "White", rot=LIE, verts=12)                      # the gauge, deep in the red
torus((0, -0.053, 0.115), 0.02, 0.003, "Chrome", rot=LIE, seg=12, minor_seg=4)
box((0.006, -0.054, 0.119), (0.018, 0.004, 0.004), "Red", rot=(0, math.radians(-35), 0))
cable([(0.04, 0.01, 0.11), (0.075, 0.015, 0.09), (0.07, 0.01, 0.04), (0.056, 0.0, 0.022)], 0.005, "Rubber")
export("ItemNozzle"); icon("Nozzle")
