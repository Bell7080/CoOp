"""Draws the ElecMole typefaces from scratch and writes them as TrueType files.

  py -3 tools/font/make_font.py            (needs only fontTools)

ElecMole-Panel.ttf  text: all 11,172 Hangul syllables, the single jamo, digits, ASCII and the symbols the game uses.
ElecMole-Meter.ttf  numbers: a heavy seven-segment face, every digit the same width (for RollingNumber).

Nothing is traced from another font: every letter is a list of bars, stems and cut-corner rings placed on a 24 x 24
grid (half steps allowed), so at 24, 48, 72 px each stroke lands on whole pixels. Joints have their outer corner
sawn off at 45 degrees like cut sheet metal. A syllable is composed from its jamo by the vowel's direction and by
whether there is a final consonant.
"""
import multiprocessing
import os
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

UPM = 960
U = UPM // 24          # font units per grid unit
BASE = 20              # baseline, in grid units from the top of the em
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Resources", "Fonts", "ElecMole")


def half(v):
    return round(v * 2) / 2


class Ink:
    """Bars and stems on half-grid cells (merged and corner-cut) plus free polygons for diagonals and rings."""

    def __init__(self):
        self.groups = []   # each: set of cells, merged and chamfered on its own
        self.polys = []
        self.sharp = set()  # outer corners that stay square

    def part(self):
        self.groups.append(set())

    def rect(self, x0, y0, x1, y1):
        if not self.groups:
            self.part()
        for x in range(round(x0 * 2), round(x1 * 2)):
            for y in range(round(y0 * 2), round(y1 * 2)):
                self.groups[-1].add((x, y))

    def poly(self, *pts):
        area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(pts, pts[1:] + pts[:1]))
        self.polys.append(list(pts) if area > 0 else list(pts)[::-1])  # clockwise on screen (y down)

    def ring(self, x0, y0, x1, y1, tv, th, cut=0.3):
        c = min(x1 - x0, y1 - y0) * cut
        self.poly(*octagon(x0, y0, x1, y1, c))
        k = max(0.5, c - 0.41 * (tv + th) / 2 * 1.2)
        self.polys.append(octagon(x0 + tv, y0 + th, x1 - tv, y1 - th, min(k, (y1 - y0 - 2 * th) / 2 - 0.25, (x1 - x0 - 2 * tv) / 2 - 0.25))[::-1])

    def contours(self, cut):
        out = [c for g in self.groups for c in trace(g, cut, self.sharp)]
        return out + self.polys


def octagon(x0, y0, x1, y1, c):
    c = max(0, c)
    return [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]


def trace(cells, cut, sharp=()):
    """Outline of a cell set, ink on the right hand side of travel, with the outer corners of joints cut off."""
    edges = {}
    for x, y in cells:
        if (x, y - 1) not in cells: edges.setdefault((x, y), []).append((x + 1, y))
        if (x + 1, y) not in cells: edges.setdefault((x + 1, y), []).append((x + 1, y + 1))
        if (x, y + 1) not in cells: edges.setdefault((x + 1, y + 1), []).append((x, y + 1))
        if (x - 1, y) not in cells: edges.setdefault((x, y + 1), []).append((x, y))
    loops = []
    while edges:
        start = next(iter(edges))
        loop, at, d = [], start, None
        while True:
            nexts = edges[at]
            pick = 0
            if len(nexts) > 1 and d:   # two cells touching at a point: turn right, stay on this shape
                right = (-d[1], d[0])
                for i, n in enumerate(nexts):
                    if (n[0] - at[0], n[1] - at[1]) == right: pick = i
            n = nexts.pop(pick)
            if not nexts: del edges[at]
            nd = (n[0] - at[0], n[1] - at[1])
            if nd != d: loop.append(at)
            d, at = nd, n
            if at == start: break
        if len(loop) > 1 and (loop[0][0] - loop[-1][0], loop[0][1] - loop[-1][1]):
            a, b, c = loop[-1], loop[0], loop[1]
            if (b[0] - a[0]) * (c[1] - b[1]) == (b[1] - a[1]) * (c[0] - b[0]): loop.pop(0)
        loops.append([(x / 2, y / 2) for x, y in loop])
    out = []
    for loop in loops:
        n, pts = len(loop), []
        for i, p in enumerate(loop):
            a, b = loop[i - 1], loop[(i + 1) % n]
            la, lb = abs(p[0] - a[0]) + abs(p[1] - a[1]), abs(b[0] - p[0]) + abs(b[1] - p[1])
            turn = (p[0] - a[0]) * (b[1] - p[1]) - (p[1] - a[1]) * (b[0] - p[0])
            if turn > 0 and min(la, lb) > 3.6 and cut and p not in sharp:
                c = cut
                pts.append((p[0] - (p[0] - a[0]) / la * c, p[1] - (p[1] - a[1]) / la * c))
                pts.append((p[0] + (b[0] - p[0]) / lb * c, p[1] + (b[1] - p[1]) / lb * c))
            else:
                pts.append(p)
        out.append(pts)
    return out


# ---------------------------------------------------------------- jamo

def bars(h, count, t, gap=1.5):
    """Stroke height that still leaves `gap` between `count` bars in height h."""
    return max(1, min(t, int((h - (count - 1) * gap) / count * 2) / 2))


def spread(y0, y1, count, t):
    return [half(y0 + (y1 - y0 - t) * i / (count - 1)) for i in range(count)]


