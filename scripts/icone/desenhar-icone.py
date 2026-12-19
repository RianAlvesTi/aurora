import sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
out = sys.argv[1]
N = 1024
y, x = np.mgrid[0:N, 0:N] / N

# cÃ©u: azul-noite em cima, violeta escuro embaixo
top, bot = np.array([10, 12, 34]), np.array([34, 18, 66])
img = top + (bot - top) * (y[..., None] ** 1.2)

def lerp3(t, a, b, c):
    t = np.clip(t, 0, 1)[..., None]
    return np.where(t < .5, a + (b - a) * (t * 2), b + (c - b) * (t * 2 - 1))

teal, violet, pink = np.array([70, 240, 200]), np.array([140, 100, 255]), np.array([255, 110, 210])
def ribbon(off, w, strength, up=4.5):
    c = 0.80 - 0.50 * x + 0.06 * np.sin(2 * np.pi * (x * 1.25 + 0.1)) + off
    d = (y - c) / w
    d = np.where(d < 0, d / up, d * 0.95)          # cortina: brilho sobe devagar, embaixo some rápido
    rays = 0.93 + 0.07 * np.sin(x * 46 + np.sin(x * 7) * 2.5)
    return np.exp(-d * d) * rays * strength

a1 = ribbon(0.0, 0.065, 1.0)
a2 = ribbon(-0.24, 0.05, 0.22)
col = lerp3(x * 1.1 - 0.05, teal, violet, pink)
img = img + col * (a1 + a2)[..., None] * 1.05
img = img + 90 * (a1 ** 3)[..., None]  # miolo mais claro, sem manchas
img = np.clip(img, 0, 255).astype(np.uint8)
im = Image.fromarray(img, "RGB").convert("RGBA")

# estrelinhas
d = ImageDraw.Draw(im)
for sx, sy, r in [(0.20, 0.20, 10), (0.36, 0.12, 6), (0.12, 0.40, 5), (0.80, 0.78, 6), (0.62, 0.86, 4)]:
    d.ellipse([sx*N-r, sy*N-r, sx*N+r, sy*N+r], fill=(255, 255, 255, 230))

# quadrado arredondado com borda fina clara
mask = Image.new("L", (N, N), 0)
m = ImageDraw.Draw(mask); pad = 40; rad = 230
m.rounded_rectangle([pad, pad, N-pad, N-pad], rad, fill=255)
im.putalpha(mask)
borda = Image.new("RGBA", (N, N), (0, 0, 0, 0))
ImageDraw.Draw(borda).rounded_rectangle([pad, pad, N-pad, N-pad], rad, outline=(255, 255, 255, 50), width=8)
im = Image.alpha_composite(im, borda)

im.save(out + ".png")
sizes = [256, 128, 64, 48, 32, 24, 16]
icons = []
for s in sizes:
    i = im.resize((s, s), Image.LANCZOS)
    if s <= 32: i = i.filter(ImageFilter.UnsharpMask(1, 60, 0))
    icons.append(i)
icons[0].save(out + ".ico", sizes=[(s, s) for s in sizes], append_images=icons[1:])
# prÃ©via: tamanhos lado a lado em fundo claro e escuro
prev = Image.new("RGBA", (760, 300), (243, 243, 243, 255))
ImageDraw.Draw(prev).rectangle([0, 150, 760, 300], fill=(32, 32, 32, 255))
xx = 10
for i in [im.resize((128,128), Image.LANCZOS)] + icons[2:]:
    for yy in (10, 160):
        prev.alpha_composite(i, (xx, yy + (128 - i.size[1]) // 2 if i.size[1] <= 128 else yy))
    xx += min(i.size[0], 128) + 14
big = icons[0].resize((128, 128), Image.LANCZOS)
prev.save(out + "-previa.png")
print("ok")
