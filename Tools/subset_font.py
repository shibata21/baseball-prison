"""Subset Noto Sans JP for the Web build.

Keeps ASCII, kana, common punctuation, JIS X 0208 level-1 kanji and every character
found in the C# sources, and pins the variable font to one weight.
Run:  uv run --with fonttools Tools/subset_font.py
"""
import glob
import io
import os

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "FontSource", "NotoSansJP-Variable.ttf")
DST = os.path.join(ROOT, "Assets", "Resources", "NotoSansJP.ttf")

chars = set(chr(c) for c in range(0x20, 0x7F))
chars |= set(chr(c) for c in range(0x3000, 0x3100))   # CJK punctuation, hiragana, katakana
chars |= set(chr(c) for c in range(0xFF00, 0xFFF0))   # full-width forms
chars |= set("…―—‥・「」『』【】（）〜～♪★☆■□●○◆◇▲△▼▽→←↑↓×÷％々〆")
for row in range(0xB0, 0xD0):                          # JIS level-1 kanji (EUC-JP rows 16-47)
    for cell in range(0xA1, 0xFF):
        try:
            chars.add(bytes([row, cell]).decode("euc_jp"))
        except UnicodeDecodeError:
            pass
for path in glob.glob(os.path.join(ROOT, "Assets", "**", "*.cs"), recursive=True):
    with io.open(path, encoding="utf-8") as f:
        chars |= set(f.read())
chars -= set("\r\n\t")

font = TTFont(SRC)
if "fvar" in font:
    font = instancer.instantiateVariableFont(font, {"wght": 500})
opts = subset.Options()
opts.layout_features = ["kern", "palt"]
opts.name_IDs = [1, 2, 3, 4, 6]
opts.notdef_outline = True
sub = subset.Subsetter(opts)
sub.populate(text="".join(sorted(chars)))
sub.subset(font)
font.save(DST)
print(f"{len(chars)} chars -> {os.path.getsize(DST) / 1024:.0f} KB")
