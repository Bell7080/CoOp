# The wood tiles and the Korean mother-of-pearl doors of the walk-in wardrobes (make_wardrobes.py reads them).
# usage: python wardrobe_textures.py <folder with the CC0 Poly Haven jpgs> <out dir>
import math, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance, ImageChops

src, out = sys.argv[1], sys.argv[2]


def wood(file, name, tint, bright, contrast=1.0):
    im = Image.open(f"{src}/{file}.jpg").convert("RGB").rotate(90)  # grain upright
    im = ImageEnhance.Contrast(ImageEnhance.Brightness(im).enhance(bright)).enhance(contrast)
    im = ImageChops.multiply(im, Image.new("RGB", im.size, tint)).resize((128, 128), Image.LANCZOS)
    im.save(f"{out}/wardrobe_{name}_wood.png")
    return im


wood("lacquered_cherry_wood", "us", (255, 226, 196), 2.3, 1.15)
wood("smoked_walnut_veneer", "jp", (150, 112, 84), 0.95, 1.1)
wood("dark_wood", "cn", (235, 205, 190), 0.95)
lacquer = wood("lacquered_cherry_wood", "kr", (255, 190, 175), 1.25)

# ---- najeon: black lacquer with shell inlay, one picture over both doors (0.67 x 1.93 m each)
random.seed(7)
W, H = 134 * 8, 193 * 8
bg = lacquer.resize((W, H)).point(lambda v: int(v * 0.62))
mask = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(mask)


def poly(points, v=255): d.polygon(points, fill=v)


def crane(x, y, s, flip=1):
    p = lambda a, b: (x + a * s * flip, y + b * s)
    poly([p(-10, 0), p(0, -4), p(12, -2), p(16, 2), p(4, 5)])                              # body
    d.line([p(14, -1), p(22, -8), p(28, -9)], fill=255, width=int(2.2 * s))               # neck
    d.line([p(28, -9), p(35, -8)], fill=255, width=max(2, int(0.9 * s)))                  # beak
    for k in range(6):                                                                    # wings, feather by feather
        poly([p(2 + k, -2), p(-12 + k * 5, -30 + k * 2), p(-7 + k * 5, -28 + k * 2)])
        poly([p(0 + k, 3), p(-16 + k * 4, 22 - k), p(-11 + k * 4, 23 - k)])
    for k in (-1, 1): d.line([p(-10, 1), p(-27, 3 + k * 2)], fill=255, width=max(2, int(0.9 * s)))


def cloud(x, y, s):
    for k, r in ((-2, 6), (-0.9, 9), (0.4, 8), (1.5, 5)):
        for q in (1.0, 0.55): d.arc([x + (k * 10 - r * q) * s, y - r * q * s, x + (k * 10 + r * q) * s, y + r * q * s], 150, 400, fill=255, width=int(1.6 * s))
    d.line([x - 34 * s, y + 7 * s, x + 30 * s, y + 7 * s], fill=255, width=int(1.6 * s))


def pine(x, y, h, lean):
    pts = [(x, y)]
    for k in range(1, 8): pts.append((x + lean * k / 7 + math.sin(k * 1.7) * h * 0.05, y - h * k / 7))
    for a, b, w in zip(pts, pts[1:], range(8, 1, -1)): d.line([a, b], fill=255, width=w * 4)
    for k, (px, py) in enumerate(pts[2:]):
        for side in (-1, 1):
            cx, cy, r = px + side * (h * 0.24 - k * h * 0.025), py - h * 0.02 * side, h * 0.105
            d.line([(px, py), (cx, cy)], fill=255, width=10)
            for a in range(180, 361, 12): d.line([(cx, cy), (cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * r * 0.75)], fill=255, width=5)


def hill(x, y, w, h):
    for q in (1.0, 0.72, 0.44): d.arc([x - w * q, y - h * q, x + w * q, y + h * q], 180, 360, fill=255, width=9)


