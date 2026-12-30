# The ship's cabin and everything in it (2026-12-30): one look for the lot instead of toy console, grey desk and plain boxes.
# A burrowing machine's inside: brushed steel and gunmetal, quilted pads, copper and thick cables.
# The cabin is 8 x 8 x 3.9 m, cut into 1.6 m bays with a rib between two of them. A bay stands with its back on y = 0 (the hull)
# and faces -Y. Curved ones (north, south) bend over into the ceiling; flat ones (rear, door side) run straight up.
# Positions that the game's parts rely on (screens, socket, button cap) are in ElecMoleShipCabin.cs: change both.
# (2026-12-30 우성: too yellow, more metallic) MUS is gunmetal and CRM brushed steel now; bake() gives this kit a metal map as well.
MUS, CRM, STL, DRK, ORG = paint(.34, .36, .39), paint(.60, .62, .65), paint(.45, .47, .50), paint(.18, .185, .20), paint(.50, .19, .08)
QLT, LTH, RUB, CU, BRS = cloth(.22, .23, .25), hide(.17, .16, .16), (.06, .06, .065), paint(.52, .33, .24), paint(.50, .47, .40)
TOP, COVE = 3.9, .8


def bolts(m, pts, y, r=.016, c=STEEL):
    for x, z in pts: m.lathe([(r, .002), (r, -.010), (r * .55, -.014)], c, 6, (x, y, z), "y")


def arc(d, a0=0.0, a1=90.0, n=9):
    """Points of the bend between wall and ceiling, d in front of the hull: (y, z)."""
    r = COVE - d; return [(-COVE + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), TOP - COVE + r * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]


def hazard(m, x0, x1, z0, z1, y, n):
    m.box(x0, x1, y - .004, y + .002, z0, z1, (.10, .10, .10)); w = (x1 - x0) / n; h = z1 - z0
    for k in range(n):
        a = x0 + k * w; s = min(h * .6, w * .45); v = m._verts([(a, y - .008, z0), (a + w * .5, y - .008, z0), (a + w * .5 + s, y - .008, z1), (a + s, y - .008, z1)] + [(a, y, z0), (a + w * .5, y, z0), (a + w * .5 + s, y, z1), (a + s, y, z1)])
        fs = [m.bm.faces.new([v[i] for i in q]) for q in ((0, 1, 2, 3), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0), (7, 6, 5, 4))]; bmesh.ops.recalc_face_normals(m.bm, faces=fs); m._done(fs, (.78, .56, .10))


def pad(m, x0, x1, z0, z1, y, nx, nz):                               # a quilted pad: cushions side by side, a button where four meet
    w, h = (x1 - x0) / nx, (z1 - z0) / nz
    for i in range(nx):
        for j in range(nz): m.box(x0 + i * w + .004, x0 + (i + 1) * w - .004, y - .055, y, z0 + j * h + .004, z0 + (j + 1) * h - .004, QLT, .028, 2)


