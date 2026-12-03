"""Generate the tiling world textures (PS2-era look: small, soft, slightly dirty).

Writes Assets/Textures/World/*.png. EnvironmentArt.cs assigns them to the scene materials.
Run:  py Tools/gen_world_textures.py
"""
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Textures", "World")


def noise(size, cell, seed, blur=1.0):
    """Tileable soft noise as an L image (0..255, mean ~128)."""
    rnd = random.Random(seed)
    n = max(1, size // cell)
    small = Image.new("L", (n, n))
    small.putdata([rnd.randint(0, 255) for _ in range(n * n)])
    big = Image.new("L", (n * 3, n * 3))
    for i in range(3):
        for j in range(3):
            big.paste(small, (i * n, j * n))
    big = big.resize((size * 3, size * 3), Image.BICUBIC)
    if blur > 0:
        big = big.filter(ImageFilter.GaussianBlur(blur * cell * 0.35))
    return big.crop((size, size, size * 2, size * 2))


def shade(img, n, strength):
    """Multiply the image by noise centred on 1.0."""
    lut = [int(max(0, min(255, 255 * (1 + (v - 128) / 128 * strength) / 2))) for v in range(256)]
    m = n.point(lut)  # 127 = unchanged
    r, g, b = img.split()
    out = [ImageChops.multiply(ch, m).point(lambda v: min(255, v * 2)) for ch in (r, g, b)]
    return Image.merge("RGB", out)


def tint(img, n, color, strength):
    """Blend towards `color` where the noise is high."""
    m = n.point(lambda v: int(max(0, v - 128) * 2 * strength))
    out = img.copy()
    out.paste(Image.new("RGB", img.size, color), (0, 0), m)
    return out


def wrap_draw(size, scale, fn):
    """Draw with fn(draw, ox, oy) nine times so strokes wrap around the edges; returns an L mask."""
    m = Image.new("L", (size * scale, size * scale), 0)
    d = ImageDraw.Draw(m)
    for ox in (-size * scale, 0, size * scale):
        for oy in (-size * scale, 0, size * scale):
            fn(d, ox, oy)
    return m


def specks(img, seed, count, colors, length=(1, 3), vertical=True):
    rnd = random.Random(seed)
    d = ImageDraw.Draw(img)
    w, h = img.size
    for _ in range(count):
        x, y = rnd.randrange(w), rnd.randrange(h)
        c = rnd.choice(colors)
        ln = rnd.randint(*length)
        for k in range(ln):
            px, py = (x + (0 if vertical else k)) % w, (y + (k if vertical else 0)) % h
            d.point((px, py), fill=c)
    return img


def grass():
    s = 256
    img = Image.new("RGB", (s, s), (92, 116, 60))
    img = shade(img, noise(s, 64, 1), 0.28)
    img = shade(img, noise(s, 16, 2), 0.22)
    img = tint(img, noise(s, 48, 3), (140, 132, 78), 0.55)   # dry patches
    img = tint(img, noise(s, 32, 4), (112, 96, 66), 0.3)     # worn to soil
    img = specks(img, 5, 5200, [(70, 86, 44), (124, 136, 74), (86, 100, 52), (140, 144, 90)], (1, 3))
    img = shade(img, noise(s, 4, 6, 0.6), 0.16)
    return img.filter(ImageFilter.GaussianBlur(0.45))


def dirt():
    s = 256
    img = Image.new("RGB", (s, s), (150, 118, 84))
    img = shade(img, noise(s, 64, 11), 0.22)
    img = shade(img, noise(s, 16, 12), 0.16)
    img = tint(img, noise(s, 48, 13), (176, 146, 108), 0.5)
    img = specks(img, 14, 2600, [(118, 92, 66), (174, 146, 112), (104, 82, 60)], (1, 1))
    # rake / spike scuffs
    img = specks(img, 15, 260, [(124, 98, 70), (166, 136, 100)], (4, 10), vertical=False)
    img = shade(img, noise(s, 4, 16, 0.6), 0.12)
    return img.filter(ImageFilter.GaussianBlur(0.5))


def concrete():
    s = 256
    img = Image.new("RGB", (s, s), (190, 180, 158))
    img = shade(img, noise(s, 64, 21), 0.16)
    img = shade(img, noise(s, 8, 22), 0.1)
    # rain streaks running down
    streak = noise(s, 8, 23, 0.4).resize((s, 8), Image.BICUBIC).resize((s, s), Image.BICUBIC)
    img = shade(img, streak, 0.18)
    img = tint(img, noise(s, 64, 24), (120, 112, 96), 0.35)
    d = ImageDraw.Draw(img)
    for y in (0, s // 2):  # panel joints
        d.line([(0, y), (s, y)], fill=(128, 120, 104), width=2)
        d.line([(0, y + 2), (s, y + 2)], fill=(206, 198, 178), width=1)
    for x in (0,):
        d.line([(x, 0), (x, s)], fill=(140, 132, 114), width=1)
    return img.filter(ImageFilter.GaussianBlur(0.5))


def window():
    s = 128
    img = Image.new("RGB", (s, s), (58, 72, 86))
    d = ImageDraw.Draw(img)
    for y in range(s):
        t = y / (s - 1)
        d.line([(0, y), (s, y)], fill=(int(96 - 50 * t), int(112 - 52 * t), int(124 - 50 * t)))
    d.polygon([(10, 100), (60, 8), (84, 8), (34, 100)], fill=(124, 138, 146))  # sky glare
    img = img.filter(ImageFilter.GaussianBlur(5))
    img = shade(img, noise(s, 16, 31), 0.12)
    d = ImageDraw.Draw(img)
    frame, lite = (150, 150, 144), (190, 190, 184)
    d.rectangle([0, 0, s - 1, s - 1], outline=frame, width=5)
    d.line([(s // 2, 0), (s // 2, s)], fill=frame, width=5)
    d.line([(0, 34), (s, 34)], fill=frame, width=3)
    d.line([(2, 2), (s - 3, 2)], fill=lite, width=1)
    return img.filter(ImageFilter.GaussianBlur(0.5))


def wood():
    s = 128
    img = Image.new("RGB", (s, s), (116, 88, 60))
    grain = noise(s, 4, 41, 0.5).resize((s, 8), Image.BICUBIC).resize((s, s), Image.BICUBIC).rotate(90)
    img = shade(img, grain, 0.3)
    img = shade(img, noise(s, 32, 42), 0.16)
    d = ImageDraw.Draw(img)
    for y in range(0, s, 32):
        d.line([(0, y), (s, y)], fill=(60, 44, 30), width=2)
        d.line([(0, y + 2), (s, y + 2)], fill=(146, 116, 82), width=1)
    return img.filter(ImageFilter.GaussianBlur(0.5))


def roof():
    s = 128
    img = Image.new("RGB", (s, s), (104, 108, 112))
    d = ImageDraw.Draw(img)
    for x in range(0, s, 8):  # corrugation
        d.line([(x, 0), (x, s)], fill=(70, 74, 78), width=2)
        d.line([(x + 4, 0), (x + 4, s)], fill=(140, 144, 146), width=2)
    img = img.filter(ImageFilter.GaussianBlur(1.0))
    img = shade(img, noise(s, 32, 51), 0.2)
    return tint(img, noise(s, 32, 52), (128, 90, 60), 0.4)  # rust


def bark():
    s = 128
    img = Image.new("RGB", (s, s), (92, 72, 54))
    grain = noise(s, 4, 61, 0.5).resize((s, 6), Image.BICUBIC).resize((s, s), Image.BICUBIC)
    img = shade(img, grain, 0.45)
    img = shade(img, noise(s, 16, 62), 0.2)
    return img.filter(ImageFilter.GaussianBlur(0.5))


def leaf():
    s = 128
    img = Image.new("RGB", (s, s), (62, 84, 46))
    img = shade(img, noise(s, 32, 71), 0.45)
    img = shade(img, noise(s, 8, 72), 0.4)
    img = tint(img, noise(s, 16, 73), (110, 124, 66), 0.5)
    img = specks(img, 74, 1500, [(40, 58, 32), (120, 134, 76), (30, 44, 26)], (1, 2))
    return img.filter(ImageFilter.GaussianBlur(0.6))


def mesh_texture(size, pitch, wire, color, diamond, seed, rails):
    """RGBA wire mesh: transparent between the wires (alpha test)."""
    k = 4

    def strokes(d, ox, oy):
        n = size * k
        if diamond:
            for c in range(-size, size * 2, pitch):
                d.line([(ox + c * k, oy), (ox + (c + size) * k, oy + n)], fill=255, width=int(wire * k))
                d.line([(ox + c * k, oy), (ox + (c - size) * k, oy + n)], fill=255, width=int(wire * k))
        else:
            for c in range(0, size, pitch):
                d.line([(ox + c * k, oy), (ox + c * k, oy + n)], fill=255, width=int(wire * k))
                d.line([(ox, oy + c * k), (ox + n, oy + c * k)], fill=255, width=int(wire * k))
        if rails:
            d.rectangle([ox, oy, ox + n, oy + 3 * k], fill=255)             # top / bottom rail (tile edge)
            d.rectangle([ox, oy + n - 3 * k, ox + n, oy + n], fill=255)
            d.rectangle([ox - 2 * k, oy, ox + 2 * k, oy + n], fill=255)       # post

    alpha = wrap_draw(size, k, strokes).resize((size, size), Image.LANCZOS)
    rgb = Image.new("RGB", (size, size), color)
    rgb = shade(rgb, noise(size, 16, seed), 0.3)
    rgb = tint(rgb, noise(size, 32, seed + 1), (110, 84, 60), 0.35)
    out = rgb.convert("RGBA")
    out.putalpha(alpha)
    return out


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    items = {
        "Grass": grass(), "Dirt": dirt(), "Concrete": concrete(), "Window": window(), "Wood": wood(),
        "Roof": roof(), "Bark": bark(), "Leaf": leaf(),
        "Fence": mesh_texture(128, 16, 2.2, (74, 104, 82), True, 81, True),
        "Net": mesh_texture(128, 16, 1.8, (70, 76, 72), False, 91, False),
    }
    for name, img in items.items():
        img.save(os.path.join(OUT, name + ".png"), optimize=True)
    print("wrote", OUT)
