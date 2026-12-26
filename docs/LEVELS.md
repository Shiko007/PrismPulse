# Levels: how they are made and how hard they are

360 levels in `Assets/_Game/Resources/Levels/chapter01.txt` to `chapter10.txt`, one line each (format: `LevelCodec.cs`).
22 are hand-made lessons (`Tools/LevelForge/Teaching.cs`), the rest come from `LevelGenerator`, chosen from several hundred candidates per chapter.

## How a level is made

1. Draw a solved board on a pattern of cells (free, lattice, checker, diamond, frame and so on), often symmetrical.
2. Change it step by step (add, move, turn, swap a piece, a crystal or a socket), scramble it, rate it, and keep changes that fit the wish list better.
3. Pick 36 per chapter that follow the curve and differ in size, pattern, lamps and crystals. Boards with more than 55% of their pieces in the same places, in any rotation or mirror image, count as copies.
4. Mix (`Tools/LevelForge/Mix.cs`): the levels are dealt out again so that ideas are mixed instead of one per chapter.
5. Start (`Tools/LevelForge/Start.cs`): chapters 1 to 5 are made again with few pieces, because the first players found them crowded. From 3 pieces in chapter 1
   to at most 13 in chapter 5, small boards, and one new idea about every 9 to 12 levels until early in chapter 3.
   `Assets/_Game/Meta/LevelMoves.cs` tells saves of version 1 where each level went; stars in chapters 1 to 5 stay in their places.

## How difficulty is measured

`LevelRater` explores every sensible line of play and combines, in this order of weight:

- **Luck**: the chance that following the light with sensible random choices works first time. "Sensible" means the light goes on to something and spoils no crystal.
- **Thinking**: positions left after dropping lines that can no longer work.
- **Traps**: dead ends that already light a crystal.
- Pieces that must serve two beams, and a little for the number of moves. A board that falls apart into separate little puzzles counts for less.

The weights were chosen by looking at a more human simulated player, who keeps what already works, retries the rest and sometimes starts over.
Over the campaign the correlation between difficulty and the log of the passes that player needs is 0.79.

Hard rules, checked by `CampaignTests` and `LevelForge verify` for all 360:

- The stored solution works in exactly Par moves and the solver proves nothing shorter exists.
- Every solution needs at least one idea, no piece appears before its lesson, and any six levels in a row need several different ideas (2 in chapter 1, 3 in chapters 2 and 3, then 4).
- Outside lessons: at least 4 moves (2 in chapter 1, 3 in chapter 2). From chapter 3 on, a bot that follows the beam and takes the first sensible option at each piece fails, also when it prefers options that hit a crystal.
- Difficulty rises within and across chapters, every sixth level is a breather.

## Results

| Ch | Ideas needed (chapters 1 to 9 of the old order) | Difficulty first 6 / last 6 | Par min-median-max | Follower solves | Passes median (first 12 / last 12) | Random taps solve | One solution | Need a carry | Boards |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 26 14 4 3 0 0 0 0 0 | 1 / 15 | 2-3-5 | 8 of 26 | 4 / 18 | 96% | 96% | 0% | 2 sizes |
| 2 | 27 23 9 4 7 7 3 0 0 | 11 / 21 | 3-4-6 | 3 of 30 | 12 / 19 | 62% | 100% | 23% | 4 sizes |
| 3 | 21 23 10 7 11 4 10 5 7 | 20 / 32 | 4-5-7 | 0 of 30 | 31 / 47 | 33% | 100% | 36% | 3 sizes |
| 4 | 34 32 9 14 11 7 4 3 3 | 25 / 37 | 5-6-8 | 0 of 36 | 68 / 126 | 30% | 100% | 30% | 3 sizes |
| 5 | 36 33 14 9 19 8 7 3 3 | 31 / 46 | 5-7-9 | 0 of 36 | 51 / 671 | 13% | 97% | 52% | 3 sizes |
| 6 | 36 32 13 12 14 15 3 2 5 | 39 / 59 | 5-8-12 | 0 of 36 | 102 / 497 | 4% | 66% | 38% | 7 sizes |
| 7 | 35 33 13 8 13 10 16 4 5 | 43 / 64 | 5-8-11 | 0 of 36 | 162 / 707 | 5% | 47% | 36% | 8 sizes |
| 8 | 34 35 10 8 16 14 18 14 8 | 46 / 67 | 6-8-11 | 0 of 36 | 186 / 1211 | 4% | 66% | 44% | 6 sizes |
| 9 | 35 36 9 6 18 20 18 7 14 | 50 / 70 | 5-9-11 | 0 of 36 | 701 / 2000 | 1% | 75% | 50% | 7 sizes |
| 10 | 36 36 12 12 15 21 25 8 14 | 54 / 73 | 5-9-14 | 0 of 36 | 816 / 2000 | 1% | 50% | 41% | 5 sizes |

"Ideas needed" counts the levels whose every solution needs mirror, splitter, mixing, filter, carry, prism, colour mirror, wedge and fibre, in this order.
"Passes" is the median for the human-like player (cap 2000). "Random taps" is the share of random tappers who finish within 20 x Par actions.

Hints from messed-up positions: median 0.3 ms, 95% under 4 ms, worst 68 ms on this Mac.
Daily and endless: median 54 to 68 ms, worst 246 ms on one thread of this Mac (busy at the time), difficulty 35 to 60 (daily) and from 28 to about 60 (endless); no phone has been measured.

## Lesson tags

Chapter 1: `teach:` + turn, mirror, path (1 to 3), choice (6), splitter, branches (9, 10), mixing, lamp (17, 18), filter, filter-mix (26, 27).
Chapter 2: carry, swap (1, 2), prism, prism-join (13, 14), dichroic, dichroic-chain (25, 26).
Chapter 3: wedge, diagonal (1, 2), fiber, fiber-ends (13, 14), spectrum, journey (25, 26).
The first lesson of each idea is guided: the piece to touch is marked after every move (`ChapterCatalog.Steps`).
Level 36 of each chapter has the tag `finale` and is symmetrical.

## Daily and endless

Making a good board from nothing takes seconds, so about 4,000 seeds were tried beforehand (`SeedBank`). A daily or endless puzzle picks one of them and runs the
generator with that seed: same result everywhere. **If the generator, the rater, `LevelSpec.ForTheme` or `LevelSpec.Quick` changes, run `LevelForge bank` again**; the old seeds
would still give valid levels, but not picked ones, and dailies would change. The daily goes through nine optics in nine days.

## Weak spots

- Two people have played the first version; nobody has played the new chapters 1 to 5 yet. The rating ranks levels well for simulated players; real players may find some optics harder than it thinks (diagonal light and prism joining are the likely ones).
- Chapter 5 ends with about 13 pieces and chapter 6 begins with 12 to 18, so there is a small step up.
- Half of the levels in chapters 1 and 8 to 10 have two or three different solutions (never more). Par is always the shortest.
- In chapters 8 to 10 the difficulty of single levels scatters more around the curve than elsewhere.
- Some boards contain a decoy that a good player rules out at a glance.
- Finales are symmetrical in layout, not in their solution.

## Commands

`dotnet run -c Release --project Tools/LevelForge help` lists them. To make the campaign again: `pool` for each chapter, `pick`, `mix`, `start`, `verify`.
`mix` reads the levels as `pick` wrote them (those of commit 318c94b), never its own result.
To look at levels: `... dump FILE 5 6 7 | python3 Tools/LevelForge/draw.py out.png`.
