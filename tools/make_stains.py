"""Generates the dark-red ink stains used on paper edges (home + lobby): Resources/Images/stain_*.png.

    python -I tools/make_stains.py

Each stain: an irregular blot soaked into paper (darker dried rim, mottled inside) plus a few splatter drops.
Deterministic (fixed seeds), so re-running gives the same files.
"""
import math
import os

import numpy as np
from PIL import Image, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "src", "ProjectTrust.App", "Resources", "Images")
INK = (126, 26, 22)  # Theme.Seal #7E1A16
SIZE = 512


def fbm(size, rng, octaves=5):
    """Smooth value noise in [0,1]."""
    total = np.zeros((size, size))
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        cells = 4 * 2 ** o
        grid = rng.random((cells + 1, cells + 1))
        img = Image.fromarray((grid * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
        total += amp * np.asarray(img, dtype=float) / 255
        norm += amp
        amp *= 0.5
    return total / norm


def blob_field(size, cx, cy, radius, rng, wobble=0.18, harmonics=7):
    """Signed edge distance (>0 inside) of a wobbly circle, in pixels."""
    y, x = np.mgrid[0:size, 0:size].astype(float)
    dx, dy = x - cx, y - cy
    ang = np.arctan2(dy, dx)
    dist = np.hypot(dx, dy)
    r = np.full_like(ang, radius)
    for k in range(2, 2 + harmonics):
        r += radius * wobble / k * rng.uniform(0.4, 1.0) * np.sin(k * ang + rng.uniform(0, 2 * math.pi))
    return r - dist


def smooth_union(a, b, k=18.0):
    """Smooth max of two signed fields (blobs merge into one puddle, no inner seams)."""
    h = np.clip(0.5 + 0.5 * (a - b) / k, 0, 1)
    return b + (a - b) * h + k * h * (1 - h)


def stain(seed, blobs, drops, body_alpha=0.78, rim_alpha=0.96, spread=(1.05, 1.7), drop_size=(2.5, 10), down=0.0):
    rng = np.random.default_rng(seed)
    tex = fbm(SIZE, rng)
    field = None
    for (cx, cy, rad) in blobs:
        d = blob_field(SIZE, cx, cy, rad, rng, wobble=0.28, harmonics=11)
        field = d if field is None else smooth_union(field, d)
    base = max(r for _, _, r in blobs)
    # ragged paper-fibre edge: coarse + fine noise
    field = field + (fbm(SIZE, rng, 4) - 0.5) * base * 0.55 + (fbm(SIZE, rng, 7) - 0.5) * 14
    inside = np.clip(field / 2.0, 0, 1)
    rim = np.exp(-np.clip(field, 0, None) / 5.0)                # dried, darker rim
    alpha = inside * (body_alpha * (0.7 + 0.5 * tex) + (rim_alpha - body_alpha) * rim)
    cx0, cy0, rad0 = blobs[0]
    for _ in range(drops):
        ang = rng.uniform(0, 2 * math.pi)
        if down and rng.random() < down:                         # drips run down the page
            ang = math.pi / 2 + rng.normal(0, 0.12)
        dist = rad0 * rng.uniform(*spread)
        rad = rng.uniform(*drop_size) * (1.6 if rng.random() < 0.25 else 1)
        d = blob_field(SIZE, cx0 + math.cos(ang) * dist, cy0 + math.sin(ang) * dist, rad, rng, wobble=0.35, harmonics=4)
        a = np.clip(d / 1.5, 0, 1) * rng.uniform(0.75, 0.95)
        alpha = np.maximum(alpha, a)
    alpha = np.clip(alpha, 0, 1)
    rgba = np.zeros((SIZE, SIZE, 4), dtype=np.uint8)
    shade = 0.70 + 0.30 * tex                                   # slight colour variation in the ink
    for i, c in enumerate(INK):
        rgba[..., i] = np.clip(c * shade, 0, 255).astype(np.uint8)
    rgba[..., 3] = (alpha * 255).astype(np.uint8)
    img = Image.fromarray(rgba, "RGBA").filter(ImageFilter.GaussianBlur(0.5))
    return img.crop(img.getbbox())


def main():
    os.makedirs(OUT, exist_ok=True)
    variants = {
        # a big round blot with a smaller one bleeding off it
        "stain_a.png": stain(11, [(250, 250, 130), (360, 330, 48)], drops=7),
        # a long smear (several overlapping blots) with fewer drops
        "stain_b.png": stain(23, [(200, 260, 80), (275, 245, 70), (340, 270, 52), (390, 262, 30)], drops=5,
                             body_alpha=0.72),
        # small splash: one blot and many drops
        "stain_c.png": stain(37, [(256, 256, 62)], drops=12),
        # fine spray flicked off a pen: a tiny blot and drops flung far out
        "stain_d.png": stain(41, [(256, 256, 22)], drops=34, spread=(1.4, 9.0), drop_size=(1.5, 7)),
        # a blot that ran: drops trailing downwards under it
        "stain_e.png": stain(53, [(256, 150, 70), (250, 215, 34)], drops=14, spread=(1.1, 4.2), drop_size=(3, 11),
                             down=0.7),
    }
    for name, img in variants.items():
        img.save(os.path.join(OUT, name), optimize=True)
        print(name, img.size)


if __name__ == "__main__":
    main()
