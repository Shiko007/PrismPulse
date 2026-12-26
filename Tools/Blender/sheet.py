"""Adds soft bloom to a render and writes a small version: python3 sheet.py in.png out.jpg [scale small.png]"""
import sys
from PIL import Image, ImageChops, ImageFilter
im = Image.open(sys.argv[1]).convert("RGB")
bright = im.point(lambda v: max(0, v - 150) * 2)
for r, k in ((5, .5), (16, .45)):
    im = ImageChops.add(im, bright.filter(ImageFilter.GaussianBlur(r)).point(lambda v: int(v * k)))
im.save(sys.argv[2], quality=88)
if len(sys.argv) > 3:
    f = float(sys.argv[3])
    im.resize((round(im.width * f), round(im.height * f)), Image.LANCZOS).save(sys.argv[4])
