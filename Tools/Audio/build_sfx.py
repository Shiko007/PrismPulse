"""python3 Tools/Audio/build_sfx.py   All effects, tuned to D E F# A B, 44.1 kHz mono."""
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve

import synth as S

SR = 44100
OUT = Path(__file__).resolve().parents[2] / 'Assets/_Game/Audio/Sfx'
N = lambda name: S.hz(S.midi(name))


class Sound:
    def __init__(self, seconds, seed):
        self.x = np.zeros(int(seconds * SR))
        self.rng = np.random.default_rng(seed)

    def add(self, y, at=0.0, gain=1.0):
        i = int(at * SR)
        k = min(len(y), len(self.x) - i)
        if k > 0:
            self.x[i:i + k] += gain * y[:k]
        return self

    # --- materials ---
    def glass(self, note, at=0.0, gain=1.0, t60=0.6, bright=1.0, attack=0.002):
        """Small glass body: true octave, inharmonic sparkle that is gone at once."""
        f = N(note) if isinstance(note, str) else note
        return self.add(S.modal(f, t60 * 1.15, [
            (1, 1, t60), (S.cents(3), .3, t60 * .8), (2, .26 * bright, t60 * .5), (2.76, .10 * bright, t60 * .22),
            (4.1, .05 * bright, t60 * .14), (5.4, .03 * bright, t60 * .1)], SR, self.rng, attack), at, gain)

    def metal(self, f, at=0.0, gain=1.0, t60=0.08):
        return self.add(S.modal(f, t60 * 1.4, [(1, 1, t60), (1.58, .55, t60 * .7), (2.24, .35, t60 * .55), (2.92, .18, t60 * .4)],
                                SR, self.rng, 0.0012), at, gain)

    def thud(self, f, at=0.0, gain=1.0, t60=0.12):
        n = int(t60 * 1.6 * SR)
        t = np.arange(n) / SR
        y = np.sin(S.TAU * f * (t + 0.012 * (1 - np.exp(-t / 0.012)))) * np.exp(-6.91 * t / t60)
        y[:90] *= S.ramp(90)
        return self.add(S.fade_out(y, SR), at, gain)

    def tick(self, at=0.0, gain=1.0, lo=500, hi=2400, seconds=0.012):
        n = int(seconds * SR)
        y = S.band_noise(n, SR, lo, hi, self.rng) * np.exp(-5 * np.arange(n) / n)
        y[:40] *= S.ramp(40)
        return self.add(S.fade_out(y, SR, seconds / 3), at, gain)

    def breath(self, seconds, at=0.0, gain=1.0, lo=500, hi=2500, peak=0.4):
        n = int(seconds * SR)
        p = max(int(n * peak), 1)
        env = np.concatenate([S.ramp(p), S.ramp(n - p)[::-1] ** 1.5])
        return self.add(S.band_noise(n, SR, lo, hi, self.rng) * env, at, gain)

    def shimmer(self, notes, seconds, at=0.0, gain=1.0, grains=14, rise=True):
        """Granular sparkle: tiny soft sine grains on the scale."""
        for i in range(grains):
            u = (i + self.rng.uniform(0, .8)) / grains
            pick = int(np.clip((u if rise else 1 - u) * len(notes) + self.rng.uniform(-.8, .8), 0, len(notes) - 1))
            n = int(self.rng.uniform(.06, .14) * SR)
            t = np.arange(n) / SR
            y = np.sin(S.TAU * N(notes[pick]) * t) * S.ramp(n)[::-1] ** 2
            y[:200] *= S.ramp(200)
            self.add(y, at + u * seconds, gain * self.rng.uniform(.4, 1) * np.sin(np.pi * np.clip(u, .08, .95)) ** .5)
        return self

    def slide(self, a, b, seconds, at=0.0, gain=1.0, t60=0.5, move=0.35, arrive=False):
        """A pure tone travelling from one note to another. arrive: in phase at the end, so that tones that meet add up."""
        n = int((seconds + t60) * SR)
        t = np.arange(n) / SR
        u = np.clip(t / (seconds * move * 2), 0, 1)
        u = u * u * (3 - 2 * u)
        ph = S.TAU * np.cumsum(N(a) * (N(b) / N(a)) ** u) / SR
        ph -= ph[-1] if arrive else 0
        y = (np.sin(ph) + .16 * np.sin(2 * ph)) * np.exp(-6.91 * np.maximum(t - seconds * .4, 0) / t60)
        k = int(.018 * SR)
        y[:k] *= S.ramp(k)
        return self.add(S.fade_out(y, SR, .08), at, gain)

    def room(self, amount=0.25, t60=0.7):
        """Small bright room folded to mono."""
        ir = S.reverb_ir(SR, t60, .6, .006, 11).mean(axis=0)
        ir /= np.sqrt(np.sum(ir ** 2))
        self.x = self.x + amount * fftconvolve(self.x, ir)[:len(self.x)]
        return self

    def save(self, name, loudness):
        loudness += 4   # against music at -20 LUFS
        x = self.x - self.x.mean()
        x = S.sosfilt(S.butter(2, 90, 'high', fs=SR, output='sos'), x)
        x = S.sosfilt(S.butter(1, 9500, fs=SR, output='sos'), x)
        x[:30] *= S.ramp(30)
        S.fade_out(x, SR, min(.12, len(x) / SR * .3))
        x *= 10 ** ((loudness - S.peak_loudness(x, SR)) / 20)
        peak = S.true_peak(x)
        if peak > -2:
            x *= 10 ** ((-2 - peak) / 20)
        wavfile.write(OUT / f'{name}.wav', SR, np.round(x * 32767).astype(np.int16))


