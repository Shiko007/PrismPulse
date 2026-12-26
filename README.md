# Prism Pulse

A light puzzle for iPhone and iPad. Turn and carry mirrors, splitters, filters, prisms, colour mirrors, wedges and fibres until every crystal gets exactly its own colour. 360 levels in 10 chapters, a daily puzzle and endless puzzles. No timers, no streaks, no ads, no network.

Unity 6000.3.9f1 (URP, UI Toolkit, Input System), Blender for the models, Python for the sounds.

## Where things are

| Folder | What |
|---|---|
| `Assets/_Game/Core` | Rules without Unity: optics, light tracing, puzzle session, solver, generator |
| `Assets/_Game/Board` | The 3D board, beams, touch input and the chapter sculptures |
| `Assets/_Game/UI`, `Meta` | Screens, progress, light stories, help when stuck |
| `Assets/_Game/Audio`, `Art` | Music, sounds, models, icon |
| `Assets/_Game/App` | Connects everything; builds the scene and the Xcode projects |
| `Assets/_Game/Resources/Levels` | The campaign, one text line per level |
| `Tools` | Blender and audio scripts, `LevelForge` for levels, `CoreTests` |

Read `docs/DESIGN.md` first, then `docs/LEVELS.md` and `docs/AUDIO.md`.

## Commands

    dotnet test Tools/CoreTests                                                          # rules, levels, progress
    dotnet run -c Release --project Tools/LevelForge -- verify Assets/_Game/Resources/Levels   # check all levels
    ./build-sim.sh [simulator id]                                                        # build, install and open
    ./build-ios.sh [device id]                                                           # the same for a real device

Play-through, touch and random-play tests are PlayMode tests in Unity's Test Runner. `GAME_SHOTS=<folder>` lets the `GameShots` test take pictures of the running game.

After changing a prefab, a screen or the icon, run `PrismPulse.App.Editor.SceneSetup.Build` to put the scene together again.
