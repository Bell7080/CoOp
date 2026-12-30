# The furniture that used to be flat Kenney / Quaternius boxes, modelled again in the look of the appliances: real sizes,
# hollow bodies, doors and drawers that open (OpenableRig node names), and one small baked texture each: wood grain, cloth,
# chipped paint, stained enamel, dirt that gathers low down and in corners.
# Front = Blender -Y (Unity +Z), origin = middle of the floor. Objects: "body", "door.._hingeL/R", "drawer..", "lid..",
# and "things" (what stands on it: solid, but no place for an item: FindZones).
# usage: blender --background --python make_furniture.py -- <out dir> [id,id,...] [--sheet <png dir>]
import bpy, math, os, random, sys
from mathutils import Matrix, Vector

GIVEN = sys.argv[sys.argv.index("--") + 1:]
SHEET = GIVEN[GIVEN.index("--sheet") + 1] if "--sheet" in GIVEN else None
if SHEET: del GIVEN[GIVEN.index("--sheet"):GIVEN.index("--sheet") + 2]
OUT = GIVEN[0]
# the modelling class and the colours of the appliances
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_appliances.py"), encoding="utf-8").read()
sys.argv = [sys.argv[0], "--", OUT]
exec(compile(src[:src.index("# ---------------- small")], "make_appliances", "exec"))
ONLY = GIVEN[1].split(",") if len(GIVEN) > 1 else None


def wood(*c): return ("wood", c)
def cloth(*c): return ("cloth", c)
def hide(*c): return ("hide", c)
def paint(*c): return ("paint", c)
def enamel(*c): return ("enamel", c)
def stone(*c): return ("stone", c)


OAK, PINE, WAL, CHE, PLY = wood(.55, .38, .21), wood(.70, .54, .34), wood(.31, .19, .11), wood(.42, .20, .11), wood(.62, .47, .30)
EN, EN2, STEEL, IRON, GREY = enamel(.84, .82, .75), enamel(.70, .76, .70), paint(.60, .61, .61), paint(.20, .20, .21), paint(.47, .50, .48)
MINT, OLIVE, TILE = paint(.42, .58, .52), paint(.34, .38, .29), stone(.62, .60, .55)
INSIDE = wood(.40, .31, .21)


class F(M):
    def box(self, x0, x1, y0, y1, z0, z1, c, r=0.0, seg=1, taper=(1.0, 1.0)):
        if c[0] == "wood" and len(c) == 2:                 # the grain runs along the longest side
            s = [abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)]; c = (*c, s.index(max(s)))
        super().box(x0, x1, y0, y1, z0, z1, c, r, seg, taper)

    def object(self, name):
        me = bpy.data.meshes.new(name); self.bm.to_mesh(me); self.bm.free()
        for c in self.mats:
            kind = c[0] if isinstance(c[0], str) else "plain"; rgb = c[1] if kind != "plain" else c
            m = bpy.data.materials.new(name); m.use_nodes = True; m["kind"] = kind; m["axis"] = c[2] if len(c) > 2 and kind == "wood" else 2
            lin = [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in rgb]
            m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*lin, 1); me.materials.append(m)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        return ob


# ---------------- pieces of pieces ----------------
def carcass(m, x0, x1, y0, y1, z0, z1, c, shelves=(), t=.022, inner=None, top=True):
    """An open-fronted box: sides, floor, back, top and shelves."""
    i = inner or c
    m.box(x0, x0 + t, y0, y1, z0, z1, c); m.box(x1 - t, x1, y0, y1, z0, z1, c); m.box(x0 + t, x1 - t, y0, y1, z0, z0 + t, i)
    m.box(x0 + t, x1 - t, y1 - .012, y1, z0 + t, z1 - (t if top else 0), i)
    if top: m.box(x0 + t, x1 - t, y0, y1, z1 - t, z1, c)
    for s in shelves: m.box(x0 + t, x1 - t, y0 + .03, y1 - .012, s, s + t * .8, i)


def door(name, x0, x1, z0, z1, y, c, side=None, panel=None, knob=ST, glass=False, t=.022, pull="bar", hz=None):
    """A leaf standing in front of y; hinged on its outer side unless told."""
    side = side or ("L" if (x0 + x1) / 2 < 0 else "R"); d = F(); g = .004; x0 += g; x1 -= g; z0 += g; z1 -= g
    if glass:
        b = .05
        for a in ((x0, x0 + b, z0, z1), (x1 - b, x1, z0, z1), (x0 + b, x1 - b, z0, z0 + b), (x0 + b, x1 - b, z1 - b, z1)): d.box(a[0], a[1], y - t, y, a[2], a[3], c)
        d.box(x0 + b, x1 - b, y - t * .65, y - t * .4, z0 + b, z1 - b, glass)
    else: d.box(x0, x1, y - t, y, z0, z1, c, .004)
    if panel:
        b = min(.07, (x1 - x0) * .17); d.box(x0 + b, x1 - b, y - t - .007, y - t + .002, z0 + b, z1 - b, panel, .006)
    kx = x1 - .045 if side == "L" else x0 + .045; kz = hz if hz else (z0 + z1) / 2
    if pull == "bar": d.box(kx - .008, kx + .008, y - t - .030, y - t - .018, kz - .06, kz + .06, knob, .003); [d.box(kx - .006, kx + .006, y - t - .02, y - t + .002, kz + s * .05 - .006, kz + s * .05 + .006, knob) for s in (-1, 1)]
    elif pull == "knob": d.lathe([(.008, .002), (.008, -.014), (.017, -.018), (.013, -.030)], knob, 10, (kx, y - t, kz), "y")
    return (f"door{name}_hinge{side}", d)


def drawer(name, x0, x1, z0, z1, y, depth, c, knob=ST, inner=INSIDE, pulls=1, t=.020, style="bar", panel=None):
    d = F(); g = .004; x0 += g; x1 -= g; z0 += g; z1 -= g; d.box(x0, x1, y - t, y, z0, z1, c, .004); h = (z1 - z0) * .68; a = .012
    if panel: d.box(x0 + .035, x1 - .035, y - t - .006, y - t + .002, z0 + .03, z1 - .03, panel, .005)
    X0, X1 = x0 + .018, x1 - .018
    d.box(X0, X1, y, y + depth, z0 + .012, z0 + .012 + a, inner); d.box(X0, X0 + a, y, y + depth, z0 + .024, z0 + h, inner); d.box(X1 - a, X1, y, y + depth, z0 + .024, z0 + h, inner); d.box(X0 + a, X1 - a, y + depth - a, y + depth, z0 + .024, z0 + h, inner)
    for k in range(pulls):
        x = (x0 + x1) / 2 + (0 if pulls == 1 else (k - .5) * (x1 - x0) * .5); z = (z0 + z1) / 2
        if style == "bar": d.box(x - .06, x + .06, y - t - .028, y - t - .017, z - .007, z + .007, knob, .003); [d.box(x + s * .05 - .005, x + s * .05 + .005, y - t - .02, y - t + .002, z - .005, z + .005, knob) for s in (-1, 1)]
        else: d.lathe([(.009, .002), (.009, -.012), (.018, -.016), (.013, -.028)], knob, 10, (x, y - t, z), "y")
    return (f"drawer{name}", d)


def legs(m, dx, dy, z, c, t=.05, top=None):
    for sx in (-1, 1):
        for sy in (-1, 1): m.box(sx * dx - t / 2, sx * dx + t / 2, sy * dy - t / 2, sy * dy + t / 2, 0, z, c, .004)


BOOKS = [(.45, .12, .10), (.14, .22, .36), (.20, .34, .24), (.62, .50, .28), (.30, .22, .18), (.70, .66, .56), (.36, .14, .28), (.16, .16, .18), (.55, .34, .16)]


def books(m, x0, x1, y0, z, high, full=1.0):
    x = x0; end = x0 + (x1 - x0) * full
    while x < end - .05:
        w = random.uniform(.022, .055); h = random.uniform(.68, .96) * high; d = random.uniform(.15, .21); c = random.choice(BOOKS)
        m.box(x, x + w - .002, y0, y0 + d, z, z + h, c, .003); m.front(x + w / 2, z + h * .8, w * .6, h * .07, y0, random.choice([YE, CR, WH]), .001); x += w
        if random.random() < .06: x += .05
    if full < 1 and x < x1 - .28:                                # a pile lying down
        zz = z
        for k in range(3): h = random.uniform(.025, .04); m.box(x + .03, x + .25, y0 + .01, y0 + .17, zz, zz + h, random.choice(BOOKS), .003); zz += h


SNACK = [(.80, .20, .12), (.88, .62, .12), (.20, .42, .66), (.24, .52, .28), (.80, .44, .50), (.86, .78, .55), (.50, .22, .48), (.86, .42, .12)]


def snacks(m, x0, x1, y0, y1, z, high, kind):
    """A row of goods along a shelf, turned to its front at y0."""
    x = x0; c = random.choice(SNACK); left = 0
    while x < x1 - .04:
        if left == 0: c = random.choice(SNACK); left = random.randint(2, 5); e = random.choice([WH, YE, RD, (.12, .16, .28)])
        left -= 1; s = 1 if y1 > y0 else -1; gap = random.random() < .10
        if kind == "bag":
            w, h = .13, min(high, .19); a, b = y0 + s * .015, y0 + s * .075
            if not gap: m.box(x + .004, x + w - .004, a, b, z, z + h, c, .02, 2, (.92, .35)); m.front(x + w / 2, z + h * .5, w * .7, h * .34, min(a, b) + .010 if s > 0 else max(a, b), e, .006)
        elif kind == "cup":
            w, h = .105, min(high, .105)
            if not gap: m.lathe([(.036, 0), (.048, h)], [c, WH], 10, (x + w / 2, y0 + s * .06, z)); m.lathe([(.049, h * .35), (.052, h * .75)], e, 10, (x + w / 2, y0 + s * .06, z - .0), caps=False)
        elif kind == "can":
            w, h = .068, min(high, .115)
            if not gap: m.lathe([(.027, 0), (.031, .008), (.031, h - .008), (.026, h)], [ST, c, ST], 10, (x + w / 2, y0 + s * .045, z))
        else:
            w, h = .10, min(high, .17)
            if not gap: m.box(x + .004, x + w - .004, y0 + s * .015, y0 + s * .09, z, z + h, c, .002); m.front(x + w / 2, z + h * .55, w * .66, h * .4, min(y0 + s * .015, y0 + s * .09), e, .003)
        x += w


def cushion(m, x0, x1, y0, y1, z0, z1, c, r=.05): m.box(x0, x1, y0, y1, z0, z1, c, r, 3)


# ---------------- kitchen ----------------
def base_unit(m, c, panel, sink=False):
    carcass(m, -.55, .55, -.36, .40, .10, .89, c, (.48,), inner=INSIDE, top=not sink); m.box(-.55, .55, -.31, .40, 0, .10, IRON)
    m.box(-.012, .012, -.36, -.33, .12, .87, c)
    return [door("L", -.55, 0, .10, .88, -.36, c, panel=panel, hz=.76), door("R", 0, .55, .10, .88, -.36, c, panel=panel, hz=.76)]


def counter(m):
    d = base_unit(m, MINT, paint(.49, .64, .58)); m.box(-.55, .55, -.40, .40, .89, .93, TILE, .006); m.box(-.55, .55, .38, .40, .93, .95, STEEL); return d


def counter_upper(m):
    d = counter(m); carcass(m, -.55, .55, .02, .40, 1.60, 2.35, MINT, (1.96,), inner=INSIDE); m.box(-.012, .012, .02, .05, 1.62, 2.33, MINT)
    return d + [door("UL", -.55, 0, 1.60, 2.35, .02, MINT, panel=paint(.49, .64, .58), hz=1.72), door("UR", 0, .55, 1.60, 2.35, .02, MINT, panel=paint(.49, .64, .58), hz=1.72)]


def counter_sink(m):
    d = base_unit(m, MINT, paint(.49, .64, .58), True)
    for a in ((-.55, -.40, -.40, .40), (.10, .55, -.40, .40), (-.40, .10, -.40, -.27), (-.40, .10, .20, .40)): m.box(*a, .89, .925, STEEL)
    m.box(-.40, .10, -.27, .20, .73, .74, STEEL); m.box(-.40, -.39, -.27, .20, .74, .90, STEEL); m.box(.09, .10, -.27, .20, .74, .90, STEEL); m.box(-.39, .09, -.27, -.26, .74, .90, STEEL); m.box(-.39, .09, .19, .20, .74, .90, STEEL)
    m.lathe([(.045, .741), (.030, .746)], DG, 12, (-.15, -.03, 0)); m.box(-.55, .55, .375, .40, .925, .95, STEEL)
    for k in range(6): m.box(.17 + k * .06, .18 + k * .06, -.30, .22, .925, .930, STEEL)
    m.cyl(-.15, .29, .92, .028, .03, CH); m.tube([(-.15, .29, .94), (-.15, .29, 1.13), (-.15, .25, 1.19), (-.15, .12, 1.19), (-.15, .08, 1.14)], .012, CH, 8); m.box(-.13, -.06, .28, .30, .97, .985, CH, .003)
    for x, z in ((.26, 0), (.31, .012), (.37, .02)): m.lathe([(.05, .932 + z), (.10, .950 + z), (.102, .954 + z), (.05, .940 + z)], EN, 14, (x, -.02, 0))
    m.lathe([(.034, .931), (.042, 1.02), (.038, 1.02), (.030, .94)], cloth(.68, .22, .16), 10, (.45, .14, 0)); m.box(.02, .08, .30, .36, .925, 1.05, (.20, .52, .30), .012, 2); return d


