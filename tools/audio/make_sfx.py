"""The v0.27 sound effects: real CC0 recordings, cut, layered and levelled (no generated tones).

    python -I tools/audio/make_sfx.py --src <folder of downloaded packs> --index <oga.json> [--only Name ...] [--b DIR]

Every recording comes from opengameart.org pages marked CC0. <src>/<slug>/... is the unpacked download of
https://opengameart.org/content/<slug>; the index holds author and licence as read on each page.
Writes Assets/_Game/Resources/Audio/Sfx/*.wav (44.1 kHz mono) and Docs/Audio/SFX_SOURCES.tsv.
--b DIR writes the other candidates ("Name@B") there instead of into the game.
"""
import argparse
import json
import math
import os
import re
from math import gcd
from multiprocessing import Pool

import numpy as np
import soundfile as sf
from scipy.signal import butter, fftconvolve, lfilter, resample_poly, sosfilt, sosfiltfilt

SR = 44100
ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
SRC = ''
RECIPES = {}
used = []


# ---------------------------------------------------------------- reading and cutting

cache = {}


def raw(path):
    if path not in cache:
        x, sr = sf.read(os.path.join(SRC, path), always_2d=True, frames=48000 * 60)
        x = x.mean(1)
        if sr != SR:
            g = gcd(sr, SR)
            x = resample_poly(x, SR // g, sr // g)
        cache[path] = x - x.mean()
    if path not in used:
        used.append(path)
    return cache[path]


def cut(path, at=None, length=None, speed=1.0, lead=0.002):
    """A piece of a recording at peak 1. Without "at" it starts where the sound starts."""
    x = raw(path)
    if at is None:
        x = hp(x, 35)
        i = np.argmax(np.abs(x) > np.abs(x).max() * 0.06)
        x = x[max(0, i - int(lead * SR)):]
    else:
        x = x[int(at * SR):]
    if speed != 1:
        x = rate(x[:int((length or 1e3) * speed * SR) + 10], speed)
    if length:
        x = x[:int(length * SR)]
    return unit(fade(x, 0.002, min(0.03, len(x) / SR / 4)))


def unit(x):
    return x / (np.abs(x).max() + 1e-9)


def rate(x, speed):
    """Tape speed: faster is shorter and higher. "speed" may be a curve."""
    if np.ndim(speed) == 0:
        n = int(len(x) / speed)
        if speed > 1:
            x = lp(x, min(20000, 20000 / speed))
        return np.interp(np.arange(n) * speed, np.arange(len(x)), x)
    at = np.cumsum(speed)
    return np.interp(at[at < len(x) - 1], np.arange(len(x)), x)


# ---------------------------------------------------------------- shaping

def lp(x, f, order=2):
    return sosfilt(butter(order, min(f, SR * 0.49), 'low', fs=SR, output='sos'), x)


def hp(x, f, order=2):
    return sosfilt(butter(order, f, 'high', fs=SR, output='sos'), x)


def bp(x, a, b, order=2):
    return lp(hp(x, a, order), b, order)


def dip(x, f=3500, depth=0.5, width=1.0):
    """Takes some of the band around f out (0 = none, 1 = all)."""
    band = sosfiltfilt(butter(1, [f / 2 ** (width / 2), min(f * 2 ** (width / 2), 20000)], 'band', fs=SR, output='sos'), x)
    return x - depth * band


def fade(x, a=0.002, b=0.02):
    x = x.copy()
    n, m = min(int(a * SR), len(x)), min(int(b * SR), len(x))
    if n > 1:
        x[:n] *= 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n))
    if m > 1:
        x[-m:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, m))
    return x


def decay(x, seconds, hold=0.0):
    t = np.arange(len(x)) / SR
    return x * np.exp(-np.maximum(0, t - hold) / seconds)


def soft(x, drive=1.5):
    return np.tanh(unit(x) * drive) / math.tanh(drive)


def room(x, size=0.25, wet=0.15, tone=2500, seed=1):
    """A small dull room."""
    n = int(size * SR)
    ir = np.random.default_rng(seed).standard_normal(n) * np.exp(-np.arange(n) / (n / 5))
    ir = lp(ir, tone)
    ir[:int(0.004 * SR)] = 0
    y = fftconvolve(np.r_[x, np.zeros(n)], ir / (np.sqrt((ir ** 2).sum()) + 1e-9))
    z = np.r_[x, np.zeros(len(y) - len(x))]
    return z + wet * y


def speaker(x, a=350, b=3000, drive=2.0):
    """Through a small old loudspeaker."""
    return bp(soft(bp(x, a, b), drive), a, b)


def wow(x, depth=0.004, hz=0.7, flutter=0.0012):
    t = np.arange(len(x)) / SR
    return rate(x, 1 + depth * np.sin(2 * np.pi * hz * t) + flutter * np.sin(2 * np.pi * 7.3 * t))


def mix(*parts, length=None):
    """(sound, gain[, seconds in]) ..."""
    parts = [(p + (0.0,))[:3] for p in parts]
    n = max(int(at * SR) + len(x) for x, g, at in parts)
    if length:
        n = int(length * SR)
    y = np.zeros(n)
    for x, g, at in parts:
        i = int(at * SR)
        m = min(len(x), n - i)
        if m > 0:
            y[i:i + m] += g * x[:m]
    return y


def rms1(x):
    return x / (np.sqrt((x ** 2).mean()) + 1e-9)


def swell(n, points):
    """A curve through (second, value) points."""
    return np.interp(np.arange(n) / SR, [p[0] for p in points], [p[1] for p in points])


