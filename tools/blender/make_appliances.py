# The appliances no free library has (or has only as a brand's copy), built here in real sizes: one FBX each, plain
# colours. grime_bake.py then gives them shadows, dirt and worn edges. Sizes = the Body of their AppDef
# (ElecMoleAppliances). Front = Blender -Y (Unity +Z), origin = middle of the floor. The fridge keeps its doors as
# separate objects ("door...") so OpenableRig can hang them.
# usage: blender --background --python make_appliances.py -- <out dir> [id,id,...]
import bpy, bmesh, math, os, random, sys
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
OUT, ONLY = args[0], args[1].split(",") if len(args) > 1 else None
PI = math.pi
# colours (sRGB)
WH, CR, GY, DG, BK = (.86, .85, .81), (.83, .78, .65), (.58, .58, .58), (.27, .27, .28), (.08, .08, .085)
ST, CH, RD, OR, YE = (.62, .63, .64), (.75, .75, .74), (.62, .12, .10), (.82, .40, .13), (.85, .68, .20)
GN, BL, NV, BR, WD = (.22, .42, .27), (.24, .38, .60), (.12, .16, .28), (.35, .20, .11), (.50, .33, .18)
GL, LC, LG, PK, TN = (.05, .07, .08), (.45, .52, .38), (.25, .80, .35), (.80, .50, .56), (.72, .62, .46)
LR, HIDE = (.95, .22, .12), (.42, .25, .15)


class M:
    def __init__(self):
        self.bm, self.mats, self.at = bmesh.new(), {}, Matrix()

    def _done(self, faces, c, smooth=False):
        i = self.mats.setdefault(c, len(self.mats))
        for f in faces:
            if f.is_valid: f.material_index = i; f.smooth = smooth

    def _verts(self, pts): return [self.bm.verts.new(self.at @ Vector(p)) for p in pts]

    def box(self, x0, x1, y0, y1, z0, z1, c, r=0.0, seg=1, taper=(1.0, 1.0)):
        """A box, its edges rounded by r; taper = how much narrower the top is (x, y)."""
        x0, x1 = sorted((x0, x1)); y0, y1 = sorted((y0, y1)); z0, z1 = sorted((z0, z1))
        mx, my = (x0 + x1) / 2, (y0 + y1) / 2
        p = [(mx + (x - mx) * (taper[0] if z == z1 else 1), my + (y - my) * (taper[1] if z == z1 else 1), z) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
        v = self._verts(p)
        fs = [self.bm.faces.new([v[i] for i in q]) for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5))]
        self._done(fs, c)
        if r:
            r = min(r, (x1 - x0) * .45, (y1 - y0) * .45, (z1 - z0) * .45)
            res = bmesh.ops.bevel(self.bm, geom=list({e for f in fs for e in f.edges}), offset=r, segments=seg, affect="EDGES", profile=0.5)
            self._done({f for q in res["verts"] for f in q.link_faces}, c)

    def lathe(self, profile, c, n=16, at=(0, 0, 0), axis="z", sx=1.0, sy=1.0, caps=True):
        """Rings (radius, height) turned about an axis; a colour per band when c is a list."""
        def put(r, h, k):
            a = 2 * PI * k / n; x, y = math.cos(a) * r * sx, math.sin(a) * r * sy
            q = {"z": (x, y, h), "y": (x, h, y), "x": (h, x, y)}[axis]
            return tuple(a + b for a, b in zip(q, at))
        rings = [self._verts([put(r, h, k) for k in range(n)]) for r, h in profile]
        new = []
        for i, (a, b) in enumerate(zip(rings, rings[1:])):
            fs = [self.bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k])) for k in range(n)]
            self._done(fs, c[i] if isinstance(c, list) else c, n > 10); new += fs
        if caps:
            f0, f1 = self.bm.faces.new(rings[0][::-1]), self.bm.faces.new(rings[-1])
            self._done([f0], c[0] if isinstance(c, list) else c); self._done([f1], c[-1] if isinstance(c, list) else c); new += [f0, f1]
            bmesh.ops.recalc_face_normals(self.bm, faces=new)

    def cyl(self, x, y, z, r, h, c, n=12, axis="z"): self.lathe([(r, 0), (r, h)], c, n, (x, y, z), axis)

    def tube(self, pts, r, c, n=6):
        pts = [Vector(p) for p in pts]; rings = []
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            u = t.cross(Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))).normalized(); w = t.cross(u)
            rings.append(self._verts([p + (u * math.cos(2 * PI * k / n) + w * math.sin(2 * PI * k / n)) * r for k in range(n)]))
        fs = [self.bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k])) for a, b in zip(rings, rings[1:]) for k in range(n)]
        fs += [self.bm.faces.new(rings[0][::-1]), self.bm.faces.new(rings[-1])]
        bmesh.ops.recalc_face_normals(self.bm, faces=fs); self._done(fs, c, True)

    def ring(self, r, z, t, c, n=18): self.tube([(r * math.cos(2 * PI * k / n), r * math.sin(2 * PI * k / n), z) for k in range(n + 1)], t, c, 4)

    def prism(self, outline, x0, x1, c):
        """An outline in the side view (y, z), pushed from x0 to x1."""
        a, b = self._verts([(x0, y, z) for y, z in outline]), self._verts([(x1, y, z) for y, z in outline])
        n = len(a); caps = [self.bm.faces.new(a), self.bm.faces.new(b)]
        fs = caps + [self.bm.faces.new((a[k], b[k], b[(k + 1) % n], a[(k + 1) % n])) for k in range(n)]
        bmesh.ops.recalc_face_normals(self.bm, faces=fs); self._done(fs, c)
        self._done(bmesh.ops.triangulate(self.bm, faces=caps)["faces"], c)

    # panels laid on the front (at depth y) or the top (at height z)
    def front(self, x, z, w, h, y, c, t=0.004): self.box(x - w / 2, x + w / 2, y - t, y + 0.002, z - h / 2, z + h / 2, c)
    def top(self, x, y, w, d, z, c, t=0.004): self.box(x - w / 2, x + w / 2, y - d / 2, y + d / 2, z - 0.002, z + t, c)

    def keys(self, cols, rows, x, y, w, d, at, c, gap=0.25, t=0.004, on="top", alt=None):
        for i in range(cols):
            for j in range(rows):
                cw, cd = w / cols, d / rows
                px, py = x - w / 2 + cw * (i + .5), y - d / 2 + cd * (j + .5)
                col = alt if alt and (i, j) in ((cols - 1, 0), (0, rows - 1)) else c
                (self.top if on == "top" else self.front)(px, py, cw * (1 - gap), cd * (1 - gap), at, col, t)

    def slats(self, n, x, z, w, h, y, c, t=0.006):
        for k in range(n): self.front(x, z - h / 2 + h * (k + .5) / n, w, h / n * 0.45, y, c, t)

    def dial(self, x, y, z, r, c, t=0.018, mark=WH):
        self.lathe([(r, 0), (r * .9, -t)], c, 12, (x, y, z), "y"); self.box(x - r * .12, x + r * .12, y - t - .002, y - t + .001, z, z + r * .8, mark)

    def feet(self, dx, dy, r=.012, h=.012):
        for x in (-dx, dx):
            for y in (-dy, dy): self.cyl(x, y, 0, r, h, BK, 8)

    def object(self, name):
        me = bpy.data.meshes.new(name); self.bm.to_mesh(me); self.bm.free()
        for c in self.mats:
            m = bpy.data.materials.new(name); m.use_nodes = True
            lin = [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c]
            m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*lin, 1); me.materials.append(m)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        return ob