def legs(k, x0, y0, x1, y1, w, neck):
    """The two legs of siot from a short neck."""
    cx = (x0 + x1) / 2
    f = w * 1.12
    ys = y0 + (y1 - y0) * neck
    yc = y1 - (x1 - f - cx) * (y1 - ys) / (x1 - cx - w / 2)
    k.poly((cx - w / 2, y0), (cx + w / 2, y0), (cx + w / 2, ys), (x1, y1), (x1 - f, y1), (cx, yc), (x0 + f, y1), (x0, y1), (cx - w / 2, ys))


def jamo(k, j, x0, y0, x1, y1, tv, th):
    w, h = x1 - x0, y1 - y0
    k.part()
    if j in "ㄲㄸㅃㅆㅉ":
        one = {"ㄲ": "ㄱ", "ㄸ": "ㄷ", "ㅃ": "ㅂ", "ㅆ": "ㅅ", "ㅉ": "ㅈ"}[j]
        gap = 1.5 if w < 16 else 2
        s = int((w - gap)) / 2
        t = min(tv, 2 if w < 16 else 2.5 if j == "ㅃ" else 3)
        jamo(k, one, x0, y0, x0 + s, y1, t, th)
        jamo(k, one, x1 - s, y0, x1, y1, t, th)
        return
    if j == "ㄱ":
        k.rect(x0, y0, x1, y0 + th); k.rect(x1 - tv, y0, x1, y1)
    elif j == "ㄴ":
        k.rect(x0, y0, x0 + tv, y1); k.rect(x0, y1 - th, x1, y1)
    elif j == "ㄷ":
        k.rect(x0, y0, x1, y0 + th); k.rect(x0, y0, x0 + tv, y1); k.rect(x0, y1 - th, x1, y1)
    elif j == "ㄹ":
        t = bars(h, 3, th); a, b, c = spread(y0, y1, 3, t)
        k.rect(x0, a, x1, a + t); k.rect(x1 - tv, a, x1, b + t); k.rect(x0, b, x1, b + t)
        k.rect(x0, b, x0 + tv, c + t); k.rect(x0, c, x1, c + t)
    elif j == "ㅁ":
        k.rect(x0, y0, x1, y0 + th); k.rect(x0, y1 - th, x1, y1); k.rect(x0, y0, x0 + tv, y1); k.rect(x1 - tv, y0, x1, y1)
    elif j == "ㅂ":
        t = bars(h - 2, 2, th); m = half(y0 + (h - t) * 0.45)
        k.rect(x0, y0, x0 + tv, y1); k.rect(x1 - tv, y0, x1, y1); k.rect(x0, y1 - t, x1, y1); k.rect(x0, m, x1, m + t)
    elif j == "ㅅ":
        legs(k, x0, y0, x1, y1, tv, 0.3)
    elif j == "ㅇ":
        k.ring(x0, y0, x1, y1, tv, th)
    elif j == "ㅈ":
        t = min(th, half(h * 0.28))
        k.rect(x0 + 0.5, y0, x1 - 0.5, y0 + t); legs(k, x0, y0 + t - 0.5, x1, y1, tv, 0.2)
    elif j == "ㅊ":
        t = max(1, min(th, int(h * 0.24 * 2) / 2)); g = 1 if h >= 9 else 0.5
        cx = (x0 + x1) / 2; s = min(w * 0.36, 7) / 2
        k.rect(half(cx - s), y0, half(cx + s), y0 + t); k.part()
        k.rect(x0 + 0.5, y0 + t + g, x1 - 0.5, y0 + 2 * t + g); legs(k, x0, y0 + 2 * t + g - 0.5, x1, y1, tv, 0.12)
    elif j == "ㅋ":
        t = bars(h, 3, th) if h < 9 else th; m = half(y0 + (h - t) * 0.48)
        k.rect(x0, y0, x1, y0 + t); k.rect(x1 - tv, y0, x1, y1); k.rect(x0, m, x1, m + t)
    elif j == "ㅌ":
        t = bars(h, 3, th); a, b, c = spread(y0, y1, 3, t)
        for y in (a, b, c): k.rect(x0, y, x1, y + t)
        k.rect(x0, y0, x0 + tv, y1)
    elif j == "ㅍ":
        i = half(w * 0.2); s = min(tv, max(1.5, half((w - 2 * i - 1.5) / 2)))
        k.rect(x0, y0, x1, y0 + th); k.rect(x0, y1 - th, x1, y1)
        k.rect(x0 + i, y0, x0 + i + s, y1); k.rect(x1 - i - s, y0, x1 - i, y1)
    elif j == "ㅎ":
        t = max(1, min(th, int(h * 0.2 * 2) / 2)); g = 1 if h >= 11 else 0.5
        cx = (x0 + x1) / 2; s = min(w * 0.36, 7) / 2
        k.rect(half(cx - s), y0, half(cx + s), y0 + t); k.part()
        k.rect(x0, y0 + t + g, x1, y0 + 2 * t + g)
        i = 0 if w < 14 else half(w * 0.12)
        k.ring(x0 + i, y0 + 2 * t + 2 * g, x1 - i, y1, min(tv, 2.5), max(1, min(th, half((y1 - y0 - 2 * t - 2 * g) * 0.27))))
    else:
        raise ValueError(j)


CLUSTER = {"ㄳ": "ㄱㅅ", "ㄵ": "ㄴㅈ", "ㄶ": "ㄴㅎ", "ㄺ": "ㄹㄱ", "ㄻ": "ㄹㅁ", "ㄼ": "ㄹㅂ", "ㄽ": "ㄹㅅ", "ㄾ": "ㄹㅌ", "ㄿ": "ㄹㅍ", "ㅀ": "ㄹㅎ", "ㅄ": "ㅂㅅ"}
CHO = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ"
JUNG = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ"
JONG = ["", *"ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ"]
MIXED = {"ㅘ": "ㅗㅏ", "ㅙ": "ㅗㅐ", "ㅚ": "ㅗㅣ", "ㅝ": "ㅜㅓ", "ㅞ": "ㅜㅔ", "ㅟ": "ㅜㅣ", "ㅢ": "ㅡㅣ"}
L, R, T, B = 1, 23, 1, 23   # ink box of a syllable