def stove(m):
    d = base_unit(m, MINT, paint(.49, .64, .58)); m.box(-.55, .55, -.40, .40, .84, .86, STEEL); S = paint(.74, .73, .70)
    m.box(-.37, .37, -.27, .27, .905, .985, S, .012, 2); m.box(-.55, .55, -.40, .40, .86, .905, TILE, .006); m.box(-.355, .355, -.225, .255, .985, .990, STEEL)
    for x in (-.19, .19):
        m.lathe([(.115, .990), (.105, .996), (.02, .992)], paint(.36, .33, .30), 16, (x, .02, 0)); m.lathe([(.045, .99), (.045, 1.012), (.030, 1.018)], IRON, 14, (x, .02, 0));
        for k in range(4): a = PI / 4 + k * PI / 2; m.tube([(x + math.cos(a) * .125, .02 + math.sin(a) * .125, .99), (x + math.cos(a) * .115, .02 + math.sin(a) * .115, 1.025), (x + math.cos(a) * .04, .02 + math.sin(a) * .04, 1.025)], .006, IRON, 5)
        m.dial(x, -.27, .945, .030, BK, .025)
    m.front(0, .945, .10, .018, -.27, RD); m.tube([(.37, .22, .94), (.47, .26, .93), (.50, .33, .93), (.50, .375, .96)], .009, cloth(.72, .52, .18), 6)
    m.lathe([(.10, 1.027), (.115, 1.035), (.115, 1.11), (.119, 1.112)], paint(.72, .60, .28), 18, (.19, .02, 0)); m.lathe([(.118, 1.112), (.09, 1.130), (.015, 1.136)], paint(.72, .60, .28), 18, (.19, .02, 0)); m.lathe([(.010, 1.134), (.018, 1.150)], BK, 8, (.19, .02, 0))
    for s in (-1, 1): m.box(.19 + s * .115, .19 + s * .155, 0, .04, 1.075, 1.088, BK, .004)
    return d


def fridge(m):
    c = enamel(.66, .71, .62); carcass(m, -.44, .44, -.28, .36, .06, 1.79, c, (.42, .72, 1.02, 1.36), .04, enamel(.80, .80, .76)); m.box(-.42, .42, -.24, .34, 0, .06, BK); m.box(-.44, .44, -.28, -.02, 1.24, 1.28, c)
    m.box(-.40, .40, -.24, .33, 1.24, 1.28, EN); out = []
    for n, z0, z1, h in (("Fridge", .07, 1.25, 1.02), ("Freezer", 1.27, 1.79, 1.42)):
        f = F(); f.box(-.44, .44, -.355, -.28, z0, z1, c, .025, 3); f.box(-.39, .39, -.285, -.272, z0 + .04, z1 - .04, GY); f.box(-.40, -.375, -.40, -.385, h - .13, h + .13, CH, .005)
        for s in (-1, 1): f.box(-.397, -.378, -.39, -.35, h + s * .11 - .01, h + s * .11 + .01, CH)
        if n == "Freezer": f.front(.25, 1.68, .20, .035, -.355, CH)
        else:
            f.front(.10, 1.10, .15, .20, -.355, (.86, .82, .62), .002); f.front(.27, .98, .11, .15, -.355, (.78, .86, .86), .002)
            for x, z, k in ((.10, 1.20, RD), (.27, 1.05, YE), (-.10, 1.12, GN)): f.front(x, z, .025, .025, -.357, k, .006)
        out.append((f"door{n}_hingeR", f))
    return out


def fridge_small(m):
    c = enamel(.80, .77, .68); carcass(m, -.33, .33, -.19, .265, .03, 1.09, c, (.36, .64), .035, enamel(.82, .82, .78)); m.box(-.30, .30, -.16, .25, 0, .03, BK); m.box(-.295, .295, -.10, .25, .84, .86, EN); m.box(-.295, .295, -.10, -.09, .86, 1.055, enamel(.66, .72, .76))
    f = F(); f.box(-.33, .33, -.255, -.19, .04, 1.09, c, .022, 3); f.box(-.29, .29, -.196, -.182, .08, 1.05, GY); f.box(-.31, -.285, -.285, -.255, .72, .92, WAL, .004); f.front(.18, 1.0, .15, .03, -.255, CH); f.front(.05, .60, .14, .19, -.255, (.80, .30, .22), .002); f.front(.05, .62, .11, .08, -.257, WH, .001)
    return [("door_hingeR", f)]


# ---------------- tables and desks ----------------
def table(m):
    m.box(-.80, .80, -.475, .475, .725, .76, wood(.52, .34, .19), .008); m.box(-.80, .80, -.480, -.474, .728, .757, paint(.60, .60, .58)); m.box(-.80, .80, .474, .480, .728, .757, paint(.60, .60, .58))
    for y in (-.41, .41): m.box(-.72, .72, y - .012, y + .012, .665, .725, IRON)
    for x in (-.72, .72): m.box(x - .012, x + .012, -.41, .41, .665, .725, IRON)
    for x in (-.72, .72):
        for y in (-.41, .41): m.cyl(x, y, .02, .020, .705, STEEL, 10); m.cyl(x, y, 0, .024, .03, BK, 10)


def desk_top(m, w, d, c, h=.76): m.box(-w / 2, w / 2, -d / 2, d / 2, h - .035, h, c, .005)


def desk(m):
    G = paint(.42, .45, .42); desk_top(m, 1.5, .8, wood(.47, .31, .18)); carcass(m, .28, .73, -.36, .37, .06, .725, G, (), .02, G)
    m.box(-.73, -.70, -.36, .37, 0, .725, G); m.box(-.70, .28, .34, .36, .30, .725, G); m.box(.30, .71, -.33, .35, 0, .06, IRON); m.box(-.70, .28, -.34, -.32, .66, .725, G)
    t = F(); t.box(-.50, .12, -.33, .10, .759, .7625, (.16, .30, .24)); t.box(-.40, -.19, -.26, .03, .762, .7642, WH); t.box(-.14, .08, -.24, .06, .762, .7646, (.62, .56, .40), .002)
    for k, c in enumerate(((.20, .30, .48), (.52, .16, .13), (.70, .62, .44), (.22, .34, .26))): t.box(.30 + (k % 2) * .012, .60 + (k % 2) * .012, -.06, .18, .76 + k * .042, .800 + k * .042, c, .003); t.box(.305, .595, -.055, .185, .768 + k * .042, .792 + k * .042, WH)
    for k, c in enumerate(BOOKS[:7]): t.box(-.62 + k * .045, -.578 + k * .045, .12, .34, .76, 1.02 + (k % 3) * .02, c, .003)
    t.lathe([(.035, .76), (.038, .86), (.034, .86), (.030, .77)], paint(.50, .20, .16), 10, (.18, .22, 0))
    for k in range(4): t.tube([(.18, .22, .78), (.17 + k * .012, .20 + k * .012, .92)], .0035, (YE, BL, BK, RD)[k], 5)
    return [drawer(str(k), .30, .71, z0, z1, -.36, .55, G) for k, (z0, z1) in enumerate(((.08, .38), (.38, .55), (.55, .72)))] + [("things", t)]


def desk_corner(m):
    c = wood(.50, .36, .22); m.box(-.95, .95, .25, .95, .715, .75, c, .005); m.box(.25, .95, -.95, .25, .715, .75, (*c, 1), .005)
    G = paint(.50, .50, .46)
    for x, y in ((-.90, .30), (-.90, .90), (.90, .90), (.90, -.90), (.30, -.90), (.30, .30)): m.box(x - .02, x + .02, y - .02, y + .02, 0, .715, G)
    m.box(-.88, .88, .905, .92, .30, .70, G); m.box(.905, .92, -.88, .88, .30, .70, G)
    carcass(m, -.86, -.44, .32, .88, .10, .70, G, (), .018, G);
    t = F(); books(t, -.36, .22, .70, .75, .27, .7); t.box(.55, .85, -.60, -.38, .749, .754, WH); t.box(.52, .82, -.30, -.09, .75, .80, cloth(.24, .32, .44), .005)
    return [drawer(str(k), -.84, -.46, .12 + k * .19, .31 + k * .19, .32, .46, G) for k in range(3)] + [("things", t)]


def chair_desk(m):
    c = hide(.10, .10, .11)
    for k in range(5):
        a = PI / 2 + k * 2 * PI / 5; x, y = math.cos(a) * .24, math.sin(a) * .24; m.tube([(0, 0, .10), (x, y, .065)], .018, IRON, 6); m.lathe([(.026, -.012), (.026, .012)], BK, 8, (x, y, .028), "x")
    m.cyl(0, 0, .08, .025, .34, STEEL); m.box(-.10, .10, -.10, .10, .40, .43, IRON); cushion(m, -.255, .255, -.26, .23, .43, .52, c, .04)
    m.tube([(0, .16, .42), (0, .27, .44), (0, .275, .62)], .016, IRON, 6); m.at = Matrix.Translation((0, .225, .58)) @ Matrix.Rotation(-.10, 4, "X"); cushion(m, -.235, .235, -.035, .035, 0, .42, c, .03); m.at = Matrix()
    for s in (-1, 1): m.tube([(s * .24, .08, .45), (s * .275, .08, .50), (s * .275, .08, .66)], .012, IRON, 6); m.box(s * .275 - .025, s * .275 + .025, -.13, .14, .66, .69, BK, .010, 2)


def coffee_table_kn(m):
    c = wood(.36, .20, .11); m.box(-.60, .60, -.35, .35, .41, .45, c, .010, 2); m.box(-.52, .52, -.28, .28, .14, .155, c); legs(m, .53, .28, .41, c, .055)
    t = F()
    for k, q in enumerate(((.60, .20, .16), (.20, .32, .46), (.72, .64, .42))): t.box(-.40 + k * .02, -.16 + k * .02, -.12, .18, .155 + k * .010, .164 + k * .010, q)
    return [("things", t)]


def cross_table(m):
    m.box(-.92, .92, -.485, .485, .71, .75, wood(.45, .32, .20), .006)
    for x in (-.70, .70):
        for s in (-1, 1): m.tube([(x, s * .40, .71), (x, -s * .40, .02)], .020, IRON, 6); m.cyl(x, s * .40, 0, .026, .03, BK, 8)
        m.box(x - .02, x + .02, -.44, .44, .69, .71, IRON)
    m.tube([(-.70, 0, .365), (.70, 0, .365)], .016, IRON, 6)


def low_table(m):
    c = wood(.27, .12, .07); m.box(-.60, .60, -.375, .375, .315, .35, c, .008); m.box(-.55, .55, -.325, .325, .275, .315, c)
    for x in (-.52, .52):
        for y in (-.295, .295): m.box(x - .035, x + .035, y - .035, y + .035, 0, .30, c, .010, 2, (1.25, 1.25))
    for x in (-.4, .4): m.top(x, 0, .10, .10, .35, (.62, .66, .60), .001); m.top(x, 0, .05, .05, .351, (.46, .54, .60), .001)
    m.top(0, 0, .16, .10, .35, (.62, .66, .60), .001)


def round_table(m): m.lathe([(.60, .72), (.61, .73), (.60, .755), (.02, .756)], ("wood", (.55, .40, .24), 0), 28); m.lathe([(.26, 0), (.25, .03), (.05, .06), (.04, .70), (.18, .72)], IRON, 18)


def chair(m):
    c = wood(.44, .28, .16); legs(m, .185, .185, .43, c, .036); m.box(-.21, .21, -.21, .21, .43, .455, c, .008); cushion(m, -.19, .19, -.19, .18, .455, .49, hide(.42, .16, .12), .016)
    for s in (-1, 1): m.box(s * .185 - .018, s * .185 + .018, .185, .215, .43, .93, c)
    for z in (.60, .73, .86): m.box(-.18, .18, .19, .21, z, z + .06, c)
    m.box(-.17, .17, -.19, -.175, .20, .23, c)


# ---------------- shelves and cupboards ----------------
def bookcase_low(m): carcass(m, -.475, .475, -.17, .17, .05, .95, OAK, (.36, .65), .025, OAK); m.box(-.45, .45, -.15, .16, 0, .05, WAL); t = F(); books(t, -.44, .30, -.13, .075, .26, .8); books(t, -.05, .44, -.13, .38, .24, 1); return [("things", t)]


def bookcase(m):
    c = wood(.46, .30, .17); carcass(m, -.45, .45, -.17, .17, .06, 2.0, c, (.42, .80, 1.16, 1.52), .025, c); m.box(-.43, .43, -.15, .16, 0, .06, WAL); t = F()
    books(t, -.42, .42, -.13, .085, .31, 1); books(t, -.42, .42, -.13, .44, .31, .55); books(t, .02, .42, -.13, 1.18, .29, 1); return [("things", t)]


