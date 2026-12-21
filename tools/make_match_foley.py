"""Regenerate the original dry contact sounds used by Kaos Arena."""

from pathlib import Path
import wave

import numpy as np
from scipy import signal


RATE = 24000
DESTINATION = Path(__file__).resolve().parents[1] / "Assets/StreamingAssets/MatchAudio"


class Sound:
    def __init__(self, seconds, seed, variant):
        self.rng = np.random.default_rng(seed)
        self.pitch = (1.025, .962)[variant]
        self.stretch = (1, 1.08)[variant]
        self.brightness = (1.04, .9)[variant]
        self.t = np.arange(round(seconds * RATE)) / RATE
        self.mix = np.zeros_like(self.t)

    def noise(self, low, high):
        sos = signal.butter(3, [low, high], "bandpass", fs=RATE, output="sos")
        samples = signal.sosfilt(sos, self.rng.normal(size=self.t.size))
        return samples / np.std(samples)

    def burst(self, start, gain, band, decay, attack=.0006):
        time = np.maximum(0, self.t - start * self.stretch)
        envelope = (1 - np.exp(-time / attack)) * np.exp(-time / (decay * self.stretch))
        self.mix += gain * envelope * self.noise(band[0], band[1] * self.brightness)

    def modes(self, start, gain, partials, bend=0, relaxation=.008, attack=.0007):
        # The initial compression raises the pitch. Integrate the relaxing
        # frequency to keep the phase continuous through the attack.
        for hz, level, decay in partials:
            time = np.maximum(0, self.t - start * self.stretch - self.rng.uniform(0, .0009))
            cycles = hz * self.pitch * self.rng.uniform(.986, 1.014)
            phase = 2 * np.pi * cycles * (time + bend * relaxation * (1 - np.exp(-time / relaxation)))
            envelope = (1 - np.exp(-time / attack)) * np.exp(-time / (decay * self.stretch))
            self.mix += gain * level * envelope * np.sin(phase + self.rng.uniform(-.45, .45))

    def ball(self, start, gain, duration=1, bend=.22):
        # Short air cavity resonance and less harmonic leather shell modes.
        partials = [(127, .82, .031), (182, .65, .024), (278, .46, .022),
                    (418, .26, .018), (581, .21, .013), (845, .13, .009)]
        self.modes(start, gain, [(f, a, d * duration) for f, a, d in partials], bend)
        self.burst(start, .3 * gain, (115, 510), .024 * duration)
        self.burst(start, .18 * gain, (720, 2270), .009 * duration)

    def friction(self, start, duration, gain, low, high, roughness):
        # Slow weight transfer, rough cloth folds and individual fine grains.
        x = (self.t / self.stretch - start) / duration
        envelope = np.where((x > 0) & (x < 1), (1 - np.exp(-32 * np.clip(x, 0, 1)))
                            * np.clip(1 - x, 0, 1) ** .82, 0)
        pulses = self.noise(7, 36)
        ripples = self.noise(68, 210)
        grit = self.rng.random(self.t.size) < .04
        texture = self.noise(low, high * self.brightness) * (1 + .24 * ripples)
        texture += grit * self.rng.normal(size=self.t.size) * roughness
        self.mix += gain * texture * envelope * np.clip(1 + .31 * pulses, .2, 1.65)

    def save(self, name):
        # Small early outdoor reflections add body without a long reverb tail.
        shaded = signal.sosfilt(signal.butter(2, 3500, fs=RATE, output="sos"), self.mix)
        for delay, gain in [(11, .065), (19, -.051), (31, .032), (44, .018)]:
            n = round((delay + self.rng.uniform(-1, 1)) * RATE / 1000)
            self.mix[n:] += shaded[:-n] * gain
        clean = signal.sosfilt(signal.butter(2, 44, "highpass", fs=RATE, output="sos"), self.mix)
        clean[-360:] *= np.linspace(1, 0, 360) ** 2
        limited = np.tanh(clean * 1.65 / np.max(np.abs(clean)))
        pcm = np.rint(limited * (.84 * 32767 / np.max(np.abs(limited)))).astype("<i2")
        with wave.open(str(DESTINATION / name), "wb") as file:
            file.setparams((1, 2, RATE, len(pcm), "NONE", "not compressed"))
            file.writeframes(pcm.tobytes())


def kick(s):
    s.burst(0, .13, (450, 4600), .012, .0025)
    s.ball(.004, 1, 1.12, .35)
    s.burst(.0035, .76, (860, 7650), .004)
    s.burst(.005, .42, (450, 3350), .013)
    s.modes(.006, .86, [(92, .88, .037), (144, .54, .025), (354, .31, .018)], .17)
    s.burst(.012, .19, (110, 370), .032, .004)
    s.burst(.025, .12, (850, 4700), .016, .003)


def dribble(s):
    s.ball(.002, .87, .68, .12)
    s.burst(.001, .49, (520, 3700), .005)
    s.burst(.006, .27, (210, 970), .011)
    s.friction(.003, .042, .079, 1500, 6500, .6)