def bay(m, w, kind, cove=True):
    x = w / 2 - .01; t = .035
    m.box(-x, x, -t, 0, .02, .92, DRK, .006); m.box(-x, x, -.075, 0, 0, .14, STL, .012); m.box(-x, x, -.06, 0, .92, .98, MUS, .012)   # kick plate, skirting, rubbing strake
    for z0 in (.24, .47, .70): m.box(-x + .07, x - .07, -t - .014, -t + .002, z0, z0 + .15, STL, .012, 2)                              # pressed swages
    bolts(m, [(s * (x - .035), z) for s in (-1, 1) for z in (.20, .54, .86)], -t)
    top = TOP - COVE if cove else TOP
    m.box(-x, x, -t, 0, .98, top, CRM, .004)
    if kind == "pad": pad(m, -x + .09, x - .09, 1.10, 2.74, -t, 3 if w < 1.8 else 4, 4)
    elif kind == "port":                                             # a thick round window, bolted
        z = 2.05; m.box(-.52, .52, -t - .02, -t + .002, z - .52, z + .52, STL, .03, 2); m.lathe([(.43, 0), (.43, -.05), (.40, -.075), (.35, -.075), (.33, -.03), (.33, 0)], MUS, 28, (0, -t - .018, z), "y", caps=False)
        m.lathe([(.34, -.004), (.02, -.012)], (.03, .045, .06), 28, (0, -t - .018, z), "y"); bolts(m, [(math.cos(PI * k / 6) * .375, z + math.sin(PI * k / 6) * .375) for k in range(12)], -t - .092, .017); bolts(m, [(a * .47, z + b * .47) for a in (-1, 1) for b in (-1, 1)], -t - .02, .020)
        m.box(-.30, .30, -t - .035, -t, 1.16, 1.34, DRK, .01); m.front(-.13, 1.25, .20, .09, -t - .035, (.64, .66, .68)); [m.front(.08 + k * .07, 1.25, .03, .06, -t - .035, c, .012) for k, c in enumerate((RD, YE, WH))]
    elif kind == "pipe":                                             # risers, a valve wheel, a fuse box
        for px, r, c in ((-.52, .055, CU), (-.36, .040, STEEL), (-.24, .040, STEEL)):
            m.tube([(px, -.13, .90), (px, -.13, top - .02)], r, c, 12)
            for z in (1.12, 2.05, 2.92): m.lathe([(r + .022, -.018), (r + .022, .018)], DRK, 12, (px, -.13, z)); m.box(px - .02, px + .02, -.13, -t, z - .012, z + .012, DRK)
        m.tube([(-.52, -.13, 1.55), (-.52, -.26, 1.55)], .024, BRS, 8); m.at = Matrix.Translation((-.52, -.27, 1.55)) @ Matrix.Rotation(PI / 2, 4, "X"); m.ring(.105, 0, .012, ORG, 18); [m.tube([(0, 0, 0), (math.cos(a) * .10, math.sin(a) * .10, 0)], .008, ORG, 5) for a in (PI / 6, PI * 5 / 6, PI * 3 / 2)]; m.at = Matrix()
        m.box(.02, .62, -.17, -t, 1.34, 2.12, STL, .02, 2); m.box(.055, .585, -.185, -.165, 1.38, 2.08, MUS, .012); m.box(.53, .56, -.205, -.18, 1.66, 1.80, DRK, .006); m.front(.26, 1.92, .22, .10, -.185, (.82, .66, .14)); m.prism([(-.192, 1.885), (-.192, 1.955), (-.188, 1.955), (-.188, 1.885)], .235, .285, BK)
        for px in (.14, .32, .50): m.tube([(px, -.10, 2.12), (px, -.10, 2.55), (px - .06, -.09, 2.72), (px - .06, -.06, top - .02)], .022, RUB, 8)
        m.box(.02, .62, -.13, -t, 2.56, 2.60, DRK)
    elif kind == "plain":
        for z0, z1 in ((1.10, 1.98), (2.06, 2.86)): m.box(-x + .08, x - .08, -t - .012, -t + .002, z0, z1, CRM, .02, 2); bolts(m, [(a * (x - .13), z) for a in (-1, 1) for z in (z0 + .05, z1 - .05)], -t - .012, .012)
    if cove:
        m.box(-x, x, -.085, 0, top - .10, top - .02, STL, .015); m.prism([(0, top - .02)] + arc(0) + arc(t)[::-1] + [(-t, top - .02)], -x, x, CRM)
        for a in (-x + .14, 0, x - .14): m.prism(arc(t - .002, 12, 78) + arc(t + .016, 12, 78)[::-1], a - .022, a + .022, STL)
        m.tube([(-x, -.15, top - .06), (x, -.15, top - .06)], .028, RUB, 8); m.tube([(-x, -.11, top - .005), (x, -.11, top - .005)], .020, ORG, 8)
        for a in (-x * .5, x * .5): m.box(a - .018, a + .018, -.185, 0, top - .10, top + .025, DRK, .006)
    else: m.box(-x, x, -.06, 0, 3.0, 3.08, STL, .012); m.box(-x + .08, x - .08, -t - .012, -t + .002, 3.18, 3.78, CRM, .02, 2)


def ship_bay_pad(m): bay(m, 1.6, "pad")
def ship_bay_port(m): bay(m, 1.6, "port")
def ship_bay_pipe(m): bay(m, 1.6, "pipe")
def ship_bay_plain(m): bay(m, 1.6, "plain")
def ship_end_pad(m): bay(m, 1.6, "pad", False)
def ship_end_plain(m): bay(m, 1.6, "plain", False)
def ship_side(m): bay(m, 1.9, "pad", False)                           # beside the door


def rib_holes(m, z0, z1, y):
    z = z0
    while z < z1: m.lathe([(.045, .0), (.045, -.006), (.030, -.006), (.028, .004)], DRK, 12, (0, y, z), "y"); z += .32


def ship_rib(m):                                                      # up the wall and round the bend; the beam goes on from there
    top = TOP - COVE; w = .10
    m.box(-w, w, -.12, 0, 0, top, MUS, .012); m.box(-w - .03, w + .03, -.17, -.115, 0, top, MUS, .012); rib_holes(m, .62, top - .1, -.17)
    m.prism([(0, top)] + arc(0) + arc(.12)[::-1] + [(-.12, top)], -w, w, MUS); m.prism(arc(.115) + arc(.17)[::-1], -w - .03, w + .03, MUS); m.box(-.19, .19, -.22, 0, 0, .22, STL, .03, 2); bolts(m, [(a, z) for a in (-.14, .14) for z in (.06, .16)], -.22)
    m.box(-.15, .15, -.195, -.16, 1.02, 1.12, DRK, .01); m.box(-.15, .15, -.195, -.16, top - .12, top, DRK, .01)


def ship_rib_top(m):                                                  # over the screens: only the bend, on a bracket
    top = TOP - COVE; w = .10
    m.prism([(0, top)] + arc(0) + arc(.12)[::-1] + [(-.12, top)], -w, w, MUS); m.prism(arc(.115) + arc(.17)[::-1], -w - .03, w + .03, MUS); m.box(-.16, .16, -.20, 0, top - .16, top + .04, STL, .03, 2); bolts(m, [(a, top - .06) for a in (-.11, 0, .11)], -.20)


