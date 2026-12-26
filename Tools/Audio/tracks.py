"""The eleven pieces. Every scale used here contains D E F# A B, the scale of the sound effects.

The game's motif is the rise A D E F# (a light being followed); chapters turn it over, split it, mirror it,
and it returns whole in the last chapter.
"""
import synth as S
from sequencer import Score

R = range

HOME_1 = 'r/1 A4/1 D5/1 E5/1 | F#5/3 E5/1 | D5/2 B4/2 | A4/4 | r/1 A4/1 D5/1 E5/1 | F#5/2 A5/2 | G5/1 F#5/1 E5/2 | D5/4'


def home():
    t = Score('Home', 'Evening studio', 66, 4,
              'Dadd9 Bm7 Gmaj7 Asus4 Dadd9/F# Gmaj7 Em9 A7sus4 |'
              'Gmaj7 F#m7 Em9 Bm7 Gmaj7 D/F# Em7 A7sus4 |'
              'Dadd9 Bm7 Gmaj9 D/F# Gmaj7 Bm7 Em9 A7sus4', t60=3.8)
    t.pad(R(24), level=-25)
    t.bass(R(4, 24), level=-27)
    t.melody(0, HOME_1, level=-20.5)
    t.melody(8, 'B5/3 A5/1 | A5/2 F#5/2 | G5/2 F#5/1 E5/1 | D5/4 | B4/1 D5/1 F#5/2 | A5/3 F#5/1 | E5/2 G5/2 | E5/3 r/1', level=-20.5)
    t.melody(16, 'r/1 A4/1 D5/1 E5/1 | F#5/2 B5/2 | A5/1 F#5/1 D5/2 | A5/4 | B5/1 A5/1 F#5/2 | D5/3 F#5/1 | E5/1 F#5/1 G5/2 | E5/2 D5/2',
             level=-20.5)
    t.melody(16, 'r/1 A5/1 D6/1 r/1 | r/4 | r/4 | r/2 D6/1 A5/1 | r/4 | r/3 D6/1 | B5/2 r/2 | r/4', S.bell, -30, .7, label='bells')
    t.arp(R(8, 24), (0, 2, 3, 5, 4, 3, 2, 1), .5, S.pluck, -30, echo=.25)
    t.air()
    return t, {}


def first_light():
    t = Score('Chapter01', 'First Light', 60, 4,
              'Dadd9 Gmaj7/D Dadd9 A7sus4/D | Dadd9 F#m7 Gmaj9 Asus4 Bm7 F#m7 Gmaj9 Asus2 |'
              'Em9 A7sus4 Dmaj9 Bm7 Em9 Gmaj7 A7sus4 A7sus4', register=(55, 76), t60=4.0, bright=.6)
    t.pad(R(20), level=-24)
    t.pad(R(12, 20), S.glass, -30, .7, 12, 2, label='pad glass')
    t.bass(R(4, 20), level=-28)
    t.melody(0, 'r/4 | r/2 A5/1 F#5/1 | r/4 | r/1 E5/1 A5/2', S.bell, -27, .7, label='bells')
    t.melody(4, 'D5/1 E5/1 F#5/2 | A5/3 F#5/1 | B5/2 A5/1 F#5/1 | E5/4 | D5/1 E5/1 F#5/2 | A5/2 C#6/2 | B5/3 A5/1 | E5/2 A5/2',
             S.kalimba, -20, .45, .2)
    t.melody(12, 'G5/2 F#5/1 E5/1 | E5/2 D5/2 | F#5/3 E5/1 | D5/2 F#5/2 | G5/2 B5/2 | A5/1 F#5/1 D5/2 | E5/1 D5/1 E5/2 | r/4',
             S.kalimba, -20, .45, .2)
    t.melody(12, 'r/4 | r/3 A5/1 | r/4 | r/3 B5/1 | r/4 | r/2 r/1 F#5/1 | r/4 | r/1 A5/1 D6/2', S.bell, -29, .7, label='bells 2')
    t.arp(R(8, 19), (0, None, 2, None, 3, None, 1, None), .5, S.pluck, -31)
    return t, dict(echo_beats=1)


