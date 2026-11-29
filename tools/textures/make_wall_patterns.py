# Procedural wall textures with no good CC0 photo source, built on Poly Haven plaster/wood (CC0):
#   shoji      - washi paper panels in a wooden lattice, one repeat = 0.9 m wide x 0.9 m (3 x 3 panes)
#   stripe_wallpaper - vertical two-tone striped wallpaper with a faint damask, aged
# Writes albedo / normal / mask / ao at 1024 px into <surfaces_dir>/<name>/.
# usage: python make_wall_patterns.py <surfaces_dir> <polyhaven_texture_cache>
import os, sys
import numpy as np
from PIL import Image, ImageFilter

surf, cache = sys.argv[1], sys.argv[2]
S = 1024
rng = np.random.default_rng(11)
def load(name, key="Diffuse", mode="RGB"):
    p = os.path.join(cache, name, f"{name}_{key}_1k.jpg" if key == "Diffuse" else f"{name}_{key}_1k.png")
    return np.asarray(Image.open(p).convert(mode).resize((S, S), Image.LANCZOS), float) / 255
def blur_noise(scale, sigma):
    n = rng.random((S // scale, S // scale))
    return np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC).filter(ImageFilter.GaussianBlur(sigma)), float) / 255
def write(name, albedo, height, rough, ao):
    out = os.path.join(surf, name); os.makedirs(out, exist_ok=True)
    Image.fromarray((np.clip(albedo, 0, 1) * 255).astype(np.uint8)).save(os.path.join(out, f"{name}_albedo.png"))
    h = height * 5.0
    dx = np.roll(h, -1, 1) - np.roll(h, 1, 1); dy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
    n = np.dstack([-dx, dy, np.ones_like(h) * 2]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).save(os.path.join(out, f"{name}_normal.png"))
    m = np.zeros((S, S, 4), np.uint8); m[..., 3] = ((1 - rough) * 255).astype(np.uint8)
    Image.fromarray(m, "RGBA").save(os.path.join(out, f"{name}_mask.png"))
    Image.fromarray((np.clip(ao, 0, 1) * 255).astype(np.uint8), "L").save(os.path.join(out, f"{name}_ao.png"))

y, x = np.mgrid[0:S, 0:S]
# --- shoji ---
wood = load("japanese_cedar_planks")
paper = 0.86 + blur_noise(32, 3) * 0.06 + (rng.random((S, S)) - 0.5) * 0.04
cell = S // 3; bar = 26
gx = np.minimum(x % cell, cell - x % cell); gy = np.minimum(y % cell, cell - y % cell)
lattice = (gx < bar // 2) | (gy < bar // 2)
albedo = np.dstack([paper * 0.98, paper * 0.95, paper * 0.86])
albedo[lattice] = wood[lattice] * np.array([0.9, 0.8, 0.7])
# old paper: yellowed near the bottom of each pane, a few tears darkened
albedo[~lattice] *= (1 - (y[~lattice] % cell) / cell * 0.08)[:, None]
height = np.where(lattice, 1.0, 0.2)
ao = np.where(lattice, 1.0, 1 - np.exp(-np.minimum(gx, gy) / 10.0) * 0.35)
write("shoji", albedo, height, np.where(lattice, 0.55, 0.85), ao)

# --- striped wallpaper ---
base = load("plastered_wall_03")
stripe_w = S // 8
band = (x // stripe_w) % 2 == 0
pin = (x % stripe_w < 4)
damask = (np.sin(x / 9.0) * np.sin(y / 14.0) > 0.55) & ~band
c1, c2 = np.array([0.72, 0.62, 0.48]), np.array([0.6, 0.5, 0.38])
col = np.where(band[..., None], c1, c2)
col = np.where(damask[..., None], col * 0.93, col)
col = np.where(pin[..., None], col * 0.8, col)
age = 1 - blur_noise(8, 30) * 0.18 - np.clip((y / S - 0.75) * 0.6, 0, 1)[..., None] * 0  # keep even, aged in mottles
albedo = col * (0.85 + base * 0.3) * age[..., None] if age.ndim == 2 else col * (0.85 + base * 0.3)
seam = (x % (S // 2) < 2)
albedo[seam] *= 0.85
height = 0.5 + damask * 0.1 - seam * 0.3
write("stripe_wallpaper", albedo, height, np.full((S, S), 0.8), 1 - seam * 0.3)
print("shoji and stripe_wallpaper written")