def upright(k, v, y0, y1, th, narrow=False, tick_y=None):
    """Vertical vowel against the right edge. Returns the x its left side starts at."""
    k.part()
    s, tick = 3, 3 if narrow else 3.5
    m = (y0 + y1) / 2
    two = [half(m - (y1 - y0) * 0.17 - th / 2), half(m + (y1 - y0) * 0.17 - th / 2)]
    one = [half(m - th / 2)]
    ys = two if v in "ㅑㅒㅕㅖ" else one if tick_y is None else [tick_y]
    if v == "ㅣ":
        k.rect(R - s, y0, R, y1); return R - s
    if v in "ㅏㅑ":
        x = R - tick - s
        k.rect(x, y0, x + s, y1)
        for y in ys: k.rect(x, y, R, y + th)
        return x
    if v in "ㅓㅕ":
        x = R - s - tick
        k.rect(R - s, y0, R, y1)
        for y in ys: k.rect(x, y, R, y + th)
        return x
    s2 = 2 if narrow else 2.5
    if v in "ㅐㅒ":
        x = R - 2 * s2 - 2.5
        k.rect(x, y0, x + s2, y1); k.rect(R - s2, y0, R, y1)
        for y in ys: k.rect(x, y, R, y + th)
        return x
    x = R - 2 * s2 - 1.5 - (2.5 if narrow else 3)   # ㅔ ㅖ
    k.rect(R - s2, y0, R, y1); k.rect(R - 2 * s2 - 1.5, y0, R - s2 - 1.5, y1)
    for y in ys: k.rect(x, y, R - s2 - 1.5, y + th)
    return x


def lying(k, v, x0, x1, y0, y1, th):
    """Horizontal vowel filling y0..y1."""
    k.part()
    w = x1 - x0
    s = 3
    c = (x0 + x1) / 2
    xs = [half(c - s / 2)] if v in "ㅗㅜ" else [half(c - w * 0.18 - s / 2), half(c + w * 0.18 - s / 2)] if v in "ㅛㅠ" else []
    if v in "ㅗㅛ":
        k.rect(x0, y1 - th, x1, y1)
        for x in xs: k.rect(x, y0, x + s, y1)
    elif v in "ㅜㅠ":
        k.rect(x0, y0, x1, y0 + th)
        for x in xs: k.rect(x, y0, x + s, y1)
    else:
        k.rect(x0, y1 - th, x1, y1)


def final(k, j, y0):
    if j in CLUSTER:
        a, b = CLUSTER[j]
        jamo(k, a, L + 0.5, y0, 11.5, B, 2.5, 2); jamo(k, b, 13, y0, R, B, 2.5, 2)
    else:
        i = 1.5 if j in "ㅇ" else 1 if j not in "ㅅㅆㅈㅉㅊㅎ" else 0.5
        jamo(k, j, L + i, y0, R - (i if j in "ㅇㅅㅆㅈㅊㅎ" else 0.5 if j != "ㄴ" else 0), B, 3, 2)


def syllable(cho, jung, jong):
    k = Ink()
    f = jong != ""
    if jung in MIXED:
        h, v = MIXED[jung]
        yf = 15
        k2 = Ink()
        # ㅓ ㅔ: the tick reaches in below the bar of ㅜ
        x = upright(k2, v, T, yf - 1 if f else B, 2 if f else 2.5, True, (12 if f else 18.5) if v in "ㅓㅔ" else None)
        inner = x if v not in "ㅓㅔ" else x + (3 if v == "ㅓ" else 2.5)
        right = inner - 1
        k.groups += k2.groups
        if f:
            ci = 8.5 if cho in "ㄹㅌㅎㅊ" else 8
            jamo(k, cho, L + 0.5, T, right - 0.5, ci, 2.5, 2)
            if h == "ㅗ": lying(k, h, L, right, ci + 0.5, yf - 1.5, 2)
            elif h == "ㅡ": lying(k, h, L, right, ci + 1, yf - 1.5, 2)
            else: lying(k, h, L, right, ci + 1, yf - 1, 2)
            final(k, jong, yf)
        else:
            jamo(k, cho, L + 0.5, T, right - 0.5, 12, 3 if right > 14 else 2.5, 2.5)
            if h == "ㅗ": lying(k, h, L, right, 13.5, 19.5, 2.5)
            elif h == "ㅡ": lying(k, h, L, right, 14, 18.5, 2.5)
            else: lying(k, h, L, right, 13.5, 22, 2.5)
        return k
    if jung in "ㅗㅛㅜㅠㅡ":
        if f:
            yf = 15
            ci = 8.5 if cho in "ㄹㅌㅎㅊㅃㅉ" or jung == "ㅡ" else 8
            i = 3 if cho in "ㄲㄸㅃㅆㅉ" else 3.5
            jamo(k, cho, L + i, T, R - i, ci, 3, 2)
            lying(k, jung, L, R, *((ci + 1, yf - 1.5) if jung in "ㅗㅛ" else (ci + 1, yf - 1) if jung in "ㅜㅠ" else (10.5, yf - 2)), 2)
            final(k, jong, yf)
        else:
            i = 2 if cho in "ㄲㄸㅃㅆㅉ" else 3
            ci = 13 if jung in "ㅗㅛ" else 12 if jung in "ㅜㅠ" else 15
            jamo(k, cho, L + i, T, R - i, ci, 3, 3)
            lying(k, jung, L, R, *{"ㅗ": (14.5, 22), "ㅛ": (14.5, 22), "ㅜ": (13.5, B), "ㅠ": (13.5, B), "ㅡ": (18, 21.5)}[jung], 3)
        return k
    yf = 15
    double = cho in "ㄲㄸㅃㅆㅉ"
    x = upright(k, jung, T, yf - 1 if f else B, 2 if f else 3, double or jung in "ㅔㅖㅐㅒ")
    if f:
        jamo(k, cho, L, T + 0.5, x - 1, yf - 1.5, 3 if x > 12 else 2.5, 2)
        final(k, jong, yf)
    else:
        jamo(k, cho, L, T + 1.5, x - 1, B - 2, 3 if x > 12 else 2.5, 3)
    return k


