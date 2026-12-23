"""Procedural sounds of the v0.27 in-game update (original, generated here; no third-party samples).

    python tools/audio/synth_v27.py [--out DIR] [Name.wav ...]     # all of them, or only the named files

Same house style and helpers as synth_sfx.py. "loop" sounds repeat without a seam (their ends are cross-faded).
"""
import os
import sys

import numpy as np

import synth_sfx as s
from synth_sfx import RATE, lowpass, bandpass, env, reverb, normalize

SOUNDS = {}


def sound(name):
    def add(fn):
        SOUNDS[name + '.wav'] = fn
        return fn
    return add


def noise(n, seed):
    return np.random.default_rng(seed).standard_normal(n)


def tt(seconds):
    n = int(seconds * RATE)
    return n, np.arange(n) / RATE


def sweep(freq):
    return 2 * np.pi * np.cumsum(freq) / RATE


def loop(x, fade=0.25):
    """Cross-fades the tail into the head, so it repeats without a click."""
    f = int(fade * RATE)
    head, tail = x[:f], x[-f:]
    r = np.linspace(0, 1, f)
    out = x[:-f].copy()
    out[:f] = head * np.sqrt(r) + tail * np.sqrt(1 - r)
    return out


def put(x, y, at, gain=1.0):
    i = int(at * RATE)
    m = min(len(y), len(x) - i)
    if m > 0:
        x[i:i + m] += y[:m] * gain


# ---------------------------------------------------------------- the mole

@sound('Slosh')
def slosh():
    n, t = tt(0.55)
    f = 210 + 90 * np.sin(2 * np.pi * 3.1 * t + 0.4) * np.exp(-t / 0.3)
    x = np.sin(sweep(f)) * env(n, 0.05, 0.13) * 0.6
    for at, fr in ((0.06, 330), (0.15, 260), (0.21, 420), (0.3, 300)):
        m, u = tt(0.09)
        put(x, np.sin(sweep(fr + 900 * u)) * env(m, 0.004, 0.025), at, 0.35)
    x += bandpass(noise(n, 1), 250, 900) * env(n, 0.07, 0.12) * 0.8
    return normalize(lowpass(x, 1500), -4, -21)


@sound('Gulp')
def gulp():
    n, t = tt(0.42)
    f = 340 - 190 * np.clip(t / 0.12, 0, 1) + 120 * np.exp(-((t - 0.2) / 0.03) ** 2)
    x = np.sin(sweep(f)) * env(n, 0.01, 0.07)
    m, u = tt(0.14)
    put(x, np.sin(sweep(150 + 260 * np.clip(u / 0.05, 0, 1))) * env(m, 0.004, 0.035), 0.17, 0.9)
    x += bandpass(noise(n, 2), 300, 1200) * env(n, 0.004, 0.02) * 0.35
    return normalize(lowpass(x, 1800), -3, -18)


@sound('NosePop')
def nose_pop():
    n, t = tt(0.2)
    x = np.sin(sweep(320 + 900 * (1 - np.exp(-t / 0.012)))) * env(n, 0.001, 0.022)
    x += bandpass(noise(n, 3), 700, 3200) * env(n, 0.0008, 0.006) * 0.8
    x += np.sin(2 * np.pi * 170 * t) * env(n, 0.002, 0.03) * 0.5
    return normalize(lowpass(x, 5200), -2.5, -17)


@sound('Spark')
def spark():
    n, t = tt(0.4)
    r = np.random.default_rng(4)
    x = np.zeros(n)
    for _ in range(14):
        m, u = tt(r.uniform(0.004, 0.022))
        put(x, bandpass(r.standard_normal(m + 64), 1400, 9000)[:m] * np.exp(-u / 0.004), r.uniform(0, 0.3), r.uniform(0.4, 1))
    x += np.sign(np.sin(2 * np.pi * 100 * t)) * bandpass(noise(n, 5), 900, 5000) * 0.18 * np.exp(-t / 0.14)
    return normalize(x, -4, -21)


@sound('PuddleBuzz')
def puddle_buzz():
    n, t = tt(2.25)
    a = 0.5 + 0.5 * np.clip(np.sin(2 * np.pi * 1.5 * t) + 0.4 * np.sin(2 * np.pi * 4.0 * t), -1, 1)
    x = np.tanh(3 * np.sin(2 * np.pi * 120 * t)) * a * 0.3 + bandpass(noise(n, 6), 1800, 5200) * a ** 3 * 0.35
    return normalize(loop(lowpass(x, 6000)), -8, -27)


# ---------------------------------------------------------------- appliances

@sound('KettleBoil')
def kettle_boil():
    n, t = tt(2.75)
    r = np.random.default_rng(7)
    x = lowpass(noise(n, 8), 420) * 1.6 + bandpass(noise(n, 9), 900, 3000) * 0.12
    for _ in range(90):
        m, u = tt(0.05)
        f = r.uniform(260, 700)
        put(x, np.sin(sweep(f + f * 7 * u)) * env(m, 0.003, 0.012), r.uniform(0, 2.65), r.uniform(0.15, 0.5))
    return normalize(loop(x), -6, -23)


@sound('KettleWhistle')
def kettle_whistle():
    n, t = tt(2.75)
    f = 2050 + 24 * np.sin(2 * np.pi * 6.4 * t) + 12 * np.sin(2 * np.pi * 2 * t)
    x = np.sin(sweep(f)) + 0.35 * np.sin(sweep(f * 1.5)) + 0.18 * np.sin(sweep(f * 2.01))
    x = x * (0.85 + 0.15 * np.sin(2 * np.pi * 6.4 * t)) + bandpass(noise(n, 10), 1600, 6500) * 0.5
    return normalize(loop(x), -7, -21)


