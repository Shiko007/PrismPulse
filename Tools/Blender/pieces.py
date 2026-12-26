"""The eleven optics at rotation 0. See Core/Light/PieceKind.cs for what each one does."""
from pp_lib import *

DIAG = Matrix.Rotation(math.radians(45), 4, 'Z')     # local X becomes the "/" direction (south-west to north-east)
RED, GREEN, BLUE = (1, .04, .07, 1), (.03, .8, .14, 1), (.05, .2, 1, 1)


def disc(r, z0, z1, b=.008):
    return [(r - b, z0), (r, z0 + b), (r, z1 - b), (r - b, z1)]


def wall():
    m = Model("Wall")
    o = rounded(rect(.84, .84), .07, 2)
    m.slab(o, .006, .40, "Stone", .02, seg=2)
    m.slab(rounded(rect(.68, .68), .05, 2), .403, .48, "Stone", .03)
    m.slab(rounded(rect(.30, .30), .02, 1), .483, .50, "Frame", .008, matrix=DIAG)
    return m


def source():
    m = Model("Source")
    at = Matrix.Translation((0, -.075, 0))
    m.lathe([(.235, SEAT), (.25, SEAT + .015), (.25, .425), (.238, .448), (.21, .465), (.17, .47), (.165, .455)], "Frame", 32, matrix=at)
    m.lathe([(.155, .459), (.158, .475), (.135, .512), (.09, .535), (.04, .545), (0, .547)], "Glow", 24, 60, matrix=at)
    # nozzle: a widening box, glowing lens in front, glowing arrow on top
    def c(y, w, h, b):
        top = [-1, -.5, 0, .5, 1]
        return [Vector((x, y, BEAM + z)) for x, z in
                [(-w, b - h), (-w, h - b)] + [(t * (w - b), h) for t in top] + [(w, h - b), (w, b - h)] + [(-t * (w - b), -h) for t in top]]
    # the back follows the round body, so no gap shows
    back = [Vector((v.x, math.sqrt(.254 ** 2 - v.x ** 2) - .075, v.z)) for v in c(0, .085, .078, .02)]
    m.loft([back, c(.235, .08, .08, .02), c(.36, .15, .115, .03), c(.385, .15, .115, .03), c(.391, .144, .109, .03)],
           "Frame", 30)
    m.loft([c(.394, .118, .085, .025), c(.402, .118, .085, .025), c(.41, .105, .072, .02)], "Glow", 40)
    slope = math.atan2(.035, .125)
    tilt = Matrix.Translation((0, .235, .43)) @ Matrix.Rotation(slope, 4, 'X')
    m.slab([(-.02, .012), (.02, .012), (.072, .115), (-.072, .115)], .003, .010, "Glow", .002, matrix=tilt)
    return m


def target():
    m = Model("Target")
    m.lathe([(.30, SEAT), (.325, SEAT + .02), (.325, .19), (.31, .205), (.275, .205), (.21, .165), (0, .165)], "Frame", 32, 40)
    m.ring(circle(.302, 32), circle(.282, 32), .208, .218, "Glow", .003)
    for k in range(4):
        r = Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Z')
        m.loft([[Vector((x, y, .222)) for x, y in ((.268, -.035), (.318, -.035), (.318, .035), (.268, .035))],
                [Vector((x, y, .285)) for x, y in ((.255, -.022), (.285, -.022), (.285, .022), (.255, .022))]], "Frame", 10, r)
    n, half = 8, math.pi / 8
    g = lambda s, z, ph: [Vector((s * math.cos(ph + 2 * math.pi * i / n), s * math.sin(ph + 2 * math.pi * i / n), z)) for i in range(n)]
    # brilliant cut: point, girdle, crown facets, table
    def gem(slot, k, c=.36):
        f = lambda z: c + (z - c) * k
        v = [Vector((0, 0, f(.175)))] + g(.235 * k, f(.35), half) + g(.235 * k, f(.385), half) + g(.17 * k, f(.485), 0) + g(.105 * k, f(.545), half)
        F = []
        for i in range(n):
            j = (i + 1) % n
            G, U, C, T = 1, 1 + n, 1 + 2 * n, 1 + 3 * n
            F += [(0, G + j, G + i), (G + i, G + j, U + j, U + i), (U + i, U + j, C + j), (U + i, C + j, C + i), (C + i, C + j, T + i), (C + j, T + j, T + i)]
        F.append(tuple(1 + 3 * n + i for i in range(n)))
        m.add(v, F, slot, FLAT)
    gem("Glass", 1.0)
    gem("Glow", .5)
    return m


def mirror():
    m = Model("Mirror")
    m.slab(rounded(rect(.49, .13), .012, 1), SEAT, .158, "Frame", .008, matrix=DIAG)
    m.slab(rect(.492, .092), .161, .55, "Mirror", .022, matrix=DIAG)
    for s in (-1, 1):
        m.lathe([(.042, SEAT), (.048, SEAT + .008), (.048, .545), (.04, .562), (.02, .572), (0, .574)], "Frame", 16,
                matrix=DIAG @ Matrix.Translation((s * .297, 0, 0)))
    return m


def flat_mirror():
    m = Model("FlatMirror")
    m.slab(rounded(rect(.50, .13), .012, 1), SEAT, .158, "Frame", .008)
    m.slab(rect(.512, .092), .161, .55, "Mirror", .022)
    for s in (-1, 1):
        m.slab(rounded(rect(.07, .19, s * .294, 0), .012, 1), SEAT, .565, "Frame", .012)
    return m


