"""Procedural sounds of the four v0.36 creatures (original, generated here; no third-party samples).

    python tools/audio/synth_v36.py [--out DIR] [Name.wav ...]
"""
import sys

import numpy as np

import synth_sfx as s
from synth_sfx import RATE, bandpass, env, reverb, normalize
from synth_v27 import noise, put, sweep, tt

SOUNDS = {}


def sound(name):
    def add(fn):
        SOUNDS[name + '.wav'] = fn
        return fn
    return add


@sound('CameraCharge')
def camera_charge():
    """A flash filling up: the thin whine climbs until it cannot go higher."""
    n, t = tt(1.45)
    k = np.clip(t / 1.35, 0, 1)
    f = 900 + 5200 * k ** 1.6
    x = np.sin(sweep(f)) * 0.5 + np.sin(sweep(f * 1.503)) * 0.18 + bandpass(noise(n, 331), 2500, 7000) * 0.05
    x *= np.minimum(1, t / 0.08) * (0.35 + 0.65 * k) * (1 + 0.2 * np.sin(2 * np.pi * 38 * t))
    m, u = tt(0.06)
    put(x, bandpass(noise(m, 332), 900, 5000) * env(m, 0.0005, 0.008), 0.0, 1.2)
    return normalize(x * np.clip((1.45 - t) / 0.03, 0, 1), -5, -19)


@sound('CameraFlash')
def camera_flash():
    """Shutter, the pop of the bulb, and the picture pushed out by its little motor."""
    n, t = tt(1.5)
    x = np.zeros(n)
    for at, seed, g in ((0.0, 333, 1.0), (0.075, 334, 0.8)):
        m, u = tt(0.05)
        put(x, bandpass(noise(m, seed), 1200, 7500) * env(m, 0.0004, 0.007) + np.sin(2 * np.pi * 420 * u) * env(m, 0.0005, 0.01), at, g)
    m, u = tt(0.4)
    put(x, bandpass(noise(m, 335), 300, 6000) * env(m, 0.001, 0.06), 0.03, 1.1)
    m, u = tt(0.95)
    motor = np.tanh(2 * np.sin(sweep(150 + 25 * np.minimum(1, u / 0.1)))) * 0.25 + bandpass(noise(m, 336), 900, 3500) * 0.16
    put(x, motor * np.minimum(1, u / 0.03) * np.clip((0.95 - u) / 0.08, 0, 1) * (0.75 + 0.25 * np.sign(np.sin(2 * np.pi * 21 * u))), 0.42, 0.7)
    return normalize(x, -1.5, -16)


def bell(freq, seconds, seed):
    n, t = tt(seconds)
    x = np.zeros(n)
    r = np.random.default_rng(seed)
    for ratio, g, tau in ((0.5, 0.5, 2.6), (1.0, 1.0, 2.0), (1.19, 0.55, 1.5), (1.5, 0.35, 1.1), (2.0, 0.5, 0.9), (2.74, 0.28, 0.5), (3.76, 0.2, 0.3), (5.4, 0.12, 0.15)):
        x += np.sin(2 * np.pi * freq * ratio * (1 + r.uniform(-0.002, 0.002)) * t + r.uniform(0, 6)) * g * np.exp(-t / tau)
    return x * np.minimum(1, t / 0.002) + bandpass(noise(n, seed), 600, 3500) * np.exp(-t / 0.012) * 0.5


@sound('ClockChime')
def clock_chime():
    """Two strokes of a big, slightly flat clock bell."""
    n, t = tt(5.0)
    x = np.zeros(n)
    put(x, bell(196, 5.0, 337), 0.0)
    put(x, bell(155.6, 3.6, 338), 1.35)
    return normalize(reverb(x * np.clip((5.0 - t) / 0.6, 0, 1), 0.35), -2, -16)


@sound('ClockManTick')
def clock_tick():
    n, t = tt(0.16)
    x = (np.sin(2 * np.pi * 620 * t) * np.exp(-t / 0.018) + 0.6 * np.sin(2 * np.pi * 1730 * t) * np.exp(-t / 0.007) + 0.5 * np.sin(2 * np.pi * 180 * t) * np.exp(-t / 0.035))
    x += bandpass(noise(n, 339), 1500, 6000) * np.exp(-t / 0.003) * 0.7
    return normalize(x * np.minimum(1, t / 0.0005), -3, -20)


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
