"""Small offline synthesiser: instruments, circular effects, loudness. numpy + scipy only."""
import numpy as np
from scipy import fft as sfft
from scipy.signal import bilinear, butter, lfilter, resample_poly, sosfilt

TAU = 2 * np.pi
NAMES = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}


def midi(name):
    """'F#5' -> 78"""
    pc = NAMES[name[0]] + name.count('#') - name[1:].count('b')
    return pc + 12 * (int(name.lstrip('ABCDEFG#b')) + 1)


def hz(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def cents(c):
    return 2 ** (c / 1200)


def ramp(n):
    """Raised cosine 0 to 1."""
    return 0.5 - 0.5 * np.cos(np.pi * np.arange(n) / max(n, 1))


def asr(n, sr, attack, release):
    e = np.ones(n)
    a, r = min(int(attack * sr), n), min(int(release * sr), n)
    e[:a] *= ramp(a)
    if r:
        e[n - r:] *= ramp(r)[::-1]
    return e


def fade_out(x, sr, seconds=0.02):
    n = min(int(seconds * sr), x.shape[-1])
    x[..., -n:] *= ramp(n)[::-1]
    return x


def band_noise(n, sr, lo, hi, rng, order=2):
    pad = int(0.05 * sr)
    x = rng.standard_normal(n + pad)
    sos = butter(order, [lo, min(hi, sr * 0.47)], 'band', fs=sr, output='sos')
    return sosfilt(sos, x)[pad:]


# --- instruments: (f, dur, vel, rng, sr) -> mono, or (2, n) when naturally wide --------------------

def modal(f, seconds, modes, sr, rng, attack=0.002):
    """Struck object: modes are (ratio, amplitude, t60 seconds)."""
    n = int(seconds * sr)
    t = np.arange(n) / sr
    y = np.zeros(n)
    for ratio, amp, t60 in modes:
        fr = f * ratio
        if fr < sr * 0.45:
            y += amp * np.exp(-6.91 * t / t60) * np.sin(TAU * fr * t + rng.uniform(0, 0.6))
    a = int(attack * sr)
    y[:a] *= ramp(a)
    return fade_out(y, sr, min(0.25, seconds / 4))


def bell(f, dur, vel, rng, sr):
    """Glass bell. The octave and twelfth are true, so it reads as in tune; only faint high modes are inharmonic."""
    k = (440 / f) ** 0.4
    b = 0.5 + 0.5 * vel
    return vel * modal(f, 4.2 * k + 0.5, [
        (1, 1, 4.0 * k), (cents(2.5), .35, 3.4 * k), (2, .34 * b, 2.2 * k), (3, .10 * b, 1.3 * k),
        (4.16, .07 * b, .7 * k), (5.43, .035 * b, .35 * k)], sr, rng, 0.004)


def kalimba(f, dur, vel, rng, sr):
    k = (330 / f) ** 0.5
    y = modal(f, 1.9 * k + 0.3, [(1, 1, 1.8 * k), (2, .16, .9 * k), (3, .05, .5 * k), (5.9, .05 * vel, .09), (6.3, .03 * vel, .06)],
              sr, rng, 0.003)
    m = int(0.02 * sr)
    y[:m] += 0.10 * vel * band_noise(m, sr, 300, 1400, rng) * ramp(m)[::-1]
    return vel * y


def pluck(f, dur, vel, rng, sr):
    """Soft nylon harp: harmonics die faster the higher they are; the pluck point leaves its comb in the spectrum."""
    seconds = min(3.2, 2.6 * (220 / f) ** 0.4 + 0.4)
    modes = []
    for h in range(1, 13):
        if h * f > 5200:
            break
        amp = abs(np.sin(np.pi * h * 0.29)) / h ** (1.75 - 0.35 * vel)
        modes.append((h * np.sqrt(1 + 6e-5 * h * h), amp, seconds * 0.95 / (1 + 0.38 * (h - 1))))
    return vel * modal(f, seconds, modes, sr, rng, 0.003)


def piano(f, dur, vel, rng, sr):
    """Felt piano: two slightly apart strings, quick then slow decay, muted hammer."""
    seconds = min(5.5, dur + 1.6)
    n = int(seconds * sr)
    t = np.arange(n) / sr
    y = np.zeros(n)
    for h in range(1, 11):
        fh = f * h * np.sqrt(1 + 1.6e-4 * h * h)
        if fh > 4200:
            break
        amp = np.exp(-0.62 * (h - 1) * (1.25 - 0.45 * vel)) * (0.9 if h > 1 else 1)
        k = (260 / f) ** 0.45
        env = 0.6 * np.exp(-t * (1.9 + 0.7 * h) / k) + 0.4 * np.exp(-t * (0.45 + 0.28 * h) / k)
        ph = rng.uniform(0, 0.5)
        y += amp * env * (np.sin(TAU * fh * t + ph) + 0.55 * np.sin(TAU * fh * cents(1.4) * t + ph))
    m = int(0.03 * sr)
    y[:m] += 0.16 * vel * band_noise(m, sr, 120, 700, rng) * ramp(m)[::-1]
    a = int(0.005 * sr)
    y[:a] *= ramp(a)
    damp = int(dur * sr)
    if damp < n:
        y[damp:] *= np.exp(-np.arange(n - damp) / sr / 0.45)
    return vel * fade_out(y, sr, 0.3)


def bass(f, dur, vel, rng, sr):
    """Round bass whose second to fourth harmonics carry the line on a phone speaker."""
    n = int((dur + 0.5) * sr)
    t = np.arange(n) / sr
    bright = 0.35 + 0.65 * np.exp(-t / 0.9)
    y = np.sin(TAU * f * t)
    for h, a in ((2, .5), (3, .24), (4, .11), (5, .05)):
        y += a * bright * np.sin(TAU * h * f * t + 0.3 * h)
    return vel * y * asr(n, sr, 0.05, 0.6) * (0.55 + 0.45 * np.exp(-t / 1.6))


def _pad(f, dur, vel, rng, sr, weight, voices=3, spread=4.5, attack=1.3, release=2.2, vib=0.0, width=0.75):
    n = int((dur + release) * sr)
    t = np.arange(n) / sr
    out = np.zeros((2, n))
    grid = np.linspace(0, n / sr, 64)
    swell = 0.5 - 0.5 * np.cos(TAU * np.clip(grid / (dur + release), 0, 1))
    for v in range(voices):
        pos = 0 if voices == 1 else 2 * v / (voices - 1) - 1
        fv = f * cents(pos * spread + rng.uniform(-0.6, 0.6))
        phase = TAU * fv * t
        if vib:
            rate = rng.uniform(4.3, 5.2)
            phase = phase + fv * (cents(vib) - 1) / rate * np.sin(TAU * rate * t + rng.uniform(0, TAU)) * np.clip(t / 1.5, 0, 1)
        trem = 1 + 0.10 * np.sin(TAU * rng.uniform(0.07, 0.16) * t + rng.uniform(0, TAU))
        y = np.zeros(n)
        for h in range(1, 25):
            if h * f > sr * 0.42:
                break
            env = weight(h, h * f, swell)
            if np.max(env) < 1e-3:
                continue
            env = np.broadcast_to(env, grid.shape)
            y += np.interp(t, grid, env) * np.sin(h * phase + rng.uniform(0, TAU))
        y *= trem
        a = (pos * width + 1) * np.pi / 4
        out += np.outer([np.cos(a), np.sin(a)], y)
    return vel * out * asr(n, sr, min(attack, dur * 0.6), release) / voices


def pad(f, dur, vel, rng, sr):
    """Warm analogue style pad that opens a little and closes again within each note."""
    return _pad(f, dur, vel, rng, sr, lambda h, fh, s: h ** -1.15 * np.exp(-(fh / (800 + 900 * s)) ** 1.5))


def glass(f, dur, vel, rng, sr):
    """Glass harmonica: almost pure, bowed."""
    amps = {1: 1, 2: .22, 3: .09, 4: .03}
    return _pad(f, dur, vel, rng, sr, lambda h, fh, s: amps.get(h, 0) * (0.8 + 0.2 * s), 2, 2.2, 0.7, 1.6, 4, 0.5)


def choir(f, dur, vel, rng, sr):
    """Wordless 'oo' opening towards 'ah'."""
    def weight(h, fh, s):
        g = lambda c, w: np.exp(-((fh - c) / w) ** 2)
        oo = g(330, 190) + 0.30 * g(820, 170) + 0.03 * g(2400, 300)
        ah = 0.9 * g(620, 260) + 0.45 * g(1080, 200) + 0.06 * g(2500, 350)
        return (oo * (1 - 0.6 * s) + ah * 0.6 * s + 0.12 * np.exp(-fh / 500)) * h ** -0.35
    return _pad(f, dur, vel, rng, sr, weight, 4, 7, 1.1, 1.9, 13, 0.85)


def line(notes, total, rng, sr, glide=0.09, breath=0.03):
    """One singing voice that slides between pitches. notes: (start, dur, midi, vel) in seconds."""
    n = int((total + 1.2) * sr)
    f = np.full(n, float(notes[0][2]))
    amp = np.zeros(n)
    for start, dur, m, vel in notes:
        a, k = int(start * sr), int(dur * sr)
        f[a:] = m
        amp[a:a + k] = vel * asr(k, sr, 0.14, 0.10) * (1 - 0.25 * np.linspace(0, 1, k))
    g = max(int(glide * sr), 3)
    win = ramp(g) * ramp(g)[::-1]
    win /= win.sum()
    f = sfft.irfft(sfft.rfft(np.pad(f, (g, g), 'edge'), n + 3 * g) * sfft.rfft(win, n + 3 * g), n + 3 * g)[g + g // 2:][:n]
    s = int(0.11 * sr)
    w2 = ramp(s) * ramp(s)[::-1]
    w2 /= w2.sum()
    amp = np.maximum(sfft.irfft(sfft.rfft(amp, n + s) * sfft.rfft(w2, n + s), n + s)[s // 2:][:n], 0)
    t = np.arange(n) / sr
    vib = 0.055 * np.sin(TAU * 4.7 * t) * np.clip(sfft.irfft(sfft.rfft(amp, n) * np.exp(-1j * TAU * sfft.rfftfreq(n) * 0.25 * sr), n), 0, 1)
    ph = TAU * np.cumsum(hz(f + vib)) / sr
    y = np.sin(ph) + 0.26 * amp * np.sin(2 * ph + .4) + 0.13 * amp * np.sin(3 * ph) + 0.03 * np.sin(4 * ph)
    return amp * (y + breath * band_noise(n, sr, 700, 2600, rng))


# --- effects on a loop: everything is circular, so tails wrap round and the seam does not exist ------

def add_wrapped(buf, y, start):
    """Mix y into the circular buffer at sample start."""
    n, m = buf.shape[1], y.shape[-1]
    y = np.broadcast_to(y, (2, m))
    pos, done = start % n, 0
    while done < m:
        k = min(n - pos, m - done)
        buf[:, pos:pos + k] += y[:, done:done + k]
        done += k
        pos = 0


def convolve_loop(x, ir):
    n = x.shape[1]
    if ir.shape[1] > n:
        ir = ir[:, :n]
    return sfft.irfft(sfft.rfft(x, n, axis=1) * sfft.rfft(ir, n, axis=1), n, axis=1)


def shape_loop(x, sr, gain_of_f):
    """Zero phase EQ on the loop."""
    n = x.shape[1]
    return sfft.irfft(sfft.rfft(x, n, axis=1) * gain_of_f(sfft.rfftfreq(n, 1 / sr)), n, axis=1)


def highpass(fc, order=2):
    return lambda f: 1 / np.sqrt(1 + (fc / np.maximum(f, 1e-3)) ** (2 * order))


def lowpass(fc, order=1):
    return lambda f: 1 / np.sqrt(1 + (f / fc) ** (2 * order))


def reverb_ir(sr, t60=3.5, bright=0.5, predelay=0.025, seed=7, seconds=None):
    """Hall: decorrelated noise in bands, each with its own decay (air eats the highs), eased in, sparse early taps."""
    rng = np.random.default_rng(seed)
    n = int((seconds or t60 * 1.25) * sr)
    t = np.arange(n) / sr
    out = np.zeros((2, n))
    common = rng.standard_normal(n)
    noise = [0.45 * common + 0.89 * rng.standard_normal(n) for _ in range(2)]
    edges = [90, 250, 500, 1000, 2000, 4000, 8000]
    for i in range(len(edges) - 1):
        mid = np.sqrt(edges[i] * edges[i + 1])
        rt = t60 * (1.0 if mid < 900 else (900 / mid) ** (0.75 - 0.4 * bright))
        level = 1.0 if mid < 1500 else (1500 / mid) ** (1.0 - 0.6 * bright)
        sos = butter(2, [edges[i], min(edges[i + 1], sr * 0.46)], 'band', fs=sr, output='sos')
        for c in range(2):
            out[c] += level * sosfilt(sos, noise[c]) * np.exp(-6.91 * t / rt)
    ease = int(0.06 * sr)
    out[:, :ease] *= ramp(ease)
    for c in range(2):
        for _ in range(9):
            out[c, int(rng.uniform(0.004, 0.07) * sr)] += rng.choice([-1, 1]) * rng.uniform(0.6, 1.6)
    out = np.concatenate([np.zeros((2, int(predelay * sr))), out], axis=1)
    fade_out(out, sr, 0.3)
    return out / np.sqrt(np.sum(out ** 2, axis=1, keepdims=True))


def echo_ir(sr, seconds, feedback=0.45, taps=7):
    """Ping-pong echo that darkens with every bounce."""
    step, tail = int(seconds * sr), int(0.05 * sr)
    out = np.zeros((2, step * taps + tail))
    pulse = np.zeros(tail)
    pulse[0] = 1
    b, a = butter(1, 2600, fs=sr)
    for i in range(taps):
        pulse = lfilter(b, a, pulse)
        at = step * (i + 1)
        out[i % 2, at:at + tail] += 0.92 * feedback ** (i + 1) * pulse
        out[1 - i % 2, at:at + tail] += 0.38 * feedback ** (i + 1) * pulse
    return out


# --- measurement ------------------------------------------------------------------------------------

def _k_weight(x, sr):
    """ITU-R BS.1770 pre-filter and RLB high-pass from their analogue prototypes, valid for any rate."""
    f0, g, q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    k = np.tan(np.pi * f0 / sr)
    vh = 10 ** (g / 20)
    vb = vh ** 0.4996667741545416
    a0 = 1 + k / q + k * k
    b = np.array([vh + vb * k / q + k * k, 2 * (k * k - vh), vh - vb * k / q + k * k]) / a0
    a = np.array([1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0])
    x = lfilter(b, a, x)
    f0, q = 38.13547087602444, 0.5003270373238773
    k = np.tan(np.pi * f0 / sr)
    a0 = 1 + k / q + k * k
    return lfilter([1, -2, 1], [1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0], x)


def block_loudness(x, sr, window=0.4, hop=0.1):
    x = np.atleast_2d(x)
    w, h = int(window * sr), int(hop * sr)
    if x.shape[1] < w:
        x = np.pad(x, ((0, 0), (0, w - x.shape[1])))
    p = np.sum(_k_weight(x, sr) ** 2, axis=0)
    c = np.concatenate([[0], np.cumsum(p)])
    i = np.arange(0, x.shape[1] - w + 1, h)
    return (c[i + w] - c[i]) / w


def lufs(x, sr):
    """Integrated, gated loudness."""
    p = block_loudness(x, sr)
    p = p[p > 10 ** ((-70 + 0.691) / 10)]
    if not len(p):
        return -99.0
    p = p[p > np.mean(p) * 0.1]
    return -0.691 + 10 * np.log10(np.mean(p))


def peak_loudness(x, sr, window=0.1):
    """Loudest 100 ms, K-weighted: a fair scale for short effects."""
    return -0.691 + 10 * np.log10(np.max(block_loudness(x, sr, window, 0.01)) + 1e-12)


def true_peak(x):
    return 20 * np.log10(np.max(np.abs(resample_poly(np.atleast_2d(x), 4, 1, axis=1))) + 1e-12)


def limit(x, ceiling):
    """Look-ahead peak control: smooth circular gain, no added distortion."""
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    p = np.max(np.abs(x), axis=0)
    g = np.minimum(1, ceiling / np.maximum(p, 1e-9))
    w = 1201
    g = minimum_filter1d(g, w, mode='wrap')
    g = uniform_filter1d(uniform_filter1d(g, w // 2, mode='wrap'), w // 2, mode='wrap')
    return x * g
