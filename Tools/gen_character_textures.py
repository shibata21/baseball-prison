"""Generate the character texture atlases (PS2-era look: one small texture per character,
with the shading painted into the texture).

Each atlas is 256x128. Layout in pixels, origin top-left (CharacterArt.cs uses the same table):
  head   0,0   128x64  wrapped around the head, face at the centre, seam at the back
  torso  128,0 128x64  wrapped around the body, front centre at 1/4, back centre at 3/4
  upper arm 0,64 32x64 / forearm+hand 32,64 32x64 / thigh 64,64 32x64 / shin 96,64 32x64
  shoe 128,64 32x32 / brim 128,96 32x32 / cap 160,64 64x32 / pelvis 160,96 64x32
  neck 224,64 32x32

Run:  py Tools/gen_character_textures.py
"""
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Textures", "Characters")
S = 4  # supersample factor
W, H = 256, 128


def mul(c, f):
    return tuple(max(0, min(255, int(v * f))) for v in c)


def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


class Canvas:
    def __init__(self):
        self.img = Image.new("RGB", (W * S, H * S), (128, 128, 128))
        self.d = ImageDraw.Draw(self.img)
        self.clip = None

    def set_clip(self, x0, y0, x1, y1):
        """Soft strokes only land inside this rectangle (keeps atlas regions from bleeding)."""
        m = Image.new("L", self.img.size, 0)
        ImageDraw.Draw(m).rectangle([x0 * S, y0 * S, x1 * S - 1, y1 * S - 1], fill=255)
        self.clip = m

    def rect(self, x0, y0, x1, y1, c):
        self.d.rectangle([x0 * S, y0 * S, x1 * S - 1, y1 * S - 1], fill=c)

    def vgrad(self, x0, y0, x1, y1, top, bottom):
        for y in range(int(y0 * S), int(y1 * S)):
            t = (y - y0 * S) / max(1, (y1 - y0) * S - 1)
            self.d.line([(x0 * S, y), (x1 * S - 1, y)], fill=mix(top, bottom, t))

    def soft(self, shapes, color, alpha=1.0, blur=1.0):
        """Paint shapes in `color` through a blurred mask. Shapes:
        ("e", cx, cy, rx, ry) ("l", [(x, y)...], width) ("p", [(x, y)...]) ("r", x0, y0, x1, y1)"""
        m = Image.new("L", self.img.size, 0)
        d = ImageDraw.Draw(m)
        for sh in shapes:
            k = sh[0]
            if k == "e":
                _, cx, cy, rx, ry = sh
                d.ellipse([(cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S], fill=255)
            elif k == "l":
                d.line([(x * S, y * S) for x, y in sh[1]], fill=255, width=max(1, int(round(sh[2] * S))), joint="curve")
            elif k == "p":
                d.polygon([(x * S, y * S) for x, y in sh[1]], fill=255)
            elif k == "r":
                d.rectangle([sh[1] * S, sh[2] * S, sh[3] * S - 1, sh[4] * S - 1], fill=255)
        if blur > 0:
            m = m.filter(ImageFilter.GaussianBlur(blur * S))
        if alpha < 1.0:
            m = m.point(lambda v: int(v * alpha))
        if self.clip is not None:
            m = ImageChops.multiply(m, self.clip)
        self.img.paste(Image.new("RGB", self.img.size, color), (0, 0), m)
        self.d = ImageDraw.Draw(self.img)

    def round_shade(self, x0, y0, x1, y1, amount=0.3, tint=(30, 22, 26)):
        """Darken towards the left/right edges of a wrapped strip (painted-in roundness)."""
        n = int((x1 - x0) * S)
        ov = Image.new("L", (n, 1))
        for x in range(n):
            t = abs((x + 0.5) / n * 2 - 1)
            ov.putpixel((x, 0), int(255 * amount * t ** 1.6))
        ov = ov.resize((n, int((y1 - y0) * S)))
        self.img.paste(Image.new("RGB", ov.size, tint), (int(x0 * S), int(y0 * S)), ov)
        self.d = ImageDraw.Draw(self.img)

    def grain(self, x0, y0, x1, y1, rnd, strength, scale=2):
        """Blotchy cloth / skin variation."""
        w, h = int((x1 - x0) / scale) + 1, int((y1 - y0) / scale) + 1
        n = Image.new("L", (w, h))
        n.putdata([rnd.randint(0, 255) for _ in range(w * h)])
        n = n.resize((int((x1 - x0) * S), int((y1 - y0) * S)), Image.BICUBIC).filter(ImageFilter.GaussianBlur(S))
        box = (int(x0 * S), int(y0 * S))
        dark = n.point(lambda v: int(max(0, 128 - v) * 2 * strength))
        light = n.point(lambda v: int(max(0, v - 128) * 2 * strength * 0.6))
        self.img.paste(Image.new("RGB", n.size, (40, 30, 24)), box, dark)
        self.img.paste(Image.new("RGB", n.size, (255, 250, 240)), box, light)
        self.d = ImageDraw.Draw(self.img)

    def finish(self, noise_seed):
        img = self.img.filter(ImageFilter.GaussianBlur(S * 0.3)).resize((W, H), Image.LANCZOS)
        rnd = random.Random(noise_seed)
        px = img.load()
        for y in range(H):
            for x in range(W):
                n = rnd.randint(-4, 4)
                r, g, b = px[x, y]
                px[x, y] = (max(0, min(255, r + n)), max(0, min(255, g + n)), max(0, min(255, b + n)))
        return img


def draw_head(c, skin, face, rnd):
    c.set_clip(0, 0, 128, 64)
    dark = mul(skin, 0.55)
    deep = mix(mul(skin, 0.38), (40, 20, 20), 0.3)
    lite = mix(skin, (255, 236, 214), 0.45)
    hair = mix(skin, (26, 22, 22), face["hair"])
    c.vgrad(0, 0, 128, 64, mul(skin, 1.02), mul(skin, 0.9))
    c.grain(0, 0, 128, 64, rnd, 0.1, 3)

    # shaved head (stubble), lower at the sides and the back
    c.soft([("r", 0, 0, 128, 15),
            ("p", [(0, 0), (41, 0), (41, 20), (36, 30), (31, 45), (0, 48)]),
            ("p", [(128, 0), (87, 0), (87, 20), (92, 30), (97, 45), (128, 48)])], hair, 1.0, 1.4)
    c.soft([("e", 64, 14, 20, 4)], hair, 0.9, 1.5)
    c.grain(0, 0, 128, 18, rnd, 0.16, 1)

    # ears
    for ex in (34, 94):
        c.soft([("e", ex, 33.5, 3.4, 6.0)], mul(skin, 0.9), 1.0, 0.6)
        c.soft([("e", ex, 33.5, 1.6, 3.6)], dark, 0.85, 0.7)
        c.soft([("l", [(ex - 2.6, 29), (ex - 3.2, 34), (ex - 2.2, 38.5)], 0.8)], lite, 0.5, 0.5)

    # large soft forms: temples and jaw fall into shadow, forehead / cheekbones / chin catch light
    c.soft([("e", 43, 36, 6, 20), ("e", 85, 36, 6, 20)], dark, 0.5, 3.0)
    c.soft([("e", 64, 20.5, 13, 3.2)], lite, 0.35, 2.5)
    c.soft([("e", 53, 36.5, 4.5, 3.2), ("e", 75, 36.5, 4.5, 3.2)], lite, 0.32, 2.0)
    c.soft([("e", 52, 44, 5, 5), ("e", 76, 44, 5, 5)], mix(dark, (150, 70, 60), 0.3), 0.3, 2.5)
    c.soft([("e", 64, 54.5, 5, 2.4)], lite, 0.3, 1.6)
    # under the jaw and the neck join
    c.soft([("r", 0, 58, 128, 64)], deep, 0.7, 2.2)
    c.soft([("l", [(44, 52), (54, 58.5), (64, 60), (74, 58.5), (84, 52)], 2.2)], dark, 0.5, 1.6)
    # shadow of the cap over the brow
    c.soft([("r", 36, 13, 92, 21)], deep, 0.5, 2.2)

    g = face["eye_gap"]
    op = face["eye_open"]
    tilt = face["brow_tilt"]
    for sx in (-1, 1):
        ex = 64 + sx * g
        # socket
        c.soft([("e", ex, 28.6, 6.6, 4.0)], dark, 0.62, 1.6)
        c.soft([("e", ex - sx * 3.8, 30.5, 2.4, 2.8)], deep, 0.45, 1.2)
        # eyeball: small, greyish, half covered by the lid
        c.soft([("e", ex, 30.3, 3.5, 1.25 * op)], (196, 188, 176), 1.0, 0.25)
        c.soft([("e", ex + sx * face["look"], 30.3, 1.45, 1.35 * op)], (26, 18, 14), 1.0, 0.2)
        c.soft([("l", [(ex - 3.9, 30.2), (ex - 1.5, 28.9 - 0.3 * op), (ex + 1.5, 28.9 - 0.3 * op), (ex + 3.9, 30.2)], 1.0)], (24, 16, 14), 0.95, 0.25)
        c.soft([("l", [(ex - 3.2, 31.7), (ex + 3.2, 31.7)], 0.6)], dark, 0.6, 0.4)
        c.soft([("l", [(ex - 3.6, 33.6), (ex + 3.0, 34.0)], 0.9)], dark, 0.3, 0.9)
        # eyebrow
        c.soft([("l", [(ex - sx * 5.6, 25.2 + tilt), (ex + sx * 1.5, 24.2), (ex + sx * 5.8, 25.0 - tilt * 0.4)], face["brow_w"])],
               (24, 18, 16), 0.9, 0.45)

    # nose: shaded sides, lit ridge, nostrils
    c.soft([("l", [(61.2, 26.5), (61.0, 34), (59.6, 38.6)], 1.6), ("l", [(66.8, 26.5), (67.0, 34), (68.4, 38.6)], 1.6)], dark, 0.45, 1.0)
    c.soft([("l", [(64, 27), (64, 37.4)], 1.5)], lite, 0.5, 0.8)
    c.soft([("e", 64, 37.6, 2.0, 1.5)], lite, 0.45, 0.7)
    c.soft([("e", 61.6, 39.6, 1.25, 0.8), ("e", 66.4, 39.6, 1.25, 0.8)], deep, 0.95, 0.35)
    c.soft([("l", [(60, 41.2), (68, 41.2)], 1.2)], dark, 0.55, 0.9)
    c.soft([("l", [(58.6, 38), (56.6, 42), (56.2, 46)], 0.9), ("l", [(69.4, 38), (71.4, 42), (71.8, 46)], 0.9)], dark, 0.32, 1.0)

    # mouth
    mw = face["mouth_w"]
    bend = face["mouth_bend"]
    lip = mix(skin, (150, 74, 66), 0.55)
    c.soft([("l", [(64 - mw * 0.85, 46.2 + bend * 0.6), (64, 45.0), (64 + mw * 0.85, 46.2 + bend * 0.6)], 1.5)], mul(lip, 0.82), 0.8, 0.5)
    c.soft([("e", 64, 47.8, mw * 0.7, 1.5)], lip, 0.75, 0.6)
    c.soft([("l", [(64 - mw, 46.3 + bend), (64, 46.2), (64 + mw, 46.3 + bend)], 0.8)], (58, 26, 24), 0.95, 0.3)
    c.soft([("e", 64, 50.6, mw * 0.6, 1.1)], dark, 0.5, 0.9)
    c.soft([("e", 64, 43.3, 1.2, 1.4)], dark, 0.3, 0.6)
    c.clip = None


def cloth_base(c, x0, y0, x1, y1, cloth, rnd):
    c.vgrad(x0, y0, x1, y1, cloth, mul(cloth, 0.9))
    c.grain(x0, y0, x1, y1, rnd, 0.14, 4)


def folds(c, strokes, cloth, strength=1.0):
    for pts, w in strokes:
        c.soft([("l", pts, w)], mul(cloth, 0.6), 0.5 * strength, 1.3)
        c.soft([("l", [(x + w * 0.9, y) for x, y in pts], w * 0.7)], mix(cloth, (255, 255, 250), 0.6), 0.4 * strength, 1.0)


def draw_torso(c, cloth, under, senpai, rnd, dirt):
    x0 = 128
    c.set_clip(128, 0, 256, 64)
    cloth_base(c, x0, 0, x0 + 128, 64, cloth, rnd)
    shade = mul(cloth, 0.55)
    # front 0..64, back 64..128; sides at 0 / 64 / 128 fall into shadow (under the arms)
    c.soft([("e", x0 + 0, 34, 9, 36), ("e", x0 + 64, 34, 10, 36), ("e", x0 + 128, 34, 9, 36)], shade, 0.6, 3.5)
    c.soft([("e", x0 + 0, 14, 7, 9), ("e", x0 + 64, 14, 8, 9), ("e", x0 + 128, 14, 7, 9)], mul(cloth, 0.35), 0.45, 2.5)
    # chest volume and belly sag
    c.soft([("e", x0 + 19, 20, 9, 6), ("e", x0 + 45, 20, 9, 6)], mix(cloth, (255, 255, 250), 0.7), 0.45, 3.0)
    c.soft([("l", [(x0 + 10, 30), (x0 + 22, 32.5), (x0 + 30, 31)], 2.0), ("l", [(x0 + 34, 31), (x0 + 42, 32.5), (x0 + 54, 30)], 2.0)], shade, 0.3, 1.8)
    folds(c, [([(x0 + 9, 40), (x0 + 15, 52), (x0 + 13, 63)], 1.6), ([(x0 + 52, 38), (x0 + 47, 50), (x0 + 50, 63)], 1.6),
              ([(x0 + 22, 50), (x0 + 30, 56), (x0 + 42, 51)], 1.4), ([(x0 + 76, 22), (x0 + 82, 44), (x0 + 79, 63)], 1.8),
              ([(x0 + 116, 22), (x0 + 110, 44), (x0 + 113, 63)], 1.8), ([(x0 + 88, 54), (x0 + 96, 58), (x0 + 106, 54)], 1.4)], cloth)
    # shirt bloused over the belt
    c.soft([("r", x0, 59, x0 + 128, 64)], shade, 0.6, 1.6)
    # back: spine hollow and shoulder blades
    c.soft([("l", [(x0 + 96, 14), (x0 + 96, 60)], 2.4)], shade, 0.32, 2.2)
    c.soft([("e", x0 + 83, 20, 8, 6), ("e", x0 + 109, 20, 8, 6)], mix(cloth, (255, 255, 250), 0.7), 0.35, 3.0)
    c.soft([("l", [(x0 + 70, 11), (x0 + 122, 11)], 0.8)], shade, 0.45, 0.5)
    # front: collar opening with undershirt, placket, buttons
    fc = x0 + 32
    c.soft([("p", [(fc - 8.5, 0), (fc + 8.5, 0), (fc, 12.5)])], under, 1.0, 0.4)
    c.soft([("l", [(fc - 9, 0), (fc, 13), (fc + 9, 0)], 1.5)], mul(cloth, 0.62), 0.9, 0.5)
    c.soft([("l", [(fc - 10.5, 0), (fc - 1, 14.5)], 1.2), ("l", [(fc + 10.5, 0), (fc + 1, 14.5)], 1.2)], mix(cloth, (255, 255, 250), 0.7), 0.6, 0.6)
    c.soft([("l", [(fc - 1.6, 13), (fc - 1.6, 64)], 0.8)], shade, 0.6, 0.4)
    c.soft([("l", [(fc + 2.8, 13), (fc + 2.8, 64)], 0.7)], shade, 0.35, 0.5)
    for by in (20, 31, 42, 53):
        c.soft([("e", fc + 0.6, by, 1.15, 1.15)], mul(cloth, 0.5), 0.9, 0.3)
        c.soft([("e", fc + 0.3, by - 0.3, 0.6, 0.6)], mul(cloth, 1.05), 0.8, 0.2)
    if senpai:
        c.soft([("r", x0 + 7, 21, x0 + 27, 23.5), ("r", x0 + 37, 21, x0 + 57, 23.5)], under, 0.9, 0.35)
    else:
        # first-years: name patch sewn on the chest (blank: names are placeholders)
        c.soft([("r", x0 + 15, 19, x0 + 49, 31)], mul(cloth, 0.5), 0.7, 0.8)
        c.soft([("r", x0 + 15.5, 19.5, x0 + 48.5, 30.5)], (226, 222, 208), 1.0, 0.3)
        c.soft([("l", [(x0 + 21, 25), (x0 + 30, 24.6), (x0 + 43, 25.3)], 2.6)], (40, 40, 52), 0.85, 0.6)
    # ground-in dirt
    for _ in range(dirt):
        dx, dy = rnd.uniform(4, 124), rnd.uniform(26, 62)
        c.soft([("e", x0 + dx, dy, rnd.uniform(3, 8), rnd.uniform(2, 6))], (128, 98, 66), rnd.uniform(0.12, 0.3), 2.5)
    c.clip = None


def draw_limbs(c, cloth, under, skin, sock, rnd, dirt):
    dark = mul(skin, 0.55)
    lite = mix(skin, (255, 236, 214), 0.45)
    # upper arm: short sleeve over skin
    c.set_clip(0, 64, 32, 128)
    c.vgrad(0, 64, 32, 128, skin, mul(skin, 0.92))
    cloth_base(c, 0, 64, 32, 100, cloth, rnd)
    folds(c, [([(8, 70), (11, 84), (9, 98)], 1.4), ([(23, 74), (20, 88), (22, 98)], 1.2)], cloth)
    c.soft([("r", 0, 97.5, 32, 100)], mul(cloth, 0.5), 0.8, 0.5)
    c.soft([("r", 0, 100, 32, 105)], mul(skin, 0.45), 0.6, 1.2)
    c.soft([("e", 16, 114, 4, 9)], lite, 0.35, 2.0)
    c.round_shade(0, 64, 32, 128, 0.5)
    # forearm and hand
    c.set_clip(32, 64, 64, 128)
    c.vgrad(32, 64, 64, 128, mul(skin, 0.97), mul(skin, 0.9))
    c.grain(32, 64, 64, 128, rnd, 0.1, 3)
    c.soft([("e", 48, 82, 4, 14)], lite, 0.35, 2.2)
    c.soft([("l", [(32, 108), (64, 108)], 1.2)], dark, 0.4, 0.8)
    c.soft([("l", [(41, 117), (41, 128)], 0.8), ("l", [(48, 116), (48, 128)], 0.8), ("l", [(55, 117), (55, 128)], 0.8)], dark, 0.6, 0.4)
    c.soft([("l", [(36, 113), (60, 113)], 2.0)], lite, 0.3, 1.0)
    c.round_shade(32, 64, 64, 128, 0.5)
    # thigh
    c.set_clip(64, 64, 96, 128)
    cloth_base(c, 64, 64, 96, 128, mul(cloth, 0.97), rnd)
    folds(c, [([(72, 66), (76, 90), (74, 126)], 1.6), ([(89, 70), (86, 96), (88, 126)], 1.4), ([(74, 112), (80, 117), (88, 113)], 1.3)], cloth)
    c.soft([("r", 64, 64, 96, 70)], mul(cloth, 0.5), 0.5, 2.0)
    c.soft([("e", 80, 122, 9, 6)], (120, 92, 62), 0.12 + 0.07 * dirt, 2.5)
    c.round_shade(64, 64, 96, 128, 0.45)
    # shin: pants gathered below the knee, long socks
    c.set_clip(96, 64, 128, 128)
    cloth_base(c, 96, 64, 128, 87, mul(cloth, 0.94), rnd)
    c.soft([("e", 112, 70, 9, 5)], (120, 92, 62), 0.14 + 0.08 * dirt, 2.2)
    folds(c, [([(104, 66), (106, 84)], 1.2), ([(119, 66), (117, 84)], 1.2), ([(111, 72), (112, 85)], 1.0)], cloth)
    c.soft([("r", 96, 84.5, 128, 87)], mul(cloth, 0.45), 0.85, 0.5)
    c.vgrad(96, 87, 128, 128, sock, mul(sock, 0.8))
    c.soft([("r", 96, 87, 128, 91)], (10, 10, 16), 0.6, 1.0)
    c.soft([("e", 112, 104, 4, 12)], mix(sock, (200, 200, 220), 0.35), 0.4, 2.0)
    c.round_shade(96, 64, 128, 128, 0.5)
    # neck
    c.set_clip(224, 64, 256, 96)
    c.vgrad(224, 64, 256, 96, mul(skin, 0.62), mul(skin, 0.9))
    c.soft([("l", [(240, 70), (240, 96)], 3.0)], lite, 0.25, 2.0)
    c.round_shade(224, 64, 256, 96, 0.4)
    c.clip = None


def draw_gear(c, cloth, cap, rnd):
    # shoe: black spikes with white stripes
    c.set_clip(128, 64, 160, 96)
    c.vgrad(128, 64, 160, 96, (40, 40, 44), (18, 18, 20))
    c.soft([("l", [(128, 78), (160, 71)], 1.6), ("l", [(128, 84), (160, 77)], 1.6)], (190, 188, 180), 0.85, 0.4)
    c.soft([("r", 128, 90, 160, 96)], (70, 58, 44), 0.9, 0.5)
    # brim
    c.set_clip(128, 96, 160, 128)
    c.vgrad(128, 96, 160, 128, mul(cap, 1.3), mul(cap, 0.8))
    c.soft([("l", [(130, 124), (158, 124)], 1.0)], mul(cap, 0.5), 0.8, 0.5)
    # cap crown: wrapped, front centre in the middle
    c.set_clip(160, 64, 224, 96)
    c.vgrad(160, 64, 224, 96, mul(cap, 1.5), mul(cap, 0.95))
    c.grain(160, 64, 224, 96, rnd, 0.12, 3)
    for sx in range(160, 225, 8):
        c.soft([("l", [(sx, 64), (sx, 96)], 0.7)], mul(cap, 0.5), 0.7, 0.4)
    c.soft([("e", 192, 80, 9, 9)], mix(cap, (200, 200, 220), 0.3), 0.35, 3.0)
    c.soft([("r", 160, 92.5, 224, 96)], mul(cap, 0.4), 0.8, 0.8)
    c.round_shade(160, 64, 224, 96, 0.4)
    # pelvis: belt on top, pants below; buckle at the front centre (1/4)
    c.set_clip(160, 96, 224, 128)
    cloth_base(c, 160, 96, 224, 128, mul(cloth, 0.93), rnd)
    c.soft([("e", 160, 114, 5, 16), ("e", 192, 114, 6, 16), ("e", 224, 114, 5, 16)], mul(cloth, 0.55), 0.5, 2.5)
    c.soft([("l", [(176, 107), (176, 128)], 1.6)], mul(cloth, 0.5), 0.6, 0.8)
    c.soft([("l", [(168, 112), (175, 124)], 1.4), ("l", [(184, 112), (177, 124)], 1.4)], mul(cloth, 0.6), 0.4, 1.2)
    c.soft([("r", 160, 106, 224, 109)], mul(cloth, 0.45), 0.6, 1.0)
    c.rect(160, 96, 224, 106, (20, 20, 22))
    c.soft([("r", 160, 97.5, 224, 99.5)], (70, 70, 74), 0.6, 0.6)
    for lx in (164, 188, 200, 212):
        c.soft([("r", lx, 96, lx + 2.2, 107)], mul(cloth, 0.8), 1.0, 0.25)
    c.soft([("r", 173, 97.5, 179, 104.5)], (170, 162, 138), 1.0, 0.3)
    c.clip = None


def make(name, seed, senpai):
    rnd = random.Random(seed)
    skin = rnd.choice([(204, 152, 114), (190, 138, 100), (214, 164, 126), (180, 128, 92)])
    if senpai:
        cloth, under, cap, sock = (146, 148, 154), (24, 24, 28), (22, 22, 24), (24, 24, 28)
        face = dict(brow_tilt=rnd.uniform(1.4, 2.4), brow_w=rnd.uniform(2.0, 2.5), eye_open=rnd.uniform(0.75, 0.95),
                    mouth_bend=rnd.uniform(0.6, 1.5), mouth_w=rnd.uniform(6.0, 7.5))
        dirt = 2
    else:
        cloth, under, cap, sock = (216, 210, 194), (30, 36, 72), (32, 38, 76), (30, 36, 72)
        face = dict(brow_tilt=rnd.uniform(-1.0, 0.7), brow_w=rnd.uniform(1.5, 2.0), eye_open=rnd.uniform(0.9, 1.2),
                    mouth_bend=rnd.uniform(-0.3, 0.8), mouth_w=rnd.uniform(5.0, 6.5))
        dirt = rnd.randint(2, 5)
    face.update(eye_gap=rnd.uniform(9.2, 10.4), look=rnd.uniform(-0.4, 0.4), hair=rnd.uniform(0.78, 0.92))
    c = Canvas()
    draw_head(c, skin, face, rnd)
    draw_torso(c, cloth, under, senpai, rnd, dirt)
    draw_limbs(c, cloth, under, skin, sock, rnd, dirt)
    draw_gear(c, cloth, cap, rnd)
    img = c.finish(seed)
    img.save(os.path.join(OUT, name + ".png"), optimize=True)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for i in range(4):
        make(f"Freshman{i}", 100 + i, False)
    for i in range(3):
        make(f"Senpai{i}", 200 + i, True)
    print("wrote", OUT)
