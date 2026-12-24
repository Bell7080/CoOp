"""Draws the TV walker's screen (our own work, nothing downloaded): TvFace.png, 8 x 4 pictures of 128 px.
  row 1  0-3 dark snow, 4-7 a blurred face coming up out of the snow
  row 2  8-11 the face close up, mouth open; 12 white flash, 13 line, 14 dot, 15 off
  row 3  16-19 cracked colour bars; 20-22 one eye looking about, 23 the lid shut
Usage: python tools/art/make_tv_face.py [out dir]"""
import sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

out = sys.argv[1] if len(sys.argv) > 1 else "Assets/_Game/Art/Fx"
N = 128
rng = np.random.default_rng(1224)
sheet = Image.new("RGB", (N * 8, N * 4))

def noise(low, high, coarse=2):
    n = rng.integers(0, 256, (N // coarse, N // coarse), dtype=np.uint8)
    a = np.asarray(Image.fromarray(n).resize((N, N), Image.NEAREST)).astype(np.float32) / 255
    return low + (high - low) * a ** 2

def finish(grey, tint=(0.86, 0.95, 1.0), roll=None, snow=(0, 0.1)):
    """scan lines, a rolling bar, torn rows, dark corners"""
    g = np.asarray(grey, dtype=np.float32) / 255 if isinstance(grey, Image.Image) else grey.copy()
    g = g + noise(*snow)
    for _ in range(4):                      # rows that slip sideways
        y, h, s = rng.integers(0, N - 8), rng.integers(2, 7), rng.integers(-14, 15)
        g[y:y + h] = np.roll(g[y:y + h], s, axis=1)
    if roll is not None:
        y = np.arange(N); d = np.abs((y - roll + N / 2) % N - N / 2)
        g *= (1 + 0.5 * np.exp(-(d / 9.0) ** 2))[:, None]
    g[1::4] *= 0.62; g[0::4] *= 0.82
    u = np.linspace(-1, 1, N); r = u[None] ** 4 + u[:, None] ** 4
    g *= np.clip(1.12 - 0.55 * r, 0, 1)
    rgb = np.clip(g[..., None] * np.array(tint), 0, 1)
    return Image.fromarray((rgb * 255).astype(np.uint8))

def put(i, im): sheet.paste(im, (i % 8 * N, i // 8 * N))

def face(scale, mouth, dx=0, dy=0, tilt=0, blur=2.2, stare=0):
    """a pale face without quite enough detail: brow and cheek shadows, black sockets, a mouth"""
    S = 4; W = N * S; c = W / 2
    im = Image.new("L", (W, W), 8); d = ImageDraw.Draw(im)
    def el(x, y, rx, ry, v): d.ellipse([c + (x - rx) * scale * S, c + (y - ry) * scale * S, c + (x + rx) * scale * S, c + (y + ry) * scale * S], fill=v)
    el(0, 2, 39, 52, 120); el(0, -8, 34, 38, 178); el(0, 26, 25, 27, 160)         # skull, forehead, jaw
    im = im.filter(ImageFilter.GaussianBlur(9 * S)); d = ImageDraw.Draw(im)
    lit = Image.new("L", (W, W), 0); dl = ImageDraw.Draw(lit)
    for x, y, rx, ry, v in ((0, -26, 23, 10, 80), (-19, 9, 9, 7, 80), (19, 9, 9, 7, 80), (0, 4, 4, 13, 95), (0, 43, 11, 6, 60)):
        dl.ellipse([c + (x - rx) * scale * S, c + (y - ry) * scale * S, c + (x + rx) * scale * S, c + (y + ry) * scale * S], fill=v)
    im = ImageChops.add(im, lit.filter(ImageFilter.GaussianBlur(5 * S * scale))); 
    dark = Image.new("L", (W, W), 255); dd = ImageDraw.Draw(dark)
    def hole(x, y, rx, ry, v=0): dd.ellipse([c + (x - rx) * scale * S, c + (y - ry) * scale * S, c + (x + rx) * scale * S, c + (y + ry) * scale * S], fill=v)
    hole(-17, -9, 11, 9); hole(17, -9, 11, 9.6)                                  # sockets
    hole(-5, 17, 3, 2, 60); hole(5, 17, 3, 2, 60)
    hole(0, 31 + mouth * 1, 13 - mouth * 1, 2.4 + mouth * 17)                     # mouth
    hole(-31, 22, 5, 22, 120); hole(31, 22, 5, 22, 120)                           # hollow cheeks
    im = ImageChops.multiply(im, dark.filter(ImageFilter.GaussianBlur(2.6 * S * scale)))
    d = ImageDraw.Draw(im)
    for x in (-17, 17):                                                          # two points looking at you
        r = 1.5 + stare
        d.ellipse([c + (x + dx * .06 - r) * scale * S, c + (-9 - r) * scale * S, c + (x + dx * .06 + r) * scale * S, c + (-9 + r) * scale * S], fill=250)
    im = im.rotate(tilt, Image.BICUBIC, translate=(dx * S, dy * S)).resize((N, N), Image.LANCZOS).filter(ImageFilter.GaussianBlur(blur))
    return np.asarray(im, dtype=np.float32) / 255

for i in range(4):
    put(i, finish(noise(0.02, 0.42), roll=20 + i * 31))
for i, (m, dx, tilt) in enumerate(((0.0, 0, 0), (0.08, 3, 3), (0.22, -2, -4), (0.0, 1, 1))):
    f = face(1.0, m, dx, 0, tilt, 2.0)
    put(4 + i, finish(f * 1.0 + noise(0, 0.22), roll=100 - i * 26))
for i, (m, dx, dy, tilt) in enumerate(((0.7, 0, -9, 0), (0.95, 4, -10, 6), (0.85, -5, -9, -7), (1.05, 0, -13, 2))):
    f = face(1.3, m, dx, dy, tilt, 1.0, 1.2)
    put(8 + i, finish(np.clip(f * 0.98 - 0.03, 0, 1) + noise(0, 0.12), (1.0, 0.93, 0.86), roll=30 + i * 29))
u = np.linspace(-1, 1, N); uu, vv = np.meshgrid(u, u)
put(12, Image.fromarray((np.clip(1.25 - 0.3 * (uu ** 4 + vv ** 4), 0, 1)[..., None] * np.array([255, 255, 255])).astype(np.uint8)))
tint = np.array([215, 235, 255])
glow = lambda d, a, b: np.clip(np.exp(-(d / a) ** 2) + 0.35 * np.exp(-(d / b) ** 2), 0, 1)
put(13, Image.fromarray((glow(np.abs(vv), 0.022, 0.14)[..., None] * np.clip(1.25 - uu ** 6, 0, 1)[..., None] * 0.8 * tint).clip(0, 255).astype(np.uint8)))
put(14, Image.fromarray((glow(np.hypot(uu, vv), 0.045, 0.16)[..., None] * tint).astype(np.uint8)))
put(15, Image.new("RGB", (N, N), (5, 6, 7)))

# stunned: colour bars behind cracked glass
bars = [(196, 196, 190), (190, 186, 24), (24, 184, 184), (22, 170, 30), (180, 26, 170), (186, 26, 22), (24, 30, 172)]
rows = [(24, 30, 172), (14, 14, 14), (180, 26, 170), (14, 14, 14), (24, 184, 184), (14, 14, 14), (196, 196, 190)]
hit = (78, 50)
cracks = []
for k in range(11):
    a = k * 0.571 + rng.uniform(-.2, .2); x, y = hit; line = [hit]
    while -5 < x < N + 5 and -5 < y < N + 5:
        a += rng.uniform(-.28, .28); s = rng.uniform(6, 13); x += np.cos(a) * s; y += np.sin(a) * s; line.append((x, y))
    cracks.append(line)
for i in range(4):
    im = Image.new("RGB", (N, N)); d = ImageDraw.Draw(im)
    for k in range(7):
        x0, x1 = k * N / 7, (k + 1) * N / 7
        d.rectangle([x0, 0, x1, N * .68], fill=bars[k]); d.rectangle([x0, N * .68, x1, N * .77], fill=rows[k])
        d.rectangle([x0, N * .77, x1, N], fill=(int(28 + 30 * (k % 3)),) * 3)
    a = np.asarray(im).astype(np.float32)
    for _ in range(3 + i * 2):
        y, h, s = rng.integers(0, N - 12), rng.integers(3, 14), rng.integers(-40, 41); a[y:y + h] = np.roll(a[y:y + h], s, axis=1)
    if i == 2: a = np.roll(a, 47, axis=0)
    a = a * (0.75 + noise(0, 0.4))[..., None]; a[1::4] *= 0.65
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    for line in cracks:
        d.line([(x + 1, y + 1) for x, y in line], fill=(6, 6, 8), width=3); d.line(line, fill=(214, 224, 232), width=1)
    d.polygon([(70, 44), (80, 40), (88, 47), (84, 58), (73, 57)], fill=(4, 4, 6))
    put(16 + i, im)

# one eye, close to the glass
for i, (look, open_) in enumerate(((0, 1.0), (-15, .92), (14, .92), (0, .05))):
    S = 4; W = N * S; im = Image.new("L", (W, W), 96); d = ImageDraw.Draw(im)
    for y in range(0, W, 26): d.line([(0, y), (W, y + rng.integers(-30, 30))], fill=int(rng.integers(76, 112)), width=9)
    im = im.filter(ImageFilter.GaussianBlur(14)); lid = Image.new("L", (W, W), 0); dl = ImageDraw.Draw(lid)
    c = W / 2; w = 52 * S; h = 36 * S * open_ + 2
    xs = np.linspace(-1, 1, 60)
    dl.polygon([(c + x * w, c - h * (1 - x * x) ** .8) for x in xs] + [(c + x * w, c + h * .8 * (1 - x * x) ** .8) for x in xs[::-1]], fill=255)
    ball = Image.new("L", (W, W), 214); db = ImageDraw.Draw(ball)
    for k in range(26):                                                          # veins
        a = rng.uniform(0, 6.28); r = 50 * S; x, y = c + np.cos(a) * r, c + np.sin(a) * r * .7
        for _ in range(5):
            nx, ny = x + (c - x) * .17 + rng.uniform(-9, 9), y + (c - y) * .17 + rng.uniform(-9, 9); db.line([(x, y), (nx, ny)], fill=128, width=4); x, y = nx, ny
    ex = c + look * S
    db.ellipse([ex - 21 * S, c - 21 * S, ex + 21 * S, c + 21 * S], fill=58)
    for a in np.linspace(0, 6.28, 40): db.line([(ex + np.cos(a) * 9 * S, c + np.sin(a) * 9 * S), (ex + np.cos(a) * 20 * S, c + np.sin(a) * 20 * S)], fill=int(rng.integers(80, 150)), width=5)
    db.ellipse([ex - 8 * S, c - 8 * S, ex + 8 * S, c + 8 * S], fill=0); db.ellipse([ex - 9 * S, c - 13 * S, ex - 3 * S, c - 7 * S], fill=255)
    shade = lid.filter(ImageFilter.GaussianBlur(20))
    im = ImageChops.multiply(im, ImageChops.invert(shade).point(lambda v: 60 + v * 195 // 255))
    im.paste(ImageChops.multiply(ball, shade.point(lambda v: min(255, v * 5 // 4))), mask=lid)
    g = np.asarray(im.resize((N, N), Image.LANCZOS), dtype=np.float32) / 255
    put(20 + i, finish(g, (1.0, 0.95, 0.9), roll=20 + 30 * i, snow=(0, 0.12)))
sheet.save(f"{out}/TvFace.png")
print("TvFace", sheet.size)