# ---------------- small ----------------
def shaver(m):
    m.box(-.030, .030, -.022, .022, 0, .105, BK, .010, 2); m.box(-.024, .024, -.026, -.018, .02, .085, DG, .004)
    m.box(-.033, .033, -.024, .024, .105, .132, ST, .007); m.front(0, .065, .018, .018, -.026, BL); m.front(0, .035, .006, .004, -.026, LG)
    for x in (-.018, 0, .018): m.lathe([(.013, .130), (.013, .143), (.009, .150)], [CH, DG], 10, (x, 0, 0))


def powerbank(m):
    m.box(-.035, .035, -.07, .07, 0, .021, DG, .006, 2); m.top(0, .01, .056, .085, .020, GY, .002)
    for x in (-.012, .012): m.front(x, .011, .014, .007, -.07, BK, .001)
    for k in range(4): m.top(-.015 + k * .010, -.052, .005, .005, .020, LG if k < 2 else BK, .002)


def cordlessphone(m):
    m.box(-.06, .06, -.09, .09, 0, .028, CR, .010, 2); m.box(-.052, .012, -.06, .085, .022, .045, CR, .008, 2)
    m.keys(3, 4, .037, -.015, .036, .085, .028, DG, .3); m.top(.037, .06, .034, .022, .028, LC, .003)
    m.at = Matrix.Translation((-.020, .005, .044)) @ Matrix.Rotation(math.radians(-8), 4, "X")
    m.box(-.024, .024, -.082, .085, 0, .030, WH, .010, 2); m.top(0, .045, .030, .026, .030, LC, .002)
    m.keys(3, 4, 0, -.020, .034, .060, .030, DG, .3, .003); m.top(0, .075, .018, .004, .030, BK, .001)
    m.tube([(.016, .078, .015), (.016, .115, .02)], .005, BK); m.at = Matrix(); m.front(.04, .014, .006, .006, -.09, LR)


def edictionary(m):
    m.box(-.08, .08, -.05, .05, 0, .011, NV, .004); m.keys(11, 4, 0, -.012, .145, .060, .011, WH, .25, .002); m.top(0, .030, .12, .010, .011, GY, .002)
    m.at = Matrix.Translation((0, .048, .010)) @ Matrix.Rotation(math.radians(70), 4, "X")  # the lid, leaning back
    m.box(-.08, .08, 0, .09, -.010, 0, NV, .004); m.top(0, .047, .132, .066, 0, LC, .002)
    for w, y in ((.10, .070), (.075, .058), (.11, .046), (.085, .034)): m.top((w - .12) / 2, y, w, .004, .002, DG, .001)
    m.at = Matrix()


def handheldgame(m):
    m.box(-.075, .075, -.040, .040, 0, .024, GY, .010, 2); m.top(0, .004, .072, .054, .024, BK, .002); m.top(0, .006, .056, .040, .026, LC, .001)
    m.top(-.055, .004, .024, .008, .024, DG); m.top(-.055, .004, .008, .024, .024, DG)
    for x, y in ((.048, -.004), (.063, .010)): m.cyl(x, y, .023, .007, .006, RD, 10)
    for x in (-.012, .012): m.top(x, -.033, .014, .004, .024, DG)
    for y in (-.028, -.032): m.top(.055, y, .018, .002, .024, BK, .001)
    m.top(.015, .0, .010, .012, .027, DG, .001); m.top(-.012, .010, .008, .010, .027, DG, .001)


