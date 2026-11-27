"""Draws the Driftwood GP app icon (sunset, sun, sea, big D, GP badge) -> branding/icon-1024.png and branding/driftwood.ico.
   python tools/make_icon.py   (needs Pillow; uses the OFL Baloo 2 font that ships with the Unity project)"""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, 'unity', 'Assets', 'Fonts', 'Baloo2-ExtraBold.ttf')
OUT = os.path.join(ROOT, 'branding'); os.makedirs(OUT, exist_ok=True)
S = 2048  # supersampled canvas, downscaled to 1024

def hexc(h, a=255): return ((h >> 16) & 255, (h >> 8) & 255, h & 255, a)
def lerp(a, b, k): return tuple(int(a[i] + (b[i] - a[i]) * k) for i in range(4))
def gradient(stops, h):
    col = []
    for y in range(h):
        f = y / (h - 1)
        j = 0
        while j < len(stops) - 2 and f > stops[j + 1][0]: j += 1
        k = min(1, max(0, (f - stops[j][0]) / max(1e-4, stops[j + 1][0] - stops[j][0])))
        col.append(lerp(hexc(stops[j][1]), hexc(stops[j + 1][1]), k))
    return col

img = Image.new('RGBA', (S, S))
d = ImageDraw.Draw(img)
horizon = int(S * 0.64)
for y, c in enumerate(gradient([(0, 0x1b1448), (0.30, 0x4a2a86), (0.55, 0xb8407e), (0.80, 0xff6a5c), (0.93, 0xffa24a), (1, 0xffd26a)], horizon)):
    d.line([(0, y), (S, y)], fill=c)
for i, c in enumerate(gradient([(0, 0x23a8c2), (0.2, 0x167f9f), (0.6, 0x0d4f7a), (1, 0x0a2a55)], S - horizon)):
    d.line([(0, horizon + i), (S, horizon + i)], fill=c)
# stars
import random
random.seed(5)
for _ in range(34):
    x, y, r = random.randint(0, S), random.randint(0, int(horizon * 0.55)), random.randint(3, 8)
    d.ellipse([x - r, y - r, x + r, y + r], fill=(255, 255, 255, random.randint(120, 230)))
# sun with halos (drawn on a separate layer so the sea can cover its lower part)
sun = Image.new('RGBA', (S, S), (0, 0, 0, 0)); sd = ImageDraw.Draw(sun)
cx, cy, R = S // 2, int(horizon - S * 0.12), int(S * 0.34)
for k, a in ((2.0, 40), (1.5, 70)):
    sd.ellipse([cx - R * k, cy - R * k, cx + R * k, cy + R * k], fill=(255, 150, 90, a))
img.alpha_composite(sun.filter(ImageFilter.GaussianBlur(40)))
sun2 = Image.new('RGBA', (S, S), (0, 0, 0, 0)); ImageDraw.Draw(sun2).ellipse([cx - R, cy - R, cx + R, cy + R], fill=hexc(0xffd23f))
img.alpha_composite(sun2)
d = ImageDraw.Draw(img)
# re-draw the sea over the sun's lower half
for i, c in enumerate(gradient([(0, 0x23a8c2), (0.2, 0x167f9f), (0.6, 0x0d4f7a), (1, 0x0a2a55)], S - horizon)):
    d.line([(0, horizon + i), (S, horizon + i)], fill=c)
# reflection stripes
for i in range(9):
    f = (i + 0.5) / 9; y = horizon + int((S - horizon) * (0.02 + 0.8 * f * f)); th = int(10 + 26 * f); w = int(R * 2 * (0.9 - 0.55 * f))
    d.rounded_rectangle([cx - w // 2, y, cx + w // 2, y + th], radius=th // 2, fill=(255, 210, 107, int(230 - i * 18)))
# big D with ink outline + hard shadow
font = ImageFont.truetype(FONT, int(S * 0.60))
tw = d.textbbox((0, 0), 'D', font=font)
x = (S - (tw[2] - tw[0])) // 2 - tw[0] - int(S * 0.02); y = int(S * 0.15) - tw[1]
ink = hexc(0x10243a)
for dx, dy in ((0, int(S * 0.035)),):
    d.text((x + dx, y + dy), 'D', font=font, fill=ink, stroke_width=int(S * 0.04), stroke_fill=ink)
d.text((x, y), 'D', font=font, fill=hexc(0xffd60a), stroke_width=int(S * 0.04), stroke_fill=ink)
# checkered ribbon + GP badge
bw = int(S * 0.62); bx = (S - bw) // 2; by = int(S * 0.79); sq = int(S * 0.026)
for r in range(2):
    for c in range(bw // sq):
        d.rectangle([bx + c * sq, by + r * sq, bx + (c + 1) * sq, by + (r + 1) * sq], fill=(255, 255, 255, 255) if (r + c) % 2 == 0 else ink)
d.rectangle([bx, by, bx + bw, by + 2 * sq], outline=ink, width=8)
gp = Image.new('RGBA', (int(S * 0.30), int(S * 0.30)), (0, 0, 0, 0)); gd = ImageDraw.Draw(gp)
gd.ellipse([0, int(S * 0.012), gp.width - 1, gp.height - 1], fill=ink)
gd.ellipse([0, 0, gp.width - 1, gp.height - 1 - int(S * 0.012)], fill=hexc(0xff5a4f), outline=ink, width=int(S * 0.012))
f2 = ImageFont.truetype(FONT, int(S * 0.15)); tb = gd.textbbox((0, 0), 'GP', font=f2)
gd.text(((gp.width - (tb[2] - tb[0])) // 2 - tb[0], (gp.height - (tb[3] - tb[1])) // 2 - tb[1] - int(S * 0.012)), 'GP', font=f2, fill=(255, 255, 255, 255), stroke_width=int(S * 0.006), stroke_fill=ink)
gp = gp.rotate(9, resample=Image.BICUBIC, expand=True)
img.alpha_composite(gp, (int(S * 0.66), int(S * 0.55)))

icon = img.resize((1024, 1024), Image.LANCZOS)
icon.save(os.path.join(OUT, 'icon-1024.png'))
# .ico (rounded corners, all the usual sizes)
mask = Image.new('L', (1024, 1024), 0); ImageDraw.Draw(mask).rounded_rectangle([0, 0, 1023, 1023], radius=200, fill=255)
rounded = icon.copy(); rounded.putalpha(mask)
rounded.save(os.path.join(OUT, 'driftwood.ico'), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
print('wrote', OUT)
