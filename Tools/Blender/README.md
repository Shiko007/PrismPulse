# Models for Prism Pulse

`./build_all.sh models` rebuilds, checks and exports every FBX (seconds). `./build_all.sh` also renders the contact sheets in `docs/art`,
the app icon and the home screen picture. Needs Blender 5.3 (`BLENDER=/path` to override) and Python 3 with Pillow.

| File | What it holds |
|---|---|
| `pp_lib.py` | outlines, solids, normals, export |
| `pieces.py`, `board.py`, `monuments.py` | the shapes |
| `checks.py` | closed solids, no parts touching, size, triangle budget, beam path free |
| `preview.py`, `sheet.py` | contact sheets from the game camera |
| `slots.json` | material slots of every model, in submesh order |
| `expected.txt` | what Unity must see; `Prism Pulse/Check art models` compares |

## Agreed sizes

- Mounts stand on the floor (y = 0) and end at **y = 0.12**. Optics start at y = 0.122. Both have their origin at floor level in the cell centre,
  so put mount and optic at the same position. `Wall` stands on the floor itself and needs no mount.
- Beam centre y = 0.35, free of metal for a radius of 0.035 on every side the optic uses.
- Mount language: square with bolts = fixed; inlaid light ring = turns; scalloped rim = can be carried.
  All mounts look the same after a quarter turn, so they may turn with the optic or stay.
- `Socket` lies around a carry mount without touching it (radius 0.434 to 0.474).
- `Tile` is 1 x 1 with its top at y = 0 and goes down to -0.12. The dark skirt closes the gaps between tiles.
- `Edge` belongs to a border cell and lies outside its north side; `Corner` belongs to a corner cell and lies outside its north-east corner.
  Place both at the cell centre and turn them 90 degrees clockwise per side (0 north, 1 east; corner 0 north-east, 1 south-east).
- Sculptures: `Base` and `Shard_01` to `Shard_12`, each with its origin at its own centre, in lighting order. Every shard has a clear shell (`Glass`)
  and a core inside it (`Glow`).
- `Prism` has vertex colours: its three exit lights are red (west), green (north) and blue (east), everything else is white.
  A glow shader that multiplies by vertex colour shows them; one that ignores it shows plain white lights. Other models have no vertex colours.

## Axes

Authored X east, Y north, Z up. `pp_lib.export` writes files that Unity reads with identity rotation, scale 1, east +X, north +Z.
