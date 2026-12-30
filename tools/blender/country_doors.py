# The painted faces of the doors of Japan, China and the USA (make_doors.py models them): <country>_home, _steel, _shop, _work.
# The same sheets as korean_doors.py, whose tools are used here. Everything is drawn; the lettering is Noto Serif KR (OFL).
# usage: python country_doors.py <font.ttf> <signs' font.ttf> <out dir>
import os, sys
FONT, SERIF, OUT = sys.argv[1:4]
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "korean_doors.py"), encoding="utf-8").read()
sys.argv = [sys.argv[0], FONT, OUT]
exec(compile(src[:src.index("# ---- home")], "korean_doors", "exec"))


def black(size):
    f = ImageFont.truetype(SERIF, size * S)
    try: f.set_variation_by_name("Black")
    except OSError: pass
    return f


def framed(w, wide, fields, c, dark, inner, seed, grain=.7, deep=.5, paper=None):
    """A face with sunk fields (as make_doors cuts them); inner: the colour of a field, or one for each."""
    random.seed(seed); f = Face(w, c)
    if grain: f.grain(0, 0, wide, 2.3, dark, grain)
    for k, q in enumerate(fields):
        i = inner[k] if isinstance(inner, list) else inner; f.sunk(q[0], q[2], q[1], q[3], i, deep, .010)
        if paper is None or k not in paper: f.grain(q[0], q[2], q[1], q[3], dark, grain * .9)
        elif random.random() < .16:                                              # a pane torn, black behind it
            x, z = random.uniform(q[0] + .05, q[1] - .05), random.uniform(q[2] + .06, q[3] - .06); f.d().polygon([f.r(x + a, z + b, 0, 0)[0:1][0:1] + (f.r(0, 0, 0, z + b)[1],) for a, b in ((0, 0), (.05, .03), (.09, .10), (.03, .08), (-.02, .13), (-.04, .04))], fill=(20, 17, 14))
    return f


def grid(x0, x1, z0, z1, nx, nz, bar=.02): a, b = (x1 - x0 + bar) / nx, (z1 - z0 + bar) / nz; return [(x0 + i * a, x0 + (i + 1) * a - bar, z0 + j * b, z0 + (j + 1) * b - bar) for i in range(nx) for j in range(nz)]
def planks(w, m, n, c, wood, seed, chips=.17):
    random.seed(seed); f = Face(w, c)
    for k in range(n): x0, x1 = m * k / n, m * (k + 1) / n; f.box(x0, 0, x1, 2.3, shade(c, random.uniform(.82, 1.14))); f.box(x1 - .008, 0, x1, 2.3, shade(c, .25)); f.box(x0, 0, x0 + .005, 2.3, shade(c, 1.3))
    if chips: f.chips(wood, chips, seed, 5.0, 1.5, 9, .5)
    f.grain(0, 0, m, 2.3, shade(c, .4), .55); return f


def steel(name, c, seed, extra=None):
    random.seed(seed); a = Face(LW, c)
    for z0, z1 in ((.32, .92), (1.12, 1.34)): a.sunk(.14, z0, .96, z1, shade(c, .95), .3, .012)
    a.box(0, 0, 1.1, .20, shade(c, .8)); a.sunk(.42, 1.50, .84, 2.02, (28, 34, 34), .6, .022)
    for k in range(9): a.box(.42 + k * .052, 1.50, .424 + k * .052, 2.02, (70, 76, 72))
    for k in range(11): a.box(.42, 1.50 + k * .052, .84, 1.504 + k * .052, (70, 76, 72))
    if extra: extra(a)
    a.chips((112, 62, 34), .05, seed, 1.6, 1.3, 22, 1.6); a.wear((66, 70, 66), 1.0, 1.02, .08, .16); a.dirt(.45, .55)
    b = Face(FW, shade(c, .96)); b.sunk(.09, .10, .77, 1.02, shade(c, .92), .3, .012); b.sunk(.09, 1.14, .77, 2.18, shade(c, .92), .3, .012); b.chips((112, 62, 34), .05, seed + 1, 1.6, 1.4, 22, 1.4); b.dirt(.45, .6)
    sheet(name, a, b, strip(shade(c, .8), (60, 60, 56), False), seed)


