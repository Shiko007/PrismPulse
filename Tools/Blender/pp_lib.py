"""Shared modelling helpers for Prism Pulse.

Authoring space: X = east, Y = north, Z = up, 1 unit = 1 cell. The exporter turns that into Unity
(X east, Y up, Z north) with identity rotation and scale 1.
Every part is a closed solid. Parts never touch or cross: they keep a gap of at least GAP.
"""
import bpy, bmesh, math, os, json
from mathutils import Vector, Matrix

SLOTS = ["Frame", "Glass", "Glow", "Mirror", "Stone"]   # slot order in every model (missing ones are skipped)
MOUNT_TOP = 0.12      # height of the top of every mount
SEAT = 0.122          # where optics start
BEAM = 0.35           # height of the beam centre
GAP = 0.003
SMOOTH, FLAT = 50.0, 1.0

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "_Game", "Art", "Models")


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'


def slot_material(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


# ---------------------------------------------------------------- 2D outlines (counter-clockwise)

def rect(w, h, cx=0, cy=0):
    return [Vector((cx + x * w / 2, cy + y * h / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]


def circle(r, n=32, cx=0, cy=0, phase=0.0):
    return [Vector((cx + r * math.cos(phase + 2 * math.pi * i / n), cy + r * math.sin(phase + 2 * math.pi * i / n)))
            for i in range(n)]


def ccw(p):
    p = [Vector(v) for v in p]
    a = sum(p[i - 1].x * p[i].y - p[i].x * p[i - 1].y for i in range(len(p)))
    return p if a > 0 else p[::-1]


def rounded(p, r, seg=3):
    """Round the corners of an outline (r may be a list, one radius per corner)."""
    p = [Vector(v) for v in p]
    out = []
    for i, c in enumerate(p):
        rr = r[i] if isinstance(r, (list, tuple)) else r
        a, b = (p[i - 1] - c), (p[(i + 1) % len(p)] - c)
        if rr <= 0:
            out.append(c); continue
        u, v = a.normalized(), b.normalized()
        half = u.angle(v) / 2
        d = rr / math.tan(half)
        centre = c + (u + v).normalized() * (rr / math.sin(half))
        s, e = c + u * d - centre, c + v * d - centre
        sweep = s.angle_signed(e)
        for k in range(seg + 1):
            t = -sweep * k / seg
            out.append(centre + Vector((s.x * math.cos(t) - s.y * math.sin(t), s.x * math.sin(t) + s.y * math.cos(t))))
    return out


def inset(p, d):
    out = []
    for i, c in enumerate(p):
        e0, e1 = (c - p[i - 1]).normalized(), (p[(i + 1) % len(p)] - c).normalized()
        n0, n1 = Vector((-e0.y, e0.x)), Vector((-e1.y, e1.x))
        m = n0 + n1
        out.append(c + m * (d / max(0.25, 1 + n0.dot(n1))))
    return out


def rot2(p, deg):
    a = math.radians(deg)
    return [Vector((v.x * math.cos(a) - v.y * math.sin(a), v.x * math.sin(a) + v.y * math.cos(a))) for v in p]


def stadium(half, r, n=8):
    """Capsule outline along X: straight part from -half to +half, round ends of radius r."""
    out = [Vector((half + r * math.sin(math.pi * i / n), -r * math.cos(math.pi * i / n))) for i in range(n + 1)]
    return out + [-v for v in out]


# ---------------------------------------------------------------- solids

class Model:
    """Collects closed solids with a slot and a smoothing angle, then becomes one mesh object."""

    def __init__(self, name):
        self.name = name
        self.verts, self.faces, self.colors = [], [], []   # face: (indices, slot, smoothing angle, part)
        self.part = 0

    def add(self, verts, faces, slot, smooth=SMOOTH, matrix=None, color=(1, 1, 1, 1)):
        base = len(self.verts)
        self.verts += [(matrix @ Vector(v)) if matrix else Vector(v) for v in verts]
        self.colors += [color] * len(verts)
        self.faces += [(tuple(base + i for i in f), slot, smooth, self.part) for f in faces]
        self.part += 1

    def loft(self, rings, slot, smooth=SMOOTH, matrix=None, color=(1, 1, 1, 1)):
        """Rings of equal length, bottom to top, counter-clockwise; the ends are closed (a one-point ring is a tip)."""
        verts, faces, idx = [], [], []
        for ring in rings:
            idx.append(list(range(len(verts), len(verts) + len(ring))))
            verts += [Vector(v) for v in ring]
        n = max(len(r) for r in rings)
        for a, b in zip(idx, idx[1:]):
            for i in range(n):
                j = (i + 1) % n
                if len(a) == 1: faces.append((a[0], b[j], b[i]))
                elif len(b) == 1: faces.append((a[i], a[j], b[0]))
                else: faces.append((a[i], a[j], b[j], b[i]))
        if len(idx[0]) > 1: faces.append(tuple(reversed(idx[0])))
        if len(idx[-1]) > 1: faces.append(tuple(idx[-1]))
        self.add(verts, faces, slot, smooth, matrix, color)

    def slab(self, outline, z0, z1, slot, bevel=0.01, smooth=SMOOTH, matrix=None, color=(1, 1, 1, 1), bottom=True, seg=1):
        """Extruded outline with bevelled top and bottom edges."""
        p = ccw(outline)
        at = lambda q, z: [Vector((v.x, v.y, z)) for v in q]
        steps = [(bevel * (1 - math.sin(math.pi / 2 * k / seg)), bevel * (1 - math.cos(math.pi / 2 * k / seg))) for k in range(seg + 1)]
        if bevel <= 0: return self.loft([at(p, z0), at(p, z1)], slot, smooth, matrix, color)
        rings = [at(inset(p, i), z0 + h) for i, h in steps] if bottom else [at(p, z0)]
        rings += [at(inset(p, i), z1 - h) for i, h in reversed(steps)]
        self.loft(rings, slot, smooth, matrix, color)

    def ring(self, outer, inner, z0, z1, slot, bevel=0.006, smooth=SMOOTH, matrix=None, color=(1, 1, 1, 1)):
        """Closed band between two outlines with the same number of points."""
        o, i = ccw(outer), ccw(inner)
        n, loops = len(o), []
        at = lambda q, z: [Vector((v.x, v.y, z)) for v in q]
        b = bevel
        loops = [at(inset(o, b), z0), at(o, z0 + b), at(o, z1 - b), at(inset(o, b), z1),
                 at(inset(i, -b), z1), at(i, z1 - b), at(i, z0 + b), at(inset(i, -b), z0)]
        self.closed(loops, slot, smooth, matrix, color)

    def closed(self, loops, slot, smooth=SMOOTH, matrix=None, color=(1, 1, 1, 1)):
        """Torus-like solid: loops connect in a circle."""
        n = len(loops[0]); m = len(loops)
        verts = [v for l in loops for v in l]
        faces = [(a * n + i, a * n + (i + 1) % n, ((a + 1) % m) * n + (i + 1) % n, ((a + 1) % m) * n + i)
                 for a in range(m) for i in range(n)]
        self.add(verts, faces, slot, smooth, matrix, color)

    def lathe(self, profile, slot, seg=32, smooth=SMOOTH, matrix=None, color=(1, 1, 1, 1)):
        """Turned solid from (radius, height) points, bottom to top."""
        rings = []
        for r, z in profile:
            rings.append([Vector((0, 0, z))] if r < 1e-6 else
                         [Vector((r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)])
        self.loft(rings, slot, smooth, matrix, color)

    def torus(self, R, r, z, slot, seg=28, tube=6, cx=0, cy=0, matrix=None):
        loops = [[Vector((cx + (R + r * math.cos(t)) * math.cos(a), cy + (R + r * math.cos(t)) * math.sin(a), z + r * math.sin(t)))
                  for a in (2 * math.pi * k / seg for k in range(seg))]
                 for t in (2 * math.pi * (j + .5) / tube for j in range(tube))]
        self.closed(loops, slot, 75, matrix)

    def sweep(self, path, radius, slot, tube=8, smooth=SMOOTH, bevel=0.0):
        """Round bar along a path of points; radius is a number or one per point."""
        path = [Vector(p) for p in path]
        n = len(path)
        rad = radius if isinstance(radius, (list, tuple)) else [radius] * n
        tang = [(path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized() for i in range(n)]
        up = Vector((0, 0, 1)) if abs(tang[0].z) < .9 else Vector((1, 0, 0))
        side = tang[0].cross(up).normalized()
        rings = []
        for i in range(n):
            side = (side - tang[i] * side.dot(tang[i])).normalized()
            up = side.cross(tang[i])
            ring = lambda c, r: [c + (side * math.cos(a) + up * math.sin(a)) * r for a in (-2 * math.pi * k / tube for k in range(tube))]
            if bevel and i == 0: rings += [ring(path[0], rad[0] - bevel), ring(path[0] + tang[0] * bevel, rad[0])]
            elif bevel and i == n - 1: rings += [ring(path[i] - tang[i] * bevel, rad[i]), ring(path[i], rad[i] - bevel)]
            else: rings.append(ring(path[i], rad[i]))
        self.loft(rings, slot, smooth)

    def hull(self, points, slot, bevel=0.0, smooth=SMOOTH, matrix=None):
        """Convex solid around the points, edges softened."""
        bm = bmesh.new()
        for p in points: bm.verts.new(p)
        bmesh.ops.convex_hull(bm, input=bm.verts)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        bmesh.ops.dissolve_limit(bm, angle_limit=0.01, verts=bm.verts, edges=bm.edges)
        if bevel:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, profile=.5, affect='EDGES', clamp_overlap=True)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.verts.index_update()
        self.add([v.co.copy() for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces], slot, smooth, matrix)
        bm.free()

    # ---- to Blender

    def build(self, origin=(0, 0, 0)):
        origin = Vector(origin)
        used = [s for s in SLOTS if any(f[1] == s for f in self.faces)]
        bm = bmesh.new()
        ang, part = bm.faces.layers.float.new("ang"), bm.faces.layers.int.new("part")
        col = bm.verts.layers.float_color.new("Col") if any(c != (1, 1, 1, 1) for c in self.colors) else None
        vs = [bm.verts.new(v - origin) for v in self.verts]
        if col:
            for v, c in zip(vs, self.colors): v[col] = c
        for idx, slot, a, p in self.faces:
            f = bm.faces.new([vs[i] for i in idx])
            f.material_index, f[ang], f[part], f.smooth = used.index(slot), a, p, True
        bm.normal_update()
        # keep every part pointing outwards
        for p in range(self.part):
            fs = [f for f in bm.faces if f[part] == p]
            vol = sum(f.calc_center_median().dot(f.normal) * f.calc_area() for f in fs)
            if vol < 0: bmesh.ops.reverse_faces(bm, faces=fs)
        # Corner normals come from the whole polygons, so the way they are cut into triangles never shows in the shading.
        bm.normal_update()
        source = bm.faces.layers.int.new("source")
        area, corner = {f: f.calc_area() for f in bm.faces}, {}
        for i, f in enumerate(bm.faces):
            f[source] = i
            limit = math.cos(math.radians(f[ang])) - 1e-6
            for v in f.verts:
                n = Vector()
                for g in v.link_faces:
                    if g.normal.dot(f.normal) >= limit: n += g.normal * area[g]
                corner[i, v] = (n if n.length > 0 else f.normal).normalized()
        bmesh.ops.triangulate(bm, faces=bm.faces, quad_method='SHORT_EDGE', ngon_method='BEAUTY')
        bm.faces.sort(key=lambda f: f.material_index)
        bm.faces.index_update()
        normals = [corner[f[source], l.vert] for f in bm.faces for l in f.loops]
        me = bpy.data.meshes.new(self.name)
        for s in used: me.materials.append(slot_material(s))
        bm.to_mesh(me); bm.free()
        me.normals_split_custom_set(normals)
        ob = bpy.data.objects.new(self.name, me)
        ob.location = origin
        bpy.context.scene.collection.objects.link(ob)
        return ob


# ---------------------------------------------------------------- export

def export(objects, relative):
    path = os.path.join(MODELS, relative + ".fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    # Unity reads the standard FBX axes (forward -Z) without adding a rotation, but it negates X, so the board would
    # arrive turned by half a turn. Turning the vertices by half a turn here puts north on +Z and east on +X.
    half = Matrix.Rotation(math.pi, 4, 'Z')
    def turn():
        for o in objects: o.data.transform(half); o.location = half @ o.location
        bpy.context.view_layer.update()
    turn()
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF',
                             use_mesh_modifiers=False, bake_anim=False, colors_type='LINEAR', path_mode='STRIP')
    turn()
    return path