def bookcase_wide(m):
    c = wood(.38, .23, .13); carcass(m, -1.0, 1.0, -.20, .20, .06, 2.0, c, (.44, .82, 1.20, 1.58), .028, c); m.box(-.97, .97, -.18, .19, 0, .06, WAL)
    for x in (-.34, .34): m.box(x - .012, x + .012, -.19, .19, .08, 1.98, c)
    t = F()
    for a, b, z, f in ((-.97, -.36, .09, 1), (-.32, .32, .09, .6), (.36, .97, .47, 1), (-.97, -.36, .85, .7), (-.32, .32, 1.23, 1), (.36, .97, 1.61, .8)): books(t, a, b, -.15, z, .32, f)
    t.box(.42, .74, -.14, .12, .088, .30, (.60, .46, .29), .003); t.lathe([(.05, 1.23), (.07, 1.29), (.03, 1.38), (.045, 1.42)], enamel(.45, .56, .50), 12, (.60, -.02, 0)); return [("things", t)]


def bookshelf_qh(m):
    c = wood(.60, .44, .27); carcass(m, -.52, .52, -.16, .16, .05, 2.0, c, (.42, .76, 1.08, 1.40, 1.70), .022, c); m.box(-.50, .50, -.14, .15, 0, .05, WAL); m.box(-.011, .011, -.15, .15, .07, 1.09, c); t = F()
    books(t, -.49, -.02, -.13, .075, .30, 1); books(t, .02, .49, -.13, .44, .28, 1); books(t, -.49, .49, -.13, 1.10, .27, .45); books(t, -.49, .2, -.13, 1.42, .25, 1); return [("things", t)]


def shelf_large(m):
    for x in (-.74, 0, .74):
        for y in (-.15, .15): m.box(x - .018, x + .018, y - .018, y + .018, 0, 2.0, paint(.36, .44, .40))
    for z in (.12, .56, 1.0, 1.44, 1.88): m.box(-.76, .76, -.17, .17, z, z + .012, PLY); [m.box(-.76, .76, y - .004, y + .004, z - .035, z + .008, paint(.36, .44, .40)) for y in (-.168, .168)]
    t = F()
    for x, w, z, h, c in ((-.68, .34, .132, .28, (.62, .47, .30)), (-.31, .28, .132, .22, (.58, .43, .27)), (.32, .36, .132, .33, (.64, .50, .33)), (-.66, .30, 1.452, .26, (.60, .45, .29)), (-.33, .30, 1.452, .20, (.56, .42, .27)), (.05, .55, 1.892, .10, (.44, .46, .44))):
        t.box(x, x + w, -.14, .14, z, z + h, c, .003); t.front(x + w / 2, z + h / 2, w * .5, h * .3, -.14, WH, .002); t.box(x + w / 2 - .025, x + w / 2 + .025, -.142, .142, z + h - .002, z + h + .002, TN)
    snacks(t, .02, .72, -.15, .1, 1.012, .2, "can"); return [("things", t)]


def bookcase_doors(m):                                              # the office's steel cabinet
    c = GREY; carcass(m, -.46, .46, -.24, .25, .06, 2.0, c, (.45, .84, 1.22, 1.60), .018, paint(.40, .42, .40)); m.box(-.45, .45, -.22, .24, 0, .06, IRON); out = []
    for s, n in ((-1, "L"), (1, "R")):
        name, d = door(n, *sorted((0, s * .46)), .06, 2.0, -.24, c, knob=CH, hz=1.05)
        for k in range(5): d.front(s * .23, 1.78 + k * .025, .24, .008, -.262, IRON, .003)
        if s < 0: d.front(-.23, 1.55, .14, .06, -.262, WH, .003)
        out.append((name, d))
    return out


def filing(m):
    c = OLIVE; carcass(m, -.24, .24, -.29, .31, .03, 1.32, c, (), .018, c); m.box(-.22, .22, -.27, .30, 0, .03, IRON); out = []
    for k in range(4):
        n, d = drawer(str(k), -.23, .23, .04 + k * .318, .35 + k * .318, -.29, .50, c, CH, paint(.36, .38, .32)); z = .28 + k * .318; d.front(0, z, .10, .045, -.31, CH, .004); d.front(0, z, .085, .032, -.314, WH, .001); d.dial(.18, -.31, z, .010, CH, .006, IRON)
        for j in range(9): d.box(-.18, .18, -.24 + j * .045, -.205 + j * .045, .07 + k * .318, .28 + k * .318 - (j % 3) * .012, random.choice([(.66, .56, .36), (.72, .64, .46), (.40, .48, .44)]))
        out.append((n, d))
    return out


def tv_cabinet(m):
    c = wood(.33, .19, .10); m.box(-.80, .80, -.25, .25, .46, .50, c, .006); carcass(m, -.78, .78, -.24, .24, .06, .46, c, (), .022, c); m.box(-.75, .75, -.22, .23, 0, .06, IRON)
    for x in (-.30, .30): m.box(x - .011, x + .011, -.23, .23, .08, .44, c)
    m.box(-.29, .29, -.21, .228, .27, .285, c); t = F()
    for k in range(8): t.box(-.70 + k * .040, -.664 + k * .040, -.12, .06, .082, .285, random.choice([BK, (.18, .20, .24), (.34, .12, .10)]), .002); t.front(-.682 + k * .040, .19, .026, .13, -.12, random.choice([WH, YE, TN]), .001)
    books(t, .33, .74, -.16, .082, .30, .8); return [("things", t)]


def tv_cabinet_doors(m):
    c = wood(.42, .25, .14); m.box(-.80, .80, -.25, .25, .51, .55, c, .006); carcass(m, -.78, .78, -.225, .24, .06, .51, c, (), .022, INSIDE); m.box(-.75, .75, -.20, .23, 0, .06, IRON)
    for x in (-.26, .26): m.box(x - .011, x + .011, -.22, .23, .08, .49, c)
    return [door("L", -.78, -.26, .06, .51, -.225, c, panel=wood(.50, .31, .18), pull="knob"), door("M", -.26, .26, .06, .51, -.225, c, "R", panel=wood(.50, .31, .18), pull="knob"), door("R", .26, .78, .06, .51, -.225, c, panel=wood(.50, .31, .18), pull="knob")]


def side_table(m):
    c = wood(.47, .29, .16); m.box(-.275, .275, -.225, .225, .59, .62, c, .006); carcass(m, -.255, .255, -.19, .21, .16, .59, c, (), .018, INSIDE); legs(m, .235, .185, .17, c, .036)
    return [drawer("0", -.24, .24, .175, .375, -.19, .34, c, YE, style="knob"), drawer("1", -.24, .24, .375, .575, -.19, .34, c, YE, style="knob")]


def nightstand(m):
    c = wood(.36, .21, .12); m.box(-.29, .29, -.23, .23, .57, .60, c, .008); carcass(m, -.27, .27, -.20, .22, .08, .57, c, (.34,), .02, INSIDE); legs(m, .245, .19, .09, c, .04)
    t = F(); t.box(-.18, .06, -.10, .08, .102, .13, BOOKS[1], .003); t.box(-.17, .05, -.09, .07, .13, .155, BOOKS[3], .003); return [drawer("0", -.25, .25, .37, .55, -.20, .34, c, YE, style="knob", panel=wood(.43, .26, .15)), ("things", t)]


def chest(m, w, h, d, cols, rows, c, front, style="knob"):
    m.box(-w / 2, w / 2, -d / 2, d / 2, h - .03, h, c, .008); carcass(m, -w / 2 + .02, w / 2 - .02, -d / 2 + .04, d / 2 - .01, .08, h - .03, c, (), .022, INSIDE); legs(m, w / 2 - .05, d / 2 - .05, .09, c, .05); out = []
    iw = (w - .084) / cols; ih = (h - .03 - .022 - .102) / rows
    for i in range(1, cols): x = -w / 2 + .042 + iw * i; m.box(x - .010, x + .010, -d / 2 + .05, d / 2 - .02, .10, h - .05, c)
    for i in range(cols):
        for j in range(rows): x = -w / 2 + .042 + iw * i; z = .102 + ih * j; out.append(drawer(f"{i}{j}", x, x + iw, z, z + ih, -d / 2 + .04, d - .14, front, YE, pulls=2 if iw > .6 else 1, style=style))
    return out


def drawer3(m): return chest(m, 1.95, .75, .50, 3, 2, wood(.40, .22, .12), wood(.48, .28, .16))
def dresser5(m): return chest(m, 1.60, .90, .50, 2, 3, wood(.56, .48, .37), wood(.62, .54, .42))


def jangnong(m):                                                    # the wardrobe of a Korean bedroom: two bodies side by side, quilts inside
    c, e = wood(.36, .17, .09), wood(.45, .22, .12); m.box(-.90, .90, -.29, .30, 2.02, 2.10, c, .010); m.box(-.88, .88, -.26, .29, 0, .10, c)
    for x0, x1 in ((-.88, 0), (0, .88)): carcass(m, x0, x1, -.27, .29, .10, 2.02, c, (1.02,), .022, INSIDE)
    out = []; t = F()
    for k, q in enumerate(((.62, .20, .22), (.80, .74, .62), (.24, .34, .50), (.70, .52, .22), (.42, .24, .40))): cushion(t, -.84, -.06, -.20, .24, .125 + k * .13, .25 + k * .13, cloth(*q), .035)
    for k, q in enumerate(((.74, .70, .60), (.52, .22, .20))): cushion(t, .08, .80, -.20, .24, 1.045 + k * .13, 1.17 + k * .13, cloth(*q), .035)
    for i in range(4):
        x0 = -.88 + i * .44; side = "L" if i % 2 == 0 else "R"; n, d = door(f"{i}", x0, x0 + .44, .10, 2.02, -.27, e, side, wood(.52, .28, .16), YE, hz=1.05); cx = x0 + .22
        for z in (.55, 1.55): d.lathe([(.075, 0), (.065, -.006), (.02, -.007)], YE, 14, (cx, -.299, z), "y"); d.lathe([(.040, -.006), (.030, -.011)], (.44, .33, .13), 8, (cx, -.299, z), "y")
        for z in (.16, 1.96): d.front(cx, z, .30, .018, -.292, YE, .002)
        for z in (.30, 1.06, 1.80): d.front(x0 + (.03 if side == "L" else .41), z, .028, .085, -.292, YE, .003)
        out.append((n, d))
    return out + [("things", t)]


def bath_cabinet(m):
    c = enamel(.78, .80, .76); carcass(m, -.26, .26, -.12, .145, .08, .90, c, (.34, .62), .018, c); legs(m, .235, .115, .09, STEEL, .025); t = F()
    for k, q in enumerate(((.70, .42, .42), (.48, .60, .66), (.80, .76, .64))): cushion(t, -.22, .10, -.09, .10, .10 + k * .055, .152 + k * .055, cloth(*q), .02)
    for x, h, q in ((-.18, .17, (.30, .54, .62)), (-.10, .14, (.82, .70, .34)), (-.02, .19, WH), (.07, .12, PK)): t.lathe([(.028, .358), (.028, .358 + h * .8), (.012, .358 + h * .86), (.012, .358 + h)], [q, q, WH], 10, (x, 0, 0))
    return [door("", -.26, .26, .08, .90, -.12, c, "L", glass=(.52, .60, .60), hz=.5), ("things", t)]


# ---------------- soft ----------------
def sofa_body(m, w, c, seats, d=.80, legs_=WAL, arm=.17):
    for x in (-w / 2 + .10, w / 2 - .10):
        for y in (-d / 2 + .08, d / 2 - .08): m.lathe([(.022, 0), (.032, .10)], legs_, 8, (x, y, 0))
    m.box(-w / 2 + .03, w / 2 - .03, -d / 2 + .04, d / 2 - .03, .10, .30, c, .03, 2); s = (w - 2 * arm) / seats
    for x in (-1, 1): cushion(m, *sorted((x * (w / 2 - arm), x * w / 2)), -d / 2 + .01, d / 2 - .04, .11, .60, c, .07)
    m.at = Matrix.Translation((0, d / 2 - .22, .26)) @ Matrix.Rotation(-.10, 4, "X"); cushion(m, -w / 2 + .04, w / 2 - .04, 0, .17, 0, .57, c, .07)
    for k in range(seats): cushion(m, -w / 2 + arm + s * k + .005, -w / 2 + arm + s * (k + 1) - .005, -.10, .05, .13, .56, c, .06)
    m.at = Matrix()
    for k in range(seats): cushion(m, -w / 2 + arm + s * k + .005, -w / 2 + arm + s * (k + 1) - .005, -d / 2, .17, .29, .44, c, .05)


def buttons(m, xs, z, y, c):
    for x in xs: m.lathe([(.016, .004), (.012, -.008)], c, 8, (x, y, z), "y")


def sofa(m): sofa_body(m, 1.81, hide(.32, .17, .09), 3, .78); cushion(m, -.70, -.34, -.10, .03, .43, .74, cloth(.62, .50, .24), .06)
def couch_qh(m): sofa_body(m, 2.05, cloth(.20, .27, .40), 3, .88); cushion(m, .42, .80, -.08, .05, .43, .76, cloth(.66, .60, .46), .06)
def lounge_chair_kn(m): sofa_body(m, .91, hide(.30, .28, .16), 1, .78)


def sofa_corner(m):
    c = cloth(.36, .30, .24); m.at = Matrix.Translation((0, .36, 0)); sofa_body(m, 1.81, c, 3, .78); m.at = Matrix(); m.box(.16, .87, -.74, 0, .10, .30, c, .03, 2); cushion(m, .15, .74, -.76, .01, .29, .44, c, .05)
    cushion(m, .73, .905, -.75, .02, .11, .60, c, .07); [m.lathe([(.022, 0), (.032, .10)], WAL, 8, (x, -.68, 0)) for x in (.24, .80)]