def peony(x, y, r):
    for k in range(8):
        a = k * math.pi / 4
        d.ellipse([x + math.cos(a) * r * 0.6 - r * 0.42, y + math.sin(a) * r * 0.6 - r * 0.42, x + math.cos(a) * r * 0.6 + r * 0.42, y + math.sin(a) * r * 0.6 + r * 0.42], fill=235, outline=0, width=5)
    d.ellipse([x - r * 0.3, y - r * 0.3, x + r * 0.3, y + r * 0.3], fill=255, outline=0, width=5)
    for a in (0.6, 2.5, 4.4):
        lx, ly = x + math.cos(a) * r * 1.5, y + math.sin(a) * r * 1.5
        poly([(x + math.cos(a) * r, y + math.sin(a) * r), (lx + math.sin(a) * r * 0.25, ly - math.cos(a) * r * 0.25), (x + math.cos(a) * r * 2.0, y + math.sin(a) * r * 2.0), (lx - math.sin(a) * r * 0.25, ly + math.cos(a) * r * 0.25)])


top, mid = int(H * 0.09), int(H * 0.70)
for x, s, f in ((W * 0.27, 5.4, 1), (W * 0.73, 4.6, -1), (W * 0.24, 3.4, 1)): crane(x, {5.4: H * .25, 4.6: H * .34, 3.4: H * .44}[s], s, f)
for x, y, s in ((.14, .15, 3), (.68, .15, 3.6), (.88, .25, 2.4), (.16, .36, 2.4), (.62, .46, 2.6)): cloud(W * x, H * y, s)
pine(W * .86, mid - 20, H * .22, -W * .1); pine(W * .12, mid - 20, H * .17, W * .07)
for x, w, h in ((.28, .12, .07), (.20, .07, .045), (.70, .13, .08)): hill(W * x, mid - 14, W * w, H * h)
for x, y, r in ((.25, .835, 52), (.75, .835, 52), (.12, .80, 30), (.88, .80, 30), (.38, .87, 30), (.62, .87, 30)): peony(W * x, H * y, r)
for leaf in (0, 1):                                                                        # frames and the lattice border
    x0, x1 = leaf * W // 2, (leaf + 1) * W // 2
    for a, b in ((40, 8), (84, 6)): d.rectangle([x0 + a, a, x1 - a, H - a], outline=255, width=b)
    d.rectangle([x0 + 84, mid, x1 - 84, mid + 46], outline=255, width=6)
    for k in range(x0 + 100, x1 - 100, 40): d.line([(k, mid + 40), (k + 20, mid + 6), (k + 40, mid + 40)], fill=255, width=5)
    for k in range(60, H - 60, 44):
        for x in (x0 + 64, x1 - 64): d.polygon([(x, k), (x + 11, k + 16), (x, k + 32), (x - 11, k + 16)], fill=235)
    for k in range(x0 + 100, x1 - 100, 44):
        for y in (64, H - 64): d.polygon([(k, y), (k + 16, y - 11), (k + 32, y), (k + 16, y + 11)], fill=235)
# shell: shifts between milky white, green, pink and blue from splinter to splinter; some have fallen out
shell = Image.new("RGB", (W // 14 + 1, H // 14 + 1))
tones = [(206, 214, 200), (170, 205, 190), (214, 186, 196), (166, 186, 208), (222, 216, 190), (150, 178, 170)]
shell.putdata([tuple(int(c * random.uniform(0.62, 0.95)) for c in random.choice(tones)) for _ in range(shell.width * shell.height)])
shell = shell.resize((W, H), Image.BICUBIC)
lost = Image.new("L", (W // 24 + 1, H // 24 + 1))
lost.putdata([0 if random.random() < 0.07 else 255 for _ in range(lost.width * lost.height)])
mask = ImageChops.multiply(mask, lost.resize((W, H), Image.NEAREST))
art = Image.composite(shell, bg, mask).resize((256, 256), Image.LANCZOS)
ImageEnhance.Sharpness(art).enhance(1.6).save(f"{out}/wardrobe_kr_door.png")