def signs(country, cells):
    im = Image.new("RGB", (256 * S, 128 * S), (60, 60, 60)); d = ImageDraw.Draw(im)
    for x, y, w, h, bg, fg, lines, edge in cells:
        d.rectangle((x * S, y * S, (x + w) * S - 1, (y + h) * S - 1), fill=bg)
        if edge: d.rectangle(((x + 2) * S, (y + 2) * S, (x + w - 2) * S, (y + h - 2) * S), outline=edge, width=2 * S)
        for t, ty, size in lines: d.text(((x + w / 2) * S, (y + ty) * S), t, font=black(size) if country != "us" else ImageFont.truetype(FONT, size * S), fill=fg, anchor="mm")
    f = Face(8, (0, 0, 0)); f.im = im; f.dirt(.45, .35); f.im.resize((256, 128), Image.LANCZOS).save(f"{OUT}/door_signs_{country}.png")


SHOP, SHOP_F = [(.09, 1.01, .30, 2.20), (.09, 1.01, .08, .24)], [(.07, .79, .62, 2.20), (.07, .79, .08, .54)]
SHOJI, SHOJI_F = [(.10, 1.0, .12, .56), *grid(.10, 1.0, .68, 2.20, 3, 5)], [(.09, .77, .12, .56), *grid(.09, .77, .68, 2.20, 2, 5)]
BARS, BARS_F = [(.10, 1.0, .10, .60), *grid(.10, 1.0, .72, 2.18, 7, 1)], [(.09, .77, .10, .60), *grid(.09, .77, .72, 2.18, 5, 1)]
MOON, MOON_F = [(.14, .96, .16, .74), (.14, .96, .84, 1.04), *grid(.14, .96, 1.14, 2.18, 4, 5, .028)], [(.09, .77, .16, .74), (.09, .77, .84, 1.04), *grid(.09, .77, 1.14, 2.18, 3, 5, .028)]
SIX, SIX_F = [(.13, .52, .18, .84), (.58, .97, .18, .84), (.13, .52, 1.02, 1.72), (.58, .97, 1.02, 1.72), (.13, .52, 1.82, 2.16), (.58, .97, 1.82, 2.16)], [(.12, .74, .18, .84), (.12, .74, 1.02, 2.16)]


def shop(name, c, glass, band, seed, art=None):
    random.seed(seed); a = framed(LW, 1.1, SHOP, c, shade(c, .5), [glass, shade(c, .8)], seed, 0)
    a.box(.09, 1.62, 1.01, 2.20, shade(glass, .30))
    for x, z, w, h in ((.16, 1.72, .22, .30), (.44, 1.80, .17, .24), (.70, 1.70, .24, .34)): q = random.choice([(176, 168, 140), (150, 132, 96), (134, 150, 152), (170, 96, 80)]); a.box(x, z, x + w, z + h, q); a.box(x + .02, z + h * .62, x + w - .02, z + h - .03, shade(q, .6))
    for z in (1.36, 1.60): a.box(.09, z, 1.01, z + .035, band)
    if art: art(a)
    a.dirt(.55, .55); b = framed(FW, .86, SHOP_F, c, shade(c, .5), [glass, shade(c, .8)], seed + 1, 0)
    for z in (1.36, 1.60): b.box(.07, z, .79, z + .035, band)
    b.dirt(.55, .6); sheet(name, a, b, strip(c, shade(c, .5), False), seed)