def mattress(m, x0, x1, y0, y1, z, quilt, sheet=cloth(.78, .75, .66), pillows=1, drop=.10):
    """Head at +y."""
    cushion(m, x0, x1, y0, y1, z, z + .18, sheet, .04); L = y1 - y0
    cushion(m, x0 - .025, x1 + .025, y0 - .025, y0 + L * .62, z + .18 - drop, z + .235, quilt, .035); m.box(x0 - .02, x1 + .02, y0 + L * .55, y0 + L * .66, z + .20, z + .255, cloth(.84, .82, .74), .02, 2)
    for k in range(5): a = y0 + L * (.08 + k * .11); m.box(x0 + .02 + k * .03, x1 - .10 + k * .015, a, a + .035, z + .225, z + .246, quilt, .010, 2)       # folds
    n = pillows; w = (x1 - x0) / n
    for k in range(n): m.at = Matrix.Translation((x0 + w * (k + .5), y1 - .24, z + .17)) @ Matrix.Rotation(.10 * (1 if k % 2 else -1), 4, "Z"); cushion(m, -min(.33, w * .42), min(.33, w * .42), -.17, .17, 0, .12, cloth(.82, .80, .72), .05); m.at = Matrix()


def bed_frame(m, w, L, c, head, z=.34):
    legs(m, w / 2 - .04, L / 2 - .05, z, c, .07)
    for s in (-1, 1): m.box(s * (w / 2 - .02) - .015, s * (w / 2 - .02) + .015, -L / 2 + .02, L / 2 - .02, z - .02, z + .12, c)
    m.box(-w / 2, w / 2, -L / 2, -L / 2 + .035, z - .02, z + .20, c, .008); m.box(-w / 2 + .03, w / 2 - .03, -L / 2 + .03, L / 2 - .05, z + .02, z + .045, PLY); m.box(-w / 2, w / 2, L / 2 - .045, L / 2, z - .04, head, c, .010, 2)


def bed_single(m): c = wood(.45, .27, .15); bed_frame(m, 1.06, 2.10, c, .98); [m.box(x - .10, x + .10, .995, 1.012, .62, .92, wood(.52, .33, .19), .008) for x in (-.34, 0, .34)]; mattress(m, -.49, .49, -1.0, .99, .385, cloth(.30, .40, .34))
def bed_double(m): c = wood(.30, .16, .09); bed_frame(m, 1.66, 2.14, c, 1.04); [cushion(m, x - .385, x + .385, .955, 1.03, .62, .98, hide(.34, .18, .11), .03) for x in (-.40, .40)]; mattress(m, -.79, .79, -1.02, .96, .385, cloth(.44, .15, .16), pillows=2)
def bed_king(m): c = wood(.24, .14, .09); bed_frame(m, 1.70, 2.14, c, 1.10); m.box(-.88, .88, 1.02, 1.07, 1.06, 1.13, c, .01, 2); mattress(m, -.81, .81, -1.02, 1.0, .385, cloth(.20, .26, .38), pillows=2)


def bed_bunk(m):
    c = paint(.30, .38, .46)
    for x in (-.50, .50):
        for y in (-1.02, 1.02): m.box(x - .025, x + .025, y - .025, y + .025, 0, 1.90, c)
        for z in (.34, 1.22): m.box(x - .015, x + .015, -1.0, 1.0, z, z + .07, c)
    for z in (.34, 1.22):
        m.box(-.49, .49, -1.0, 1.0, z + .03, z + .05, PLY)
        for y in (-1.02, 1.02): [m.box(-.48, .48, y - .012, y + .012, a, a + .035, c) for a in (z + .04, z + .32, z + .52)]
        mattress(m, -.465, .465, -.98, .98, z + .05, cloth(.42, .36, .22) if z < 1 else cloth(.24, .34, .42), drop=.05)
    for z in (1.50, 1.64): m.box(-.513, -.487, -.30, .98, z, z + .03, c)
    for z in (.25, .55, .85, 1.15): m.box(-.515, -.49, -.95, -.62, z, z + .03, c)
    m.box(-.515, -.49, -.63, -.60, .05, 1.60, c)


# ---------------- washing ----------------
def washer(m):                                                      # a top loader: the lid lifts, the drum is empty
    c = enamel(.82, .82, .77); m.box(-.29, .29, -.27, .30, 0, .04, BK); T = .025
    for a in ((-.31, -.31 + T, -.30, .32), (.31 - T, .31, -.30, .32), (-.31 + T, .31 - T, -.30, -.30 + T), (-.31 + T, .31 - T, .32 - T, .32)): m.box(*a, .04, .84, c)
    m.box(-.285, .285, -.275, .295, .04, .07, c); m.lathe([(.05, .16), (.24, .16), (.255, .20), (.255, .80), (.285, .835), (.262, .835), (.240, .80), (.235, .22), (.02, .19)], STEEL, 20, (0, -.03, 0), caps=False)
    for a in ((-.31, .31, -.30, -.25), (-.31, .31, .22, .32), (-.31, -.22, -.25, .22), (.22, .31, -.25, .22)): m.box(*a, .82, .845, c)
    m.lathe([(.10, .19), (.05, .26), (.02, .27)], GY, 12, (0, -.03, 0)); m.prism([(.17, .84), (.32, .84), (.32, .93), (.22, .93)], -.31, .31, enamel(.60, .66, .66))
    m.at = Matrix.Translation((0, .195, .885)) @ Matrix.Rotation(math.radians(61), 4, "X"); m.keys(5, 1, -.05, 0, .28, .028, 0, WH, .3); m.top(.20, 0, .10, .035, 0, (.10, .16, .12)); m.top(.20, 0, .06, .015, .004, LR, .001); m.at = Matrix()
    m.front(-.16, .70, .16, .035, -.30, (.24, .36, .56), .002); m.tube([(.24, .32, .80), (.24, .345, .78), (.24, .345, .10), (.20, .345, .02)], .014, GY, 6)
    l = F(); l.box(-.30, .30, -.295, .165, .846, .872, enamel(.74, .77, .76), .010, 2); l.box(-.19, .19, -.22, .10, .871, .876, (.24, .30, .32)); l.front(0, .858, .12, .014, -.295, GY, .008); return [("lid", l)]


def porthole(m, name, x, z, y, c, r=.20):
    """A round window in a square leaf, and the drum behind it."""
    m.lathe([(r * .86, .02), (r * .95, .06), (r * .95, .44), (.01, .45)], STEEL, 20, (x, y, z), "y", caps=False)
    d = F(); d.lathe([(r, 0), (r * 1.08, -.012), (r * 1.02, -.040), (r * .80, -.046), (r * .74, -.020)], CH, 24, (x, y, z), "y", caps=False); d.lathe([(r * .76, -.004), (r * .62, -.030), (.01, -.040)], (.13, .17, .19), 20, (x, y, z), "y"); d.box(x - r * 1.12, x - r * .92, y - .055, y - .025, z - .05, z + .05, DG, .006)
    return (f"door{name}_hingeR", d)


def drum_body(m, z0, z1, c, z, r=.20):
    w, y0, y1 = .33, -.31, .33; T = .02
    m.box(-w, -w + T, y0, y1, z0, z1, c); m.box(w - T, w, y0, y1, z0, z1, c); m.box(-w + T, w - T, y1 - T, y1, z0, z1, c); m.box(-w + T, w - T, y0, y1 - T, z1 - T, z1, c); m.box(-w + T, w - T, y0, y1 - T, z0, z0 + T, c)
    # the front with a round hole in it
    n = 24; b = m.bm; f = []
    ring = [(math.cos(2 * PI * k / n), math.sin(2 * PI * k / n)) for k in range(n)]
    for yy in (y0, y0 + T):
        inner = m._verts([(x * r, yy, z + q * r) for x, q in ring]); outer = []
        for x, q in ring:
            s = min((w - T) / abs(x) if abs(x) > 1e-6 else 9, ((z1 - T - z) / q if q > 1e-6 else (z - z0 - T) / -q if q < -1e-6 else 9)); outer.append((x * s, yy, z + q * s))
        outer = m._verts(outer); f += [b.faces.new((inner[k], outer[k], outer[(k + 1) % n], inner[(k + 1) % n])) for k in range(n)]
    m._done(f, c); m.lathe([(r, 0), (r, T)], c, n, (0, y0, z), "y", caps=False)


def corners(m, c, z0, z1):                                          # what the ring of the front leaves open in its corners
    for sx in (-1, 1): m.box(*sorted((sx * .31, sx * .205)), -.312, -.300, z0, z1, c)


def dryer(m):
    c = enamel(.80, .80, .76); m.box(-.31, .31, -.28, .32, 0, .05, BK); drum_body(m, .05, .90, c, .44); corners(m, c, .07, .88); m.front(0, .815, .60, .10, -.311, enamel(.60, .65, .66), .006); m.dial(.20, -.317, .815, .035, DG, .022); m.keys(3, 1, -.10, .815, .20, .025, -.317, WH, .3, .005, "front"); m.front(-.24, .84, .06, .02, -.317, RD, .002)
    return [porthole(m, "", 0, .44, -.31, c)]


def washer_stack(m):
    c = enamel(.70, .74, .70); m.box(-.31, .31, -.28, .32, 0, .05, BK); out = []
    for n, z0, z1, z, k in (("Low", .05, .95, .44, .84), ("Top", .95, 1.90, 1.36, 1.76)):
        drum_body(m, z0, z1, c, z); corners(m, c, z0 + .02, z1 - .02); m.front(0, k, .60, .12, -.311, STEEL, .006); m.front(-.18, k, .10, .07, -.317, BK, .004); m.front(-.18, k + .012, .05, .008, -.321, (.70, .60, .30), .002); m.front(.02, k, .16, .05, -.317, (.68, .20, .14), .002); m.front(.02, k, .11, .012, -.319, WH, .001); m.dial(.20, -.317, k, .032, DG, .02); out.append(porthole(m, n, 0, z, -.31, c))
    return out


# ---------------- bathroom ----------------
def toilet(m):
    c = enamel(.86, .85, .79); m.lathe([(.13, 0), (.115, .05), (.10, .20), (.17, .34), (.195, .385), (.150, .390), (.13, .33), (.05, .22), (.01, .21)], c, 20, (0, -.12, 0), sy=1.25, caps=False); m.box(-.12, .12, .05, .34, 0, .36, c, .03, 2)
    s = (.80, .78, .70); m.lathe([(.198, .388), (.202, .402), (.150, .404), (.146, .390)], s, 22, (0, -.12, 0), sy=1.25, caps=False); m.at = Matrix.Translation((0, .125, .415)) @ Matrix.Rotation(math.radians(80), 4, "X"); m.lathe([(.198, 0), (.200, .016), (.02, .022)], s, 22, (0, .23, -.01), sy=1.2); m.at = Matrix()
    m.box(-.21, .21, .19, .385, .38, .74, c, .02, 2); m.box(-.22, .22, .18, .395, .74, .78, c, .012, 2); m.box(-.17, -.10, .165, .19, .68, .70, CH, .004); m.lathe([(.075, .27), (.07, .272)], (.34, .30, .20), 14, (0, -.13, 0), sy=1.2)


def bathtub(m):
    c = enamel(.84, .83, .77); X, Y, T = .85, .40, .07
    for a in ((-X, X, -Y, -Y + T), (-X, X, Y - T, Y), (-X, -X + T, -Y + T, Y - T), (X - T, X, -Y + T, Y - T)): m.box(*a, .03, .58, c, .012, 2)
    m.box(-X + T, X - T, -Y + T, Y - T, .10, .14, c); m.box(-X + .02, X - .02, -Y + .02, Y - .02, 0, .04, stone(.50, .50, .47))
    for k in range(17): m.box(-X + .02 + k * .10, -X + .11 + k * .10, -Y - .004, -Y + .002, .06, .54, (.52, .62, .62), .002)
    m.top(0, 0, 1.2, .40, .14, (.44, .38, .26), .002); m.lathe([(.03, .143), (.025, .147)], DG, 12, (.62, 0, 0)); m.tube([(.80, .10, .58), (.80, .10, .66), (.70, .10, .67), (.67, .10, .63)], .014, CH, 8); [m.lathe([(.022, .58), (.026, .62), (.015, .64)], CH, 10, (.80, y, 0)) for y in (0, .20)]


def bath_sink(m):
    c = enamel(.86, .85, .80); m.lathe([(.11, 0), (.085, .05), (.075, .60), (.12, .72)], c, 16, (0, .08, 0)); m.lathe([(.10, .70), (.24, .76), (.27, .86), (.265, .875), (.225, .87), (.19, .79), (.03, .765)], c, 24, (0, 0, 0), sy=.82, caps=False); m.box(-.26, .26, .13, .235, .76, .885, c, .015, 2)
    m.lathe([(.024, .767), (.02, .770)], DG, 10); m.top(0, -.02, .10, .08, .768, (.50, .42, .27), .001); m.tube([(0, .17, .88), (0, .17, .96), (0, .09, .97), (0, .06, .94)], .012, CH, 8); [m.lathe([(.020, .885), (.024, .915), (.012, .93)], CH, 10, (x, .18, 0)) for x in (-.12, .12)]; m.box(-.23, -.14, -.02, .04, .875, .90, (.72, .82, .66), .010, 2)