def bugzapper(m):  # a racket lying on its back
    n, c = 22, (0, .12, 0)
    m.lathe([(.086, .003), (.104, .003), (.104, .021), (.086, .021), (.086, .003)], YE, n, c, sy=1.1, caps=False)
    for k in range(-6, 7):
        x = k * .0125; l = math.sqrt(max(0, .087 ** 2 - x * x)) * 1.1; m.box(x - .0012, x + .0012, .12 - l, .12 + l, .011, .0135, ST)
    for k in range(-5, 6):
        y = k * .016; l = math.sqrt(max(0, .087 ** 2 - y * y / 1.21)); m.box(-l, l, .12 + y - .001, .12 + y + .001, .009, .011, ST)
    m.box(-.013, .013, -.07, .012, .003, .021, YE, .005); m.box(-.016, .016, -.24, -.06, 0, .025, BK, .008, 2); m.top(0, -.09, .012, .022, .025, RD); m.top(0, -.12, .005, .005, .025, LG)


def mosquitomat(m):
    m.box(-.04, .04, -.03, .03, 0, .024, GN, .009, 2); m.box(-.026, .026, -.018, .018, .022, .031, WH, .004); m.top(0, 0, .036, .022, .031, BL, .002)
    for s in (-1, 1): m.keys(1, 4, s * .032, 0, .006, .036, .0235, DG, .4, .002)
    m.front(.02, .010, .008, .004, -.03, LR); m.tube([(0, .028, .01), (.01, .040, .006), (.03, .042, .005)], .0025, BK)


def eggsteamer(m):
    m.lathe([(.078, 0), (.088, .012), (.090, .045), (.082, .052)], [DG, WH, WH], 18); m.lathe([(.083, .052), (.084, .060)], ST, 18)
    for k in range(7):
        a = 2 * PI * k / 7; m.lathe([(.006, -.02), (.018, -.012), (.0215, 0), (.015, .016), (.004, .025)], TN, 8, (math.cos(a) * .052, math.sin(a) * .052, .078))
    m.ring(.080, .115, .003, CH)
    for k in range(6): a = 2 * PI * (k + .5) / 6; x, y = math.cos(a), math.sin(a); m.tube([(.083 * x, .083 * y, .060), (.080 * x, .080 * y, .115), (.02 * x, .02 * y, .132)], .0022, CH, 4)
    m.lathe([(.028, .130), (.020, .140)], BK, 10); m.front(0, .026, .030, .014, -.089, LR)


def handmixer(m):
    m.at = Matrix.Translation((0, 0, .045)); m.box(-.034, .034, -.085, .085, .0, .050, WH, .014, 2); m.box(-.012, .012, -.065, .070, .068, .085, WH, .006)
    for y0, y1 in ((-.072, -.048), (.055, .078)): m.box(-.012, .012, y0, y1, .045, .080, WH, .004)
    m.top(0, -.030, .014, .022, .084, RD); m.front(0, .026, .034, .016, -.085, DG); m.slats(4, 0, .026, .026, .012, -.088, GY, .003)
    for s in (-1, 1):
        m.cyl(s * .016, -.045, -.020, .003, .022, CH, 6)
        for k in range(4):
            a = PI / 4 + k * PI / 2; c, d = math.cos(a), math.sin(a)
            m.tube([(s * .016, -.045, -.010), (s * .016 + c * .014, -.045 + d * .014, -.020), (s * .016 + c * .014, -.045 + d * .014, -.038), (s * .016, -.045, -.045)], .0018, CH, 4)
    m.at = Matrix(); m.tube([(0, .080, .065), (.01, .095, .04), (.03, .09, .004), (.045, .06, .004)], .0035, BK)


def pencilsharpener(m):
    m.box(-.05, .05, -.055, .065, 0, .070, CR, .010, 2); m.box(-.046, .046, -.02, .062, .066, .118, CR, .012, 2, taper=(.9, .8))
    m.box(-.040, .040, -.060, -.02, .006, .045, (.35, .33, .30), .004); m.front(0, .022, .05, .006, -.060, BK)
    m.lathe([(.016, 0), (.014, -.010)], BK, 12, (0, -.018, .090), "y"); m.lathe([(.007, 0), (.007, -.011)], GL, 8, (0, -.018, .090), "y"); m.front(.032, .060, .010, .006, -.055, LR)
    m.tube([(0, -.026, .090), (0, -.068, .096)], .0038, YE); m.tube([(0, -.068, .096), (0, -.075, .097)], .0042, PK)


def handwarmer(m):
    m.box(-.035, .035, -.05, .05, 0, .019, OR, .0085, 3); m.top(0, .022, .030, .014, .019, WH, .002); m.top(0, -.012, .020, .020, .019, RD, .002)
    for k in range(3): m.top(-.010 + k * .010, -.034, .004, .004, .019, LG if k == 0 else DG, .002)


# ---------------- medium ----------------
def wafflemaker(m):
    m.lathe([(.13, 0), (.14, .012), (.14, .042)], [BK, ST], 20); m.lathe([(.136, .042), (.136, .048)], BK, 20); m.lathe([(.14, .048), (.138, .085), (.10, .104), (.02, .108)], ST, 20)
    m.box(-.025, .025, -.20, -.125, .018, .040, BK, .007); m.box(-.025, .025, -.20, -.125, .050, .072, BK, .007); m.box(-.04, .04, .12, .155, .01, .08, BK, .008)
    m.lathe([(.032, .106), (.028, .113)], DG, 14); m.top(0, 0, .010, .010, .113, LR, .002)
    for x in (-.018, .018): m.front(x, .080, .008, .008, -.134, LG if x > 0 else LR, .006)


