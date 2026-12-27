# Prism Pulse: design and contracts

A calm but challenging light puzzle for iPhone and iPad (all screens, portrait first, landscape works).
Turn and carry simple geometric optics so every crystal receives exactly its colour.
Unity 6000.3.9f1, URP 3D, UI Toolkit, DOTween. Assets are made in Blender by scripts in `Tools/Blender`.

## What the player does

- Tap a piece: it turns a quarter clockwise. Drag a piece on a socket: carry it to another socket (or swap).
- Colour legend: on every level, over the board (left column in landscape): red + green = yellow, red + blue = magenta, green + blue = cyan, all three = white, each drawn as lights that run together into one crystal (`Recipe.cs`).
- Light preview (a setting, on by default): mirrors faintly show how they bend light, and a lit piece shows as faint dots where its light would go after the next tap, only up to the next piece. Level 1-2 explains the dots and 1-3 the curves, each drawn brighter there; the setting explains both again.
- Each turn or carry is one move. Undo and restart are free. There is no timer, no lives, no failure.
- A crystal lights only when the light it receives is exactly its colour. Extra colour spoils it.
- The optics are defined in `Core/Light/PieceKind.cs` and `OpticCatalog.cs`. They are the truth.

## Chapters: 10 x 36 levels = 360, plus a daily puzzle and endless mode

New ideas come one at a time and are mixed from then on; the last one, the fibre, comes in the middle of chapter 3.
Each chapter keeps one idea in the spotlight.

| # | Name | Spotlight | Real physics |
|---|---|---|---|
| 1 | First Light | Mirror | Reflection |
| 2 | Two Ways | One beam becomes many: prisms and colour mirrors | Dispersion, thin films |
| 3 | Mixing | Several lamps, colours add up at a crystal, lamps that turn | Additive colour |
| 4 | Stained Glass | Filter | Absorption |
| 5 | Carry | Sockets and carried pieces | Light paths |
| 6 | Spectrum | Prism, splitting and joining | Dispersion, reversibility |
| 7 | Colour Mirrors | Dichroic | Thin film interference |
| 8 | Bent Light | Wedge, flat mirror, diagonal beams | Refraction |
| 9 | Light Guides | Fibre pairs | Total internal reflection |
| 10 | Aurora | Everything | All of it |

### Difficulty (a decision by the owner: challenging, never "very easy")

- The start is gentle (a later decision, after the first players found it too complicated): guided lessons, 3 to 6 pieces in chapter 1, slowly more until chapter 5.
- There is no half mirror (a later decision by the owner: a piece that both reflects and passes the same light made the puzzles confusing).
- From chapter 3 on no level is solved by simply following the beam from the lamp and tapping each piece until it points at the next.
- It rises within and across chapters as a sawtooth: tension, then a slightly easier breather about every 6th level, never below the "easy" floor.
- Levels must not feel the same: vary board size (5x5 up to 7x9, portrait shaped), lamps, targets, layout and symmetry.
- Fair: every level is proven solvable by the solver, and Par is achievable.

## Why players return (from the owner's research, `../reports/Why players keep coming back.md`)

1. First success within 30 seconds; teach by doing, one line of text at the right moment.
2. Always one visible next goal: every 3 levels light a shard of the chapter's sculpture (12 shards), every 6 levels reveal a true "light story" card (6 per chapter, 60 in all). Show progress to the next one.
3. Curiosity at the centre: new ideas early and often, never many levels of one kind in a row; each chapter has its own spotlight, look, music and sculpture.
4. Hard is fine, stuck is not. Notice struggle and offer help openly: a free hint, and after more struggle "Leave it for later" opens the next level. No cost, no shame. Never help secretly.
5. Up to 3 levels are open at once in a chapter; the next chapter opens at 24 of 36 solved.
6. Calm end: after each solve show what was gained and one true next thing. Stopping is always fine.
7. Every chapter has its own ending (finished sculpture).
8. Safe saves: versioned, atomic, with a backup.
Never: streaks, login gifts, energy, countdowns, paid random items, ads for rewards, guilt messages, fake near-misses.
Missing a daily puzzle costs nothing; older dailies of the week stay playable.
Accessible: colour symbols option, reduced motion option, haptics toggle, separate music and sound volume.

## Look

Pure black stage (0, 0, 0 behind board and screens, so an OLED screen switches those pixels off), nearly black board with faint tile edges; bright neon beams with soft bloom are the brightest thing on screen.
Pieces are clean bevelled geometry: a glass mount in the colour of the piece (clear glass for pieces without a colour), dark inside with bright edges, under clear or coloured glass. Read at a glance on a phone: every kind
has its own silhouette from above. Turnable pieces have a round mount; fixed ones a square mount with small bolts; sockets are glowing rings
and carried pieces have a gripped, scalloped mount, with a lit circle around it when they also turn. No flickering surfaces, no parts passing through each other.
Colours (sRGB): red FF3B4E, green 2EE66B, blue 3D7BFF, yellow FFD23D, magenta FF4FD8, cyan 35E0F0, white F4F7FF.

## Space and model contract