def shower(m):
    c = paint(.62, .63, .62); m.box(-.45, .45, -.45, .45, 0, .10, enamel(.80, .79, .73), .012, 2); m.box(-.38, .38, -.38, .38, .10, .104, stone(.52, .54, .52)); G = (.50, .60, .60)
    for x in (-.43, .43):
        for y in (-.43, .43): m.box(x - .02, x + .02, y - .02, y + .02, .10, 2.08, c)
    for z in (.10, 2.05): [m.box(-.43, .43, y - .015, y + .015, z, z + .03, c) for y in (-.43, .43)]; [m.box(x - .015, x + .015, -.43, .43, z, z + .03, c) for x in (-.43, .43)]
    for x0, x1, y0, y1 in ((-.43, -.424, -.41, .41), (.424, .43, -.41, .41)): m.box(x0, x1, y0, y1, .13, 1.40, G)
    m.box(-.41, .41, .424, .43, .13, 2.05, enamel(.70, .76, .74)); m.tube([(.15, .41, 1.10), (.15, .39, 1.12), (.15, .39, 1.90), (.15, .26, 1.96)], .011, CH, 8); m.lathe([(.02, 1.97), (.07, 1.93), (.07, 1.92)], CH, 14, (.15, .24, 0)); m.box(.09, .21, .38, .42, 1.06, 1.12, CH, .008); m.lathe([(.04, .106), (.035, .109)], DG, 12)
    d = F(); d.box(-.41, -.385, -.445, -.425, .14, 2.03, c); d.box(.385, .41, -.445, -.425, .14, 2.03, c); d.box(-.385, .385, -.445, -.425, .14, .17, c); d.box(-.385, .385, -.445, -.425, 2.0, 2.03, c); d.box(-.385, .385, -.438, -.432, .17, 1.35, G); d.box(.33, .345, -.475, -.445, .95, 1.15, CH, .003); return [("door_hingeL", d)]


# ---------------- hall and corners ----------------
def bench(m):
    c = wood(.40, .24, .13)
    for x in (-1.0, 0, 1.0): m.box(x - .02, x + .02, -.20, .20, 0, .03, IRON); m.box(x - .02, x + .02, -.03, .03, .03, .40, IRON); m.box(x - .02, x + .02, -.22, .22, .38, .41, IRON)
    for k in range(4): m.box(-1.22, 1.22, -.235 + k * .12, -.125 + k * .12, .41, .445, c, .008)


def coat_stand(m):
    c = WAL; m.lathe([(.022, .05), (.028, .5), (.022, 1.0), (.028, 1.5), (.020, 1.70), (.034, 1.74), (.012, 1.80)], c, 10)
    for k in range(4): a = PI / 4 + k * PI / 2; x, y = math.cos(a), math.sin(a); m.tube([(0, 0, .30), (x * .15, y * .15, .16), (x * .27, y * .27, .02)], .017, c, 6); m.tube([(0, 0, 1.52), (x * .10, y * .10, 1.55), (x * .17, y * .17, 1.66), (x * .20, y * .20, 1.70)], .012, c, 6); m.lathe([(.017, -.014), (.020, 0), (.012, .016)], c, 8, (x * .20, y * .20, 1.70))
    coat(m, .13, .13, 1.58, (.20, .22, .26)); m.lathe([(.16, 1.68), (.155, 1.695), (.09, 1.70), (.08, 1.79), (.02, 1.80)], cloth(.34, .28, .20), 14, (-.14, -.14, .0))


def coat(m, x, y, z, c):
    m.at = Matrix.Translation((x, y, z)); m.lathe([(.05, 0), (.12, -.06), (.14, -.30), (.17, -.80), (.16, -.82), (.02, -.80)], cloth(*c), 10, sy=.55); [m.tube([(s * .11, 0, -.07), (s * .155, -.02, -.35), (s * .16, -.03, -.58)], .038, cloth(*c), 7) for s in (-1, 1)]; m.at = Matrix()


def coat_rack(m):                                                   # a shoe cupboard with hooks over it
    c = wood(.44, .28, .16); m.box(-.30, .30, -.16, .17, .72, .75, c, .006); carcass(m, -.29, .29, -.15, .17, .04, .72, c, (.26, .48), .018, INSIDE); m.box(-.30, .30, .145, .17, .75, 1.80, c); m.box(-.30, .30, -.02, .145, 1.72, 1.75, c)
    for x in (-.20, 0, .20): m.tube([(x, .145, 1.56), (x, .09, 1.56), (x, .07, 1.60)], .009, CH, 6)
    t = F(); coat(t, .16, .055, 1.60, (.38, .16, .14))
    for x, z, q in ((-.20, .06, BK), (-.05, .06, (.34, .20, .12)), (.12, .06, (.62, .60, .55)), (-.16, .278, (.42, .12, .12)), (.06, .278, (.20, .26, .36)), (.12, .498, BK)):
        for s in (-.035, .035): t.box(x + s - .030, x + s + .028, -.11, .10, z, z + .05, q, .018, 2); t.box(x + s - .028, x + s + .026, -.01, .10, z + .04, z + .085, q, .012, 2)
    return [("things", t)]


def leaf(m, base, a, tilt, L, w, c, n=5):
    """One leaf: an arched strip."""
    d = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-math.sin(a), math.cos(a), 0)); prev = None; fs = []
    for k in range(n + 1):
        t = k / n; p = Vector(base) + d * (L * t * math.cos(tilt)) + Vector((0, 0, L * (t * math.sin(tilt) - .55 * t * t * math.cos(tilt)))); ww = w * math.sin(PI * min(.97, .12 + t * .86)); q = m._verts([p - s * ww, p + Vector((0, 0, -.12 * w)), p + s * ww])
        if prev: fs += [m.bm.faces.new((prev[0], prev[1], q[1], q[0])), m.bm.faces.new((prev[1], prev[2], q[2], q[1]))]
        prev = q
    m._done(fs, c)