def header(s):
    s.ball(.003, .71, .82, .17)
    s.burst(.001, .28, (230, 1610), .016)
    s.burst(.002, .29, (1200, 4700), .004)
    s.modes(.006, .68, [(103, .8, .023), (215, .41, .017)], .27)


def slide_ball(s):
    s.friction(0, .13, .14, 440, 5200, 1.6)
    s.ball(.009, .93, .82, .25)
    s.burst(.008, .56, (730, 4550), .007)
    s.burst(.02, .28, (210, 1240), .02)


def bounce_hard(s):
    s.ball(.001, .91, 1.16, .27)
    s.burst(.0004, .49, (1700, 7700), .003)
    s.burst(.001, .23, (380, 1750), .011)
    s.modes(.0025, .66, [(211, .61, .032), (630, .38, .015), (937, .14, .009)], .11)


def bounce_sand(s):
    s.ball(.004, .6, .52, .07)
    s.burst(.001, .46, (84, 450), .018, .0013)
    s.burst(.001, .34, (460, 2500), .012)
    s.friction(.009, .106, .125, 1150, 5300, 2.2)


def barrier(s):
    s.ball(.001, .85, .91)
    s.burst(.001, .69, (620, 4800), .007)
    s.burst(.005, .39, (85, 460), .038)
    s.modes(.004, .86, [(81, .75, .053), (148, .58, .049), (235, .49, .035),
                         (369, .4, .034), (691, .23, .021), (1386, .11, .023)])
    s.burst(.026, .13, (850, 3700), .026)


def post(s):
    s.ball(.001, .89, .81)
    s.burst(0, .75, (1000, 8700), .004)
    s.modes(.001, .9, [(301, .47, .057), (571, .53, .083), (934, .36, .1),
                        (1551, .27, .065), (2612, .25, .039), (4178, .19, .029),
                        (6231, .11, .015)], attack=.0003)
    s.burst(.009, .14, (840, 3200), .035)


def tackle(s):
    s.friction(0, .19, .14, 630, 4900, .4)
    s.burst(.005, .61, (120, 680), .031, .0016)
    s.burst(.005, .59, (820, 4850), .009)
    s.modes(.008, .99, [(74, .91, .044), (135, .57, .031), (296, .33, .017)], .28)
    s.burst(.041, .42, (120, 1350), .027)
    s.burst(.071, .18, (130, 540), .034, .006)


def slide_hard(s):
    s.friction(0, .47, .23, 330, 4700, .55)
    s.friction(.051, .31, .15, 160, 1850, .36)
    s.burst(.003, .31, (180, 1720), .025)
    s.burst(.036, .23, (1100, 1730), .045, .01)
    s.burst(.117, .18, (840, 1310), .055, .01)
    s.burst(.248, .22, (140, 740), .023)


def slide_sand(s):
    s.friction(.001, .49, .16, 540, 7200, 2.1)
    s.friction(.014, .36, .24, 130, 840, .4)
    s.burst(.008, .29, (96, 720), .028, .003)
    s.friction(.116, .24, .12, 760, 4300, 2.5)
    s.friction(.31, .21, .053, 1100, 5900, 3.5)


def net(s):
    s.ball(.001, .43, .63, .05)
    s.burst(.001, .35, (160, 1620), .034, .004)
    s.friction(.004, .246, .21, 1070, 7400, .7)
    for start, gain in [(.014, .39), (.022, .22), (.043, .25), (.082, .18), (.141, .11)]:
        s.burst(start, gain, (840, 6840), .006)
    s.modes(.029, .36, [(316, .8, .031), (471, .48, .039), (709, .35, .027)], -.22, .012)
    s.burst(.098, .16, (190, 1470), .033, .008)


def body(s):
    s.ball(.002, .55, .57, .13)
    s.burst(.001, .41, (105, 660), .022)
    s.burst(.004, .28, (490, 2300), .011)
    s.modes(.004, .79, [(87, .74, .035), (161, .41, .032)], .15)
    s.friction(.003, .106, .13, 740, 4500, .45)


if __name__ == "__main__":
    DESTINATION.mkdir(parents=True, exist_ok=True)
    sounds = {
        "Kick": (.24, kick), "Dribble": (.15, dribble), "Header": (.19, header),
        "SlideBall": (.21, slide_ball), "BounceHard": (.23, bounce_hard),
        "BounceSand": (.16, bounce_sand), "Barrier": (.32, barrier), "Post": (.48, post),
        "Tackle": (.29, tackle), "SlideHard": (.5, slide_hard), "SlideSand": (.55, slide_sand),
        "Net": (.31, net), "Body": (.2, body),
    }
    for index, (label, (seconds, render)) in enumerate(sounds.items()):
        for variant in range(2):
            clip = Sound(seconds, 7123 + index * 2 + variant, variant)
            render(clip)
            clip.save(f"{label}{variant}.wav")