@sound('MicrowaveHum')
def microwave_hum():
    n, t = tt(2.25)
    x = sum(np.sin(2 * np.pi * 60 * k * t + k) / k for k in (1, 2, 3, 4, 6)) + lowpass(noise(n, 11), 700) * 0.7
    return normalize(loop(x * (1 + 0.08 * np.sin(2 * np.pi * 2 * t))), -8, -23)


@sound('MicrowaveDing')
def microwave_ding():
    n, _ = tt(1.5)
    x = s.bell(1975, n, 0.0, 0.5, 1.0) + s.bell(3950, n, 0.0, 0.2, 0.25)
    return normalize(reverb(x, 0.15), -3, -20)


@sound('WasherRumble')
def washer_rumble():
    n, t = tt(3.25)
    turn = 1.0 / 0.375
    thud = np.zeros(n)
    m, u = tt(0.3)
    for i in range(9):
        put(thud, np.sin(sweep(88 - 90 * u)) * env(m, 0.006, 0.07), i * 0.375, 1.0 if i % 2 else 0.7)
    slosh_ = bandpass(noise(n, 12), 220, 900) * (0.5 + 0.5 * np.sin(2 * np.pi * turn * t)) ** 2
    x = thud * 1.3 + slosh_ * 0.45 + np.sin(2 * np.pi * 100 * t) * 0.16 + bandpass(noise(n, 13), 90, 260) * 0.4
    return normalize(loop(x), -4, -20)


def song(notes, beat, tone, bass=(), total=None):
    end = total if total else max(a + d for a, d, _ in notes) * beat
    n, _ = tt(end)
    x = np.zeros(n)
    for a, d, f in notes:
        m, u = tt(d * beat)
        put(x, tone(f, u) * np.minimum(1, u / 0.012) * np.minimum(1, (d * beat - u) / 0.05), a * beat, 0.6)
    for a, d, f in bass:
        m, u = tt(d * beat)
        put(x, np.sin(2 * np.pi * f * u) * np.exp(-u / 0.35) * np.minimum(1, u / 0.01), a * beat, 0.8)
    return x


NOTE = {k: 440 * 2 ** ((i - 9) / 12) for i, k in enumerate(['c4', 'cs4', 'd4', 'ds4', 'e4', 'f4', 'fs4', 'g4', 'gs4', 'a4', 'as4', 'b4',
                                                            'c5', 'cs5', 'd5', 'ds5', 'e5', 'f5', 'fs5', 'g5', 'gs5', 'a5'])}


@sound('RadioSong')
def radio_song():
    """An old waltz through a tiny speaker, half drowned in static."""
    k = NOTE
    tune = [(0, 2, k['a4']), (2, 1, k['c5']), (3, 2, k['e5']), (5, 1, k['d5']), (6, 2, k['c5']), (8, 1, k['a4']), (9, 3, k['b4']),
            (12, 2, k['gs4']), (14, 1, k['b4']), (15, 2, k['d5']), (17, 1, k['c5']), (18, 2, k['b4']), (20, 1, k['gs4']), (21, 3, k['a4'])]
    roots = [k['a4'], k['a4'], k['f4'], k['e4'], k['e4'], k['e4'], k['e4'], k['a4']]
    bass = [(b * 3, 1, f / 4) for b, f in enumerate(roots)] + [(b * 3 + j, 0.5, f / 2) for b, f in enumerate(roots) for j in (1, 2)]
    tone = lambda f, u: (np.sin(2 * np.pi * f * u + 0.5 * np.sin(2 * np.pi * 5.5 * u)) + 0.4 * np.sin(4 * np.pi * f * u) + 0.2 * np.sin(6 * np.pi * f * u))
    x = song(tune, 0.34, tone, bass)
    n = len(x)
    t = np.arange(n) / RATE
    x = bandpass(np.tanh(x * 1.4), 380, 2900)
    fade = 0.5 + 0.5 * np.sin(2 * np.pi * t / (n / RATE) * 2)
    x += bandpass(noise(n, 14), 600, 4200) * (0.05 + 0.12 * fade ** 4)
    return normalize(x, -5, -21)


@sound('TapeSong')
def tape_song():
    """A cheap synth-pop cassette whose tape drags."""
    k = NOTE
    riff = [(0, .5, k['e4']), (.5, .5, k['g4']), (1, .5, k['b4']), (1.5, 1, k['d5']), (2.5, .5, k['b4']), (3, 1, k['g4']),
            (4, .5, k['c4']), (4.5, .5, k['e4']), (5, .5, k['g4']), (5.5, 1, k['b4']), (6.5, .5, k['g4']), (7, 1, k['e4']),
            (8, .5, k['a4']), (8.5, .5, k['c5']), (9, .5, k['e5']), (9.5, 1, k['d5']), (10.5, .5, k['c5']), (11, 1, k['a4']),
            (12, .5, k['b4']), (12.5, .5, k['a4']), (13, .5, k['fs4']), (13.5, 2.5, k['b4'])]
    bass = [(i * .5, .45, f / 4) for i, f in enumerate(sum(([k[r]] * 8 for r in ('e4', 'c4', 'a4', 'b4')), []))]
    tone = lambda f, u: np.tanh(1.5 * (np.sin(2 * np.pi * f * u) + 0.3 * np.sin(6 * np.pi * f * u) + 0.2 * np.sin(10 * np.pi * f * u)))
    x = song(riff, 0.46, tone, bass)
    n = len(x)
    for b in range(int(n / RATE / 0.46)):
        m, u = tt(0.12)
        put(x, noise(m, 20 + b) * np.exp(-u / (0.03 if b % 2 else 0.012)), b * 0.46, 0.35 if b % 2 else 0.2)
        if b % 2 == 0:
            put(x, np.sin(sweep(130 - 700 * u)) * np.exp(-u / 0.05), b * 0.46, 1.0)
    t = np.arange(n) / RATE
    warp = np.clip(t * RATE + 95 * np.sin(2 * np.pi * t / (n / RATE) * 3) + 12 * np.sin(2 * np.pi * t / (n / RATE) * 37), 0, n - 1)
    x = np.interp(warp, np.arange(n), x)
    return normalize(lowpass(x, 5200) + bandpass(noise(n, 15), 3000, 8000) * 0.02, -4, -20)