# ---- Japan: a papered lattice, the inn's steel door, a restaurant's barred glass, cedar boards
C, D, P = (92, 62, 40), (40, 25, 16), (206, 192, 154)
pane = lambda n, s: [shade((112, 76, 48), .9)] + [shade(P, random.Random(s + k).uniform(.80, 1.02)) for k in range(n)]
a = framed(LW, 1.1, SHOJI, C, D, pane(15, 1), 61, paper=range(1, 16)); a.wear((52, 34, 24), .98, 1.0, .08, .25, .8); a.dirt(.55, .5)
b = framed(FW, .86, SHOJI_F, C, D, pane(10, 40), 62, paper=range(1, 11)); b.dirt(.55, .5); sheet("jp_home", a, b, strip(shade(C, .85), D), 5)
steel("jp_steel", (86, 104, 122), 71)
C, D = (74, 44, 28), (32, 19, 12); G = [shade((104, 66, 42), .9)] + [shade((148, 150, 126), random.Random(k).uniform(.75, 1)) for k in range(7)]
a = framed(LW, 1.1, BARS, C, D, G, 63, paper=range(1, 8)); a.wear((120, 82, 54), 1.0, 1.05, .08, .22, .7); a.dirt(.5, .5); b = framed(FW, .86, BARS_F, C, D, G, 64, paper=range(1, 8)); b.dirt(.5, .5); sheet("jp_shop", a, b, strip(shade(C, .9), D), 6)
a = planks(LW, 1.1, 7, (84, 60, 42), (128, 104, 78), 65, .10); a.dirt(.6, .5); b = planks(FW, .86, 5, (84, 60, 42), (128, 104, 78), 66, .10); b.dirt(.6, .5); sheet("jp_work", a, b, strip((70, 50, 36), (30, 20, 14)), 7)
Rd, Cr, Ink = (158, 34, 26), (232, 224, 200), (28, 24, 22)
signs("jp", [(0, 0, 128, 64, Cr, Rd, (("關係者以外", 20, 21), ("立入禁止", 45, 24)), Rd), (128, 0, 128, 64, (206, 176, 48), Ink, (("足元注意", 32, 28),), Ink), (0, 64, 64, 64, Cr, Ink, (("引", 32, 40),), None), (64, 64, 64, 64, Rd, Cr, (("押", 32, 40),), None), (128, 64, 128, 64, (60, 42, 28), Cr, (("松の間", 32, 32),), (120, 92, 60))])

# ---- China: red lacquer with a lattice, a green steel door with paper gods' marks, a tea house's green glass, old boards
C, D = (128, 30, 22), (50, 12, 10); G = [shade(C, .85), shade(C, .9)] + [(38, 30, 24)] * 20
def luck(f, x, z, s):
    r = f.r(x - s, z - s, x + s, z + s); cx, cy = (r[0] + r[2]) // 2, (r[1] + r[3]) // 2; h = (r[2] - r[0]) // 2; f.d().polygon([(cx, cy - h), (cx + h, cy), (cx, cy + h), (cx - h, cy)], fill=(196, 44, 30)); f.d().text((cx, cy), "福", font=black(int(s * 170)), fill=(232, 186, 70), anchor="mm")
a = framed(LW, 1.1, MOON, C, D, G, 81, .5); [a.sunk(q[0] + .07, q[2] + .06, q[1] - .07, q[3] - .06, shade(C, 1.1), .3, .008) for q in MOON[:1]]; luck(a, .55, .45, .21); a.chips((94, 66, 46), .05, 81, 2.5, 1.4, 12, .8); a.wear((88, 54, 38), 1.0, 1.0, .1, .25); a.dirt(.5, .4)
b = framed(FW, .86, MOON_F, C, D, G, 82, .5); b.chips((94, 66, 46), .05, 82, 2.5, 1.4, 12, .8); b.dirt(.5, .5); sheet("cn_home", a, b, strip(shade(C, .8), D), 8)
def bills(f):
    for x, z, w, h, c, t in ((.18, .62, .20, .12, (214, 206, 186), "通渠"), (.42, .55, .18, .10, (206, 176, 60), "開鎖"), (.66, .70, .22, .13, (196, 90, 80), "招租"), (.20, .40, .16, .10, (150, 176, 190), "搬屋")): f.box(x, z, x + w, z + h, c); f.d().text(((x + w / 2) * PX * S, (H - (z + h / 2) * PX) * S), t, font=black(17), fill=(40, 26, 22), anchor="mm")
