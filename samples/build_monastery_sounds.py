"""Synthesize the three original monastery cues as offline WAV files."""
from pathlib import Path
import wave

import numpy as np

RATE = 48000
DEST = Path(__file__).resolve().parent / "audio"


def time(seconds):
    return np.arange(round(RATE * seconds)) / RATE


def band_noise(t, low, high, rng):
    noise = rng.normal(size=len(t))
    frequencies = np.fft.rfftfreq(len(t), 1 / RATE)
    low_cut = frequencies / np.sqrt(frequencies**2 + low**2)
    high_cut = 1 / np.sqrt(1 + (frequencies / high)**6)
    return np.fft.irfft(np.fft.rfft(noise) * low_cut * high_cut, n=len(t))


def place(track, clip, start, gain=1):
    offset = round(start * RATE)
    stop = min(len(track), offset + len(clip))
    track[offset:stop] += gain * clip[:stop - offset]


def bell():
    t = time(5.8)
    sound = np.zeros_like(t)
    for pitch, gain, decay in [(128, .46, 2.4), (182, .22, 1.7), (258, .31, 2.1),
                               (307, .12, 1.3), (427, .17, 1.0), (632, .09, .8),
                               (891, .055, .65), (1237, .024, .32)]:
        tone = np.sin(2 * np.pi * pitch * t + .25 * np.sin(2 * np.pi * .65 * t))
        sound += gain * tone * np.exp(-t / decay) * (1 - np.exp(-t / .014))
    result = np.zeros_like(t)
    for delay, volume in [(0.22, 1), (.30, .28), (.41, .18), (.58, .12), (.82, .08)]:
        place(result, sound, delay, volume)
    return result


def scrape(rng):
    t = time(1.16)
    grit = band_noise(t, 150, 2800, rng)
    weight = band_noise(t, 50, 570, rng)
    env = np.sin(np.pi * t / 1.16) ** .7
    pulse = .73 + .18 * np.sin(2*np.pi * (13*t+4*t*t)) + .08 * np.sin(2*np.pi*35*t)
    stone = env * pulse * (.55 * grit + .45 * weight)
    for start in (.13, .49, .82):
        z = time(.10)
        grain = band_noise(z, 480, 3300, rng) * np.exp(-z/.024) * (1-np.exp(-z/.002))
        place(stone, grain, start, .22)
    result = np.zeros_like(time(2.8))
    place(result, stone, .24)
    place(result, stone, .34, .13)
    return result


def step(rng, pitch):
    t = time(.23)
    attack = 1 - np.exp(-t/.003)
    thud = .56 * np.sin(2*np.pi*pitch*t) * np.exp(-t/.050)
    crunch = .59 * band_noise(t, 115, 2500, rng) * np.exp(-t/.031)
    return (thud + crunch) * attack


def echoing_steps(rng):
    result = np.zeros_like(time(3.9))
    steps = [(step(rng, 76), .28, .93), (step(rng, 69), .78, 1), (step(rng, 71), 2.02, .57)]
    for strike, start, gain in steps:
        place(result, strike, start, gain)
        for delay, volume in [(0.09,.22),(.17,.14),(.29,.09),(.43,.06),(.59,.03)]:
            place(result, strike, start+delay, gain*volume)
    return result


def write(name, samples, peak):
    fade = round(.25 * RATE)
    samples[-fade:] *= np.linspace(1, 0, fade)
    samples = samples * (peak / np.max(np.abs(samples)))
    pcm = (samples * 32767).astype("<i2")
    with wave.open(str(DEST / name), "wb") as output:
        output.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        output.writeframes(pcm.tobytes())


if __name__ == "__main__":
    DEST.mkdir(exist_ok=True)
    rng = np.random.default_rng(5127)
    write("01-distant-bell.wav", bell(), .58)
    write("02-stone-scrape.wav", scrape(rng), .55)
    write("03-extra-footstep.wav", echoing_steps(rng), .60)