def steamer(m):
    m.lathe([(.135, 0), (.150, .012), (.150, .085), (.142, .092)], [DG, WH, WH], 20); m.dial(0, -.149, .045, .020, DG); m.front(.06, .045, .008, .008, -.137, LR, .006); m.slats(3, -.07, .045, .035, .02, -.134, DG, .004)
    for z in (.092, .170): m.lathe([(.138, z), (.146, z + .008), (.146, z + .070), (.138, z + .076)], [CH, ST, CH], 20)
    for z in (.125, .203):
        for s in (-1, 1): m.box(s * .144, s * .170, -.035, .035, z, z + .014, BK, .004)
    m.lathe([(.145, .246), (.140, .262), (.08, .290), (.02, .297)], CH, 20); m.lathe([(.010, .295), (.022, .306), (.020, .318)], BK, 10)
    for k in range(3): m.cyl(math.cos(k * 2.1) * .07, math.sin(k * 2.1) * .07, .288, .005, .006, BK, 6)


def soymilkmaker(m):
    m.lathe([(.070, 0), (.076, .010), (.076, .20), (.079, .208)], [DG, WH, GN], 18); m.lathe([(.079, .208), (.080, .262), (.066, .300), (.03, .312)], WH, 18)
    m.tube([(0, .075, .06), (0, .108, .075), (0, .114, .13), (0, .108, .185), (0, .076, .20)], .011, GN, 8); m.prism([(-.072, .165), (-.100, .205), (-.072, .205)], -.018, .018, WH)
    m.front(0, .245, .070, .038, -.074, DG, .010); m.keys(3, 2, 0, .240, .056, .022, -.083, GY, .3, .003, "front"); m.front(0, .258, .02, .006, -.083, LR, .003); m.front(0, .10, .045, .05, -.072, GN, .006)
    m.tube([(0, .075, .015), (.02, .10, .005), (.06, .10, .005)], .004, BK)


def hotpot(m):  # a twin pot: hot on one side, mild on the other
    m.lathe([(.13, 0), (.145, .012), (.135, .050)], [DG, BK], 20); m.dial(0, -.138, .028, .018, GY)
    m.lathe([(.125, .050), (.150, .075), (.158, .125), (.166, .130), (.158, .132), (.146, .112), (.001, .112)], [ST, ST, CH, CH, DG, (.80, .70, .46)], 24, caps=False)
    R = .146; n = 12
    v = m._verts([(0, 0, .1135)] + [(R * math.cos(PI / 2 - PI * k / n), R * math.sin(PI / 2 - PI * k / n), .1135) for k in range(n + 1)])
    m._done([m.bm.faces.new((v[0], v[k + 2], v[k + 1])) for k in range(n)], RD)
    m.box(-.0025, .0025, -.148, .148, .07, .130, CH)
    for k in range(14): a = random.uniform(0, 2 * PI); r = random.uniform(.03, .12); m.lathe([(.016, 0), (.012, .008)], random.choice([GN, TN, (.75, .45, .38), WH]), 6, (math.cos(a) * r, math.sin(a) * r, .111))
    for s in (-1, 1): m.tube([(s * .155, -.035, .105), (s * .180, -.03, .108), (s * .180, .03, .108), (s * .155, .035, .105)], .007, BK)


def grillplate(m):
    m.feet(.17, .12); m.box(-.185, .185, -.14, .14, .012, .032, BK, .006); m.box(-.195, .195, -.145, .145, .030, .046, DG, .007); m.box(-.180, .180, -.130, .130, .044, .050, (.14, .13, .12))
    for k in range(13): m.box(-.172 + k * .0275, -.162 + k * .0275, -.122, .122, .050, .056, (.12, .11, .105))
    for s in (-1, 1): m.box(s * .190, s * .222, -.05, .05, .028, .045, BK, .006)
    m.box(-.04, .04, -.175, -.135, .016, .038, BK, .006); m.dial(0, -.174, .027, .010, GY, .008); m.tube([(0, .14, .02), (.03, .155, .008), (.09, .155, .006)], .004, BK)
    for x, y, c in ((-.10, .04, (.52, .25, .18)), (-.02, .06, (.45, .20, .14)), (.07, -.03, (.55, .28, .20)), (-.06, -.05, (.40, .18, .13))): m.box(x - .032, x + .032, y - .017, y + .017, .056, .062, c, .003)


def takoyakimaker(m):
    m.feet(.15, .09); m.box(-.18, .18, -.12, .12, .008, .058, RD, .012, 2); m.box(-.165, .165, -.105, .105, .057, .068, BK, .004)
    for i in range(6):
        for j in range(4):
            x, y = -.135 + i * .054, -.078 + j * .052; m.lathe([(.023, .068), (.020, .0695)], DG, 10, (x, y, 0))
            if (i * 7 + j * 3) % 5 < 3: m.lathe([(.017, .068), (.020, .077), (.013, .087), (.003, .090)], (.72, .44, .18), 8, (x, y, 0))
    m.dial(.11, -.120, .033, .015, BK); m.front(-.10, .033, .012, .008, -.12, LR); m.front(-.02, .033, .08, .018, -.12, WH, .002)
    for s in (-1, 1): m.box(s * .178, s * .202, -.04, .04, .03, .045, BK, .005)


def odenwarmer(m):
    m.feet(.22, .15, .014); m.box(-.25, .25, -.175, .175, .010, .165, ST, .006); m.box(-.24, .24, -.180, -.172, .02, .06, DG); m.dial(.18, -.180, .04, .015, BK); m.dial(.12, -.180, .04, .015, BK); m.front(-.18, .04, .012, .010, -.18, LR)
    m.box(-.235, .235, -.160, .160, .163, .168, DG); m.box(-.225, .225, -.150, .150, .166, .170, (.52, .36, .16))
    for x in (-.075, .075): m.box(x - .004, x + .004, -.155, .155, .160, .180, CH)
    m.box(-.23, .23, -.004, .004, .160, .180, CH)
    for k in range(26):
        x, y = random.uniform(-.20, .20), random.uniform(-.13, .13); t = k % 4
        if t == 0: m.lathe([(.024, .168), (.024, .181)], (.86, .80, .62), 10, (x, y, 0))
        elif t == 1: m.lathe([(.008, .166), (.017, .174), (.013, .188), (.003, .192)], (.62, .42, .24), 8, (x, y, 0))
        elif t == 2: m.prism([(y - .02, .168), (y + .02, .168), (y, .198)], x - .010, x + .010, (.36, .34, .33))
        else: m.tube([(x - .03, y, .176), (x + .03, y + .01, .176)], .010, (.80, .66, .42))