def ship_post(m):                                                     # the same rib, straight, for the flat walls and the corners
    m.box(-.10, .10, -.12, 0, 0, TOP, MUS, .012); m.box(-.13, .13, -.17, -.115, 0, TOP, MUS, .012); rib_holes(m, .62, 3.7, -.17); m.box(-.19, .19, -.22, 0, 0, .22, STL, .03, 2); bolts(m, [(a, z) for a in (-.14, .14) for z in (.06, .16)], -.22); m.box(-.15, .15, -.195, -.16, 1.02, 1.12, DRK, .01)


def ship_beam(m):                                                     # under the ceiling, 6.4 m from bend to bend (origin on the floor under its middle)
    m.box(-.10, .10, -3.2, 3.2, TOP - .12, TOP, MUS, .012); m.box(-.13, .13, -3.2, 3.2, TOP - .17, TOP - .115, MUS, .012)
    for y in (-3.1, -1.6, 0, 1.6, 3.1): m.box(-.15, .15, y - .05, y + .05, TOP - .195, TOP - .16, DRK, .01)


def ship_ceiling(m):                                                  # between two beams: 1.6 x 6.4
    m.box(-.79, .79, -3.2, 3.2, TOP - .03, TOP, CRM)
    for k in range(4): y = -2.4 + k * 1.6; m.box(-.70, .70, y - .72, y + .72, TOP - .045, TOP - .028, CRM, .02, 2)
    m.box(-.30, .30, -3.2, 3.2, TOP - .06, TOP - .04, STL)            # the cable tray down the middle
    for s in (-1, 1): m.box(s * .29 - .012, s * .29 + .012, -3.2, 3.2, TOP - .13, TOP - .04, STL)
    for px, r, c in ((-.20, .030, RUB), (-.12, .022, ORG), (-.05, .030, RUB), (.04, .024, CU), (.12, .034, RUB), (.21, .022, RUB)): m.tube([(px + .012 * math.sin(k * 1.9 + px * 40), -3.2 + k * .64, TOP - .085) for k in range(11)], r, c, 7)
    for y in (-2.4, -.8, .8, 2.4): m.box(-.30, .30, y - .02, y + .02, TOP - .135, TOP - .115, DRK)


def ship_deck(m):                                                     # a floor plate, 1.6 x 1.6 x 0.015, with a raised tread
    m.box(-.80, .80, -.80, .80, 0, .008, DRK); m.box(-.785, .785, -.785, .785, .002, .012, STL, .004)
    for i in range(9):
        for j in range(9):
            a = PI / 4 if (i + j) % 2 else -PI / 4; m.at = Matrix.Translation((-.64 + i * .16, -.64 + j * .16, 0)) @ Matrix.Rotation(a, 4, "Z"); m.box(-.048, .048, -.011, .011, .010, .015, STEEL)
    m.at = Matrix(); [m.lathe([(.022, .010), (.022, .0145), (.012, .015)], STEEL, 8, (a * .73, b * .73, 0)) for a in (-1, 1) for b in (-1, 1)]


# ---------------- the door ----------------
def ship_doorframe(m):                                                # round the 3 m opening, 0.6 m of plate either side (the button sits on it)
    for s in (-1, 1):
        a, b = sorted((s * 1.5, s * 2.1)); m.box(a, b, -.012, 0, 0, TOP, STL, .002); a, b = sorted((s * 1.5, s * 1.66)); m.box(a, b, -.20, 0, 0, 3.2, MUS, .02, 2); m.box(a - .0, b, -.24, -.19, 0, .30, DRK, .015)
        m.tube([(s * 2.045, -.05, .02), (s * 2.045, -.05, 3.18)], .034, CU, 10)          # clear of the button beside the opening
        for z in (.7, 1.9, 2.9): m.box(*sorted((s * 2.0, s * 2.09)), -.095, 0, z, z + .06, DRK, .01)
    m.box(-2.1, 2.1, -.05, 0, 3.2, TOP, STL, .01); m.box(-1.66, 1.66, -.22, -.04, 3.2, 3.52, MUS, .03, 2); hazard(m, -1.5, 1.5, 3.27, 3.45, -.22, 14)
    m.box(-1.2, 1.2, -.16, -.04, 3.56, 3.82, DRK, .02); m.lathe([(.085, -1.1), (.085, 1.1)], STEEL, 16, (0, -.17, 3.69), "x"); [m.lathe([(.105, -.05), (.105, .05)], DRK, 16, (x, -.17, 3.69), "x") for x in (-1.05, -.35, .35, 1.05)]