def two_ways():
    t = Score('Chapter02', 'Two Ways', 72, 4,
              'Gmaj7 A/G Gmaj7 Bm7 Em9 D/F# Gmaj7 A/G | Bm7 F#m7 Em9 Gmaj7 Bm7 D/F# Em9 A7sus4 |'
              'Gmaj7 A/G Gmaj7 Bm7 Em9 D/F# Gmaj7 A/G', register=(55, 76), t60=3.2)
    left = 'F#5/1 B5/1 r/2 | E5/1 A5/1 r/2 | D5/1 F#5/1 B5/2 | A5/2 r/2 | G5/1 B5/1 r/2 | F#5/1 A5/1 r/2 | B5/1 A5/1 F#5/1 D5/1 | E5/2 r/2'
    right = 'r/2 D5/1 F#5/1 | r/2 C#5/1 E5/1 | r/4 | r/2 F#5/1 D5/1 | r/2 D5/1 G5/1 | r/2 D5/1 F#5/1 | r/4 | r/2 C#5/1 A4/1'
    t.pad(R(24), level=-25.5)
    t.bass(R(24), ((0, 2.5), (2.5, 1.5, 7)), -28)
    for bar in (0, 16):
        t.melody(bar, left, S.kalimba, -20.5, .4, .15, -.55, label='left')
        t.melody(bar, right, S.pluck, -21, .4, .15, .55, label='right')
    t.melody(8, 'D6/3 B5/1 | C#6/2 A5/2 | B5/3 G5/1 | F#5/4 | D5/1 F#5/1 B5/2 | A5/2 F#5/2 | G5/2 E5/2 | E5/1 D5/1 B4/2',
             S.kalimba, -21, .5, .15, -.45, label='left')
    t.melody(8, 'F#4/2 B4/2 | A4/2 C#5/2 | G4/2 B4/2 | D5/2 B4/2 | B4/2 D5/2 | D5/2 A4/2 | B4/2 G4/2 | A4/4',
             S.piano, -23, .5, 0, .45, label='right')
    t.arp(R(8, 24), (0, 2, 1, 3), .5, S.pluck, -31, spread=.8, echo=.2)
    t.melody(16, 'B5/4 | A5/4 | r/4 | D6/4 | B5/4 | A5/4 | r/4 | C#6/4', S.bell, -31, .8, shift=0, label='bells')
    return t, dict(echo_beats=1.5)


def mixing():
    # Three voices, one per primary colour: each enters alone, then they sound together.
    t = Score('Chapter03', 'Mixing', 84, 3,
              'Dadd9 Dadd9 Gmaj7 Gmaj7 Bm7 Bm7 A7sus4 A7sus4 | Dadd9 Dadd9 Gmaj7 Gmaj7 Bm7 Bm7 A7sus4 A7sus4 |'
              'Em9 Em9 F#m7 F#m7 Gmaj7 Gmaj7 A7sus4 A | Dadd9 Dadd9 Gmaj7 Gmaj7 Bm7 Bm7 Em9 A7sus4', register=(54, 74), t60=3.4)
    red = 'A4/2 D5/1 | F#5/3 | B4/2 D5/1 | F#5/3 | D5/2 B4/1 | A4/3 | B4/2 D5/1 | E5/3'
    green = 'r/3 | r/1 A5/1 F#5/1 | r/3 | r/1 B5/1 A5/1 | r/3 | r/1 F#5/1 D5/1 | r/3 | r/1 A5/1 E5/1'
    blue = 'D6/3 | r/3 | B5/3 | r/3 | F#5/3 | r/3 | A5/3 | r/3'
    t.pad(R(32), level=-25)
    t.bass(R(8, 32), level=-28)
    t.melody(0, red, S.pluck, -21, .4, 0, -.35, -12, label='red')
    t.melody(8, red, S.pluck, -22, .4, 0, -.35, -12, label='red')
    t.melody(8, green, S.kalimba, -22, .45, .2, .35, label='green')
    t.melody(16, 'G5/2 F#5/1 | E5/2 B4/1 | A5/2 E5/1 | C#5/3 | B4/1 D5/1 F#5/1 | A5/2 F#5/1 | E5/2 D5/1 | C#5/3',
             S.piano, -21.5, .45, label='warm')
    t.melody(16, 'B5/3 | r/3 | A5/3 | r/3 | D6/3 | r/3 | A5/3 | E6/3', S.bell, -27, .7, .2, label='blue')
    t.melody(24, red[:red.rindex('B4/2')] + 'G4/2 B4/1 | D5/3', S.pluck, -23, .4, 0, -.35, -12, label='red')
    t.melody(24, green, S.kalimba, -23, .45, .2, .35, label='green')
    t.melody(24, blue[:blue.rindex('A5/3')] + 'G5/3 | r/3', S.bell, -26, .7, .2, label='blue')
    t.arp(R(24, 32), (0, 1, 2, 3, 2, 1), .5, S.pluck, -30, spread=.7)
    return t, dict(echo_beats=1.5)