steel("cn_steel", (74, 106, 84), 91, bills)
shop("cn_shop", (104, 100, 88), (112, 148, 126), (150, 40, 30), 95)
a = planks(LW, 1.1, 6, (58, 46, 38), (104, 40, 30), 97, .12); a.dirt(.6, .5); b = planks(FW, .86, 5, (58, 46, 38), (104, 40, 30), 98, .12); b.dirt(.6, .5); sheet("cn_work", a, b, strip((50, 40, 34), (22, 17, 14)), 9)
Go = (226, 182, 70)
signs("cn", [(0, 0, 128, 64, Rd, Go, (("閒人免進", 32, 28),), Go), (128, 0, 128, 64, (206, 176, 48), Ink, (("貨倉重地", 32, 28),), Ink), (0, 64, 64, 64, (40, 84, 62), Cr, (("推", 32, 40),), None), (64, 64, 64, 64, Rd, Cr, (("拉", 32, 40),), None), (128, 64, 128, 64, (150, 34, 26), Go, (("出入平安", 32, 27),), Go)])

# ---- the USA: a six-panel house door, a grey service door, a diner's aluminium, a barn's red boards
C, D = (176, 172, 156), (120, 112, 96); a = framed(LW, 1.1, SIX, C, D, shade(C, .93), 101, .25, .35); [a.sunk(q[0] + .06, q[2] + .06, q[1] - .06, q[3] - .06, shade(C, 1.04), .22, .008) for q in SIX]; a.chips((104, 82, 60), .035, 101, 1.8, 1.6, 14, 1.2); a.wear((96, 84, 68), 1.0, 1.0, .1, .22, .9); a.dirt(.55, .5)
b = framed(FW, .86, SIX_F, C, D, shade(C, .93), 102, .25, .35); b.chips((104, 82, 60), .04, 102, 1.8, 1.6, 14, 1.0); b.dirt(.55, .5); sheet("us_home", a, b, strip(shade(C, .9), D), 10)
def stripes(f):
    for k in range(9): f.d().polygon([(f.r(.0 + k * .14 + dx, 0, 0, 0)[0], f.r(0, 0, 0, z)[1]) for dx, z in ((0, .0), (.07, 0), (.17, .2), (.10, .2))], fill=(190, 156, 40))
steel("us_steel", (120, 118, 108), 111, stripes)
shop("us_shop", (150, 152, 148), (150, 170, 168), (176, 44, 40), 115)
def cross(f, w):
    for z in (.10, 1.12, 2.14): f.box(0, z, w, z + .10, (206, 200, 184))
a = planks(LW, 1.1, 7, (126, 40, 32), (104, 84, 66), 117, .14); a.dirt(.5, .5); b = planks(FW, .86, 5, (126, 40, 32), (104, 84, 66), 118, .14); b.dirt(.5, .5); s = strip((186, 180, 164), (110, 100, 84)); sheet("us_work", a, b, s, 11)
signs("us", [(0, 0, 128, 64, Rd, Cr, (("EMPLOYEES", 21, 20), ("ONLY", 45, 24)), Cr), (128, 0, 128, 64, (206, 176, 48), Ink, (("KEEP OUT", 32, 24),), Ink), (0, 64, 64, 64, (40, 60, 104), Cr, (("PUSH", 32, 21),), None), (64, 64, 64, 64, Rd, Cr, (("PULL", 32, 21),), None), (128, 64, 128, 64, (222, 214, 190), Ink, (("KNOCK", 21, 22), ("FIRST", 45, 22)), None)])
