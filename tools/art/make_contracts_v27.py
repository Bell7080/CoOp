# The pictures on the shop's job sheets (v0.27): one per kind of job, the curse notice and the "taken" stamp.
# python tools/art/make_contracts_v27.py  ->  Assets/_Game/Art/Fx/Contract*.png
import os
import random
from PIL import Image, ImageDraw, ImageFilter

out = os.path.join(os.path.dirname(__file__), "../../Assets/_Game/Art/Fx")
W, H, S = 192, 256, 4
INK = (34, 38, 60)
RED = (178, 30, 26)


def sheet(colour, seed):
    random.seed(seed)
    img = Image.new("RGB", (W, H))
    for y in range(H):
        for x in range(W):
            n = random.randint(-7, 7)
            img.putpixel((x, y), tuple(max(0, min(255, c + n - (10 if (y // 16) % 2 else 0) // 3)) for c in colour))
    return img


def draw(name, colour, fn, seed):
    big = Image.new("RGBA", (W * S, H * S))
    d = ImageDraw.Draw(big)
    fn(d)
    ink = big.resize((W, H), Image.LANCZOS)
    img = sheet(colour, seed).convert("RGBA")
    img = Image.alpha_composite(img, ink)
    pin = ImageDraw.Draw(img)
    pin.ellipse([W // 2 - 8, 6, W // 2 + 8, 22], fill=(190, 30, 30, 255))
    pin.ellipse([W // 2 - 5, 8, W // 2, 13], fill=(255, 150, 140, 255))
    img.convert("RGB").save(f"{out}/Contract{name}.png")


def s(*v): return [a * S for a in v]


def drain(d):
    d.rounded_rectangle(s(58, 60, 134, 122), 10 * S, outline=INK, width=6 * S)
    for x in (78, 108): d.rectangle(s(x, 36, x + 8, 60), fill=INK)
    d.line(s(96, 122, 96, 140), fill=INK, width=8 * S)
    d.arc(s(66, 126, 126, 176), 0, 200, fill=INK, width=8 * S)
    d.polygon(s(100, 68, 82, 96, 95, 96, 88, 116, 112, 86, 98, 86), fill=RED)
    for i in range(3): d.rounded_rectangle(s(42 + i * 38, 200, 70 + i * 38, 228), 3 * S, outline=INK, width=4 * S)


def alive(d):
    for i, x in enumerate((44, 82, 120)):
        d.pieslice(s(x - 16, 84, x + 44, 190), 180, 360, fill=INK)
        d.rectangle(s(x - 16, 136, x + 44, 170), fill=INK)
        for e in (x + 4, x + 20): d.ellipse(s(e, 104, e + 8, 114), fill=(240, 240, 230))
        d.rounded_rectangle(s(x + 10, 116, x + 18, 146), 4 * S, fill=(140, 150, 170))
    d.line(s(60, 208, 88, 232, 136, 186), fill=RED, width=9 * S, joint="curve")


def kill(d):
    d.rounded_rectangle(s(46, 66, 146, 150), 8 * S, outline=INK, width=7 * S)
    d.line(s(70, 66, 54, 40), fill=INK, width=5 * S); d.line(s(122, 66, 138, 40), fill=INK, width=5 * S)
    for x in (76, 116):
        d.line(s(x - 9, 92, x + 9, 110), fill=INK, width=6 * S); d.line(s(x + 9, 92, x - 9, 110), fill=INK, width=6 * S)
    d.arc(s(78, 120, 114, 148), 180, 360, fill=INK, width=5 * S)
    d.line(s(64, 150, 54, 196), fill=INK, width=6 * S); d.line(s(128, 150, 138, 196), fill=INK, width=6 * S)
    d.ellipse(s(26, 40, 166, 214), outline=RED, width=7 * S); d.line(s(46, 66, 146, 190), fill=RED, width=7 * S)


def early(d):
    d.ellipse(s(40, 56, 152, 168), outline=INK, width=7 * S)
    d.line(s(96, 112, 96, 74), fill=INK, width=7 * S); d.line(s(96, 112, 122, 124), fill=INK, width=7 * S)
    d.rectangle(s(88, 38, 104, 56), fill=INK)
    d.polygon(s(60, 214, 116, 214, 116, 198, 146, 222, 116, 246, 116, 230, 60, 230), fill=RED)


def breakers(d):
    d.rounded_rectangle(s(44, 44, 148, 178), 6 * S, outline=INK, width=6 * S)
    for i in range(3):
        y = 62 + i * 38
        d.rounded_rectangle(s(62, y, 130, y + 24), 5 * S, outline=INK, width=4 * S)
        d.rounded_rectangle(s(100, y + 3, 127, y + 21), 4 * S, fill=RED)
    d.ellipse(s(78, 192, 114, 228), outline=INK, width=5 * S)
    for x0, y0, x1, y1 in ((96, 184, 96, 176), (66, 210, 56, 210), (126, 210, 136, 210)): d.line(s(x0, y0, x1, y1), fill=INK, width=5 * S)
    d.rectangle(s(88, 228, 104, 240), fill=INK)


def curse(d):
    c = (235, 220, 255)
    d.ellipse(s(44, 48, 148, 146), fill=c); d.rounded_rectangle(s(70, 122, 122, 172), 6 * S, fill=c)
    for x in (62, 104): d.ellipse(s(x, 84, x + 28, 114), fill=(50, 14, 76))
    d.polygon(s(96, 114, 88, 130, 104, 130), fill=(50, 14, 76))
    for x in (80, 93, 106): d.line(s(x, 146, x, 172), fill=(50, 14, 76), width=4 * S)
    d.polygon(s(100, 184, 76, 216, 94, 216, 84, 244, 118, 206, 100, 206), fill=(255, 225, 90))


draw("Drain", (226, 220, 200), drain, 1)
draw("Alive", (206, 222, 226), alive, 2)
draw("Kill", (232, 212, 196), kill, 3)
draw("Early", (222, 226, 198), early, 4)
draw("Breakers", (230, 222, 186), breakers, 5)
draw("Curse", (72, 22, 104), curse, 6)

n = 160
st = Image.new("RGBA", (n * S, n * S))
d = ImageDraw.Draw(st)
d.ellipse(s(10, 10, 150, 150), outline=(200, 24, 20, 235), width=9 * S)
d.line(s(46, 84, 72, 110, 118, 54), fill=(200, 24, 20, 235), width=14 * S, joint="curve")
st = st.resize((n, n), Image.LANCZOS).rotate(12, Image.BICUBIC)
random.seed(9)
for y in range(n):
    for x in range(n):
        r, g, b, a = st.getpixel((x, y))
        if a and random.random() < 0.16: st.putpixel((x, y), (r, g, b, a // 3))
st.save(f"{out}/ContractStamp.png")
