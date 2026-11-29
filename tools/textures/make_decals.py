# Builds the RGBA decal textures in Assets/_Game/Art/Decals from CC0 sources:
# - water leaks: ambientCG Leaking* (Color + Opacity), CC0
# - torn wallpaper: Poly Haven damaged_plaster / brick (CC0) showing through a ragged hole, procedural mask
# - cracks, floor stains, mould, scattered paper: procedural
# usage: python tools/textures/make_decals.py <ambientcg_decal_dir> <polyhaven_texture_dir> <out_dir>
import math, os, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

acg, ph, out = sys.argv[1:4]
os.makedirs(out, exist_ok=True)
S = 512

def save(name, rgba):
    Image.fromarray(np.clip(rgba, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(out, name + ".png"))

def noise(seed, octaves=5, base=4):
    rng = np.random.default_rng(seed)
    acc = np.zeros((S, S)); amp = 1.0; total = 0
    for o in range(octaves):
        n = base * 2 ** o
        grid = rng.random((n + 1, n + 1))
        img = Image.fromarray((grid * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC)
        acc += np.asarray(img, float) / 255 * amp; total += amp; amp *= 0.5
    return acc / total

def radial(cx=0.5, cy=0.5, sx=0.38, sy=0.38):
    y, x = np.mgrid[0:S, 0:S] / S
    return np.sqrt(((x - cx) / sx) ** 2 + ((y - cy) / sy) ** 2)

# --- water leaks (ambientCG) ---
for i, a in enumerate(["Leaking001", "Leaking003", "Leaking004", "Leaking005", "Leaking006", "Leaking008"]):
    d = os.path.join(acg, a)
    col = Image.open(os.path.join(d, f"{a}_1K-PNG_Color.png")).convert("RGB").resize((S, S), Image.LANCZOS)
    op = Image.open(os.path.join(d, f"{a}_1K-PNG_Opacity.png")).convert("L").resize((S, S), Image.LANCZOS)
    c = np.asarray(col, float) * np.array([0.55, 0.5, 0.42])  # dirty brown water marks
    # a streak running down from one point: fade out to the sides and towards the bottom, never a square
    y, x = np.mgrid[0:S, 0:S] / S
    fade = np.exp(-((x - 0.5) / (0.16 + 0.05 * (i % 3))) ** 2) * np.clip(1.0 - y, 0, 1) ** 0.8 * np.clip(y * 12, 0, 1)
    save(f"leak_{i + 1:02d}", np.dstack([c, np.asarray(op, float) * 0.85 * fade]))

# --- torn wallpaper: ragged hole showing old plaster / brick, with a pale curled paper rim ---
backs = ["damaged_plaster", "worn_plaster_wall", "peeling_painted_wall", "brick_wall_09"]
for i in range(12):
    back = backs[i % len(backs)]
    p = os.path.join(ph, back, f"{back}_diff_1k.jpg")
    tex = np.asarray(Image.open(p).convert("RGB").resize((S, S), Image.LANCZOS), float) * 0.75
    shape = i // 4  # 0 round holes, 1 long vertical strips torn down, 2 lopsided peels
    if shape == 0: r = radial(0.5 + random.Random(i).uniform(-0.05, 0.05), 0.5, 0.36 + 0.06 * (i % 3), 0.42 - 0.05 * (i % 2))
    elif shape == 1: r = radial(0.5, 0.5, 0.17 + 0.04 * (i % 2), 0.47)
    else: r = radial(0.42, 0.4, 0.44, 0.3)
    edge = r + (noise(100 + i, 6, 3) - 0.5) * 0.9
    hole = edge < 0.85
    rim = (edge >= 0.85) & (edge < 0.97)
    shadow = (edge >= 0.97) & (edge < 1.05)
    rgba = np.zeros((S, S, 4))
    rgba[hole, :3] = tex[hole]; rgba[hole, 3] = 255
    rgba[rim, :3] = np.array([176, 166, 140]) * (0.8 + 0.2 * noise(200 + i)[rim, None]); rgba[rim, 3] = 255
    rgba[shadow, :3] = np.array([40, 34, 28]); rgba[shadow, 3] = 110
    save(f"torn_{i + 1:02d}", rgba)

# --- cracks: branching dark lines with a soft halo ---
def crack(seed):
    rng = random.Random(seed)
    img = Image.new("L", (S, S), 0); d = ImageDraw.Draw(img)
    def walk(x, y, ang, length, width, depth):
        for _ in range(length):
            nx, ny = x + math.cos(ang) * 6, y + math.sin(ang) * 6
            d.line([(x, y), (nx, ny)], fill=255, width=max(1, int(width)))
            x, y = nx, ny; ang += rng.uniform(-0.45, 0.45); width = max(1, width * 0.985)
            if depth < 3 and rng.random() < 0.07:
                walk(x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.5, 1.1), length // 2, width * 0.7, depth + 1)
            if not (0 < x < S and 0 < y < S): return
    walk(S / 2, S * 0.1, math.pi / 2 + rng.uniform(-0.3, 0.3), 70, 4, 0)
    line = np.asarray(img, float) / 255
    halo = np.asarray(img.filter(ImageFilter.GaussianBlur(5)), float) / 255
    a = np.clip(line * 255 + halo * 90, 0, 255)
    rgb = np.dstack([np.full((S, S), 28.0), np.full((S, S), 24.0), np.full((S, S), 20.0)])
    return np.dstack([rgb, a])
for i in range(4): save(f"crack_{i + 1:02d}", crack(i * 7 + 3))

def impact(seed):
    # a spider-web crack from a hit: rays out of a centre with rings between them
    rng = random.Random(seed)
    img = Image.new("L", (S, S), 0); d = ImageDraw.Draw(img)
    cx, cy = S / 2 + rng.uniform(-20, 20), S / 2 + rng.uniform(-20, 20)
    rays = [rng.uniform(0, math.tau) for _ in range(rng.randint(7, 11))]
    for a in rays:
        x, y = cx, cy; ang = a; length = rng.uniform(150, 240)
        for _ in range(int(length / 6)):
            nx, ny = x + math.cos(ang) * 6, y + math.sin(ang) * 6
            d.line([(x, y), (nx, ny)], fill=255, width=2); x, y = nx, ny; ang += rng.uniform(-0.2, 0.2)
    for ring in (40, 80, 130):
        pts = sorted(rays)
        for k in range(len(pts)):
            if rng.random() < 0.65:
                a0, a1 = pts[k], pts[(k + 1) % len(pts)]
                rr = ring * rng.uniform(0.85, 1.15)
                d.line([(cx + math.cos(a0) * rr, cy + math.sin(a0) * rr), (cx + math.cos(a1) * rr, cy + math.sin(a1) * rr)], fill=255, width=2)
    d.ellipse([cx - 14, cy - 14, cx + 14, cy + 14], fill=255)
    line = np.asarray(img, float) / 255
    halo = np.asarray(img.filter(ImageFilter.GaussianBlur(6)), float) / 255
    return np.dstack([np.full((S, S), 28.0), np.full((S, S), 24.0), np.full((S, S), 20.0), np.clip(line * 255 + halo * 110, 0, 255)])

def hairline(seed):
    # one long thin crack across, nearly straight, with short side splits
    rng = random.Random(seed)
    img = Image.new("L", (S, S), 0); d = ImageDraw.Draw(img)
    x, y = 10, S / 2 + rng.uniform(-60, 60); ang = rng.uniform(-0.25, 0.25)
    while x < S - 10:
        nx, ny = x + math.cos(ang) * 5, y + math.sin(ang) * 5
        d.line([(x, y), (nx, ny)], fill=255, width=2); x, y = nx, ny; ang += rng.uniform(-0.3, 0.3); ang *= 0.85
        if rng.random() < 0.05:
            bx, by, ba = x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.6, 1.2)
            for _ in range(rng.randint(4, 10)):
                nbx, nby = bx + math.cos(ba) * 5, by + math.sin(ba) * 5
                d.line([(bx, by), (nbx, nby)], fill=200, width=1); bx, by = nbx, nby; ba += rng.uniform(-0.4, 0.4)
    line = np.asarray(img, float) / 255
    halo = np.asarray(img.filter(ImageFilter.GaussianBlur(3)), float) / 255
    return np.dstack([np.full((S, S), 28.0), np.full((S, S), 24.0), np.full((S, S), 20.0), np.clip(line * 255 + halo * 70, 0, 255)])

for i in range(3): save(f"crack_{i + 5:02d}", impact(50 + i))
for i in range(3): save(f"crack_{i + 8:02d}", hairline(80 + i))

# --- scorch marks: soot fanning up from a burnt point (old wiring, the creatures' sparks) ---
for i in range(4):
    y, x = np.mgrid[0:S, 0:S] / S
    n = noise(800 + i, 6, 4)
    cx = 0.5 + random.Random(i).uniform(-0.05, 0.05)
    # a plume: narrow at the bottom (the burnt socket), spreading upwards
    width = 0.08 + (1.0 - y) * 0.35
    plume = np.exp(-((x - cx) / width) ** 2) * np.clip((0.92 - y) * 1.6, 0, 1) * np.clip(y * 1.4, 0, 1)
    core = np.exp(-(((x - cx) / 0.06) ** 2 + ((y - 0.82) / 0.06) ** 2))
    a = np.clip(plume * (0.55 + 0.6 * n) + core, 0, 1)
    rgb = np.dstack([np.full((S, S), 18.0), np.full((S, S), 16.0), np.full((S, S), 14.0)])
    save(f"scorch_{i + 1:02d}", np.dstack([rgb, a * 235]))

# --- claw scratches: three or four parallel gouges with pale scraped edges ---
for i in range(4):
    rng = random.Random(900 + i)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    claws = rng.randint(3, 4); ang = rng.uniform(-0.6, 0.6) + math.pi / 2; gap = rng.uniform(30, 42)
    for c in range(claws):
        ox = S / 2 + (c - (claws - 1) / 2) * gap
        x0, y0 = ox - math.cos(ang) * 200, S / 2 - math.sin(ang) * 200
        pts = []
        for k in range(40):
            t = k / 39
            pts.append((x0 + math.cos(ang) * 400 * t + math.sin(t * 6 + c) * 4, y0 + math.sin(ang) * 400 * t))
        for k in range(len(pts) - 1):
            w = max(1, int(7 * math.sin(math.pi * k / (len(pts) - 1))))
            d.line([pts[k], pts[k + 1]], fill=(26, 22, 18, 255), width=w)
            d.line([(pts[k][0] + w, pts[k][1]), (pts[k + 1][0] + w, pts[k + 1][1])], fill=(205, 195, 175, 150), width=max(1, w // 2))
    save(f"scratch_{i + 1:02d}", np.asarray(img, float))

# --- splatters and drips: something dark thrown at the wall, running down ---
for i in range(4):
    rng = random.Random(1000 + i)
    img = Image.new("L", (S, S), 0); d = ImageDraw.Draw(img)
    cx, cy = S / 2, S * 0.35
    d.ellipse([cx - 60, cy - 45, cx + 60, cy + 45], fill=255)
    for _ in range(40):
        a = rng.uniform(0, math.tau); r = rng.uniform(50, 200); s2 = rng.uniform(3, 14)
        d.ellipse([cx + math.cos(a) * r - s2, cy + math.sin(a) * r * 0.8 - s2, cx + math.cos(a) * r + s2, cy + math.sin(a) * r * 0.8 + s2], fill=255)
    for _ in range(rng.randint(3, 6)):
        dx = cx + rng.uniform(-50, 50); length = rng.uniform(80, 260); w = rng.uniform(5, 10)
        d.line([(dx, cy), (dx, cy + length)], fill=255, width=int(w)); d.ellipse([dx - w, cy + length - w, dx + w, cy + length + w], fill=255)
    m = np.asarray(img.filter(ImageFilter.GaussianBlur(1.5)), float) / 255
    tint = [np.array([45, 12, 10]), np.array([30, 26, 20]), np.array([40, 30, 15]), np.array([35, 35, 30])][i]
    save(f"splatter_{i + 1:02d}", np.dstack([tint * np.ones((S, S, 3)), m * 240]))

# --- muddy footprint trails for floors ---
for i in range(2):
    rng = random.Random(1100 + i)
    img = Image.new("L", (S, S), 0); d = ImageDraw.Draw(img)
    for k in range(6):
        side = -1 if k % 2 else 1
        x, y = S / 2 + side * 28, S - 60 - k * 80
        d.ellipse([x - 18, y - 32, x + 18, y + 22], fill=200); d.ellipse([x - 14, y + 30, x + 14, y + 52], fill=200)
    m = np.asarray(img.filter(ImageFilter.GaussianBlur(2)), float) / 255 * (0.5 + 0.5 * noise(1200 + i))
    save(f"footprints_{i + 1:02d}", np.dstack([np.array([42, 32, 22]) * np.ones((S, S, 3)), m * 230]))

# --- floor stains: dark blotches, oil and dried liquid ---
for i in range(8):
    n = noise(300 + i, 6, 3)
    # round blotches, then long puddle-shaped ones
    r = radial(0.5, 0.5, 0.42, 0.34 + 0.06 * (i % 4)) if i < 4 else radial(0.5, 0.5, 0.25 + 0.1 * (i % 2), 0.45)
    a = np.clip((1.0 - r + (n - 0.5) * 0.8) * 2.2, 0, 1) * (0.55 + 0.35 * n)
    tint = [np.array([40, 30, 22]), np.array([28, 26, 24]), np.array([60, 40, 22]), np.array([45, 20, 16])][i % 4]
    rgb = tint * (0.7 + 0.6 * n[..., None])
    save(f"stain_{i + 1:02d}", np.dstack([rgb, a * 230]))

# --- mould / damp patches for ceilings and wall corners ---
for i in range(5):
    n = noise(400 + i, 6, 4); spots = noise(500 + i, 3, 24)
    r = radial(0.5, 0.5, 0.45, 0.4)
    a = np.clip((1.0 - r + (n - 0.5) * 0.9) * 1.8, 0, 1) * np.clip(spots * 1.6 - 0.2, 0, 1)
    rgb = np.array([38, 46, 30]) * (0.6 + 0.8 * n[..., None])
    save(f"mould_{i + 1:02d}", np.dstack([rgb, a * 235]))

# --- scattered paper sheets for floors (R.E.P.O.'s paper litter) ---
for i in range(3):
    rng = random.Random(600 + i)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    for k in range(rng.randint(4, 7)):
        sheet = Image.new("RGBA", (110, 150), (222, 218, 205, 255)); sd = ImageDraw.Draw(sheet)
        for ly in range(18, 140, 11): sd.line([(10, ly), (100 - rng.randint(0, 30), ly)], fill=(120, 120, 130, 255), width=2)
        sd.rectangle([0, 0, 109, 149], outline=(170, 165, 150, 255), width=2)
        sheet = sheet.rotate(rng.uniform(0, 360), expand=True, resample=Image.BICUBIC)
        img.alpha_composite(sheet, (rng.randint(20, S - sheet.width - 20), rng.randint(20, S - sheet.height - 20)))
    a = np.asarray(img, float)
    a[..., :3] *= (0.8 + 0.2 * noise(700 + i)[..., None])
    save(f"paper_{i + 1:02d}", a)
print("decals written to", out)
