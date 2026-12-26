"""Turns a written score (chords, melodies, layers) into a seamless stereo loop."""
import itertools
import zlib

import numpy as np
from scipy import fft as sfft

import synth as S

SR = 32000

QUALITIES = {
    # name: (essential intervals, optional intervals)
    '': ((0, 4, 7), ()), 'm': ((0, 3, 7), ()), 'add9': ((4, 7, 2), (0,)), 'maj7': ((4, 11), (7, 0)),
    'maj9': ((4, 11, 2), (7,)), 'm7': ((3, 10), (7, 0)), 'm9': ((3, 10, 2), (7,)), 'sus4': ((0, 5, 7), ()),
    'sus2': ((0, 2, 7), ()), '7sus4': ((5, 10), (7, 0)), '7': ((4, 10), (7, 0)), '9sus4': ((5, 10, 2), (7,)),
}


def parse_chord(name):
    upper, _, low = name.partition('/')
    k = 2 if len(upper) > 1 and upper[1] in '#b' else 1
    root = S.midi(upper[:k] + '0') % 12
    ess, opt = QUALITIES[upper[k:]]
    bass = S.midi(low + '0') % 12 if low else root
    return bass, [(root + i) % 12 for i in ess], [(root + i) % 12 for i in opt]


def voice(chords, avoid, lo, hi, size=4):
    """Pick the chain of voicings with the least movement, also from the last chord back to the first.
    avoid: per bar, pitch classes that would grind a semitone under the tune."""
    options = []
    for name, bad in zip(chords, avoid):
        _, ess, opt = parse_chord(name)
        ess, opt = [p for p in ess if p not in bad], [p for p in opt if p not in bad]
        found = []
        notes = [m for m in range(lo, hi + 1) if m % 12 in ess + opt]
        for v in itertools.combinations(notes, size):
            pcs = {m % 12 for m in v}
            gaps = np.diff(v)
            if not set(ess) <= pcs or min(gaps) < 2 or max(gaps) > 9 or gaps[0] < 3:
                continue
            if any(b - a == 13 for a, b in itertools.combinations(v, 2)):
                continue
            found.append((v, 1.5 * np.sum(gaps == 2) + 4.0 * (size - len(pcs)) + 0.12 * abs(np.mean(v) - (lo + hi) / 2)))
        if not found:
            raise ValueError(f'no voicing for {name}')
        options.append(found)
    def move(a, b):
        steps = [abs(x - y) for x, y in zip(a, b)]
        return sum(steps) + 0.6 * max(steps) + (1.8 if a[-1] == b[-1] else 0)   # the top voice should sing

    best = None
    for first in sorted(options[0], key=lambda o: o[1])[:8]:
        cost, back = {first[0]: first[1]}, []
        for opts in options[1:]:
            new, link = {}, {}
            for v, c in opts:
                p = min(cost, key=lambda q: cost[q] + move(q, v))
                new[v], link[v] = cost[p] + move(p, v) + c, p
            back.append(link)
            cost = new
        end = min(cost, key=lambda q: cost[q] + move(q, first[0]))
        total = cost[end] + move(end, first[0])
        if best is None or total < best[0]:
            path = [end]
            for link in reversed(back):
                path.append(link[path[-1]])
            best = (total, path[::-1])
    return best[1]