def faxmachine(m):
    PAPER = (.90, .89, .84)
    m.prism([(-.13, 0), (.13, 0), (.13, .085), (.03, .095), (-.13, .042)], -.16, .16, CR); m.box(-.165, -.085, -.12, .12, .05, .070, CR, .006)
    for y0, y1 in ((-.110, -.055), (.050, .105)): m.box(-.155, -.095, y0, y1, .065, .100, CR, .010, 2)
    m.box(-.145, -.105, -.10, .10, .088, .108, CR, .008, 2)
    m.at = Matrix.Translation((.03, -.050, .0685)) @ Matrix.Rotation(math.atan2(.053, .16), 4, "X")
    m.top(-.02, .045, .10, .024, 0, LC, .003); m.keys(3, 4, -.04, -.018, .070, .070, 0, DG, .3); m.keys(3, 3, .055, -.018, .080, .055, 0, GY, .3, .004, "top", GN); m.at = Matrix()
    m.box(-.065, .145, .035, .075, .086, .097, DG, .003); m.prism([(.045, .09), (.048, .09), (.085, .20), (.082, .20)], -.055, .135, PAPER); m.prism([(-.125, .014), (-.125, .016), (-.165, .004), (-.165, .002)], -.06, .13, PAPER)


def vcr(m):
    m.feet(.18, .11, .014, .010); m.box(-.215, .215, -.14, .15, .008, .098, BK, .004); m.front(0, .053, .42, .078, -.14, DG, .006); m.front(-.095, .070, .19, .032, -.146, BK, .003); m.front(-.095, .070, .175, .022, -.149, GL, .002)
    m.front(.085, .070, .10, .026, -.146, GL, .003)
    for x in (.052, .066, .086, .100): m.front(x, .070, .010, .015, -.149, LG, .001)
    for z in (.074, .066): m.front(.076, z, .003, .003, -.149, LG, .001)
    m.keys(6, 1, -.095, .030, .17, .014, -.146, GY, .25, .004, "front"); m.front(-.195, .030, .012, .012, -.146, RD, .004); m.dial(.17, -.146, .055, .018, ST, .012); m.front(.075, .030, .08, .010, -.146, ST, .002)
    for k in range(9): m.top(-.08 + k * .02, .06, .010, .09, .098, DG, .001)


def gameconsole(m):
    m.box(-.125, .125, -.10, .10, 0, .045, GY, .008); m.box(-.125, .125, -.10, .10, .040, .060, WH, .008); m.box(-.070, .070, -.02, .075, .058, .068, WH, .004); m.top(0, .028, .105, .016, .068, BK, .002)
    m.box(-.048, .048, .020, .036, .062, .105, DG, .003); m.box(-.040, .040, .018, .021, .078, .100, RD)
    for x, c in ((-.085, RD), (.085, DG)): m.box(x - .014, x + .014, -.075, -.045, .058, .068, c, .003)
    for x in (-.05, .05): m.front(x, .022, .042, .022, -.10, BK, .004); m.front(x, .022, .030, .010, -.104, DG, .002)
    m.front(.108, .022, .006, .004, -.10, LR)
    m.at = Matrix.Translation((.045, -.145, .0)) @ Matrix.Rotation(.2, 4, "Z"); m.box(-.055, .055, -.024, .024, 0, .016, WH, .006); m.top(-.034, 0, .020, .007, .016, DG); m.top(-.034, 0, .007, .020, .016, DG)
    for x in (.026, .042): m.cyl(x, 0, .015, .006, .005, RD, 8)
    m.at = Matrix(); m.tube([(.04, -.122, .008), (.0, -.12, .006), (-.04, -.125, .006), (-.05, -.105, .018)], .003, BK)


def karaoke(m):
    m.feet(.18, .13, .016); m.box(-.215, .215, -.165, .165, .010, .145, BK, .005); m.front(0, .078, .425, .130, -.165, DG, .006); m.front(-.02, .108, .20, .038, -.171, GL, .003)
    for k in range(5): m.front(-.085 + k * .028, .108, .018, .024, -.174, LR, .001)
    m.dial(.155, -.171, .100, .032, ST, .022)
    for k in range(5): m.dial(-.175 + k * .045, -.171, .045, .013, GY, .014)
    m.keys(4, 2, .105, .038, .13, .034, -.171, GY, .3, .004, "front", OR); m.front(-.175, .108, .05, .018, -.171, YE, .002)
    for k in range(10): m.top(-.12 + k * .027, .05, .012, .14, .145, DG, .001)
    for s in (-1, 1):
        m.at = Matrix.Translation((s * .09, -.06, .168)) @ Matrix.Rotation(s * .5, 4, "Z"); m.lathe([(.011, -.09), (.015, .05)], BK, 10, (0, 0, 0), "y"); m.lathe([(.016, .05), (.024, .062), (.024, .082), (.010, .098)], [GY, ST, ST], 10, (0, 0, 0), "y")
    m.at = Matrix()


