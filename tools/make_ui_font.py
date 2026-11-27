#!/usr/bin/env python3
"""Builds unity/Assets/Fonts/Baloo2-ExtraBold.ttf, the UI font of the Unity port, from Google Fonts' variable Baloo 2 (SIL OFL 1.1).

  python tools/make_ui_font.py [path/to/Baloo2[wght].ttf]     (needs: pip install fonttools; downloads the font from google/fonts when no path is given)

What it does (Unity's text engine cannot select variable-font axes, and Baloo 2 is a tall-lined, small-capped display face):
  1. instantiates the variable font at wght=800 (ExtraBold, the weight styles/ui.css uses everywhere)
  2. subsets it to Basic Latin, Latin-1 and a few punctuation / symbol code points (about 38 KB instead of 680 KB)
  3. shrinks unitsPerEm by SCALE so the glyphs render SCALE times larger at the same font-size: the web UI was tuned with the Trebuchet MS fallback
     (Baloo 2 is not bundled with the web game), whose caps are ~20 % taller / wider than Baloo's at the same CSS px; with SCALE the Unity HUD plates keep the web layout
  4. sets tight vertical metrics (line height 1.2 em, caps centred in the line box) so stacked labels (LAP / time, 8TH / 8) lay out like the web
Glyph outlines are unchanged. The OFL requires no renaming here (no Reserved Font Name); the licence file stays next to the font.
"""
import sys, urllib.request, io
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from fontTools import subset

SCALE = 1.2
URL = "https://raw.githubusercontent.com/google/fonts/main/ofl/baloo2/Baloo2%5Bwght%5D.ttf"
OUT = "unity/Assets/Fonts/Baloo2-ExtraBold.ttf"

src = sys.argv[1] if len(sys.argv) > 1 else None
font = TTFont(src) if src else TTFont(io.BytesIO(urllib.request.urlopen(URL).read()))
font = instancer.instantiateVariableFont(font, {"wght": 800}, updateFontNames=True)

opts = subset.Options()
opts.layout_features = ["kern", "liga", "calt", "ccmp", "locl", "mark", "mkmk"]
opts.name_IDs = ["*"]; opts.notdef_outline = True; opts.glyph_names = False; opts.hinting = False
opts.drop_tables += ["DSIG"]
sub = subset.Subsetter(opts)
sub.populate(unicodes=list(range(0x20, 0x7F)) + list(range(0xA0, 0x100)) +
             [0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026, 0x20AC, 0x2122, 0x2190, 0x2192, 0xD7, 0x2212, 0x2605, 0x25CF])
sub.subset(font)

upm = round(font["head"].unitsPerEm / SCALE)                     # 1000 -> 833
font["head"].unitsPerEm = upm
asc, desc = round(0.95 * upm), round(0.25 * upm)                 # line height 1.2 em
font["hhea"].ascent, font["hhea"].descent, font["hhea"].lineGap = asc, -desc, 0
o = font["OS/2"]
o.sTypoAscender, o.sTypoDescender, o.sTypoLineGap, o.usWinAscent, o.usWinDescent = asc, -desc, 0, asc, desc
font.save(OUT)
print("wrote", OUT, "unitsPerEm", upm, "ascent", asc, "descent", desc)