# ---------------------------------------------------------------- Latin, digits, symbols
# Capitals and digits stand on the baseline (y 20) and are 17 high; small letters are 12.5 high.

V, H = 3, 2.5
CAP, X0 = 3, 7.5


def slant(k, xa, ya, xb, yb, w):
    k.poly((xa, ya), (xa + w, ya), (xb + w, yb), (xb, yb))


def box(k, x0, y0, x1, y1, sides="lrtb", v=V, h=H):
    if "l" in sides: k.rect(x0, y0, x0 + v, y1)
    if "r" in sides: k.rect(x1 - v, y0, x1, y1)
    if "t" in sides: k.rect(x0, y0, x1, y0 + h)
    if "b" in sides: k.rect(x0, y1 - h, x1, y1)


def digit(k, c, x0=1, x1=12, y0=CAP, y1=BASE):
    """All ten digits are as wide as each other, so counters and prices do not jitter."""
    m = half((y0 + y1 - H) / 2)
    if c == "0": box(k, x0, y0, x1, y1)
    if c == "1":
        k.rect(5, y0, 8, y1); k.rect(x0 + 1, y1 - H, x1 - 1, y1); k.rect(x0 + 1, y0 + 1.5, 6, y0 + 4)
    if c == "2":
        k.rect(x0, y0, x1, y0 + H); k.rect(x1 - V, y0, x1, m + H); k.rect(x0, m, x1, m + H); k.rect(x0, m, x0 + V, y1); k.rect(x0, y1 - H, x1, y1)
    if c == "3":
        k.rect(x0, y0, x1, y0 + H); k.rect(x1 - V, y0, x1, y1); k.rect(x0 + 2.5, m, x1, m + H); k.rect(x0, y1 - H, x1, y1)
    if c == "4":
        k.rect(x0, y0, x0 + V, m + 3 + H); k.rect(x0, m + 3, x1 + 0.5, m + 3 + H); k.rect(x1 - V - 1, y0 + 4, x1 - 1, y1)
    if c == "5":   # square top left corner, unlike S
        k.sharp.add((x0, y0))
        k.rect(x0, y0, x1, y0 + H); k.rect(x0, y0, x0 + V, m + H); k.rect(x0, m, x1, m + H); k.rect(x1 - V, m, x1, y1); k.rect(x0, y1 - H, x1, y1)
    if c == "6":
        k.rect(x0, y0, x1 - 0.5, y0 + H); k.rect(x0, y0, x0 + V, y1); box(k, x0, m, x1, y1)
    if c == "7":
        k.rect(x0, y0, x1, y0 + H); k.rect(x0, y0, x0 + V - 0.5, y0 + 5); k.rect(x1 - V, y0, x1, m)
        slant(k, x1 - V, m - 0.5, 4, y1, V)
    if c == "8":
        box(k, x0, y0, x1, m + H); box(k, x0, m, x1, y1)
    if c == "9":
        box(k, x0, y0, x1, m + H); k.rect(x1 - V, y0, x1, y1); k.rect(x0 + 0.5, y1 - H, x1, y1)