def ship_door(m):                                                     # the leaf, both sides alike (3.0 x 0.3 x 3.98)
    H = 3.98; m.box(-1.5, 1.5, -.10, .10, 0, H, DRK)
    for s in (-1, 1):
        y0, y1 = sorted((s * .09, s * .13))
        for k in range(5): z = .30 + k * .74; m.box(-1.36, 1.36, y0, y1, z + .02, z + .70, CRM if k != 1 else MUS, .03, 2)
        for x in (-1.43, 0, 1.43): m.box(x - .07, x + .07, *sorted((s * .09, s * .15)), 0, H, STL, .015)
        m.box(-1.5, 1.5, *sorted((s * .09, s * .15)), 0, .30, STL, .02); bolts_y = s * .15
        for x in (-1.43, 0, 1.43):
            for z in (.42, 1.10, 1.84, 2.58, 3.32): m.lathe([(.02, 0), (.02, .010)] if s > 0 else [(.02, 0), (.02, -.010)], STEEL, 6, (x, s * .139, z), "y")
        for x in (-.72, .72): m.tube([(x - .16, s * .12, 1.40), (x - .16, s * .148, 1.40), (x + .16, s * .148, 1.40), (x + .16, s * .12, 1.40)], .014, DRK, 7)
    hazard(m, -1.36, 1.36, .07, .23, -.142, 12); m.at = Matrix.Rotation(PI, 4, "Z"); hazard(m, -1.36, 1.36, .07, .23, -.142, 12); m.at = Matrix()


def ship_doorbutton(m):                                               # 0.30 x 0.10 x 0.42, middle at the origin; the lit cap (r 0.08) is Unity's
    m.box(-.15, .15, -.04, .05, -.21, .21, MUS, .016, 2); m.box(-.115, .115, -.052, -.035, -.115, .165, DRK, .010); m.lathe([(.100, 0), (.100, -.022), (.084, -.022), (.084, 0)], STEEL, 20, (0, -.050, .025), "y", caps=False)
    m.front(0, -.165, .20, .045, -.04, (.68, .69, .70)); bolts(m, [(a * .125, b * .185) for a in (-1, 1) for b in (-1, 1)], -.04, .012); [m.tube([(x, .02, .20), (x, .02, .30), (x, .045, .34)], .016, RUB, 7) for x in (-.05, .05)]


# ---------------- the working places ----------------
def ship_desk(m):                                                     # the lookout's desk: a tube set, a bank of switches, a keyboard
    m.box(-.85, .85, -.50, .47, .80, .86, STL, .012, 2); m.box(-.85, .85, -.525, -.485, .79, .865, LTH, .016, 2)
    carcass(m, -.83, -.33, -.42, .44, .06, .80, MUS, (), .025, DRK); m.box(-.80, -.36, -.38, .42, 0, .06, DRK); m.box(.70, .83, -.42, .44, .04, .80, MUS, .015); m.box(.68, .85, -.46, .46, 0, .05, DRK, .01); m.box(-.33, .70, .38, .42, .25, .80, DRK)
    for a in (.30, .52, .70): m.tube([(.70, .30, a), (-.33, .30, a - .05)], .022, RUB, 7)
    # the set: 0.72 wide, its glass leaning back 8 degrees (centre x -0.185, z 1.335; the live picture lies on it)
    m.box(-.46, .09, -.02, .30, .86, .98, DRK, .02, 2); m.at = Matrix.Translation((-.185, -.141, 1.335)) @ Matrix.Rotation(math.radians(-8.7), 4, "X")
    for a in ((-.37, -.302, -.285, .285), (.302, .37, -.285, .285), (-.302, .302, -.285, -.225), (-.302, .302, .225, .285)): m.box(a[0], a[1], -.045, .09, a[2], a[3], CRM, .014, 2)
    m.box(-.305, .305, .003, .03, -.23, .23, (.02, .03, .03)); m.box(-.36, .36, .06, .26, -.275, .275, CRM, .02, 2); m.box(-.27, .27, .24, .40, -.21, .19, DRK, .05, 2, (.9, .9))
    m.lathe([(.013, 0), (.013, -.014)], (.80, .16, .10), 10, (.33, -.045, -.255), "y"); [m.dial(.20 + k * .06, -.045, -.257, .016, BK, .014) for k in range(2)]; m.at = Matrix()
    # the bank on the right (Unity left): switches and gauges on a sloped top
    m.prism([(.02, .86), (.02, .94), (.40, 1.16), (.44, 1.16), (.44, .86)], .24, .80, MUS); m.at = Matrix.Translation((.52, .21, 1.05)) @ Matrix.Rotation(math.atan2(.22, .38), 4, "X")
    m.box(-.25, .25, -.19, .19, -.004, .010, DRK, .006)
    for k in range(3): m.lathe([(.055, .008), (.055, .026), (.046, .026), (.046, .014), (.004, .014)], [CRM, CRM, CRM, WH], 18, (-.16 + k * .16, .10, 0)); m.box(-.162 + k * .16, -.158 + k * .16, .10, .138, .015, .018, RD)
    for i in range(6):
        for j in range(2): m.lathe([(.013, .008), (.013, .016)], STEEL, 8, (-.20 + i * .08, -.04 - j * .09, 0)); m.box(-.205 + i * .08, -.195 + i * .08, -.045 - j * .09, -.035 - j * .09, .014, .044, (RD, WH, YE)[(i + j * 2) % 3])
    m.at = Matrix(); m.box(-.50, .10, -.44, -.22, .862, .885, DRK, .008); m.keys(12, 4, -.20, -.33, .56, .18, .885, CRM, .22, .010, alt=ORG)
    t = F(); t.box(-.80, -.56, -.40, -.08, .861, .866, (.68, .69, .70)); t.box(-.78, -.60, -.34, -.20, .865, .868, (.30, .42, .46)); t.lathe([(.036, .861), (.040, .955), (.036, .955), (.032, .87)], enamel(.68, .70, .72), 14, (-.72, .10, 0)); t.tube([(-.76, .10, .93), (-.79, .10, .91), (-.76, .10, .885)], .007, enamel(.68, .70, .72), 6)
    return [("things", t)] + [drawer(str(k), -.805, -.355, z0, z1, -.42, .55, CRM, STEEL, DRK) for k, (z0, z1) in enumerate(((.09, .42), (.43, .61), (.62, .785)))]