HIGH = ['D6', 'E6', 'F#6', 'A6', 'B6', 'D7']


def main():
    OUT.mkdir(parents=True, exist_ok=True)

    # Turn: heard thousands of times. A soft detent and a hint of glass, over in a tenth of a second.
    for i, (note, body) in enumerate((('D5', 205), ('E5', 218), ('A4', 196), ('F#5', 211))):
        Sound(.17, 10 + i).tick(0, .22, 500, 1900, .008).thud(body, .002, .55, .06).metal(760 + 35 * i, .003, .16, .035) \
            .glass(note, .010, .42, .11, .6).room(.12, .25).save(f'Turn_{i + 1}', -27)

    # Carry: lifted from the socket, a small upward breath. Drop: seated again, one step lower and rounder.
    for i, (a, b) in enumerate((('D5', 'A5'), ('E5', 'B5'))):
        Sound(.34, 20 + i).tick(0, .12, 500, 1800).breath(.2, 0, .10, 500, 1900, .5).glass(a, .004, .4, .2, .6) \
            .glass(b, .055, .5, .28, .6).room(.2, .4).save(f'Carry_{i + 1}', -25)
    for i, note in enumerate(('A4', 'B4', 'D5')):
        Sound(.34, 30 + i).tick(0, .2, 300, 1500, .010).thud(150 + 8 * i, .001, .9, .10).metal(610 + 25 * i, .002, .16, .05) \
            .glass(note, .006, .45, .24, .6).room(.18, .4).save(f'Drop_{i + 1}', -24)

    # Blocked: felt on wood. Says no without scolding.
    for i, f in enumerate((196, 185)):
        # Overtones at 400 to 600 Hz keep it audible on a phone speaker.
        Sound(.2, 40 + i).thud(f, 0, .8, .09).thud(f * 2.02, .001, .55, .07).thud(f * 3.1, .001, .22, .045).tick(0, .14, 300, 1100, .012) \
            .thud(f * .94, .07, .35, .07).thud(f * 1.9, .07, .25, .05).save(f'Blocked_{i + 1}', -27)

    # Undo: the turn played backwards, falling a step.
    for i, (a, b) in enumerate((('A5', 'E5'), ('B5', 'F#5'))):
        Sound(.36, 50 + i).breath(.12, 0, .10, 500, 1700, .85).glass(a, .03, .32, .16, .5, .012).glass(b, .095, .42, .24, .5, .008) \
            .room(.2, .4).save(f'Undo_{i + 1}', -26)

    # Light. BeamOn is a small bloom of air and grains; Merge gathers two notes into one; Split opens one into two.
    for i, root in enumerate(('D5', 'A5', 'F#5')):
        s = Sound(.6, 60 + i).breath(.4, 0, .05, 900, 3200, .35).shimmer(HIGH[i:i + 3], .24, .01, .10, 8)
        s.glass(root, .02, .45, .4, .7, .03).room(.35, .7).save(f'BeamOn_{i + 1}', -27)
    for i, (a, b, c) in enumerate((('F#5', 'B5', 'A5'), ('D5', 'A5', 'F#5'))):
        Sound(.95, 70 + i).slide(a, c, .28, 0, .4, .5, arrive=True).slide(b, c, .28, 0, .4, .5, arrive=True).glass(c, .2, .22, .6, .8, .02) \
            .shimmer(HIGH[1:4], .3, .15, .05, 7).room(.24, .8).save(f'Merge_{i + 1}', -24)
    for i, (a, b, c) in enumerate((('A5', 'F#5', 'D6'), ('F#5', 'D5', 'A5'))):
        Sound(.95, 80 + i).glass(a, 0, .5, .3, .9).slide(a, b, .28, .03, .38, .5).slide(a, c, .28, .03, .34, .5) \
            .shimmer(HIGH[2:5], .3, .1, .05, 7).room(.24, .8).save(f'Split_{i + 1}', -24)

    # TargetLit: a rising pentatonic phrase. The director counts from the end, so the last crystal is always the high D.
    phrase = ['A4', 'B4', 'D5', 'E5', 'F#5', 'A5', 'B5', 'D6']
    under = [None, None, 'A4', 'A4', 'D5', 'D5', 'F#5', 'A5']
    for i, (note, low) in enumerate(zip(phrase, under)):
        last = i == 7
        s = Sound(2.4 if last else 1.5, 90 + i)
        s.glass(note, 0, 1, 1.9 if last else 1.15, .8, .003).glass(N(note) / 2, .002, .30, .7, .3, .01)
        if low:
            s.glass(low, .015, .26, 1.0, .4, .01)
        if last:
            s.glass('F#5', .03, .30, 1.6, .4, .01).glass('D5', .045, .28, 1.8, .4, .01).shimmer(HIGH, .5, .05, .05, 14)
        s.room(.24, 1.1).save(f'TargetLit_{i + 1}', -21 if last else -22.5)

    # TargetLost: the light leaves, a soft sigh downwards.
    for i, (a, b) in enumerate((('A4', 'F#4'), ('B4', 'A4'))):
        Sound(.6, 100 + i).slide(a, b, .22, 0, .55, .28).breath(.3, 0, .06, 400, 1400, .2).room(.25, .5).save(f'TargetLost_{i + 1}', -27)

    # Solved: a warm D chord that blooms from the bottom up, with the light running over the top.
    s = Sound(4.2, 110)
    for k, (note, gain) in enumerate((('D3', .55), ('A3', .5), ('D4', .5), ('F#4', .45), ('A4', .42), ('E5', .22))):
        s.add(S.pad(N(note), 1.3, .9, s.rng, SR).mean(axis=0), .02 * k, gain * .55)
    for k, note in enumerate(('D4', 'A4', 'D5', 'F#5', 'A5', 'D6')):
        s.glass(note, .055 * k, .42 - .03 * k, 2.4, .7, .004)
    s.glass('F#6', .46, .10, 1.8, .4).shimmer(HIGH, .9, .25, .035, 20).room(.45, 1.9).save('Solved_1', -18.5)

    # Meta.
    for i, (note, up) in enumerate((('D5', 'A5'), ('E5', 'B5'), ('F#5', 'D6'))):
        Sound(1.8, 120 + i).tick(0, .10, 900, 2600, .006).glass(note, 0, .6, 1.2, 1).glass(up, .09, .6, 1.3, 1) \
            .shimmer(HIGH[2:], .5, .08, .05, 14).room(.28, 1.2).save(f'ShardLit_{i + 1}', -21.5)
    s = Sound(2.6, 130).breath(.34, 0, .16, 600, 2300, .45)
    for k, note in enumerate(('D4', 'B4', 'D5', 'F#5', 'A5')):
        s.add(S.pluck(N(note), 1, .8, s.rng, SR), .16 + .075 * k, .4)
    s.glass('A5', .5, .18, 1.6, .5).room(.4, 1.4).save('StoryCard_1', -21.5)
    Sound(1.5, 140).glass('E5', 0, .5, .8, .6, .01).glass('A5', .16, .55, 1.0, .6, .01).shimmer(HIGH[:3], .3, .2, .04, 6) \
        .room(.4, 1.0).save('Hint_1', -24)
    for i, note in enumerate(('A5', 'B5')):
        Sound(.11, 150 + i).tick(0, .14, 600, 2000, .006).glass(note, .001, .5, .07, .4).thud(320, 0, .3, .04).save(f'UiTap_{i + 1}', -28)
    Sound(.16, 160).tick(0, .12, 500, 1700, .006).glass('F#5', 0, .4, .07, .4).glass('D5', .035, .45, .10, .4).thud(260, 0, .3, .05) \
        .save('UiBack_1', -28)

    # ChapterDone: G to A to D, a real cadence, with the motif rising on top. The director dips the music under it.
    s = Sound(7.0, 170)
    chords = ((0, 1.0, ('G2', 'D3', 'B3', 'F#4')), (1.0, 1.0, ('A2', 'E3', 'A3', 'D4', 'G4')), (2.0, 2.6, ('D2', 'D3', 'A3', 'E4', 'F#4', 'A4')))
    for at, length, notes in chords:
        for k, note in enumerate(notes):
            s.add(S.pad(N(note), length, .8, s.rng, SR).mean(axis=0), at, .30)
            s.add(S.pluck(N(note), 1, .7, s.rng, SR), at + .035 * k, .30)
    for at, note in ((0, 'A4'), (.5, 'D5'), (1.0, 'E5'), (1.5, 'G5'), (2.0, 'F#5'), (2.5, 'A5'), (3.0, 'D6')):
        s.glass(note, at, .55, 2.0, .8)
    s.shimmer(HIGH, 1.6, 2.1, .04, 30).room(.45, 2.2).save('ChapterDone_1', -18.5)


    # Shatter: the glass of a solved crystal bursts. A crisp crack, then splinters that ring on the scale as they land.
    for i, root in enumerate(('D6', 'E6', 'F#6', 'B5')):
        s = Sound(1.5, 180 + i).tick(0, .36, 1200, 5000, .018).tick(.004, .16, 2200, 6500, .060).thud(240 + 20 * i, 0, .30, .06)
        s.glass(root, .001, .50, .5, 1.1, .001)
        for k in range(16):
            note = N(HIGH[int(s.rng.integers(0, 6))]) * (2 if s.rng.random() < .2 else 1)
            at = .012 + .62 * s.rng.random() ** 1.6
            s.glass(note, at, .20 * (1 - at) * s.rng.uniform(.5, 1), s.rng.uniform(.10, .32), 1.5, .001)
            s.tick(at, .03 * (1 - at), 2500, 6500, .006)
        s.room(.25, .9).save(f'Shatter_{i + 1}', -21.5)

    # Perfect: the last crystal in all colours. Six glasses up the chord, one for each ring, then falling glitter.
    s = Sound(2.4, 190)
    for i, note in enumerate(('D5', 'F#5', 'A5', 'D6', 'F#6', 'A6')):
        s.glass(note, .07 * i, .55 - .05 * i, 1.3, .7, .003)
    s.shimmer(HIGH, 1.3, .30, .11, 34, False).room(.45, 1.6).save('Perfect_1', -20.5)

    # Finale: the whole board breaks into light. A soft low bloom, a wave of glass running outwards, a chord that stays.
    s = Sound(4.2, 191).thud(73.4, 0, .9, .9).thud(110, .05, .5, .7).breath(1.5, 0, .10, 400, 2600, .35)
    for k in range(64):
        at = 1.5 * (k + s.rng.random()) / 64
        note = N(HIGH[int(s.rng.integers(0, 6))]) * (.5 if s.rng.random() < .4 else 1)
        s.glass(note, at, .22 * (1 - .45 * at) * s.rng.uniform(.4, 1), s.rng.uniform(.15, .45), 1.1, .001)
        s.tick(at, .025 * (1 - at / 2), 1800, 5500, .006)
    for i, note in enumerate(('D4', 'A4', 'D5', 'F#5', 'A5', 'D6')):
        s.glass(note, .55 + .13 * i, .42, 2.6, .35, .02)
    s.shimmer(HIGH, 1.8, 1.0, .07, 36).room(.5, 2.2).save('Finale_1', -19.0)


if __name__ == '__main__':
    main()
