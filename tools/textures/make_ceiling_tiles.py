# Suspended office ceiling: 600 mm mineral-fibre tiles in a white T-bar grid, one repeat = 1.2 m (2 x 2 tiles).
# Writes albedo / normal / mask / ao (1024 px) to <out_dir>/ceiling_tiles/.  usage: python make_ceiling_tiles.py <surfaces_dir>
import os, sys
import numpy as np
from PIL import Image, ImageFilter

out = os.path.join(sys.argv[1], "ceiling_tiles"); os.makedirs(out, exist_ok=True)
S = 1024; rng = np.random.default_rng(7)
def blur_noise(scale, sigma):
    n = rng.random((S // scale, S // scale))
    return np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC).filter(ImageFilter.GaussianBlur(sigma)), float) / 255
speck = (rng.random((S, S)) < 0.06) * rng.random((S, S)) * 0.25          # pin-hole fissures of the fibre board
mottle = blur_noise(16, 6) * 0.08 + blur_noise(4, 20) * 0.06
y, x = np.mgrid[0:S, 0:S]
cell = S // 2; bar = 12                                                    # 600 mm tile, ~14 mm T-bar
gx = np.minimum(x % cell, cell - x % cell); gy = np.minimum(y % cell, cell - y % cell)
grid = (gx < bar // 2) | (gy < bar // 2)
edge = ((gx < bar // 2 + 6) | (gy < bar // 2 + 6)) & ~grid               # the bevelled tile edge, slightly darker
height = np.where(grid, 1.0, np.where(edge, 0.55, 0.8 - speck * 0.6))
base = 0.84 - mottle - speck
albedo = np.dstack([base, base * 0.99, base * 0.95])
albedo[grid] = [0.9, 0.9, 0.88]
albedo[edge] *= 0.86
# a few old water rings across tiles
for _ in range(3):
    cx, cy, r = rng.integers(0, S, 2).tolist() + [rng.integers(60, 160)]
    d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2)
    ring = np.exp(-((d - r) / 6) ** 2) * 0.25 + (d < r) * 0.06
    albedo *= (1 - ring[..., None] * np.array([0.3, 0.45, 0.7]))
Image.fromarray((np.clip(albedo, 0, 1) * 255).astype(np.uint8)).save(os.path.join(out, "ceiling_tiles_albedo.png"))
# normal from height
h = height * 6.0
dx = np.roll(h, -1, 1) - np.roll(h, 1, 1); dy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
n = np.dstack([-dx, dy, np.ones_like(h) * 2]); n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).save(os.path.join(out, "ceiling_tiles_normal.png"))
mask = np.zeros((S, S, 4), np.uint8); mask[..., 3] = np.where(grid, 120, 25).astype(np.uint8)
Image.fromarray(mask, "RGBA").save(os.path.join(out, "ceiling_tiles_mask.png"))
ao = np.where(edge, 0.7, 1.0) * (1 - speck * 0.5)
Image.fromarray((ao * 255).astype(np.uint8), "L").save(os.path.join(out, "ceiling_tiles_ao.png"))
print("ceiling tiles written")