@sound('TvProgram')
def tv_program():
    """A game show behind a wall: murmuring voices, a jingle, thin laughter."""
    n, t = tt(6.25)
    r = np.random.default_rng(16)
    x = np.zeros(n)
    at = 0.1
    while at < 5.6:
        d = r.uniform(0.09, 0.24)
        m, u = tt(d)
        f0 = r.uniform(110, 210)
        buzz = np.sign(np.sin(sweep(np.full(m, f0) * (1 + 0.1 * np.sin(2 * np.pi * 4 * u))))) + 0.2 * r.standard_normal(m)
        form = r.uniform(350, 900)
        put(x, bandpass(buzz, form * 0.8, form * 2.4) * np.sin(np.pi * u / d) ** 0.7, at, r.uniform(0.5, 1))
        at += d + r.choice([0.02, 0.05, 0.3], p=[0.6, 0.3, 0.1])
    for i, f in enumerate((784, 988, 1175, 1568)):
        put(x, s.bell(f, int(0.6 * RATE), 0, 0.16, 0.35), 3.0 + i * 0.09)
    laugh = bandpass(noise(n, 17), 500, 2600) * np.exp(-((t - 4.6) / 0.6) ** 2) * (0.6 + 0.4 * np.sin(2 * np.pi * 5.6 * t))
    x += laugh * 0.8 + np.sin(2 * np.pi * 60 * t) * 0.04
    return normalize(loop(bandpass(x, 180, 3400)), -5, -22)


@sound('FanWhirr')
def fan_whirr():
    n, t = tt(2.25)
    x = lowpass(noise(n, 18), 900) * (0.75 + 0.25 * np.sin(2 * np.pi * 26 * t)) + np.sin(2 * np.pi * 104 * t) * 0.13
    for i in range(4):
        m, u = tt(0.03)
        put(x, np.sin(2 * np.pi * 1300 * u) * np.exp(-u / 0.006), 0.25 + i * 0.5, 0.25)
    return normalize(loop(x), -7, -23)


@sound('DryerBlow')
def dryer_blow():
    n, t = tt(2.25)
    x = bandpass(noise(n, 19), 300, 3800) + np.sin(sweep(np.full(n, 420.0) + 5 * np.sin(2 * np.pi * 3 * t))) * 0.35 + np.sin(2 * np.pi * 840 * t) * 0.15
    return normalize(loop(x), -5, -20)


@sound('FridgeHum')
def fridge_hum():
    n, t = tt(2.25)
    x = np.sin(2 * np.pi * 60 * t) + 0.6 * np.sin(2 * np.pi * 120 * t + 0.4) + 0.2 * np.sin(2 * np.pi * 240 * t) + lowpass(noise(n, 21), 260) * 0.8
    x *= 1 + 0.14 * np.sin(2 * np.pi * 4 * t)
    return normalize(loop(x), -7, -22)


@sound('VacuumRoar')
def vacuum_roar():
    n, t = tt(2.25)
    x = bandpass(noise(n, 22), 180, 5200) * 0.9 + np.tanh(2 * np.sin(sweep(np.full(n, 236.0) + 3 * np.sin(2 * np.pi * 2 * t)))) * 0.45 + np.sin(2 * np.pi * 944 * t) * 0.14
    return normalize(loop(x), -3, -18)


# ---------------------------------------------------------------- the building

@sound('VoltageRise')
def voltage_rise():
    """The grid climbs a step: transformers groan up in pitch and something ticks over the walls."""
    n, t = tt(3.4)
    f = 50 + 38 * np.clip(t / 1.6, 0, 1) ** 2
    x = np.tanh(2.2 * (np.sin(sweep(f)) + 0.6 * np.sin(sweep(2 * f)) + 0.35 * np.sin(sweep(3.02 * f)))) * np.minimum(1, t / 0.4) * np.exp(-np.maximum(t - 1.7, 0) / 0.6)
    r = np.random.default_rng(23)
    for i in range(22):
        m, u = tt(0.02)
        put(x, bandpass(r.standard_normal(m + 64), 1500, 8000)[:m] * np.exp(-u / 0.004), 1.2 + r.uniform(0, 1.5), r.uniform(0.2, 0.9))
    return normalize(reverb(lowpass(x, 5000), 0.3), -2.5, -18)


@sound('GridHum')
def grid_hum():
    n, t = tt(3.25)
    x = np.tanh(1.8 * np.sin(2 * np.pi * 100 * t)) + 0.35 * np.sin(2 * np.pi * 204 * t) + 0.25 * np.sin(2 * np.pi * 300 * t)
    x = x * (0.7 + 0.3 * np.sin(2 * np.pi * 1 * t)) + bandpass(noise(n, 24), 1200, 4000) * 0.12 * (0.5 + 0.5 * np.sin(2 * np.pi * 3 * t)) ** 6
    return normalize(loop(x), -9, -24)


