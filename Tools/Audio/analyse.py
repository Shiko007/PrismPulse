"""python3 Tools/Audio/analyse.py [--pictures folder] [name filter]   Measures every WAV and flags what sounds wrong on paper."""
import sys
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import find_peaks, stft

import synth as S

ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Game/Audio'
SCALE = {2, 4, 6, 9, 11}          # D E F# A B
SEVEN = SCALE | {1, 7, 8}         # C# G G# as the harmony allows


def load(path):
    sr, x = wavfile.read(path)
    return sr, np.atleast_2d((x / 32768.0).T)


def spectrum(x, sr):
    f = np.fft.rfftfreq(x.shape[1], 1 / sr)
    return f, np.sum(np.abs(np.fft.rfft(x, axis=1)) ** 2, axis=0)


def share(f, p, lo, hi):
    return 10 * np.log10(np.sum(p[(f >= lo) & (f < hi)]) / np.sum(p) + 1e-12)


def out_of_scale(x, sr, allowed):
    """Energy of spectral peaks 200 to 1600 Hz that sit more than 35 cents from an allowed note, in dB."""
    f, p = spectrum(x, sr)
    ok = (f > 200) & (f < 1600)
    m = 69 + 12 * np.log2(np.maximum(f, 1) / 440)
    near = np.round(m)
    good = (np.abs(m - near) < 0.35) & np.isin(near.astype(int) % 12, list(allowed))
    return 10 * np.log10(np.sum(p[ok & ~good]) / np.sum(p[ok]) + 1e-12)


def music(path):
    sr, x = load(path)
    n = x.shape[1]
    f, p = spectrum(x, sr)
    mono = x.mean(axis=0)
    flags = []
    # Seam: the step across the loop point against ordinary steps, and the spectrum either side of it.
    step = np.max(np.abs(x[:, 0] - x[:, -1]))
    usual = np.percentile(np.abs(np.diff(x, axis=1)), 99)
    ring = np.concatenate([x[:, -sr:], x[:, :sr]], axis=1).mean(axis=0)
    _, _, z = stft(ring, sr, nperseg=1024, noverlap=768)
    hf = np.sum(np.abs(z[int(6000 / sr * 1024):]) ** 2, axis=0)
    centre = len(hf) // 2
    _, _, z = stft(mono, sr, nperseg=1024, noverlap=768)
    hf_all = np.sum(np.abs(z[int(6000 / sr * 1024):]) ** 2, axis=0)
    click = 10 * np.log10(np.max(hf[centre - 3:centre + 4]) / (np.percentile(hf_all, 99) + 1e-15))
    block = 10 * np.log10(S.block_loudness(x, sr, 3.0, 1.0)) - .691
    mid, side = np.mean(mono ** 2), np.mean(((x[0] - x[1]) / 2) ** 2)
    fold = S.lufs(np.stack([mono, mono]), sr) - S.lufs(x, sr)
    _, _, z = stft(mono, sr, nperseg=2048, noverlap=1536)
    flux = np.sum(np.maximum(np.diff(np.log1p(300 * np.abs(z[12:320])), axis=1), 0), axis=0)
    onsets = len(find_peaks(flux, height=2.5 * np.median(flux), distance=5)[0]) / (n / sr)
    row = dict(sec=n / sr, LUFS=S.lufs(x, sr), dBTP=S.true_peak(x), quiet=block.min(), loud=block.max(),
               centroid=np.sum(f * p) / np.sum(p), low=share(f, p, 20, 200), harsh=share(f, p, 2000, 5000), top=share(f, p, 5000, 16000),
               off=out_of_scale(x, sr, SEVEN), side=10 * np.log10(side / mid), fold=fold, seam=step / usual, click=click, onsets=onsets,
               dc=np.max(np.abs(x.mean(axis=1))))
    if row['seam'] > 1.5 or click > 6: flags.append('SEAM')
    if abs(row['LUFS'] + 20) > .5: flags.append('LOUDNESS')
    if row['dBTP'] > -1.5: flags.append('PEAK')
    if row['harsh'] > -18: flags.append('HARSH')
    if row['off'] > -15: flags.append('PITCH')
    if fold < -4 or row['side'] > -2: flags.append('MONO')
    if row['quiet'] < -34: flags.append('HOLE')
    if row['dc'] > 1e-3: flags.append('DC')
    return row, flags


