# Levels: how they are made and how hard they are

360 levels in `Assets/_Game/Resources/Levels/chapter01.txt` to `chapter10.txt`, one line each (format: `LevelCodec.cs`).
22 are hand-made lessons (`Tools/LevelForge/Teaching.cs`), the rest come from `LevelGenerator`, chosen from several hundred candidates per chapter.

## How a level is made

1. Draw a solved board on a pattern of cells (free, lattice, checker, diamond, frame and so on), often symmetrical.
2. Change it step by step (add, move, turn, swap a piece, a crystal or a socket), scramble it, rate it, and keep changes that fit the wish list better.
3. Pick 36 per chapter that follow the curve and differ in size, pattern, lamps and crystals. Boards with more than 55% of their pieces in the same places, in any rotation or mirror image, count as copies.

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
- Every solution needs the chapter's idea (chapter 3: beams of different colours must meet at a crystal; 5: a piece must be carried; 10: at least two of prism, dichroic, wedge, fibre).
- Outside lessons: at least 4 moves, and a bot that follows the beam and takes the first sensible option at each piece fails, also when it prefers options that hit a crystal.
- Difficulty rises within and across chapters, every sixth level is a breather.

## Results

| Ch | Difficulty first 6 / last 6 | Par min-median-max | Follower solves | Passes median (first 12 / last 12) | Random taps solve | One solution | Need a carry | Boards |
|---|---|---|---|---|---|---|---|---|
| 1 | 19 / 40 | 4-6-10 | 0 of 32 | 28 / 57 | 18% | 50% | 0% | 6 sizes |
| 2 | 25 / 46 | 4-7-10 | 0 of 34 | 44 / 344 | 22% | 67% | 0% | 9 sizes |
| 3 | 29 / 50 | 4-8-10 | 0 of 34 | 70 / 245 | 11% | 70% | 0% | 8 sizes |
| 4 | 32 / 53 | 5-7-10 | 0 of 34 | 109 / 358 | 12% | 91% | 0% | 8 sizes |
| 5 | 36 / 58 | 5-7-9 | 0 of 34 | 69 / 322 | 4% | 82% | 100% | 9 sizes |
| 6 | 39 / 63 | 5-7-12 | 0 of 34 | 125 / 767 | 4% | 76% | 50% | 8 sizes |
| 7 | 43 / 67 | 6-8-11 | 0 of 34 | 190 / 1991 | 4% | 64% | 44% | 8 sizes |
| 8 | 44 / 67 | 6-8-11 | 0 of 34 | 133 / 1211 | 3% | 55% | 47% | 8 sizes |
| 9 | 47 / 70 | 6-8-11 | 0 of 34 | 173 / 1340 | 1% | 44% | 44% | 9 sizes |
| 10 | 51 / 73 | 6-8-14 | 0 of 34 | 396 / 2000 | 1% | 58% | 50% | 9 sizes |

"Passes" is the median for the human-like player (cap 2000). "Random taps" is the share of random tappers who finish within 20 x Par actions.

Hints from messed-up positions: median 0.3 ms, 95% under 4 ms, worst 68 ms on this Mac.
Daily and endless: median 54 to 68 ms, worst 246 ms on one thread of this Mac (busy at the time), difficulty 35 to 60 (daily) and from 28 to about 60 (endless); no phone has been measured.

## Lesson tags

`teach:` + turn, mirror, path, choice (chapter 1); splitter, branches (2); mixing, lamp (3); filter, filter-mix (4); carry, swap (5);
prism, prism-join (6); dichroic, dichroic-chain (7); wedge, diagonal (8); fiber, fiber-ends (9); spectrum, journey (10).
Level 36 of each chapter has the tag `finale` and is symmetrical.

## Daily and endless

Making a good board from nothing takes seconds, so about 4,000 seeds were tried beforehand (`SeedBank`). A daily or endless puzzle picks one of them and runs the
generator with that seed: same result everywhere. **If the generator, the rater, `LevelSpec.ForTheme` or `LevelSpec.Quick` changes, run `LevelForge bank` again**; the old seeds
would still give valid levels, but not picked ones, and dailies would change. The daily goes through nine optics in nine days.

## Weak spots

- No person has played these yet. The rating ranks levels well for simulated players; real players may find some optics harder than it thinks (diagonal light and prism joining are the likely ones).
- Chapter 1 has only mirrors, so its variety comes from layout. From level 13 it uses two lamps, later with two colours, which the design table introduces only in chapter 3. With one lamp a mirror never has to be used from both sides, and 32 such levels would feel alike.
- The rule "a wrong colour spoils a crystal" first matters from 1-19 on, without a lesson of its own. One line of text there would help.
- Half of the levels in chapters 1 and 8 to 10 have two or three different solutions (never more). Par is always the shortest.
- In chapters 8 to 10 the difficulty of single levels scatters more around the curve than elsewhere.
- Some boards contain a decoy that a good player rules out at a glance.
- Finales are symmetrical in layout, not in their solution.

## Commands

`dotnet run -c Release --project Tools/LevelForge help` lists them. To make the campaign again: `pool` for each chapter, `pick`, `verify`.
To look at levels: `... dump FILE 5 6 7 | python3 Tools/LevelForge/draw.py out.png`.
