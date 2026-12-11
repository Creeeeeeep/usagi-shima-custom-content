"""生成两段极简音效：pop.wav（取出/放置）和 coin.wav（金币）。16-bit PCM 单声道。"""
import math
import os
import struct
import sys
import wave

OUT = sys.argv[1] if len(sys.argv) > 1 else "sounds"
RATE = 44100


def envelope(i, n, attack=0.01, release=0.5):
    t = i / n
    a = min(1.0, t / attack) if attack > 0 else 1.0
    r = min(1.0, (1.0 - t) / release) if release > 0 else 1.0
    return a * r * r


def write(name, samples):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name)
    with wave.open(path, "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        frames = b"".join(struct.pack("<h", max(-32767, min(32767, int(s * 32767)))) for s in samples)
        f.writeframes(frames)
    print("wrote", path, len(samples) / RATE, "s")


def pop():
    n = int(RATE * 0.16)
    out = []
    phase = 0.0
    for i in range(n):
        t = i / n
        freq = 880 * (1.0 - 0.45 * t)
        phase += 2 * math.pi * freq / RATE
        out.append(0.5 * math.sin(phase) * envelope(i, n, 0.006, 0.7))
    return out


def coin():
    out = []
    for freq, dur in [(1046.5, 0.07), (1568.0, 0.16)]:
        n = int(RATE * dur)
        phase = 0.0
        for i in range(n):
            phase += 2 * math.pi * freq / RATE
            tone = math.sin(phase) + 0.35 * math.sin(phase * 2)
            out.append(0.35 * tone * envelope(i, n, 0.004, 0.8))
    return out


if __name__ == "__main__":
    write("pop.wav", pop())
    write("coin.wav", coin())