def ship_screens(m):                                                  # eight little sets in a rack over the desk: glass at y +0.375, each 0.66 x 0.49
    for i in range(4):
        for j in range(2):
            x, z = -1.1325 + i * .755, 2.4725 - j * .565
            for a in ((-.372, -.330, -.272, .272), (.330, .372, -.272, .272), (-.330, .330, -.272, -.245), (-.330, .330, .245, .272)): m.box(x + a[0], x + a[1], .325, .47, z + a[2], z + a[3], CRM if (i * 3 + j) % 4 else MUS, .010)
            m.box(x - .335, x + .335, .378, .47, z - .25, z + .25, (.02, .03, .03)); m.lathe([(.007, 0), (.007, -.006)], (.25, .70, .30), 8, (x + .351, .325, z - .23), "y"); m.box(x - .30, x + .30, .47, .56, z - .22, z + .22, DRK)
    for z in (1.612, 2.19, 2.765): m.box(-1.56, 1.56, .34, .50, z - .016, z + .016, STL, .006)
    for x in (-1.54, 1.54): m.box(x - .03, x + .03, .33, .60, 1.55, 2.83, MUS, .012); m.box(x - .05, x + .05, .52, .60, 1.50, 2.88, DRK, .01)
    for k, x in enumerate((-.9, -.3, .5, 1.0)): m.tube([(x, .52, 1.60), (x + .02, .54, 1.42 - k * .03), (x * .6, .54, 1.25), (x * .5, .53, .95)], .017, RUB, 7)


def ship_launch(m):                                                   # the stand of the big red button
    m.box(-.40, .40, -.27, .27, 0, .08, DRK, .02, 2); hazard(m, -.36, .36, .10, .19, -.215, 7); m.box(-.32, .32, -.215, .20, .08, .72, MUS, .025, 2); [m.box(s * .33 - .02, s * .33 + .02, -.12, .12, .16, .64, STL, .01) for s in (-1, 1)]
    m.prism([(-.29, .70), (-.29, .82), (-.13, 1.03), (.27, 1.03), (.27, .70)], -.44, .44, MUS); m.at = Matrix.Translation((0, -.21, .925)) @ Matrix.Rotation(math.atan2(.21, .16), 4, "X")
    m.box(-.40, .04, -.105, .105, -.004, .014, DRK, .008); m.box(-.37, .01, -.080, .080, .012, .018, (.10, .30, .16)); [m.box(-.35, -.35 + w, .05 - k * .035, .062 - k * .035, .017, .020, (.40, .90, .46)) for k, w in enumerate((.30, .22, .26, .12))]
    for k, c in enumerate(((.80, .16, .10), (.86, .62, .14), (.30, .72, .34))): m.lathe([(.026, .0), (.026, .014), (.016, .024)], c, 12, (.12 + k * .10, .045, 0)); m.box(.085 + k * .10, .155 + k * .10, -.055, -.030, .0, .010, CRM)
    m.at = Matrix(); m.lathe([(.205, 1.02), (.205, 1.05), (.175, 1.065), (.10, 1.065)], (.10, .10, .10), 26, (0, .07, 0)); m.lathe([(.20, 1.05), (.20, 1.058)], (.80, .58, .12), 26, (0, .07, 0)); m.cyl(0, .07, 1.05, .075, .08, STEEL, 16)
    for s in (-1, 1): m.tube([(s * .30, .20, 1.02), (s * .30, .20, 1.22)], .014, STEEL, 7)
    m.tube([(-.314, .20, 1.22), (.314, .20, 1.22)], .014, STEEL, 7); m.tube([(-.2, .24, .30), (-.2, .33, .22), (-.22, .42, .04)], .028, RUB, 8); m.tube([(.16, .24, .36), (.16, .34, .26), (.10, .42, .04)], .022, ORG, 8)
    c = F(); R = (.68, .07, .05); c.lathe([(.075, 1.10), (.082, 1.16), (.19, 1.165), (.222, 1.19), (.222, 1.215), (.200, 1.275), (.150, 1.325), (.085, 1.352), (.012, 1.360)], [WH, WH, R, R, R, R, R, R], 28, (0, .07, 0))    # still a mushroom, as ever, spots and all
    for a, r, z, s in ((-1.5, .185, 1.292, 1.15), (.2, .165, 1.312, 1.0), (1.4, .18, 1.297, .9), (2.7, .155, 1.320, 1.2), (4.0, .195, 1.280, .8), (0, 0, 1.356, 1.25)): c.lathe([(.042 * s, -.022), (.040 * s, .004), (.026 * s, .012), (.004, .014)], (.80, .82, .84), 12, (math.cos(a) * r, .07 + math.sin(a) * r, z))
    return [("Cap", c)]