def stained_glass():
    t = Score('Chapter04', 'Stained Glass', 60, 4,
              'Aadd9 E/G# F#m7 Dmaj7 A/C# Bm7 Esus4 E | F#m7 C#m7 Dmaj7 A/C# Bm7 Dmaj7 Esus4 E | Dmaj7 A/C# Bm7 E7sus4',
              register=(52, 73), voices=5, t60=5.2, bright=.65)
    tune = ('E5/2 C#5/2 | B4/2 E5/2 | A5/3 E5/1 | F#5/4 | E5/2 A5/2 | F#5/2 D5/2 | E5/2 A5/2 | B4/4 |'
            'A5/2 C#6/2 | B5/2 G#5/2 | A5/2 F#5/2 | E5/4 | D5/1 E5/1 F#5/2 | A5/2 F#5/2 | B5/2 A5/2 | G#5/4 |'
            'F#5/2 A5/2 | E5/3 C#5/1 | D5/2 B4/2 | r/4')
    t.pad(R(20), S.glass, -23, .7)
    t.pad(R(8, 20), S.choir, -27, .6, 0, 3, label='pad choir')
    t.bass(R(20), level=-26, lowest=35)
    t.melody(0, tune, S.bell, -21.5, .6, label='bells')
    t.melody(8, 'C#5/2 A4/2 | G#4/2 B4/2 | F#4/2 A4/2 | A4/4 | F#4/2 B4/2 | D5/2 A4/2 | E5/4 | B4/4', S.piano, -25, .6, label='alto')
    t.arp(R(4, 20), (7, None, 6, None, 5, None, 4, None), .5, S.bell, -34, .8, spread=.8)
    return t, {}


def carry():
    t = Score('Chapter05', 'Carry', 88, 4,
              'Em9 Em9 A/E A/E Gmaj7 D/F# Em7 Bm7 | Em9 Em9 A/E A/E Gmaj7 D/F# Em7 Bm7 |'
              'Gmaj7 A F#m7 Bm7 Gmaj7 A Em9 Em9 | A/E Gmaj7 D/F# Bm7', register=(52, 72), t60=2.8)
    t.pad(R(28), level=-26.5)
    t.bass(R(28), ((0, 1.5), (1.5, .5), (2, 1, 7), (3, 1, 0)), -25, lowest=35)
    t.arp([*R(24), 26, 27], (0, 2, 3, 2, 1, 3, 4, 3), .5, S.pluck, -25.5, .3, .2, spread=.6)
    t.melody(0, 'r/4 | B4/1 D5/1 E5/2 | r/4 | r/1 C#5/1 E5/2 | D5/2 B4/2 | A4/3 D5/1 | E5/4 | r/4', level=-21)
    t.melody(8, 'E5/1 F#5/1 G5/2 | B5/2 G5/1 F#5/1 | E5/3 C#5/1 | E5/4 | B4/1 D5/1 F#5/2 | A5/2 F#5/2 | G5/1 F#5/1 E5/2 | D5/4', level=-21)
    t.melody(16, 'B5/3 A5/1 | A5/2 E5/2 | F#5/2 A5/2 | F#5/1 D5/3 | B5/2 D6/2 | C#6/2 A5/2 | B5/4 | G5/2 F#5/2', level=-21)
    t.melody(16, 'D5/4 | C#5/4 | C#5/4 | B4/4 | D5/4 | E5/4 | E5/4 | E5/4', S.glass, -28, .6, label='descant')
    t.melody(24, 'E5/1 C#5/1 A4/2 | B4/2 D5/2 | A4/4 | r/4', level=-21)
    t.arp(R(12, 24), (None, 5, None, 7, None, 6, None, 5), .5, S.kalimba, -30, .4, .2, spread=.8, label='arp high')
    return t, dict(echo_beats=.75)