# ---------- batch 3: what each creature sounds like, hiding, the ship's door ----------

def crackle(n, seed, density=0.004):
    r = np.random.default_rng(seed)
    x = np.zeros(n)
    hits = r.random(n) < density
    x[hits] = r.standard_normal(hits.sum()) * 3
    return bandpass(x, 900, 7000)


def static(n, seed):
    return bandpass(noise(n, seed), 700, 8500) * (0.6 + 0.4 * np.sign(np.sin(2 * np.pi * 60 * np.arange(n) / RATE)))


def clack(freq, seed, tau=0.018):
    """A channel dial's knock: plastic, dry."""
    m, u = tt(0.09)
    return (np.sin(2 * np.pi * freq * u) + 0.6 * np.sin(2 * np.pi * freq * 2.7 * u)) * env(m, 0.0006, tau) + bandpass(noise(m, seed), 1200, 5200) * env(m, 0.0004, 0.004)


def ratchet(n, start, stop, rate0, rate1, pitch, seed):
    """Clockwork: evenly spaced metal ticks, speeding up or running down."""
    x = np.zeros(n)
    at, k = start, 0
    while at < stop:
        m, u = tt(0.03)
        put(x, (np.sin(2 * np.pi * pitch * (1 + 0.12 * (k % 2)) * u) + 0.5 * np.sin(2 * np.pi * pitch * 2.31 * u)) * env(m, 0.0004, 0.005), at, 0.8)
        at += 1 / (rate0 + (rate1 - rate0) * (at - start) / (stop - start))
        k += 1
    return x + bandpass(noise(n, seed), 2500, 6000) * 0.01


@sound('StepTv')
def step_tv():
    n, t = tt(0.38)
    x = np.sin(sweep(95 - 40 * np.clip(t / 0.1, 0, 1))) * env(n, 0.002, 0.07)
    put(x, clack(310, 61), 0.012, 0.3)                       # the cabinet knocks
    x += static(n, 62) * env(n, 0.02, 0.05) * 0.18           # and the picture jumps
    return normalize(x, -3, -19)


@sound('StepFan')
def step_fan():
    n, t = tt(0.34)
    scrape = bandpass(noise(n, 63), 1800, 5200) * (0.5 + 0.5 * np.sin(2 * np.pi * 46 * t)) * env(n, 0.03, 0.06)
    x = scrape * 0.9 + np.sin(2 * np.pi * 780 * t) * env(n, 0.001, 0.03) * 0.35 + np.sin(2 * np.pi * 1240 * t) * env(n, 0.001, 0.02) * 0.25
    return normalize(x, -4, -21)


@sound('StepSpider')
def step_spider():
    n, t = tt(0.16)
    x = np.zeros(n)
    for at, f in ((0.0, 2300), (0.045, 1900)):
        m, u = tt(0.05)
        put(x, (np.sin(2 * np.pi * f * u) + 0.4 * np.sin(2 * np.pi * f * 1.52 * u)) * env(m, 0.0004, 0.007), at)
    return normalize(x, -5, -22)


@sound('StepStrip')
def step_strip():
    n, t = tt(0.24)
    x = np.zeros(n)
    for i, at in enumerate((0.0, 0.05, 0.09)):               # several plugs clatter down one after another
        put(x, clack(520 + 90 * i, 64 + i, 0.01), at, 0.9 - 0.2 * i)
    x += bandpass(noise(n, 67), 250, 900) * env(n, 0.03, 0.05) * 0.4
    return normalize(x, -4, -21)


@sound('StepKettle')
def step_kettle():
    n, t = tt(0.26)
    x = bandpass(noise(n, 68), 250, 1500) * env(n, 0.001, 0.02)          # a bare sole slaps down
    x += np.sin(sweep(170 - 60 * np.clip(t / 0.05, 0, 1))) * env(n, 0.001, 0.035) * 0.7
    x += np.sin(sweep(430 + 60 * np.sin(2 * np.pi * 11 * t))) * env(n, 0.03, 0.05) * 0.14   # water in the pot
    return normalize(x, -4, -20)


@sound('NoticeTv')
def notice_tv():
    n, t = tt(1.1)
    x = np.zeros(n)
    for i, at in enumerate((0.0, 0.16, 0.3, 0.41)):          # the dial goes round: a snatch of something on each channel
        put(x, clack(420, 70 + i), at, 1.1)
        m, u = tt(0.13)
        tone = np.sign(np.sin(2 * np.pi * (310, 620, 210, 880)[i] * u)) * 0.12 + static(m, 75 + i) * 0.25
        put(x, tone * env(m, 0.004, 0.08), at + 0.02)
    m, u = tt(0.62)
    put(x, (static(m, 80) * 0.6 + np.sin(sweep(1100 * np.exp(-u / 0.5))) * 0.25) * env(m, 0.01, 0.28), 0.47)
    return normalize(x, -2.5, -17)


@sound('NoticeFan')
def notice_fan():
    n, t = tt(1.0)
    rate = 7 + 42 * np.clip(t / 0.7, 0, 1) ** 2              # the blades start up and catch on the cage
    phase = np.cumsum(rate) / RATE
    x = bandpass(noise(n, 81), 1600, 6000) * np.clip(np.cos(2 * np.pi * phase), 0, 1) ** 6 * 1.4
    x += np.sin(sweep(90 + 260 * np.clip(t / 0.7, 0, 1))) * 0.35
    x += np.sin(sweep(1500 + 300 * np.sin(2 * np.pi * 9 * t))) * np.exp(-((t - 0.7) / 0.16) ** 2) * 0.35
    return normalize(x * np.clip(t / 0.03, 0, 1) * np.clip((1.0 - t) / 0.2, 0, 1), -2.5, -17)