def latin(c):
    """Returns (Ink, advance)."""
    k = Ink(); t, b, m = CAP, BASE, 10.5
    r = 12
    if c.isdigit():
        digit(k, c); return k, 13
    if c == "A": box(k, 1, t, r, b, "lrt"); k.rect(1, 12, r, 14.5)
    elif c == "B":
        box(k, 1, t, r - 1, m + H); box(k, 1, m, r, b)
    elif c == "C": box(k, 1, t, r, b, "ltb"); k.rect(r - V, t, r, t + 5); k.rect(r - V, b - 5, r, b)
    elif c == "D":
        k.poly(*[(1, t), (r - 3.5, t), (r, t + 3.5), (r, b - 3.5), (r - 3.5, b), (1, b)])
        k.polys.append([(1 + V, t + H), (r - 4.5, t + H), (r - V, t + 4.5), (r - V, b - 4.5), (r - 4.5, b - H), (1 + V, b - H)][::-1])
    elif c == "E": box(k, 1, t, r - 0.5, b, "ltb"); k.rect(1, m, r - 1.5, m + H); return k, 12.5
    elif c == "F": box(k, 1, t, r - 0.5, b, "lt"); k.rect(1, m, r - 1.5, m + H); return k, 12
    elif c == "G": box(k, 1, t, r, b, "ltb"); k.rect(r - V, t, r, t + 4.5); k.rect(r - V, m + 0.5, r, b); k.rect(6.5, m + 0.5, r, m + 0.5 + H)
    elif c == "H": box(k, 1, t, r, b, "lr"); k.rect(1, m, r, m + H)
    elif c == "I": k.rect(3, t, 6, b); k.rect(1, t, 8, t + H); k.rect(1, b - H, 8, b); return k, 9
    elif c == "J": box(k, 1, t, r - 1, b, "rb"); k.rect(1, b - 6, 1 + V, b); return k, 12
    elif c == "K":
        k.rect(1, t, 1 + V, b); slant(k, r - 3.5, t, 3.5, 12, 3.8); slant(k, 5, 9.5, r - 3.3, b, 3.8); return k, 13
    elif c == "L": box(k, 1, t, r - 1, b, "lb"); return k, 12
    elif c == "M":
        box(k, 1, t, 15, b, "lr"); k.poly((1, t), (4.5, t), (8, 9), (11.5, t), (15, t), (9.4, 13.5), (6.6, 13.5)); return k, 16
    elif c == "N": box(k, 1, t, r + 0.5, b, "lr"); slant(k, 1, t, r - 3, b, 3.5); return k, 13.5
    elif c == "O": k.ring(1, t, r + 0.5, b, V, H, 0.3); return k, 13.5
    elif c == "P": box(k, 1, t, r, 13.5); k.rect(1, t, 1 + V, b)
    elif c == "Q": k.ring(1, t, r + 0.5, b, V, H, 0.3); slant(k, 6.5, 14, 10.5, 22, 3.5); return k, 13.5
    elif c == "R": box(k, 1, t, r, 13); k.rect(1, t, 1 + V, b); slant(k, 5, 12, r - 3, b, 3.6)
    elif c == "S":
        k.rect(1, t, r, t + H); k.rect(1, t, 1 + V, m + H); k.rect(1, m, r, m + H); k.rect(r - V, m, r, b); k.rect(1, b - H, r, b)
        k.rect(r - V, t, r, t + 4); k.rect(1, b - 4, 1 + V, b)
    elif c == "T": k.rect(1, t, r, t + H); k.rect(5, t, 8, b)
    elif c == "U": box(k, 1, t, r, b, "lrb")
    elif c == "V": k.poly((0.5, t), (3.9, t), (6.5, 14.5), (9.1, t), (12.5, t), (8, b), (5, b))
    elif c == "W":
        k.poly((0.5, t), (3.7, t), (5, 13), (7, 6), (10, 6), (12, 13), (13.3, t), (16.5, t), (13.6, b), (10.6, b), (8.5, 12.5), (6.4, b), (3.4, b)); return k, 17
    elif c == "X":
        slant(k, 0.5, t, 8.8, b, 3.7); slant(k, 8.8, t, 0.5, b, 3.7)
    elif c == "Y": k.poly((0.5, t), (4, t), (6.5, 8.5), (9, t), (12.5, t), (8, 12), (8, b), (5, b), (5, 12))
    elif c == "Z": k.rect(1, t, r, t + H); k.rect(1, b - H, r, b); slant(k, r - 4, t + 1, 1, b - 1, 4)
    elif c.isalpha() and c.isascii(): return small(k, c)
    else: return symbol(k, c)
    return k, 13


def small(k, c):
    t, b, r, u = X0, BASE, 10.5, 2.5     # x-height top, baseline, right edge, ascender top
    d = 24                               # descender
    h = 2.5
    if c == "a": k.rect(1.5, t, r, t + h); k.rect(r - V, t, r, b); box(k, 1, 12.5, r, b, h=2)
    elif c == "b": k.rect(1, u, 4, b); box(k, 1, t, r, b)
    elif c == "c": box(k, 1, t, r - 0.5, b, "ltb"); return k, 11
    elif c == "d": k.rect(r - V, u, r, b); box(k, 1, t, r, b)
    elif c == "e": box(k, 1, t, r, 14.5, h=2); k.rect(1, t, 4, b); k.rect(1, b - 2, r - 0.5, b)
    elif c == "f": k.rect(2.5, u, 5.5, b); k.rect(2.5, u, 8.5, u + h); k.rect(0.5, t, 8, t + h); return k, 9
    elif c == "g": box(k, 1, t, r, b - 1.5, h=2.5); k.rect(r - V, t, r, d); k.rect(1.5, d - 2, r, d)
    elif c == "h": k.rect(1, u, 4, b); box(k, 1, t, r, b, "lrt")
    elif c == "i": k.rect(1, t, 4, b); k.part(); k.rect(1, u, 4, u + 3); return k, 5
    elif c == "j": k.rect(3, t, 6, d); k.rect(0.5, d - 2, 6, d); k.part(); k.rect(3, u, 6, u + 3); return k, 7
    elif c == "k": k.rect(1, u, 4, b); slant(k, 7, t, 3, 14.5, 3.6); slant(k, 4.5, 12.5, 7.2, b, 3.6); return k, 11.5
    elif c == "l": k.rect(1, u, 4, b); k.rect(1, b - h, 6, b); return k, 7
    elif c == "m": k.rect(1, t, 16, t + h); k.rect(1, t, 4, b); k.rect(7, t, 10, b); k.rect(13, t, 16, b); return k, 17
    elif c == "n": box(k, 1, t, r, b, "lrt")
    elif c == "o": k.ring(1, t, 11, b, V, h, 0.3); return k, 12
    elif c == "p": k.rect(1, t, 4, d); box(k, 1, t, r, b)
    elif c == "q": k.rect(r - V, t, r, d); box(k, 1, t, r, b)
    elif c == "r": k.rect(1, t, 4, b); k.rect(1, t, 8, t + h); return k, 8.5
    elif c == "s":
        k.rect(1, t, r - 0.5, t + 2); k.rect(1, t, 4, 14.5); k.rect(1, 12.5, r - 0.5, 14.5); k.rect(r - 3.5, 12.5, r - 0.5, b); k.rect(1, b - 2, r - 0.5, b); return k, 11
    elif c == "t": k.rect(2.5, 4, 5.5, b); k.rect(0.5, t, 8, t + h); k.rect(2.5, b - h, 8.5, b); return k, 9
    elif c == "u": box(k, 1, t, r, b, "lrb")
    elif c == "v": k.poly((0.5, t), (3.8, t), (5.75, 15.5), (7.7, t), (11, t), (7.2, b), (4.3, b))
    elif c == "w": k.poly((0.5, t), (3.5, t), (4.6, 15), (6.2, 9.5), (8.8, 9.5), (10.4, 15), (11.5, t), (14.5, t), (11.9, b), (9.1, b), (7.5, 14.5), (5.9, b), (3.1, b)); return k, 15
    elif c == "x": slant(k, 0.5, t, 7.4, b, 3.6); slant(k, 7.4, t, 0.5, b, 3.6)
    elif c == "y": k.poly((0.5, t), (3.8, t), (5.9, 15), (7.7, t), (11, t), (6, d), (2.7, d), (4.4, b - 1))
    elif c == "z": k.rect(1, t, r - 0.5, t + h); k.rect(1, b - h, r - 0.5, b); slant(k, r - 4.3, t + 1, 1, b - 1, 3.8); return k, 11
    return k, 11.5