def electricmat(m):  # folded up, its control on top
    for k in range(3):
        m.box(-.22 + k * .006, .22 - k * .006, -.17, .17 - k * .004, .002 + k * .040, .040 + k * .040, (RD, (.55, .10, .09), RD)[k], .016, 2)
        for x in (-.16, -.08, 0, .08, .16): m.box(x - .008, x + .008, -.172, -.168, .014 + k * .04, .028 + k * .04, YE)
    for x in (-.15, -.05, .05, .15):
        for y in (-.11, 0, .11): m.box(x - .018, x + .018, y - .018, y + .018, .1185, .1215, YE)
    m.box(-.035, .035, -.13, -.05, .120, .146, WH, .007); m.dial(0, -.130, .132, .009, DG, .004); m.top(0, -.085, .030, .022, .146, DG); m.top(.02, -.112, .006, .006, .146, LR)
    m.tube([(0, -.05, .13), (.05, -.02, .126), (.12, -.04, .124), (.20, .03, .124), (.222, .05, .09), (.225, .06, .02)], .005, WH)


# ---------------- large ----------------
def windowaircon(m):
    m.box(-.30, .30, -.20, .275, .0, .40, CR, .010); m.box(-.295, .295, -.275, -.19, .005, .395, CR, .016, 2); m.front(-.055, .165, .44, .25, -.275, (.40, .38, .33))
    for k in range(11): m.front(-.055, .055 + k * .022, .43, .009, -.277, TN, .010)
    m.front(-.055, .338, .44, .062, -.275, BK)
    for k in range(8): m.box(-.262 + k * .056, -.254 + k * .056, -.290, -.272, .310, .366, TN)
    m.front(.225, .20, .085, .33, -.275, TN); m.dial(.225, -.279, .285, .026, DG); m.dial(.225, -.279, .200, .026, DG); m.front(.225, .115, .05, .018, -.279, ST, .002)
    for s in (-1, 1):
        for k in range(8): m.box(s * .298, s * .304, .02, .22, .10 + k * .028, .112 + k * .028, DG)


def standaircon(m):
    m.box(-.20, .20, -.14, .15, 0, .05, DG, .010); m.box(-.195, .195, -.145, .145, .045, 1.74, WH, .022, 2); m.box(-.165, .165, -.152, -.135, .12, .72, WH, .008)
    for k in range(16): m.front(0, .16 + k * .034, .30, .013, -.152, (.45, .45, .44), .003)
    m.front(0, 1.46, .32, .34, -.145, BK)
    for k in range(9): m.box(-.152, .152, -.160, -.140, 1.315 + k * .036, 1.322 + k * .036, GY)
    for k in range(5): m.box(-.13 + k * .065, -.126 + k * .065, -.156, -.140, 1.30, 1.62, GY)
    m.front(0, 1.14, .24, .12, -.145, DG, .005); m.front(0, 1.165, .12, .045, -.150, GL, .002)
    for x in (-.028, .0, .028): m.front(x, 1.165, .016, .026, -.152, LG, .001)
    m.keys(5, 1, 0, 1.108, .20, .020, -.150, GY, .3, .004, "front"); m.front(0, .95, .10, .022, -.145, BL, .002); m.tube([(.15, .13, .10), (.16, .16, .10), (.165, .165, .02)], .016, WH, 8)


def deepfryer(m):
    m.box(-.20, .20, -.28, .29, .10, .82, ST, .005); m.box(-.20, .20, .23, .30, .80, .90, ST, .005)
    for x in (-.16, .16):
        for y in (-.24, .25): m.lathe([(.022, 0), (.022, .015), (.016, .10)], [BK, ST], 8, (x, y, 0))
    m.box(-.19, .19, -.27, .225, .815, .840, ST, .004); m.box(-.165, .165, -.235, .20, .838, .842, DG); m.box(-.155, .155, -.225, .19, .841, .844, (.42, .26, .08))
    m.front(0, .40, .36, .50, -.28, CH, .010); m.box(.12, .14, -.315, -.289, .50, .62, BK, .004); m.front(0, .74, .38, .12, -.28, GY)
    m.dial(-.09, -.284, .745, .030, BK, .028); m.dial(.02, -.284, .745, .022, BK, .02); m.front(.12, .755, .014, .014, -.284, LR); m.front(.12, .725, .014, .014, -.284, LG)
    for s in (-1, 1):  # two baskets of chips
        x0, x1 = sorted((s * .012, s * .140))
        m.box(x0 + .004, x1 - .004, -.155, .135, .846, .880, (.80, .58, .20))
        for k in range(8): x = x0 + (x1 - x0) * k / 7; m.box(x - .0018, x + .0018, -.162, -.158, .845, .925, CH); m.box(x - .0018, x + .0018, .138, .142, .845, .925, CH)
        for k in range(10): y = -.16 + k * .0333; m.box(x0 - .0015, x0 + .0015, y - .0018, y + .0018, .845, .925, CH); m.box(x1 - .0015, x1 + .0015, y - .0018, y + .0018, .845, .925, CH)
        for z in (.870, .895, .923): m.tube([(x0, -.16, z), (x1, -.16, z), (x1, .14, z), (x0, .14, z), (x0, -.16, z)], .0025, CH, 4)
        m.tube([((x0 + x1) / 2, -.16, .915), ((x0 + x1) / 2, -.20, .945), ((x0 + x1) / 2, -.29, .950)], .010, BK, 8)
        for k in range(14): m.tube([(random.uniform(x0 + .02, x1 - .02), random.uniform(-.13, .10), .880 + k % 4 * .005), (random.uniform(x0 + .02, x1 - .02), random.uniform(-.13, .10), .886 + k % 4 * .005)], .006, YE, 4)