@sound('NoticeSpider')
def notice_spider():
    n, t = tt(0.9)
    x = ratchet(n, 0.0, 0.62, 12, 46, 2100, 82)              # winding itself up, then one touch of the bell
    m, u = tt(0.26)
    put(x, (np.sin(2 * np.pi * 2650 * u) + 0.6 * np.sin(2 * np.pi * 4110 * u)) * env(m, 0.0006, 0.09), 0.63, 0.7)
    return normalize(x, -3, -18)


@sound('NoticeBlanket')
def notice_blanket():
    n, t = tt(1.1)
    x = bandpass(noise(n, 83), 300, 2200) * np.exp(-((t - 0.3) / 0.2) ** 2) + bandpass(noise(n, 84), 180, 1200) * np.exp(-((t - 0.68) / 0.18) ** 2) * 0.8
    x += np.sin(sweep(118 + 5 * np.sin(2 * np.pi * 4 * t))) * np.exp(-((t - 0.5) / 0.32) ** 2) * 0.35
    return normalize(x, -4, -20)


@sound('AttackTv')
def attack_tv():
    n, t = tt(1.0)
    x = static(n, 85) * np.clip(t / 0.5, 0, 1) ** 2 * np.clip((1.0 - t) / 0.12, 0, 1)
    x += np.sign(np.sin(sweep(70 + 160 * np.clip(t / 0.8, 0, 1) ** 2))) * 0.35 * np.clip((1.0 - t) / 0.12, 0, 1)
    put(x, clack(360, 86), 0.0, 1.4)
    return normalize(x, -2, -15.5)


@sound('AttackFan')
def attack_fan():
    n, t = tt(0.85)
    x = bandpass(noise(n, 87), 2200, 7500) * (0.35 + 0.65 * np.clip(np.sin(2 * np.pi * 58 * t), 0, 1)) * np.exp(-((t - 0.28) / 0.2) ** 2)
    x += np.sin(sweep(2300 - 1300 * np.clip(t / 0.6, 0, 1))) * np.exp(-((t - 0.25) / 0.17) ** 2) * 0.4
    x += bandpass(noise(n, 88), 200, 900) * np.exp(-((t - 0.4) / 0.2) ** 2) * 0.8
    return normalize(x, -2, -16)


@sound('AttackSpider')
def attack_spider():
    n, t = tt(0.6)
    x = ratchet(n, 0.0, 0.22, 60, 95, 2500, 89)              # the spring lets go
    m, u = tt(0.36)
    put(x, np.sin(sweep(500 + 1900 * np.exp(-u / 0.07) + 60 * np.sin(2 * np.pi * 31 * u))) * env(m, 0.002, 0.11), 0.2, 0.9)
    return normalize(x, -2.5, -17)


@sound('HitTv')
def hit_tv():
    n, t = tt(0.7)
    x = np.sin(sweep(120 - 70 * np.clip(t / 0.12, 0, 1))) * env(n, 0.001, 0.11) * 1.3
    x += bandpass(noise(n, 90), 500, 3500) * env(n, 0.0006, 0.03) + static(n, 91) * env(n, 0.04, 0.12) * 0.4
    return normalize(reverb(x, 0.12), -1.5, -15)


@sound('HitFan')
def hit_fan():
    n, t = tt(0.7)
    x = sum(np.sin(2 * np.pi * f * t) * env(n, 0.0006, d) * a for f, d, a in ((640, 0.12, 0.5), (1130, 0.09, 0.45), (1870, 0.06, 0.35), (2790, 0.04, 0.25)))
    x += bandpass(noise(n, 92), 1500, 6500) * env(n, 0.001, 0.05) * (0.5 + 0.5 * np.sin(2 * np.pi * 70 * t))
    x += np.sin(2 * np.pi * 105 * t) * env(n, 0.001, 0.06) * 0.9
    return normalize(x, -1.5, -15.5)


@sound('HitSpider')
def hit_spider():
    n, t = tt(0.55)
    x = sum(np.sin(2 * np.pi * f * t) * env(n, 0.0005, d) * a for f, d, a in ((2650, 0.1, 0.5), (4110, 0.07, 0.3), (1320, 0.05, 0.4)))
    x += bandpass(noise(n, 93), 300, 1600) * env(n, 0.001, 0.03) + np.sin(2 * np.pi * 160 * t) * env(n, 0.001, 0.04) * 0.7
    return normalize(x + ratchet(n, 0.08, 0.4, 40, 12, 2100, 94) * 0.3, -2, -16.5)


@sound('DoorKnock')
def door_knock():
    n, t = tt(0.95)
    x = np.zeros(n)
    for at, g in ((0.0, 1.0), (0.21, 0.85), (0.4, 1.1)):     # three blows on the ship's steel door, heard through it
        m, u = tt(0.4)
        blow = sum(np.sin(2 * np.pi * f * u) * env(m, 0.001, d) * a for f, d, a in ((74, 0.11, 1.0), (163, 0.09, 0.6), (291, 0.06, 0.35), (520, 0.03, 0.2)))
        put(x, blow + lowpass(noise(m, 95), 900) * env(m, 0.0008, 0.018) * 0.7, at, g)
    return normalize(reverb(x, 0.16), -1.5, -15.5)


@sound('BreathIn')
def breath_in():
    n, t = tt(0.6)
    x = bandpass(noise(n, 96), 900, 4200) * np.clip(t / 0.36, 0, 1) ** 1.5 * np.clip((0.44 - t) / 0.05, 0, 1)
    return normalize(x, -6, -24)