def symbol(k, c):
    t, b = CAP, BASE
    dot = lambda x, y, s=3: k.rect(x, y, x + s, y + s)
    if c in " \u00a0": return k, 7
    if c == "\u3000": return k, 24
    if c == ".": dot(1, b - 3); return k, 5
    if c == ",": k.poly((1, b - 3), (4, b - 3), (4, b), (2.6, b + 3), (0.6, b + 3), (1, b)); return k, 5
    if c == ":": dot(1.5, 8); k.part(); dot(1.5, 15.5); return k, 6
    if c == ";": dot(1.5, 8); k.poly((1.5, 15.5), (4.5, 15.5), (4.5, 18.5), (3.1, 21.5), (1.1, 21.5), (1.5, 18.5)); return k, 6
    if c == "!": k.rect(1.5, t, 4.5, 14.5); k.part(); dot(1.5, b - 3); return k, 6
    if c == "?":
        k.rect(1, t, 11, t + H); k.rect(8, t, 11, 12); k.rect(4.5, 9.5, 11, 12); k.rect(4.5, 9.5, 7.5, 14.5); k.rect(1, t, 3.5, t + 4.5); k.part(); dot(4.5, b - 3); return k, 12
    if c == "\u00b7": dot(2, 10.5); return k, 7
    if c == "\u2026": [(k.part(), dot(x, b - 3)) for x in (2.5, 10.5, 18.5)]; return k, 24
    if c == "-": k.rect(1, 10.5, 8, 13); return k, 9
    if c in "\u2013\u2014": k.rect(1, 10.5, 13 if c == "\u2013" else 23, 13); return k, 14 if c == "\u2013" else 24
    if c == "~": k.poly((1, 13.5), (3.5, 9), (6, 9), (8.5, 11.5), (10, 9), (12, 9), (9.5, 14), (7, 14), (4.5, 11.5), (3, 13.5)); return k, 13
    if c == "_": k.rect(0, 22, 12, 24); return k, 12
    if c == "+": k.rect(1, 10.5, 11, 13); k.rect(4.5, 7, 7.5, 16.5); return k, 12
    if c == "=": k.rect(1, 8, 11, 10.5); k.part(); k.rect(1, 13, 11, 15.5); return k, 12
    if c == "/": slant(k, 7, t - 1, 0.5, b + 1.5, 3.2); return k, 10.5
    if c == "\\": slant(k, 0.5, t - 1, 7, b + 1.5, 3.2); return k, 10.5
    if c == "|": k.rect(2, 1, 4.5, 23); return k, 6.5
    if c == "[": k.rect(1.5, 1.5, 4.5, 22); k.rect(1.5, 1.5, 7.5, 4); k.rect(1.5, 19.5, 7.5, 22); return k, 8.5
    if c == "]": k.rect(4, 1.5, 7, 22); k.rect(1, 1.5, 7, 4); k.rect(1, 19.5, 7, 22); return k, 8.5
    if c == "(": k.poly((4.5, 1.5), (7.5, 1.5), (4.5, 6.5), (4.5, 17), (7.5, 22), (4.5, 22), (1.5, 17), (1.5, 6.5)); return k, 8.5
    if c == ")": k.poly((1, 1.5), (4, 1.5), (7, 6.5), (7, 17), (4, 22), (1, 22), (4, 17), (4, 6.5)); return k, 8.5
    if c == "{": k.rect(3, 1.5, 5.5, 22); k.rect(3, 1.5, 8, 4); k.rect(3, 19.5, 8, 22); k.rect(1, 10.5, 5.5, 13); return k, 9
    if c == "}": k.rect(3.5, 1.5, 6, 22); k.rect(1, 1.5, 6, 4); k.rect(1, 19.5, 6, 22); k.rect(3.5, 10.5, 8, 13); return k, 9
    if c == "<": k.poly((9.5, 6), (9.5, 9), (4.8, 11.75), (9.5, 14.5), (9.5, 17.5), (1, 12.75), (1, 10.75)); return k, 11
    if c == ">": k.poly((1.5, 6), (10, 10.75), (10, 12.75), (1.5, 17.5), (1.5, 14.5), (6.2, 11.75), (1.5, 9)); return k, 11
    if c in "'\u2018\u2019": k.rect(1.5, 2.5, 4, 8); return k, 5.5
    if c in "\"\u201c\u201d": k.rect(1.5, 2.5, 4, 8); k.part(); k.rect(6, 2.5, 8.5, 8); return k, 10
    if c == "`": slant(k, 1, 2.5, 3.5, 6.5, 2.8); return k, 7
    if c == "^": k.poly((5, 3), (7, 3), (11, 9), (8, 9), (6, 6), (4, 9), (1, 9)); return k, 12
    if c == "*":
        k.rect(4.75 + .25, 3, 7, 12); slant(k, 1, 4.5, 8.5, 10.5, 2.5); slant(k, 8.5, 4.5, 1, 10.5, 2.5); return k, 12
    if c == "#": k.rect(3, 4, 5.5, 20); k.rect(8.5, 4, 11, 20); k.rect(1, 7.5, 13, 10); k.rect(1, 14, 13, 16.5); return k, 14
    if c == "%":
        box(k, 1, t, 7, 10.5, v=2, h=2); k.part(); box(k, 9.5, 12.5, 15.5, b, v=2, h=2); slant(k, 11, t, 2.7, b, 2.8); return k, 16.5
    if c == "&":
        box(k, 2, t, 9, 11, v=2.5, h=2); box(k, 1, 9, 10, b, v=2.5, h=2); k.rect(7.5, 13, 13, 15); return k, 14
    if c == "$":
        k.rect(1, 4.5, 12, 7); k.rect(1, 4.5, 4, 12.5); k.rect(1, 10.5, 12, 12.5); k.rect(9, 10.5, 12, 18.5); k.rect(1, 16, 12, 18.5); k.rect(5.5, 2, 7.5, 21); return k, 13
    if c == "@":
        k.ring(1, 3, 17, 21.5, 2.2, 2.2, 0.25); box(k, 6, 8.5, 12.5, 16, v=2, h=2); k.rect(10.5, 8.5, 12.5, 17.5); return k, 18
    if c == "\u00d7": slant(k, 1, 7, 8, 16.5, 3.4); slant(k, 8, 7, 1, 16.5, 3.4); return k, 12.5
    if c == "\u2192": k.rect(2, 10.75 - .25, 15, 13); k.poly((13, 5.5), (22, 11.75), (13, 18)); return k, 24
    if c == "\u2190": k.rect(9, 10.5, 22, 13); k.poly((11, 5.5), (11, 18), (2, 11.75)); return k, 24
    if c == "\u25cf": k.poly(*octagon(4, 4, 20, 20, 4.7)); return k, 24
    if c == "\u25a0": k.rect(4, 4, 20, 20); return k, 24
    if c == "\u25b2": k.poly((12, 3.5), (21.5, 20), (2.5, 20)); return k, 24
    if c == "\u25bc": k.poly((2.5, 4), (21.5, 4), (12, 20.5)); return k, 24
    if c == "\u25b6": k.poly((4, 2.5), (20.5, 12), (4, 21.5)); return k, 24
    if c == "\u26a1": k.poly((14, 1), (5, 13), (11, 13), (8.5, 23), (19, 9.5), (12.5, 9.5), (17, 1)); return k, 24
    if c == "\u20a9":
        k, _ = latin("W"); k.part(); k.rect(0, 9.5, 17, 11.5); return k, 17
    raise ValueError(c)


