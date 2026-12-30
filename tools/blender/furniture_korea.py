# The furniture of the Korean second stage (make_furniture.py runs this file with its own helpers and adds KOREA to what it makes).
KBLK, KGRY, KBLUE, KTANK, KRED = hide(.07, .07, .08), hide(.30, .31, .33), hide(.10, .20, .40), hide(.17, .35, .53), cloth(.42, .07, .07)
SCREEN_ON, SCREEN_OFF, LAMIN = (.16, .30, .50), (.03, .035, .045), wood(.30, .27, .25)


def gaming_chair(m, x, y, turn, c):                                 # its seat faces the desk (+Y) before the turn
    m.at = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(turn, 4, "Z")
    for k in range(5): a = k * 2 * PI / 5 + .3; m.tube([(0, 0, .09), (math.cos(a) * .25, math.sin(a) * .25, .06)], .018, KBLK, 6); m.lathe([(.024, -.012), (.028, 0), (.024, .012)], KBLK, 8, (math.cos(a) * .25, math.sin(a) * .25, .03), "x")
    m.lathe([(.035, .06), (.028, .10), (.024, .40)], STEEL, 9); m.box(-.23, .23, -.22, .24, .40, .49, KBLK, .03, 2); m.box(-.13, .13, -.20, .22, .485, .50, c, .006)
    m.box(-.21, .21, -.30, -.21, .50, 1.14, KBLK, .03, 2); m.box(-.12, .12, -.215, -.200, .56, 1.06, c, .006)
    for s in (-1, 1): m.box(s * .26 - .025, s * .26 + .025, -.14, .12, .66, .69, KBLK, .008); m.box(s * .26 - .014, s * .26 + .014, -.03, .01, .42, .67, KGRY)
    m.at = Matrix()


def kr_pcdesk(m):                                                   # two seats of a PC cafe: screens, keyboards, a divider, chairs left as they were
    m.box(-.78, .78, .02, .60, .70, .735, LAMIN, .006); m.box(-.78, -.75, .04, .60, 0, .70, KBLK); m.box(.75, .78, .04, .60, 0, .70, KBLK); m.box(-.015, .015, .04, .60, 0, .70, KBLK); m.box(-.75, .75, .57, .60, .10, .70, KBLK)
    m.box(-.78, .78, .585, .605, .735, 1.24, KGRY, .004); m.box(-.012, .012, .12, .585, .735, 1.16, KGRY, .004)
    t = F()
    for s in (-1, 1):
        x = s * .39; lit = SCREEN_ON if s < 0 else SCREEN_OFF
        m.box(x + .20, x + .34, .12, .54, .06, .50, KBLK, .006); m.box(x + .215, x + .325, .112, .12, .10, .46, KBLUE if s < 0 else KGRY)
        t.box(x - .11, x + .11, .36, .50, .735, .75, KBLK, .005); t.box(x - .025, x + .025, .42, .45, .75, .90, KBLK); t.box(x - .29, x + .29, .385, .425, .83, 1.17, KBLK, .008); t.box(x - .275, x + .275, .380, .386, .85, 1.155, lit)
        if s < 0: t.box(x - .24, x - .02, .3775, .3805, .98, 1.12, (.55, .62, .70)); t.box(x + .02, x + .23, .3775, .3805, .90, 1.08, (.62, .34, .14)); t.box(x - .24, x - .06, .3775, .3805, .88, .95, (.20, .52, .34))
        t.box(x - .22, x + .13, .12, .26, .735, .757, KBLK, .005); [t.box(x - .205 + k * .0272, x - .182 + k * .0272, .132 + j * .031, .156 + j * .031, .757, .763, KGRY) for k in range(12) for j in range(4)]
        t.box(x + .17, x + .23, .14, .24, .735, .765, KBLK, .014, 2); t.tube([(x + .20, .24, .75), (x + .19, .34, .742), (x + .10, .40, .742)], .003, KBLK, 5)
    t.lathe([(.038, .735), (.052, .84), (.054, .845), (.046, .838), (.02, .80)], [EN, EN, RD, EN, (.45, .22, .08)], 13, (-.66, .30, 0)); t.lathe([(.030, .735), (.031, .85), (.024, .86), (.022, .858)], [KBLUE, KBLUE, STEEL, STEEL], 12, (.10, .32, 0))
    t.tube([(.30, .30, .75), (.24, .33, .79), (.30, .36, .83), (.42, .36, .83), (.48, .33, .79), (.42, .30, .75)], .010, KBLK, 6)
    gaming_chair(m, -.42, -.24, .30, KRED); gaming_chair(m, .36, -.30, -.75, cloth(.10, .20, .42)); return [("things", t)]


