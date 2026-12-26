"""python3 icon_finish.py render.png AppIcon.png Hero.png"""
import sys
from PIL import Image, ImageChops, ImageFilter
src = Image.open(sys.argv[1]).convert("RGBA")
N = src.width


def bloom(rgb):
    bright = rgb.point(lambda v: max(0, v - 120) * 255 // 135)
    glow = Image.new("RGB", rgb.size)
    for r, k in ((7, .30), (24, .30), (70, .34)):
        glow = ImageChops.add(glow, bright.filter(ImageFilter.GaussianBlur(r)).point(lambda v: int(v * k)))
    return glow


def on(background):
    out = background.copy(); out.paste(src, (0, 0), src); return out


# deep indigo, a little lighter behind the prism
ramp = Image.radial_gradient("L").resize((int(N * 1.5),) * 2, Image.BICUBIC).crop((N // 4, N // 4 - N // 20, N // 4 + N, N // 4 - N // 20 + N))
sky = Image.composite(Image.new("RGB", (N, N), (9, 7, 30)), Image.new("RGB", (N, N), (58, 44, 142)), ramp.point(lambda v: min(255, int(v * 1.35))))
dark = on(Image.new("RGB", (N, N)))
glow = bloom(dark)
ImageChops.add(on(sky), glow).save(sys.argv[2], optimize=True)

# clear background: the glow carries its own alpha, and the beams fade out before the border
r, g, b = glow.split()
halo_a = ImageChops.lighter(ImageChops.lighter(r, g), b)
light = ImageChops.add(dark, glow)
alpha = ImageChops.lighter(src.getchannel("A"), halo_a)
px, al = light.load(), alpha.load()
out = Image.new("RGBA", (N, N)); o = out.load()
for y in range(N):
    for x in range(N):
        a = al[x, y]
        if not a: continue
        edge = min(1, x / (N * .22), (N - 1 - x) / (N * .22), y / (N * .06), (N - 1 - y) / (N * .06))
        edge = edge * edge * (3 - 2 * edge)
        c = px[x, y]
        o[x, y] = (*(min(255, v * 255 // a) for v in c), int(a * edge))
out.save(sys.argv[3], optimize=True)