def ship_kiosk(m):                                                    # (not built since v0.32) the supply terminal: screen 0.66 x 0.50 at z 1.42, y -0.066
    m.box(-.38, .38, -.18, .22, 0, .10, DRK, .015); m.box(-.35, .35, -.15, .21, .10, 1.06, MUS, .025, 2); m.box(-.27, .27, -.172, -.145, .22, .60, DRK, .012); m.box(-.24, .24, -.160, -.13, .25, .57, (.03, .03, .035)); m.box(-.24, .24, -.185, -.165, .50, .57, STL, .006)
    hazard(m, -.35, .35, .11, .18, -.152, 7); m.box(-.22, .10, -.168, -.148, .72, .92, CRM, .010); [m.front(-.16 + k * .055, .86 - j * .05, .038, .034, -.168, DRK if (k, j) != (3, 2) else RD, .006) for k in range(4) for j in range(3)]; m.box(.16, .28, -.172, -.148, .76, .92, STEEL, .008); m.front(.22, .85, .07, .010, -.172, BK); m.lathe([(.016, 0), (.016, -.012)], (.80, .58, .12), 12, (.22, -.17, .79), "y")
    for a in ((-.41, -.335, 1.08, 1.76), (.335, .41, 1.08, 1.76), (-.335, .335, 1.08, 1.165), (-.335, .335, 1.675, 1.76)): m.box(a[0], a[1], -.115, .10, a[2], a[3], CRM, .018, 2)
    m.box(-.34, .34, -.062, .10, 1.16, 1.68, (.02, .03, .03)); m.box(-.39, .39, .08, .24, 1.05, 1.74, DRK, .02, 2); m.box(-.41, .41, -.17, .12, 1.76, 1.80, MUS, .012)
    m.tube([(.33, .16, 1.74), (.33, .16, 2.18)], .008, STEEL, 6); m.lathe([(.018, 2.17), (.018, 2.20)], RD, 8, (.33, .16, 0)); m.lathe([(.055, 1.80), (.055, 1.86), (.04, 1.885)], ORG, 14, (-.24, .04, 0))
    for s in (-1, 1): m.tube([(s * .28, .20, 1.66), (s * .28, .23, 1.90), (s * .28, .20, 3.0)], .022, RUB, 7)


def ship_mic(m):                                                      # a desk microphone, 0.36 tall
    m.box(-.075, .075, -.10, .075, 0, .035, MUS, .012, 2); m.box(-.055, .055, -.085, -.035, .033, .043, DRK, .004); m.lathe([(.013, .034), (.013, .052)], RD, 10, (.030, -.06, 0)); m.lathe([(.026, .034), (.020, .06), (.012, .07)], STEEL, 14, (0, .03, 0))
    m.tube([(0, .03, .06), (0, .045, .13), (0, .035, .20), (0, .0, .245)], .009, STEEL, 8); m.at = Matrix.Translation((0, -.005, .285)) @ Matrix.Rotation(math.radians(20), 4, "X")
    m.lathe([(.020, .060), (.040, .050), (.046, .02), (.046, -.045)], STEEL, 20, (0, 0, 0), "y"); m.lathe([(.046, -.045), (.045, -.075), (.030, -.098), (.004, -.104)], (.12, .12, .125), 20, (0, 0, 0), "y")
    for k in range(4): m.lathe([(.0485, -.040 + k * .014), (.0485, -.034 + k * .014)], DRK, 20, (0, 0, 0), "y")
    m.at = Matrix(); m.tube([(0, .07, .015), (.02, .13, .008), (.09, .17, .008)], .006, RUB, 6)