def plant(m):                                                       # a rubber tree in a plastic pot
    m.lathe([(.13, 0), (.17, .26), (.185, .27), (.185, .30), (.165, .30), (.155, .25), (.01, .245)], (.42, .22, .14), 16); m.lathe([(.155, .252), (.02, .262)], (.12, .08, .05), 14)
    m.tube([(0, 0, .24), (.02, .01, .55), (-.01, .02, .85), (.01, 0, 1.08)], .013, wood(.34, .24, .15), 6)
    for k in range(17): z = .46 + k * .040; leaf(m, (.01, .01, z), k * 2.4, .75 + k * .02, .27 - k * .005, .055, cloth(*((.13, .24, .11), (.17, .29, .13), (.30, .31, .12))[k % 7 // 3]))


def houseplant(m):                                                  # snake plant
    m.lathe([(.12, 0), (.15, .24), (.16, .27), (.14, .27), (.13, .22), (.01, .215)], enamel(.44, .52, .50), 16); m.lathe([(.13, .222), (.02, .230)], (.12, .08, .05), 12)
    for k in range(13): a = k * 2.4; r = .02 + (k % 4) * .022; leaf(m, (math.cos(a) * r, math.sin(a) * r, .21), a, 1.36 + (k % 3) * .06, .52 + (k * 37 % 25) * .010, .032, cloth(*((.20, .30, .14), (.40, .42, .20))[k % 3 == 0]), 6)


def trash(m):                                                       # a swing-top bin with a bag hanging out
    c = (.30, .42, .50); m.lathe([(.125, 0), (.150, .42), (.158, .43), (.150, .44), (.138, .43), (.115, .02), (.01, .02)], c, 18, caps=False); m.lathe([(.157, .40), (.166, .435), (.150, .45)], (.70, .70, .66), 16, caps=False); m.lathe([(.156, .44), (.150, .52), (.09, .585), (.02, .60)], (.24, .34, .41), 18); m.box(-.075, .075, -.160, -.10, .47, .555, (.10, .11, .12), .010); m.front(0, .24, .10, .07, -.142, WH, .006)


def lamp(m, shade, square=False):
    m.lathe([(.14, 0), (.135, .025), (.03, .04)], IRON, 18); m.tube([(0, 0, .03), (0, 0, 1.30)], .011, paint(.52, .42, .22), 8); n = 4 if square else 18
    if square: m.at = Matrix.Rotation(PI / 4, 4, "Z")
    m.lathe([(.17 if square else .165, 1.28), (.13 if square else .10, 1.56), (.127 if square else .097, 1.56), (.166 if square else .161, 1.28)], shade, n, caps=False); m.at = Matrix(); m.lathe([(.022, 1.30), (.040, 1.38), (.020, 1.43)], (.86, .82, .66), 10)
    for k in range(3): a = k * 2 * PI / 3; m.tube([(0, 0, 1.50), (math.cos(a) * .10, math.sin(a) * .10, 1.55)], .004, IRON, 4)
    m.tube([(.05, .02, 1.28), (.05, .02, 1.12)], .002, CH, 4); m.lathe([(.006, 1.10), (.006, 1.12)], YE, 6, (.05, .02, 0))


def lamp_floor(m): lamp(m, cloth(.74, .62, .40))
def lamp_square(m): lamp(m, cloth(.72, .66, .52), True)


def crate_stack(m):                                                 # crates and cartons on a pallet
    for y in (-.42, 0, .42): m.box(-.55, .55, y - .05, y + .05, 0, .10, PINE)
    for k in range(7): m.box(-.55 + k * .16, -.42 + k * .16, -.47, .47, .10, .122, PINE)
    def crate(x, y, z, w, d, h, a):
        m.at = Matrix.Translation((x, y, z)) @ Matrix.Rotation(a, 4, "Z"); m.box(-w / 2 + .012, w / 2 - .012, -d / 2 + .012, d / 2 - .012, .01, h - .01, wood(.40, .29, .18)); n = 4
        for k in range(n):
            z0 = .012 + k * (h - .02) / n; z1 = z0 + (h - .02) / n - .014
            for s in (-1, 1): m.box(-w / 2, w / 2, *sorted((s * d / 2, s * (d / 2 - .014))), z0, z1, PINE); m.box(*sorted((s * w / 2, s * (w / 2 - .014))), -d / 2, d / 2, z0, z1, PINE)
        for sx in (-1, 1):
            for sy in (-1, 1): m.box(sx * w / 2 - .02, sx * w / 2 + .02, sy * d / 2 - .02, sy * d / 2 + .02, 0, h, wood(.55, .40, .24))
        for k in range(5): m.box(-w / 2, w / 2, -d / 2 + k * d / 5 + .005, -d / 2 + (k + 1) * d / 5 - .005, h - .012, h + .004, PINE)
        m.at = Matrix()
    def carton(x, y, z, w, d, h, a, c=(.60, .45, .28)):
        m.at = Matrix.Translation((x, y, z)) @ Matrix.Rotation(a, 4, "Z"); m.box(-w / 2, w / 2, -d / 2, d / 2, 0, h, c, .006); m.box(-.03, .03, -d / 2 - .002, d / 2 + .002, h * .72, h + .002, TN); m.front(w * .18, h * .45, w * .36, h * .32, -d / 2, WH, .002); m.at = Matrix()
    crate(-.24, 0, .122, .56, .84, .46, 0); crate(.31, .19, .122, .44, .48, .46, .03); carton(.31, -.27, .122, .42, .34, .30, -.05); carton(-.26, .16, .588, .46, .40, .32, .10); carton(-.22, -.24, .588, .36, .30, .22, -.2, (.54, .40, .25)); crate(.30, .18, .588, .40, .44, .34, -.06)


# ---------------- Korea ----------------
def onggi(m):                                                       # sauce jars: brown glaze, a saucer for a lid
    G = [enamel(.23, .12, .07), enamel(.28, .15, .08), enamel(.19, .10, .06)]
    for x, y, s, k in ((-.42, .10, 1.0, 0), (.22, .16, .82, 1), (-.02, -.34, .55, 2), (.60, -.18, .48, 0), (-.56, -.40, .40, 1)):
        g = G[k]; p = [(.16, 0), (.27, .16), (.315, .34), (.29, .52), (.215, .64), (.225, .67), (.20, .672)]; m.lathe([(r * s, h * s) for r, h in p], g, 22, (x, y, 0), caps=True)
        m.lathe([(r * s, h * s) for r, h in ((.236, .665), (.245, .70), (.15, .745), (.05, .755), (.05, .785), (.02, .79))], g, 20, (x, y, 0))
        for h in (.44, .47): m.lathe([(.302 * s, (h - .006) * s), (.311 * s, h * s), (.300 * s, (h + .006) * s)], (.36, .22, .12), 22, (x, y, 0), caps=False)


def konbini_shelf(m):                                               # the shop's gondola, goods on both sides
    c = paint(.70, .70, .64); m.box(-1.0, 1.0, -.012, .012, .12, 1.50, c); m.box(-1.02, 1.02, -.33, .33, 0, .12, paint(.36, .37, .36)); t = F()
    for x in (-1.0, 0, 1.0): m.box(x - .02, x + .02, -.03, .03, .12, 1.54, STEEL)
    kinds = ["bag", "box", "cup", "can"]
    for i, (z, d) in enumerate(((.12, .33), (.48, .28), (.82, .26), (1.16, .24))):
        for s in (-1, 1):
            if i: m.box(-.99, .99, *sorted((s * .012, s * d)), z, z + .018, c)
            m.box(-.99, .99, *sorted((s * d, s * (d + .008))), z - .008 if i else z - .03, z + .034, (.72, .20, .15) if i % 2 else (.82, .70, .24)); zz = z + (.018 if i else 0)
            for k in range(7): m.front(-.86 + k * .28, z + .012, .06, .026, s * (d + .008) if s < 0 else s * (d + .012), WH, .003)
            free = (i + (s > 0)) % 4                                # one stretch in four stands empty: that is where an appliance may stand
            for h, (a, b) in enumerate(((-.96, -.04), (.04, .96))):
                if (i * 2 + h + (s > 0) * 3) % 4 != 0: snacks(t, a, b, s * (d - .012), 0, zz, .26, kinds[(i + h + (s > 0)) % 4])
    for x in (-.5, .5): m.box(x - .42, x + .42, -.010, .010, 1.52, 1.72, (.70, .18, .14), .004); [m.box(x - .34, x + .34, *y, 1.555, 1.60, (.80, .68, .26)) for y in ((-.013, -.009), (.009, .013))]
    return [("things", t)]


def register_counter(m):                                            # a shop's counter with sweets in the glass
    c = wood(.46, .29, .17); m.box(-.54, .54, -.29, .29, 1.01, 1.05, TILE, .006); carcass(m, -.52, .52, -.27, .27, .08, 1.01, c, (), .022, INSIDE, True); m.box(-.50, .50, -.25, .26, 0, .08, IRON)
    m.box(-.498, .498, -.262, -.250, .10, .50, c);
    for z in (.50, .74): m.box(-.498, .498, -.25, .24, z, z + .015, c)
    t = F(); snacks(t, -.48, .48, -.24, .1, .515, .20, "box"); snacks(t, -.48, .48, -.24, .1, .755, .20, "bag"); m.front(0, .30, .70, .26, -.262, (.72, .62, .40), .004); m.front(0, .30, .60, .17, -.266, (.62, .16, .12), .002)
    return [("things", t)]


def diner_counter(m):
    c = paint(.62, .20, .16); m.box(-.59, .59, -.30, .30, 1.0, 1.05, paint(.70, .70, .68), .010, 2); m.box(-.57, .57, -.20, .27, .10, 1.0, c); m.box(-.55, .55, -.17, .26, 0, .10, IRON)
    for k in range(12): m.box(-.555 + k * .095, -.488 + k * .095, -.212, -.198, .14, .96, paint(.70, .70, .68), .006)
    m.tube([(-.55, -.29, .20), (.55, -.29, .20)], .016, CH, 8); [m.tube([(x, -.20, .20), (x, -.29, .20)], .010, CH, 6) for x in (-.45, .45)]


def fireplace(m):
    B, S = [stone(.42, .20, .14), stone(.36, .17, .12), stone(.48, .25, .18)], stone(.56, .54, .50)
    for z in range(11):
        for i in range(8):
            x = -.76 + i * .19 + (.095 if z % 2 else 0); x1 = min(.74, x + .182)
            if x1 - x < .03: continue
            if z < 7 and x1 > -.42 and x < .42:
                if x < -.42: x1 = -.42
                elif x1 > .42: x = .42
                else: continue
            m.box(max(x, -.74), x1, -.20, .24, .06 + z * .092, .146 + z * .092, random.choice(B), .005)
    m.box(-.73, .73, .16, .25, .06, 1.07, stone(.10, .09, .08)); m.box(-.42, .42, -.18, .17, .70, .73, IRON); m.box(-.76, .76, -.27, .27, 0, .06, S, .006); m.box(-.78, .78, -.26, .27, 1.075, 1.15, wood(.30, .18, .10), .012, 2)
    for a, b, r in (((-.25, -.05, .12), (.22, .05, .13), .05), ((-.20, .08, .12), (.25, -.06, .20), .045)): m.tube([a, b], r, wood(.16, .11, .08), 8)


def wheelie_bin(m):
    c = (.17, .30, .22); m.at = Matrix.Translation((0, -.02, .09)); m.box(-.24, .24, -.27, .27, 0, .80, c, .03, 2, (1.16, 1.16)); m.at = Matrix(); m.box(-.29, .29, -.345, .33, .88, .93, (.14, .25, .18), .012, 2); m.box(-.285, .285, -.33, .33, .93, 1.0, c, .035, 2, (.94, .85)); m.tube([(-.20, .34, .93), (.20, .34, .93)], .016, BK, 8)
    for s in (-1, 1): m.lathe([(.10, -.03), (.10, .03)], BK, 14, (s * .22, .25, .10), "x"); m.lathe([(.05, -.034), (.05, .034)], GY, 10, (s * .22, .25, .10), "x")
    m.front(0, .62, .22, .12, -.312, (.76, .74, .60), .016); m.front(0, .62, .14, .03, -.328, (.70, .18, .14), .002)


# ---------------- on the walls: the back at y = 0, the front to -y, hung by the middle ----------------
def first_aid(m):
    m.box(-.17, .17, -.10, 0, 0, .28, enamel(.84, .83, .78), .012, 2); m.front(0, .14, .06, .17, -.10, RD, .003); [m.front(x, .14, .055, .06, -.10, RD, .003) for x in (-.0575, .0575)]; m.box(-.172, .172, -.055, -.048, .002, .278, GY); m.box(-.03, .03, -.115, -.10, .245, .265, CH, .003); m.tube([(-.06, -.05, .28), (-.05, -.05, .31), (.05, -.05, .31), (.06, -.05, .28)], .007, DG, 6)


def fire_alarm(m):                                                  # the red-lamp hydrant alarm every Korean hallway has
    c = enamel(.62, .11, .09); m.box(-.15, .15, -.055, 0, 0, .40, c, .010, 2); m.lathe([(.045, 0), (.045, -.012), (.036, -.040), (.01, -.052)], (.80, .16, .10), 16, (0, -.055, .32), "y"); m.lathe([(.055, 0), (.055, -.008)], CH, 16, (0, -.055, .32), "y"); m.lathe([(.046, 0), (.040, -.018), (.01, -.022)], CH, 16, (0, -.055, .09), "y")
    m.lathe([(.030, 0), (.030, -.008)], WH, 14, (0, -.055, .205), "y"); m.lathe([(.019, -.006), (.019, -.014)], RD, 12, (0, -.055, .205), "y")
    glyphs(m, FIRE, -.095, .205, .040, -.055); glyphs(m, FIRE2, .095, .205, .040, -.055)


# the two blocks of the word for fire, out of bars (x, z, width, height)
FIRE = [(-.10, .44, .20, .07), (-.10, .30, .50, .07), (-.10, .17, .26, .06), (-.10, -.05, .26, .06), (-.20, .06, .06, .17), (0, .06, .06, .17), (-.10, -.18, .06, .14), (-.10, -.28, .56, .07), (.32, .05, .07, .90), (.42, .10, .14, .07)]
FIRE2 = [(-.18, .30, .42, .07), (-.18, .16, .07, .22), (-.27, -.04, .07, .22), (-.09, -.04, .07, .22), (.14, .05, .07, .80), (.24, .05, .13, .07), (.34, .05, .07, .90)]


def glyphs(m, bars, x, z, s, y):
    for a, b, w, h in bars: m.front(x + a * s, z + b * s, w * s, h * s, y, WH, .002)


def family_photo(m):
    c = wood(.34, .18, .09)
    for a in ((-.36, .36, 0, .035), (-.36, .36, .485, .52), (-.36, -.325, .035, .485), (.325, .36, .035, .485)): m.box(a[0], a[1], -.030, 0, a[2], a[3], c, .006)
    m.box(-.33, .33, -.010, -.002, .03, .49, (.42, .37, .28)); m.front(0, .10, .64, .14, -.010, (.27, .22, .16), .002)
    for x, z, s, q, h in ((-.20, .25, 1, (.12, .11, .10), 0), (.20, .245, .95, (.50, .42, .33), 1), (0, .285, .9, (.22, .20, .16), 0), (-.09, .16, .72, (.58, .52, .40), 1), (.10, .155, .7, (.32, .30, .26), 0)):
        m.box(x - .075 * s, x + .075 * s, -.016, -.010, z - .13 * s, z + .04 * s, q, .002, 1, (.72, 1)); m.lathe([(.040 * s, 0), (.036 * s, -.006)], (.56, .46, .34), 14, (x, -.012, z + .085 * s), "y"); m.lathe([(.046 * s, .002), (.044 * s, -.003)], (.06, .05, .05), 14, (x, -.012, z + (.100 if not h else .092) * s), "y"); m.front(x, z + .02 * s, .035 * s, .03 * s, -.016, WH, .001)


def calendar(m):                                                    # a tear-off year of a gas dealer
    m.box(-.18, .18, -.012, 0, 0, .52, WH, .002); m.front(0, .39, .32, .22, -.012, (.30, .44, .36), .001); m.front(.02, .36, .24, .10, -.013, (.52, .50, .30), .001); m.front(-.06, .44, .10, .06, -.013, (.62, .70, .74), .001); m.box(-.185, .185, -.018, .001, .505, .53, (.52, .14, .12), .003)
    for i in range(7):
        for j in range(5):
            if 2 <= i + j * 7 < 33: m.front(-.135 + i * .045, .225 - j * .038, .016, .014, -.012, RD if i == 0 else BL if i == 6 else DG, .001)
    m.front(0, .025, .28, .022, -.012, (.52, .14, .12), .001); m.tube([(0, -.008, .53), (0, -.006, .56)], .003, DG, 5)


def mirror(m):                                                      # cracked: dark glass in shards, each tilted a little (nothing is reflected in it)
    c = wood(.30, .18, .10); W, H = .24, .38
    for a in ((-W - .04, W + .04, 0, .04), (-W - .04, W + .04, 2 * H + .04, 2 * H + .08), (-W - .04, -W, .04, 2 * H + .04), (W, W + .04, .04, 2 * H + .04)): m.box(a[0], a[1], -.035, 0, a[2], a[3], c, .008)
    m.box(-W, W, -.008, -.001, .04, 2 * H + .04, BK); cx, cz = .06, .54; P = []
    for a in (0, .62, 1.15, 1.75, 2.5, 3.05, 3.7, 4.3, 4.9, 5.6):
        dx, dz = math.cos(a), math.sin(a); s = min((W - cx) / dx if dx > 1e-6 else (-W - cx) / dx if dx < -1e-6 else 9, (2 * H + .04 - cz) / dz if dz > 1e-6 else (.04 - cz) / dz if dz < -1e-6 else 9); P.append((cx + dx * s, cz + dz * s))
    C = [(-W, .04), (W, .04), (W, 2 * H + .04), (-W, 2 * H + .04)]; out = []
    for k, p in enumerate(P):
        q = P[(k + 1) % len(P)]; tri = [(cx, cz), p]; a0, a1 = math.atan2(p[1] - cz, p[0] - cx) % (2 * PI), math.atan2(q[1] - cz, q[0] - cx) % (2 * PI); a1 += 2 * PI if a1 <= a0 else 0
        tri += sorted([c2 for c2 in C if a0 < (math.atan2(c2[1] - cz, c2[0] - cx) % (2 * PI)) < a1 or a0 < (math.atan2(c2[1] - cz, c2[0] - cx) % (2 * PI)) + 2 * PI < a1], key=lambda c2: (math.atan2(c2[1] - cz, c2[0] - cx) - a0) % (2 * PI)) + [q]
        mx, mz = sum(t[0] for t in tri) / len(tri), sum(t[1] for t in tri) / len(tri); g = random.uniform(.30, .52); y = -.010 - random.uniform(0, .004)
        v = m._verts([(mx + (x - mx) * .975, y + (x - mx) * random.uniform(-.02, .02), mz + (z - mz) * .985) for x, z in tri]); m._done([m.bm.faces.new(v)], (g * .88, g, g * .98))


def humidifier(m):                                                  # the grey-white bucket of the 90s, its spout on top
    m.lathe([(.095, 0), (.105, .012), (.105, .085), (.098, .092)], enamel(.72, .70, .62), 18); m.lathe([(.098, .092), (.104, .100), (.100, .235), (.085, .262), (.03, .270)], (.42, .54, .58), 18); m.lathe([(.032, .268), (.028, .290), (.036, .300), (.022, .300)], enamel(.72, .70, .62), 12); m.dial(0, -.104, .046, .018, DG, .014); m.front(.05, .046, .010, .008, -.094, LR, .010)


# ---------------- appliances nobody could name on sight (sizes: ElecMoleAppliances.cs) ----------------
def toothbrush(m):                                                  # in its charging stand
    m.box(-.018, .018, -.018, .018, 0, .035, WH, .006, 2); m.lathe([(.011, .035), (.012, .06), (.010, .12), (.007, .135), (.004, .14), (.004, .195)], [(.30, .52, .62), WH, WH, WH, WH], 10); m.box(-.005, .005, -.008, .004, .19, .22, WH, .002); m.box(-.004, .004, -.018, -.008, .193, .218, (.36, .56, .70)); m.front(0, .09, .008, .014, -.0125, GN, .002)


def curlingiron(m):                                                 # a brush with a hot barrel, its cord wound up
    m.at = Matrix.Translation((0, 0, .02)); m.lathe([(.012, -.11), (.017, -.10), (.016, -.005), (.011, 0)], DG, 12, axis="y"); m.lathe([(.013, 0), (.013, .10), (.008, .108)], CH, 12, axis="y"); m.box(-.006, .006, .004, .10, .012, .017, CH, .002); m.box(-.005, .005, -.045, .012, .016, .030, BK, .003); m.at = Matrix()
    for x in (-.018, .018): m.tube([(x * .5, .07, .012), (x, .08, .003)], .003, CH, 5)
    m.front(0, .022, .008, .008, -.111, RD, .001);
    for r in (.030, .038): m.tube([(.058 + math.cos(k * PI / 8) * r, .035 + math.sin(k * PI / 8) * r, .006) for k in range(17)], .004, BK, 5)
    m.tube([(0, -.10, .02), (.04, -.09, .006), (.09, -.03, .006), (.095, .03, .006)], .004, BK, 5)


def powerbank(m): m.box(-.035, .035, -.0705, .0705, 0, .022, (.68, .66, .60), .006, 2); m.top(0, .01, .05, .06, .022, (.20, .34, .52), .001); [m.top(-.018 + k * .012, -.045, .006, .006, .022, LG, .001) for k in range(4)]; m.front(-.014, .011, .014, .006, -.0705, BK, .001); m.front(.014, .011, .014, .006, -.0705, BK, .001); m.tube([(.014, -.07, .011), (.02, -.085, .008), (.034, -.06, .024), (.028, .02, .026), (.034, .066, .018)], .003, WH, 5)


def alarmradio(m):                                                  # two bells and a hammer over a pale face
    c = (.62, .16, .13); m.lathe([(.042, -.018), (.045, -.012), (.045, .018), (.040, .022)], c, 22, (0, 0, .052), "y"); m.lathe([(.040, -.019), (.040, -.018)], (.90, .87, .76), 22, (0, 0, .052), "y"); G = -.0195
    for k in range(12): a = k * PI / 6; m.front(math.sin(a) * .033, .052 + math.cos(a) * .033, .004 if k % 3 else .006, .004 if k % 3 else .006, G, BK, .001)
    m.tube([(0, G - .001, .052), (-.017, G - .001, .064)], .0020, BK, 4); m.tube([(0, G - .001, .052), (.010, G - .001, .080)], .0014, BK, 4)
    for s in (-1, 1): m.at = Matrix.Translation((s * .024, 0, .094)) @ Matrix.Rotation(s * .5, 4, "Y"); m.lathe([(.018, 0), (.016, .009), (.004, .015)], CH, 14); m.at = Matrix(); m.tube([(s * .026, 0, .018), (s * .036, 0, .002)], .004, CH, 6)
    m.tube([(-.016, 0, .108), (-.010, 0, .118), (.010, 0, .118), (.016, 0, .108)], .003, CH, 6)


def handblender(m):
    m.lathe([(.024, 0), (.027, .012), (.022, .035), (.010, .050), (.010, .16), (.016, .175)], [CH] * 5, 14); m.lathe([(.022, .175), (.028, .19), (.026, .28), (.029, .325), (.022, .34)], [(.80, .77, .68), (.80, .77, .68), (.80, .77, .68), DG], 14); m.front(0, .29, .014, .022, -.027, (.60, .18, .14), .004); m.front(0, .255, .012, .018, -.026, GY, .004)


def iron(m):                                                        # standing on its sole: chrome, a brown handle
    P = [(0, -.112), (.030, -.085), (.056, -.03), (.066, .04), (.066, .095), (-.066, .095), (-.066, .04), (-.056, -.03), (-.030, -.085)]
    def slab(z0, z1, s0, s1, c):
        a, b = m._verts([(x * s0, y * s0, z0) for x, y in P]), m._verts([(x * s1, y * s1, z1) for x, y in P]); n = len(P); m._done([m.bm.faces.new(a[::-1]), m.bm.faces.new(b)] + [m.bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k])) for k in range(n)], c)
    slab(0, .010, .98, 1, CH); slab(.010, .045, .95, .80, (.70, .67, .58)); slab(.045, .060, .78, .60, (.62, .20, .14)); W = (.28, .15, .09)
    m.box(-.012, .012, -.055, -.035, .055, .105, W, .004); m.box(-.012, .012, .050, .070, .055, .105, W, .004); m.box(-.015, .015, -.075, .080, .095, .120, W, .010, 2); m.tube([(0, .07, .085), (.02, .10, .07), (.07, .105, .02), (.085, .05, .006), (.088, -.05, .006)], .005, BK, 6)