def sfx(path):
    sr, x = load(path)
    f, p = spectrum(np.pad(x, ((0, 0), (0, sr))), sr)
    flags = []
    peak = np.max(np.abs(x))
    active = np.nonzero(np.abs(x[0]) > peak * 0.1)[0]
    row = dict(ms=1000 * x.shape[1] / sr, dBTP=S.true_peak(x), loud100=S.peak_loudness(x, sr), loud400=S.peak_loudness(x, sr, .4),
               centroid=np.sum(f * p) / np.sum(p), harsh=share(f, p, 2000, 5000), top=share(f, p, 5000, 20000), start=1000 * active[0] / sr,
               first=20 * np.log10(abs(x[0, 0]) + 1e-6), tail=20 * np.log10(np.max(np.abs(x[0, -32:])) + 1e-6), hz=f[np.argmax(p)],
               off=out_of_scale(x, sr, SCALE), dc=abs(x.mean()))
    if row['dBTP'] > -1.5: flags.append('PEAK')
    if row['first'] > -50 or row['tail'] > -60: flags.append('CLICK')
    if row['harsh'] > -9: flags.append('HARSH')
    if row['dc'] > 1e-3: flags.append('DC')
    return row, flags


def picture(path, out):
    """Log-frequency spectrogram with level curve under it."""
    from PIL import Image
    sr, x = load(path)
    mono = x.mean(axis=0)
    seg = 4096 if len(mono) > 4 * sr else 1024
    hop = max(1, len(mono) // 1400)
    f, _, z = stft(mono, sr, nperseg=seg, noverlap=max(0, seg - hop), nfft=seg * 2)
    db = 20 * np.log10(np.abs(z) + 1e-7)
    rows = np.geomspace(45, sr * .48, 460)
    img = np.array([np.interp(rows, f, col) for col in db.T]).T[::-1]
    img = np.clip((img - img.max() + 80) / 80, 0, 1)
    rgb = np.stack([img ** .7, img ** 1.6, .25 * img ** .5 + .6 * img ** 4], -1)
    level = np.array([np.sqrt(np.mean(c ** 2)) for c in np.array_split(mono, img.shape[1])])
    level = level / (level.max() + 1e-9)
    strip = (np.arange(80)[::-1, None] / 80 < level[None]).astype(float)[..., None] * [.3, .8, 1]
    for hz in (100, 200, 500, 1000, 2000, 5000):
        rgb[::1, ::8][459 - np.argmin(np.abs(rows - hz))] = .6
    Image.fromarray((np.concatenate([rgb, strip]) * 255).astype(np.uint8)).save(out / f'{path.stem}.png')


if __name__ == '__main__':
    args = sys.argv[1:]
    out = None
    if '--pictures' in args:
        i = args.index('--pictures')
        out = Path(args[i + 1])
        out.mkdir(parents=True, exist_ok=True)
        del args[i:i + 2]
    for folder, measure in (('Music', music), ('Sfx', sfx)):
        head = False
        for path in sorted((ROOT / folder).glob('*.wav')):
            if args and args[0] not in path.stem:
                continue
            row, flags = measure(path)
            if not head:
                print(f'{folder:15}' + ''.join(f'{k:>9}' for k in row))
                head = True
            print(f'{path.stem:15}' + ''.join(f'{v:9.4f}' if k == 'dc' else f'{v:9.1f}' for k, v in row.items()), *flags)
            if out:
                picture(path, out)
