# The painted fronts of the things on Korean walls (make_korean_signs.py models them) and the steel of the office locker
# (make_wardrobes.py, Wardrobe_KS). All drawn here: shop names, prices and notices are made up, there are no phone numbers.
# usage: python korean_signs.py <font.ttf> <out dir>
import os, random, sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

FONT, OUT = sys.argv[1:3]
os.makedirs(OUT, exist_ok=True)
S = 4                                       # drawn at four times the size


def grime(im, seed, rust=0.0, dirt=0.55):
    random.seed(seed); w, h = im.size
    def noise(cell, contrast):
        n = Image.new("L", (max(2, w // cell), max(2, h // cell))); n.putdata([random.randrange(256) for _ in range(n.width * n.height)])
        return n.resize((w, h), Image.BICUBIC).point(lambda v: max(0, min(255, int((v - 128) * contrast + 128))))
    blot = ImageChops.multiply(noise(w // 5, 1.6), noise(w // 14, 1.2))
    low = Image.linear_gradient("L").resize((w, h)).point(lambda v: int(max(0, v - 110) * 1.0))
    im = Image.composite(Image.new("RGB", (w, h), (52, 40, 26)), im, ImageChops.add(blot, low).point(lambda v: int(v * dirt)))
    if rust:
        spots = noise(w // 16, 1.15).point(lambda v: 255 if v > 255 - 30 * rust else 0).filter(ImageFilter.GaussianBlur(S))
        im = Image.composite(Image.new("RGB", (w, h), (92, 44, 22)), im, spots)
    return im


def sheet(w, h, c): im = Image.new("RGB", (w * S, h * S), c); return im, ImageDraw.Draw(im)
def text(d, x, y, t, size, c, anchor="mm"): d.text((x * S, y * S), t, font=ImageFont.truetype(FONT, size * S), fill=c, anchor=anchor)
def box(d, x0, y0, x1, y1, c, line=None, width=1): d.rectangle((x0 * S, y0 * S, x1 * S, y1 * S), fill=c, outline=line, width=width * S)
def save(im, name, seed, **k): im = grime(im, seed, **k); im.resize((im.width // S, im.height // S), Image.LANCZOS).save(f"{OUT}/{name}.png")


im, d = sheet(256, 192, (112, 120, 112))                                        # letter boxes, 4 x 3
for r in range(3):
    for c in range(4):
        x, y = c * 64, r * 64
        box(d, x + 3, y + 3, x + 60, y + 60, (146, 152, 140), (74, 80, 74)); box(d, x + 12, y + 11, x + 51, y + 17, (24, 24, 22))
        box(d, x + 17, y + 25, x + 46, y + 43, (206, 200, 176)); text(d, x + 32, y + 34, f"{3 - r}0{c + 1}", 15, (30, 30, 34)); d.ellipse([(x + 29) * S, (y + 48) * S, (x + 35) * S, (y + 54) * S], fill=(50, 48, 44))
save(im, "mailbox", 3, rust=0.55)

im, d = sheet(256, 112, (96, 100, 96))                                          # electricity meters, one for each flat
for c in range(4):
    x = c * 64
    box(d, x + 4, 6, x + 59, 106, (58, 62, 60)); d.ellipse([(x + 8) * S, 12 * S, (x + 55) * S, 59 * S], fill=(208, 204, 184), outline=(26, 26, 26), width=2 * S)
    box(d, x + 15, 26, x + 48, 38, (22, 22, 22)); text(d, x + 32, 32, ("04817", "11250", "00963", "27704")[c], 10, (232, 228, 210)); box(d, x + 16, 45, x + 47, 48, (150, 40, 30))
    box(d, x + 10, 70, x + 53, 90, (214, 206, 176)); text(d, x + 32, 80, ("101호", "102호", "201호", "상가")[c], 13, (34, 32, 30))
save(im, "meters", 5, rust=0.45)

im, d = sheet(256, 192, (196, 46, 34))                                          # the menu of the snack bar
box(d, 5, 5, 250, 186, (238, 226, 190)); box(d, 5, 5, 250, 38, (40, 92, 62)); text(d, 128, 22, "두더지 분식", 25, (246, 236, 200))
for k, (a, b) in enumerate((("떡볶이", "3,500"), ("순대", "4,000"), ("라면", "3,500"), ("김밥", "3,000"), ("어묵", "1,000"))): text(d, 18, 55 + k * 28, a, 23, (44, 30, 24), "lm"); text(d, 238, 55 + k * 28, b, 21, (176, 36, 28), "rm")
save(im, "menu", 7)

im, d = sheet(256, 192, (118, 92, 60))                                          # bills stuck over each other (three sheets side by side here)
box(d, 0, 0, 85, 191, (236, 206, 60)); text(d, 43, 34, "열쇠", 34, (170, 24, 20)); text(d, 43, 76, "24시", 32, (24, 24, 30)); text(d, 43, 112, "출장", 28, (24, 24, 30)); box(d, 6, 134, 79, 184, (170, 24, 20)); text(d, 43, 159, "번호키", 21, (250, 240, 210))
box(d, 86, 0, 170, 191, (226, 224, 214)); text(d, 128, 30, "방 있음", 23, (24, 40, 110)); text(d, 128, 66, "보증금", 19, (30, 30, 34)); text(d, 128, 90, "상담", 19, (30, 30, 34)); text(d, 128, 120, "주인 직접", 17, (150, 30, 26))
for k in range(7): box(d, 88 + k * 12, 146, 98 + k * 12, 190, (214, 212, 202), (120, 118, 110))
box(d, 171, 0, 255, 191, (72, 128, 176)); text(d, 213, 36, "이사", 34, (250, 246, 220)); text(d, 213, 78, "용달", 30, (250, 226, 90)); text(d, 213, 120, "당일", 27, (250, 246, 220)); text(d, 213, 156, "친절", 27, (250, 246, 220))
save(im, "flyers", 11)

im, d = sheet(192, 256, (228, 224, 208))                                        # the landlord's notice
box(d, 7, 7, 184, 248, (228, 224, 208), (40, 40, 44), 2); text(d, 96, 36, "정전 안내", 34, (168, 26, 22)); box(d, 18, 58, 174, 60, (40, 40, 44))
for k, t in enumerate(("전기 요금이", "밀려서 오늘 밤", "전기가 끊깁니다", "문을 꼭 잠그고", "나오지 마세요")): text(d, 96, 84 + k * 28, t, 21, (34, 34, 38))
text(d, 96, 230, "관리인", 20, (34, 34, 38)); d.ellipse([132 * S, 214 * S, 164 * S, 246 * S], outline=(186, 34, 28), width=2 * S)
save(im, "notice", 13)

im, d = sheet(192, 128, (240, 232, 204))                                        # a hand-written card in the shop
text(d, 96, 38, "외상 사절", 38, (176, 28, 24)); box(d, 14, 64, 178, 67, (176, 28, 24)); text(d, 96, 94, "CCTV 촬영중", 27, (30, 34, 60))
save(im, "nocredit", 17)

steel = grime(Image.new("RGB", (512, 512), (122, 134, 122)), 23, rust=0.35, dirt=0.40); d = ImageDraw.Draw(steel); random.seed(4)
for _ in range(46): x, y = random.randrange(512), random.randrange(512); d.line([x, y, x + random.randrange(-26, 26), y + random.randrange(-60, 60)], fill=random.choice([(156, 164, 152), (86, 92, 84)]), width=2)
steel.resize((128, 128), Image.LANCZOS).save(f"{OUT}/wardrobe_ks_wood.png")
