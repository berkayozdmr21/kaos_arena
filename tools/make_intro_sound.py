"""Kaos Arena | Kickoff. Render the 3.8 second title cue locally with NumPy + SciPy."""

from pathlib import Path
import wave
import numpy as np
from scipy import signal

RATE = 24000
STREAMING = Path(__file__).resolve().parents[1] / "Assets" / "StreamingAssets"
TITLE = 1.95
TAU = np.pi * 2
T = np.arange(round(3.8 * RATE)) / RATE


def ease(start, end):
    v = np.clip((T - start) / (end - start), 0, 1)
    return v ** 2 * (3 - 2 * v)


def pulse(start, decay, attack=.002):
    t = np.maximum(T - start, 0)
    return -np.expm1(-t / attack) * np.exp(-t / decay)


def band(x, lo, hi):
    sos = signal.butter(3, [lo, hi], "bandpass", fs=RATE, output="sos")
    return signal.sosfilt(sos, x)


def noise(rand, lo, hi):
    audio = band(rand.standard_normal(len(T)), lo, hi)
    return audio / np.std(audio)


def crowd(rand):
    # Several sections of the stands swell at slightly different times.
    seats = np.zeros_like(T)
    for center in (220, 260, 320, 395, 460):
        glow = noise(rand, .7 * center, 1.4 * center)
        glow += .38 * noise(rand, 1.85 * center, 2.4 * center)
        glow += .14 * noise(rand, 1800, 3900)
        phrase = np.interp(T, np.linspace(0, T[-1], 18), rand.uniform(.65, 1.3, 18))
        seats += glow * phrase
    # Individual distant cheers, vowel harmonics and irregular pitch arcs.
    for _ in range(65):
        start = rand.uniform(-1.4, 2.76)
        span = rand.uniform(.53, 1.6)
        amp = ease(start, start + .15) * ease(start + span, start + .31)
        hz = rand.uniform(190, 415) * (1 + .22 * np.sin((T - start) * 4.7))
        hz += rand.uniform(3, 10) * np.sin(T * rand.uniform(21, 39))
        phase = TAU * np.cumsum(hz) / RATE
        seats += .92 * amp * (np.sin(phase) + .52 * np.sin(2 * phase) + .24 * np.sin(3 * phase))
    # A pair of whistles in the upper tier and a little diffuse applause.
    for start, hz in ((.08, 1720), (2.2, 2145)):
        f = hz - 390 * ease(start, start + .22) + 37 * np.sin(64 * T)
        seats += .77 * np.sin(TAU * np.cumsum(f) / RATE) * pulse(start, .22, .05)
    seats += .49 * noise(rand, 2300, 5800)
    return seats / np.std(seats) * np.interp(T, [0, .22, 1.46, 1.91, 2.15, 2.6, 3.6],
                                              [.005, .019, .015, .005, .064, .052, 0])


def foley(name, start, pitch):
    with wave.open(str(STREAMING / "MatchAudio" / (name + ".wav"))) as wav:
        assert wav.getparams()[:3] == (1, 2, RATE)
        x = np.frombuffer(wav.readframes(wav.getnframes()), dtype="<i2") / 32768
    return np.interp((T - start) * RATE * pitch, np.arange(len(x)), x, left=0, right=0)


def punch(start, hz, decay, bend):
    t = np.maximum(T - start, 0)
    phase = TAU * (hz * t + bend * .028 * (1 - np.exp(-t / .028)))
    return pulse(start, decay, .002) * (np.sin(phase) + .3 * np.sin(2 * phase + .1))


def contacts(rand):
    audio = np.zeros_like(T)
    for start, name, pitch, level in ((.38, "BounceHard0", .91, .40),
                                      (.95, "BounceHard1", .85, .57),
                                      (1.36, "Kick1", .90, .85)):
        audio += level * (foley(name, start, pitch) + .39 * punch(start, 81, .055, 44))
        audio += .018 * level * noise(rand, 140, 2100) * np.exp(-((T - start + .045) / .045) ** 2)
    return audio


def flight(rand):
    # Low air builds before the boot lands. Spin, hiss, then a sharp Doppler drop.
    air = .025 * noise(rand, 52, 340) * ease(.11, 1.27) * ease(1.36, 1.28)
    spin = np.sin(TAU * (14 * T - 6 * (T - 1.3) ** 2))
    passby = ease(1.38, 1.79) * ease(1.93, 1.79)
    whistle = 510 + 315 * ease(1.4, 1.72) - 603 * ease(1.73, 1.93) + spin * 5
    whoosh = .09 * noise(rand, 80, 340) + .04 * noise(rand, 400, 1400)
    whoosh += .025 * noise(rand, 2500, 7000) + .027 * np.sin(TAU * np.cumsum(whistle) / RATE)
    return air + passby * (.78 + .22 * spin) * whoosh


def brass(start, key, decay):
    # Gently detuned saw voices with a bright attack and a softer sustain.
    note = np.zeros_like(T)
    t = np.maximum(T - start, 0)
    hz = 440 * 2 ** ((key - 69) / 12)
    for detune in (.9941, 1, 1.0059):
        ph = TAU * hz * detune * (t + .00074 * np.expm1(-t / .012))
        for i in range(1, 10):
            note += np.sin(i * ph) * pulse(start, decay / (1 + (i - 1) * .38), .008) / i
    return note / 3


def anthem(rand):
    beat = .285
    audio = .45 * punch(TITLE, 55, .27, 108)
    audio += .19 * noise(rand, 85, 920) * pulse(TITLE, .081)
    audio += .092 * noise(rand, 1600, 7500) * pulse(TITLE, .11)
    # Four notes answer the two bounces. The final chord rings into the menu.
    for n, key in enumerate((57, 64, 69, 73)):
        when = TITLE + n * beat
        audio += .148 * brass(when, key, .225 if n < 3 else .32)
        audio += .052 * brass(when, key + 12, .135)
        audio += .068 * brass(when + .01, key - 12, .197)
    for key in (45, 52, 61):
        audio += .091 * brass(TITLE, key, .44)
    for key in (45, 52, 57, 64, 69):
        audio += .064 * brass(TITLE + 3 * beat, key, .28)
    audio += .21 * punch(TITLE + 3 * beat, 55, .17, 56)
    return audio


def render():
    rand = np.random.default_rng(77577)
    dry = contacts(rand) + anthem(rand)
    bed = crowd(rand) + flight(rand)
    # Simulate short concrete reflections followed by a diffuse stadium tail.
    ir = noise(rand, 170, 4600) * pulse(.039, .26, .025)
    ir *= .435 / np.linalg.norm(ir)
    for delay, gain in ((.031, .14), (.055, -.10), (.087, .08), (.136, .065)):
        ir[round(delay * RATE)] += gain
    mix = dry + bed + signal.fftconvolve(dry + bed * .4, ir)[:len(T)]
    mix = band(mix, 33, 9650) * ease(0, .095) * ease(3.65, 3.05)
    mix = np.tanh(mix * 1.45)
    pcm = np.rint(mix * (.8 * 32767 / np.max(np.abs(mix)))).astype("<i2")
    target = STREAMING / "Intro" / "Kickoff.wav"
    target.parent.mkdir(exist_ok=True, parents=True)
    with wave.open(str(target), "wb") as wav:
        wav.setparams((1, 2, RATE, len(pcm), "NONE", "not compressed"))
        wav.writeframes(pcm.tobytes())
    print(target.name, len(pcm), "samples", target.stat().st_size, "bytes")


if __name__ == "__main__":
    render()