SYMBOLS = " \u00a0\u3000.,:;!?\u00b7\u2026-\u2013\u2014~_+=/\\|[](){}<>'\"\u2018\u2019\u201c\u201d`^*#%&$@\u00d7\u2192\u2190\u25cf\u25a0\u25b2\u25bc\u25b6\u26a1\u20a9"


# ---------------------------------------------------------------- number face

def meter(c):
    """Seven-segment on a 1000 x 1000 em, digits 816 wide: thick bars, narrow slits, no slant."""
    W, X, Y, Z, S, G, C = 816, 56, 760, 1000, 200, 15, 48   # G: slit between segments, C: cut of the outer corners
    M, e = Z / 2, S / 2
    def flip(pts): return [(x, Z - y) for x, y in pts][::-1]
    def mirror(pts): return [(X + Y - x, y) for x, y in pts][::-1]
    a = [(X + C + G, Z), (Y - C - G, Z), (Y - C / 2 - G, Z - C / 2), (Y - S - G, Z - S), (X + S + G, Z - S), (X + C / 2 + G, Z - C / 2)]
    f = [(X, Z - C - G), (X + C / 2, Z - C / 2 - G), (X + S, Z - S - G), (X + S, M + e + G), (X + e, M + G), (X, M + G)]
    g = [(X + e + G, M), (X + S + G, M + e), (Y - S - G, M + e), (Y - e - G, M), (Y - S - G, M - e), (X + S + G, M - e)]
    seg = {"a": a, "d": flip(a), "g": g, "f": f, "b": mirror(f), "e": flip(f), "c": flip(mirror(f))}
    on = {"0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc", "7": "fabc", "8": "abcdefg", "9": "abcdfg", "-": "g", " ": ""}
    sq = lambda x, y, s=S: [(x, y), (x, y + s), (x + s, y + s), (x + s, y)]
    if c in on: return [seg[s] for s in on[c]], W if c != " " else 300
    if c == ".": return [sq(50, 0)], 276
    if c == ",": return [[(50, 0), (50, S), (50 + S, S), (50 + S, 0), (110, -110), (40, -110)]], 276
    if c == ":": return [sq(60, 210), sq(60, 614)], 296
    if c == "+": return [seg["g"], [(408 - e, 230), (408 - e, 770), (408 + e, 770), (408 + e, 230)]], W
    if c == "/": return [[(30, 0), (330, 1000), (500, 1000), (200, 0)]], 530
    if c == "%": return [[(110, 0), (600, 1000), (770, 1000), (280, 0)], sq(50, 700, 250), sq(580, 50, 250)], 880
    if c == "W":
        w = 940; r = w - 60 - S
        return [[(60, 46), (60, 1000), (60 + S, 1000), (60 + S, S), (382, S), (382, 720), (558, 720), (558, S), (r, S), (r, 1000), (r + S, 1000), (r + S, 46), (r + S - 46, 0), (106, 0)]], w
    if c == "$":
        return [seg[s] for s in "afgcd"] + [[(358, 900), (358, 1090), (458, 1090), (458, 900)], [(358, -90), (358, 100), (458, 100), (458, -90)]], W
    raise ValueError(c)