def loop(x, seconds, cross=0.35, search=0.0):
    """Repeats without a seam: the end is cross-faded into the start; "search" moves the end to where it fits best."""
    f = int(cross * SR)
    n = int(seconds * SR)
    if search:
        a = unit(lp(x[:f], 4000))
        lo, hi = int((seconds - search) * SR), min(len(x) - f - 1, int((seconds + search) * SR))
        y = lp(x[lo:hi + f], 4000)
        c = fftconvolve(y, a[::-1], 'valid')
        s = np.cumsum(np.r_[0, y ** 2])
        e = np.sqrt(s[f:] - s[:-f]) + 1e-6
        n = lo + int(np.argmax(c / e))
    x = x[:n + f]
    n = len(x) - f
    y = x[:n].copy()
    r = np.linspace(0, 1, f)
    k = np.corrcoef(x[:f], x[n:n + f])[0, 1]
    if k > 0.6:      # the two ends are alike: plain cross-fade
        y[:f] = x[:f] * r + x[n:n + f] * (1 - r)
    else:
        y[:f] = x[:f] * np.sin(r * np.pi / 2) + x[n:n + f] * np.cos(r * np.pi / 2)
    return y


# ---------------------------------------------------------------- loudness (ITU-R BS.1770 weighting)

def weigh(x):
    f0, g, q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    k = math.tan(math.pi * f0 / SR)
    vh, vb = 10 ** (g / 20), 10 ** (g / 20 * 0.4996667741545416)
    a0 = 1 + k / q + k * k
    x = lfilter([(vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0],
                [1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0], x)
    f0, q = 38.13547087602444, 0.5003270373238773
    k = math.tan(math.pi * f0 / SR)
    a0 = 1 + k / q + k * k
    return lfilter([1, -2, 1], [1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0], x)


def loudest(x, win=0.1):
    """LUFS of the loudest 0.1 s, what a short sound is judged by."""
    w = int(win * SR)
    y = weigh(np.r_[x, np.zeros(w)]) ** 2
    c = np.cumsum(np.r_[0, y])
    return -0.691 + 10 * np.log10(((c[w:] - c[:-w]) / w).max() + 1e-12)


def level(x, lufs, ceiling=-2.0):
    """To the loudness asked, peaks rounded off below the ceiling."""
    top = 10 ** (ceiling / 20)
    for _ in range(12):
        x = x * 10 ** ((lufs - loudest(x)) / 20)
        over = np.abs(x) > top * 0.7
        if not over.any():
            break
        s = np.sign(x)
        a = np.abs(x)
        x = np.where(over, s * (top * 0.7 + top * 0.3 * np.tanh((a - top * 0.7) / (top * 0.3))), x)
        if abs(loudest(x) - lufs) < 0.2:
            break
    return x


# ---------------------------------------------------------------- the recipes

def sfx(name, lufs, looped=False, top=7500, low=45):
    def add(fn):
        RECIPES[name] = (fn, lufs, looped, top, low)
        return fn
    return add


MW = '100-cc0-metal-and-wood-sfx/x/'
S1 = '100-cc0-sfx/x/'
S2 = '100-cc0-sfx-2/x/sfx100v2_'
HIT = '75-cc0-breaking-falling-hit-sfx/x/bfh1_'
MUD = '25-cc0-mud-sfx/x/'
WET = '40-cc0-water-splash-slime-sfx/x/'
CR1 = '80-cc0-creature-sfx/x/'
CR2 = '80-cc0-creture-sfx-2/x/'
LOOP = '30-cc0-sfx-loops/x/'
STEP = 'footsteps-leather-cloth-armor/x/footsteps/'
F0 = 'footsteps-0/'
HOME = 'general-household-sound-effects/'
MORE = '202-more-sound-effects/x/'
ELE = 'electricity-game-sound-pack/'
MECH = 'mechanical-sounds/'
PAPER = 'various-paper-sound-effects/x/WAV/'
SPLAT = '8-wet-squish-slurp-impacts/x/impsplat/impactsplat0%d.mp3.flac'


# The mole's foot: soft, plump, heavy and bare. A dull thud and a pad of skin under every floor.
THUD = [CR2 + 'stomp_01.ogg', MUD + 'mud_18.ogg', MW + 'wood_hit_09.ogg', HIT + 'hit_07.ogg', MUD + 'mud_11.ogg', HIT + 'hit_02.ogg']
PAD = [STEP + 'step_cloth1.ogg', STEP + 'step_cloth2.ogg', STEP + 'step_cloth3.ogg', STEP + 'step_cloth4.ogg',
       STEP + 'step_lth2.ogg', STEP + 'step_lth4.ogg']


def foot(i, body=150, weight=1.0, pad=0.4, padtop=1400):
    speed = [0.92, 1.0, 1.06, 0.88, 1.1, 0.96][i % 6]
    a = decay(lp(cut(THUD[i % 6], length=0.2, speed=speed), body, 2), 0.045, 0.02)
    b = decay(bp(cut(PAD[(i * 5 + 1) % 6], length=0.2, speed=0.8 * speed), 120, padtop), 0.05, 0.02)
    return mix((unit(a), weight), (unit(b), pad, 0.004))


def floor(a, layer, db, at=0.004):
    """The floor's own sound under the foot, so many dB quieter to the ear than the foot itself."""
    return mix((a, 1), (layer, 10 ** ((loudest(a) + db - loudest(layer)) / 20), at))


def takes(name, lufs, n=6, **kw):
    def add(fn):
        base, _, b = name.partition('@')
        for i in range(n):
            sfx(f'{base}_{i + 1}' + ('@' + b if b else ''), lufs, **kw)(lambda i=i: fn(i))
        return fn
    return add


@takes('FootstepConcrete', -19, top=4200)
def _(i):
    grit = [S2 + 'footstep_01.ogg', S2 + 'footstep_02.ogg', HIT + 'rock_falling_02.ogg', F0 + '03-footstep.ogg', S2 + 'footstep_01.ogg', S2 + 'footstep_02.ogg'][i]
    return room(floor(foot(i, 190), decay(bp(cut(grit, length=0.16, speed=0.75 + 0.05 * i), 600, 3000), 0.04), -7, 0.006), 0.18, 0.1, 1500, i)


@takes('FootstepMetal', -19, top=4000)
def _(i):
    ring = [S1 + 'metal_07.ogg', S1 + 'metal_09.ogg', MW + 'metal_slam_01.ogg', S1 + 'metal_03.ogg', S1 + 'metal_10.ogg', S2 + 'metal_hit_01.ogg'][i]
    return floor(foot(i, 180), decay(bp(cut(ring, length=0.42, speed=0.8 + 0.04 * i), 300, 2600), 0.12), -3)


@takes('StepJangpan', -20, top=3800)
def _(i):
    skin = MORE + 'Plastic/Plastic_%02d.wav' % [3, 6, 9, 12, 15, 18][i]
    return floor(foot(i, 170, pad=0.55, padtop=1800), decay(bp(cut(skin, length=0.12, speed=0.7), 800, 2800), 0.03), -8, 0.014)


@takes('StepTatami', -22, top=3600)
def _(i):
    straw = PAPER + 'Paper %s.wav' % ['Sound - 1', 'Sound - 2', 'Sound - 3', 'Crushed - 2', 'Sound - 2', 'Sound - 1'][i]
    rustle = fade(bp(cut(straw, at=0.05 + 0.04 * i, length=0.17, speed=0.7), 500, 2800), 0.03, 0.08)
    return floor(foot(i, 140, pad=0.5, padtop=1100), lp(rustle, 2400), -7, 0.01)


@takes('StepTile', -19.5, top=4500)
def _(i):
    slap = [S2 + 'footstep_02.ogg', S1 + 'other_04.ogg', S2 + 'footstep_01.ogg', MW + 'wood_hit_04.ogg', HIT + 'hit_08.ogg', S2 + 'misc_08.ogg'][i]
    return room(floor(foot(i, 200, pad=0.5, padtop=2000), decay(bp(cut(slap, length=0.1, speed=0.85), 900, 3400), 0.022), -3, 0.002), 0.28, 0.16, 2200, 10 + i)


@takes('StepWood', -19, top=3600)
def _(i):
    plank = [S2 + 'footstep_wood_01.ogg', S2 + 'footstep_wood_02.ogg', S2 + 'footstep_wood_03.ogg', S2 + 'footstep_wood_04.ogg', MW + 'wood_hit_08.ogg', S2 + 'wood_hit_02.ogg'][i]
    step = floor(foot(i, 160), decay(bp(cut(plank, length=0.3, speed=0.85), 200, 2000), 0.08), -1, 0.003)
    parts = [(step, 1)]
    if i in (1, 4):
        parts.append((fade(bp(cut(S1 + 'door_01.ogg', at=0.5 + 0.2 * i, length=0.22, speed=0.6), 200, 1300), 0.05, 0.12), 0.07, 0.06))
    return mix(*parts)


@takes('StepCarpet', -23, top=1800)
def _(i):
    return mix((foot(i, 130, pad=0.7, padtop=800), 1))


# ... and another kind of foot for each floor, to choose between: drier, from recorded shoes and socks alone
def other(i, top):
    p = [F0 + '03-footstep.ogg', F0 + '04-footstep.ogg', F0 + '05-footstep.ogg', F0 + '01-footstep_0.ogg', F0 + '02-footstep.ogg', F0 + '06-footstep.ogg'][i]
    return mix((lp(cut(p, speed=0.85, length=0.3), top), 1), (lp(cut(HIT + 'hit_07.ogg', length=0.15), 120), 0.6))


for ground, lufs, top in (('FootstepConcrete', -19, 2600), ('StepWood', -19, 1200), ('StepJangpan', -20, 1800), ('FootstepMetal', -19, 3400),
                          ('StepTile', -19.5, 3000), ('StepTatami', -22, 1500), ('StepCarpet', -23, 700)):
    takes(ground + '@B', lufs)(lambda i, top=top: other(i, top))


# ---------------------------------------------------------------- the mole itself

@takes('BreathIn', -21, 2, top=2600, low=120)
def _(i):
    x = bp(raw('ghost-breath/ghostbreath.flac')[int(0.25 * SR):int(1.9 * SR)], 180, 750)
    x = rate(x, 2.3 + 0.25 * i)
    n = len(x)
    return x * swell(n, [(0, 0), (0.12, 0.35), (n / SR * 0.75, 1), (n / SR, 0)]) ** 1.3


@takes('BreathOut', -21, 2, top=3400, low=120)
def _(i):
    x = bp(raw('ghost-breath/ghostbreath.flac')[int(1.0 * SR):int(3.4 * SR)], 180, 1000)
    x = rate(x, 1.75 - 0.2 * i)
    n = len(x)
    return x * swell(n, [(0, 0), (0.06, 1), (0.35, 0.6), (n / SR, 0)])


@sfx('BreathIn@B', -20, top=4000, low=120)
def _():
    x = lp(cut(CR2 + 'breath_02.ogg', length=0.4, speed=0.8), 3000)
    return x[::-1]


@sfx('BreathOut@B', -21, top=3400, low=120)
def _():
    return lp(cut(CR1 + 'breath.ogg', length=0.9, speed=0.65), 2400)


@takes('Pant', -20, 3, top=3600, low=140)
def _(i):
    a = lp(cut(CR2 + 'breath_02.ogg', length=0.4, speed=0.85 + 0.06 * i), 2600)
    b = lp(cut(CR1 + 'breath.ogg', length=0.5, speed=0.8 + 0.05 * i), 2000)
    return mix((fade(a[::-1], 0.05, 0.03), 0.5), (b, 1, 0.36))


@takes('HeartBeat', -20, 2, top=400, low=35)
def _(i):
    x = raw('heartbeat-single-sound/heartbeat.mp3_.flac')[int(0.1 * SR):int(0.95 * SR)]
    return fade(lp(rate(x, 1.0 + 0.05 * i), 240), 0.02, 0.2)


@takes('Slosh', -18, 4, top=3200, low=70)
def _(i):
    x = raw(WET + ('loop_water_02.ogg' if i % 2 == 0 else 'loop_water_01.ogg'))[int((0.4 + 0.6 * i) * SR):]
    x = lp(rate(x[:int(0.36 * SR)], 0.6), 1500)
    n = len(x)
    y = unit(x * swell(n, [(0, 0), (0.12, 1), (0.25, 0.35), (0.38, 0.8), (n / SR, 0)]))
    return mix((y, 1), (lp(cut(WET + ('bubble_01.ogg', 'bubble_02.ogg')[i % 2], length=0.4, speed=0.6), 900), 0.5, 0.08))


@takes('Gulp', -16, 3, top=3000, low=60)
def _(i):
    return mix((lp(cut(MORE + 'Drink/Drink_0%d.wav' % (i + 1), length=0.5, speed=0.85), 1800), 1), (lp(cut(CR2 + 'stomp_01.ogg', length=0.15), 150), 0.25))


@takes('NosePop', -18, 4, top=3200, low=90)
def _(i):
    a = cut(S1 + ('plop_02.ogg', 'plop_01.ogg')[i % 2], length=0.2, speed=0.72 + 0.06 * i)
    return mix((lp(a, 2200), 1), (lp(cut(WET + 'bubble_02.ogg', length=0.12, speed=0.9), 900), 0.3, 0.012), (lp(cut(MUD + 'mud_11.ogg', length=0.08), 500), 0.35))


@sfx('NosePop@B', -18, top=3200, low=90)
def _():
    return mix((lp(cut(CR2 + 'slime_07.ogg', length=0.16, speed=0.8), 1800), 1), (lp(cut(MUD + 'mud_25.ogg', length=0.12), 1500), 0.6, 0.02))


@takes('NoseGrip', -17, 2, top=3200, low=80)
def _(i):
    a = lp(cut(CR2 + 'slime_0%d.ogg' % (8 - i), length=0.5, speed=0.7), 1800)
    a = a[::-1]
    a = a[np.argmax(np.abs(a) > 0.12):]
    return mix((fade(a, 0.03, 0.04), 0.6), (lp(cut(MUD + 'mud_13.ogg', length=0.3, speed=0.8), 1600), 1, len(a) / SR * 0.7))


@takes('Splat', -15.5, 3, top=4200)
def _(i):
    return mix((lp(cut(SPLAT % (4, 3, 5)[i], length=0.8, speed=0.85), 3000), 0.8), (decay(lp(cut(CR2 + 'stomp_01.ogg', length=0.3, speed=0.8), 220), 0.1), 1))


@sfx('Splat@B', -15.5, top=4200)
def _():
    return mix((lp(cut(SPLAT % 7, length=0.5, speed=0.7), 2400), 1), (lp(cut(HIT + 'hit_02.ogg', length=0.4, speed=0.9), 260), 0.9))


@takes('Spark', -21, 4, top=6000, low=200)
def _(i):
    x = decay(lp(cut('electricity-sound-effects-0/spark.wav', length=0.3, speed=(0.42, 0.5, 0.36, 0.46)[i]), 2400), 0.07, 0.02)
    y = lp(raw('electricity-sound-effects-0/continuousspark.wav'), 3500)
    return mix((dip(x, 3500, 0.5), 1), (lp(cut(MECH + 'lightclunk1.wav', length=0.1, speed=0.9), 1500), 0.4), (unit(fade(rate(y, 0.6), 0.004, 0.05)), 0.3, 0.05 + 0.02 * i))


# ---------------------------------------------------------------- appliances

def home(name, at, seconds, low=60, top=5000, speed=1.0, cross=0.5):
    x = raw(HOME + name)[int(at * SR):int((at + (seconds + cross) * speed + 0.1) * SR)]
    return loop(bp(rate(x, speed), low, top), seconds, cross)


sfx('KettleBoil', -22, True, 4000)(lambda: home('boilingwater02.wav', 6, 5, 80, 3000, 0.85))
sfx('MicrowaveHum', -23, True, 3000)(lambda: home('microwave01.wav', 6, 5, 60, 2200))
sfx('WasherRumble', -17, True, 3000)(lambda: home('washer01.wav', 4, 6, 45, 2400))
sfx('FridgeHum', -23, True, 1500)(lambda: home('microwave02.wav', 8, 6, 45, 1100, 0.8))
sfx('FanWhirr', -22, True, 3500)(lambda: home('hepafilter01.wav', 5, 5, 70, 2600, 1.1))
sfx('DryerBlow', -18, True, 4500)(lambda: dip(home('kitchenstovefan01.wav', 6, 5, 150, 3600, 1.25), 3000, 0.4))
sfx('VacuumRoar', -17, True, 4500)(lambda: rms1(dip(home('vacuumcleaner01.wav', 6, 5, 120, 2600, 0.8), 3500, 0.6)) + 0.8 * rms1(home('industrialblower01.wav', 3, 5, 60, 900)))


@sfx('KettleWhistle', -18, True, 4200, 200)
def _():
    w = raw('steam-whistle/steam_whistle.wav')[int(0.7 * SR):int(2.0 * SR)]
    a = loop(rate(w, 1.9), 0.42, 0.2, 0.1)
    a = np.tile(a, 12)
    n = len(a)
    a = a * (1 - 0.18 * (0.5 + 0.5 * np.sin(2 * np.pi * 9 * np.arange(n) / n * 3)))
    hiss = home('boilingwater01.wav', 4, n / SR, 500, 3500)
    m = min(n, len(hiss))
    return rms1(lp(a[:m], 3500)) + 0.7 * rms1(hiss[:m])


@sfx('MicrowaveDing', -15, top=5500, low=150)
def _():
    return mix((decay(lp(cut('bell-dingschimes/bell_ding2.wav', length=1.3, speed=1.7), 4500), 0.45), 1), (lp(cut(S1 + 'switch_01.ogg'), 2500), 0.3))


@sfx('RadioSong', -19, True, 3200, 250)
def _():
    x = raw('the-accordion-sample/accordion_sample2_0.ogg')[int(4 * SR):int(24 * SR)]
    y = speaker(wow(loop(x, 14, 0.25, 3)), 320, 2600, 2.2)
    h = raw('radio-noise-1/radio_noise_loop.wav')[int(8 * SR):]
    y = loop(np.r_[y, y[:int(0.3 * SR)]], len(y) / SR - 0.02, 0.2, 0.0)
    return rms1(y) + 0.1 * rms1(loop(bp(h, 400, 2500), len(y) / SR, 0.5)[:len(y)])


@sfx('TapeSong', -18, True, 3600, 160)
def _():
    x = raw('elevator-music/ElevatorMusic.wav')[int(2 * SR):int(24 * SR)]
    y = loop(x, 14, 0.25, 3)
    y = speaker(rate(y, 0.94), 200, 2900, 1.8)
    n = len(y)
    return loop(np.r_[y, y[:int(0.3 * SR)]], n / SR - 0.02, 0.2)


def mumble(path, at, seconds, seed, speed=0.95):
    """Real speech cut where it is quiet and shuffled, so it is a voice but no words."""
    x = raw(path)[int(at * SR):int((at + seconds * speed * 1.7) * SR)]
    h = 441
    e = np.sqrt((x[:len(x) // h * h].reshape(-1, h) ** 2).mean(1))
    e = np.convolve(e, np.ones(3) / 3, 'same')
    cuts, i = [0], 0
    while i + 45 < len(e):
        i = i + 14 + int(np.argmin(e[i + 14:i + 45]))      # a piece is 0.14 to 0.45 s long
        cuts.append(i)
    pieces = [x[a * h:b * h] for a, b in zip(cuts, cuts[1:])]
    top = max(np.sqrt((p ** 2).mean()) for p in pieces)
    pieces = [p for p in pieces if np.sqrt((p ** 2).mean()) > top * 0.12]      # without the pauses
    np.random.default_rng(seed).shuffle(pieces)
    rng = np.random.default_rng(seed + 1)
    y = np.concatenate([np.r_[fade(p, 0.008, 0.02), np.zeros(int(SR * (0.32 if k % 9 == 8 else rng.uniform(0, 0.03))))] for k, p in enumerate(pieces)])
    return rate(y, speed)[:int(seconds * SR)]


PLANE = 'airport-announcement-voice-acting-stk/x/STK_Voice_Announcement_Normal.ogg'
NEWS = 'zombie-news-in-radio/radio_news_zombies.mp3'


@sfx('TvProgram', -18, True, 3400, 250)
def _():
    m = loop(raw('elevator-music/ElevatorMusic.wav')[int(30 * SR):int(48 * SR)], 11, 0.25, 2)
    n = len(m)
    v = mumble(NEWS, 2, n / SR + 1, 5)
    v = fade(np.r_[v, np.zeros(max(0, n - len(v)))][:n], 0.02, 0.1)
    y = speaker(0.45 * rms1(m) + rms1(v), 350, 2700, 2.0)
    return loop(np.r_[y, y[:int(0.3 * SR)]], n / SR - 0.02, 0.2)


# ---------------------------------------------------------------- the building and the ship

@sfx('ToiletFlush', -15, True, 3800)
def _():
    a = lp(cut(S1 + 'toilet_02.ogg', speed=0.9), 2600)
    b = lp(cut(S1 + 'toilet_01.ogg', length=4.4, speed=1.0), 2200)
    return fade(mix((a, 1), (b, 0.8, 0.3), length=4.6), 0.02, 0.9)


@sfx('CarAlarm', -15, True, 3200, 200)
def _():
    x = raw('sirens-and-alarm-noise/siren_0.mp3')[int(3.35 * SR):int(13.0 * SR)]
    return fade(room(dip(lp(rate(x, 0.8), 2400), 2800, 0.5), 0.5, 0.2, 1500)[:int(11.5 * SR)], 0.01, 0.4)


@sfx('GateMotor', -14, top=3800)
def _():
    d = lp(cut('old-elevator-door/old_elevator_door.mp3', length=3.2, speed=0.95), 2400)
    w = lp(cut('chain-winch-sounds/x/winch - Marker 2.wav', length=2.4, speed=0.75), 1900)
    return mix((d, 1), (fade(w, 0.1, 0.4), 0.45, 0.1), (decay(lp(cut(S1 + 'slam_02.ogg', speed=0.8), 900), 0.2), 0.7, 2.15))


@sfx('BreakerThrow', -11.5, top=4200)
def _():
    a = lp(cut('sfx-circuit-breaker/x/switch on.wav', length=0.5, speed=0.7), 3200)
    b = decay(lp(cut(MW + 'metal_slam_01.ogg', speed=0.7), 1200), 0.25)
    hum = home('microwave02.wav', 8, 2.2, 45, 500)
    n = len(hum)
    return room(mix((a, 1), (b, 0.8, 0.01), (unit(hum) * swell(n, [(0, 0), (0.5, 1), (n / SR, 0)]), 0.18, 0.25)), 0.5, 0.18, 1400)


@sfx('GridHum', -22, True, 900)
def _():
    x = raw('electronic-device-loop/qubodup-edev.flac')
    a = np.tile(loop(x, 1.25, 0.3, 0.12), 5)
    b = home('microwave02.wav', 10, len(a) / SR, 45, 700)
    m = min(len(a), len(b))
    return rms1(bp(a[:m], 50, 600)) * 0.5 + rms1(b[:m])


@sfx('VoltageRise', -16, top=2600)
def _():
    x = raw(HOME + 'computerfans01.wav')[:int(10 * SR)] + 0.6 * raw(HOME + 'industrialblower01.wav')[:int(10 * SR)]
    n = int(3.6 * SR)
    y = rate(lp(x, 2500), 0.5 + 1.5 * np.linspace(0, 1, n) ** 1.6)
    y = lp(y, 1800) * swell(len(y), [(0, 0), (0.6, 0.35), (2.9, 1), (3.6, 0)])
    creak = lp(cut(LOOP + 'machine_06.ogg', length=2.4, speed=0.6), 900)
    return mix((unit(y), 1), (fade(creak, 0.8, 0.6), 0.3, 0.8))


@sfx('TransmitterBoom', -10.5, top=3200, low=32)
def _():
    a = lp(cut(ELE + 'deathboom.wav', length=5, speed=0.9), 1400)
    b = lp(cut(S2 + 'thunder_01.ogg', length=5, speed=0.8), 700)
    c = decay(lp(cut(S1 + 'slam_02.ogg', speed=0.6), 1500), 0.3)
    return fade(mix((a, 0.8), (b, 0.6, 0.05), (c, 0.8), length=5), 0.002, 1.2)


@takes('Coins', -17, 3, top=6000, low=150)
def _(i):
    a = lp(cut(MORE + 'Money/Money_%02d.wav' % (1, 18, 31)[i], speed=0.75), 4500)
    b = lp(cut(MORE + 'Money/Money_%02d.wav' % (26, 1, 18)[i], speed=0.7), 4000)
    return dip(mix((a, 1), (b, 0.5, 0.14)), 3800, 0.4)


@takes('Paper', -19, 3, top=5000, low=100)
def _(i):
    return dip(cut(PAPER + 'Paper %s.wav' % ('Sound - 3', 'Sound - 2', 'Crushed - 2')[i], length=0.7, speed=0.85), 3500, 0.5)


@sfx('PuddleBuzz', -22, top=3200, low=70)
def _():
    x = lp(raw('electric-buzz/buzz_0.ogg'), 2200)
    y = rate(x, 0.6)
    return fade(mix((unit(y), 1), (lp(cut('electricity-sound-effects-0/continuousspark.wav', speed=0.5), 2800), 0.2, 0.5)), 0.05, 0.4)


@takes('DoorKnock', -13, 3, top=2600)
def _(i):
    k = [MW + 'wood_hammer_02.ogg', MW + 'wood_hit_08.ogg', S2 + 'wood_hit_02.ogg']
    at = [(0, 0.3, 0.58), (0, 0.24, 0.52), (0, 0.42)][i]
    return room(mix(*[(decay(lp(cut(k[(i + j) % 3], length=0.3, speed=0.72), 1500), 0.1), (1, 0.8, 0.95)[j], t) for j, t in enumerate(at)]), 0.35, 0.2, 1200, 30 + i)




@sfx('OfficeBroadcast', -15, top=3400, low=250)
def _():
    d = [lp(cut('bell-dingschimes/bell_ding%d.wav' % k, length=1.6), 3000) for k in (2, 1, 4)]
    v = fade(mumble(PLANE, 0, 7.2, 11, 0.9), 0.02, 0.2)
    n = fade(raw('radio-noise-1/radio_noise_loop.wav')[int(12 * SR):int(21.5 * SR)], 0.1, 0.5)
    y = mix((unit(d[0]), 0.7, 0.2), (unit(d[1]), 0.7, 0.75), (unit(d[2]), 0.7, 1.3), (rms1(v), 0.16, 2.8), (rms1(n), 0.012, 0))
    return room(speaker(y, 380, 2700, 1.8), 0.7, 0.3, 1800)


@takes('CctvSpeaker', -14.5, 2, top=3200, low=280)
def _(i):
    v = fade(mumble(PLANE, 12 * i, 1.45, 21 + i, 0.95), 0.02, 0.08)
    n = fade(raw('radio-noise-1/radio_noise_loop.wav')[int((20 + i) * SR):int((21.6 + i) * SR)], 0.01, 0.05)
    click = lp(cut(S1 + 'switch_01.ogg'), 2500)
    return speaker(mix((rms1(v), 0.2, 0.06), (rms1(n), 0.05), (click, 0.35), (click, 0.25, 1.5)), 400, 2600, 2.4)


# ---------------------------------------------------------------- the creatures

@takes('StepTv', -16.5, 4, top=2600)
def _(i):
    a = cut([MW + 'wood_slam_04.ogg', S1 + 'slam_03.ogg', MW + 'wood_close_02.ogg', S1 + 'door_close_04.ogg'][i], length=0.35, speed=0.75)
    return mix((decay(lp(a, 900), 0.12), 1), (lp(cut(S1 + 'glass_02.ogg', length=0.15, speed=0.5), 2200), 0.05, 0.03), (lp(cut(CR2 + 'stomp_01.ogg', length=0.2, speed=0.8), 160), 0.6))


@takes('StepFan', -16.5, 4, top=3200)
def _(i):
    a = cut(S1 + ('metal_03', 'metal_10', 'metal_07', 'metal_09')[i] + '.ogg', length=0.35, speed=0.8)
    return mix((decay(lp(a, 1700), 0.09), 1), (decay(lp(cut(MECH + 'lightclunk2.wav', length=0.2, speed=0.8), 2200), 0.05), 0.35, 0.03))


@takes('StepSpider', -19.5, 5, top=4200, low=150)
def _(i):
    a = cut([MW + 'wood_misc_08.ogg', MW + 'wood_misc_06.ogg', MW + 'wood_hit_07.ogg', MW + 'wood_misc_07.ogg', MW + 'wood_hit_05.ogg'][i], length=0.12, speed=1.3)
    return mix((decay(lp(a, 3000), 0.03), 1), (decay(lp(cut('tick-and-tock/tick.wav', length=0.08), 3000), 0.02), 0.35, 0.02))


@takes('StepStrip', -21, 4, top=3600, low=120)
def _(i):
    a = cut(MORE + 'Plastic/Plastic_%02d.wav' % (2, 7, 11, 16)[i], length=0.2, speed=0.8)
    return mix((decay(bp(a, 200, 2800), 0.05), 1), (decay(lp(cut(MW + 'wood_hit_05.ogg', length=0.1), 900), 0.03), 0.6))


@takes('StepKettle', -18, 4, top=3200, low=90)
def _(i):
    a = cut([S1 + 'pot_01.ogg', S1 + 'metal_06.ogg', HIT + 'metal_hit_05.ogg', S1 + 'pot_02.ogg'][i], length=0.25, speed=0.9)
    return mix((decay(lp(a, 2200), 0.06), 1), (lp(cut(WET + 'bubble_02.ogg', length=0.2, speed=0.8), 900), 0.25, 0.04))


@sfx('NoticeTv', -17, top=3800, low=70)
def _():
    n = raw('radio-noise-1/radio_noise_loop.wav')[int(30 * SR):int(31.2 * SR)]
    g = lp(cut(CR2 + 'monster_20.ogg', length=1.2, speed=0.8), 1200)
    return mix((unit(bp(n, 300, 3000)) * swell(len(n), [(0, 0), (0.05, 1), (0.25, 0.3), (0.5, 0.9), (1.2, 0)]), 0.5), (g, 1, 0.05), (lp(cut(S1 + 'switch_02.ogg'), 2000), 0.5))


@sfx('NoticeFan', -15.5, top=3200, low=70)
def _():
    w = lp(cut('chain-winch-sounds/x/winch - Marker #7.wav', length=1.1, speed=0.8), 2200)
    return mix((fade(w, 0.01, 0.3), 1), (lp(cut(CR2 + 'monster_12.ogg', speed=0.7), 900), 0.6, 0.15))


@sfx('NoticeSpider', -14, top=4200, low=120)
def _():
    c = lp(cut('clock-wind-sounds/multiwind1.wav', length=0.7, speed=0.9), 3500)
    b = decay(lp(cut(S1 + 'bell_01.ogg', length=0.9, speed=0.7), 3000), 0.3)
    return dip(mix((c, 0.6), (b, 0.5, 0.1), (b, 0.6, 0.28), (lp(cut(CR2 + 'bug_10.ogg', speed=0.6), 2600), 0.4, 0.35)), 3300, 0.5)


@sfx('NoticeBlanket', -16, top=2200, low=70)
def _():
    a = lp(cut(CR1 + 'howl.ogg', speed=0.6), 1000)
    b = bp(raw('ghost-breath/ghostbreath.flac')[:int(2.2 * SR)], 200, 1800)
    return mix((fade(a, 0.15, 0.4), 0.6), (unit(fade(rate(b, 1.7), 0.1, 0.4)), 0.8))


@sfx('AttackTv', -13.5, top=4200)
def _():
    n = raw('radio-noise-1/radio_noise_loop.wav')[int(33 * SR):int(33.8 * SR)]
    return mix((lp(cut(CR1 + 'roar_02.ogg', speed=0.85), 1500), 1), (lp(cut(HIT + 'glass_breaking_01.ogg', speed=0.55), 3200), 0.35, 0.06), (unit(fade(bp(n, 300, 3000), 0.01, 0.4)), 0.4))


@sfx('AttackFan', -12.5, top=4200)
def _():
    return mix((lp(cut(HIT + 'metal_hit_02.ogg', speed=0.7), 2200), 1), (lp(cut(LOOP + 'saw.ogg', length=0.8, speed=0.8), 2200), 0.5, 0.03), (lp(cut(CR2 + 'roar_04.ogg', speed=0.8, length=0.8), 1200), 0.5))


@sfx('AttackSpider', -13, top=4500, low=80)
def _():
    return dip(mix((lp(cut(CR2 + 'attack_02.ogg', speed=0.8), 3000), 1), (lp(cut('clock-wind-sounds/multiwind2.wav', length=0.5), 3000), 0.5), (lp(cut(CR2 + 'bug_10.ogg', speed=0.55), 2600), 0.4, 0.05)), 3300, 0.5)


@sfx('HitTv', -14, top=3600)
def _():
    return mix((lp(cut(S1 + 'slam_02.ogg', speed=0.9), 1300), 1), (lp(cut(HIT + 'glass_breaking_01.ogg', length=0.6, speed=0.5), 2800), 0.25, 0.02))


@sfx('HitFan', -15, top=3600)
def _():
    return mix((lp(cut(S1 + 'metal_12.ogg', length=0.8, speed=0.85), 2200), 1), (lp(cut(MECH + 'rattle1.wav', length=0.6), 2000), 0.35, 0.06))


@sfx('HitSpider', -15, top=3800, low=80)
def _():
    return mix((lp(cut('spring-sounds/x/door springs/door spring - Region #5.wav', speed=0.8), 2200), 1), (lp(cut(MW + 'wood_hit_08.ogg'), 1200), 0.7), (decay(lp(cut(S1 + 'bell_01.ogg', speed=0.6), 2500), 0.2), 0.2, 0.02))


@sfx('PlugIn', -16, top=4500, low=80)
def _():
    return mix((lp(cut(MECH + 'lightclunk1.wav', speed=0.75), 2600), 1), (lp(cut(MW + 'wood_hit_05.ogg'), 900), 0.6, 0.1), (lp(cut('electricity-sound-effects-0/spark.wav', speed=0.55), 3800), 0.3, 0.16))


@sfx('StripDrain', -20, True, 2600, 60)
def _():
    b = rate(raw('electric-buzz/buzz_0.ogg')[int(0.15 * SR):int(0.85 * SR)], 0.55)
    a = np.tile(loop(lp(b, 1500), 0.9, 0.25, 0.08), 4)
    h = home('microwave02.wav', 5, len(a) / SR, 50, 900, 1.2)
    m = min(len(a), len(h))
    return rms1(a[:m]) * 0.6 + rms1(h[:m])


@sfx('BlanketHum', -22, True, 1400, 60)
def _():
    m = rate(raw('background-voices/x/Moaning Beast.mp3')[int(0.5 * SR):int(8 * SR)], 0.75)
    b = raw('ghost-breath/ghostbreath.flac')[int(0.3 * SR):int(3.0 * SR)]
    m = loop(lp(m, 500), 6, 0.8)
    b = rate(lp(b, 1400), 0.9)
    y = mix((rms1(m), 1), (rms1(fade(b, 0.6, 0.8)), 0.6, 0.2), (rms1(fade(b, 0.6, 0.8)), 0.45, 2.95), length=len(m) / SR)
    return y


# ---------------------------------------------------------------- the layers of tension (loops under everything)

@sfx('LayerPulse', -23, True, 500, 32)
def _():
    h = lp(rate(raw('heartbeat-single-sound/heartbeat.mp3_.flac')[int(0.1 * SR):int(1.0 * SR)], 0.8), 200)
    h = unit(fade(h, 0.02, 0.3))
    bed = loop(bp(raw(S2 + 'loop_machine_01.ogg'), 40, 250), 6.4, 0.8)
    bed = rate(bed, 0.8)[:int(8 * SR)]
    return mix(*[(h, 1, 0.02 + 1.6 * k) for k in range(5)], (unit(bed), 0.18), length=8)


@sfx('LayerDread', -25, True, 900, 32)
def _():
    a = loop(rate(raw('background-voices/x/Background Growl.mp3')[:int(13 * SR)], 0.6), 16, 2.0)
    b = loop(rate(lp(raw(S2 + 'loop_ambient_04.ogg'), 900), 0.55), 16, 1.0)
    m = min(len(a), len(b))
    return rms1(lp(a[:m], 280)) + 0.35 * rms1(b[:m])


@sfx('LayerSurge', -18, True, 1600, 32)
def _():
    a = loop(rate(lp(raw(LOOP + 'machine_11.ogg'), 1500), 0.6), 8, 0.9)
    s = lp(cut('spring-sounds/x/door springs/door spring - Region #6.wav', speed=0.4), 900)
    t = loop(rate(raw(S2 + 'loop_ambient_03.ogg'), 0.4), 7.9, 0.5)
    n = len(a)
    return mix((rms1(a), 1), (rms1(np.r_[t, t][:n]), 0.4), (unit(fade(s, 0.4, 0.8)), 1.4, 1.5), length=n / SR)


# ---------------------------------------------------------------- measuring and writing

def measure(x, looped):
    X = np.abs(np.fft.rfft(x * np.hanning(len(x)))) ** 2
    f = np.fft.rfftfreq(len(x), 1 / SR)
    share = X[(f >= 2000) & (f < 6000)].sum() / (X.sum() + 1e-12) * 100
    peak = np.abs(x).max()
    edge = max(abs(x[0]), abs(x[-1])) / peak
    seam = 0.0
    if looped:   # the step over the seam against ordinary steps of the sound; and the level before and after it
        d = np.abs(np.diff(x))
        seam = abs(x[0] - x[-1]) / (np.percentile(d, 99) + 1e-9)
    e = np.sqrt(np.convolve(x ** 2, np.ones(220) / 220, 'valid')[::220])
    start = np.argmax(e > e.max() * 0.03) * 220 / SR
    return dict(seconds=len(x) / SR, lufs=loudest(x), peak=20 * math.log10(peak), high=share, edge=edge, seam=seam, start=start)


def start(src, out, b, index):
    global SRC, OUT
    SRC, OUT = src, (out, b, index)


def make(name):
    fn, lufs, looped, top, low = RECIPES[name]
    out, other_out, index = OUT
    b = '@' in name
    used.clear()
    try:
        x = fn()
        if looped:   # filtered over the seam: two rounds, the second is kept
            x = level(hp(lp(np.tile(x, 2), top), low)[len(x):], lufs)
        else:
            x = level(fade(hp(lp(np.r_[x, np.zeros(200)], top), low), 0.002, 0.03), lufs)
    except Exception as e:
        return f'FAILED {name}: {e!r}', None
    m = measure(x, looped)
    sf.write(os.path.join(other_out if b else out, name.replace('@', '_') + '.wav'), x, SR, subtype='PCM_16')
    flags = [k for k, v in (('LOUD', abs(m['lufs'] - lufs) > 1), ('PEAK', m['peak'] > -1.5), ('HIGH', m['high'] > 35),
                            ('EDGE', not looped and m['edge'] > 0.01), ('SEAM', m['seam'] > 2), ('LATE', not looped and m['start'] > 0.06)) if v]
    slugs = list(dict.fromkeys(p.split('/')[0] for p in used))
    return (f"{name:20} {m['seconds']:5.2f}s {m['lufs']:6.1f} LUFS peak {m['peak']:5.1f} 2-6k {m['high']:4.1f}% seam {m['seam']:.2f} start {m['start']:.3f} {' '.join(flags)}",
            '\t'.join([name.replace('@', '_'), f"{m['seconds']:.2f}", 'loop' if looped else '', f"{m['lufs']:.1f}", ' + '.join(p.split('/')[-1] for p in used),
                       ' ; '.join('https://opengameart.org/content/' + s for s in slugs), ' ; '.join(index[s]['author'] for s in slugs), 'CC0 1.0']))


def main():
    global SRC
    ap = argparse.ArgumentParser()
    ap.add_argument('--src', required=True)
    ap.add_argument('--index', required=True)
    ap.add_argument('--only', nargs='*')
    ap.add_argument('--b')
    ap.add_argument('--game', type=int, default=1, help='0: only the other candidates')
    o = ap.parse_args()
    SRC = o.src
    index = json.load(open(o.index, encoding='utf-8'))
    out = os.path.join(ROOT, 'Assets', '_Game', 'Resources', 'Audio', 'Sfx')
    os.makedirs(out, exist_ok=True)
    names = [n for n in RECIPES if (not o.only or re.split('[_@]', n)[0] in o.only) and (o.b if '@' in n else o.game)]
    with Pool(6, start, (SRC, out, o.b, index)) as pool:
        done = pool.map(make, names, chunksize=3)
    rows, bad = [], []
    for text, row in done:
        print(text)
        (rows if row else bad).append(row or text)
    head = 'file\tseconds\tloop\tloudest 0.1 s (LUFS)\trecordings\tpages\tauthors\tlicence\n'
    ours, others = [[r for r in rows if r.split('\t')[0].endswith('_B') == b] for b in (False, True)]
    if ours and not o.only:
        with open(os.path.join(ROOT, 'Docs', 'Audio', 'SFX_SOURCES.tsv'), 'w', encoding='utf-8', newline='\n') as f:
            f.write(head + '\n'.join(ours) + '\n')
    if others and not o.only:
        with open(os.path.join(o.b, 'sources_b.tsv'), 'w', encoding='utf-8', newline='\n') as f:
            f.write(head + '\n'.join(others) + '\n')
    print(len(rows), 'written', len(bad), 'failed')


if __name__ == '__main__':
    main()
