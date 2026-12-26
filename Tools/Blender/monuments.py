"""Ten chapter sculptures. Each one: Base plus twelve glass shards in the order they light up.
A shard is a clear shell (Glass) with a smaller solid inside (Glow); its origin is its own centre."""
from pp_lib import *

V = Vector


def rotz(a): return Matrix.Rotation(a, 4, 'Z')


def shard_from(points, bevel=.012, core=.5, smooth=30):
    """Convex shard from points."""
    c = sum((V(p) for p in points), V()) / len(points)
    m = Model("Shard")
    m.hull(points, "Glass", bevel, smooth)
    m.hull([c + (V(p) - c) * core for p in points], "Glow", bevel * core, smooth)
    return m, c


def bar(a, b, w, d, taper=1.0, tip=0.0, up=(0, 0, 1), sides=4):
    """Points of a bar from a to b, w wide and d deep, optionally tapered and with a pointed tip."""
    a, b = V(a), V(b)
    t = (b - a).normalized()
    x = t.cross(V(up))
    x = x.normalized() if x.length > 1e-4 else V((1, 0, 0))
    y = x.cross(t).normalized()
    pts = []
    for c, k in ((a, 1.0), (b, taper)):
        for i in range(sides):
            an = 2 * math.pi * (i + .5) / sides
            s = 1 / math.cos(math.pi / sides)
            pts.append(c + x * (math.cos(an) * s * w / 2 * k) + y * (math.sin(an) * s * d / 2 * k))
    if tip: pts.append(b + t * tip)
    return pts


def plinth(m, r=.62, sides=48, h=.10):
    ph = math.pi / sides
    m.slab(circle(r, sides, phase=ph), 0, h, "Stone", .02, 40, seg=2)
    m.ring(circle(r - .05, sides, phase=ph), circle(r - .075, sides, phase=ph), h + .003, h + .015, "Glow", .003)
    m.slab(circle(r - .12, sides, phase=ph), h + .003, h + .05, "Frame", .012, 40)
    return h + .05