@sound('BreathOut')
def breath_out():
    n, t = tt(1.0)
    x = bandpass(noise(n, 97), 450, 2600) * np.clip(t / 0.05, 0, 1) * np.exp(-t / 0.26) * (0.85 + 0.15 * np.sin(2 * np.pi * 8 * t))
    return normalize(x, -5, -23)


@sound('PlugIn')
def plug_in():
    n, t = tt(0.6)
    x = np.zeros(n)
    put(x, clack(240, 98, 0.025), 0.0, 1.2)
    put(x, clack(330, 99, 0.02), 0.07, 0.9)
    x += (np.sign(np.sin(2 * np.pi * 100 * t)) * 0.2 + crackle(n, 100, 0.01) * 0.5) * np.where(t > 0.09, np.exp(-(t - 0.09) / 0.13), 0)
    return normalize(x, -2, -17)


@sound('StripDrain')
def strip_drain():
    n, t = tt(2.25)
    x = np.tanh(2.2 * np.sin(2 * np.pi * 100 * t)) * 0.6 + np.sin(2 * np.pi * 50 * t) * 0.4
    x += np.sin(sweep(420 + 40 * np.sin(2 * np.pi * 2 * t))) * 0.16 * (0.5 + 0.5 * np.sin(2 * np.pi * 4 * t))    # it swallows
    return normalize(loop(x + crackle(n, 101, 0.0015) * 0.35), -6, -20)


@sound('BlanketHum')
def blanket_hum():
    n, t = tt(3.25)
    x = np.sin(2 * np.pi * 60 * t) + 0.5 * np.sin(2 * np.pi * 120 * t) + 0.18 * np.sin(2 * np.pi * 240 * t)
    x = x * (0.75 + 0.25 * np.sin(2 * np.pi * t / 1.5)) + bandpass(noise(n, 102), 250, 1300) * 0.35 * np.clip(np.sin(2 * np.pi * t / 1.5), 0, 1) ** 2
    return normalize(loop(x), -9, -23)


# ---------------------------------------------------------------- floors and the body

def slap(freq, drop, tau, seed, low, high, bright, seconds=0.26):
    """One bare sole: a body thump and the surface answering it."""
    n, t = tt(seconds)
    x = np.sin(sweep(freq - drop * np.clip(t / 0.06, 0, 1))) * env(n, 0.002, tau)
    return n, t, x + bandpass(noise(n, seed), low, high) * env(n, 0.001, 0.02) * bright


@sound('StepJangpan')
def step_jangpan():
    n, t, x = slap(150, 50, 0.035, 110, 500, 2200, 0.55)     # vinyl over a heated floor: a soft slap that sticks
    put(x, bandpass(noise(int(0.06 * RATE), 111), 1500, 4200) * env(int(0.06 * RATE), 0.02, 0.012), 0.085, 0.3)
    return normalize(x, -5, -22)


@sound('StepTatami')
def step_tatami():
    n, t, x = slap(110, 35, 0.05, 112, 200, 900, 0.35, 0.3)  # packed straw: dull, with a dry rustle
    x += bandpass(noise(n, 113), 2600, 6500) * env(n, 0.03, 0.045) * 0.12
    return normalize(lowpass(x, 5200), -8, -25)


@sound('StepTile')
def step_tile():
    n, t, x = slap(210, 60, 0.02, 114, 1800, 6500, 0.8, 0.4) # hard and bright, the room answers
    x += np.sin(2 * np.pi * 1150 * t) * env(n, 0.0008, 0.012) * 0.35
    return normalize(reverb(x, 0.22), -3, -20)


@sound('StepWood')
def step_wood():
    n, t, x = slap(135, 30, 0.055, 115, 300, 1600, 0.45, 0.36)
    x += np.sin(2 * np.pi * 235 * t) * env(n, 0.001, 0.045) * 0.6 + np.sin(2 * np.pi * 390 * t) * env(n, 0.001, 0.025) * 0.3
    m, u = tt(0.16)                                          # the board gives a short creak
    creak = np.sign(np.sin(sweep(95 + 60 * u / 0.16))) * np.sin(2 * np.pi * 620 * u) * env(m, 0.05, 0.04)
    put(x, lowpass(creak, 1800), 0.1, 0.12)
    return normalize(x, -4, -21)


@sound('StepCarpet')
def step_carpet():
    n, t, x = slap(95, 25, 0.045, 116, 150, 700, 0.3)
    return normalize(lowpass(x, 1100), -8, -25)


@sound('Pant')
def pant():
    n, t = tt(0.8)                                           # in through the nose, out through the mouth
    x = bandpass(noise(n, 117), 900, 3600) * np.exp(-((t - 0.16) / 0.075) ** 2) * 0.6
    x += bandpass(noise(n, 118), 350, 1500) * np.exp(-((t - 0.5) / 0.11) ** 2)
    x += np.sin(sweep(210 - 60 * np.clip((t - 0.4) / 0.2, 0, 1))) * np.exp(-((t - 0.5) / 0.09) ** 2) * 0.18
    return normalize(x, -6, -23)


@sound('Splat')
def splat():
    n, t = tt(0.75)
    x = np.sin(sweep(120 - 75 * np.clip(t / 0.14, 0, 1))) * env(n, 0.002, 0.11) * 1.3
    x += bandpass(noise(n, 119), 250, 2200) * env(n, 0.002, 0.06) * 0.7
    for i in range(7):                                       # jelly settling
        put(x, np.sin(sweep(np.linspace(260 - 18 * i, 150, int(0.06 * RATE)))) * env(int(0.06 * RATE), 0.008, 0.02), 0.12 + 0.07 * i, 0.3 * 0.8 ** i)
    return normalize(reverb(x, 0.12), -2, -17)