def spectrum():
    t = Score('Chapter06', 'Spectrum', 76, 4,
              'Dmaj7 E/D C#m7 F#m7 Bm7 E Dmaj7 E/D | Bm7 C#m7 Dmaj7 E F#m7 E/G# Aadd9 E7sus4 |'
              'Dmaj7 E/D C#m7 F#m7 Bm7 E Dmaj7 E/D', register=(56, 78), t60=3.6, bright=.7)
    fan = (0, 1, 2, 3, 4, 5, 6, 7, 6, 5, 4, 3, 2, 1, 0, None)
    t.pad(R(24), level=-25)
    t.bass(R(24), level=-26, lowest=35)
    climb = (0, 1, 2, 3, 4, 5, 6, 7)
    t.arp([*R(8), *R(16, 24)], climb, .5, S.kalimba, -26, .4, .2, spread=.9, label='arp climb')
    t.arp(R(8, 16), fan, .25, S.kalimba, -27, .4, .1, spread=.9, accent=(1, .75, .8, .75))
    t.melody(0, 'A5/3 B5/1 | G#5/4 | E5/2 G#5/2 | A5/4 | F#5/2 A5/2 | B5/2 G#5/2 | F#5/2 E5/2 | E5/4', level=-21)
    t.melody(8, 'D5/2 F#5/2 | E5/2 G#5/2 | F#5/2 A5/2 | G#5/2 B5/2 | A5/2 C#6/2 | B5/2 E6/2 | C#6/3 B5/1 | A5/2 E5/2', level=-21)
    t.melody(16, 'A5/3 B5/1 | G#5/3 E5/1 | E5/2 G#5/2 | C#6/2 A5/2 | B5/2 F#5/2 | E5/2 G#5/2 | A5/1 F#5/1 D5/2 | E5/4', level=-21)
    t.pad(R(8, 24), S.glass, -29, .7, 12, 2, label='pad glass')
    t.melody(8, 'B5/4 | r/4 | A5/4 | r/4 | C#6/4 | r/4 | E6/4 | r/4', S.bell, -28, .7, label='bells')
    return t, dict(echo_beats=.75)


def mirrored(text):
    """The same tune played backwards."""
    return ' | '.join(' '.join(reversed(bar.split())) for bar in reversed(text.split('|')))


def colour_mirrors():
    t = Score('Chapter07', 'Colour Mirrors', 72, 5,
              'Bm9 Gmaj7 Em9 F#m7 Bm9 D/A Gmaj7 F#m7 | Em9 Bm/D Gmaj7 A7sus4 Em9 Gmaj7 |'
              'F#m7 Gmaj7 D/A Bm9 F#m7 Em9 Gmaj7 Bm9', register=(53, 74), t60=4.0)
    tune = 'F#5/2 D5/1 B4/2 | D5/2 F#5/1 B5/2 | G5/3 E5/2 | C#5/2 E5/1 A4/2 | D5/2 F#5/1 B5/2 | A5/3 F#5/2 | G5/2 D5/1 B4/2 | A4/2 C#5/3'
    t.pad(R(22), level=-24.5)
    t.pad(R(8, 22), S.glass, -29, .7, 0, 2, label='pad glass')
    t.bass(R(22), ((0, 3), (3, 2, 7)), -26, lowest=35)
    t.arp(R(4, 22), (0, 2, 3, 5, 3, 5, 3, 2, 0, None), .5, S.pluck, -28.5, .4, .15, spread=.8)
    t.melody(0, tune, level=-21, pan=-.3)
    t.melody(14, mirrored(tune), S.kalimba, -20.5, .5, .1, .3, label='mirror')
    t.melody(8, 'B5/3 G5/2 | F#5/3 D5/2 | D5/2 F#5/1 B5/2 | A5/3 E5/2 | G5/2 F#5/1 E5/2 | D5/5', level=-22, pan=-.35)
    t.melody(8, 'E4/3 G4/2 | F#4/3 B4/2 | B4/2 G4/1 D4/2 | D4/3 A4/2 | G4/2 A4/1 B4/2 | B4/5', S.kalimba, -22, .5, 0, .35, label='mirror')
    t.melody(14, 'r/5 | B5/5 | r/5 | F#5/5 | r/5 | G5/5 | r/5 | D6/5', S.bell, -28, .8, label='bells')
    return t, dict(echo_beats=1)


