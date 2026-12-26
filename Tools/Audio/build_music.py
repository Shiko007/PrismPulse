"""python3 Tools/Audio/build_music.py [track numbers]   0 = home, 1 to 10 = chapters"""
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from scipy.io import wavfile

import synth as S
from sequencer import SR
from tracks import TRACKS

OUT = Path(__file__).resolve().parents[2] / 'Assets/_Game/Audio/Music'


def build(i):
    score, options = TRACKS[i]()
    x = score.render(**options)
    clashes = score.clashes()
    dither = np.random.default_rng(i).triangular(-1, 0, 1, x.shape)
    wavfile.write(OUT / f'{score.name}.wav', SR, np.clip(np.round(x * 32767 + dither), -32768, 32767).astype(np.int16).T)
    return i, score.name, score.n / SR, S.lufs(x, SR), S.true_peak(x), clashes


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    chosen = [int(a) for a in sys.argv[1:]] or range(len(TRACKS))
    with ProcessPoolExecutor(6) as pool:
        for i, name, seconds, loud, peak, clashes in pool.map(build, chosen):
            print(f'{i:2} {name:10} {seconds:6.1f} s {loud:6.1f} LUFS {peak:5.1f} dBTP')
            for c in clashes:
                print('     clash', c)