def handwarmer(m):                                                  # a liquid hand warmer in its cloth pouch
    m.box(-.035, .035, -.05, .05, 0, .016, cloth(.62, .20, .16), .007, 2); m.top(0, .006, .045, .05, .016, (.82, .74, .58), .002); m.top(0, .006, .022, .022, .018, (.80, .34, .14), .002); m.tube([(-.026, .046, .010), (-.022, .035, .018), (.022, .035, .018), (.026, .046, .010)], .002, YE, 5)


def kitchenscale(m):                                                # a flat glass one: the lit figures say what it is
    m.box(-.10, .10, -.086, .086, 0, .022, (.74, .73, .68), .006, 2); m.lathe([(.062, .022), (.062, .026), (.056, .030), (.02, .027)], CH, 22, (0, .018, 0)); m.top(0, -.064, .075, .026, .022, BK, .001)
    for k, seg in enumerate("250"):
        x = -.020 + k * .020
        for a, b, w, h in {"2": ((0, .008, .010, .002), (.005, .004, .002, .008), (0, 0, .010, .002), (-.005, -.004, .002, .008), (0, -.008, .010, .002)), "5": ((0, .008, .010, .002), (-.005, .004, .002, .008), (0, 0, .010, .002), (.005, -.004, .002, .008), (0, -.008, .010, .002)), "0": ((0, .008, .010, .002), (0, -.008, .010, .002), (.005, 0, .002, .016), (-.005, 0, .002, .016))}[seg]: m.top(x + a, -.064 + b, w, h, .0232, LG, .0008)
    for x in (-.075, .075): m.top(x, -.064, .016, .012, .022, (.60, .20, .16) if x < 0 else GY, .002)


def thermopot(m):                                                   # the flowered pump flask of every Korean kitchen
    c = (.78, .73, .60); m.lathe([(.080, 0), (.088, .012), (.088, .19), (.074, .215), (.080, .222), (.080, .245), (.060, .262), (.03, .268)], [DG, c, c, (.55, .20, .16), (.55, .20, .16), (.55, .20, .16), (.55, .20, .16)], 22); m.lathe([(.030, .266), (.030, .280)], CR, 12); m.box(-.018, .018, -.128, -.06, .205, .238, (.55, .20, .16), .008, 2); m.cyl(0, -.115, .190, .008, .02, BK, 8)
    for s in (-1, 1): m.tube([(s * .082, 0, .20), (s * .115, 0, .24), (s * .10, 0, .272)], .006, CH, 6)
    m.tube([(-.10, 0, .272), (.10, 0, .272)], .008, (.55, .20, .16), 8)
    for x, z, r in ((-.02, .11, .017), (.03, .135, .013), (.015, .075, .012)):
        for k in range(5): a = k * 2 * PI / 5; m.lathe([(r * .55, 0), (r * .45, -.003)], (.74, .30, .32), 8, (x + math.cos(a) * r * .8, -.0855 + abs(x) * .25, z + math.sin(a) * r * .8), "y")
        m.lathe([(r * .4, -.002), (r * .3, -.005)], YE, 8, (x, -.0855 + abs(x) * .25, z), "y")


def dehumidifier(m):                                                # louvres, a water tank with its level, castors
    c = (.76, .74, .66); m.box(-.18, .18, -.12, .12, .03, .48, c, .014, 2); [m.box(-.14, .14, -.126, -.119, .29 + k * .022, .302 + k * .022, DG) for k in range(7)]
    m.box(-.145, .145, -.128, -.118, .06, .25, (.40, .50, .54), .008); m.box(-.135, .135, -.131, -.126, .07, .14, (.24, .36, .44)); m.front(.115, .15, .008, .15, -.129, WH, .003); m.box(-.05, .05, -.140, -.126, .225, .240, GY, .004); m.top(-.08, -.05, .16, .05, .48, DG, .003); m.keys(3, 1, -.10, -.05, .10, .016, .483, WH, .3, .003, "top"); m.top(-.02, -.05, .012, .012, .482, LG, .004); m.tube([(-.07, .04, .48), (-.06, .04, .505), (.06, .04, .505), (.07, .04, .48)], .008, DG, 6)
    for x in (-.14, .14): [m.lathe([(.018, -.010), (.018, .010)], BK, 10, (x, y, .018), "x") for y in (-.08, .08)]


def airpurifier(m):                                                 # a wide 90s box: a pleated filter behind the grille
    c = (.78, .76, .69); m.box(-.17, .17, -.10, .10, .02, .44, c, .014, 2); m.box(-.14, .14, -.106, -.098, .08, .35, (.34, .33, .29)); [m.box(-.135 + k * .0208, -.125 + k * .0208, -.110, -.104, .085, .345, (.70, .67, .56)) for k in range(14)]; [m.box(-.145, .145, -.115, -.108, z, z + .008, c) for z in (.08, .148, .216, .284, .345)]
    m.front(0, .398, .26, .040, -.10, DG, .004); m.keys(4, 1, -.05, .398, .10, .014, -.104, WH, .3, .003, "front"); m.front(.07, .398, .012, .012, -.104, LG, .004); m.front(.10, .398, .012, .012, -.104, (.24, .40, .60), .004); [m.top(0, -.04 + k * .022, .24, .008, .44, DG, .003) for k in range(5)]; [m.box(x - .03, x + .03, -.09, .09, 0, .02, BK) for x in (-.12, .12)]


def vendingmachine(m):                                              # drinks behind a lit window, a coin plate, a flap
    c = paint(.60, .15, .12); m.box(-.50, .50, -.30, .36, .06, 1.80, c, .014, 2); m.box(-.47, .47, -.27, .34, 0, .06, BK); m.box(-.46, .28, -.335, -.30, .74, 1.70, (.80, .78, .70), .006); m.box(-.44, .26, -.338, -.33, .76, 1.68, (.22, .25, .28))
    for r in range(3):
        z = .80 + r * .29; m.box(-.43, .25, -.352, -.338, z - .022, z, STEEL)
        for k in range(7):
            x = -.385 + k * .098; q = random.choice(SNACK); tall = (k + r) % 3 == 0; h = .20 if tall else .13; m.lathe([(.024, 0), (.029, .008), (.029, h * .75), (.026 if not tall else .012, h * .9), (.024 if not tall else .012, h)], [ST, q, q, ST if not tall else WH], 10, (x, -.352, z)); m.front(x, z - .011, .034, .014, -.352, WH, .003); m.front(x + .032, z - .011, .010, .010, -.352, LR if (k * 3 + r) % 5 == 0 else LG, .004)
    m.box(-.46, .46, -.312, -.30, 1.71, 1.785, (.82, .72, .30), .004); m.box(.31, .46, -.318, -.30, .90, 1.50, STEEL, .004); m.front(.385, 1.42, .11, .06, -.318, (.10, .20, .12)); m.front(.385, 1.425, .07, .018, -.322, LG, .001); m.front(.385, 1.30, .10, .022, -.318, BK, .004); m.front(.385, 1.18, .020, .05, -.318, BK, .005); m.front(.385, 1.05, .07, .05, -.318, IRON, .004)
    m.box(-.38, .22, -.322, -.30, .22, .46, STEEL, .004); m.box(-.34, .18, -.330, -.32, .25, .42, (.14, .14, .15), .004); m.front(-.08, .60, .56, .14, -.30, (.82, .76, .60), .003); m.front(-.08, .60, .46, .05, -.304, (.60, .15, .12), .002)


APPLIANCES = [toothbrush, curlingiron, powerbank, alarmradio, handblender, iron, handwarmer, kitchenscale, thermopot, dehumidifier, airpurifier, vendingmachine]

def steam_pipe(m):                                                  # wall: a riser of the heating with a burst flange at 1.1 m that points into the room
    R = paint(.44, .25, .17); L = paint(.62, .60, .55); y = .02
    m.lathe([(.055, 0), (.055, .80)], L, 14, (0, y, 0)); m.lathe([(.055, 1.40), (.055, 2.60)], L, 14, (0, y, 0)); m.lathe([(.042, .80), (.042, 1.40)], R, 14, (0, y, 0))
    for z in (.80, 1.40): m.lathe([(.043, -.022), (.080, -.020), (.080, .020), (.043, .022)], R, 14, (0, y, z))
    for z in (.35, 2.10): m.box(-.075, .075, .07, .125, z - .02, z + .02, IRON); m.box(-.068, .068, -.045, .075, z - .012, z + .012, IRON)
    m.lathe([(.034, 0), (.034, -.13), (.062, -.13), (.062, -.165), (.036, -.168), (.026, -.12), (.020, -.10)], R, 14, (0, y, 1.10), "y")
    for k in range(4): a = k * PI / 2 + .6; m.lathe([(.009, -.162), (.009, -.178), (.002, -.180)], IRON, 6, (.050 * math.cos(a), y, 1.10 + .050 * math.sin(a)), "y")
    m.lathe([(.012, 0), (.012, .10)], IRON, 8, (.04, y, 1.62), "x"); m.tube([(.14, y + .07 * math.cos(k * PI / 6), 1.62 + .07 * math.sin(k * PI / 6)) for k in range(13)], .009, paint(.60, .14, .10), 6)
    for k in range(4): m.tube([(.14, y, 1.62), (.14, y + .07 * math.cos(k * PI / 2), 1.62 + .07 * math.sin(k * PI / 2))], .006, paint(.60, .14, .10), 5)


