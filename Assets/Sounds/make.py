#!/usr/bin/env python3
"""Makes the sample's sounds, so there is nothing to license: python make.py writes the .wav files next to it.

tap.wav     a button pressed: a short, soft wooden click
throw.wav   the ball thrown: a whoosh of air that rises and fades
bounce.wav  the ball landing: a rubbery thock that drops in pitch; the game plays it louder for a harder landing
            and higher for a smaller ball

Each is mono, 16-bit, 44.1 kHz, peaking at -3 dB, with a short fade at the end so it never clicks. The noise is seeded,
so running this again gives the same files. Replace them with your own sounds (WAV, OGG or MP3); see Sounds.cs.
"""
import math
import os
import random
import struct
import wave

RATE = 44100
HERE = os.path.dirname(os.path.abspath(__file__))


def envelope(t, attack, decay):
    """Up in `attack` seconds, then down by e every `decay` seconds."""
    return min(1.0, t / attack) * math.exp(-max(0.0, t - attack) / decay)


def tap():
    rng = random.Random(1)
    out = []
    for i in range(int(RATE * 0.06)):
        t = i / RATE
        tone = math.sin(2 * math.pi * 1400 * t) + 0.35 * math.sin(2 * math.pi * 2900 * t)
        click = rng.uniform(-1, 1) * envelope(t, 0.0005, 0.002)
        out.append((0.8 * tone + 0.5 * click) * envelope(t, 0.002, 0.012))
    return out


def throw():
    rng = random.Random(2)
    out, low, lower = [], 0.0, 0.0
    n = int(RATE * 0.24)
    for i in range(n):
        t = i / RATE
        # Noise through a low-pass whose cutoff sweeps up as the ball leaves the hand; less of a slower low-pass
        # takes the rumble out, so what is left is the rush of air.
        cutoff = 500 + 2600 * (i / n)
        a = 1 - math.exp(-2 * math.pi * cutoff / RATE)
        noise = rng.uniform(-1, 1)
        low += a * (noise - low)
        lower += 0.02 * (low - lower)
        out.append((low - lower) * envelope(t, 0.05, 0.07))
    return out


def bounce():
    rng = random.Random(3)
    out, phase = [], 0.0
    for i in range(int(RATE * 0.22)):
        t = i / RATE
        freq = 110 + 130 * math.exp(-t / 0.03)   # 240 Hz falling to 110
        phase += 2 * math.pi * freq / RATE
        body = math.sin(phase) * envelope(t, 0.001, 0.05)
        smack = rng.uniform(-1, 1) * envelope(t, 0.0003, 0.004)
        out.append(body + 0.4 * smack)
    return out


def write(name, samples):
    peak = max(abs(s) for s in samples) or 1.0
    gain = 10 ** (-3 / 20) / peak
    fade = int(RATE * 0.005)
    frames = bytearray()
    for i, s in enumerate(samples):
        s *= gain * min(1.0, (len(samples) - 1 - i) / fade)
        frames += struct.pack("<h", int(max(-1.0, min(1.0, s)) * 32767))
    with wave.open(os.path.join(HERE, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(bytes(frames))


if __name__ == "__main__":
    write("tap.wav", tap())
    write("throw.wav", throw())
    write("bounce.wav", bounce())
