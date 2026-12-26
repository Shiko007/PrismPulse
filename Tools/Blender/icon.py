"""A glass prism splits a white beam. Renders with a clear background: blender -b --python icon.py -- out.png
icon_finish.py turns the render into the app icon and the home screen picture."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pp_lib import *

reset()
S = bpy.context.scene
STAND = Matrix.Rotation(math.radians(90), 4, 'X')     # outlines drawn in x/y stand up facing the camera


def node_material(name, build):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(build(nt), out.inputs[0])
    return m


def emission(color, k):
    def f(nt):
        e = nt.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value, e.inputs[1].default_value = (*color, 1), k
        return e.outputs[0]
    return f


def glass(nt):
    n, l = nt.nodes, nt.links
    clear, gloss, tint = n.new("ShaderNodeBsdfTransparent"), n.new("ShaderNodeBsdfGlossy"), n.new("ShaderNodeEmission")
    clear.inputs[0].default_value = (.80, .84, .97, 1)
    gloss.inputs["Roughness"].default_value = .06
    gloss.inputs[0].default_value = (.92, .95, 1, 1)
    tint.inputs[0].default_value, tint.inputs[1].default_value = (.26, .32, .9, 1), .95
    fres = n.new("ShaderNodeLayerWeight"); fres.inputs[0].default_value = .42
    body, mix = n.new("ShaderNodeMixShader"), n.new("ShaderNodeMixShader")
    body.inputs[0].default_value = .17
    l.new(clear.outputs[0], body.inputs[1]); l.new(tint.outputs[0], body.inputs[2])
    l.new(fres.outputs["Fresnel"], mix.inputs[0]); l.new(body.outputs[0], mix.inputs[1]); l.new(gloss.outputs[0], mix.inputs[2])
    return mix.outputs[0]


def solid(name, mat, make):
    m = Model(name); make(m); o = m.build(); o.data.materials[0] = mat; return o


R, D = .86, .25
C = Vector((-.02, -.15))
tri = [C + Vector((R * math.cos(a), R * math.sin(a))) for a in (math.radians(d) for d in (90, 210, 330))]
solid("prism", node_material("glass", glass), lambda m: m.slab(rounded(tri, .08, 5), -D, D, "Glass", .055, 40, matrix=STAND, seg=3))

# the light, all in the middle plane of the prism; neighbouring pieces share their corners exactly
def side(z, s): return Vector((C.x + s * math.tan(math.radians(30)) * (C.y + R - z), z))   # a point on the left (-1) or right (1) face

def band(name, color, k, a_top, a_low, b_top, b_low):
    solid(name, node_material(name, emission(color, k)), lambda m: m.slab([a_low, b_low, b_top, a_top], -.012, .012, "Glow", 0, FLAT, matrix=STAND))

top, low, far = .035, -.075, 1.7
band("white", (1, 1, 1), 1.5, Vector((-far, -.32)), Vector((-far, -.44)), side(top, -1), side(low, -1))
for i, (name, color, t, l, ft, fl) in enumerate((("red", (1, .035, .07), .19, .075, .20, -.07), ("green", (.02, .75, .10), .05, -.065, -.27, -.54),
                                                 ("blue", (.03, .13, 1), -.09, -.205, -.74, -1.02))):
    p = lambda k: side(top, -1).lerp(side(low, -1), k / 3)
    band(name + "_in", color, .95, p(i), p(i + 1), side(t, 1), side(l, 1))
    band(name, color, 1.25, side(t, 1), side(l, 1), Vector((far, ft)), Vector((far, fl)))

def card(loc, size, k, aim=(0, 0, 0)):
    d = bpy.data.lights.new("card", 'AREA'); d.energy, d.size, d.color = k, size, (.75, .82, 1)
    o = bpy.data.objects.new("card", d); o.location = loc
    o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); S.collection.objects.link(o)
card((-2.2, -2.0, 2.6), 1.6, 230); card((2.4, -1.2, 2.2), 1.0, 100); card((0, 2.5, -2.0), 2.0, 60); card((0, -.5, 3.0), .8, 60)
S.world = bpy.data.worlds.new("w"); S.world.use_nodes = True
S.world.node_tree.nodes["Background"].inputs[0].default_value = (.035, .035, .11, 1)

cam = bpy.data.cameras.new("cam"); cam.angle = math.radians(20)
o = bpy.data.objects.new("cam", cam); S.collection.objects.link(o); S.camera = o
o.location = (-1.1, -5.35, .95)
o.rotation_euler = (Vector((0, 0, 0)) - o.location).to_track_quat('-Z', 'Y').to_euler()

S.render.engine = 'CYCLES'
try:
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'METAL'; p.get_devices()
    for d in p.devices: d.use = True
    S.cycles.device = 'GPU'
except Exception as e: print("CPU render", e)
S.cycles.samples, S.cycles.use_denoising, S.cycles.transparent_max_bounces = 160, True, 32
S.render.film_transparent = True
S.render.resolution_x = S.render.resolution_y = 1024
S.view_settings.view_transform = 'Standard'
S.render.image_settings.color_mode = 'RGBA'
S.render.filepath = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
bpy.ops.render.render(write_still=True)