def massagechair(m):
    side = [(-.36, .06), (.40, .06), (.46, .50), (.40, .62), (-.34, .60), (-.40, .48)]
    m.box(-.34, .34, -.33, .42, .0, .12, BK, .02); m.prism(side, -.40, -.27, BR); m.prism(side, .27, .40, BR)
    for s in (-1, 1): m.box(s * .335 - .06, s * .335 + .06, -.36, .38, .59, .65, BK, .02, 2)
    for k in range(3): m.at = Matrix.Translation((0, -.34 + k * .20, .33 + (2 - k) * .015)); m.box(-.265, .265, 0, .205, 0, .15, HIDE, .03, 2)
    m.at = Matrix.Translation((0, .20, .46)) @ Matrix.Rotation(math.radians(-22.6), 4, "X"); m.box(-.33, .33, .05, .13, -.05, .60, (.26, .15, .08), .02)
    for k in range(6):  # the back, leaning away from the seat
        t = k / 5; m.at = Matrix.Translation((0, .20 + t * .24, .46 + k * .115)) @ Matrix.Rotation(math.radians(-22), 4, "X"); w = .25 if k < 5 else .20
        m.box(-w, w, -.05, .09, 0, .125, HIDE if k < 5 else (.30, .17, .10), .018, 2)
        if 0 < k < 5:
            for s in (-1, 1): m.box(s * .31 - .065, s * .31 + .065, -.10, .10, 0, .124, BR, .015, 2)
    m.at = Matrix.Translation((0, -.34, .42)) @ Matrix.Rotation(math.radians(-18), 4, "X"); m.box(-.25, .25, -.04, .05, -.36, .0, BR, .03, 2)  # calves
    for x in (-.235, 0, .235): m.box(x - .032, x + .032, -.14, -.02, -.34, -.03, HIDE, .02, 2)
    for x in (-.117, .117): m.box(x - .082, x + .082, -.07, -.03, -.34, -.03, BK, .015, 2)
    m.at = Matrix.Translation((.335, -.22, .655)) @ Matrix.Rotation(math.radians(25), 4, "X"); m.box(-.04, .04, -.02, .10, 0, .025, BK, .006); m.top(0, .065, .055, .035, .025, LC, .002); m.keys(3, 2, 0, .015, .055, .035, .025, OR, .3, .003); m.at = Matrix()


def mahjongtable(m):
    LEG = (.25, .15, .09)
    m.box(-.475, .475, -.475, .475, .66, .745, BR, .012); m.box(-.41, .41, -.41, .41, .735, .750, GN)
    for a in range(4):
        m.at = Matrix.Rotation(a * PI / 2, 4, "Z"); m.box(-.475, .475, -.475, -.405, .740, .775, WD, .008); m.box(-.12, .12, -.462, -.418, .772, .776, BK)
        m.box(-.23, -.19, -.464, -.424, .773, .780, RD, .003); m.keys(6, 1, .24, -.44, .15, .02, .775, TN, .2, .004)
        m.box(-.20, .20, -.275, -.240, .750, .768, GN, .001); m.box(-.20, .20, -.275, -.240, .7685, .786, WH, .001)  # the wall: one long row, cut by thin gaps
        for k in range(1, 14): x = -.20 + k * .40 / 14; m.box(x - .0008, x + .0008, -.2755, -.2395, .751, .7865, DG)
        for k in range(14 if a != 2 else 9):  # a hand, standing
            x = -.20 + k * .0285; m.box(x, x + .026, -.372, -.354, .750, .786, WH, .002); m.box(x, x + .026, -.354, -.348, .750, .786, GN); m.box(x + .007, x + .019, -.3735, -.371, .758, .778, random.choice([RD, GN, NV]))
    m.at = Matrix(); m.box(-.09, .09, -.09, .09, .748, .764, BK, .006); m.lathe([(.045, .763), (.045, .771)], GL, 14); m.box(-.012, 0, -.008, .004, .771, .783, WH, .001); m.box(.006, .018, .005, .017, .771, .783, WH, .001)
    for a in range(4): m.at = Matrix.Rotation(a * PI / 2, 4, "Z"); m.box(-.020, .020, -.080, -.062, .763, .767, LR)
    for k in range(22):
        m.at = Matrix.Translation((random.uniform(-.19, .19), random.choice([-1, 1]) * random.uniform(.11, .20), .750)) @ Matrix.Rotation(random.uniform(-.5, .5), 4, "Z"); m.box(-.013, .013, -.018, .018, 0, .017, WH, .002); m.top(0, 0, .013, .020, .017, random.choice([RD, GN, NV]), .0015)
    m.at = Matrix(); m.box(-.16, .16, -.16, .16, .20, .67, LEG, .02); m.box(-.34, .34, -.05, .05, .02, .20, LEG, .02); m.box(-.05, .05, -.34, .34, .02, .20, LEG, .02)
    for x, y in ((-.32, 0), (.32, 0), (0, -.32), (0, .32)): m.cyl(x, y, 0, .03, .022, BK, 8)