@sound('NoseGrip')
def nose_grip():
    n, t = tt(0.6)
    x = np.sin(sweep(180 + 240 * np.clip(t / 0.09, 0, 1))) * env(n, 0.004, 0.05) * 0.8     # shoots up and catches
    x += bandpass(noise(n, 120), 700, 3200) * env(n, 0.002, 0.03) * 0.5
    x += np.sin(sweep(330 + 26 * np.sin(2 * np.pi * 13 * t))) * np.exp(-((t - 0.3) / 0.12) ** 2) * 0.35   # and creaks, stretched
    return normalize(x, -4, -20)


@sound('CctvSpeaker')
def cctv_speaker():
    n, t = tt(1.5)                                           # a tinny horn on the camera: two tones and a squawk
    x = np.sign(np.sin(2 * np.pi * 740 * t)) * ((t > 0.05) & (t < 0.35)) + np.sign(np.sin(2 * np.pi * 555 * t)) * ((t > 0.4) & (t < 0.8))
    f = 900 + 500 * np.sin(2 * np.pi * 7 * t) * np.exp(-((t - 1.05) / 0.2) ** 2)
    x += np.sin(sweep(f)) * np.exp(-((t - 1.05) / 0.16) ** 2) * 1.2 + noise(n, 121) * 0.12 * ((t > 0.02) & (t < 1.35))
    return normalize(reverb(bandpass(x, 500, 3400), 0.18), -2, -17)


# ---------------------------------------------------------------- the building (batch 5)

@sound('ToiletFlush')
def toilet_flush():
    n, t = tt(4.2)                                           # rushes, gurgles away, fills up again (repeats)
    rush = bandpass(noise(n, 201), 200, 2600) * np.clip(t / 0.15, 0, 1) * np.exp(-np.clip(t - 1.5, 0, 9) / 0.5)
    x = rush + bandpass(noise(n, 202), 1500, 5200) * 0.22 * np.clip((t - 1.4) / 0.8, 0, 1)
    for i in range(16):
        m = int(0.09 * RATE)
        put(x, np.sin(sweep(np.linspace(170 + 9 * i, 420 + 11 * i, m))) * env(m, 0.01, 0.03), 0.9 + 0.09 * i, 0.8)
    return normalize(loop(reverb(x, 0.2)), -3, -18)


@sound('CarAlarm')
def car_alarm():
    n, t = tt(4.25)                                          # three patterns one after another, like the real ones
    f = np.where(t < 1.5, np.where(np.mod(t, 0.3) < 0.15, 950, 700),
                 np.where(t < 2.7, 600 + 900 * np.mod(t - 1.5, 0.4) / 0.4, 800 + 420 * np.sin(2 * np.pi * 6 * t)))
    x = np.tanh(np.sin(sweep(f)) * 3)
    return normalize(loop(reverb(bandpass(x, 450, 4200), 0.22)), -3, -15)


@sound('GateMotor')
def gate_motor():
    n, t = tt(2.7)
    motor = np.sin(sweep(70 + 25 * np.clip(t / 0.3, 0, 1))) + 0.5 * np.sin(sweep(210 + 75 * np.clip(t / 0.3, 0, 1)))
    x = motor * 0.5 + bandpass(noise(n, 203), 300, 2500) * 0.3 * (0.6 + 0.4 * np.sign(np.sin(2 * np.pi * 14 * t)))
    x *= np.clip(t / 0.08, 0, 1) * np.clip((2.45 - t) / 0.08, 0, 1)
    m = int(0.25 * RATE)
    put(x, (np.sin(sweep(np.linspace(130, 60, m))) + bandpass(noise(m, 204), 200, 3000) * 0.6) * env(m, 0.002, 0.06), 2.42, 1.6)
    return normalize(reverb(x, 0.25), -2, -17)


@sound('BreakerThrow')
def breaker_throw():
    n, t = tt(2.6)
    x = np.sin(sweep(95 - 50 * np.clip(t / 0.2, 0, 1))) * env(n, 0.002, 0.3) * 1.6
    x += bandpass(noise(n, 205), 250, 3800) * env(n, 0.001, 0.05)
    x += (np.sin(2 * np.pi * 120 * t) + 0.5 * np.sin(2 * np.pi * 240 * t)) * np.clip((t - 0.15) / 0.3, 0, 1) * np.exp(-np.clip(t - 0.7, 0, 9) / 0.6) * 0.35
    return normalize(reverb(x, 0.35), -1, -16)


@sound('OfficeBroadcast')
def office_broadcast():
    n, t = tt(10.0)                                          # ding-dong-dang, then somebody mumbling through a bad speaker
    x = np.zeros(n)
    for i, f in enumerate((660, 554, 440, 554)):
        m = int(1.1 * RATE); u = np.arange(m) / RATE
        put(x, (np.sin(2 * np.pi * f * u) + 0.3 * np.sin(2 * np.pi * 2 * f * u)) * np.exp(-u / 0.35), 0.1 + 0.42 * i, 0.7)
    rng = np.random.default_rng(206)
    at = 2.3
    while at < 9.0:
        m = int(rng.uniform(0.09, 0.2) * RATE); u = np.arange(m) / RATE
        f0 = rng.uniform(105, 150)
        buzz = np.sign(np.sin(2 * np.pi * f0 * u)) * 0.5 + np.sin(2 * np.pi * f0 * u)
        a, b = rng.choice([(700, 1200), (400, 2000), (350, 800), (500, 1500), (300, 2300)])
        v = bandpass(buzz, a * 0.8, a * 1.25) + 0.7 * bandpass(buzz, b * 0.85, b * 1.15)
        put(x, v * np.hanning(m) ** 0.5, at, 1.6)
        at += m / RATE + (rng.uniform(0.25, 0.5) if rng.random() < 0.16 else rng.uniform(0.0, 0.03))
    x += noise(n, 207) * 0.03 * ((t > 1.9) & (t < 9.4))
    return normalize(reverb(np.tanh(bandpass(x, 420, 3000) * 1.6), 0.35), -3, -19)


