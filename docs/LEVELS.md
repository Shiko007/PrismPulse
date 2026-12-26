# Levels: how they are made and how hard they are

360 levels in `Assets/_Game/Resources/Levels/chapter01.txt` to `chapter10.txt`, one line each (format: `LevelCodec.cs`).
22 are hand-made lessons (`Tools/LevelForge/Teaching.cs`), the rest come from `LevelGenerator`, chosen from several hundred candidates per chapter.

## How a level is made

1. Draw a solved board on a pattern of cells (free, lattice, checker, diamond, frame and so on), often symmetrical.
2. Change it step by step (add, move, turn, swap a piece, a crystal or a socket), scramble it, rate it, and keep changes that fit the wish list better.
3. Pick 36 per chapter that follow the curve and differ in size, pattern, lamps and crystals. Boards with more than 55% of their pieces in the same places, in any rotation or mirror image, count as copies.
4. Mix (`Tools/LevelForge/Mix.cs`, after the first player found one idea per chapter dull): the same 360 levels are dealt out again. Lessons come early and close together
   (mirror, splitter, mixing, filter and carry in chapter 1; prism, colour mirror and wedge in chapter 2; fibre in chapter 3), no piece appears before its lesson, neighbours differ
   in idea and size, and each chapter puts one idea in the spotlight. `Assets/_Game/Meta/LevelMoves.cs` tells old saves where each level went.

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
- Outside lessons: at least 4 moves, and a bot that follows the beam and takes the first sensible option at each piece fails, also when it prefers options that hit a crystal.
- Difficulty rises within and across chapters, every sixth level is a breather.

## Results

| Ch | Ideas needed (chapters 1 to 9 of the old order) | Difficulty first 6 / last 6 | Par min-median-max | Follower solves | Passes median (first 12 / last 12) | Random taps solve | One solution | Need a carry | Boards |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 23 15 6 4 3 0 0 0 0 | 21 / 34 | 4-5-10 | 0 of 24 | 29 / 63 | 25% | 66% | 12% | 8 sizes |
| 2 | 27 25 6 1 7 4 5 3 0 | 27 / 41 | 5-6-9 | 0 of 30 | 57 / 184 | 19% | 66% | 23% | 8 sizes |
| 3 | 32 27 13 2 7 7 5 2 4 | 29 / 46 | 4-6-9 | 0 of 32 | 60 / 66 | 12% | 71% | 21% | 8 sizes |
| 4 | 35 31 7 14 7 6 7 3 3 | 33 / 50 | 5-7-10 | 0 of 36 | 58 / 222 | 10% | 77% | 19% | 8 sizes |
| 5 | 36 32 10 7 14 2 5 2 3 | 36 / 55 | 6-8-10 | 0 of 36 | 57 / 364 | 8% | 75% | 38% | 8 sizes |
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

Chapter 1: `teach:` + turn, mirror, path, splitter, branches, choice (1 to 6), mixing, lamp (10, 11), filter, filter-mix (18, 19), carry, swap (24, 25).
Chapter 2: prism, prism-join (1, 2), dichroic, dichroic-chain (12, 13), wedge, diagonal (24, 25). Chapter 3: fiber, fiber-ends (6, 7), spectrum, journey (18, 19).
Level 36 of each chapter has the tag `finale` and is symmetrical.

## Daily and endless

Making a good board from nothing takes seconds, so about 4,000 seeds were tried beforehand (`SeedBank`). A daily or endless puzzle picks one of them and runs the
generator with that seed: same result everywhere. **If the generator, the rater, `LevelSpec.ForTheme` or `LevelSpec.Quick` changes, run `LevelForge bank` again**; the old seeds
would still give valid levels, but not picked ones, and dailies would change. The daily goes through nine optics in nine days.

## Weak spots

- Two people have played the first version; nobody has played the mixed order yet. The rating ranks levels well for simulated players; real players may find some optics harder than it thinks (diagonal light and prism joining are the likely ones).
- The easiest prism, colour mirror, wedge and fibre levels are rated 36 to 44, so chapters 2 and 3 hold only as many of them as their curve allows.
- Half of the levels in chapters 1 and 8 to 10 have two or three different solutions (never more). Par is always the shortest.
- In chapters 8 to 10 the difficulty of single levels scatters more around the curve than elsewhere.
- Some boards contain a decoy that a good player rules out at a glance.
- Finales are symmetrical in layout, not in their solution.

## Commands

`dotnet run -c Release --project Tools/LevelForge help` lists them. To make the campaign again: `pool` for each chapter, `pick`, `mix`, `verify`.
`mix` reads the levels as `pick` wrote them (those of commit 318c94b), never its own result.
To look at levels: `... dump FILE 5 6 7 | python3 Tools/LevelForge/draw.py out.png`.