# ---------------- the big tank ----------------
def ship_tank(m):                                                     # the hull is 1 m behind its axis; the light column (r 0.575, z 0.62..2.92) and the lamps are Unity's
    m.lathe([(.93, 0), (.93, .16), (.90, .20)], DRK, 32); m.lathe([(.84, .20), (.88, .26), (.88, .50), (.80, .58), (.64, .60), (.60, .62)], [MUS, MUS, MUS, STL, STL], 32)
    for a in range(16): b = PI * 2 * a / 16; m.lathe([(.020, .195), (.020, .216), (.011, .222)], STEEL, 6, (math.cos(b) * .895, math.sin(b) * .895, 0)) if abs(b - PI * 1.5) > .3 else None
    for k in range(10):
        a = PI * 2 * (k + .5) / 10; x, y = math.cos(a) * .76, math.sin(a) * .76; m.tube([(x, y, .52), (x, y, 2.98)], .036, STEEL, 9)
    for z in (1.30, 2.02): m.ring(.76, z, .030, DRK, 30); m.ring(.70, z, .018, CU, 30)
    m.lathe([(.60, 2.92), (.64, 2.94), (.82, 2.98), (.88, 3.06), (.88, 3.26), (.70, 3.40), (.44, 3.46), (.44, 3.56), (.34, 3.60), (.34, 3.90)], [STL, STL, MUS, MUS, MUS, DRK, DRK, STL, STL], 32)
    for k in range(3): m.lathe([(.38, 3.62 + k * .09), (.42, 3.64 + k * .09), (.42, 3.67 + k * .09), (.38, 3.69 + k * .09)], CU, 24, caps=False)
    # the socket plate
    m.box(-.45, .45, -.945, -.60, .56, 1.98, MUS, .03, 2); m.box(-.24, .24, -.965, -.93, .82, 1.38, DRK, .02, 2); m.lathe([(.19, 0), (.19, -.030), (.155, -.045), (.112, -.045), (.108, .0)], ORG, 28, (0, -.955, 1.10), "y", caps=False); m.lathe([(.112, 0), (.02, .0)], (.03, .03, .03), 28, (0, -.972, 1.10), "y")
    m.front(0, 1.62, .46, .20, -.945, CRM, .010); m.front(-.02, 1.66, .34, .030, -.955, (.62, .12, .08)); m.front(-.06, 1.60, .26, .018, -.955, DRK); m.front(.02, 1.56, .34, .018, -.955, DRK); m.box(-.42, -.30, -.962, -.94, .60, 1.62, DRK, .010); bolts(m, [(a * .41, z) for a in (-1, 1) for z in (.61, 1.94)], -.945, .016)
    # the counter's housing, hung off the upper rim: screen 1.0 x 0.55 at z 2.45, y -1.055
    for a in ((-.58, -.505, 2.10, 2.80), (.505, .58, 2.10, 2.80), (-.505, .505, 2.10, 2.17), (-.505, .505, 2.73, 2.80)): m.box(a[0], a[1], -1.095, -.93, a[2], a[3], CRM, .014, 2)
    m.box(-.51, .51, -1.050, -.93, 2.165, 2.735, (.02, .03, .03)); m.box(-.50, .50, -.95, -.84, 2.14, 2.76, DRK, .02); [m.box(x - .04, x + .04, -.95, -.70, 2.70, 3.10, STL, .01) for x in (-.36, .36)]
    # two transformers behind, cabled in
    for s in (-1, 1):
        x = s * 1.40; m.box(x - .30, x + .30, .26, .90, 0, .10, DRK, .015); m.box(x - .27, x + .27, .29, .87, .10, .86, STL, .025, 2); [m.box(x - .30, x + .30, .33 + k * .10, .355 + k * .10, .18, .78, STL, .006) for k in range(6)]; m.front(x, .52, .26, .26, .29, (.80, .60, .12), .008); m.prism([(.278, .44), (.278, .60), (.284, .60), (.284, .44)], x - .025, x + .025, BK)
        for k, py in enumerate((.42, .72)): m.lathe([(.075, .86), (.075, .90), (.045, .91), (.075, .95), (.045, .98), (.075, 1.02), (.045, 1.05), (.030, 1.12)], enamel(.42, .22, .14), 14, (x, py, 0)); m.tube([(x, py, 1.10), (x, py, 1.30), (x - s * .25, py * .8, 1.62 + k * .5), (s * .74, py * .45, 1.70 + k * .55)], .030, RUB, 8)
        m.tube([(x - s * .27, .50, .24), (s * .95, .40, .10), (s * .80, .30, .12)], .045, ORG, 9); m.tube([(s * .30, .20, 3.40), (s * .55, .45, 3.62), (s * .62, .60, 3.90)], .055, RUB, 9)


# ---------------- what the crew left about ----------------
def ship_seat(m):                                                     # a jump seat on the wall, its harness hanging
    m.box(-.05, .05, -.05, 0, .30, 1.62, STL, .01); m.box(-.29, .29, -.10, -.04, .52, 1.34, DRK, .02); m.box(-.27, .27, -.17, -.09, .60, 1.30, LTH, .035, 3); m.box(-.17, .17, -.16, -.05, 1.33, 1.56, LTH, .035, 3)
    m.box(-.28, .28, -.54, -.08, .41, .45, DRK, .012); m.box(-.26, .26, -.53, -.12, .445, .535, LTH, .035, 3)
    for s in (-1, 1): m.tube([(s * .24, -.06, .20), (s * .24, -.48, .42)], .016, STEEL, 7); m.tube([(s * .30, -.10, .72), (s * .31, -.42, .72)], .020, DRK, 8); m.box(s * .10 - .022, s * .10 + .022, -.186, -.165, .74, 1.36, ORG, .003); m.box(s * .15 - .06, s * .15 + .06, -.40, -.36, .534, .544, ORG, .002); m.box(s * .10 - .03, s * .10 + .03, -.198, -.18, .92, .98, STEEL, .005)
    m.box(-.05, .05, -.205, -.165, .68, .77, STEEL, .010, 2); m.box(-.30, .30, -.06, 0, .16, .24, STL, .01)


