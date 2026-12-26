# Levels: how they are made and how hard they are

360 levels in `Assets/_Game/Resources/Levels/chapter01.txt` to `chapter10.txt`, one line each (format: `LevelCodec.cs`).
19 are hand-made lessons (`Tools/LevelForge/Teaching.cs`), the rest come from `LevelGenerator`, chosen from about 20,000 candidates (`Tools/LevelForge/Campaign.cs`).

## How a level is made

1. Draw a solved board on a pattern of cells (free, lattice, checker, diamond, frame and so on), often symmetrical.
2. Change it step by step (add, move, turn, swap a piece, a crystal or a socket), scramble it, rate it, and keep changes that fit the wish list better.
3. Every place in the campaign has its own wish: an idea, a difficulty, how many pieces, how many moves, how big a board. Pieces grow evenly, from 4 early in chapter 1 to about 17 in chapter 10.
4. Many candidates are made for each place and the one that fits best is kept. Boards with more than 60% of their pieces in the same places, in any rotation or mirror image, count as copies.
5. One new idea comes about every 5 to 12 levels, and all are known after level 26 of chapter 2. After that all ideas are mixed, and each chapter has one in the spotlight.
6. Players found the first version of chapter 1 too easy and repetitive. So from level 9 on, following the light is not enough and random tapping counts against a level. A level that repeats the kinds, colours, size or par of the four before it also counts as worse.

There is no half mirror (a piece that reflects and passes the same light). Players found it confusing, so all levels were made again without it.
`Assets/_Game/Meta/LevelMoves.cs` tells saves of version 1 where each level went; since then the stars stay in their places, whatever level stands there.

## How difficulty is measured

`LevelRater` explores every sensible line of play and combines, in this order of weight:

- **Luck**: the chance that following the light with sensible random choices works first time. "Sensible" means the light goes on to something and spoils no crystal.
- **Thinking**: positions left after dropping lines that can no longer work.
- **Traps**: dead ends that already light a crystal.
- Pieces that must serve two beams, and a little for the number of moves. A board that falls apart into separate little puzzles counts for less.

The weights were chosen by looking at a more human simulated player, who keeps what already works, retries the rest and sometimes starts over.
Over the campaign the correlation between difficulty and the log of the passes that player needs was 0.79 (measured on an earlier set of levels).

Hard rules, checked by `CampaignTests` and `LevelForge verify` for all 360:

- The stored solution works in exactly Par moves and the solver proves nothing shorter exists.
- Every solution needs at least one idea, no piece appears before its lesson, and any six levels in a row need several different ideas (2 in chapter 1, 3 in chapters 2 and 3, then 4).
- Outside lessons: at least 4 moves (2 in chapter 1, 3 in chapter 2). From chapter 3 on, a bot that follows the beam and takes the first sensible option at each piece fails, also when it prefers options that hit a crystal.
- Difficulty rises within and across chapters, every sixth level is a breather.

## Results

| Ch | Ideas needed | Difficulty first 6 / last 6 | Par min-median-max | Follower solves | Passes median (first 12 / last 12) | Random taps solve | One solution | Need a carry | Boards |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 23 11 8 8 10 0 0 0 | 7 / 19 | 2-4-6 | 1 of 25 | 8 / 17 | 54% | 100% | 32% | 4 sizes |
| 2 | 23 10 5 20 16 19 5 7 | 20 / 33 | 4-5-6 | 0 of 30 | 25 / 49 | 20% | 96% | 66% | 4 sizes |
| 3 | 28 10 5 22 22 27 3 15 | 28 / 38 | 4-6-7 | 0 of 34 | 56 / 133 | 11% | 94% | 64% | 5 sizes |
| 4 | 32 14 14 13 22 22 5 15 | 31 / 44 | 5-7-8 | 0 of 36 | 72 / 147 | 12% | 88% | 36% | 4 sizes |
| 5 | 35 17 8 20 31 26 4 14 | 37 / 49 | 5-8-9 | 0 of 36 | 113 / 614 | 5% | 83% | 55% | 5 sizes |
| 6 | 36 16 7 24 30 23 3 14 | 41 / 54 | 5-8-10 | 0 of 36 | 213 / 429 | 5% | 80% | 66% | 4 sizes |
| 7 | 35 19 5 26 17 31 6 13 | 44 / 60 | 5-8-12 | 0 of 36 | 283 / 2000 | 3% | 75% | 72% | 4 sizes |
| 8 | 36 15 8 21 24 30 13 19 | 46 / 58 | 5-8-11 | 0 of 36 | 317 / 848 | 1% | 83% | 58% | 4 sizes |
| 9 | 36 15 8 26 25 26 4 21 | 51 / 64 | 5-9-11 | 0 of 36 | 432 / 1154 | 2% | 77% | 72% | 3 sizes |
| 10 | 35 15 8 22 26 31 5 22 | 51 / 65 | 5-9-11 | 0 of 36 | 809 / 2000 | 2% | 61% | 61% | 3 sizes |

"Ideas needed" counts the levels whose every solution needs mirror, mixing, filter, carry, prism, colour mirror, wedge and fibre, in this order.
"Passes" is the median for the human-like player (cap 2000). "Random taps" is the share of random tappers who finish within 20 x Par actions.

Hints from messed-up positions: median 0.2 ms, 95% under 3 ms, worst 9 ms on this Mac.
Daily and endless: median about 50 ms, worst 338 ms on one thread of this Mac (busy at the time), difficulty 35 to 60 (daily) and from 28 to about 60 (endless); no phone has been measured.

## Lesson tags

Chapter 1: `teach:` + turn, mirror, path (1 to 3), choice (5), mixing, lamp (6, 7), filter (9), carry, swap (14, 15), prism, prism-join (21, 22).
Chapter 2: dichroic, dichroic-chain (1, 2), wedge, diagonal (13, 14), fiber, fiber-ends (25, 26).
Chapter 3: spectrum, journey (1, 2).
The first lesson of each idea is guided: the piece to touch is marked after every move (`ChapterCatalog.Steps`).
Level 36 of each chapter has the tag `finale` and is symmetrical.

## Daily and endless

Making a good board from nothing takes seconds, so about 3,400 good seeds were tried beforehand (`SeedBank`). A daily or endless puzzle picks one of them and runs the
generator with that seed: same result everywhere. **If the generator, the rater, `LevelSpec.ForTheme` or `LevelSpec.Quick` changes, run `LevelForge bank` again**; the old seeds
would still give valid levels, but not picked ones, and dailies would change. The daily goes through eight ideas in eight days.

## Weak spots

- Two people have played earlier versions; nobody has played these levels yet. The rating ranks levels well for simulated players; real players may find some optics harder than it thinks (diagonal light and prism joining are the likely ones).
- About a third of the levels in chapters 9 and 10 have two or three different solutions (never more). Par is always the shortest.
- Without the half mirror, levels about mixing and bent light seldom get very hard, so they stand at the easier places of each wave.
- In chapters 8 to 10 the difficulty of single levels scatters more around the curve than elsewhere.
- Some boards contain a decoy that a good player rules out at a glance.
- Finales are symmetrical in layout, not in their solution.

## Commands

`dotnet run -c Release --project Tools/LevelForge help` lists them. To make the campaign again: `campaign FOLDER 60 10`, then `verify FOLDER` (about ten minutes; candidates are kept in `FOLDER/candidates.txt`, so a second run is fast).
To look at levels: `... dump FILE 5 6 7 | python3 Tools/LevelForge/draw.py out.png`.