def bent_light():
    # The bass bends down by step (B A G# G F#); the lead slides between its notes.
    fall = 'Bm7 A E/G# Gmaj7 D/F# Em9 A7sus4 A7sus4 '
    t = Score('Chapter08', 'Bent Light', 72, 3, fall + fall + 'Gmaj7 Gmaj7 F#m7 Bm7 Em9 E/G# A7sus4 A ' + fall, register=(50, 71), t60=4.2)
    one = 'F#5/2 D5/1 | E5/3 | B4/1 E5/1 G#5/1 | F#5/3 | A5/2 F#5/1 | G5/2 F#5/1 | E5/3 | r/3'
    t.pad(R(32), level=-24)
    t.bass(R(32), level=-25.5, lowest=35)
    t.arp([*R(4, 15), *R(16, 24), *R(26, 31)], (0, 2, 3, 4, 3, 2), .5, S.pluck, -27.5, .4, .2, spread=.6)
    lead = dict(level=-21.5, reverb=.36, echo=.15)
    t.melody(0, one, glide=.16, **lead)
    t.melody(8, 'B5/2 F#5/1 | A5/2 E5/1 | G#5/3 | G5/3 | F#5/2 A5/1 | B5/1 G5/1 E5/1 | D5/3 | E5/3', glide=.16, **lead)
    t.melody(16, 'D5/1 F#5/1 B5/1 | A5/3 | C#5/1 E5/1 A5/1 | F#5/3 | G5/1 B5/2 | B5/2 G#5/1 | A5/3 | E5/2 C#5/1', glide=.16, **lead)
    t.melody(24, one, glide=.16, **lead)
    t.pad(R(16, 32), S.choir, -28.5, .6, 0, 3, label='pad choir')
    t.melody(24, 'D6/3 | C#6/3 | B5/3 | D6/3 | A5/3 | B5/3 | D6/3 | A5/3', S.bell, -28, .7, label='bells')
    return t, dict(echo_beats=1.5)