def kimchifridge(m):  # the chest kind: two lids on top, a drawer below
    BE, RB = (.80, .74, .60), (.50, .12, .13)
    m.box(-.43, .43, -.29, .30, 0, .06, BK); m.box(-.45, .45, -.31, .325, .05, .82, BE, .012, 2)
    for s in (-1, 1):
        m.box(s * .006, s * .448, -.322, .30, .822, .885, (.86, .81, .68), .014, 2); m.box(s * .10, s * .35, -.334, -.318, .835, .858, ST, .004)
    m.box(-.45, .45, .27, .325, .81, .90, BE, .008); m.front(0, .20, .84, .25, -.31, (.84, .78, .65), .012); m.box(-.22, .22, -.345, -.318, .285, .305, ST, .004)
    m.front(0, .755, .30, .060, -.31, DG, .004); m.front(0, .765, .12, .022, -.314, GL, .002); m.front(-.02, .765, .012, .014, -.316, LG, .001); m.front(.02, .765, .012, .014, -.316, LG, .001); m.keys(6, 1, 0, .738, .20, .014, -.314, GY, .3, .003, "front")
    m.front(0, .40, .84, .016, -.31, RB, .003); m.front(0, .69, .84, .010, -.31, RB, .003)
    for x, z, r in ((-.28, .54, .060), (-.19, .50, .045), (.22, .57, .060), (.31, .51, .045)):  # the flower print every one of them had
        for k in range(5): a = 2 * PI * k / 5 + .3; m.lathe([(r * .42, 0), (r * .36, -.002)], (.72, .40, .40), 8, (x + math.cos(a) * r * .55, -.310, z + math.sin(a) * r * .55), "y")
        m.lathe([(r * .25, 0), (r * .2, -.004)], YE, 8, (x, -.310, z), "y")


def fridge2door(body):
    w, h, t, f = .36, 1.76, .035, -.27
    IN, BIN = (.80, .82, .82), (.70, .76, .74)
    for x in (-w, w - t): body.box(x, x + t, f, .33, .06, h, WH)
    body.box(-w, w, .30, .33, .06, h, WH); body.box(-w, w, f, .33, h - t, h, WH); body.box(-w, w, f, .33, .06, .12, WH); body.box(-w + t, w - t, f, .30, 1.20, 1.25, WH)
    body.box(-w + .01, w - .01, f + .03, .33, 0, .06, BK); body.slats(3, 0, .032, .60, .04, f + .03, DG); body.box(-w + t, w - t, .293, .30, .12, h - t, IN); body.box(-.10, .10, .28, .295, 1.02, 1.10, (.92, .90, .75))
    for z in (.44, .68, .92): body.box(-w + t, w - t, f + .04, .29, z, z + .010, (.62, .72, .72)); body.box(-w + t, w - t, f + .035, f + .045, z - .004, z + .016, CH)
    for x in (-.165, .165): body.box(x - .145, x + .145, f + .05, .26, .125, .30, BIN, .010); body.box(x - .05, x + .05, f + .040, f + .052, .22, .245, WH)
    body.box(-w + t, w - t, f + .05, .29, 1.48, 1.49, ST); body.box(-.25, -.05, -.10, .15, 1.255, 1.33, (.70, .80, .86), .006); body.box(.02, .20, -.14, .06, 1.255, 1.30, (.62, .30, .26), .006)
    for x, y, z, r, q, c in ((-.22, 0, .69, .032, .16, GN), (-.14, .05, .69, .030, .20, (.60, .25, .12)), (.16, .02, .69, .040, .10, RD), (.24, .08, .69, .038, .12, WH), (-.05, 0, .45, .085, .10, ST), (.18, .02, .45, .060, .13, (.75, .30, .18)), (-.20, .05, .93, .070, .06, (.85, .75, .50)), (.12, 0, .93, .050, .11, TN)):
        body.lathe([(r, z), (r, z + q * .7), (r * .55, z + q * .85), (r * .55, z + q)], [c, c, WH], 10, (x, y, 0))
    doors = []
    for name, z0, z1, hz in (("doorFridge", .125, 1.212, .95), ("doorFreezer", 1.224, h, 1.38)):
        d = M(); d.box(-w, w, f - .065, f - .003, z0, z1, WH, .012, 2); d.box(-w + .02, w - .02, f - .004, f, z0 + .02, z1 - .02, (.35, .35, .35)); d.box(-w + .05, w - .05, f - .002, f + .012, z0 + .05, z1 - .05, IN, .004)
        for z in ((.22, .50, .80) if z0 < 1 else (1.32,)): d.box(-w + .06, w - .06, f + .01, f + .035, z, z + .07, BIN, .006)
        d.box(w - .075, w - .045, f - .105, f - .085, hz - .13, hz + .13, CH, .006)
        for s in (-1, 1): d.box(w - .07, w - .05, f - .09, f - .06, hz + s * .112 - .012, hz + s * .112 + .012, CH)
        if z0 > 1: d.front(-.22, h - .09, .11, .022, f - .065, ST, .003)
        else:
            for x, z, c, a, b in ((-.12, 1.02, YE, .06, .06), (-.03, .96, (.88, .87, .82), .10, .13), (-.17, .90, RD, .03, .03)): d.front(x, z, a, b, f - .065, c, .003)
        doors.append((name, d))
    return doors


ALL = [shaver, powerbank, cordlessphone, edictionary, handheldgame, bugzapper, mosquitomat, eggsteamer, handmixer, pencilsharpener, handwarmer,
       wafflemaker, steamer, soymilkmaker, hotpot, grillplate, takoyakimaker, odenwarmer, faxmachine, vcr, gameconsole, karaoke, electricmat,
       windowaircon, standaircon, deepfryer, massagechair, mahjongtable, kimchifridge, fridge2door]
for make in ALL:
    name = make.__name__
    if ONLY and name not in ONLY: continue
    random.seed(11)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    m = M(); doors = make(m) or []
    obs = [m.object("body" if doors else name)] + [d.object(n) for n, d in doors]
    os.makedirs(f"{OUT}/ap_{name}", exist_ok=True)
    for o in obs: o.select_set(True)
    cs = [v.co for o in obs for v in o.data.vertices]
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/ap_{name}/ap_{name}.fbx", use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_anim=False, mesh_smooth_type="FACE")
    print("MADE", name, sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons), "tris", [round(max(c[k] for c in cs) - min(c[k] for c in cs), 3) for k in range(3)], "y", round(min(c[1] for c in cs), 3), round(max(c[1] for c in cs), 3))
