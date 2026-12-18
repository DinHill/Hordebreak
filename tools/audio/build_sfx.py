"""Hordebreak sound effects: every SFX in the game, synthesised from code.

Nothing here is sampled, recorded or downloaded. Each sound is built from oscillators (square/pulse, triangle, saw,
sine, noise), envelopes, pitch sweeps, simple filters, a bitcrusher and a small feedback-delay reverb, all defined in
this file. The sounds are the project's own work under the project's own licence.

Style: dark retro chiptune with a folk/gothic edge (bells, plucked strings, square-wave arpeggios, filtered noise),
readable at a glance in a busy fight. Frequent sounds (hits, enemy deaths, gem pickups) are short, low-passed and
quieter so that dozens overlapping do not turn into noise.

Output: Assets/_Project/Audio/Sfx/<Name>.wav (44100 Hz, mono, 16-bit PCM) and tools/audio/sfx_manifest.json (name,
duration, peak dBFS, description per sound). Every sound gets a 5 ms fade in and out, DC removal and peak
normalisation to its own target level.

Deterministic: each sound draws its randomness from its own generator seeded with the CRC-32 of its name, so the same
script writes byte-identical files every run. Unity creates the .meta files on import.

    python tools/audio/build_sfx.py              # writes every sound and the manifest
    python tools/audio/build_sfx.py --only Gem_Pickup Boss_Warning

Requires Python 3 with NumPy (and the standard library `wave`).
"""
from __future__ import annotations

import argparse
import json
import math
import wave
import zlib
from pathlib import Path
from typing import Callable

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "_Project" / "Audio" / "Sfx"
MANIFEST = Path(__file__).resolve().parent / "sfx_manifest.json"

SR = 44100
FADE_S = 0.005

# ----------------------------------------------------------------------------------------------------------------------
# Basics
# ----------------------------------------------------------------------------------------------------------------------


def ns(seconds: float) -> int:
    """Seconds to a sample count (at least one sample)."""
    return max(1, int(round(seconds * SR)))


def tvec(n: int) -> np.ndarray:
    """Time in seconds of each of n samples."""
    return np.arange(n, dtype=np.float64) / SR


_SEMITONE = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def hz(name: str) -> float:
    """Note name to frequency: 'A4' -> 440.0. Accepts sharps and flats ('C#5', 'Bb3')."""
    semi = _SEMITONE[name[0].upper()]
    i = 1
    while i < len(name) and name[i] in "#b":
        semi += 1 if name[i] == "#" else -1
        i += 1
    midi = 12 * (int(name[i:]) + 1) + semi
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def farr(value, n: int) -> np.ndarray:
    """A scalar or per-sample array as a float array of length n."""
    return np.array(np.broadcast_to(np.asarray(value, dtype=np.float64), (n,)))


def norm(x: np.ndarray) -> np.ndarray:
    """Scale to a peak of 1."""
    p = float(np.max(np.abs(x))) if len(x) else 0.0
    return x / p if p > 0 else x


def track(seconds: float) -> np.ndarray:
    """An empty buffer to mix into."""
    return np.zeros(ns(seconds))


def add(buf: np.ndarray, sig: np.ndarray, at: float = 0.0, gain: float = 1.0) -> np.ndarray:
    """Mix sig into buf starting at `at` seconds (clipped to the buffer)."""
    i = int(round(at * SR))
    if i >= len(buf):
        return buf
    end = min(len(buf), i + len(sig))
    buf[i:end] += gain * sig[: end - i]
    return buf


def edge(x: np.ndarray, ms: float = 3.0) -> np.ndarray:
    """Taper the last few ms of a note so it can be mixed without a click."""
    m = min(len(x), max(1, int(SR * ms / 1000.0)))
    x = x.copy()
    x[-m:] *= np.linspace(1.0, 0.0, m)
    return x


# ----------------------------------------------------------------------------------------------------------------------
# Oscillators (frequency may be a scalar or a per-sample array, so sweeps and vibrato are free)
# ----------------------------------------------------------------------------------------------------------------------


def phase(freq, n: int, phase0: float = 0.0) -> np.ndarray:
    """Running phase in cycles, integrated from the per-sample frequency."""
    f = farr(freq, n)
    ph = np.cumsum(f) / SR
    return np.concatenate(([0.0], ph[:-1])) + phase0


def sine(freq, n: int, phase0: float = 0.0) -> np.ndarray:
    return np.sin(2.0 * np.pi * phase(freq, n, phase0))


def pulse(freq, n: int, duty: float = 0.5, phase0: float = 0.0) -> np.ndarray:
    """Chip pulse wave; duty 0.5 is a square, 0.25 and 0.125 are the thinner NES-style voices. Offset to zero mean."""
    frac = np.mod(phase(freq, n, phase0), 1.0)
    return np.where(frac < duty, 1.0, -1.0) - (2.0 * duty - 1.0)


def square(freq, n: int, phase0: float = 0.0) -> np.ndarray:
    return pulse(freq, n, 0.5, phase0)


def triangle(freq, n: int, phase0: float = 0.0) -> np.ndarray:
    frac = np.mod(phase(freq, n, phase0), 1.0)
    return 4.0 * np.abs(frac - 0.5) - 1.0


def saw(freq, n: int, phase0: float = 0.0) -> np.ndarray:
    return 2.0 * np.mod(phase(freq, n, phase0), 1.0) - 1.0


def osc(shape: str, freq, n: int, duty: float = 0.5) -> np.ndarray:
    return {
        "sine": lambda: sine(freq, n),
        "pulse": lambda: pulse(freq, n, duty),
        "square": lambda: square(freq, n),
        "triangle": lambda: triangle(freq, n),
        "saw": lambda: saw(freq, n),
    }[shape]()


def noise(n: int, rng: np.random.Generator) -> np.ndarray:
    """White noise in [-1, 1]."""
    return rng.uniform(-1.0, 1.0, n)


def sh_noise(n: int, rate: float, rng: np.random.Generator) -> np.ndarray:
    """Sample-and-hold noise: a new random value `rate` times a second (retro noise channel, pitch jitter)."""
    idx = (tvec(n) * rate).astype(np.int64)
    return rng.uniform(-1.0, 1.0, int(idx[-1]) + 1)[idx]


def impulses(n: int, count: int, rng: np.random.Generator, t0: float = 0.0, t1: float | None = None,
             skew: float = 1.0) -> np.ndarray:
    """`count` single-sample clicks of random sign and size between t0 and t1 (skew > 1 bunches them early)."""
    buf = np.zeros(n)
    t1 = n / SR if t1 is None else t1
    pos = t0 + (t1 - t0) * rng.uniform(0.0, 1.0, count) ** skew
    amp = rng.uniform(0.4, 1.0, count) * rng.choice([-1.0, 1.0], count)
    for p, a in zip(pos, amp):
        i = min(n - 1, int(p * SR))
        buf[i] += a
    return buf


# ----------------------------------------------------------------------------------------------------------------------
# Envelopes and pitch
# ----------------------------------------------------------------------------------------------------------------------


def env_points(n: int, points: list[tuple[float, float]], power: float = 1.0) -> np.ndarray:
    """Piecewise-linear envelope through (time, level) points, optionally curved by a power."""
    e = np.interp(tvec(n), [p[0] for p in points], [p[1] for p in points])
    return e ** power if power != 1.0 else e


def env_exp(n: int, decay: float, attack: float = 0.002) -> np.ndarray:
    """Linear attack then exponential decay with time constant `decay` seconds."""
    t = tvec(n)
    e = np.exp(-t / decay)
    if attack > 0:
        e *= np.clip(t / attack, 0.0, 1.0)
    return e


def env_adsr(n: int, a: float, d: float, s: float, r: float) -> np.ndarray:
    """Attack, decay, sustain level, release (the release ends at the last sample)."""
    total = n / SR
    rel_start = max(a + d, total - r)
    return env_points(n, [(0.0, 0.0), (a, 1.0), (a + d, s), (rel_start, s), (total, 0.0)])


def sweep_exp(f0: float, f1: float, n: int, curve: float = 1.0) -> np.ndarray:
    """Exponential (musical) glide from f0 to f1; curve < 1 moves faster at the start."""
    x = np.linspace(0.0, 1.0, n) ** curve
    return f0 * (f1 / f0) ** x


def sweep_lin(f0: float, f1: float, n: int, curve: float = 1.0) -> np.ndarray:
    x = np.linspace(0.0, 1.0, n) ** curve
    return f0 + (f1 - f0) * x


def vibrato(freq, n: int, depth: float = 0.1, rate: float = 5.5, delay: float = 0.0) -> np.ndarray:
    """Pitch wobble of `depth` semitones, fading in after `delay` seconds."""
    t = tvec(n)
    ramp = np.clip((t - delay) / 0.12, 0.0, 1.0) if delay > 0 else 1.0
    return farr(freq, n) * 2.0 ** (depth * ramp * np.sin(2.0 * np.pi * rate * t) / 12.0)


# ----------------------------------------------------------------------------------------------------------------------
# Filters and effects
# ----------------------------------------------------------------------------------------------------------------------


def lowpass(x: np.ndarray, cutoff) -> np.ndarray:
    """One-pole low-pass (cutoff in Hz, scalar or per-sample)."""
    fc = np.clip(farr(cutoff, len(x)), 1.0, SR * 0.49)
    a = (1.0 - np.exp(-2.0 * np.pi * fc / SR)).tolist()
    out = []
    s = 0.0
    for xi, ai in zip(x.tolist(), a):
        s += ai * (xi - s)
        out.append(s)
    return np.array(out)


def highpass(x: np.ndarray, cutoff) -> np.ndarray:
    """One-pole high-pass: the input minus its low-pass."""
    return x - lowpass(x, cutoff)


def svf(x: np.ndarray, cutoff, q: float = 0.707, mode: str = "bp") -> np.ndarray:
    """Resonant state-variable filter (topology-preserving, stable at any cutoff). mode: lp, bp (unity peak), hp."""
    n = len(x)
    fc = np.clip(farr(cutoff, n), 20.0, SR * 0.45)
    g = np.tan(np.pi * fc / SR)
    k = 1.0 / q
    a1 = 1.0 / (1.0 + g * (g + k))
    a2 = g * a1
    a3 = g * a2
    ic1 = ic2 = 0.0
    bp, lp = [], []
    for v0, A1, A2, A3 in zip(x.tolist(), a1.tolist(), a2.tolist(), a3.tolist()):
        v3 = v0 - ic2
        v1 = A1 * ic1 + A2 * v3
        v2 = ic2 + A2 * ic1 + A3 * v3
        ic1 = 2.0 * v1 - ic1
        ic2 = 2.0 * v2 - ic2
        bp.append(v1)
        lp.append(v2)
    bpa, lpa = np.array(bp), np.array(lp)
    if mode == "lp":
        return lpa
    if mode == "hp":
        return x - k * bpa - lpa
    return k * bpa