def splitter():
    """A mirror with gaps: half of it reflects, half is clear glass. From above it reads as a dashed mirror."""
    m = Model("Splitter")
    m.slab(rounded(rect(.49, .13), .012, 1), SEAT, .158, "Frame", .008, matrix=DIAG)
    bar, gap = .062, .080
    for k in range(4):
        m.slab(rect(bar, .092, (k - 1.5) * (bar + gap), 0), .161, .55, "Mirror", .012, matrix=DIAG)
    for k in range(3):
        m.slab(rect(gap - .006, .040, (k - 1) * (bar + gap), 0), .161, .52, "Glass", .005, matrix=DIAG)
    for s in (-1, 1):
        m.lathe([(.042, SEAT), (.048, SEAT + .008), (.048, .545), (.04, .562), (.02, .572), (0, .574)], "Frame", 16,
                matrix=DIAG @ Matrix.Translation((s * .297, 0, 0)))
    return m


def colour_filter():
    m = Model("Filter")
    m.lathe(disc(.31, SEAT, .16), "Frame", 32)
    m.lathe([(.24, .164), (.255, .18), (.255, .48), (.24, .495)], "Glass", 32)
    m.ring(circle(.285, 32), circle(.235, 32), .499, .53, "Frame", .007)
    # lead lines of a small rose window
    m.ring(circle(.095, 16), circle(.068, 16), .499, .52, "Frame", .004)
    for k in range(4):
        m.slab(rect(.13, .024, .165, 0), .499, .518, "Frame", .004, matrix=Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Z'))
    return m


def prism():
    m = Model("Prism")
    R = .335
    tri = [Vector((R * math.cos(a), R * math.sin(a))) for a in (math.radians(d) for d in (90, 210, 330))]
    m.slab(rounded(tri, .03, 2), SEAT, .15, "Frame", .008)
    m.slab(rounded(inset(tri, .022), .012, 2), .154, .55, "Glass", .012, 30)
    # white side: a wide bar along the south base; coloured gems where each colour leaves
    m.slab(rounded(rect(.50, .05, 0, -.1675 - .036), .02, 2), SEAT, .19, "Frame", .008)
    m.slab(rounded(rect(.42, .022, 0, -.1675 - .036), .008, 1), .193, .203, "Glow", .003)
    for x, y, c in ((-.262, .11, RED), (0, .370, GREEN), (.262, .11, BLUE)):
        m.lathe(disc(.039, SEAT, .17), "Frame", 14, matrix=Matrix.Translation((x, y, 0)))
        m.lathe([(.031, .173), (.031, .183), (.018, .196), (0, .199)], "Glow", 12, matrix=Matrix.Translation((x, y, 0)), color=c)
    return m


def dichroic():
    m = Model("Dichroic")
    m.ring(stadium(.21, .13), stadium(.21, .088), SEAT, .20, "Frame", .008, matrix=DIAG)
    m.slab(rounded(rect(.55, .085), .03, 2), .130, .545, "Glass", .01, matrix=DIAG)
    m.slab(rect(.40, .026), .548, .558, "Glow", .003, matrix=DIAG)
    for s in (-1, 1):
        m.lathe(disc(.055, .549, .578), "Frame", 16, matrix=DIAG @ Matrix.Translation((s * .262, 0, 0)))
    return m


def wedge():
    m = Model("Wedge")
    q = math.sqrt(.5)
    body = [(-.19, -.27), (.19, -.27), (.27 * q + .19 * q, .27 * q - .19 * q), (.27 * q - .19 * q, .27 * q + .19 * q)]
    m.slab(rounded([Vector(p) for p in body], .012, 1), .154, .55, "Glass", .012, 30)
    m.slab(rounded([Vector(p) for p in body], .012, 1), SEAT, .15, "Frame", .008)
    # the two faces light uses: south and north-east
    for turn in (0, 135):
        r = Matrix.Rotation(math.radians(turn), 4, 'Z')
        m.slab(rounded(rect(.34, .045, 0, -.299), .016, 2), SEAT, .185, "Frame", .008, matrix=r)
        m.slab(rounded(rect(.27, .02, 0, -.299), .008, 1), .188, .198, "Glow", .003, matrix=r)
    return m


def fiber():
    m = Model("Fiber")
    m.lathe([(.11, SEAT), (.12, SEAT + .008), (.12, .40), (.10, .425), (0, .425)], "Frame", 16)
    m.torus(.212, .037, .161, "Glass", 18, 6)
    m.torus(.294, .037, .161, "Glass", 22, 6)
    m.torus(.253, .037, .230, "Glow", 20, 6)
    to_north = Matrix.Translation((0, 0, BEAM)) @ Matrix.Rotation(math.radians(-90), 4, 'X')
    m.lathe([(.05, .125), (.056, .131), (.056, .285), (.085, .335), (.13, .375), (.135, .385), (.135, .40), (.128, .407), (.108, .407),
             (.085, .375), (.06, .345), (0, .345)], "Frame", 18, 35, matrix=to_north)
    m.lathe([(.05, .349), (.074, .374), (.074, .378), (.04, .388), (0, .39)], "Glow", 14, 40, matrix=to_north)
    rim = lambda r, y: [Vector((v.x, v.y, y)) for v in circle(r, 18)]
    m.closed([rim(.138, .374), rim(.147, .378), rim(.147, .400), rim(.138, .404)], "Glow", 50, to_north)
    return m


PIECES = {"Wall": wall, "Source": source, "Target": target, "Mirror": mirror, "FlatMirror": flat_mirror, "Splitter": splitter,
          "Filter": colour_filter, "Prism": prism, "Dichroic": dichroic, "Wedge": wedge, "Fiber": fiber}
