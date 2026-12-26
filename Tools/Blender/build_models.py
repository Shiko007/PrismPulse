"""Builds, checks and exports every model: blender -b --factory-startup --python build_models.py"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pp_lib import *
import pieces, board, monuments, checks

slots, problems, facts = {}, [], []


def done(objects, rel, limit):
    slots[rel] = {o.name: [m.name for m in o.data.materials] for o in objects} if len(objects) > 1 else [m.name for m in objects[0].data.materials]
    for o in objects: facts.append("%s|%s|%s|%s" % (rel, o.name, ",".join(m.name for m in o.data.materials), " ".join("%.4f" % v for v in checks.fingerprint(o))))
    tris = sum(len(o.data.polygons) for o in objects)
    found = checks.solids(objects) + checks.crossings(objects)
    if tris > limit: found.append("%d triangles, limit %d" % (tris, limit))
    if rel.startswith(("Pieces", "Mounts")): found += checks.bounds(objects[0])
    if rel.startswith("Pieces"): found += checks.beam(objects[0])
    lo, hi = checks.extent(objects)
    print("MODEL %-26s %5d tris  x %.3f..%.3f  y %.3f..%.3f  z %.3f..%.3f" % (rel, tris, lo.x, hi.x, lo.y, hi.y, lo.z, hi.z))
    for p in found: problems.append(rel + ": " + p); print("  PROBLEM", p)
    export(objects, rel)


reset()
for folder, group in (("Pieces", pieces.PIECES), ("Mounts", board.MOUNTS), ("Board", board.BOARD)):
    for name, make in group.items(): done([make().build()], folder + "/" + name, 1500)
for i in range(10):
    reset()
    done(monuments.build(i), "Monuments/Monument%02d" % (i + 1), 6000)
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "slots.json"), "w") as f: json.dump(slots, f, indent=1)
# what Unity must see after import; read by Assets/_Game/Art/Editor/ArtCheck.cs
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "expected.txt"), "w") as f: f.write("\n".join(facts) + "\n")
print("PROBLEMS:", len(problems))
if problems: sys.exit(1)
