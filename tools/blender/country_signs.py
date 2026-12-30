# The painted fronts of the things on the walls of Japan, China and the USA (make_korean_signs.py models them).
# All drawn here: names, prices and notices are made up, there are no phone numbers. Lettering: Noto Serif KR, IBM Plex Sans (OFL).
# usage: python country_signs.py <font.ttf> <serif font.ttf> <out dir>
import os, sys
SANS, SERIF, OUT = sys.argv[1:4]
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "korean_signs.py"), encoding="utf-8").read()
sys.argv = [sys.argv[0], SANS, OUT]
exec(compile(src[:src.index("im, d = sheet(256, 192, (112")], "korean_signs", "exec"))


def han(d, x, y, t, size, c, anchor="mm"):
    f = ImageFont.truetype(SERIF, size * S)
    try: f.set_variation_by_name("Black")
    except OSError: pass
    d.text((x * S, y * S), t, font=f, fill=c, anchor=anchor)
def down(d, x, y, t, size, c, step=None):
    for k, ch in enumerate(t): han(d, x, y + k * (step or size * 1.12), ch, size, c)
def disc(d, x, y, r, c, line=None, width=2): d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=c, outline=line, width=width * S)
def wood(im, d, dark, seed):
    random.seed(seed)
    for _ in range(im.width // 6): x, y = random.randrange(im.width), random.randrange(im.height); d.line([x, y, x + random.randrange(40 * S, 160 * S), y + random.randrange(-6, 6)], fill=dark, width=random.randrange(1, S))
RED, CR, INK, GOLD = (170, 36, 28), (232, 222, 196), (30, 26, 24), (230, 184, 74)

# ---- Japan
im, d = sheet(256, 192, (206, 178, 130)); wood(im, d, (178, 146, 98), 1); box(d, 0, 0, 255, 8, (70, 44, 28)); han(d, 222, 48, "御", 36, INK); han(d, 222, 94, "品", 36, INK); han(d, 222, 140, "書", 36, INK)
for k, (a, b) in enumerate((("天ぷら", "九百"), ("うどん", "五百"), ("おでん", "四百"), ("お茶", "百"))): box(d, 152 - k * 46, 20, 190 - k * 46, 182, (238, 228, 200)); down(d, 171 - k * 46, 40, a, 24, INK, 27); down(d, 171 - k * 46, 136 if len(b) > 1 else 150, b, 20, RED, 23)
save(im, "jp_menu", 41)
im, d = sheet(256, 128, (84, 54, 34)); wood(im, d, (62, 38, 24), 2)                    # the inn's keys
for k, n in enumerate(("松", "竹", "梅", "櫻", "菊", "藤", "萩", "蘭")):
    x, y = 32 + k % 4 * 64, 32 + k // 4 * 64; d.line([(x) * S, (y - 27) * S, x * S, (y - 14) * S], fill=(190, 160, 90), width=2 * S); disc(d, x, y - 26, 3, (200, 170, 96))
    if k == 5: continue
    box(d, x - 14, y - 16, x + 14, y + 28, (216, 190, 142), (110, 78, 48)); han(d, x, y + 5, n, 24, INK)
save(im, "jp_keys", 43)
im, d = sheet(64, 256, CR); box(d, 3, 3, 60, 252, CR, RED, 2); down(d, 32, 34, "火の用心", 44, RED, 62); save(im, "jp_fire", 45)
im, d = sheet(192, 256, (236, 230, 212)); box(d, 6, 6, 185, 249, (236, 230, 212), INK, 2); down(d, 152, 46, "停電注意", 40, RED, 52)
down(d, 104, 40, "本日より電氣", 23, INK, 30); down(d, 68, 40, "を停止致します", 23, INK, 29); down(d, 32, 118, "管理人", 22, INK, 28); d.rectangle((20 * S, 206 * S, 44 * S, 230 * S), outline=RED, width=2 * S); han(d, 32, 218, "印", 17, RED)
save(im, "jp_notice", 47)
im, d = sheet(256, 128, (30, 122, 74)); box(d, 6, 6, 249, 121, (30, 122, 74), CR, 3); han(d, 160, 62, "非常口", 54, CR)      # the way out
disc(d, 46, 32, 9, CR); d.line([(50 * S, 44 * S), (40 * S, 70 * S), (56 * S, 84 * S), (46 * S, 106 * S)], fill=CR, width=10 * S, joint="curve"); d.line([(40 * S, 72 * S), (24 * S, 88 * S)], fill=CR, width=9 * S); d.line([(28 * S, 56 * S), (48 * S, 50 * S), (66 * S, 62 * S)], fill=CR, width=7 * S)
save(im, "jp_exit", 49)
im, d = sheet(192, 256, (36, 62, 122)); box(d, 8, 8, 183, 247, (36, 62, 122), CR, 3); disc(d, 96, 92, 66, RED); han(d, 96, 88, "酒", 84, CR); han(d, 96, 196, "冷えてます", 32, CR); han(d, 96, 230, "大人の味", 18, GOLD); save(im, "jp_sake", 51, rust=.7)
im, d = sheet(256, 192, (38, 54, 104))                                                   # the curtains of the two baths
box(d, 128, 0, 255, 191, (150, 34, 34)); box(d, 0, 0, 255, 10, (120, 84, 50)); han(d, 64, 82, "ゆ", 96, CR); han(d, 192, 82, "ゆ", 96, CR); han(d, 64, 160, "男", 34, CR); han(d, 192, 160, "女", 34, CR); save(im, "jp_yu", 53)

# ---- China
im, d = sheet(192, 192, (178, 36, 26))                                                   # hung by its corner
for q, w in ((86, 3), (76, 1)): d.polygon([(96 * S, (96 - q) * S), ((96 + q) * S, 96 * S), (96 * S, (96 + q) * S), ((96 - q) * S, 96 * S)], outline=GOLD, width=w * S)
han(d, 96, 93, "福", 84, GOLD); save(im, "cn_fu", 61)
im, d = sheet(192, 256, (176, 34, 26))                                                   # a pair of door verses (side by side here)
for x, t in ((48, "出入平安"), (144, "生意興隆")): box(d, x - 42, 5, x + 42, 250, (176, 34, 26), GOLD, 2); down(d, x, 38, t, 50, (34, 20, 16), 60)
save(im, "cn_verses", 63)
im, d = sheet(256, 192, (34, 74, 54)); box(d, 6, 6, 249, 185, (34, 74, 54), GOLD, 2); han(d, 128, 28, "平安茶樓", 32, GOLD)
for k, (a, b) in enumerate((("叉燒飯", "八元"), ("牛肉麵", "九元"), ("豆腐湯", "五元"), ("香茶", "二元"))): han(d, 22, 66 + k * 33, a, 25, CR, "lm"); han(d, 234, 66 + k * 33, b, 23, GOLD, "rm")
save(im, "cn_menu", 65)
im, d = sheet(256, 160, (92, 66, 44)); random.seed(5)                                    # bills, one over another
for x, y, w, h, c, f, t, s in ((4, 6, 78, 70, (222, 214, 192), RED, "招租", 32), (90, 2, 80, 58, (226, 190, 60), INK, "通渠", 32), (176, 10, 76, 80, (196, 84, 74), CR, "搬屋", 30), (12, 84, 84, 70, (140, 170, 188), INK, "開鎖", 34), (102, 68, 70, 88, (226, 220, 204), INK, "尋貓", 28), (178, 96, 74, 58, (222, 214, 192), RED, "收電器", 22)): box(d, x, y, x + w, y + h, c, (70, 56, 40)); han(d, x + w / 2, y + h * (.42 if t != "尋貓" else .82), t, s, f)
disc(d, 137, 98, 17, (60, 50, 44)); [d.polygon([((137 + q * 14 - 6) * S, 88 * S), ((137 + q * 14 + 6) * S, 88 * S), ((137 + q * 15) * S, 74 * S)], fill=(60, 50, 44)) for q in (-1, 1)]; [disc(d, 137 + q * 7, 95, 3, GOLD) for q in (-1, 1)]
for x, y in ((14, 62), (100, 48), (22, 140), (186, 140)): box(d, x, y - 4, x + 50, y - 1, (120, 104, 84))
save(im, "cn_bills", 67)
im, d = sheet(192, 256, (24, 60, 40)); disc(d, 96, 60, 54, RED, GOLD, 4); han(d, 96, 58, "當", 72, GOLD); down(d, 96, 142, "押店", 62, GOLD, 70); box(d, 3, 3, 188, 252, None, GOLD, 3); save(im, "cn_pawn", 69, rust=.5)
im, d = sheet(256, 128, CR); box(d, 5, 5, 250, 122, CR, RED, 3); disc(d, 52, 64, 40, CR, RED, 8); box(d, 26, 58, 76, 69, INK); d.line([(26 * S, 36 * S), (78 * S, 92 * S)], fill=RED, width=8 * S); han(d, 168, 44, "禁止", 46, RED); han(d, 168, 92, "吸煙", 46, RED); save(im, "cn_nosmoke", 71)
im, d = sheet(256, 192, (118, 122, 112))                                                 # letter boxes with their owners' names
for k in range(12): x, y = k % 4 * 64, k // 4 * 64; box(d, x + 3, y + 3, x + 60, y + 60, ((132, 140, 124), (152, 60, 46), (108, 128, 118))[k * 5 % 3], (66, 70, 64)); box(d, x + 12, y + 12, x + 51, y + 18, (24, 24, 22)); box(d, x + 18, y + 26, x + 45, y + 46, CR); han(d, x + 32, y + 35, "陳李張黃何林吳周鄭梁馬謝"[k], 17, INK)
save(im, "cn_mailbox", 73, rust=.7)

# ---- the USA
im, d = sheet(256, 192, (30, 34, 32)); box(d, 0, 0, 255, 191, (30, 36, 33), (126, 88, 54), 6); text(d, 128, 28, "TODAY'S SPECIAL", 24, (240, 200, 90))
for k, (a, b) in enumerate((("CORN DOG", "1.50"), ("MEAT LOAF", "3.75"), ("CHERRY PIE", "2.00"), ("COFFEE", "0.50"))): text(d, 20, 64 + k * 31, a, 24, (232, 228, 214), "lm"); text(d, 236, 64 + k * 31, b, 22, (236, 150, 120), "rm")
save(im, "us_menu", 81)
im, d = sheet(256, 112, (236, 232, 218)); box(d, 6, 6, 249, 105, (236, 232, 218), (150, 30, 24), 3); text(d, 128, 55, "EXIT", 84, (178, 30, 24)); save(im, "us_exit", 83)
im, d = sheet(256, 160, (236, 226, 196)); box(d, 6, 6, 249, 153, (170, 38, 30), (236, 226, 196), 4); text(d, 128, 44, "ICE COLD", 38, (240, 230, 204)); text(d, 128, 92, "SODA", 60, (246, 206, 90)); text(d, 128, 135, "5 CENTS", 22, (240, 230, 204)); save(im, "us_soda", 85, rust=1.0)
im, d = sheet(192, 192, (224, 220, 204)); d.polygon([(q * S, w * S) for q, w in ((96, 4), (188, 96), (96, 188), (4, 96))], fill=(214, 170, 40), outline=INK, width=4 * S); text(d, 96, 78, "MOLE", 38, INK); text(d, 96, 116, "XING", 38, INK); save(im, "us_road", 87, rust=.8)
im, d = sheet(192, 256, (228, 222, 200)); text(d, 96, 34, "LOST CAT", 38, (170, 30, 24)); box(d, 36, 60, 156, 164, (150, 146, 134)); disc(d, 96, 120, 32, (50, 44, 40)); [d.polygon([((96 + q * 24 - 11) * S, 100 * S), ((96 + q * 24 + 11) * S, 100 * S), ((96 + q * 28) * S, 72 * S)], fill=(50, 44, 40)) for q in (-1, 1)]; [disc(d, 96 + q * 13, 114, 6, (220, 200, 90)) for q in (-1, 1)]
text(d, 96, 184, "ANSWERS TO", 20, INK); text(d, 96, 208, "FUSE", 27, INK)
for k in range(8): box(d, 4 + k * 24, 228, 22 + k * 24, 255, (220, 214, 192), (120, 112, 96)); 
save(im, "us_lost", 89)
im, d = sheet(256, 192, (112, 108, 100))                                                # number plates nailed up in rows
for k, (t, c, f) in enumerate((("MOL 013", (226, 220, 200), (34, 60, 120)), ("4AMP 20", (60, 92, 66), CR), ("VOLT 86", (214, 172, 60), INK), ("DIG 777", (180, 60, 44), CR), ("110 60HZ", (226, 220, 200), RED), ("NO PWR", (54, 70, 120), GOLD))): x, y = 4 + k % 2 * 127, 5 + k // 2 * 63; box(d, x, y, x + 121, y + 56, c, (60, 56, 52)); text(d, x + 60, y + 30, t, 25, f); [disc(d, x + q, y + 7, 3, (70, 66, 60)) for q in (16, 104)]
save(im, "us_plates", 91, rust=.9)
im, d = sheet(192, 128, (226, 190, 50)); box(d, 5, 5, 186, 122, (226, 190, 50), INK, 3); d.polygon([(q * S, w * S) for q, w in ((44, 22), (22, 70), (40, 70), (30, 108), (66, 56), (46, 56), (62, 22))], fill=INK); text(d, 124, 40, "DANGER", 25, INK); text(d, 124, 72, "HIGH", 24, INK); text(d, 124, 98, "VOLTAGE", 22, INK); save(im, "us_danger", 93, rust=.4)