def ship_locker(m):                                                   # two tall lockers with helmets on top
    c = MUS; carcass(m, -.48, .48, -.20, .24, .08, 1.86, c, (1.50,), .02, DRK); m.box(-.46, .46, -.18, .23, 0, .08, DRK); m.box(-.012, .012, -.20, .23, .10, 1.84, c); out = []
    for s, n in ((-1, "L"), (1, "R")):
        name, d = door(n, *sorted((0, s * .48)), .08, 1.86, -.20, CRM, knob=STEEL, hz=1.0)
        for k in range(5): d.front(s * .24, 1.62 + k * .032, .24, .012, -.222, DRK, .004)
        d.front(s * .24, 1.38, .16, .07, -.222, (.68, .69, .70), .003); d.front(s * .24, .30, .38, .10, -.222, ORG if s > 0 else DRK, .002); out.append((name, d))
    t = F()
    for x, k in ((-.22, (.80, .58, .12)), (.20, (.74, .76, .78))): t.lathe([(.150, 1.862), (.150, 1.875), (.125, 1.885), (.120, 1.94), (.09, 2.00), (.02, 2.025)], k, 20, (x, .02, 0), sy=1.15); t.lathe([(.034, 0), (.034, -.035), (.026, -.04)], STEEL, 12, (x, -.10, 1.945), "y")
    t.box(-.40, -.10, -.10, .16, .102, .40, LTH, .02, 2); t.lathe([(.07, .102), (.07, .50), (.03, .56), (.03, .60)], ORG, 16, (.26, .04, 0)); return out + [("things", t)]


def ship_crate(m):                                                    # a banded chest, 0.9 x 0.62 x 0.62
    m.box(-.44, .44, -.30, .30, .05, .46, CRM, .015); m.box(-.45, .45, -.31, .31, .46, .60, CRM, .03, 2)
    for x in (-.32, .32): m.box(x - .035, x + .035, -.322, .322, .04, .612, DRK, .008); m.box(x - .045, x + .045, -.345, -.31, .40, .50, STEEL, .008)
    for x in (-.44, .44):
        for y in (-.30, .30): m.box(x - .03, x + .03, y - .03, y + .03, 0, .16, DRK, .008)
    for s in (-1, 1): m.tube([(s * .44, -.10, .34), (s * .485, -.10, .34), (s * .485, .10, .34), (s * .44, .10, .34)], .012, STEEL, 7)
    hazard(m, -.27, .27, .20, .30, -.302, 6)


def ship_lamp(m):                                                     # hangs from the ceiling (origin at its top): the tube is Unity's (0.05 thick, 1.24 long, z -0.115)
    m.box(-.70, .70, -.15, .15, -.075, -.035, STL, .012); m.prism([(-.15, -.075), (-.20, -.15), (-.19, -.15), (-.14, -.08), (.14, -.08), (.19, -.15), (.20, -.15), (.15, -.075)], -.70, .70, CRM)
    for x in (-.70, .70): m.box(x - .012, x + .012, -.20, .20, -.155, -.04, MUS, .006); m.box(x * .93 - .02, x * .93 + .02, -.035, .035, -.145, -.075, DRK, .006)
    for x in (-.45, .45): m.cyl(x, 0, -.04, .014, .04, DRK, 8)
    for k in range(5): m.tube([(-.56 + k * .28, -.19, -.150), (-.56 + k * .28, -.10, -.172), (-.56 + k * .28, .10, -.172), (-.56 + k * .28, .19, -.150)], .005, STEEL, 5)
    for y in (-.10, .10): m.tube([(-.69, y, -.172), (.69, y, -.172)], .005, STEEL, 5)


def ship_beacon(m):                                                   # the alarm: a red lamp in a cage under the ceiling (origin at its top)
    m.lathe([(.11, 0), (.11, -.03), (.08, -.05)], DRK, 18); m.lathe([(.070, -.05), (.070, -.14), (.045, -.18), (.004, -.19)], (.62, .06, .04), 18)
    for k in range(4): a = PI / 4 + k * PI / 2; m.tube([(math.cos(a) * .095, math.sin(a) * .095, -.03), (math.cos(a) * .095, math.sin(a) * .095, -.15), (math.cos(a) * .04, math.sin(a) * .04, -.21), (0, 0, -.215)], .006, STEEL, 5)
    m.ring(.095, -.11, .006, STEEL, 18)


SHIP = [ship_bay_pad, ship_bay_port, ship_bay_pipe, ship_bay_plain, ship_end_pad, ship_end_plain, ship_side, ship_rib, ship_rib_top, ship_post, ship_beam, ship_ceiling, ship_deck, ship_doorframe, ship_door, ship_doorbutton,
        ship_desk, ship_screens, ship_launch, ship_mic, ship_tank, ship_seat, ship_locker, ship_crate, ship_lamp, ship_beacon]
