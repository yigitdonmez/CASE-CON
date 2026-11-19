import sys, numpy as np
from PIL import Image, ImageFilter
out = sys.argv[1]
W, H = 900, 1950
rng = np.random.default_rng(7)
base = np.array([242, 237, 228], dtype=np.float32)  # #F2EDE4
# low-frequency blotches
low = Image.fromarray((rng.random((H//60, W//60))*255).astype(np.uint8)).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(40))
low = (np.asarray(low, np.float32)/255 - 0.5) * 7
# fine grain
grain = (rng.random((H, W)).astype(np.float32) - 0.5) * 7
# fibers: short streaks
fib = np.zeros((H, W), np.float32)
for _ in range(1400):
    x, y = rng.integers(0, W), rng.integers(0, H)
    L = rng.integers(8, 40); ang = rng.uniform(0, np.pi)
    dx, dy = np.cos(ang), np.sin(ang)
    v = rng.uniform(-6, 4)
    for t in range(L):
        xx, yy = int(x+dx*t), int(y+dy*t)
        if 0 <= xx < W and 0 <= yy < H: fib[yy, xx] += v
fib = np.asarray(Image.fromarray(np.clip(fib+128,0,255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)), np.float32)-128
# vignette
yy, xx = np.mgrid[0:H, 0:W]
d = np.sqrt(((xx-W/2)/(W/2))**2 + ((yy-H/2)/(H/2))**2)
vig = -np.clip(d-0.55, 0, 1)**2 * 26
lum = low + grain + fib + vig
img = np.clip(base[None, None, :] + lum[..., None] * np.array([1.0, 0.97, 0.9]), 0, 255).astype(np.uint8)
Image.fromarray(img, "RGB").save(out, optimize=True)
print("saved")
