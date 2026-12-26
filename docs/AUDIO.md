# Audio

Everything is synthesised by `Tools/Audio` (Python, numpy, scipy). No samples, no licences.

## Key

Effects use only **D E F# A B** (A = 440 Hz). Every piece of music uses a scale that contains those five notes,
so any effect fits any moment of any track.

The game's motif is the rise A D E F#. It opens Home, is reversed in Colour Mirrors, and returns whole in Aurora.

| # | Piece | Centre | Bpm, metre | Mood and idea |
|---|---|---|---|---|
| 0 | Home | D major | 66, 4/4 | Felt piano, evening; states the motif |
| 1 | First Light | D major | 60, 4/4 | Almost empty, then kalimba finds the way |
| 2 | Two Ways | G lydian | 72, 4/4 | Two voices, left and right, call and answer |
| 3 | Mixing | D major | 84, 3/4 | Three voices, one per primary colour, enter alone and then sound together |
| 4 | Stained Glass | A major | 60, 4/4 | Chorale for glass harmonica and bells, long hall |
| 5 | Carry | E dorian | 88, 4/4 | Walking bass and plucks, gentle momentum |
| 6 | Spectrum | D lydian | 76, 4/4 | Fans of notes over the whole width, harmony climbs by step |
| 7 | Colour Mirrors | B minor | 72, 5/4 | A tune, two voices in contrary motion, then the first tune exactly backwards |
| 8 | Bent Light | B minor / dorian | 72, 3/4 | Bass sinks B A G# G F#, the lead slides between notes |
| 9 | Light Guides | F# minor | 88, 4/4 | Deep pulse, signals that echo from side to side |
| 10 | Aurora | B minor to D | 62, 4/4 | Choir, everything together, the home theme returns |

`TargetLit_1` to `_8` are A4 B4 D5 E5 F#5 A5 B5 D6. `PlayTargetLit(lit, total)` counts from the end, so the last crystal is always the high D.

## Rebuild

```bash
python3 Tools/Audio/build_music.py        # all, or numbers: 0 = home, 1 to 10
python3 Tools/Audio/build_sfx.py
python3 Tools/Audio/analyse.py            # measures and flags; add --pictures <folder> for spectrograms
```

Then in Unity: *Prism Pulse > Audio > Set up clips and library* (batch: `-executeMethod PrismPulse.Audio.Editor.AudioSetup.Build`).
It sets the import settings and assigns clips; levels tuned by hand in `AudioLibrary.asset` are kept.

- Scores are plain text in `tracks.py`. The build prints any semitone clash between tune, harmony and bass.
- Loops are rendered in a circular buffer (notes, echo, reverb), so tails wrap and there is no seam.
- Targets: music -20 LUFS, 32 kHz stereo; effects 44.1 kHz mono, loudest 100 ms between -24 and -14.5 LUFS.

## Use

Add `AudioDirector` to one object, assign `AudioLibrary.asset`. `SetCalm(true)` on a solve, before `Play(Sfx.Solved)` or
`Play(Sfx.ChapterDone)`; `SetCalm(false)` or `PlayMusic` when play goes on. The scene needs one `AudioListener`.
Keep *Mute Other Audio Sources* off in the iOS player settings.