@sound('CrankTurn')
def crank_turn():
    n, t = tt(2.25)                                          # a heavy flywheel: a growl that swells every turn, and the ratchet
    x = (np.sin(2 * np.pi * 62 * t) + 0.6 * np.sin(2 * np.pi * 93 * t)) * (0.6 + 0.4 * np.sin(2 * np.pi * 1.0 * t))
    x += bandpass(noise(n, 208), 200, 1500) * 0.2
    for i in range(22):
        m = int(0.04 * RATE)
        put(x, bandpass(noise(m, 209 + i), 1200, 5000) * env(m, 0.001, 0.008), i * 0.1, 0.8)
    return normalize(loop(x), -4, -19)


@sound('Coins')
def coins():
    n, t = tt(0.8)
    x = np.zeros(n)
    for i, (at, f) in enumerate(((0.0, 3900), (0.07, 4600), (0.13, 3500), (0.24, 5100), (0.33, 4200))):
        m = int(0.3 * RATE); u = np.arange(m) / RATE
        put(x, (np.sin(2 * np.pi * f * u) + 0.6 * np.sin(2 * np.pi * f * 1.47 * u)) * np.exp(-u / 0.05), at, 0.9 ** i)
    return normalize(x, -6, -24)


@sound('Paper')
def paper():
    n, t = tt(0.7)
    x = bandpass(noise(n, 231), 1500, 7000) * (np.exp(-((t - 0.12) / 0.05) ** 2) + 0.8 * np.exp(-((t - 0.33) / 0.07) ** 2) + 0.4 * np.exp(-((t - 0.5) / 0.04) ** 2))
    x *= 0.6 + 0.4 * np.sign(np.sin(sweep(90 + 60 * np.sin(23 * t))))
    return normalize(x, -7, -25)


# ---------------------------------------------------------------- layers of the background, the transmitter

@sound('LayerPulse')
def layer_pulse():
    n, t = tt(8.25)                                          # tier 2: something big breathing in the walls
    x = np.sin(2 * np.pi * 41 * t) * (0.5 - 0.5 * np.cos(2 * np.pi * t / 2.0)) ** 2
    x += 0.5 * np.sin(2 * np.pi * 82.5 * t) * (0.5 - 0.5 * np.cos(2 * np.pi * t / 2.0)) ** 3
    x += bandpass(noise(n, 240), 60, 260) * 0.25
    return normalize(loop(x), -8, -24)


@sound('LayerDread')
def layer_dread():
    n, t = tt(12.25)                                         # tier 3: close, sour tones that drift against each other
    x = np.zeros(n)
    for f, r, p in ((196, 0.13, 0), (207.6, 0.17, 1), (293, 0.11, 2), (311, 0.19, 3), (98, 0.07, 4)):
        x += np.sin(2 * np.pi * f * t + 2.5 * np.sin(2 * np.pi * r * t + p)) * (0.55 + 0.45 * np.sin(2 * np.pi * r * 1.3 * t + p))
    x = reverb(lowpass(x, 1400), 0.4) + bandpass(noise(n, 241), 300, 900) * 0.15
    return normalize(loop(x), -9, -26)


@sound('LayerSurge')
def layer_surge():
    n, t = tt(6.25)                                          # tier 4: a heart, a rising grind, sparks somewhere
    x = bandpass(noise(n, 242), 700, 3500) * 0.12 * (0.5 - 0.5 * np.cos(2 * np.pi * t / 3.0))
    x += np.tanh(np.sin(2 * np.pi * 55 * t) * 2) * 0.2 * (0.6 + 0.4 * np.sin(2 * np.pi * 4 * t))
    for i in range(9):
        m = int(0.22 * RATE)
        for off, g in ((0.0, 1.0), (0.2, 0.65)):
            put(x, np.sin(sweep(np.linspace(78, 38, m))) * env(m, 0.004, 0.06), i * 0.6667 + off, 1.6 * g)
    return normalize(loop(x), -6, -21)


@sound('TransmitterBoom')
def transmitter_boom():
    n, t = tt(5.0)                                           # the whole building feels it
    x = np.sin(sweep(58 - 26 * np.clip(t / 2.5, 0, 1))) * np.exp(-t / 1.3) * np.clip(t / 0.02, 0, 1) * 1.6
    x += lowpass(noise(n, 243), 160) * np.exp(-t / 1.6) * 1.4
    x += bandpass(noise(n, 244), 120, 700) * np.exp(-t / 0.35) * 0.5
    x += np.sin(sweep(110 * 2 ** (np.clip(t / 1.2, 0, 1) * 1.5))) * np.exp(-((t - 0.8) / 0.5) ** 2) * 0.35
    return normalize(reverb(x, 0.45), -1, -15)


def main():
    args = sys.argv[1:]
    if '--out' in args:
        i = args.index('--out')
        s.OUT = args[i + 1]
        del args[i:i + 2]
    for name, make in SOUNDS.items():
        if not args or name in args:
            s.write(name, make())


if __name__ == '__main__':
    main()
