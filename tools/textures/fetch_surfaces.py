# Fetches Poly Haven (CC0) PBR maps for every folder in Assets/_Game/Art/Surfaces and writes, at 1024 px:
#   <name>_albedo.png, <name>_normal.png (OpenGL), <name>_mask.png (URP Lit metallic/smoothness: A = 1 - roughness),
#   <name>_ao.png. Originals are cached in the GameAssets folder outside the repository.
# usage: python tools/textures/fetch_surfaces.py <surfaces_dir> <cache_dir> [extra names...]
import json, os, sys, urllib.request
import numpy as np
from PIL import Image

surfaces, cache = sys.argv[1], sys.argv[2]
extra = sys.argv[3:]
UA = {"User-Agent": "CoOpAssetFetch/1.0"}
def get(u): return urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=90).read()
names = sorted(set([d for d in os.listdir(surfaces) if os.path.isdir(os.path.join(surfaces, d))] + extra))
S = 1024
for n in names:
    try:
        files = json.loads(get(f"https://api.polyhaven.com/files/{n}"))
    except Exception:
        print("skip", n, "(not a Poly Haven texture: generated locally)", flush=True); continue
    src = os.path.join(cache, n); os.makedirs(src, exist_ok=True)
    out = os.path.join(surfaces, n); os.makedirs(out, exist_ok=True)
    def fetch(key, fmt):
        if key not in files: return None
        res = files[key]["1k"]
        ext = fmt if fmt in res else ("png" if "png" in res else "jpg")
        p = os.path.join(src, f"{n}_{key}_1k.{ext}")
        if not os.path.exists(p): open(p, "wb").write(get(res[ext]["url"]))
        return p
    diff = fetch("Diffuse", "jpg"); nor = fetch("nor_gl", "png"); rough = fetch("Rough", "png"); ao = fetch("AO", "png")
    Image.open(diff).convert("RGB").resize((S, S), Image.LANCZOS).save(os.path.join(out, f"{n}_albedo.png"))
    if nor: Image.open(nor).convert("RGB").resize((S, S), Image.LANCZOS).save(os.path.join(out, f"{n}_normal.png"))
    if rough:
        r = np.asarray(Image.open(rough).convert("L").resize((S, S), Image.LANCZOS), float)
        mask = np.zeros((S, S, 4), np.uint8); mask[..., 3] = (255 - r).astype(np.uint8)
        Image.fromarray(mask, "RGBA").save(os.path.join(out, f"{n}_mask.png"))
    if ao: Image.open(ao).convert("L").resize((S, S), Image.LANCZOS).save(os.path.join(out, f"{n}_ao.png"))
    print("ok", n, bool(nor), bool(rough), bool(ao), flush=True)
