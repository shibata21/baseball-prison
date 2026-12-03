"""Generate the game's sounds (pure Python, no dependencies).

Sound effects and the morning ambience are synthesised here, so there is no licence to track.
Greeting voices come from Windows' built-in Japanese voice (Microsoft Ichiro) via Tools/tts_voices.ps1,
which writes raw WAVs to Tools/VoiceSource/. This script trims, normalises and roughens them.

Writes Assets/Resources/Audio/*.wav (mono 22.05 kHz). Unity compresses them to Vorbis on import.
Run:  powershell -File Tools/tts_voices.ps1   (only when the voice lines change)
      py Tools/gen_audio.py [out_dir]
"""
import math
import os
import random
import struct
import sys
import wave

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "Resources", "Audio")
VOICE_SRC = os.path.join(ROOT, "Tools", "VoiceSource")
SR = 22050
TAU = 2 * math.pi


def write(name, samples, peak=0.9):
    m = max(1e-9, max(abs(s) for s in samples))
    g = peak / m
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, s * g)) * 32767)) for s in samples))
    print(name, f"{len(samples) / SR:.2f}s")


def lowpass(x, cutoff):
    a = 1 - math.exp(-TAU * cutoff / SR)
    y, out = 0.0, []
    for s in x:
        y += a * (s - y)
        out.append(y)
    return out


def highpass(x, cutoff):
    lp = lowpass(x, cutoff)
    return [s - l for s, l in zip(x, lp)]


# ---------------------------------------------------------------- morning ambience (seamless loop)
def ambience(seconds=24.0, seed=7):
    rnd = random.Random(seed)
    n = int(seconds * SR)
    # Distant traffic / wind: brown-ish noise, slowly breathing.
    rumble = lowpass(lowpass([rnd.uniform(-1, 1) for _ in range(n)], 180), 180)
    hiss = lowpass(highpass([rnd.uniform(-1, 1) for _ in range(n)], 1500), 4000)
    out = []
    for i in range(n):
        t = i / SR
        swell = 0.75 + 0.25 * math.sin(TAU * t / seconds) + 0.1 * math.sin(TAU * 3 * t / seconds)
        out.append(rumble[i] * 6.0 * swell + hiss[i] * 0.05 * swell)
    # Sparrows: groups of short falling chirps at random times and pitches.
    t = 0.4
    while t < seconds - 1.2:
        base = rnd.uniform(3600, 5200)
        vol = rnd.uniform(0.05, 0.16)
        for k in range(rnd.randint(2, 6)):
            start = int((t + k * rnd.uniform(0.09, 0.16)) * SR)
            m = int(rnd.uniform(0.04, 0.09) * SR)
            ph = 0.0
            f0 = base * rnd.uniform(0.92, 1.1)
            for j in range(m):
                x = j / m
                f = f0 * (1.25 - 0.45 * x) + 300 * math.sin(TAU * 38 * j / SR)
                ph += TAU * f / SR
                if start + j < n:
                    out[start + j] += vol * math.sin(math.pi * x) ** 2 * math.sin(ph)
        t += rnd.uniform(0.8, 3.2)
    # Crossfade the tail into the head so the loop point is seamless.
    fade = int(1.0 * SR)
    for i in range(fade):
        k = i / fade
        out[i] = out[i] * k + out[n - fade + i] * (1 - k)
    return out[: n - fade]


# ---------------------------------------------------------------- body blow
def punch(seed=3, heavy=True):
    rnd = random.Random(seed)
    n = int((0.55 if heavy else 0.35) * SR)
    noise = lowpass([rnd.uniform(-1, 1) for _ in range(n)], 900)
    out, ph = [], 0.0
    for i in range(n):
        t = i / SR
        ph += TAU * (48 + 70 * math.exp(-t * 30)) / SR
        thump = math.sin(ph) * math.exp(-t * (9 if heavy else 14))
        slap = noise[i] * 3.0 * math.exp(-t * 45)
        out.append(math.tanh((thump + slap) * 2.2))
    return out


# ---------------------------------------------------------------- anger meter step
def anger():
    n = int(0.9 * SR)
    out = []
    for i in range(n):
        t = i / SR
        e = min(1.0, t / 0.01) * math.exp(-t * 3.2)
        # Low, slightly detuned saw cluster: a tense brass stab, with a drum hit under it.
        s = sum(((t * f) % 1.0) * 2 - 1 for f in (55.0, 58.3, 82.4, 110.0))
        hit = math.sin(TAU * 45 * t) * math.exp(-t * 18) * 2.0
        out.append(math.tanh((s * 0.35 + hit) * e * 1.6))
    return lowpass(out, 1400)


# ---------------------------------------------------------------- meter judgement
def judge_ok():
    n = int(0.32 * SR)
    out = []
    for i in range(n):
        t = i / SR
        f = 988 if t < 0.07 else 1319
        out.append((math.sin(TAU * f * t) + 0.3 * math.sin(TAU * 2 * f * t)) * math.exp(-t * 9) * min(1, t / 0.003))
    return out


def judge_ng():
    n = int(0.4 * SR)
    out = []
    for i in range(n):
        t = i / SR
        sq = (1.0 if math.sin(TAU * 130 * t) > 0 else -1.0) + (1.0 if math.sin(TAU * 137 * t) > 0 else -1.0)
        out.append(sq * 0.5 * min(1, t / 0.005) * (1 if t < 0.3 else (0.4 - t) / 0.1))
    return lowpass(out, 2200)


# ---------------------------------------------------------------- voices
def read_wav(path):
    with wave.open(path) as w:
        sr = w.getframerate()
        raw = w.readframes(w.getnframes())
    data = [s / 32768 for s in struct.unpack("<%dh" % (len(raw) // 2), raw)]
    n = int(len(data) * SR / sr)  # linear resample to SR
    out = []
    for i in range(n):
        p = i * sr / SR
        k = int(p)
        a = data[min(k, len(data) - 1)]
        b = data[min(k + 1, len(data) - 1)]
        out.append(a + (b - a) * (p - k))
    return out


def voice(name):
    x = read_wav(os.path.join(VOICE_SRC, name + ".wav"))
    thr = max(abs(s) for s in x) * 0.03
    first = next(i for i, s in enumerate(x) if abs(s) > thr)
    last = len(x) - next(i for i, s in enumerate(reversed(x)) if abs(s) > thr)
    x = highpass(x[max(0, first - 200): min(len(x), last + 1500)], 160)
    m = max(abs(s) for s in x)
    # Drive into soft clipping: reads as a strained shout rather than a calm announcer.
    return [math.tanh(s / m * 2.4) for s in x]


if __name__ == "__main__":
    write("ambience", ambience(), 0.7)
    write("punch", punch(3, True))
    write("hit", punch(11, False))
    write("anger", anger())
    write("judge_ok", judge_ok(), 0.6)
    write("judge_ng", judge_ng(), 0.6)
    for v in ("osu", "ohayou", "konnichiwa", "konbanwa", "shitsurei", "ichinen"):
        write("v_" + v, voice(v), 0.95)