def first_light():
    """Sunrise: rays stand in a fan around a round mirror."""
    b = Model("Base"); z = plinth(b)
    c = V((0, 0, .60))
    face = Matrix.Translation(c) @ Matrix.Rotation(math.radians(90), 4, 'X')
    b.slab([(-.13, 0), (.13, 0), (.05, .16), (-.05, .16)], -.05, .05, "Frame", .01, matrix=Matrix.Translation((0, 0, z + .003)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    b.ring(circle(.27, 40), circle(.225, 40), -.05, .05, "Frame", .012, matrix=face)
    b.slab(circle(.215, 40), -.035, .035, "Mirror", .02, matrix=face)
    out = []
    for i in range(12):
        a = math.radians(196 - 212 * i / 11)
        d = V((math.cos(a), 0, math.sin(a)))
        n = .80 if min(i, 11 - i) % 2 else 1.0
        top = .48 + (.76 * n - .1) * (.55 + .45 * max(0, math.sin(a)))
        out.append(shard_from(bar(c + d * .325, c + d * top, .085, .10, 1.45, .13, up=(0, 1, 0))))
    # the light grows from both horizons to the top
    order = [0, 11, 1, 10, 2, 9, 3, 8, 4, 7, 5, 6]
    return b, [out[i] for i in order]


def two_ways():
    """A beam that forks again and again."""
    b = Model("Base"); z = plinth(b, .58, 4 * 12)
    out = [bar((0, 0, z + .03), (0, 0, .36), .19, .19), bar((0, 0, .385), (0, 0, .60), .19, .19, .9)]
    for s in (-1, 1): out.append(bar((s * .085, 0, .69), (s * .30, 0, .98), .15, .15, .9, up=(0, 1, 0)))
    ends = [(s, t) for s in (-1, 1) for t in (-1, 1)]
    for s, t in ends:
        out.append(bar((s * (.34 + .085 * t), t * .09, 1.075), (s * (.34 + .19 * t), t * .19, 1.36), .115, .115, .9, up=(0, 1, 0)))
    for s, t in ends:
        out.append(bar((s * (.34 + .205 * t), t * .205, 1.42), (s * (.34 + .27 * t), t * .25, 1.74 + .05 * t), .095, .095, .8, .15, up=(0, 1, 0)))
    b.slab(rounded(rect(.24, .24), .02, 2), z + .003, z + .024, "Frame", .006)
    return b, [shard_from(p, .01) for p in out]


def mixing():
    """Three streams of light rise from three lamps and become one."""
    b = Model("Base"); z = plinth(b, .66)
    out = [[], [], []]
    def path(k, t):
        a = 2 * math.pi * k / 3 + 2.2 * t
        r = .37 * math.cos(t * math.pi / 2) ** .8 + .105
        return V((r * math.cos(a), r * math.sin(a), .25 + 1.41 * t))
    for k in range(3):
        p = path(k, 0)
        b.lathe([(.10, z + .003), (.105, z + .01), (.085, z + .05), (.05, z + .05), (.05, z + .04), (0, z + .04)], "Frame", 24,
                matrix=Matrix.Translation((p.x, p.y, 0)))
    for step in range(4):
        for k in range(3):
            t0, t1 = step / 4 + .012, (step + 1) / 4 - .012
            n = 7
            pts = [path(k, t0 + (t1 - t0) * i / (n - 1)) for i in range(n)]
            rad = [.066 * (1 - .25 * (t0 + (t1 - t0) * i / (n - 1))) for i in range(n)]
            c = pts[n // 2]
            m = Model("Shard")
            m.sweep(pts, rad, "Glass", 10, 50, .012)
            m.sweep(pts[1:-1], [r * .5 for r in rad[1:-1]], "Glow", 8, 50, .008)
            out[k].append((m, c))
    b.lathe([(0, 1.725), (.075, 1.765), (.10, 1.81), (.075, 1.855), (0, 1.895)], "Glow", 6, FLAT)
    return b, [out[k][s] for s in range(4) for k in range(3)]


def stained_glass():
    """A rose window."""
    b = Model("Base"); z = plinth(b, .60)
    c = V((0, 0, 1.12))
    face = Matrix.Translation(c) @ Matrix.Rotation(math.radians(90), 4, 'X')
    b.ring(circle(.80, 56), circle(.735, 56), -.06, .06, "Frame", .014, matrix=face)
    b.ring(circle(.355, 48), circle(.325, 48), -.045, .045, "Frame", .008, matrix=face)
    b.lathe([(.05, -.05), (.06, -.04), (.06, .04), (.05, .05)], "Frame", 24, matrix=face)
    b.slab([(-.20, 0), (.20, 0), (.14, .172), (.07, .151), (0, .144), (-.07, .151), (-.14, .172)], -.075, .075, "Frame", .01, matrix=Matrix.Translation((0, 0, z + .003)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    out = []
    def pane(r0, r1, a0, a1, gap, n, thick):
        g = lambda r: gap / r
        o = [V((r1 * math.cos(a), r1 * math.sin(a))) for a in (a0 + g(r1) + (a1 - a0 - 2 * g(r1)) * i / n for i in range(n + 1))]
        i_ = [V((r0 * math.cos(a), r0 * math.sin(a))) for a in (a1 - g(r0) - (a1 - a0 - 2 * g(r0)) * i / n for i in range(n + 1))]
        return ccw(o + i_)
    def add(poly, thick):
        cen = sum(poly, V((0, 0))) / len(poly)
        m = Model("Shard")
        m.slab(poly, -thick, thick, "Glass", .012, 30, matrix=face)
        m.slab([cen + (p - cen) * .72 for p in poly], -thick * .35, thick * .35, "Glow", .004, 30, matrix=face)
        out.append((m, face @ V((cen.x, cen.y, 0))))
    q = math.pi / 2
    for i in range(4): add(pane(.075, .312, -q - q * i - q / 2, -q - q * i + q / 2, .012, 5, .03), .03)
    e = math.pi / 4
    for i in range(8): add(pane(.37, .72, -q - e * i - e / 2, -q - e * i + e / 2, .014, 5, .035), .035)
    return b, out


def carry():
    """Blocks of glass carried up a winding stair."""
    b = Model("Base"); z = plinth(b, .64)
    b.lathe([(.075, z + .003), (.075, 1.80), (.062, 1.82), (0, 1.82)], "Frame", 24)
    out = []
    for i in range(12):
        a = -math.pi / 2 - i * math.radians(52)
        h = .30 + i * .128
        s = .255 - .004 * i
        c = V((.42 * math.cos(a), .42 * math.sin(a), h))
        M = Matrix.Translation(c) @ rotz(a) @ Matrix.Rotation(math.radians(8), 4, 'Y')
        pts = [M @ V((x * s / 2, y * s / 2, w * s * .42)) for x in (-1, 1) for y in (-1, 1) for w in (-1, 1)]
        out.append(shard_from(pts, .016, .48))
    return b, out


def spectrum():
    """A prism cut in twelve and twisted open like a fan."""
    b = Model("Base"); z = plinth(b, .66)
    out = []
    for i in range(12):
        r = .56 * (1 - i / 13.5) ** .8
        h0 = z + .035 + i * .142
        a = math.pi / 2 + math.radians(9.5) * i
        poly = rounded([V((r * math.cos(a + k * 2 * math.pi / 3), r * math.sin(a + k * 2 * math.pi / 3))) for k in range(3)], .02, 2)
        m = Model("Shard")
        m.slab(poly, h0, h0 + .115, "Glass", .012, 30)
        m.slab([p * .62 for p in poly], h0 + .035, h0 + .08, "Glow", .008, 30)
        out.append((m, V((0, 0, h0 + .0575))))
    b.slab([V((.09 * math.cos(math.pi / 2 + k * 2 * math.pi / 3), .09 * math.sin(math.pi / 2 + k * 2 * math.pi / 3))) for k in range(3)], z + .003, z + .03, "Frame", .006)
    return b, out


def colour_mirrors():
    """Butterfly wings: their colour is thin film interference, like a dichroic mirror."""
    b = Model("Base"); z = plinth(b, .56)
    b.lathe([(.05, z + .003), (.035, z + .06), (.022, z + .20), (.03, .62), (.045, .85), (.05, 1.05), (.035, 1.25), (.045, 1.32), (.03, 1.38), (0, 1.40)], "Frame", 20)
    for s in (-1, 1):
        b.sweep([V((s * .055, -.01, 1.37)), V((s * .10, -.03, 1.52)), V((s * .19, -.05, 1.66)), V((s * .27, -.06, 1.70))], [.010, .009, .008, .013], "Frame", 6)
    # wing plates in the plane of one wing: x outwards, y up
    plates = [
        [(.085, .80), (.30, .56), (.40, .66), (.30, .78)],
        [(.32, .53), (.46, .36), (.56, .52), (.42, .645)],
        [(.085, .87), (.30, .82), (.55, .90), (.40, 1.00), (.085, .97)],
        [(.33, .795), (.44, .67), (.62, .57), (.68, .76), (.57, .875)],
        [(.085, 1.01), (.41, 1.04), (.55, 1.34), (.38, 1.36)],
        [(.45, 1.03), (.60, .93), (.80, 1.22), (.86, 1.62), (.60, 1.37)]]
    out = []
    for p in plates:
        for s in (1, -1):
            wing = rotz(math.radians(-24 * s))
            pts = [wing @ V((s * x, y, h)) for x, h in p for y in (-.028, .028)]
            out.append(shard_from(pts, .010, .6))
    return b, out


def bent_light():
    """An arch of wedges: each one bends the light a little more."""
    b = Model("Base"); z = plinth(b, .86, 56)
    # long bar that carries both feet
    b.slab(rounded(rect(1.44, .28), .06, 3), z + .003, z + .055, "Frame", .012)
    out = []
    c = V((0, 0, .60))
    zf = z + .06
    R0, R1 = .43, .70
    # straight feet, then ten wedges in a tall half circle
    for i in range(12):
        if i in (0, 11):
            s = -1 if i == 0 else 1
            pts = [V((s * r, y, h)) for r in (R0, R1) for y in (-.12, .12) for h in (zf + .008, c.z - .012)]
        else:
            a0 = math.pi - math.pi * (i - 1) / 10 - .014
            a1 = math.pi - math.pi * i / 10 + .014
            r1 = R1 + (.10 if min(i, 11 - i) % 2 else .0)
            d = .12 if min(i, 11 - i) % 2 else .095
            pts = [c + V((r * math.cos(a), y, r * math.sin(a) * 1.0)) for r, a in ((R0, a0), (R0, a1), (r1, a0), (r1, a1)) for y in (-d, d)]
            pts = [V((p.x, p.y, c.z + (p.z - c.z) * 1.45)) for p in pts]
        out.append(shard_from(pts, .012, .5))
    b.lathe([(0, .235), (.11, .36), (.11, .39), (0, .515)], "Glow", 8, FLAT)
    return b, out


def light_guides():
    """One long fibre winds up in twelve lengths of glass."""
    b = Model("Base"); z = plinth(b, .62)
    b.lathe([(.16, z + .003), (.17, z + .02), (.12, z + .06), (.065, z + .10), (.055, 1.66), (.09, 1.76), (.12, 1.80), (.10, 1.80), (.03, 1.72), (0, 1.72)], "Frame", 24, 35)
    b.lathe([(0, 1.735), (.075, 1.80), (.075, 1.84), (0, 1.92)], "Glow", 8, FLAT)
    out = []
    turns, n = 4.0, 8
    def at(t):
        a = -math.pi / 2 + 2 * math.pi * turns * t
        r = .42 - .22 * t
        return V((r * math.cos(a), r * math.sin(a), .30 + 1.36 * t))
    for i in range(12):
        t0, t1 = i / 12 + .0045, (i + 1) / 12 - .0045
        pts = [at(t0 + (t1 - t0) * k / (n - 1)) for k in range(n)]
        m = Model("Shard")
        r = .072 - .0015 * i
        m.sweep(pts, r, "Glass", 10, 50, .012)
        m.sweep(pts[1:-1], r * .45, "Glow", 7, 50, .006)
        out.append((m, pts[n // 2]))
    return b, out


def aurora():
    """A curtain of light."""
    b = Model("Base"); z = plinth(b, .72)
    out = []
    for i in range(12):
        t = i / 11
        x = -.56 + 1.12 * t
        y = .21 * math.sin(t * 2 * math.pi)
        a = math.atan2(.21 * 2 * math.pi * math.cos(t * 2 * math.pi), 1.12) * .8
        low = .37 + .07 * math.sin(t * 9.0 + .6)
        top = 1.40 + .27 * math.sin(t * 9.6 + .2) + .09 * math.cos(t * 3)
        lean = V((.03 * math.sin(t * 6), .05 * math.cos(t * 5), 0))
        u, n = V((math.cos(a), math.sin(a), 0)), V((-math.sin(a), math.cos(a), 0))
        w, d = .046, .026
        pts = [V((x, y, low)) + u * sx * w * .8 + n * sy * d for sx in (-1, 1) for sy in (-1, 1)]
        pts += [V((x, y, low - .10))]
        pts += [V((x, y, top)) + lean + u * sx * w + n * sy * d for sx in (-1, 1) for sy in (-1, 1)]
        pts += [V((x, y, top + .14)) + lean + u * w * .5]
        out.append(shard_from(pts, .008, .5))
    # a low rail follows the curtain
    path = [V((-.60 + 1.20 * k / 24, .21 * math.sin((-.036 + 1.072 * k / 24) * 2 * math.pi), z + .02)) for k in range(25)]
    b.sweep(path, .016, "Frame", 8, 50, .004)
    return b, out


MONUMENTS = [first_light, two_ways, mixing, stained_glass, carry, spectrum, colour_mirrors, bent_light, light_guides, aurora]


def build(index):
    base, shards = MONUMENTS[index]()
    obs = [base.build()]
    obs[0].name = "Base"
    for i, (m, c) in enumerate(shards):
        o = m.build(c); o.name = "Shard_%02d" % (i + 1); o.data.name = o.name
        obs.append(o)
    return obs
