"""Mounts and board parts. Language: square + bolts = fixed, inlaid ring = turns, scalloped rim = can be carried, circle around it = both."""
from pp_lib import *

RING_OUT, RING_IN = .362, .338


def _body(m, outline, grooved):
    n = len(outline)
    at = lambda q, z: [Vector((v.x, v.y, z)) for v in q]
    rings = [at(inset(outline, .012), .006), at(outline, .018), at(outline, .085), at(inset(outline, .012), MOUNT_TOP)]
    if grooved:   # the groove needs round loops with the same number of points
        a0 = math.atan2(outline[0].y, outline[0].x)
        for r, z in ((RING_OUT, MOUNT_TOP), (RING_OUT, .106), (RING_IN, .106), (RING_IN, MOUNT_TOP)):
            rings.append(at(circle(r, n, phase=a0), z))
        m.ring(circle(RING_OUT - .003, 36), circle(RING_IN + .003, 36), .1075, .118, "Glow", .003)
    m.loft(rings, "Frame", 40)


def _scallop(n=56, lobes=8, r=.403, a=.024):
    out = []
    for i in range(n):
        t = 2 * math.pi * i / n
        k = r + a * math.cos(lobes * t)
        out.append(Vector((k * math.cos(t), k * math.sin(t))))
    return out


def mount_turn():
    m = Model("MountTurn"); _body(m, circle(.41, 40), True); return m


def mount_fixed():
    m = Model("MountFixed")
    _body(m, rounded(rect(.82, .82), .06, 2), False)
    for x in (-1, 1):
        for y in (-1, 1):
            m.lathe([(.046, .123), (.046, .138), (.034, .150)], "Frame", 6, 20, matrix=Matrix.Translation((x * .338, y * .338, 0)))
    return m


def mount_carry():
    m = Model("MountCarry"); _body(m, _scallop(), False); return m


def mount_carry_turn():
    """The gear with a circle around it, so that it differs at a glance from a gear that cannot turn."""
    m = Model("MountCarryTurn"); _body(m, _scallop(), False)
    # A plain band carries the light; a small gap keeps the teeth readable.
    at = lambda r, z: [Vector((v.x, v.y, z)) for v in circle(r, 40)]
    m.closed([at(.490, .026), at(.484, .050), at(.440, .050), at(.434, .026)], "Frame")
    m.ring(circle(.477, 40), circle(.447, 40), .053, .060, "Glow", .003)
    return m


def tile():
    m = Model("Tile")
    m.slab(rounded(rect(.96, .96), .04, 2), -.068, 0, "Stone", .012)
    m.slab(rect(1, 1), -.12, -.071, "Frame", 0.0, FLAT)
    return m


def socket():
    """An empty place: the outline of the scalloped mount that fits here, with its hub."""
    m = Model("Socket")
    m.ring(_scallop(56, 8, .438, .032), _scallop(56, 8, .414, .032), .012, .022, "Glow", .003)
    m.ring(circle(.160, 16), circle(.120, 16), .004, .012, "Frame", .003)
    m.ring(circle(.148, 16), circle(.132, 16), .014, .021, "Glow", .002)
    return m


def edge():
    """Belongs to a border cell, on its north side. Turn it for the other sides."""
    m = Model("Edge")
    prof = [(.504, -.12), (.62, -.12), (.62, .015), (.605, .03), (.519, .03), (.504, .015)]
    m.loft([[Vector((x, y, z)) for y, z in prof] for x in (-.5, .5)], "Frame", 50)
    return m


def corner():
    """Belongs to a corner cell, outside its north-east corner."""
    m = Model("Corner")
    lo, hi = .5, .62
    # quarter turn of the edge profile around the point (0.5, 0.5)
    prof = [(.004, -.12), (.12, -.12), (.12, .015), (.105, .03), (.019, .03), (.004, .015)]
    m.loft([[Vector((lo + d * math.cos(a), lo + d * math.sin(a), z)) for d, z in prof] for a in (math.pi / 2 * k / 8 for k in range(9))], "Frame", 50)
    return m


MOUNTS = {"MountTurn": mount_turn, "MountFixed": mount_fixed, "MountCarry": mount_carry, "MountCarryTurn": mount_carry_turn}
BOARD = {"Tile": tile, "Socket": socket, "Edge": edge, "Corner": corner}