def kr_watertank(m):                                                # the blue plastic tank every Korean roof has, on its steel stand
    for x in (-.52, .52):
        for y in (-.48, .48): m.box(x - .025, x + .025, y - .025, y + .025, 0, .42, IRON)
    for s in (-1, 1): m.box(-.55, .55, s * .48 - .025, s * .48 + .025, .37, .42, IRON); m.box(s * .52 - .025, s * .52 + .025, -.48, .48, .37, .42, IRON); m.box(-.52, .52, s * .48 - .015, s * .48 + .015, .12, .15, IRON)
    m.box(-.55, .55, -.12, -.07, .37, .42, IRON); m.box(-.55, .55, .07, .12, .37, .42, IRON)
    c = KTANK; p = [(.56, .42), (.59, .47)]
    for k in range(4): z = .60 + k * .26; p += [(.59, z), (.615, z + .03), (.615, z + .07), (.59, z + .10)]
    m.lathe(p + [(.58, 1.56), (.40, 1.68), (.24, 1.71)], c, 28); m.lathe([(.25, 1.70), (.265, 1.72), (.265, 1.76), (.20, 1.785), (.02, 1.79)], KBLUE, 20)
    m.tube([(.20, -.55, .52), (.20, -.66, .52), (.20, -.66, .06)], .022, STEEL, 8); m.lathe([(.034, -.02), (.034, .02)], STEEL, 9, (.20, -.66, .34)); m.tube([(.14, -.70, .34), (.26, -.70, .34)], .008, RD, 6); m.tube([(.20, -.66, .34), (.20, -.70, .34)], .008, STEEL, 6)


def kr_dryrack(m):                                                  # the folding clothes horse with the washing still on it
    for x in (-.80, .80):
        m.tube([(x, -.30, .02), (x, .26, .98)], .012, STEEL, 7); m.tube([(x, .30, .02), (x, -.26, .98)], .012, STEEL, 7)
    ys = (-.26, -.13, 0, .13, .26); m.tube([(-.80, -.26, .98), (-.80, .26, .98)], .010, STEEL, 6); m.tube([(.80, -.26, .98), (.80, .26, .98)], .010, STEEL, 6); [m.tube([(-.80, y, .98), (.80, y, .98)], .007, STEEL, 6) for y in ys]; m.tube([(-.80, 0, .50), (.80, 0, .50)], .008, STEEL, 6)
    for y, x, w, l, c in ((-.26, -.44, .44, .52, cloth(.58, .54, .46)), (-.26, .26, .30, .34, KRED), (-.13, .10, .50, .40, cloth(.20, .26, .36)), (0, -.40, .56, .36, cloth(.42, .46, .40)), (.13, .42, .46, .46, cloth(.62, .60, .56)), (.26, -.30, .62, .58, cloth(.34, .20, .28))):
        m.box(x - w / 2, x + w / 2, y - .017, y - .009, .985 - l, .99, c, .003); m.box(x - w / 2, x + w / 2, y + .009, y + .017, .985 - l * .7, .99, c, .003); m.box(x - w / 2, x + w / 2, y - .017, y + .017, .988, .996, c, .003)


KOREA = [kr_pcdesk, kr_watertank, kr_dryrack]
