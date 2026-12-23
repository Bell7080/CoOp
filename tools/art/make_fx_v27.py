"""Draws the v0.27 effect textures (our own work, nothing downloaded):
  PowerPuddle.png  a spill of glowing power, alpha at the rim
  TvFrames.png     four TV pictures side by side: snow, snow, a test card, a late show
Usage: python tools/art/make_fx_v27.py [out dir]"""
import math, random, sys
from PIL import Image, ImageDraw, ImageFilter

out = sys.argv[1] if len(sys.argv) > 1 else "Assets/_Game/Art/Fx"
random.seed(27)

# ---- puddle
N = 256
bumps = [(random.uniform(0, 6.283), random.uniform(0.02, 0.09), k) for k in (2, 3, 4, 5, 7, 9)]
def rim(a): return 0.72 + sum(m * math.sin(k * a + p) for p, m, k in bumps)
img = Image.new("RGBA", (N, N))
px = img.load()
for y in range(N):
    for x in range(N):
        u, v = (x + .5) / N * 2 - 1, (y + .5) / N * 2 - 1
        d = math.hypot(u, v) / rim(math.atan2(v, u))
        if d >= 1: px[x, y] = (90, 255, 235, 0); continue
        edge = max(0, 1 - abs(d - 0.93) / 0.07)
        wave = 0.5 + 0.5 * math.sin(9 * d + 3 * math.sin(4 * u) + 2.4 * math.sin(5 * v + 1))
        k = 0.24 + 0.2 * wave + 0.55 * edge
        a = min(1, (1 - d) / 0.05) * (0.62 + 0.38 * edge)
        px[x, y] = (int(40 + 150 * k), int(130 + 125 * min(1, k)), int(140 + 110 * min(1, k)), int(255 * a))
arcs = Image.new("RGBA", (N, N), (150, 255, 245, 0))
dr = ImageDraw.Draw(arcs)
for i in range(9):
    base = a = i * 0.698 + random.uniform(-.2, .2); r = 0.05
    p = (N / 2, N / 2)
    for _ in range(random.randint(4, 10)):
        a = base + random.uniform(-.28, .28); r += random.uniform(.05, .1)
        if r > rim(a) - .08: break
        q = (N / 2 + math.cos(a) * r * N / 2, N / 2 + math.sin(a) * r * N / 2)
        dr.line([p, q], fill=(235, 255, 250, 255), width=2); p = q
img = Image.alpha_composite(img, arcs.filter(ImageFilter.GaussianBlur(2.2)))
img = Image.alpha_composite(img, arcs)
img.save(out + "/PowerPuddle.png")

# ---- TV
w, h = 64, 48
tv = Image.new("RGB", (w * 4, h))
for f in (0, 1):
    for y in range(h):
        row = random.randint(-30, 30)
        for x in range(w):
            v = max(0, min(255, random.randint(20, 235) + row)); tv.putpixel((f * w + x, y), (v, v, min(255, v + 12)))
d = ImageDraw.Draw(tv)
for i, c in enumerate([(210, 210, 210), (205, 200, 40), (40, 200, 205), (50, 190, 60), (195, 50, 190), (195, 45, 40), (45, 50, 190)]):
    d.rectangle([2 * w + i * w // 7, 0, 2 * w + (i + 1) * w // 7, h * 2 // 3], fill=c)
for i in range(8):
    g = i * 36; d.rectangle([2 * w + i * 8, h * 2 // 3, 2 * w + i * 8 + 7, h], fill=(g, g, g))
o = 3 * w
d.rectangle([o, 0, o + w, h], fill=(28, 44, 96))
for i in range(6): d.rectangle([o + i * 11 + 2, 6 + (i * 7) % 9, o + i * 11 + 9, 34], fill=(52, 74, 140))
d.ellipse([o + 24, 10, o + 40, 28], fill=(228, 190, 160)); d.rectangle([o + 23, 9, o + 41, 14], fill=(30, 22, 20))
d.polygon([(o + 14, 40), (o + 24, 27), (o + 40, 27), (o + 50, 40)], fill=(70, 72, 82)); d.polygon([(o + 30, 28), (o + 34, 28), (o + 32, 38)], fill=(200, 40, 40))
d.point([(o + 29, 19), (o + 35, 19)], fill=(20, 20, 20)); d.line([(o + 30, 24), (o + 34, 24)], fill=(120, 40, 40))
d.rectangle([o, 38, o + w, h], fill=(170, 30, 34)); d.rectangle([o + 4, 41, o + 46, 44], fill=(240, 240, 240))
tv.save(out + "/TvFrames.png")


# ---- a burnt patch where a wall leaks (F7)
random.seed(77)
N = 128
rays = [(random.uniform(0, 6.283), random.uniform(.5, .95), random.uniform(.06, .16)) for _ in range(9)]
burn = Image.new("RGBA", (N, N))
for y in range(N):
    for x in range(N):
        u, v = (x + .5) / N * 2 - 1, (y + .5) / N * 2 - 1
        r, a = math.hypot(u, v), math.atan2(v, u)
        reach = .34 + sum(l * .55 * math.exp(-(math.atan2(math.sin(a - p), math.cos(a - p)) / w) ** 2) for p, l, w in rays)
        k = max(0, 1 - r / max(reach, .05))
        n = random.uniform(.8, 1)
        core = max(0, 1 - r / .12)
        c = (int(18 + 60 * core), int(13 + 36 * core), int(10 + 12 * core))
        burn.putpixel((x, y), (*c, int(255 * min(1, k * 2.4) * n * .92)))
burn.save(out + "/WallScorch.png")