def crush(x: np.ndarray, bits: int) -> np.ndarray:
    """Bitcrush: quantise to 2^bits levels relative to the signal's own peak (the retro staircase edge)."""
    p = float(np.max(np.abs(x)))
    if p == 0:
        return x
    steps = 2 ** (bits - 1)
    return np.round(x / p * steps) / steps * p


def decimate(x: np.ndarray, factor: int) -> np.ndarray:
    """Sample-rate reduction by sample-and-hold (aliasing grit of old sound chips)."""
    idx = (np.arange(len(x)) // factor) * factor
    return x[idx]


def _comb(x: np.ndarray, d: int, g: float) -> np.ndarray:
    """Feedback comb y[n] = x[n-d] + g*y[n-d], computed a delay-length block at a time."""
    y = np.zeros_like(x)
    y[d:] = x[:-d]
    for s in range(d, len(y), d):
        e = min(s + d, len(y))
        y[s:e] += g * y[s - d:e - d]
    return y


def _allpass(x: np.ndarray, d: int, g: float) -> np.ndarray:
    """Schroeder all-pass y[n] = -g*x[n] + x[n-d] + g*y[n-d]."""
    y = -g * x
    y[d:] += x[:-d]
    for s in range(d, len(y), d):
        e = min(s + d, len(y))
        y[s:e] += g * y[s - d:e - d]
    return y


def reverb(x: np.ndarray, tail: float, rt60: float = 1.2, mix: float = 0.3, damp: float = 3500.0) -> np.ndarray:
    """Small crypt-like reverb: four feedback combs into two all-passes, darkened, appended with `tail` seconds."""
    pad = np.concatenate([x, np.zeros(ns(tail))])
    wet = np.zeros_like(pad)
    for d in (1116, 1188, 1277, 1356):
        wet += _comb(pad, d, 10.0 ** (-3.0 * d / (rt60 * SR)))
    for d in (556, 441):
        wet = _allpass(wet, d, 0.5)
    wet = lowpass(wet, damp)
    return pad + mix * norm(wet) * float(np.max(np.abs(pad)))


# ----------------------------------------------------------------------------------------------------------------------
# Instruments
# ----------------------------------------------------------------------------------------------------------------------


def tone(shape: str, freq, dur: float, decay: float = 0.12, attack: float = 0.003, duty: float = 0.5,
         vib: float = 0.0, vib_rate: float = 5.5, vib_delay: float = 0.0) -> np.ndarray:
    """One chip note with an exponential decay."""
    n = ns(dur)
    f = vibrato(freq, n, vib, vib_rate, vib_delay) if vib else freq
    return edge(osc(shape, f, n, duty) * env_exp(n, decay, attack))


BELL_PARTIALS = ((1.0, 1.0, 1.0), (2.0, 0.55, 0.6), (3.01, 0.35, 0.4), (4.17, 0.22, 0.28), (5.43, 0.14, 0.18))


def bell(freq: float, dur: float, decay: float = 0.3,
         partials: tuple[tuple[float, float, float], ...] = BELL_PARTIALS, beat: float = 0.0) -> np.ndarray:
    """Struck bell/chime: inharmonic sine partials (ratio, amplitude, relative decay), each with its own decay."""
    n = ns(dur)
    t = tvec(n)
    x = np.zeros(n)
    for ratio, amp, rel in partials:
        f = freq * ratio
        if f >= SR * 0.45:
            continue
        p = sine(f, n)
        if beat:
            p = 0.5 * (p + sine(f + beat * ratio, n))
        x += amp * p * np.exp(-t / (decay * rel))
    x *= np.clip(t / 0.0015, 0.0, 1.0)
    return edge(x)


def pluck(freq: float, dur: float, rng: np.random.Generator, decay: float = 0.996,
          bright: float = 0.6) -> np.ndarray:
    """Karplus-Strong plucked string (lute/harp of the folk side): a noise burst recirculating through a damped delay."""
    n = ns(dur)
    period = max(2, int(round(SR / freq - 0.5)))
    burst = rng.uniform(-1.0, 1.0, period)
    soft = np.convolve(burst, np.ones(4) / 4.0, mode="same")
    y = np.zeros(max(n, period + 1))
    y[:period] = bright * burst + (1.0 - bright) * soft
    for s in range(period, len(y), period):
        e = min(s + period, len(y))
        idx = np.arange(s, e)
        y[s:e] = decay * 0.5 * (y[idx - period] + y[idx - period - 1])
    y = y[:n] - np.mean(y[:n])
    return edge(y * np.clip(tvec(n) / 0.001, 0.0, 1.0))


def strum(buf: np.ndarray, notes: list[str], at: float, rng: np.random.Generator, gain: float = 0.3,
          spacing: float = 0.018, dur: float = 1.2, decay: float = 0.996) -> None:
    """Strum a chord of plucks into buf, low string first."""
    for i, name in enumerate(notes):
        add(buf, pluck(hz(name), dur, rng, decay), at + i * spacing, gain)


def tink(freq: float, dur: float = 0.08, decay: float = 0.03) -> np.ndarray:
    """A small glassy/metal tick: a short bright bell."""
    return bell(freq, dur, decay, ((1.0, 1.0, 1.0), (2.76, 0.4, 0.6), (5.4, 0.18, 0.35)))


def bubble(f0: float, dur: float = 0.03) -> np.ndarray:
    """A bubble pop: a sine gliding up fast."""
    n = ns(dur)
    return edge(sine(sweep_exp(f0, f0 * 2.3, n, 0.7), n) * env_exp(n, dur * 0.4, 0.002))


def thump(f0: float, f1: float, dur: float, decay: float) -> np.ndarray:
    """Low sine body hit falling in pitch."""
    n = ns(dur)
    return edge(sine(sweep_exp(f0, f1, n, 0.5), n) * env_exp(n, decay, 0.001))


# ----------------------------------------------------------------------------------------------------------------------
# Registry and output
# ----------------------------------------------------------------------------------------------------------------------

SOUNDS: list[tuple[str, float, str, Callable[[np.random.Generator], np.ndarray]]] = []
LOOPS: set[str] = set()


def sfx(name: str, peak_db: float, description: str, loop: bool = False):
    """Register a sound: its file name, target peak in dBFS, and a one-line description. A loop (weather ambience)
    gets no fades: its tail is crossfaded into its head instead, so it repeats without a seam."""

    def deco(fn):
        SOUNDS.append((name, peak_db, description, fn))
        if loop:
            LOOPS.add(name)
        return fn

    return deco


def loopify(x: np.ndarray, cross_s: float = 0.5) -> np.ndarray:
    """A seamless loop from a buffer `cross_s` longer than the loop: the extra tail is crossfaded (equal power) into
    the head, so the last sample runs straight on into the first."""
    x = np.asarray(x, dtype=np.float64)
    c = ns(cross_s)
    body = x[:-c].copy()
    t = np.arange(c) / c
    body[:c] = body[:c] * np.sin(0.5 * np.pi * t) + x[-c:] * np.cos(0.5 * np.pi * t)
    return body


def finalize_loop(x: np.ndarray, peak_db: float) -> np.ndarray:
    """A loop's finish: remove the mean and normalise to peak_db, with no fades (they would click at the seam)."""
    x = np.asarray(x, dtype=np.float64)
    x = x - np.mean(x)
    x *= 10.0 ** (peak_db / 20.0) / float(np.max(np.abs(x)))
    return np.clip(np.round(x * 32767.0), -32767, 32767).astype("<i2")


def finalize(x: np.ndarray, peak_db: float) -> np.ndarray:
    """DC-block, 5 ms raised-cosine fades, remove the mean, normalise to peak_db, quantise to int16."""
    x = np.asarray(x, dtype=np.float64)
    r = 1.0 - 2.0 * np.pi * 10.0 / SR  # 10 Hz DC blocker
    out = []
    prev_x = prev_y = 0.0
    for xi in x.tolist():
        prev_y = xi - prev_x + r * prev_y
        prev_x = xi
        out.append(prev_y)
    x = np.array(out)
    nf = min(ns(FADE_S), len(x) // 2)
    w = 0.5 - 0.5 * np.cos(np.pi * np.arange(nf) / (nf - 1))
    window = np.ones(len(x))
    window[:nf] = w
    window[-nf:] = w[::-1]
    x *= window
    x -= np.sum(x) / np.sum(window) * window  # zero mean while keeping the first and last samples at zero
    x *= 10.0 ** (peak_db / 20.0) / float(np.max(np.abs(x)))
    return np.clip(np.round(x * 32767.0), -32767, 32767).astype("<i2")


def write_wav(path: Path, data: np.ndarray) -> None:
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(data.tobytes())


# ----------------------------------------------------------------------------------------------------------------------
# Weapon fire (0.08 to 0.35 s, -3 dBFS: they repeat constantly)
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Fire_ArcBolt", -3.0, "Electric zap: a jittered pulse buzz diving in pitch, with a crackle on the attack.")
def fire_arc_bolt(rng):
    n = ns(0.16)
    f = sweep_exp(1700, 170, n, 0.6) * (1.0 + 0.22 * sh_noise(n, 900, rng))
    buzz = (pulse(f, n, 0.25) + 0.4 * square(f * 0.5, n)) * env_exp(n, 0.055, 0.001)
    crackle = norm(highpass(noise(n, rng), 3000)) * env_exp(n, 0.012, 0.0005)
    x = crush(decimate(norm(buzz) + 0.5 * crackle, 2), 5)
    return lowpass(x, 7000)


@sfx("Fire_NovaRing", -3.0, "Whooshing ring: band-passed noise and a ringing triangle both rising outward.")
def fire_nova_ring(rng):
    n = ns(0.32)
    whoosh = norm(svf(noise(n, rng), sweep_exp(350, 3200, n, 0.8), 1.8))
    fr = vibrato(sweep_exp(260, 780, n, 0.7), n, 0.2, 9.0)
    ring = triangle(fr, n) + 0.3 * sine(fr * 2.01, n)
    env = env_points(n, [(0.0, 0.0), (0.12, 1.0), (0.32, 0.0)], 1.3)
    return lowpass((0.9 * whoosh + 0.5 * ring) * env, 8000)


@sfx("Fire_ShardFan", -3.0, "Icy burst: a fan of six glassy high tinks spilling out over a short frost hiss.")
def fire_shard_fan(rng):
    buf = track(0.24)
    for i, name in enumerate(["E6", "B6", "G#6", "E7", "C#7", "F#7"]):
        f = hz(name) * (1.0 + rng.uniform(-0.004, 0.004))
        add(buf, tink(f, 0.1, 0.03), i * 0.022, 0.8 - 0.08 * i)
    n = len(buf)
    hiss = norm(highpass(noise(n, rng), 5000)) * env_exp(n, 0.04, 0.001)
    return lowpass(buf + 0.25 * hiss, 12000)


@sfx("Fire_Fireball", -3.0, "Fiery whoomph: a low sub thump under a noise roar whose filter rises open.")
def fire_fireball(rng):
    n = ns(0.3)
    roar = norm(svf(noise(n, rng), sweep_exp(180, 2600, n, 0.7), 0.9, "lp"))
    crackle = svf(impulses(n, 10, rng, 0.05, 0.28), 2500, 2.0)
    sub = sine(sweep_exp(55, 140, n), n)
    env = env_points(n, [(0.0, 0.0), (0.03, 1.0), (0.18, 0.7), (0.3, 0.0)])
    return (roar + 0.35 * sub + 0.6 * norm(crackle)) * env


@sfx("Fire_SpiritOrbs", -4.0, "Soft ghostly chime: a breathy A5 sine pair with vibrato and a fifth above, in a crypt reverb.")
def fire_spirit_orbs(rng):
    n = ns(0.2)
    f = vibrato(hz("A5"), n, 0.15, 6.0)
    body = sine(f, n) + 0.6 * sine(f * 1.006, n) + 0.3 * sine(f * 2.0, n) + 0.1 * sine(f * 3.01, n)
    body *= env_exp(n, 0.07, 0.012)
    fifth = tone("sine", hz("E6"), 0.15, 0.05, 0.01)
    breath = norm(svf(noise(n, rng), hz("A6"), 6.0)) * env_exp(n, 0.05, 0.01)
    x = add(body, fifth, 0.03, 0.35) + 0.12 * breath
    return edge(reverb(x, 0.1, rt60=0.7, mix=0.35))


@sfx("Fire_Lightning", -2.0, "Thunder crack: a sharp bright noise snap with crackle, then a low rumbling tail.")
def fire_lightning(rng):
    n = ns(0.35)
    crack = norm(highpass(noise(n, rng), 1800)) * env_exp(n, 0.012, 0.0005)
    crackle = sh_noise(n, 2500, rng) * env_exp(n, 0.03, 0.0005)
    swell = 0.7 + 0.3 * norm(lowpass(noise(n, rng), 12))
    rumble = norm(svf(noise(n, rng), 140, 0.8, "lp")) * swell
    rumble *= env_points(n, [(0.0, 0.0), (0.02, 1.0), (0.1, 0.8), (0.35, 0.0)])
    return crush(crack + 0.5 * crackle + 0.9 * rumble, 6)


@sfx("Fire_HolyAura", -10.0, "Quiet warm shimmer: a soft C major triangle chord pulsing with a gentle tremolo.")
def fire_holy_aura(rng):
    n = ns(0.3)
    x = sum(triangle(hz(nm) * (1.0 + 0.002 * i), n) for i, nm in enumerate(["C5", "E5", "G5", "C6"]))
    shimmer = 1.0 + 0.25 * np.sin(2.0 * np.pi * 14.0 * tvec(n))
    env = env_points(n, [(0.0, 0.0), (0.08, 1.0), (0.3, 0.0)], 1.5)
    return lowpass(x * shimmer * env, 3500)


@sfx("Fire_Scythe", -4.0, "Blade swish: resonant band-passed noise sweeping up then down.")
def fire_scythe(rng):
    n = ns(0.22)
    cut = env_points(n, [(0.0, 700.0), (0.08, 4200.0), (0.22, 1500.0)])
    x = norm(svf(noise(n, rng), cut, 3.5))
    return x * env_points(n, [(0.0, 0.0), (0.06, 1.0), (0.22, 0.0)], 1.5)


@sfx("Fire_Skulls", -4.0, "Ghostly whoosh: breathy noise sweeping up under a hollow wail sliding down, in a crypt reverb.")
def fire_skulls(rng):
    n = ns(0.24)
    whoosh = norm(svf(noise(n, rng), sweep_exp(450, 2600, n, 0.8), 2.5))
    whoosh *= env_points(n, [(0.0, 0.0), (0.05, 1.0), (0.24, 0.0)], 1.5)
    f = vibrato(sweep_exp(hz("E5"), hz("A4"), n), n, 0.5, 11.0)
    wail = (sine(f, n) + 0.35 * sine(f * 1.5, n)) * env_points(n, [(0.0, 0.0), (0.03, 1.0), (0.24, 0.0)], 1.3)
    return edge(reverb(0.8 * whoosh + 0.45 * wail, 0.1, rt60=0.6, mix=0.3))


@sfx("Fire_PoisonCloud", -4.0, "Wet bubbling hiss: a band-passed hiss with a cluster of popping bubbles.")
def fire_poison_cloud(rng):
    buf = track(0.33)
    n = len(buf)
    hiss = norm(svf(noise(n, rng), 1400, 0.9)) * env_points(n, [(0.0, 0.0), (0.04, 0.6), (0.33, 0.0)])
    for _ in range(7):
        add(buf, bubble(rng.uniform(250, 500)), rng.uniform(0.0, 0.26), rng.uniform(0.5, 0.9))
    return lowpass(buf + 0.5 * hiss, 5000)


# ----------------------------------------------------------------------------------------------------------------------
# Hits (0.05 to 0.2 s, about -6 dBFS, low-passed: dozens may overlap)
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Hit_Zap", -6.0, "Electric hit: a tiny crushed pulse buzz falling in pitch.")
def hit_zap(rng):
    n = ns(0.08)
    f = sweep_exp(1100, 320, n) * (1.0 + 0.2 * sh_noise(n, 1200, rng))
    x = pulse(f, n, 0.3) * env_exp(n, 0.022, 0.001)
    return lowpass(crush(x, 5), 6000)


@sfx("Hit_Spark", -6.0, "Spark hit: a bright noise snap and a short high sine blip.")
def hit_spark(rng):
    n = ns(0.06)
    snap = norm(highpass(noise(n, rng), 3000)) * env_exp(n, 0.012, 0.0005)
    blip = sine(sweep_exp(3200, 2400, n), n) * env_exp(n, 0.02, 0.001)
    return lowpass(snap + 0.5 * blip, 9000)


@sfx("Hit_Ice", -6.0, "Ice hit: two glassy tinks and a crisp frost tick.")
def hit_ice(rng):
    buf = track(0.1)
    n = len(buf)
    add(buf, tink(2400, 0.09, 0.025))
    add(buf, tink(3600, 0.08, 0.018), 0.015, 0.5)
    tick = norm(highpass(noise(n, rng), 4000)) * env_exp(n, 0.006, 0.0005)
    return lowpass(buf + 0.3 * tick, 9000)


@sfx("Hit_Fire", -6.0, "Fire hit: a short low-passed noise puff with crackling embers.")
def hit_fire(rng):
    n = ns(0.12)
    puff = norm(lowpass(noise(n, rng), 1800)) * env_points(n, [(0.0, 0.0), (0.01, 1.0), (0.12, 0.0)], 1.5)
    embers = norm(svf(impulses(n, 6, rng, 0.0, 0.1), 2500, 3.0)) * env_exp(n, 0.05)
    return lowpass(puff + 0.5 * embers, 6000)


@sfx("Hit_Orb", -6.0, "Spirit orb hit: a soft round sine drop with a faint puff.")
def hit_orb(rng):
    n = ns(0.1)
    f = sweep_exp(900, 600, n)
    body = (sine(f, n) + 0.3 * sine(f * 2.0, n)) * env_exp(n, 0.03, 0.002)
    puff = norm(lowpass(noise(n, rng), 1500)) * env_exp(n, 0.015, 0.001)
    return body + 0.3 * puff


@sfx("Hit_Skull", -6.0, "Ghostfire puff: a soft noise burst closing down over a hollow bone knock and a fading shimmer.")
def hit_skull(rng):
    n = ns(0.16)
    puff = norm(svf(noise(n, rng), sweep_exp(2400, 400, n, 0.7), 1.2, "lp")) * env_exp(n, 0.04, 0.001)
    shimmer = sine(sweep_exp(1500, 950, n), n) * env_exp(n, 0.05, 0.002)
    x = puff + 0.25 * shimmer
    add(x, tone("triangle", 520.0, 0.06, 0.015, 0.001), 0.0, 0.5)
    return lowpass(x, 7000)


@sfx("Hit_Thunder", -6.0, "Thunder hit: a white crack with crackle over a short low thump.")
def hit_thunder(rng):
    n = ns(0.15)
    crack = norm(highpass(noise(n, rng), 2000)) * env_exp(n, 0.01, 0.0005)
    crackle = sh_noise(n, 1800, rng) * env_exp(n, 0.03, 0.0005)
    return lowpass(crack + 0.4 * crackle + 0.4 * thump(110, 55, 0.15, 0.04), 7000)


@sfx("Hit_Slash", -6.0, "Slash hit: a fast resonant noise swipe falling in pitch.")
def hit_slash(rng):
    n = ns(0.09)
    x = norm(svf(noise(n, rng), sweep_exp(3200, 1100, n), 3.0))
    return lowpass(x * env_points(n, [(0.0, 0.0), (0.012, 1.0), (0.09, 0.0)], 1.5), 8000)


@sfx("Hit_Poison", -6.0, "Poison hit: a wet squelch sweeping down with one bubble pop.")
def hit_poison(rng):
    buf = track(0.12)
    n = len(buf)
    squelch = norm(svf(noise(n, rng), sweep_exp(1400, 300, n), 4.0))
    buf += squelch * env_points(n, [(0.0, 0.0), (0.008, 1.0), (0.12, 0.0)], 1.5)
    add(buf, bubble(400, 0.035), 0.03, 0.7)
    return lowpass(buf, 5000)


@sfx("Hit_Generic", -6.0, "Generic hit: a dull triangle thud with a soft click.")
def hit_generic(rng):
    n = ns(0.07)
    body = triangle(sweep_exp(260, 110, n), n) * env_exp(n, 0.025, 0.001)
    click = norm(lowpass(noise(n, rng), 2500)) * env_exp(n, 0.008, 0.0005)
    return lowpass(body + 0.5 * click, 6000)


# ----------------------------------------------------------------------------------------------------------------------
# Enemies
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Enemy_Death_1", -8.0, "Enemy death, squelchy: a wet band-passed noise drop over a soft body thump.")
def enemy_death_1(rng):
    n = ns(0.2)
    squelch = norm(svf(noise(n, rng), sweep_exp(1600, 220, n, 0.7), 3.5))
    squelch *= env_points(n, [(0.0, 0.0), (0.01, 1.0), (0.2, 0.0)], 1.6)
    return lowpass(squelch + 0.35 * thump(180, 80, 0.2, 0.04), 5000)


@sfx("Enemy_Death_2", -8.0, "Enemy death, bony: a few dry bone clicks tumbling into a dusty puff.")
def enemy_death_2(rng):
    buf = track(0.2)
    n = len(buf)
    for i, at in enumerate([0.0, 0.025, 0.06, 0.1]):
        m = ns(0.02)
        click = triangle(rng.uniform(1500, 2400), m) * env_exp(m, 0.006, 0.0005)
        tick = norm(svf(noise(m, rng), 2800, 2.0)) * env_exp(m, 0.004, 0.0005)
        add(buf, edge(click + 0.5 * tick), at, 1.0 - 0.18 * i)
    puff = norm(lowpass(noise(n, rng), 1200)) * env_points(n, [(0.0, 0.0), (0.02, 1.0), (0.2, 0.0)], 2.0)
    return lowpass(buf + 0.6 * puff, 5000)


@sfx("Enemy_Death_3", -8.0, "Enemy death, poof: a closing noise puff with a crushed thin-pulse drop.")
def enemy_death_3(rng):
    n = ns(0.22)
    puff = norm(svf(noise(n, rng), sweep_exp(2500, 300, n, 0.6), 0.8, "lp"))
    puff *= env_points(n, [(0.0, 0.0), (0.008, 1.0), (0.22, 0.0)], 1.8)
    drop = pulse(sweep_exp(280, 90, n), n, 0.125) * env_exp(n, 0.05, 0.001)
    return lowpass(crush(puff + 0.5 * drop, 5), 5000)


@sfx("Enemy_EliteDeath", -3.0, "Elite death: a heavy bitcrushed crunch and falling square, crowned by a bell chime.")
def enemy_elite_death(rng):
    buf = track(0.45)
    n = len(buf)
    crunch = norm(svf(noise(n, rng), sweep_exp(4000, 400, n, 0.6), 0.8, "lp")) * env_exp(n, 0.08, 0.001)
    drop = square(sweep_exp(160, 45, n, 0.7), n) * env_exp(n, 0.12, 0.001)
    buf += crush(crunch + 0.6 * lowpass(drop, 1500), 4)
    add(buf, bell(hz("E6"), 0.37, 0.35), 0.08, 0.8)
    return reverb(buf, 0.15, rt60=0.8, mix=0.25)


@sfx("Enemy_Shot", -7.0, "Monster spit: a wet noise flick with a low pulse 'ptoo'.")
def enemy_shot(rng):
    n = ns(0.14)
    spit = norm(svf(noise(n, rng), sweep_exp(900, 2600, n, 0.5), 2.0)) * env_exp(n, 0.03, 0.002)
    ptoo = pulse(sweep_exp(160, 90, n), n, 0.25) * env_exp(n, 0.02, 0.001)
    return lowpass(spit + 0.6 * ptoo, 6000)


@sfx("Enemy_Split", -4.0, "Splitting splat: a wet splat, then two blips diverging, one up and one down.")
def enemy_split(rng):
    buf = track(0.26)
    m = ns(0.12)
    splat = norm(lowpass(noise(m, rng), 1800)) * env_exp(m, 0.04, 0.001)
    add(buf, edge(splat + 0.7 * thump(140, 60, 0.12, 0.04)))
    k = ns(0.18)
    up = triangle(sweep_exp(500, 900, k), k) + 0.3 * pulse(sweep_exp(500, 900, k), k, 0.25)
    down = triangle(sweep_exp(500, 280, k), k) + 0.3 * pulse(sweep_exp(500, 280, k), k, 0.25)
    add(buf, edge((up + down) * env_exp(k, 0.05, 0.003)), 0.06, 0.5)
    return lowpass(buf, 5000)


@sfx("Enemy_Spawn_Elite", -2.0, "Elite arrives: an ominous detuned saw growl rising from the depths, filter opening.")
def enemy_spawn_elite(rng):
    n = ns(1.0)
    f = sweep_exp(48, 82, n, 0.8)
    body = saw(f, n) + saw(f * 1.007, n) + 0.6 * pulse(f * 1.5, n, 0.3) + 0.5 * saw(f * 0.5, n)
    body = norm(svf(body, sweep_exp(180, 1400, n), 2.0, "lp"))
    growl = 0.6 + 0.4 * norm(lowpass(sh_noise(n, 40, rng), 60))
    breath = norm(svf(noise(n, rng), sweep_exp(300, 2000, n), 3.0))
    env = env_points(n, [(0.0, 0.0), (0.35, 0.7), (0.85, 1.0), (1.0, 0.0)])
    return (body * growl + 0.15 * breath) * env


# ----------------------------------------------------------------------------------------------------------------------
# Player
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Player_Hurt", -2.0, "Player hurt: a punchy grunt-like square hit sliding down, with a click.")
def player_hurt(rng):
    n = ns(0.22)
    f = sweep_exp(520, 150, n, 0.7)
    grunt = (pulse(f, n, 0.25) + 0.5 * square(f * 0.5, n)) * (1.0 + 0.3 * np.sin(2.0 * np.pi * 45.0 * tvec(n)))
    grunt *= env_exp(n, 0.07, 0.002)
    click = norm(lowpass(noise(n, rng), 3000)) * env_exp(n, 0.01, 0.0005)
    return lowpass(crush(norm(grunt) + 0.4 * click, 5), 5000)


@sfx("Player_Death", -1.0, "Player death: a tragic descending D minor square arpeggio ending in a low thud and reverb.")
def player_death(rng):
    buf = track(1.1)
    for i, name in enumerate(["A4", "F4", "D4", "A3"]):
        add(buf, lowpass(tone("square", hz(name), 0.4, 0.14, 0.004, vib=0.12, vib_delay=0.1), 2500), i * 0.16, 0.6)
        add(buf, tone("triangle", hz(name) / 2.0, 0.4, 0.18, 0.004), i * 0.16, 0.4)
    m = ns(0.38)
    dust = norm(lowpass(noise(m, rng), 400)) * env_exp(m, 0.08, 0.002)
    add(buf, edge(thump(90, 35, 0.38, 0.15) + 0.5 * dust), 0.72, 1.0)
    return reverb(buf, 0.4, rt60=1.5, mix=0.3)


# ----------------------------------------------------------------------------------------------------------------------
# Pickups
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Gem_Pickup", -10.0, "Gem pickup: a tiny clean E6 blip (pitch-shifted up by the game during streaks).")
def gem_pickup(rng):
    n = ns(0.06)
    f = hz("E6")
    return (sine(f, n) + 0.18 * sine(2.0 * f, n)) * env_exp(n, 0.025, 0.002)


@sfx("Gem_Big", -6.0, "Big gem pickup: a brighter two-note blip, B5 then E6.")
def gem_big(rng):
    buf = track(0.14)
    for at, name, dur in [(0.0, "B5", 0.05), (0.045, "E6", 0.095)]:
        n = ns(dur)
        f = hz(name)
        note = (sine(f, n) + 0.35 * lowpass(pulse(f, n, 0.25), 5000)) * env_exp(n, 0.04, 0.002)
        add(buf, edge(note), at)
    return buf


@sfx("Gold_Pickup", -5.0, "Coin clink: two quick metallic strikes, the second higher.")
def gold_pickup(rng):
    buf = track(0.2)
    metal = ((1.0, 1.0, 1.0), (2.41, 0.6, 0.6), (3.93, 0.35, 0.4), (5.2, 0.2, 0.25))
    add(buf, bell(1760, 0.15, 0.05, metal))
    add(buf, bell(2350, 0.155, 0.05, metal), 0.045, 0.8)
    return lowpass(buf, 10000)


@sfx("Heal_Pickup", -4.0, "Heal pickup: a soft warm triangle tone rising an octave with a fifth above.")
def heal_pickup(rng):
    n = ns(0.45)
    f = vibrato(sweep_exp(330, 660, n, 0.6), n, 0.1, 6.0)
    x = triangle(f, n) + 0.5 * sine(f * 1.5, n)
    env = env_points(n, [(0.0, 0.0), (0.05, 1.0), (0.3, 0.7), (0.45, 0.0)])
    return lowpass(x * env, 3000)


# ----------------------------------------------------------------------------------------------------------------------
# Progression
# ----------------------------------------------------------------------------------------------------------------------


@sfx("LevelUp", -1.0, "Level up: a bright rising C major pulse arpeggio resolving to a shimmering chord.")
def level_up(rng):
    buf = track(0.6)
    for i, name in enumerate(["C5", "E5", "G5", "C6", "E6", "G6"]):
        add(buf, tone("pulse", hz(name), 0.12, 0.05, 0.002, duty=0.25), i * 0.055, 0.5)
    for name in ["C6", "E6", "G6"]:
        add(buf, tone("triangle", hz(name), 0.27, 0.12, 0.005, vib=0.15, vib_rate=7.0), 0.33, 0.35)
        add(buf, tone("pulse", hz(name), 0.27, 0.08, 0.005, duty=0.125), 0.33, 0.12)
    add(buf, bell(hz("C7"), 0.27, 0.15), 0.33, 0.25)
    return reverb(lowpass(buf, 9000), 0.2, rt60=0.9, mix=0.25)


@sfx("Card_Pick", -3.0, "Card picked: a confirming G5 to C6 pulse pair over a plucked string.")
def card_pick(rng):
    buf = track(0.25)
    add(buf, tone("pulse", hz("G5"), 0.07, 0.04, 0.002, duty=0.25), 0.0, 0.6)
    add(buf, tone("pulse", hz("C6"), 0.19, 0.07, 0.002, duty=0.25), 0.06, 0.6)
    add(buf, pluck(hz("C5"), 0.19, rng, 0.994), 0.06, 0.5)
    return lowpass(buf, 8000)


@sfx("Chest_Drop", -1.0, "Chest drop: a heavy wooden thud with resonant planks, then a scatter of coin jingle.")
def chest_drop(rng):
    buf = track(0.55)
    n = ns(0.3)
    t = tvec(n)
    wood = sum(a * sine(f, n) * np.exp(-t / d) for f, a, d in [(190, 1.0, 0.06), (420, 0.6, 0.04), (690, 0.35, 0.03)])
    knock = norm(lowpass(noise(n, rng), 600)) * env_exp(n, 0.02, 0.0005)
    add(buf, edge(thump(110, 45, 0.3, 0.08) + 0.7 * wood + 0.5 * knock))
    coins = [2093.0, 2349.3, 2637.0, 3136.0]
    for _ in range(6):
        f = coins[int(rng.integers(0, len(coins)))] * (1.0 + rng.uniform(-0.01, 0.01))
        add(buf, tink(f, 0.08, 0.04), rng.uniform(0.06, 0.35), 0.22)
    return reverb(buf, 0.15, rt60=0.7, mix=0.2)


@sfx("Chest_Open", -1.0, "Chest open: a stick-slip wooden hinge creak, then a sparkling rising arpeggio.")
def chest_open(rng):
    buf = track(1.0)
    m = ns(0.55)
    clicks = np.zeros(m)
    t = 0.0
    while t < 0.5:
        f = np.interp(t, [0.0, 0.25, 0.5], [120.0, 95.0, 70.0])
        clicks[int(t * SR)] = rng.uniform(0.5, 1.0)
        t += (1.0 / f) * (1.0 + rng.uniform(-0.25, 0.25))
    creak = svf(clicks, 650, 5.0) + 0.6 * svf(clicks, 1400, 6.0)
    creak = norm(creak) * env_points(m, [(0.0, 0.0), (0.05, 1.0), (0.4, 0.8), (0.55, 0.0)])
    add(buf, lowpass(creak, 3000), 0.0, 0.8)
    for i, name in enumerate(["C6", "E6", "G6", "C7", "E7", "G7"]):
        add(buf, tink(hz(name), 0.25, 0.08), 0.45 + i * 0.06, 0.45)
    k = ns(0.55)
    sparkle = norm(highpass(noise(k, rng), 6000)) * env_points(k, [(0.0, 0.0), (0.35, 1.0), (0.55, 0.0)], 2.0)
    add(buf, sparkle, 0.45, 0.15)
    return reverb(buf, 0.2, rt60=1.1, mix=0.3)


@sfx("Chest_Item", -2.0, "Item reveal: a quick upward glint into a single bright bell sparkle.")
def chest_item(rng):
    buf = track(0.35)
    m = ns(0.06)
    add(buf, edge(sine(sweep_exp(2000, 4000, m), m) * env_points(m, [(0.0, 0.0), (0.02, 1.0), (0.06, 0.0)])), 0.0, 0.4)
    add(buf, bell(hz("E6"), 0.3, 0.2), 0.04, 0.8)
    add(buf, bell(hz("B6"), 0.26, 0.15), 0.08, 0.4)
    return reverb(buf, 0.15, rt60=1.0, mix=0.3)


@sfx("Evolution", -1.0, "Weapon evolution: a detuned saw and noise riser swelling into a big C major chord with a bell.")
def evolution(rng):
    buf = track(1.6)
    n = ns(1.2)
    f = sweep_exp(hz("C3"), hz("C4"), n, 1.4)
    stack = sum(saw(f * r * (1.0 + d), n) for r in (1.0, 1.5, 2.0) for d in (-0.006, 0.0, 0.006))
    stack = norm(svf(stack, sweep_exp(300, 5000, n, 1.5), 1.5, "lp"))
    riser = norm(svf(noise(n, rng), sweep_exp(500, 8000, n, 1.2), 1.5))
    env = env_points(n, [(0.0, 0.0), (1.1, 1.0), (1.2, 0.6)], 1.6)
    add(buf, (0.7 * stack + 0.35 * riser) * env)
    for name in ["C4", "E4", "G4", "C5", "E5"]:
        add(buf, lowpass(tone("pulse", hz(name), 0.4, 0.5, 0.003, duty=0.25, vib=0.1, vib_delay=0.15), 4000), 1.2, 0.22)
        add(buf, tone("triangle", hz(name), 0.4, 0.6, 0.003), 1.2, 0.2)
    add(buf, bell(hz("C6"), 0.4, 0.5), 1.2, 0.4)
    add(buf, thump(65, 40, 0.4, 0.2), 1.2, 0.6)
    out = reverb(buf, 0.4, rt60=1.6, mix=0.3)
    return out * env_points(len(out), [(0.0, 1.0), (1.75, 1.0), (2.0, 0.0)])


# ----------------------------------------------------------------------------------------------------------------------
# Boss
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Boss_Warning", -1.0, "Boss warning: a deep church bell toll on G2 with beating, long-decaying inharmonic partials.")
def boss_warning(rng):
    # Partials after the classic bell tuning (hum, prime, minor-third tierce, quint, nominal, upper partials),
    # slightly stretched; low partials ring longest.
    partials = (
        (0.5, 0.55, 2.6), (1.0, 0.8, 2.0), (1.19, 0.55, 1.4), (1.5, 0.35, 1.0), (2.0, 0.7, 1.1),
        (2.51, 0.3, 0.6), (2.66, 0.28, 0.55), (3.01, 0.25, 0.45), (4.1, 0.18, 0.3), (5.4, 0.12, 0.2),
        (6.8, 0.08, 0.12),
    )
    n = ns(3.0)
    toll = bell(hz("G2"), 3.0, 1.0, partials, beat=0.35)
    strike = norm(lowpass(noise(n, rng), 2500)) * env_exp(n, 0.01, 0.0005)
    clang = bell(hz("G2") * 8.0, 3.0, 0.08, ((1.0, 1.0, 1.0), (1.33, 0.6, 0.8), (1.71, 0.4, 0.6)))
    x = toll + 0.25 * strike + 0.15 * clang
    return x * env_points(n, [(0.0, 1.0), (2.4, 1.0), (3.0, 0.0)], 1.5)


@sfx("Boss_Arrive", -1.0, "Boss arrives: a deep impact, then a growling detuned saw roar over a ground rumble.")
def boss_arrive(rng):
    buf = track(1.5)
    n = len(buf)
    m = ns(0.6)
    crunch = crush(norm(lowpass(noise(m, rng), 500)) * env_exp(m, 0.06, 0.0005), 4)
    add(buf, edge(thump(75, 30, 0.6, 0.25) + 0.5 * crunch))
    k = ns(1.45)
    f = vibrato(sweep_exp(52, 46, k), k, 0.6, 7.0) * (1.0 + 0.03 * lowpass(sh_noise(k, 30, rng), 40))
    roar = saw(f, k) + saw(f * 1.01, k) + 0.6 * pulse(f * 2.0, k, 0.3)
    roar = svf(roar, env_points(k, [(0.0, 500.0), (0.3, 900.0), (1.45, 300.0)]), 2.5, "lp")
    growl = 0.55 + 0.45 * norm(lowpass(sh_noise(k, 35, rng), 50))
    roar = norm(roar) * growl * env_points(k, [(0.0, 0.0), (0.1, 1.0), (0.85, 0.7), (1.45, 0.0)])
    add(buf, roar, 0.05, 0.8)
    rumble = norm(svf(noise(n, rng), 90, 0.8, "lp")) * env_points(n, [(0.0, 0.0), (0.05, 1.0), (1.5, 0.0)], 1.5)
    out = buf + 0.5 * rumble
    return reverb(out[: ns(1.3)], 0.2, rt60=1.2, mix=0.2) * env_points(ns(1.3) + ns(0.2), [(0.0, 1.0), (1.2, 1.0), (1.5, 0.0)])


@sfx("Boss_Death", -1.0, "Boss death: a chain of collapsing crushed explosions under a long falling square tone.")
def boss_death(rng):
    buf = track(1.7)
    for at, gain in [(0.0, 1.0), (0.12, 0.8), (0.3, 0.75), (0.5, 0.6), (0.75, 0.45)]:
        m = ns(0.8)
        blast = norm(svf(noise(m, rng), sweep_exp(4000, 200, m, 0.5), 0.8, "lp")) * env_exp(m, 0.15, 0.001)
        add(buf, edge(crush(blast + 0.8 * thump(80, 30, 0.8, 0.2), 6)), at, gain)
    k = ns(1.6)
    f = vibrato(sweep_exp(700, 50, k, 0.9), k, 0.4, 7.0)
    fall = lowpass(square(f, k), 3000) * env_points(k, [(0.0, 0.0), (0.05, 0.6), (1.2, 0.4), (1.6, 0.0)])
    add(buf, fall, 0.05, 0.5)
    return reverb(buf, 0.3, rt60=1.5, mix=0.3)


@sfx("Boss_Telegraph", -3.0, "Boss telegraph: a rising square warning whine with a fast tremolo.")
def boss_telegraph(rng):
    n = ns(0.5)
    f = sweep_exp(280, 1300, n)
    x = square(f, n) + 0.5 * triangle(f * 0.5, n)
    x *= 0.6 + 0.4 * np.sin(2.0 * np.pi * 14.0 * tvec(n))
    env = env_points(n, [(0.0, 0.0), (0.03, 0.7), (0.42, 1.0), (0.5, 0.0)])
    return lowpass(x * env, 4000)


@sfx("Boss_Slam", -1.0, "Boss slam: a heavy sub impact with a crushed crunch, rumble and falling debris.")
def boss_slam(rng):
    n = ns(0.6)
    crunch = crush(norm(lowpass(noise(n, rng), 3000)) * env_exp(n, 0.03, 0.0005), 4)
    rumble = norm(svf(noise(n, rng), 120, 0.8, "lp")) * env_points(n, [(0.0, 0.0), (0.02, 1.0), (0.6, 0.0)], 2.0)
    debris = norm(svf(impulses(n, 10, rng, 0.05, 0.3, 1.5), 1800, 3.0)) * env_exp(n, 0.15)
    return thump(70, 32, 0.6, 0.14) + 0.6 * crunch + 0.8 * rumble + 0.3 * debris


@sfx("Boss_Charge", -2.0, "Boss charge: a fast band-passed whoosh dash over a rising low saw.")
def boss_charge(rng):
    n = ns(0.45)
    cut = env_points(n, [(0.0, 300.0), (0.2, 2600.0), (0.45, 700.0)])
    whoosh = norm(svf(noise(n, rng), cut, 1.6))
    low = lowpass(saw(sweep_exp(60, 120, n), n), 400)
    return (whoosh + 0.4 * norm(low)) * env_points(n, [(0.0, 0.0), (0.15, 1.0), (0.45, 0.0)], 1.3)


@sfx("Boss_Summon", -2.0, "Boss summon: an eerie rising choir-like pad of detuned squares through vowel formants.")
def boss_summon(rng):
    n = ns(1.0)
    glide = sweep_exp(1.0, 2.0 ** (3.0 / 12.0), n, 1.5)
    pad = np.zeros(n)
    for name in ["A3", "C4", "E4"]:
        for cents in (-9.0, 0.0, 8.0):
            f = vibrato(hz(name) * 2.0 ** (cents / 1200.0) * glide, n, 0.12, 5.2, 0.2)
            pad += square(f, n)
    voiced = svf(pad, 700, 4.0) + 0.8 * svf(pad, 1150, 5.0) + 0.3 * svf(pad, 2600, 6.0) + 0.4 * lowpass(pad, 500)
    breath = norm(svf(noise(n, rng), 900, 3.0))
    env = env_points(n, [(0.0, 0.0), (0.35, 0.8), (0.8, 1.0), (1.0, 0.0)])
    return (norm(voiced) + 0.08 * breath) * env


@sfx("Boss_Shot", -3.0, "Boss shot: a deep falling sine orb launch with a sub pulse and a short whoosh.")
def boss_shot(rng):
    n = ns(0.35)
    orb = sine(sweep_exp(200, 80, n, 0.6), n) * env_exp(n, 0.1, 0.002)
    sub = lowpass(pulse(sweep_exp(100, 50, n, 0.6), n, 0.5), 800) * env_exp(n, 0.08, 0.002)
    whoosh = norm(svf(noise(n, rng), sweep_exp(600, 1800, n), 2.0)) * env_exp(n, 0.05, 0.003)
    return orb + 0.5 * norm(sub) * env_exp(n, 0.1) + 0.3 * whoosh


# ----------------------------------------------------------------------------------------------------------------------
# Break the horde (0.0.6): the meter filling, the press that is refused, and the burst
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Break_Ready", -4.0, "Break meter full: a quick rising square arpeggio up to a ringing bell, bright but short.")
def break_ready(rng):
    buf = track(0.7)
    for i, name in enumerate(["A4", "C5", "E5", "A5", "C6"]):
        add(buf, tone("pulse", hz(name), 0.1, 0.05, 0.002, duty=0.25), i * 0.045, 0.45)
    add(buf, bell(hz("E6"), 0.45, 0.25), 0.22, 0.5)
    add(buf, tone("triangle", hz("A5"), 0.45, 0.2, 0.005, vib=0.2, vib_rate=6.5), 0.22, 0.3)
    return reverb(lowpass(buf, 9000), 0.15, rt60=0.8, mix=0.2)


@sfx("Break_NotReady", -14.0, "Break pressed too early: a dull, quiet low double tick.")
def break_not_ready(rng):
    buf = track(0.14)
    add(buf, tone("square", hz("E3"), 0.05, 0.02, 0.001), 0.0, 0.6)
    add(buf, tone("square", hz("C3"), 0.06, 0.025, 0.001), 0.06, 0.5)
    return lowpass(buf, 1800)


@sfx("Break_Burst", -1.0, "Break the horde: a huge sub drop and crushed blast, a bright rising shock ring and a long airy tail.")
def break_burst(rng):
    buf = track(1.6)
    n = ns(1.2)
    blast = norm(svf(noise(n, rng), sweep_exp(6000, 150, n, 0.4), 0.9, "lp")) * env_exp(n, 0.22, 0.001)
    add(buf, crush(blast, 6), 0.0, 0.8)
    add(buf, thump(110, 28, 1.0, 0.3), 0.0, 1.0)
    m = ns(0.5)
    ring = square(sweep_exp(300, 2400, m, 0.6), m) * env_points(m, [(0.0, 0.0), (0.02, 0.8), (0.5, 0.0)], 1.5)
    add(buf, lowpass(ring, 5000), 0.02, 0.3)
    add(buf, bell(hz("A5"), 1.0, 0.5), 0.05, 0.35)
    k = ns(1.4)
    air = norm(svf(noise(k, rng), sweep_exp(2500, 400, k), 1.2, "bp")) * env_points(k, [(0.0, 0.0), (0.1, 0.5), (1.4, 0.0)], 1.5)
    add(buf, air, 0.1, 0.35)
    return reverb(buf, 0.4, rt60=1.6, mix=0.3)


# ----------------------------------------------------------------------------------------------------------------------
# Hazards
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Hazard_Burn", -8.0, "Burning ground: a short high sizzle with crackle.")
def hazard_burn(rng):
    n = ns(0.15)
    sizzle = norm(svf(noise(n, rng), 5000, 1.2))
    crackle = norm(highpass(impulses(n, 12, rng), 3000))
    x = (sizzle + 0.6 * crackle) * env_points(n, [(0.0, 0.0), (0.01, 1.0), (0.15, 0.0)], 1.3)
    return lowpass(x, 9000)


@sfx("Hazard_BoneFall_Warn", -5.0, "Falling-bones warning: a whistle falling in pitch over a rattling clatter.")
def hazard_bonefall_warn(rng):
    n = ns(0.6)
    f = sweep_exp(1900, 550, n, 1.2)
    whistle = sine(f, n) + 0.2 * triangle(f, n)
    air = norm(svf(noise(n, rng), f, 8.0))
    rattle = np.zeros(n)
    t = 0.0
    while t < 0.56:
        m = ns(0.015)
        tick = norm(svf(noise(m, rng), 2500, 2.0)) * env_exp(m, 0.003, 0.0003)
        add(rattle, edge(tick), t, rng.uniform(0.5, 1.0))
        t += (1.0 / 22.0) * (1.0 + rng.uniform(-0.3, 0.3))
    rattle *= env_points(n, [(0.0, 0.3), (0.6, 1.0)])
    env = env_points(n, [(0.0, 0.0), (0.05, 0.8), (0.5, 1.0), (0.6, 0.0)])
    return (whistle + 0.3 * air + 0.5 * rattle) * env


@sfx("Hazard_BoneFall", -2.0, "Bones crash: a thud and a tumbling clatter of dry bone ticks.")
def hazard_bonefall(rng):
    buf = track(0.4)
    add(buf, thump(130, 60, 0.3, 0.04), 0.0, 0.45)
    for _ in range(14):
        m = ns(0.02)
        bone = triangle(rng.uniform(1200, 2600), m) * env_exp(m, 0.004, 0.0003)
        tick = norm(svf(noise(m, rng), rng.uniform(1800, 3500), 2.5)) * env_exp(m, 0.004, 0.0003)
        add(buf, edge(bone + 0.6 * tick), 0.3 * rng.uniform(0.0, 1.0) ** 1.8, rng.uniform(0.3, 0.8))
    return lowpass(crush(buf, 6), 7000)


@sfx("Hazard_Splash", -4.0, "Small splash: a falling band-passed noise splash with bubbles and a droplet.")
def hazard_splash(rng):
    buf = track(0.3)
    n = len(buf)
    buf += norm(svf(noise(n, rng), sweep_exp(3500, 900, n, 0.6), 1.2)) * env_exp(n, 0.07, 0.003)
    for at in [0.06, 0.11, 0.17]:
        add(buf, bubble(rng.uniform(600, 900), 0.03), at, 0.4)
    m = ns(0.05)
    add(buf, edge(sine(sweep_exp(1200, 2400, m), m) * env_exp(m, 0.015, 0.002)), 0.2, 0.35)
    return lowpass(buf, 8000)


# ----------------------------------------------------------------------------------------------------------------------
# UI
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Ui_Hover", -14.0, "UI hover: a tiny quiet tick.")
def ui_hover(rng):
    n = ns(0.03)
    return (sine(2400, n) + 0.3 * triangle(1200, n)) * env_exp(n, 0.006, 0.001)


@sfx("Ui_Click", -6.0, "UI click: a clicky two-step pulse blip.")
def ui_click(rng):
    n = ns(0.06)
    f = np.where(tvec(n) < 0.02, 1400.0, 1000.0)
    return lowpass(pulse(f, n, 0.25) * env_exp(n, 0.025, 0.001), 7000)


@sfx("Ui_Confirm", -4.0, "UI confirm: a positive rising fourth, E5 to A5.")
def ui_confirm(rng):
    buf = track(0.22)
    for at, name, dur in [(0.0, "E5", 0.07), (0.07, "A5", 0.15)]:
        f = hz(name)
        add(buf, tone("pulse", f, dur, 0.08, 0.002, duty=0.25), at, 0.6)
        add(buf, tone("triangle", f, dur, 0.08, 0.002), at, 0.6)
    return lowpass(buf, 7000)


@sfx("Ui_Back", -5.0, "UI back: a darker descending two-note, A4 to E4.")
def ui_back(rng):
    buf = track(0.22)
    for at, name, dur in [(0.0, "A4", 0.07), (0.07, "E4", 0.15)]:
        f = hz(name)
        add(buf, tone("triangle", f, dur, 0.08, 0.002), at, 0.7)
        add(buf, tone("square", f, dur, 0.06, 0.002), at, 0.3)
    return lowpass(buf, 2000)


@sfx("Ui_Pause", -5.0, "UI pause: a soft muffled A minor seventh chord.")
def ui_pause(rng):
    n = ns(0.45)
    x = sum(triangle(hz(nm), n) + 0.3 * square(hz(nm), n) for nm in ["A3", "C4", "E4", "G4"])
    env = env_points(n, [(0.0, 0.0), (0.02, 1.0), (0.45, 0.0)], 2.0)
    return lowpass(lowpass(x * env, 900), 900)


# ----------------------------------------------------------------------------------------------------------------------
# Run flow
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Run_Win", -1.0, "Victory: a short triumphant D major folk-chiptune fanfare with strummed plucks and a bell.")
def run_win(rng):
    buf = track(2.1)
    lead = [(0.0, "D5", 0.1), (0.11, "D5", 0.1), (0.22, "D5", 0.1), (0.33, "A5", 0.3),
            (0.66, "F#5", 0.12), (0.79, "A5", 0.12), (0.92, "D6", 0.9)]
    for at, name, dur in lead:
        held = dur > 0.5
        note = tone("pulse", hz(name), dur, 0.6 if held else 0.12, 0.004, duty=0.5,
                    vib=0.18 if held else 0.0, vib_rate=6.0, vib_delay=0.15)
        add(buf, lowpass(note, 4500), at, 0.45)
    for name in ["A5", "F#5"]:
        add(buf, tone("pulse", hz(name), 0.9, 0.6, 0.004, duty=0.25, vib=0.12, vib_delay=0.2), 0.92, 0.18)
    strum(buf, ["D4", "A4", "D5"], 0.0, rng, 0.35)
    strum(buf, ["A3", "E4", "A4", "C#5"], 0.33, rng, 0.3)
    strum(buf, ["D4", "F#4", "A4", "D5"], 0.92, rng, 0.35, dur=1.15)
    for at, name, dur in [(0.0, "D3", 0.33), (0.33, "A2", 0.59), (0.92, "D3", 1.0)]:
        add(buf, tone("triangle", hz(name), dur, 0.5, 0.005), at, 0.5)
    add(buf, bell(hz("D7"), 1.0, 0.35), 0.92, 0.18)
    return reverb(buf, 0.4, rt60=1.4, mix=0.25)


@sfx("Run_Lose", -1.0, "Defeat: a sombre descending A minor phrase over plucked chords, a drone and a low bell.")
def run_lose(rng):
    buf = track(2.1)
    for at, name, dur in [(0.0, "E5", 0.32), (0.32, "D5", 0.32), (0.64, "C5", 0.32), (0.96, "B4", 0.32),
                          (1.28, "A4", 0.82)]:
        held = dur > 0.5
        f = hz(name)
        add(buf, tone("triangle", f, dur, 0.5 if held else 0.25, 0.01, vib=0.15, vib_delay=0.12), at, 0.55)
        add(buf, lowpass(tone("square", f, dur, 0.4 if held else 0.2, 0.01), 1800), at, 0.18)
    strum(buf, ["A2", "E3", "A3", "C4"], 0.0, rng, 0.3, 0.03, 0.7, 0.994)
    strum(buf, ["F2", "C3", "F3", "A3"], 0.64, rng, 0.3, 0.03, 0.4, 0.994)
    strum(buf, ["E2", "B2", "E3", "G#3"], 0.96, rng, 0.3, 0.03, 0.4, 0.994)
    strum(buf, ["A2", "E3", "A3", "C4"], 1.28, rng, 0.3, 0.04, 0.8, 0.994)
    n = len(buf)
    drone = triangle(hz("A2"), n) * env_points(n, [(0.0, 0.0), (0.2, 1.0), (1.6, 0.8), (2.1, 0.0)])
    buf += 0.2 * drone
    add(buf, bell(hz("A3"), 0.82, 0.5), 1.28, 0.3)
    out = reverb(buf, 0.4, rt60=1.8, mix=0.3)
    return out * env_points(len(out), [(0.0, 1.0), (2.2, 1.0), (2.5, 0.0)])


@sfx("Gate_Enter", -1.0, "Portal enter: a swirling band-passed whoosh rising and falling, with a bright chime.")
def gate_enter(rng):
    buf = track(0.8)
    n = len(buf)
    t = tvec(n)
    cut = env_points(n, [(0.0, 250.0), (0.45, 3500.0), (0.8, 600.0)])
    swirl_rate = np.interp(t, [0.0, 0.8], [6.0, 20.0])
    swirl = 0.6 + 0.4 * np.sin(2.0 * np.pi * np.cumsum(swirl_rate) / SR)
    whoosh = norm(svf(noise(n, rng), cut, 2.5)) * swirl
    hum = sine(sweep_exp(200, 800, n), n)
    env = env_points(n, [(0.0, 0.0), (0.35, 1.0), (0.8, 0.0)], 1.3)
    buf += (whoosh + 0.3 * hum) * env
    add(buf, bell(hz("A6"), 0.4, 0.25), 0.4, 0.5)
    add(buf, bell(hz("E7"), 0.36, 0.2), 0.44, 0.3)
    return reverb(buf, 0.2, rt60=1.2, mix=0.3)


# ----------------------------------------------------------------------------------------------------------------------
# Weather (0.0.7): the warning rumble, an ember landing, and one seamless loop per weather (AudioService.Ambience)
# ----------------------------------------------------------------------------------------------------------------------


LOOP_S = 6.0  # every weather loop's length; its modulation runs whole cycles over it


def cycles(n: int, count: int, phase0: float = 0.0) -> np.ndarray:
    """A slow sine, -1 to 1, running exactly `count` cycles over n samples (so a loop's modulation meets itself)."""
    return np.sin(2.0 * np.pi * count * np.arange(n) / n + phase0)


@sfx("Weather_Warning", -2.0, "Weather coming: a distant rolling rumble swelling under a low minor drone and a far bell.")
def weather_warning(rng):
    buf = track(2.8)
    n = ns(2.6)
    roll = norm(lowpass(noise(n, rng), 220)) * env_points(n, [(0.0, 0.0), (0.9, 1.0), (1.4, 0.7), (2.6, 0.0)], 1.4)
    add(buf, roll, 0.0, 0.9)
    m = ns(2.4)
    drone = lowpass(saw(hz("A1"), m) + 0.6 * saw(hz("A1") * 1.006, m) + 0.4 * saw(hz("C2"), m), 400)
    add(buf, drone * env_points(m, [(0.0, 0.0), (1.0, 0.5), (2.4, 0.0)], 1.2), 0.1, 0.35)
    add(buf, bell(hz("E5"), 1.4, 0.6), 0.6, 0.2)
    return reverb(buf, 0.6, rt60=2.0, mix=0.35)


@sfx("Weather_Ember", -6.0, "Ember lands: a short crackling hiss and a soft low puff.")
def weather_ember(rng):
    buf = track(0.4)
    n = ns(0.3)
    add(buf, norm(svf(noise(n, rng), sweep_exp(5000, 1200, n), 0.8, "lp")) * env_exp(n, 0.07, 0.001), 0.0, 0.6)
    add(buf, thump(140, 70, 0.2, 0.05), 0.0, 0.4)
    add(buf, norm(highpass(impulses(n, 10, rng, 0.0, 0.25, 1.6), 1500)), 0.0, 0.5)
    return lowpass(buf, 7000)


@sfx("Weather_Fog", -10.0, "Fog loop: a hushed low air with a slow breathing swell and a faint hollow drone.", loop=True)
def weather_fog(rng):
    n = ns(LOOP_S + 0.5)
    k = ns(LOOP_S)
    air = norm(lowpass(noise(n, rng), 500))
    swell = 0.65 + 0.35 * np.concatenate([cycles(k, 2), cycles(k, 2)[: n - k]])
    drone = 0.15 * (sine(hz("D2"), n) + 0.5 * sine(hz("A2"), n))
    return loopify(air * swell + drone)


@sfx("Weather_Rain", -8.0, "Rain loop: a steady bright hiss of rainfall with a patter of droplets.", loop=True)
def weather_rain(rng):
    n = ns(LOOP_S + 0.5)
    hiss = norm(svf(noise(n, rng), 3200, 0.5, "bp")) * 0.7 + norm(lowpass(noise(n, rng), 900)) * 0.4
    drops = norm(svf(impulses(n, int(LOOP_S * 70), rng), 2600, 3.0, "bp")) * 0.5
    return loopify(hiss + drops)


@sfx("Weather_Wind", -8.0, "Wind loop: a band of rushing air whose pitch and strength rise and fall in slow gusts.", loop=True)
def weather_wind(rng):
    n = ns(LOOP_S + 0.5)
    k = ns(LOOP_S)
    gust = np.concatenate([cycles(k, 3), cycles(k, 3)[: n - k]])
    slow = np.concatenate([cycles(k, 1, 1.0), cycles(k, 1, 1.0)[: n - k]])
    cutoff = 520.0 + 260.0 * gust + 120.0 * slow
    rush = norm(svf(noise(n, rng), cutoff, 2.2, "bp"))
    return loopify(rush * (0.55 + 0.3 * gust + 0.15 * slow))


@sfx("Weather_Ash", -8.0, "Ash storm loop: a low furnace roar with embers crackling and spitting through it.", loop=True)
def weather_ash(rng):
    n = ns(LOOP_S + 0.5)
    k = ns(LOOP_S)
    roar = norm(lowpass(noise(n, rng), 260)) * (0.8 + 0.2 * np.concatenate([cycles(k, 2), cycles(k, 2)[: n - k]]))
    crackle = norm(highpass(impulses(n, int(LOOP_S * 45), rng), 1800)) * 0.55
    return loopify(roar + crackle)


@sfx("Weather_Blizzard", -7.0, "Blizzard loop: a howling high whistle riding a hard driving rush of snow-laden wind.", loop=True)
def weather_blizzard(rng):
    n = ns(LOOP_S + 0.5)
    k = ns(LOOP_S)
    gust = np.concatenate([cycles(k, 4), cycles(k, 4)[: n - k]])
    rush = norm(svf(noise(n, rng), 900.0 + 300.0 * gust, 1.2, "bp")) * (0.7 + 0.3 * gust)
    howl = norm(svf(noise(n, rng), 1500.0 + 500.0 * np.concatenate([cycles(k, 2, 0.5), cycles(k, 2, 0.5)[: n - k]]), 12.0, "bp"))
    hiss = norm(highpass(noise(n, rng), 5000)) * 0.15
    return loopify(rush + 0.45 * howl + hiss)


# ----------------------------------------------------------------------------------------------------------------------
# Graveyard keepers (0.0.8)
# ----------------------------------------------------------------------------------------------------------------------


@sfx("Keeper_Rise", -3.0, "A keeper rises: a low tolling bell over a grinding stone rumble and a cold minor swell.")
def keeper_rise(rng):
    buf = track(2.4)
    n = ns(1.6)
    grind = norm(svf(noise(n, rng), sweep_exp(180, 420, n), 1.4, "bp")) * env_points(n, [(0.0, 0.0), (0.4, 1.0), (1.6, 0.0)], 1.3)
    add(buf, grind, 0.0, 0.5)
    add(buf, bell(hz("D3"), 2.2, 0.9, beat=0.7), 0.15, 0.8)
    add(buf, bell(hz("A3"), 1.6, 0.6), 0.15, 0.25)
    m = ns(1.8)
    swell = lowpass(saw(hz("D2"), m) + 0.6 * saw(hz("F2"), m) + 0.4 * saw(hz("D2") * 1.007, m), 500)
    add(buf, swell * env_points(m, [(0.0, 0.0), (0.7, 0.5), (1.8, 0.0)], 1.2), 0.1, 0.3)
    return reverb(buf, 0.6, rt60=2.2, mix=0.35)


@sfx("Keeper_Deal", -3.0, "A deal is struck: a dark descending minor sting, a low thud and a whispering breath.")
def keeper_deal(rng):
    buf = track(1.4)
    add(buf, thump(90, 35, 0.6, 0.18), 0.0, 0.9)
    for i, name in enumerate(["D5", "Bb4", "F4", "D4"]):
        add(buf, tone("pulse", hz(name), 0.35, 0.16, 0.003, duty=0.3), i * 0.07, 0.4)
    add(buf, bell(hz("C#4"), 1.1, 0.45, beat=1.3), 0.3, 0.35)
    n = ns(0.9)
    breath = norm(svf(noise(n, rng), sweep_exp(2400, 700, n), 1.6, "bp")) * env_points(n, [(0.0, 0.0), (0.2, 0.6), (0.9, 0.0)], 1.5)
    add(buf, breath, 0.05, 0.3)
    return reverb(lowpass(buf, 7000), 0.4, rt60=1.6, mix=0.3)


@sfx("Keeper_Tick", -9.0, "Outside the ring: a dry hollow clock tick with a faint high warning tone.")
def keeper_tick(rng):
    buf = track(0.16)
    add(buf, tink(hz("E6"), 0.06, 0.015), 0.0, 0.5)
    add(buf, tone("square", hz("A3"), 0.05, 0.015, 0.001), 0.0, 0.4)
    add(buf, tone("triangle", hz("A5"), 0.12, 0.05, 0.003), 0.01, 0.2)
    return lowpass(buf, 6000)


@sfx("Keeper_Pass", -3.0, "A trial passed: a clear ringing major bell pair rising over a soft warm chord.")
def keeper_pass(rng):
    buf = track(1.8)
    add(buf, bell(hz("D5"), 1.4, 0.55), 0.0, 0.55)
    add(buf, bell(hz("A5"), 1.4, 0.55), 0.14, 0.5)
    add(buf, bell(hz("D6"), 1.2, 0.45), 0.28, 0.35)
    strum(buf, ["D3", "A3", "D4", "F#4", "A4"], 0.0, rng, gain=0.22, dur=1.4)
    return reverb(buf, 0.5, rt60=1.8, mix=0.3)


@sfx("Keeper_Break", -2.0, "A trial broken: a hard stone crack, crumbling rubble and a falling hollow groan.")
def keeper_break(rng):
    buf = track(1.3)
    n = ns(0.25)
    crack = norm(highpass(noise(n, rng), 900)) * env_exp(n, 0.03, 0.0005)
    add(buf, crush(crack, 6), 0.0, 0.8)
    add(buf, thump(160, 45, 0.5, 0.12), 0.0, 0.8)
    m = ns(0.9)
    add(buf, norm(lowpass(impulses(m, 40, rng, 0.0, 0.8, 1.4), 2500)) * env_exp(m, 0.35, 0.002), 0.05, 0.5)
    k = ns(1.0)
    groan = lowpass(saw(sweep_exp(hz("D3"), hz("D2"), k), k), 600) * env_points(k, [(0.0, 0.0), (0.1, 0.5), (1.0, 0.0)], 1.4)
    add(buf, groan, 0.1, 0.35)
    return reverb(buf, 0.3, rt60=1.2, mix=0.25)


# ----------------------------------------------------------------------------------------------------------------------
# 0.0.10: dawn, endless mode, the Sexton, lanterns and their drops (GDD: End of run and endless mode, Planned pickups)
# ----------------------------------------------------------------------------------------------------------------------

CHURCH_PARTIALS = (
    (0.5, 0.5, 2.4), (1.0, 0.8, 2.0), (1.19, 0.5, 1.4), (1.5, 0.35, 1.0), (2.0, 0.6, 1.1),
    (2.51, 0.28, 0.6), (3.01, 0.22, 0.45), (4.1, 0.15, 0.3),
)


@sfx("Dawn_Bell", -2.0, "Dawn breaks: a bright major church bell (C4) rung twice over a warm rising swell, the night over.")
def dawn_bell(rng):
    buf = track(3.6)
    add(buf, bell(hz("C4"), 3.0, 1.0, CHURCH_PARTIALS, beat=0.3), 0.0, 0.8)
    add(buf, bell(hz("G4"), 2.6, 0.8, CHURCH_PARTIALS, beat=0.4), 0.55, 0.45)
    n = ns(2.8)
    f = hz("C3")
    swell = lowpass(triangle(f, n) + 0.6 * triangle(f * 1.25, n) + 0.5 * triangle(f * 1.5, n), 1800)
    add(buf, swell * env_points(n, [(0.0, 0.0), (1.0, 0.5), (2.8, 0.0)], 1.2), 0.2, 0.35)
    for i, name in enumerate(["C6", "E6", "G6", "C7"]):
        add(buf, tink(hz(name), 0.3, 0.1), 0.9 + i * 0.09, 0.2)
    return reverb(buf, 0.6, rt60=2.4, mix=0.35)


@sfx("Loop_Bell", -4.0, "A new loop of the night: one low minor toll (A2), duller than dawn's, with a cold beating.")
def loop_bell(rng):
    n = ns(2.6)
    toll = bell(hz("A2"), 2.6, 0.9, CHURCH_PARTIALS, beat=0.6)
    thud = norm(lowpass(noise(n, rng), 900)) * env_exp(n, 0.02, 0.001)
    return reverb(toll + 0.2 * thud, 0.4, rt60=2.0, mix=0.3)


@sfx("Sexton_Toll", -1.0, "The Sexton comes: a huge cracked bell (D2) tolled three times, the last one left to ring out.")
def sexton_toll(rng):
    buf = track(5.0)
    for i, at in enumerate((0.0, 1.1, 2.2)):
        toll = bell(hz("D2"), 2.8, 1.1, CHURCH_PARTIALS, beat=1.2)
        m = ns(2.8)
        crack = norm(svf(noise(m, rng), 1600, 3.0, "bp")) * env_exp(m, 0.05, 0.001)
        add(buf, toll + 0.25 * crack, at, 0.7 if i < 2 else 0.9)
    n = ns(4.5)
    drone = lowpass(saw(hz("D1"), n) + 0.7 * saw(hz("D1") * 1.012, n), 300)
    add(buf, drone * env_points(n, [(0.0, 0.0), (1.5, 0.6), (4.5, 0.0)], 1.2), 0.0, 0.35)
    return reverb(buf, 0.8, rt60=3.0, mix=0.4)


@sfx("Sexton_Bell", -6.0, "The Sexton's hand bell: a small dry brass ring (E5), quick and close, heard as it walks.")
def sexton_bell(rng):
    metal = ((1.0, 1.0, 1.0), (2.32, 0.6, 0.55), (3.86, 0.35, 0.35), (5.1, 0.2, 0.2))
    n = ns(0.7)
    x = bell(hz("E5"), 0.7, 0.22, metal, beat=2.0)
    clap = norm(highpass(noise(n, rng), 3000)) * env_exp(n, 0.006, 0.0005)
    return lowpass(x + 0.15 * clap, 9000)


@sfx("Lantern_Break", -4.0, "A lantern breaks: glass shatters with a bright tinkle and the flame gutters out in a soft whoosh.")
def lantern_break(rng):
    buf = track(0.8)
    n = ns(0.35)
    smash = norm(highpass(noise(n, rng), 2500)) * env_exp(n, 0.06, 0.001)
    add(buf, smash, 0.0, 0.7)
    for i in range(6):
        add(buf, tink(rng.uniform(2600, 4800), 0.12, 0.04), 0.02 + i * rng.uniform(0.02, 0.05), 0.3)
    m = ns(0.6)
    whoosh = norm(svf(noise(m, rng), sweep_exp(1200, 250, m), 1.0, "bp")) * env_points(m, [(0.0, 0.0), (0.05, 1.0), (0.6, 0.0)], 1.5)
    add(buf, whoosh, 0.05, 0.5)
    return lowpass(buf, 11000)


@sfx("Pickup_Eat", -5.0, "Eating floor food: two quick crunchy bites and a warm rising heal tone.")
def pickup_eat(rng):
    buf = track(0.6)
    for at in (0.0, 0.12):
        n = ns(0.08)
        bite = norm(svf(noise(n, rng), 1800, 1.2, "bp")) * env_exp(n, 0.02, 0.001)
        add(buf, bite, at, 0.7)
    n = ns(0.35)
    f = sweep_exp(392, 784, n, 0.6)
    add(buf, (triangle(f, n) + 0.4 * sine(f * 1.5, n)) * env_points(n, [(0.0, 0.0), (0.05, 1.0), (0.35, 0.0)]), 0.22, 0.5)
    return buf


@sfx("Pickup_Vacuum", -3.0, "The Vacuum: a deep rising suction sweep that pulls in, ending in a bright spirit chime.")
def pickup_vacuum(rng):
    buf = track(1.4)
    n = ns(1.0)
    suck = norm(svf(noise(n, rng), sweep_exp(200, 3200, n, 1.5), 2.5, "bp")) * env_points(n, [(0.0, 0.0), (0.7, 1.0), (1.0, 0.0)], 1.2)
    add(buf, suck, 0.0, 0.7)
    rise = sine(sweep_exp(110, 440, n, 1.4), n) * env_points(n, [(0.0, 0.0), (0.8, 0.8), (1.0, 0.0)])
    add(buf, rise, 0.0, 0.4)
    for i, name in enumerate(["E6", "B6", "E7"]):
        add(buf, tink(hz(name), 0.3, 0.12), 0.95 + i * 0.05, 0.35)
    return reverb(buf, 0.3, rt60=1.2, mix=0.25)


# ----------------------------------------------------------------------------------------------------------------------
# Main
# ----------------------------------------------------------------------------------------------------------------------


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--only", nargs="*", help="build only these sounds (the manifest is not rewritten)")
    args = parser.parse_args()

    names = [s[0] for s in SOUNDS]
    if len(set(names)) != len(names):
        raise SystemExit("[Hordebreak] duplicate sound names")
    if args.only:
        unknown = sorted(set(args.only) - set(names))
        if unknown:
            raise SystemExit(f"[Hordebreak] unknown sounds: {', '.join(unknown)}")

    OUT.mkdir(parents=True, exist_ok=True)
    entries = []
    for name, peak_db, description, fn in SOUNDS:
        if args.only and name not in args.only:
            continue
        rng = np.random.default_rng(zlib.crc32(name.encode("utf-8")))
        raw = np.asarray(fn(rng), dtype=np.float64)
        if not np.all(np.isfinite(raw)):
            raise SystemExit(f"[Hordebreak] {name}: non-finite samples")
        data = finalize_loop(raw, peak_db) if name in LOOPS else finalize(raw, peak_db)
        write_wav(OUT / f"{name}.wav", data)
        peak = int(np.max(np.abs(data.astype(np.int32))))
        entries.append({
            "name": name,
            "file": f"Assets/_Project/Audio/Sfx/{name}.wav",
            "duration_s": round(len(data) / SR, 4),
            "peak_dbfs": round(20.0 * math.log10(peak / 32768.0), 2),
            "description": description,
        })
        print(f"{name:24s} {len(data) / SR:6.3f} s  peak {entries[-1]['peak_dbfs']:6.2f} dBFS")

    if not args.only:
        manifest = {
            "generator": "tools/audio/build_sfx.py",
            "licence": "Synthesised from code in this repository; the project's own work.",
            "sample_rate": SR,
            "channels": 1,
            "bits_per_sample": 16,
            "sounds": entries,
        }
        with open(MANIFEST, "w", encoding="utf-8", newline="\n") as fh:
            json.dump(manifest, fh, indent=2)
            fh.write("\n")
    print(f"[Hordebreak] wrote {len(entries)} sounds to {OUT.relative_to(ROOT).as_posix()}")


if __name__ == "__main__":
    main()