def light_guides():
    t = Score('Chapter09', 'Light Guides', 88, 4,
              'F#m7 F#m7 Dmaj7 Dmaj7 A/C# A/C# Esus4 E | F#m7 F#m7 Dmaj7 Dmaj7 A/C# A/C# Esus4 E |'
              'Bm7 Bm7 F#m/A F#m/A Dmaj7 Dmaj7 E C#m7 | F#m7 F#m7 Dmaj7 Dmaj7 A/C# A/C# Bm7 E', register=(49, 70), t60=3.6)
    t.pad(R(32), level=-25)
    t.pad(R(16, 32), S.choir, -28, .6, 0, 3, label='pad choir')
    t.bass(R(32), ((0, 1), (1.5, .5), (2, 1), (3.5, .5, 7)), -24.5, lowest=30)
    # Signals that enter one end and come out of the other: hard left, answered hard right by the echo.
    t.arp(R(32), (3, None, None, 5, None, None, 4, None), .5, S.kalimba, -25, .4, .55, spread=.85)
    t.arp([*R(8, 16), *R(20, 32)], (0, 1, 2, 1), .5, S.pluck, -29, .3, spread=.3, label='arp low', shift=-12)
    t.melody(0, 'r/4 | C#5/1 E5/1 F#5/2 | r/4 | A5/2 F#5/2 | r/4 | E5/1 C#5/1 A4/2 | B4/2 E5/2 | B4/4', S.piano, -21.5, .5, .1)
    t.melody(8, 'r/1 C#5/1 E5/1 F#5/1 | A5/3 F#5/1 | F#5/4 | D5/1 F#5/1 A5/2 | C#6/2 A5/2 | E5/4 | A5/2 B5/2 | G#5/4', S.piano, -21.5, .5, .1)
    t.melody(16, 'B5/3 A5/1 | F#5/2 D5/2 | C#5/2 F#5/2 | A5/4 | D5/1 E5/1 F#5/2 | A5/2 C#6/2 | B5/4 | G#5/2 E5/2', S.piano, -21, .5, .1)
    t.melody(24, 'A5/2 F#5/2 | C#5/1 E5/1 F#5/2 | A5/4 | F#5/2 D5/2 | E5/1 C#5/1 E5/2 | A5/4 | F#5/2 D5/2 | B4/4', S.piano, -21, .5, .1)
    t.melody(24, 'C#6/4 | r/4 | D6/4 | r/4 | C#6/4 | r/4 | B5/4 | r/4', S.bell, -28, .8, label='bells')
    return t, dict(echo_beats=1.5, echo_feedback=.55)


def aurora():
    t = Score('Chapter10', 'Aurora', 62, 4,
              'Bm9 Gmaj7 D/A A7sus4 | Bm7 Gmaj7 Dadd9 A/C# Bm7 Em9 Gmaj7 A7sus4 |'
              'Dadd9 Bm7 Gmaj7 Asus4 Dadd9/F# Gmaj7 Em9 A7sus4 | Gmaj7 A/G F#m7 Bm7 Em9 D/F# Gmaj7 A7sus4', register=(50, 75), voices=5, t60=5.0, bright=.65)
    t.pad(R(28), level=-24.5)
    t.pad(R(28), S.choir, -25.5, .7, 0, label='pad choir')
    t.pad(R(12, 28), S.glass, -29, .8, 12, 2, label='pad glass')
    t.bass(R(4), level=-27, lowest=35)
    t.bass(R(4, 28), ((0, 2.5), (2.5, 1.5, 7)), -25, lowest=35)
    t.arp(R(4, 12), (0, 2, 3, 4, 5, 4, 3, 2), .5, S.pluck, -27, .4, .15, spread=.6)
    t.arp([*R(12, 19), *R(20, 27)], (0, 2, 3, 4, 6, 7, 6, 5, 4, 3, 5, 4, 3, 2, 1, 2), .25, S.kalimba, -28, .5, .15, spread=.9, label='arp high')
    t.melody(0, 'r/2 F#5/2 | r/2 D5/2 | r/2 A5/2 | r/2 E5/2', S.bell, -27, .8, label='bells')
    t.melody(4, 'F#5/2 B5/2 | A5/1 F#5/1 D5/2 | E5/3 F#5/1 | E5/4 | D5/1 F#5/1 B5/2 | B5/2 G5/2 | A5/2 B5/1 F#5/1 | E5/4', level=-21, reverb=.5)
    t.melody(12, HOME_1, level=-20.5, reverb=.5)
    t.melody(12, HOME_1, S.bell, -28, .8, shift=12, label='bells')
    t.melody(20, 'B5/2 D6/2 | C#6/3 A5/1 | A5/2 C#6/2 | F#5/4 | G5/1 B5/1 D6/2 | A5/2 F#5/2 | B5/1 A5/1 F#5/1 D5/1 | E5/4', level=-20.5, reverb=.5)
    t.melody(20, 'D5/4 | E5/4 | E5/4 | D5/4 | D5/4 | D5/4 | D5/4 | D5/4', S.glass, -28, .7, label='descant')
    return t, dict(echo_beats=1.5)


TRACKS = [home, first_light, two_ways, mixing, stained_glass, carry, spectrum, colour_mirrors, bent_light, light_guides, aurora]