ALL = [steam_pipe, counter, counter_upper, counter_sink, stove, fridge, fridge_small, table, desk, desk_corner, chair_desk, coffee_table_kn, cross_table, low_table, round_table, chair, bookcase_low, bookcase, bookcase_wide, bookshelf_qh, shelf_large,
       bookcase_doors, filing, tv_cabinet, tv_cabinet_doors, side_table, nightstand, drawer3, dresser5, jangnong, bath_cabinet, sofa, couch_qh, lounge_chair_kn, sofa_corner, bed_single, bed_double, bed_king, bed_bunk, washer, dryer, washer_stack,
       toilet, bathtub, bath_sink, shower, bench, coat_stand, coat_rack, plant, houseplant, trash, lamp_floor, lamp_square, crate_stack, onggi, konbini_shelf, register_counter, diner_counter, fireplace, wheelie_bin, first_aid, fire_alarm, family_photo, calendar, mirror, humidifier] + APPLIANCES
for country in ("korea", "japan", "china", "usa", "ship"):                         # what only one country's map has
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), f"furniture_{country}.py")
    if os.path.exists(path): exec(compile(open(path, encoding="utf-8").read(), path, "exec")); ALL += globals()[country.upper()]


# ---------------- the texture ----------------
def bake(name, obs):
    sc = bpy.context.scene; cs = [v.co for o in obs for v in o.data.vertices]; lo, hi = [Vector([f(c[k] for c in cs) for k in range(3)]) for f in (min, max)]; size = max(hi - lo); tall = hi.z - lo.z
    px = (1024 if size > 1.3 else 512) if name.startswith("ship_") else 512 if size > .7 else 256
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True); o.data.uv_layers.new(name="UVMap")
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.8 / px, margin_method="FRACTION", area_weight=0.0, correct_aspect=False); bpy.ops.object.mode_set(mode="OBJECT"); img = bpy.data.images.new("fn_" + name, px, px); ship = name.startswith("ship_"); again = []
    if ship: img2 = bpy.data.images.new("metal", px, px, is_data=True)
    for o in obs:
        for m in o.data.materials:
            t = m.node_tree; N, L = t.nodes, t.links; base = tuple(next(n for n in N if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value[:3]); kind, axis = m["kind"], m["axis"]

            def node(k, **kw):
                n = N.new(k)
                for a, v in kw.items(): setattr(n, a, v)
                return n

            def put(v, s):
                if hasattr(v, "links"): L.new(v, s)
                else: s.default_value = v

            def math_(op, a, c, clamp=True): n = node("ShaderNodeMath", operation=op, use_clamp=clamp); put(a, n.inputs[0]); put(c, n.inputs[1]); return n.outputs[0]

            def mix(f, a, c, blend="MIX"):
                n = node("ShaderNodeMix", data_type="RGBA", blend_type=blend); put(f, n.inputs[0]); put(a if hasattr(a, "links") else (*a, 1), n.inputs[6]); put(c if hasattr(c, "links") else (*c, 1), n.inputs[7]); return n.outputs[2]
            geo = node("ShaderNodeNewGeometry")

            def noise(scale, detail=4.0, stretch=(1, 1, 1)):
                v = node("ShaderNodeVectorMath", operation="MULTIPLY"); L.new(geo.outputs["Position"], v.inputs[0]); v.inputs[1].default_value = stretch
                n = node("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; L.new(v.outputs[0], n.inputs["Vector"]); return n.outputs[0]

            def band(v, a, b): return math_("DIVIDE", math_("SUBTRACT", v, a, False), b - a)              # 0 at a, 1 at b
            dark = tuple(v * .42 for v in base); light = tuple(min(1, v * 1.35 + .01) for v in base); col = base
            along = [tuple(1.0 if k != axis else .07 for k in range(3))][0]
            if kind == "wood": col = mix(band(noise(26, 5, along), .36, .64), dark, light); col = mix(math_("MULTIPLY", band(noise(70, 2, along), .52, .70), .55), col, dark)
            elif kind == "cloth": col = mix(band(noise(9, 3), .35, .70), tuple(v * .62 for v in base), light); col = mix(math_("MULTIPLY", band(noise(110, 1), .40, .62), .35), col, dark)
            elif kind == "hide": col = mix(band(noise(7, 4), .36, .68), tuple(v * .55 for v in base), light); col = mix(math_("MULTIPLY", band(noise(38, 6), .56, .64), .55), col, tuple(min(1, v * 2.0 + .03) for v in base))
            elif kind == "paint" and ship:                        # bare metal: brushed streaks, dull patches, fine scratches
                col = mix(math_("MULTIPLY", band(noise(34, 3, (1, 1, .03)), .35, .65), .30), base, tuple(v * .62 for v in base)); col = mix(math_("MULTIPLY", band(noise(3.0, 5), .48, .70), .35), col, tuple(v * .55 for v in base))
                col = mix(math_("MULTIPLY", band(noise(26, 8, (1, .25, .6)), .66, .70), .5), col, tuple(min(1, v * 1.7 + .03) for v in base))
            elif kind == "paint": col = mix(math_("MULTIPLY", band(noise(5, 4), .4, .7), .5), base, tuple(v * .66 for v in base)); col = mix(band(noise(4.2, 9), .665, .690) if name.startswith("ship_") else band(noise(17, 6), .605, .650), col, (.115, .045, .018))
            elif kind == "enamel": col = mix(math_("MULTIPLY", band(noise(3.2, 3), .40, .72), .60), base, (base[0] * .82, base[1] * .70, base[2] * .46)); col = mix(math_("MULTIPLY", band(noise(20, 4, (1, 1, .10)), .56, .72), .55), col, (.20, .095, .035))
            elif kind == "stone": col = mix(band(noise(60, 2), .42, .60), tuple(v * .60 for v in base), light)
            else: col = mix(math_("MULTIPLY", band(noise(9, 4), .4, .7), .30), base, tuple(v * .6 for v in base))
            ao = node("ShaderNodeAmbientOcclusion", samples=16); ao.inputs["Distance"].default_value = min(.22, size * .12); A = ao.outputs["AO"]
            sep = node("ShaderNodeSeparateXYZ"); L.new(geo.outputs["Position"], sep.inputs[0])
            low = math_("SUBTRACT", 1.0, math_("DIVIDE", math_("SUBTRACT", sep.outputs[2], lo.z, False), max(.02, min(tall * .45, .40)))); blot = math_("MULTIPLY", math_("SUBTRACT", noise(4.5 / size), .42), 3.0)
            dirt = math_("ADD", math_("MULTIPLY", blot, .24), math_("MULTIPLY", low, math_("MULTIPLY", noise(9), .70))); dirt = math_("ADD", dirt, math_("MULTIPLY", math_("SUBTRACT", 1.0, A), .35)); col = mix(math_("MULTIPLY", dirt, .50 if ship else .72), col, (.030, .031, .034) if ship else (.055, .040, .024)); col = col if ship else mix(.10, col, (.20, .17, .11))
            bev = node("ShaderNodeBevel", samples=8); bev.inputs["Radius"].default_value = min(.010, size * .007); dot = node("ShaderNodeVectorMath", operation="DOT_PRODUCT"); L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
            edge = math_("MULTIPLY", math_("SUBTRACT", .97, dot.outputs["Value"]), 4.0); edge = math_("MULTIPLY", math_("MULTIPLY", edge, math_("MULTIPLY", math_("SUBTRACT", noise(14), .45), 6.0)), math_("MULTIPLY", A, .55)); col = mix(edge, col, (.55, .57, .60) if ship else (.10, .045, .02) if kind in ("paint", "enamel") else (.42, .36, .27))
            col = mix(math_("ADD", math_("MULTIPLY", A, .62), .38), (0, 0, 0), col); em = node("ShaderNodeEmission"); L.new(col, em.inputs[0]); L.new(em.outputs[0], next(n for n in N if n.type == "OUTPUT_MATERIAL").inputs[0]); tex = node("ShaderNodeTexImage", image=img); N.active = tex
            if ship:                                              # the metal map: red = metallic, green = smoothness
                me, sm = {"paint": (.85, .66), "hide": (0, .38), "cloth": (0, .10)}.get(kind, (0, .45)); rough = math_("ADD", math_("MULTIPLY", band(noise(6, 6), .40, .70), .22), math_("MULTIPLY", dirt, .35))
                j = node("ShaderNodeCombineXYZ"); put(math_("SUBTRACT", me, math_("MULTIPLY", dirt, .35)), j.inputs[0]); put(math_("SUBTRACT", sm, rough), j.inputs[1]); e2 = node("ShaderNodeEmission"); L.new(j.outputs[0], e2.inputs[0]); again.append((t, e2, node("ShaderNodeTexImage", image=img2)))
    still = ("body", "things", name); apart = [o for o in obs if o.name not in still]
    for i, o in enumerate(apart): o.location = (0, -3.0 * (i + 1) * size, 0)          # leaves stand apart, or what is behind them would be black
    sc.render.engine = "CYCLES"; sc.cycles.samples = 10; sc.cycles.device = "CPU"; sc.render.threads_mode = "FIXED"; sc.render.threads = 4; sc.render.bake.margin = 3; sc.render.bake.use_clear = True; bpy.ops.object.bake(type="EMIT")
    if ship:
        for t, e2, tex in again: t.links.new(e2.outputs[0], next(n for n in t.nodes if n.type == "OUTPUT_MATERIAL").inputs[0]); t.nodes.active = tex
        bpy.ops.object.bake(type="EMIT"); import numpy as np
        a = np.empty(px * px * 4, np.float32); img2.pixels.foreach_get(a); a = a.reshape(-1, 4); a[:, 3] = a[:, 1]; a[:, 1] = a[:, 2] = a[:, 0]
        out = bpy.data.images.new("metal_out", px, px, alpha=True, is_data=True); out.alpha_mode = "CHANNEL_PACKED"; out.pixels.foreach_set(a.ravel()); out.update(); out.filepath_raw = f"{OUT}/fn_{name}/fn_{name}_metal.png"; out.file_format = "PNG"; out.save()
    for o in apart: o.location = (0, 0, 0)
    img.filepath_raw = f"{OUT}/fn_{name}/fn_{name}.png"; img.file_format = "PNG"; img.save(); mat = bpy.data.materials.new("fn_" + name); mat.use_nodes = True; n = mat.node_tree.nodes.new("ShaderNodeTexImage"); n.image = img; mat.node_tree.links.new(n.outputs[0], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    for o in obs:
        o.data.materials.clear(); o.data.materials.append(mat)
        for p in o.data.polygons: p.material_index = 0
    return px


for make in ALL:
    name = make.__name__
    if ONLY and name not in ONLY: continue
    random.seed(11); bpy.ops.wm.read_factory_settings(use_empty=True); m = F(); parts = make(m) or []
    obs = [m.object("body" if parts else name)] + [d.object(n) for n, d in parts]; os.makedirs(f"{OUT}/fn_{name}", exist_ok=True); px = bake(name, obs)
    for o in obs: o.select_set(True)
    cs = [v.co for o in obs for v in o.data.vertices]
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/fn_{name}/fn_{name}.fbx", use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="RELATIVE", embed_textures=False, mesh_smooth_type="FACE")
    print("MADE", name, sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons), "tris", px, [round(max(c[k] for c in cs) - min(c[k] for c in cs), 3) for k in range(3)], "y", round(min(c[1] for c in cs), 3), round(max(c[1] for c in cs), 3), "z", round(min(c[2] for c in cs), 3), len(parts), flush=True)
    if SHEET:
        sc = bpy.context.scene; lo, hi = [Vector([f(c[k] for c in cs) for k in range(3)]) for f in (min, max)]; mid = (lo + hi) / 2; r = (hi - lo).length / 2
        for o in obs:                                               # doors a little open, to see inside
            if "_hinge" in o.name: s = -1 if o.name.endswith("L") else 1; xs = [v.co.x for v in o.data.vertices]; hx = min(xs) if s < 0 else max(xs); hy = min(v.co.y for v in o.data.vertices); o.matrix_world = Matrix.Translation((hx, hy, 0)) @ Matrix.Rotation(s * .75, 4, "Z") @ Matrix.Translation((-hx, -hy, 0))
            elif o.name.startswith("drawer") and o.name.endswith("0"): o.location.y = -.2
        cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); cam.data.angle = .6; v = Vector((-.55, -1, .55)).normalized(); cam.location = mid + v * r / math.sin(.3) * 1.02; cam.rotation_euler = (-v).to_track_quat("-Z", "Y").to_euler(); sc.camera = cam
        sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "TEXTURE"; sc.display.shading.show_cavity = False; sc.display.shading.show_shadows = True; sc.render.resolution_x, sc.render.resolution_y = 400, 330; sc.render.filepath = f"{SHEET}/{name}.png"; sc.render.film_transparent = False; bpy.ops.render.render(write_still=True)
