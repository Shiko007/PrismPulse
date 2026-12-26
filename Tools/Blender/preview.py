"""Contact sheets from the game camera: blender -b --factory-startup --python preview.py -- <pieces|mounts|scene|monuments_a|monuments_b> <out.png>"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pp_lib import *
import pieces, board, monuments

COL = {k: tuple(((c / 255 + .055) / 1.055) ** 2.4 if c > 10 else c / 255 / 12.92 for c in bytes.fromhex(h)) for k, h in
       dict(red="FF3B4E", green="2EE66B", blue="3D7BFF", yellow="FFD23D", magenta="FF4FD8", cyan="35E0F0", white="F4F7FF").items()}


def material(name, color, metal=0, rough=.5, alpha=1.0, glow=0.0, vertex=False):
    if name in bpy.data.materials: return bpy.data.materials[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value, b.inputs["Alpha"].default_value = metal, rough, alpha
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (*color, 1), glow
    if vertex:
        a = m.node_tree.nodes.new("ShaderNodeVertexColor"); a.layer_name = "Col"
        m.node_tree.links.new(a.outputs["Color"], b.inputs["Emission Color"])
    if alpha < 1: m.surface_render_method = 'BLENDED'; m.use_transparency_overlap = False
    m.use_backface_culling = True
    return m


def dress(ob, color, lit=True, ring=.35):
    c = COL[color]
    has = "Col" in ob.data.color_attributes
    for i, m in enumerate(ob.data.materials):
        s = m.name.split(".")[0].split("_")[0]
        n = {"Frame": lambda: material("Frame_", (.035, .04, .065), .8, .38), "Stone": lambda: material("Stone_", (.028, .032, .06), 0, .62),
             "Mirror": lambda: material("Mirror_", (.85, .88, .95), 1, .12),
             "Glass": lambda: material("Glass_%s%d" % (color, lit), tuple(.25 + .75 * x for x in c) if color == "white" else c, 0, .06, .30 if color == "white" else .55, .12 if lit else .02),
             "Glow": lambda: material("Glow_%s%s%s%s" % (color, lit, has, ring), c, 0, .4, 1, (1.15 if lit else ring), has)}[s]()
        ob.data.materials[i] = n
    return ob


def copy(ob, x, y, r=0, z=0):
    o = ob.copy(); o.location = (x + ob.location.x, y + ob.location.y, z + ob.location.z)
    o.rotation_euler.z = -math.pi / 2 * r
    bpy.context.scene.collection.objects.link(o)
    return o


def studio(w, h, pitch, target, width, fov=14):
    s = bpy.context.scene
    s.render.engine = 'BLENDER_EEVEE'
    s.eevee.taa_render_samples = 48
    s.eevee.use_raytracing = False
    s.render.resolution_x, s.render.resolution_y = w, h
    s.view_settings.view_transform = 'Standard'
    s.world = bpy.data.worlds.new("w"); s.world.use_nodes = True
    # gradient sky so that metal and glass have something to reflect
    nt = s.world.node_tree
    tc, sep, ramp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (.004, .004, .012, 1), (.30, .36, .62, 1)
    ramp.color_ramp.elements[0].position = .25
    nt.links.new(tc.outputs["Generated"], sep.inputs[0]); nt.links.new(sep.outputs["Z"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], nt.nodes["Background"].inputs[0])
    lp, mix, bg = nt.nodes.new("ShaderNodeLightPath"), nt.nodes.new("ShaderNodeMixShader"), nt.nodes.new("ShaderNodeBackground")
    bg.inputs[0].default_value = (.006, .006, .018, 1)
    nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0]); nt.links.new(nt.nodes["Background"].outputs[0], mix.inputs[1])
    nt.links.new(bg.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], nt.nodes["World Output"].inputs[0])
    for rot, e, c in (((.6, -.5, 0), 2.6, (.85, .9, 1)), ((-.9, .5, 0), 1.0, (.6, .6, 1))):
        l = bpy.data.lights.new("sun", 'SUN'); l.energy, l.color, l.angle = e, c, .2
        o = bpy.data.objects.new("sun", l); o.rotation_euler = rot; s.collection.objects.link(o)
    cam = bpy.data.cameras.new("cam"); cam.angle = math.radians(fov); cam.clip_end = 500
    cam.sensor_fit = 'HORIZONTAL'
    o = bpy.data.objects.new("cam", cam); s.collection.objects.link(o); s.camera = o
    d = width / 2 / math.tan(math.radians(fov) / 2)
    p = math.radians(pitch)
    o.location = Vector(target) + Vector((0, -math.cos(p), math.sin(p))) * d
    o.rotation_euler = (math.pi / 2 - p, 0, 0)


KIND_COLOR = dict(Wall="white", Source="red", Target="green", Mirror="white", FlatMirror="white", Splitter="white", Filter="magenta",
                  Prism="white", Dichroic="cyan", Wedge="white", Fiber="yellow")


def beam(color, a, b):
    m = Model("beam"); m.sweep([a, b], .022, "Glow", 8)
    o = m.build(); o.data.materials[0] = material("Beam_" + color, COL[color], glow=1.3); return o


# a small solved board: (piece, x, y, rotation, colour, mount) and beams (colour, points)
SCENE = [("Source", 0, 1, 1, "white", "MountFixed"), ("Splitter", 1, 1, 0, "white", "MountTurn"), ("Prism", 1, 3, 0, "white", "MountCarryTurn"),
         ("Target", 0, 3, 0, "red", "MountFixed"), ("Filter", 1, 4, 0, "green", "MountCarry"), ("Target", 1, 5, 0, "green", "MountFixed"),
         ("Mirror", 2, 3, 0, "white", "MountTurn"), ("Target", 2, 5, 0, "blue", "MountFixed"), ("Dichroic", 3, 1, 0, "cyan", "MountTurn"),
         ("Mirror", 4, 1, 1, "white", "MountTurn"), ("Target", 4, 0, 0, "red", "MountFixed"), ("Fiber", 3, 3, 2, "yellow", "MountFixed"),
         ("Fiber", 4, 3, 0, "yellow", "MountTurn"), ("Target", 4, 5, 0, "cyan", "MountFixed"), ("Wall", 0, 5, 0, "white", None),
         ("Wedge", 1, 0, 0, "white", "MountCarry"), ("FlatMirror", 2, 0, 0, "white", "MountTurn"), ("Wall", 3, 4, 0, "white", None)]
BEAMS = [("white", (0, 1), (3, 1)), ("red", (3, 1), (4, 1)), ("white", (1, 1), (1, 3)), ("red", (1, 3), (0, 3)), ("green", (1, 3), (1, 5)), ("blue", (1, 3), (2, 3)),
         ("blue", (2, 3), (2, 5)), ("cyan", (3, 1), (3, 3)), ("cyan", (4, 3), (4, 5)), ("red", (4, 1), (4, 0))]


def scene(protos):
    t, so = dress(board.BOARD["Tile"]().build(), "white", False), dress(board.BOARD["Socket"]().build(), "white", False, .5)
    e, k = [dress(board.BOARD[n]().build(), "white", False) for n in ("Edge", "Corner")]
    protos += [t, so, e, k]
    for x in range(5):
        copy(e, x, 0, 2); copy(e, x, 5, 0)
        for y in range(6): copy(t, x, y)
    for y in range(6): copy(e, 0, y, 3); copy(e, 4, y, 1)
    for x, y, r in ((4, 5, 0), (4, 0, 1), (0, 0, 2), (0, 5, 3)): copy(k, x, y, r)
    copy(so, 2, 2)
    for kind, x, y, r, c, mount in SCENE:
        o = dress(pieces.PIECES[kind]().build(), c); protos.append(o); copy(o, x, y, r)
        if mount:
            o = dress(board.MOUNTS[mount]().build(), "white", False, .25); protos.append(o); copy(o, x, y)
            if "Carry" in mount: copy(so, x, y)
    for c, a, b in BEAMS: beam(c, (*a, BEAM), (*b, BEAM))
    studio(1000, 1240, 68, (2, 2.45, .1), 6.0)


def main(what, out):
    reset()
    if what == "scene":
        protos = []
        scene(protos)
        for p in protos: bpy.data.objects.remove(p)
    elif what in ("pieces", "mounts"):
        t = dress(board.BOARD["Tile"]().build(), "white", False)
        ms = {k: dress(f().build(), "white", False) for k, f in board.MOUNTS.items()}
        so = dress(board.BOARD["Socket"]().build(), "white", False, 1.2)
        ps = {k: dress(f().build(), KIND_COLOR[k]) for k, f in pieces.PIECES.items()}
        protos = [t, so, *ms.values(), *ps.values()]
        if what == "pieces":
            names = list(ps)
            for c, k in enumerate(names):
                for r in range(4):
                    copy(t, c, -r)
                    if k != "Wall": copy(ms["MountTurn"], c, -r)
                    copy(ps[k], c, -r, r)
            studio(1980, 700, 68, (5, -1.5, .1), 11.3)
        else:
            order = ["Mirror", "Splitter", "Dichroic", "Prism", "Source", "Target"]
            for r, mn in enumerate(ms):
                for c in range(7):
                    copy(t, c, -r)
                    if "Carry" in mn: copy(so, c, -r)
                    copy(ms[mn], c, -r)
                    if c: copy(ps[order[c - 1]], c, -r, c % 2)
            for c in range(7):
                copy(t, c, -4)
                if c % 2 == 0: copy(so, c, -4)
            e, k = [dress(board.BOARD[n]().build(), "white", False) for n in ("Edge", "Corner")]
            protos += [e, k]
            for c in range(7): copy(e, c, 0, 0); copy(e, c, -4, 2)
            for r in range(5): copy(e, 6, -r, 1); copy(e, 0, -r, 3)
            for x, y, r in ((6, 0, 0), (6, -4, 1), (0, -4, 2), (0, 0, 3)): copy(k, x, y, r)
            studio(1400, 1000, 68, (3, -2, .1), 7.8)
        for p in protos: bpy.data.objects.remove(p)
    else:
        first = 0 if what.endswith("_a") else 5
        for i in range(first, first + 5):
            for lit_row in (1, 0):
                obs = monuments.build(i)
                names = ["red", "magenta", "blue", "cyan", "green", "yellow"]
                for j, o in enumerate(obs):
                    lit = lit_row == 1 or j <= 5
                    dress(o, "white" if j == 0 else names[(j - 1) // 2], lit, .02)
                    o.location += Vector(((i - first) * 2.1, 0, lit_row * 2.35))
        studio(1500, 730, 8, (4.2, 0, 2.05), 10.6)
    bpy.context.scene.render.filepath = os.path.abspath(out)
    bpy.ops.render.render(write_still=True)


main(*sys.argv[sys.argv.index("--") + 1:])
