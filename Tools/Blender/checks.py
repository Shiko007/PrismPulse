"""Numeric checks on every model."""
import bmesh, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pp_lib import BEAM

DIRS = [Vector((math.sin(math.radians(45 * i)), math.cos(math.radians(45 * i)), 0)) for i in range(8)]   # N, NE, E ...
# Sides (as directions from the centre) where light must come and go freely.
OPEN = {"Target": range(8), "Filter": range(8), "Mirror": [0, 2, 4, 6, 3, 7], "Dichroic": [0, 2, 4, 6, 3, 7],
        "FlatMirror": [0, 1, 3, 4, 5, 7], "Prism": [0, 2, 4, 6], "Wedge": [4, 1], "Fiber": [], "Source": [], "Wall": []}


def extent(objects):
    pts = [o.location + v.co for o in objects for v in o.data.vertices]
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])


def parts(ob):
    """Separate closed parts as (vertices, triangles, slot)."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    seen, out = set(), []
    for f in bm.faces:
        if f in seen: continue
        stack, isle = [f], []
        seen.add(f)
        while stack:
            g = stack.pop(); isle.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen: seen.add(h); stack.append(h)
        idx = {}
        for g in isle:
            for v in g.verts: idx.setdefault(v, len(idx))
        out.append(([v.co + ob.location for v in idx], [tuple(idx[v] for v in g.verts) for g in isle], ob.data.materials[isle[0].material_index].name))
    bm.free()
    return out


def solids(objects):
    out = []
    for o in objects:
        bm = bmesh.new(); bm.from_mesh(o.data)
        bad = [e for e in bm.edges if len(e.link_faces) != 2 or not e.is_contiguous]
        if bad: out.append("%s: %d open or badly wound edges" % (o.name, len(bad)))
        if bm.calc_volume(signed=True) <= 0: out.append(o.name + ": inside out")
        thin = [f for f in bm.faces if f.calc_area() < 1e-8]
        if thin: out.append("%s: %d empty triangles" % (o.name, len(thin)))
        bm.free()
    return out


def crossings(objects):
    trees = [(o.name, slot, BVHTree.FromPolygons(v, t)) for o in objects for v, t, slot in parts(o)]
    out = []
    for i, a in enumerate(trees):
        for b in trees[i + 1:]:
            if a[2].overlap(b[2]): out.append("parts touch: %s %s / %s %s" % (a[0], a[1], b[0], b[1]))
    return out


def bounds(ob):
    lo, hi = extent([ob])
    out = []
    half = .49 if ob.name.startswith("MountCarryTurn") else .43   # its circle fills the cell
    if max(-lo.x, -lo.y, hi.x, hi.y) > half + 1e-5: out.append("wider than %.2f" % (2 * half))
    if hi.z >= .8: out.append("too high")
    if lo.z < 0: out.append("below the floor")
    return out


def beam(ob, radius=.035):
    """No metal or stone may stand in the way of a beam at any side the optic uses."""
    out = []
    solid = [BVHTree.FromPolygons(v, t) for v, t, s in parts(ob) if s in ("Frame", "Stone", "Glow") and not (ob.name.startswith("Target") and s == "Glow")]
    for d in OPEN[ob.name.split(".")[0]]:
        side = Vector((DIRS[d].y, -DIRS[d].x, 0))
        for a, b in ((0, 0), (radius, 0), (-radius, 0), (0, radius), (0, -radius)):
            p = Vector((0, 0, BEAM)) + side * a + Vector((0, 0, b))
            if any(t.ray_cast(p, DIRS[d], .7)[0] for t in solid): out.append("beam blocked towards %d" % d); break
    return out


def fingerprint(ob):
    """Bounds and centre in Unity axes, plus the diagonal moment that tells "/" from "\\"."""
    lo, hi = extent([ob])
    xz = x = z = 0
    for f in ob.data.polygons:
        c = ob.location + f.center
        xz += f.area * c.x * c.y; x += f.area * c.x; z += f.area * c.y
    return (lo.x, lo.z, lo.y, hi.x, hi.z, hi.y, x, z, xz)