class Score:
    def __init__(self, name, title, bpm, beats, chords, seed=None, t60=3.6, bright=0.5, register=(53, 74), voices=4):
        self.name, self.title, self.bpm, self.beats = name, title, bpm, beats
        self.chords = chords.replace('|', ' ').split()
        self.bars = len(self.chords)
        self.n = sfft.next_fast_len(int(round(self.bars * beats * 60 / bpm * SR)), real=True)
        self.beat = self.n / SR / (self.bars * beats)
        self.seed = zlib.crc32(name.encode()) if seed is None else seed
        self.t60, self.bright = t60, bright
        self.register, self.voices = register, voices
        self.voicing = None   # known once every tune is written
        self.tunes = []       # (beat, beats, midi) of all melodies
        self.plan = []        # layers to play, in order
        self.layers = []      # (label, target loudness, reverb, echo, stem)
        self.notes = []       # (layer, start beat, beats, midi) for checks
        self.count = 0

    def rng(self):
        self.count += 1
        return np.random.default_rng([self.seed, self.count])

    def _stem(self, label, inst, events, level, reverb, echo, human=0.010):
        """events: (beat, beats, midi, velocity, pan)"""
        rng, buf = self.rng(), np.zeros((2, self.n))
        for beat, beats, m, vel, pan in events:
            y = inst(S.hz(m), beats * self.beat, vel * rng.uniform(0.92, 1.0), rng, SR)
            if y.ndim == 1:
                a = (pan + 1) * np.pi / 4
                y = np.outer([np.cos(a), np.sin(a)], y)
            S.add_wrapped(buf, y, int((beat * self.beat + rng.uniform(0, human)) * SR))
            self.notes.append((label, beat, beats, m))
        self.layers.append((label, level, reverb, echo, buf))

    def _later(self, play, *args):
        self.plan.append((play, args))

    def perform(self):
        avoid = [set() for _ in self.chords]
        for beat, beats, m in self.tunes:
            if beats >= 1:
                for bar in range(int(beat // self.beats), int((beat + beats - 1e-6) // self.beats) + 1):
                    avoid[bar % self.bars].add((m - 1) % 12)
        self.voicing = voice(self.chords, avoid, *self.register, self.voices)
        for play, args in self.plan:
            play(*args)

    # --- layers --------------------------------------------------------------------------------------

    def pad(self, bars, inst=S.pad, level=-24, reverb=0.5, shift=0, voices=None, label='pad', vel=1.0):
        self._later(self._pad, bars, inst, level, reverb, shift, voices, label, vel)

    def _pad(self, bars, inst, level, reverb, shift, voices, label, vel):
        """Held chords; a voice that keeps its note is tied over instead of struck again."""
        events, open_ = [], {}
        bars = list(bars)
        for i, bar in enumerate(bars):
            v = self.voicing[bar][-voices:] if voices else self.voicing[bar]
            joined = i > 0 and bars[i - 1] == bar - 1
            now = {}
            for m in v:
                if any(abs(n - m - shift) == 1 and d >= 1 and b < (bar + 1) * self.beats and b + d > bar * self.beats
                       for b, d, n in self.tunes):
                    continue
                if joined and m in open_ and open_[m][1] < 2 * self.beats:
                    open_[m][1] += self.beats
                    now[m] = open_[m]
                else:
                    now[m] = [bar * self.beats, self.beats, m + shift, vel, 0]
                    events.append(now[m])
            open_ = now
        self._stem(label, inst, [tuple(e) for e in events], level, reverb, 0, 0.03)

    def bass(self, bars, pattern=((0, None),), level=-26, inst=S.bass, lowest=33, reverb=0.12, label='bass'):
        """pattern: (beat, beats or None for the bar, 7 for the chord note nearest a fifth above)"""
        self._later(self._bass, bars, pattern, level, inst, lowest, reverb, label)

    def _bass(self, bars, pattern, level, inst, lowest, reverb, label):
        events, last = [], 40
        for bar in bars:
            pc = parse_chord(self.chords[bar])[0]
            m = min((n for n in range(lowest, 51) if n % 12 == pc), key=lambda n: abs(n - last) + 0.5 * abs(n - 41))
            last = m
            tones = {v % 12 for v in self.voicing[bar]}
            fifth = min((i for i in (7, 8, 5, 9, 12) if i == 12 or (m + i) % 12 in tones and (m + i + 1) % 12 not in tones))
            fifth = 7 if (m + 7) % 12 in tones and (m + 8) % 12 not in tones else fifth
            for step in pattern:
                at, length = step[0], step[1] or self.beats
                up = fifth if len(step) > 2 and step[2] else 0
                events.append((bar * self.beats + at, length, m + up, 1 if at == 0 else .75, 0))
        self._stem(label, inst, events, level, reverb, 0)

    def arp(self, bars, pattern, step, inst=S.pluck, level=-28, reverb=0.35, echo=0.0, shift=0, spread=0.5, label='arp',
            accent=(1, .7, .82, .66)):
        """pattern: indices into the chord voicing, 4 and up mean the next octave, None rests."""
        self._later(self._arp, bars, pattern, step, inst, level, reverb, echo, shift, spread, label, accent)

    def _arp(self, bars, pattern, step, inst, level, reverb, echo, shift, spread, label, accent):
        events, k = [], 0
        for bar in bars:
            v = self.voicing[bar]
            swell = 0.72 + 0.28 * np.sin(np.pi * ((bar % 8) + 0.5) / 8)   # eight bar breath
            t = 0
            while t < self.beats - 1e-6:
                p = pattern[k % len(pattern)]
                if p is not None:
                    m = v[p % 4 + len(v) - 4] + 12 * (p // 4) + shift
                    pan = spread * np.sin(0.9 * p + 0.35 * k)
                    phrase = 0.82 + 0.18 * np.sin(np.pi * (t / self.beats))
                    events.append((bar * self.beats + t, step * 1.5, m, 0.75 * swell * phrase * accent[k % len(accent)], pan))
                t += step
                k += 1
            k = 0 if len(pattern) * step >= self.beats - 1e-6 else k
        self._stem(label, inst, events, level, reverb, echo)

    def parse(self, bar, text):
        """'A4/1 r/1 B4/2 | ...' -> (beat, beats, midi)"""
        out = []
        for i, chunk in enumerate(text.split('|')):
            t = 0.0
            for token in chunk.split():
                name, length = token.split('/')
                if name != 'r':
                    out.append(((bar + i) * self.beats + t, float(length), S.midi(name)))
                t += float(length)
            if abs(t - self.beats) > 1e-6:
                raise ValueError(f'{self.name}: bar {bar + i} has {t} beats: {chunk}')
        return out

    def melody(self, bar, text, inst=S.piano, level=-21, reverb=0.4, echo=0.0, pan=0.0, shift=0, label='melody', vel=0.8, ring=1.0,
               glide=None):
        notes = self.parse(bar, text)
        self.tunes += notes
        self._later(self._melody, notes, inst, level, reverb, echo, pan, shift, label, vel, ring, glide)

    def _melody(self, notes, inst, level, reverb, echo, pan, shift, label, vel, ring, glide):
        top = max(n[2] for n in notes)
        shaped = []
        for i, (beat, beats, m) in enumerate(notes):
            v = vel * (0.80 + 0.20 * (1 - (top - m) / 14)) * (1.0 if beat % self.beats == 0 else 0.92)
            shaped.append((beat, beats * ring, m + shift, float(np.clip(v, 0.2, 1)), pan))
        if glide is None:
            self._stem(label, inst, shaped, level, reverb, echo, 0.014)
        else:
            first = shaped[0][0]
            seq = [((b - first) * self.beat, d * self.beat, m, v) for b, d, m, v, _ in shaped]
            y = S.line(seq, seq[-1][0] + seq[-1][1], self.rng(), SR, glide)
            buf = np.zeros((2, self.n))
            a = (pan + 1) * np.pi / 4
            S.add_wrapped(buf, np.outer([np.cos(a), np.sin(a)], y), int(first * self.beat * SR))
            self.notes += [(label, b, d, m) for b, d, m, _, _ in shaped]
            self.layers.append((label, level, reverb, echo, buf))

    def air(self, level=-44, lo=300, hi=1800, waves=3):
        """Quiet moving breath of the room; its swells fit the loop exactly."""
        self._later(self._air, level, lo, hi, waves)

    def _air(self, level, lo, hi, waves):
        rng = self.rng()
        t = np.arange(self.n) / self.n
        x = S.shape_loop(rng.standard_normal((2, self.n)), SR, lambda f: S.highpass(lo)(f) * S.lowpass(hi, 2)(f))
        x *= 0.6 + 0.4 * np.sin(S.TAU * (waves * t + rng.uniform()))
        self.layers.append(('air', level, 0.3, 0, x))

    # --- mix ------------------------------------------------------------------------------------------

    def render(self, target=-20.0, ceiling_db=-2.0, echo_beats=0.75, echo_feedback=0.45, presence=-24.0):
        self.perform()
        dry, wet, bounce = (np.zeros((2, self.n)) for _ in range(3))
        for label, level, reverb, echo, stem in self.layers:
            g = 10 ** ((level - S.lufs(stem, SR)) / 20)
            low = 170 if label != 'bass' else 30
            stem = S.shape_loop(stem, SR, S.highpass(low if label != 'pad' else 110)) * g
            dry += stem
            wet += reverb * stem
            bounce += echo * stem
        if np.any(bounce):
            e = S.convolve_loop(bounce, S.echo_ir(SR, echo_beats * self.beat, echo_feedback))
            dry += e
            wet += 0.4 * e
        wet = S.shape_loop(wet, SR, S.highpass(160))
        mix = dry + 1.25 * S.convolve_loop(wet, S.reverb_ir(SR, self.t60, self.bright, seed=self.seed))
        # Soft tone: gentle dip where ears tire (around 3 kHz), nothing below 32 Hz.
        # Less low-mid weight: it muddies headphones and is lost on a phone speaker anyway.
        dip = lambda f: (1 - 0.22 * np.exp(-(np.log2(np.maximum(f, 1) / 3200) / 0.8) ** 2)) \
            * (1 - 0.32 * np.exp(-(np.log2(np.maximum(f, 1) / 210) / 0.75) ** 2))
        mix = S.shape_loop(mix, SR, lambda f: S.highpass(32, 3)(f) * S.lowpass(12500, 3)(f) * dip(f))
        # Bring every piece to the same brightness, so chapters differ by notes and not by dullness.
        for _ in range(3):
            f = sfft.rfftfreq(self.n, 1 / SR)
            p = np.sum(np.abs(sfft.rfft(mix, axis=1)) ** 2, axis=0)
            have = 10 * np.log10(np.sum(p[(f > 2000) & (f < 5000)]) / np.sum(p))
            lift = 10 ** (np.clip(presence - have, -4, 5) / 20)
            mix = S.shape_loop(mix, SR, lambda f: 1 + (lift - 1) / (1 + (1500 / np.maximum(f, 1)) ** 3))
        mix -= mix.mean(axis=1, keepdims=True)
        for _ in range(3):
            mix *= 10 ** ((target - S.lufs(mix, SR)) / 20)
            if S.true_peak(mix) > ceiling_db:
                mix = S.limit(mix, 10 ** ((ceiling_db - 0.3) / 20))
        return mix

    # --- checks ---------------------------------------------------------------------------------------

    def clashes(self):
        """Written melody notes of a beat or more against the chord: a minor ninth above a chord tone grates."""
        out = []
        for label, beat, beats, m in self.notes:
            if label.startswith(('pad', 'arp', 'bass')) or beats < 1:
                continue
            bar = int(beat // self.beats) % self.bars
            b, ess, opt = parse_chord(self.chords[bar])
            pcs = {b, *ess, *opt}
            if m % 12 not in pcs and (m - 1) % 12 in pcs:
                out.append((label, bar + 1, beat % self.beats + 1, beats, m, self.chords[bar], 'semitone above chord tone'))
            elif m % 12 not in pcs and beats >= 2 and (m + 1) % 12 in {b, *ess}:
                out.append((label, bar + 1, beat % self.beats + 1, beats, m, self.chords[bar], 'semitone below chord tone'))
        for i, a in enumerate(self.notes):
            for c in self.notes[i + 1:]:
                if a[0].startswith('arp') or c[0].startswith('arp') or a[0] == c[0]:
                    continue
                over = min(a[1] + a[2], c[1] + c[2]) - max(a[1], c[1])
                if over >= 1 and abs(a[3] - c[3]) in (1, 13):
                    out.append((a[0], c[0], int(max(a[1], c[1]) // self.beats) + 1, 'interval', a[3], c[3], over))
        return out
