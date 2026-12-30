# The painted faces of the Korean doors (make_doors.py models them): home, steel, shop, work. All drawn here.
# One 512 x 512 sheet each: the leaf (0-243), the fixed panel beside a single leaf (248-437), a strip for frames and
# edges (442-506) with a few plain colours under it. Both halves are 2.3 m high.
# usage: python korean_doors.py <font.ttf> <out dir>
import os, random, sys
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

FONT, OUT = sys.argv[1:3]
os.makedirs(OUT, exist_ok=True)
S, PX = 3, 220                              # drawn three times as large; pixels per metre
LW, FW, H = 243, 189, 506                   # the leaf 1.1 m, the panel 0.86 m
PLAIN = [(150, 150, 146), (96, 98, 98), (26, 25, 24), (164, 124, 58), (120, 30, 24), (190, 178, 140), (84, 46, 26), (60, 66, 60)]


def noise(w, h, cx, cy, contrast=1.0, mid=128):
    n = Image.new("L", (max(2, w // cx), max(2, h // cy))); n.putdata([random.randrange(256) for _ in range(n.width * n.height)])
    return n.resize((w, h), Image.BICUBIC).point(lambda v: max(0, min(255, int((v - 128) * contrast + mid))))


def mix(im, c, mask): return Image.composite(Image.new("RGB", im.size, c), im, mask)
def shade(c, k): return tuple(max(0, min(255, int(v * k))) for v in c)


class Face:
    def __init__(self, w, base):
        self.w, self.im = w, Image.new("RGB", (w * S, H * S), base)
    def d(self): return ImageDraw.Draw(self.im)
    def r(self, x0, z0, x1, z1):            # metres, z up
        return (int(x0 * PX * S), int((H - z1 * PX) * S), int(x1 * PX * S), int((H - z0 * PX) * S))
    def box(self, x0, z0, x1, z1, c): self.d().rectangle(self.r(x0, z0, x1, z1), fill=c)
    def sunk(self, x0, z0, x1, z1, c, deep=0.45, w=0.014):
        """A field below the face: dark under its upper edge, light on its lower one."""
        self.box(x0 - w, z0 - w, x1 + w, z1 + w, shade(c, 1 - deep)); self.box(x0 - w, z0 - w, x1 + w, z0, shade(c, 1.35)); self.box(x1, z0 - w, x1 + w, z1, shade(c, 1.15)); self.box(x0, z0, x1, z1, c)
    def grain(self, x0, z0, x1, z1, dark, amount=0.5, across=False):
        r = self.r(x0, z0, x1, z1); w, h = r[2] - r[0], r[3] - r[1]
        if w < 4 or h < 4: return
        n = noise(w, h, *((60 * S, 2 * S) if across else (2 * S, 60 * S)), 1.5, 90).point(lambda v: int(v * amount))
        self.im.paste(mix(self.im.crop(r), dark, n), r[:2])
    def text(self, x, z, t, size, c): self.d().text((x * PX * S, (H - z * PX) * S), t, font=ImageFont.truetype(FONT, size * S), fill=c, anchor="mm")
    def wear(self, c, x, z, rx, rz, amount=0.8):
        """Rubbed through round one place (a handle, a kick)."""
        m = Image.new("L", self.im.size, 0); ImageDraw.Draw(m).ellipse(self.r(x - rx, z - rz, x + rx, z + rz), fill=int(255 * amount))
        m = ImageChops.multiply(m.filter(ImageFilter.GaussianBlur(14 * S)), noise(*self.im.size, 5 * S, 7 * S, 2.2, 140)); self.im = mix(self.im, c, m)
    def chips(self, c, share, seed, tall=1.5, low=0.0, size=26, edges=0.0):
        """Paint gone in ragged flakes, ringed with a stain that runs down; `low`: more of them near the floor, `edges`: along the sides."""
        w, h = self.im.width // S, self.im.height // S; rng = np.random.default_rng(seed); f = np.zeros((h, w))
        for k, a in ((1, 1.0), (.45, .6), (.2, .45), (.08, .4)):
            f += a * gaussian_filter(rng.standard_normal((h, w)), (size * k * tall, size * k)) * size * k * tall ** .5 * 3.5
        f = (f - f.mean()) / f.std(); y, x = np.mgrid[0:h, 0:w]
        f += low * np.clip((y / h - .62) * 3, 0, 1) + edges * (np.exp(-x / 7) + np.exp(-(w - x) / 7))
        cut = np.quantile(f, 1 - share); core = np.clip((f - cut) * 9, 0, 1); ring = np.clip((f - cut + .45) * 2.2, 0, 1) * .55
        run = np.maximum(ring, .5 * np.max([np.roll(core * (y > 0), d, 0) * (1 - d / 40) for d in range(0, 40, 3)], axis=0) * (rng.random((1, w)) > .35))
        up = lambda m: Image.fromarray((m * 255).astype("uint8")).resize(self.im.size, Image.BILINEAR)
        lip = np.clip(np.roll(core, 1, 0) - core, 0, 1)
        self.im = mix(mix(mix(self.im, shade(c, .55), up(run)), c, up(core * (.75 + .25 * rng.random((h, w))))), (24, 22, 20), up(lip * .8))
    def dirt(self, amount=0.6, drips=0.35):
        w, h = self.im.size; g = Image.linear_gradient("L").resize((w, h)).point(lambda v: int(max(0, v - 150) * 1.9))
        b = ImageChops.multiply(noise(w, h, w // 5, h // 9, 1.5), noise(w, h, w // 16, h // 30, 1.3))
        self.im = mix(self.im, (40, 32, 22), ImageChops.add(b.point(lambda v: int(v * .6)), g).point(lambda v: int(v * amount)))
        self.im = mix(self.im, (34, 28, 20), ImageChops.multiply(noise(w, h, 5 * S, h // 2, 2.4, 60), noise(w, h, w // 6, h // 4, 1.4)).point(lambda v: int(v * drips)))


def sheet(name, leaf, panel, strip, seed):
    im = Image.new("RGB", (512, 512), (40, 36, 32))
    for f, x in ((leaf, 0), (panel, 248)): im.paste(f.im.resize((f.w, H), Image.LANCZOS), (x, 6))
    im.paste(strip.im.resize((64, 440), Image.LANCZOS), (442, 6))
    random.seed(seed); d = ImageDraw.Draw(im)
    for k, c in enumerate(PLAIN):
        x, y = 442 + k % 4 * 16, 456 + k // 4 * 24
        for j in range(24): d.line((x, y + j, x + 15, y + j), fill=shade(c, 1.12 - j * 0.012))
    im.save(f"{OUT}/door_{name}.png")


def strip(c, dark, wood=True):
    f = Face(64, c)
    if wood: f.grain(0, 0, 0.29, 2.3, dark, 0.7)
    f.dirt(0.35, 0.3); return f


# ---- home: the cherry-brown doors of every flat of the nineties
random.seed(11); C, D = (126, 68, 42), (58, 26, 16)
a = Face(LW, C); a.grain(0, 0, 1.1, 2.3, D, 0.7)
for x0, z0, x1, z1 in ((.17, .20, .93, .86), (.17, 1.16, .51, 2.12), (.59, 1.16, .93, 2.12)):
    a.sunk(x0, z0, x1, z1, shade(C, .82)); a.grain(x0, z0, x1, z1, D, 0.75); a.sunk(x0 + .06, z0 + .06, x1 - .06, z1 - .06, shade(C, 1.06), .3, .01); a.grain(x0 + .06, z0 + .06, x1 - .06, z1 - .06, D, 0.6)
a.wear((168, 112, 74), 1.0, 1.0, .10, .22); a.wear((60, 34, 24), .5, .06, .6, .10, .9)
for x, z, c in ((.30, .95, (214, 178, 60)), (.37, .99, (196, 84, 90)), (.43, .94, (92, 140, 170)), (.34, 1.05, (206, 200, 186))): a.d().ellipse(a.r(x - .018, z - .018, x + .018, z + .018), fill=c)
a.dirt(.5, .3)
b = Face(FW, C); b.grain(0, 0, .86, 2.3, D, 0.7); b.sunk(.10, .12, .76, .80, shade(C, .85)); b.grain(.10, .12, .76, .80, D, .7)
for k in range(2):
    for j in range(3):                       # pressed glass, lit from nowhere
        x, z = .10 + k * .34, .92 + j * .43; b.sunk(x, z, x + .32, z + .40, (150, 144, 112), .6, .008)
        for q in range(8):
            for p in range(10): b.d().ellipse(b.r(x + .006 + q * .039, z + .006 + p * .039, x + .038 + q * .039, z + .038 + p * .039), fill=shade((166, 158, 122), .86 + random.random() * .22))
b.dirt(.5, .4); sheet("home", a, b, strip(shade(C, .9), D), 1)

# ---- steel: the fire door of stairs and basements
random.seed(23); C = (104, 122, 110)
a = Face(LW, C)
for z0, z1 in ((.32, .92), (1.12, 1.34)): a.sunk(.14, z0, .96, z1, shade(C, .95), .3, .012)
a.box(0, 0, 1.1, .20, (92, 94, 92)); a.sunk(.42, 1.50, .84, 2.02, (28, 34, 34), .6, .022)
for k in range(9): a.box(.42 + k * .052, 1.50, .424 + k * .052, 2.02, (70, 76, 72))
for k in range(11): a.box(.42, 1.50 + k * .052, .84, 1.504 + k * .052, (70, 76, 72))
for k in range(26):
    x, z, l = random.random(), random.random() * 1.4, random.random() * .18; a.d().line((*a.r(x, z, x, z)[:2], *a.r(x + l, z + l * random.uniform(-.4, .4), 0, 0)[:1], a.r(0, z + l * .2, 0, 0)[3]), fill=shade(C, random.choice((.6, 1.35))), width=S)
a.chips((112, 62, 34), .055, 1, 1.6, 1.3, 22, 1.6); a.wear((110, 58, 30), .4, .02, .7, .12, 1.0); a.wear((66, 70, 66), 1.0, 1.02, .08, .16); a.dirt(.45, .55)
b = Face(FW, shade(C, .96)); b.sunk(.09, .10, .77, 1.02, shade(C, .92), .3, .012); b.sunk(.09, 1.14, .77, 2.18, shade(C, .92), .3, .012)
for x in (.05, .81):
    for k in range(9): b.d().ellipse(b.r(x - .009, .12 + k * .25, x + .009, .138 + k * .25), fill=(70, 78, 72))
b.chips((112, 62, 34), .05, 2, 1.6, 1.4, 22, 1.4); b.dirt(.45, .6); sheet("steel", a, b, strip(shade(C, .8), (60, 60, 56), False), 2)

# ---- shop: an aluminium door with milky film on the glass
random.seed(37); C, G = (92, 80, 66), (150, 156, 140)
a = Face(LW, C); a.sunk(.09, .30, 1.01, 2.20, G, .55, .012); a.sunk(.09, .08, 1.01, .24, shade(C, .8), .4, .01)
a.box(.09, 1.62, 1.01, 2.20, (46, 54, 52)); a.box(.09, 1.60, 1.01, 1.64, (168, 60, 44)); a.box(.09, 1.36, 1.01, 1.39, (168, 60, 44))
for x, z, w, h, c in ((.16, 1.72, .22, .30, (176, 168, 140)), (.44, 1.80, .17, .24, (150, 132, 96)), (.70, 1.70, .24, .34, (134, 150, 152))): a.box(x, z, x + w, z + h, c); a.box(x + .02, z + h * .62, x + w - .02, z + h - .03, shade(c, .6)); [a.box(x + .02, z + .03 + q * .035, x + w - .04, z + .042 + q * .035, shade(c, .7)) for q in range(4)]
a.wear((176, 178, 164), .5, .9, .4, .5, .35); a.dirt(.55, .55)
b = Face(FW, C); b.sunk(.07, .62, .79, 2.20, G, .55, .012); b.sunk(.07, .08, .79, .54, shade(C, .8), .4, .012)
b.box(.07, 1.36, .79, 1.39, (168, 60, 44)); b.box(.07, 1.60, .79, 1.64, (168, 60, 44)); b.dirt(.55, .6); sheet("shop", a, b, strip(C, (50, 44, 38), False), 3)

# ---- work: planks under old green paint
random.seed(53); C, W = (70, 100, 92), (120, 92, 62)
def planks(w, m, n):
    f = Face(w, C)
    for k in range(n):
        x0, x1 = m * k / n, m * (k + 1) / n; f.box(x0, 0, x1, 2.3, shade(C, random.uniform(.84, 1.12))); f.box(x1 - .008, 0, x1, 2.3, (22, 26, 24)); f.box(x0, 0, x0 + .005, 2.3, shade(C, 1.3))
    f.chips(W, .17, w, 5.0, 1.5, 9, .5); f.grain(0, 0, m, 2.3, (40, 34, 26), .45); return f
a = planks(LW, 1.1, 7); a.wear(W, 1.0, 1.02, .09, .20); a.dirt(.5, .4)
b = planks(FW, .86, 5); b.dirt(.5, .5); s = strip(shade(C, .8), (40, 34, 26)); s.chips(W, .14, 3, 6.0, .5, 7, .8); sheet("work", a, b, s, 4)

# ---- what hangs on them, 256 x 128: read from either side
im = Image.new("RGB", (256 * S, 128 * S), (60, 60, 60)); d = ImageDraw.Draw(im)
def sign(x, y, w, h, bg, fg, lines, edge=None):
    d.rectangle((x * S, y * S, (x + w) * S - 1, (y + h) * S - 1), fill=bg)
    if edge: d.rectangle(((x + 2) * S, (y + 2) * S, (x + w - 2) * S, (y + h - 2) * S), outline=edge, width=2 * S)
    for t, ty, size in lines: d.text(((x + w / 2) * S, (y + ty) * S), t, font=ImageFont.truetype(FONT, size * S), fill=fg, anchor="mm")
sign(0, 0, 128, 64, (170, 40, 32), (236, 230, 214), (("방화문", 22, 32), ("항상 닫아 두세요", 48, 14)), (236, 230, 214))
sign(128, 0, 128, 64, (206, 176, 48), (28, 26, 22), (("관계자 외", 20, 22), ("출입 금지", 44, 22)), (28, 26, 22))
sign(0, 64, 64, 64, (52, 84, 140), (232, 230, 220), (("미세요", 32, 18),)); sign(64, 64, 64, 64, (170, 48, 38), (236, 230, 214), (("당기세요", 32, 15),))
sign(128, 64, 128, 64, (214, 206, 182), (40, 36, 32), (("노크", 22, 24), ("하세요", 46, 18)))
f = Face(8, (0, 0, 0)); f.im = im; f.dirt(.45, .35); f.im.resize((256, 128), Image.LANCZOS).save(f"{OUT}/door_signs.png")