# ---------------------------------------------------------------- font files

def glyph_from(contours):
    pen = TTGlyphPen(None)
    for pts in contours:
        clean = []
        for p in pts:
            q = (round(p[0]), round(p[1]))
            if not clean or clean[-1] != q: clean.append(q)
        if len(clean) > 1 and clean[0] == clean[-1]: clean.pop()
        if len(clean) < 3: continue
        pen.moveTo(clean[0])
        for q in clean[1:]: pen.lineTo(q)
        pen.closePath()
    g = pen.glyph()
    return g


def write(path, family, upm, glyphs, cmap, asc, desc, cap, xh):
    order = [".notdef"] + sorted({n for n in cmap.values()}, key=lambda n: (len(n), n))
    fb = FontBuilder(upm, isTTF=True)
    fb.setupGlyphOrder(order)
    fb.setupCharacterMap(cmap)
    glyf = {n: glyphs[n][0] for n in order}
    fb.setupGlyf(glyf)
    table = fb.font["glyf"]
    fb.setupHorizontalMetrics({n: (glyphs[n][1], getattr(table[n], "xMin", 0) if table[n].numberOfContours else 0) for n in order})
    fb.setupHorizontalHeader(ascent=asc, descent=desc)
    fb.setupNameTable({"familyName": family, "styleName": "Regular", "uniqueFontIdentifier": family + " 1.0", "fullName": family,
                       "psName": family.replace(" ", "") + "-Regular", "version": "Version 1.000"})
    fb.setupOS2(sTypoAscender=asc, sTypoDescender=desc, sTypoLineGap=0, usWinAscent=asc, usWinDescent=-desc, sCapHeight=cap, sxHeight=xh,
                ulCodePageRange1=1 | (1 << 19), usWeightClass=700, achVendID="ELMO")
    fb.setupPost(keepGlyphNames=False)
    fb.updateHead(created=3849206400, modified=3849206400)  # fixed: the same drawing gives the same bytes
    fb.font.recalcTimestamp = False
    fb.save(path)


def syllable_contours(cho):
    return [syllable(CHO[cho], v, f).contours(1.5) for v in JUNG for f in JONG]


def panel():
    def convert(k, cut=1.5):
        return glyph_from([[(x * U, (BASE - y) * U) for x, y in c] for c in k.contours(cut)])
    glyphs, cmap = {}, {}
    def add(cp, k, adv, cut=1.5):
        n = "u%04X" % cp
        glyphs[n] = (convert(k, cut), round(adv * U)); cmap[cp] = n
    k = Ink(); k.rect(2, 2, 22, 22); k2 = Ink(); k2.rect(4, 4, 20, 20)
    glyphs[".notdef"] = (glyph_from([[(x * U, (BASE - y) * U) for x, y in c] for c in k.contours(0)] + [[(x * U, (BASE - y) * U) for x, y in c][::-1] for c in k2.contours(0)]), 24 * U)
    with multiprocessing.Pool(min(6, os.cpu_count() or 1)) as pool:
        drawn = [c for part in pool.map(syllable_contours, range(19)) for c in part]
    for i, contours in enumerate(drawn):
        n = "u%04X" % (0xAC00 + i)
        glyphs[n] = (glyph_from([[(x * U, (BASE - y) * U) for x, y in c] for c in contours]), 24 * U); cmap[0xAC00 + i] = n
    for cp in range(0x3131, 0x3164):
        c = chr(cp); k = Ink()
        if c in JUNG:
            if c in MIXED:
                h, v = MIXED[c]; x = upright(k, v, T, B, 2.5, True, 18.5 if v in "ㅓㅔ" else None); lying(k, h, L, x - 1, 11, 18, 2.5)
            elif c in "ㅗㅛㅜㅠㅡ": lying(k, c, L, R, 8, 17, 3)
            else:
                upright(k, c, T, B, 3)
        elif c in CLUSTER:
            a, b2 = CLUSTER[c]; jamo(k, a, L, 4, 11.5, 21, 2.5, 2.5); jamo(k, b2, 13, 4, R, 21, 2.5, 2.5)
        else: jamo(k, c, L + 2, 3, R - 2, 21, 3, 3)
        add(cp, k, 24)
    for c in [chr(x) for x in range(0x30, 0x3A)] + [chr(x) for x in range(0x41, 0x5B)] + [chr(x) for x in range(0x61, 0x7B)] + list(SYMBOLS):
        k, adv = latin(c); add(ord(c), k, adv)
    write(os.path.join(OUT, "ElecMole-Panel.ttf"), "ElecMole Panel", UPM, glyphs, cmap, 1040, -240, 17 * U, round(12.5 * U))


def numbers():
    glyphs, cmap = {".notdef": (glyph_from([]), 816)}, {}
    for c in "0123456789-+ .,:/%W$":
        cs, adv = meter(c)
        glyphs["u%04X" % ord(c)] = (glyph_from(cs), adv); cmap[ord(c)] = "u%04X" % ord(c)
    write(os.path.join(OUT, "ElecMole-Meter.ttf"), "ElecMole Meter", 1000, glyphs, cmap, 1000, 0, 1000, 1000)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    panel(); numbers()
    for f in sorted(os.listdir(OUT)):
        if f.endswith(".ttf"): print(f, os.path.getsize(os.path.join(OUT, f)) // 1024, "KB")
