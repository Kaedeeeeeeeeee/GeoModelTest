#!/usr/bin/env python3
"""Make Story/Illustrations/07a_spiral_fossil.png: the ammonite fossil from 07_ammonite_mesozoic, without the era
labels, so the field scene can show the spiral the player finds in the core before the lab names it.
Run from the repository root (needs Pillow). The .meta next to the output is kept in git."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path('Assets/Resources/Story/Illustrations')
src = Image.open(ROOT / '07_ammonite_mesozoic.png').convert('RGB')
crop = src.crop((450, 215, 1040, 760))
W, H = crop.size
mask = Image.new('L', (W, H), 0)
d = ImageDraw.Draw(mask)
d.ellipse((240 - 242, 268 - 245, 240 + 242, 268 + 245), fill=255)   # shell
d.ellipse((335, 282, 562, 508), fill=255)                             # rock beside it
d.rectangle((0, 503, W, H), fill=0)                                   # drop the era arrow below
mask = mask.filter(ImageFilter.GaussianBlur(3))
out = Image.new('RGB', (1536, 1024), (254, 244, 234))
scale = 1.55
fossil = crop.resize((int(W * scale), int(H * scale)), Image.LANCZOS)
m = mask.resize(fossil.size, Image.LANCZOS)
x, y = (1536 - fossil.width) // 2, (1024 - fossil.height) // 2 + 10
shadow = Image.new('L', out.size, 0)
shadow.paste(m, (x + 14, y + 22))
shadow = shadow.filter(ImageFilter.GaussianBlur(18)).point(lambda v: int(v * 0.35))
out.paste(Image.new('RGB', out.size, (150, 120, 90)), (0, 0), shadow)
out.paste(fossil, (x, y), m)
out.save(ROOT / '07a_spiral_fossil.png', optimize=True)
print('wrote', ROOT / '07a_spiral_fossil.png')
