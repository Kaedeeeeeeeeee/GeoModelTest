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
d.ellipse((240 - 242, 268 - 245, 240 + 242, 268 + 258), fill=255)   # shell, down to where it sits
d.ellipse((335, 282, 562, 508), fill=255)                             # rock beside it
mask = mask.filter(ImageFilter.GaussianBlur(3))
# The era arrow covers the shell's lower edge, so the lowest strip fades out instead of ending in a cut.
fade = Image.linear_gradient('L').resize((W, 40)).transpose(Image.FLIP_TOP_BOTTOM)
strip = Image.new('L', (W, H), 255)
strip.paste(fade, (0, 462))
strip.paste(0, (0, 502, W, H))
mask = Image.composite(mask, Image.new('L', (W, H), 0), strip)
out = Image.new('RGB', (1536, 1024), (254, 244, 234))
scale = 1.55
fossil = crop.resize((int(W * scale), int(H * scale)), Image.LANCZOS)
m = mask.resize(fossil.size, Image.LANCZOS)
x, y = (1536 - fossil.width) // 2, (1024 - fossil.height) // 2 + 10
shadow = Image.new('L', out.size, 0)
ImageDraw.Draw(shadow).ellipse((x + 40, y + int(470 * scale), x + int(560 * scale), y + int(525 * scale)), fill=200)
shadow = shadow.filter(ImageFilter.GaussianBlur(18)).point(lambda v: int(v * 0.35))
out.paste(Image.new('RGB', out.size, (150, 120, 90)), (0, 0), shadow)
out.paste(fossil, (x, y), m)
out.save(ROOT / '07a_spiral_fossil.png', optimize=True)
print('wrote', ROOT / '07a_spiral_fossil.png')