- 1 cell = 1 Unity unit. Board on the XZ plane, Y up. North (row 0 side) = +Z, east = +X.
- Rotation r = `Quaternion.Euler(0, 90 * r, 0)` (clockwise from above). Models are authored at rotation 0 per `PieceKind`.
- Beams run at y = 0.35 through cell centres. Pieces stay within 0.86 x 0.86 and under 0.8 high.
- Every model's origin is at floor level in the cell centre, scale 1, identity rotation after import.
- Models: `Assets/_Game/Art/Models/Pieces/<PieceKind>.fbx` (Wall, Source, Target, Mirror, FlatMirror, Filter, Prism, Dichroic, Wedge, Fiber).
  Optic only, no mount. Mounts are separate: `Mounts/MountTurn.fbx`, `MountFixed.fbx`, `MountCarry.fbx` (carry pieces may also turn: `MountCarryTurn.fbx`).
  Board: `Board/Tile.fbx`, `Board/Socket.fbx`, `Board/Corner.fbx`, `Board/Edge.fbx` (1 unit long).
  Sculptures: `Monuments/Monument01.fbx` to `Monument10.fbx`, about 2 units tall, children named `Shard_01` to `Shard_12` plus `Base`.
- Material slot names: `Frame` (dark metal; on mounts it becomes the `Base` glass), `Glass` (clear or tinted), `Glow` (emissive, takes the piece colour), `Mirror` (silver), `Stone`.
- Under 1,500 triangles per piece, 6,000 per sculpture. Smooth normals with bevels. No textures needed.

## Code layout and owners (each agent edits only its own folders)

| Assembly | Folder under `Assets/_Game` | Owner |
|---|---|---|
| PrismPulse.Core (no Unity) | `Core/Light`, `Core/Board`, `Core/Puzzle` | lead; ask before changing existing types |
| same | `Core/Generation`, new files `Core/Puzzle/LevelCodec.cs`, `LevelSolver.cs`; `Tools/LevelForge`, `Resources/Levels` | levels |
| PrismPulse.Board | `Board` (views, input, shaders, materials, effects) | board |
| PrismPulse.Meta (no Unity) | `Meta` (progress, unlocks, chapters, light stories) | ui |
| PrismPulse.UI | `UI` | ui |
| PrismPulse.Audio | `Audio`, `Tools/Audio` | audio |
| none | `Art`, `Tools/Blender` | art |
| PrismPulse.App | `App`, `Scenes` | lead |

Rules: no singletons, no `FindObjectOfType`, no `Shader.Find` at runtime (reference assets), no per-frame allocation, URP shaders only,
C# 9, every asset committed with its `.meta`. Views never change simulation state. Tests for every engine-free rule.

### Contracts between modules

```csharp
// Core/Puzzle (levels)
public static class LevelCodec { public static string Write(LevelData level); public static LevelData Read(string line); public static List<LevelData> ReadAll(string text); }
// One text line per level; Resources/Levels/chapter01.txt to chapter10.txt.
public sealed class LevelSolver { /* best solution from any state */ public Move[] Solve(BoardState board, int effortLimit = default); } // null if none found; NextMove = first element
// Core/Generation (levels)
public sealed class LevelSpec { /* chapter ideas, size, target difficulty */ public static LevelSpec ForDaily(DateTime utcDate); public static LevelSpec ForEndless(int step); }
public static class LevelGenerator { public static LevelData Generate(LevelSpec spec, ulong seed); } // deterministic everywhere, own RNG, under about 1 s on a phone, thread safe

// Board (board)
public sealed class BoardView : MonoBehaviour {
  public event Action<Move> MoveRequested;      // the App validates it through PuzzleSession, then calls Apply
  public event Action<int, int> TargetsChanged; // lit, total
  public event Action PieceGrabbed; public event Action IllegalTap; // tapped something fixed: small shake
  public bool InputEnabled { get; set; } public bool ColorSymbols { get; set; } public bool ReducedMotion { get; set; }
  public void Show(PuzzleSession session, int chapter);       // builds the board with a short entrance
  public void Apply(Move move, bool undone);                  // after the session changed: animate the piece and the light
  public void Rebuild();                                      // after a restart
  public void ShowHint(Move move); public void ClearHint();
  public void PlaySolved(Action finished, bool perfect, bool finale);
      // wave of light, then the glass of every crystal breaks, the last one in slow motion, and the board shakes with each; about 2 s
      // perfect (solved at par): the last one bursts in all colours; finale (level 36): the whole board breaks into light
      // after a first solve the splinters fly into the chapter's sculpture (MonumentView.ShowWin). None of this with reduced motion
  public void SetViewport(Rect normalized);                   // free screen area between the HUD bars; camera fits the board there
  public void Hide(); }
public sealed class MonumentView : MonoBehaviour { public void Show(int chapter, int litShards, int newlyLit, Rect normalizedViewport); public void Hide(); }

// UI (ui)
public sealed class GameUI : MonoBehaviour { /* events: LevelChosen(LevelRef), PlayPressed, DailyChosen(DateTime), EndlessChosen, UndoPressed, RestartPressed, HintPressed, LeaveForLaterPressed, NextPressed, HomePressed, SettingsChanged, Sound(UiSound)
  methods: Initialize(PlayerProgress), ShowHome(), ShowLevels(int chapter), ShowPlay(PlayInfo), UpdatePlay(PlayInfo), ShowLesson(string), OfferHint(), OfferLeave(), ShowSolved(SolvedInfo), HideAll(); Rect BoardViewport, MonumentViewport */ }

// Audio (audio)
public enum Sfx { Turn, Carry, Drop, Blocked, Undo, BeamOn, Merge, Split, TargetLit, TargetLost, Solved, ShardLit, StoryCard, Hint, UiTap, UiBack, ChapterDone, Shatter }
public sealed class AudioDirector : MonoBehaviour { public float MusicVolume, SoundVolume; public void Play(Sfx sfx); public void PlayTargetLit(int lit, int total); public void PlayMusic(int chapter); /* 0 = home */ public void SetCalm(bool solved); }
```
