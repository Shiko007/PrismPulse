using System;
using System.Collections.Generic;
using System.IO;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PrismPulse.Board.Editor
{
    /// <summary>Renders demo boards to PNG without entering play mode. Set BOARD_SHOTS to choose shots by name, BOARD_SHOTS_DIR for the folder.</summary>
    public static class BoardShots
    {
        private static readonly Vector2Int Phone = new Vector2Int(1179, 2556), Pad = new Vector2Int(2048, 2732), Wide = new Vector2Int(2556, 1179);
        private static readonly Rect Bars = new Rect(0.02f, 0.13f, 0.96f, 0.74f), WideBars = new Rect(0.18f, 0.03f, 0.64f, 0.94f);

        private static BoardStage _stage;
        private static BoardView _view;
        private static MonumentView _monument;
        private static string _folder, _only;

        [MenuItem("Prism Pulse/Render Board Shots")]
        public static void Render()
        {
            _folder = Environment.GetEnvironmentVariable("BOARD_SHOTS_DIR") ?? "Temp/BoardShots";
            _only = Environment.GetEnvironmentVariable("BOARD_SHOTS");
            Directory.CreateDirectory(_folder);
            ShaderUtil.allowAsyncCompilation = false; // otherwise the first shot misses what is still compiling
            QualitySettings.SetQualityLevel(0);
            var pipeline = (UniversalRenderPipelineAsset)QualitySettings.renderPipeline;
            int msaa = pipeline.msaaSampleCount;
            float scale = pipeline.renderScale;
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 1;
            try
            {
                Shot("optics-phone", Phone, Bars, 6, Optics(), s => Run(2));
                Shot("optics-pad", Pad, Bars, 10, Optics(), s => Run(2));
                Shot("optics-wide", Wide, WideBars, 8, Optics(), s => Run(2));
                Shot("small-phone", Phone, Bars, 1, Small(), s => Run(2));
                Shot("symbols-phone", Phone, Bars, 4, Optics(), s => { _view.ColorSymbols = true; Run(2); });
                Shot("idle-phone", Phone, Bars, 7, Idle(), s => Run(2));
                Shot("trouble-phone", Phone, Bars, 3, Trouble(), s => { _view.ColorSymbols = false; Run(2); });
                Shot("hint-turn", Phone, Bars, 2, Small(), s => { Run(2); _view.ShowHint(Move.Turn(s.Board.Index(3, 3))); Run(0.55f); });
                Shot("hint-carry", Phone, Bars, 5, Optics(), s => { Run(2); _view.ShowHint(Move.Carry(s.Board.Index(2, 2), s.Board.Index(0, 5))); Run(0.55f); });
                Shot("drag", Phone, Bars, 5, Optics(), s => { Run(2); Drag(s.Board, s.Board.Index(2, 2), new Vector3(-2.3f, 0, -0.6f)); Run(0.4f); });
                Shot("growing", Phone, Bars, 7, Optics(), s => Run(0.72f));
                Shot("burst", Phone, Bars, 7, Optics(), s => Run(1.12f));
                Shot("solved-wave", Phone, Bars, 9, Optics(), s => { Run(2); _view.PlaySolved(null); Run(0.5f); });
                foreach (float t in new[] { 0.3f, 0.45f, 0.6f, 0.85f, 1.2f, 2.2f })
                    Shot($"break-{t * 100:000}", Phone, Bars, 1, Solved(LevelCodec.ReadAll(Resources.Load<TextAsset>("Levels/chapter01").text)[21]), s => { Run(2); _view.PlaySolved(null); Run(t); });
                var glass = Solved(LevelCodec.ReadAll(Resources.Load<TextAsset>("Levels/chapter01").text)[21]);
                foreach (float t in new[] { 0.8f, 0.95f, 1.05f, 1.2f, 1.5f, 1.9f })
                    Shot($"perfect-{t * 100:000}", Phone, Bars, 1, glass, s => { Run(2); _view.PlaySolved(null, true); Run(t); });
                foreach (float t in new[] { 1.3f, 1.5f, 1.7f, 2.0f, 2.3f, 2.7f })
                    Shot($"finale-{t * 100:000}", Phone, Bars, 5, Solved(LevelCodec.ReadAll(Resources.Load<TextAsset>("Levels/chapter05").text)[35]), s => { Run(2); _view.PlaySolved(null, true, true); Run(t); });
                foreach (float t in new[] { 0.05f, 0.3f, 0.5f, 0.75f, 0.95f, 2f })
                    Shot($"win-{t * 100:000}", Phone, Bars, 1, glass, s =>
                    {
                        Run(2);
                        bool done = false;
                        _view.PlaySolved(() => done = true);
                        for (int i = 0; i < 400 && !done; i++) Run(1 / 60f);
                        var at = new List<Vector3>();
                        var light = new List<Vector4>();
                        _view.CollectSplinters(at, light);
                        _monument.ShowWin(1, 10, 11, new Rect(0.05f, 0.45f, 0.9f, 0.45f), at, light);
                        Run(t);
                    });
                for (int c = 1; c <= 10; c++)
                {
                    var levels = LevelCodec.ReadAll(Resources.Load<TextAsset>($"Levels/chapter{c:00}").text);
                    Shot($"level-{c:00}-20", Phone, Bars, c, levels[Mathf.Min(19, levels.Count - 1)], s => Run(2));
                    Shot($"level-{c:00}-36", Phone, Bars, c, Solved(levels[levels.Count - 1]), s => Run(2));
                }
                Monument("monument-phone", Phone, new Rect(0.05f, 0.35f, 0.9f, 0.5f), 10, 7, 3, 1.35f);
                Monument("monument-wide", Wide, new Rect(0.0f, 0.05f, 0.5f, 0.9f), 6, 12, 0, 2);
                for (int c = 1; c <= 10; c++) Monument($"sculpture-{c:00}", new Vector2Int(590, 1278), new Rect(0.05f, 0.3f, 0.9f, 0.5f), c, 8, 0, 2);
                for (int c = 1; c <= 10; c++)
                    Shot($"theme-{c:00}", new Vector2Int(590, 1278), Bars, c, Optics(), s => Run(2));
            }
            finally
            {
                pipeline.msaaSampleCount = msaa;
                pipeline.renderScale = scale;
            }
            Debug.Log("Board shots written to " + Path.GetFullPath(_folder));
        }

        private static bool Wanted(string name)
        {
            if (string.IsNullOrEmpty(_only)) return true;
            foreach (var part in _only.Split(','))
                if (name.StartsWith(part)) return true;
            return false;
        }

        private static void Shot(string name, Vector2Int size, Rect viewport, int chapter, LevelData level, Action<PuzzleSession> act)
        {
            if (!Wanted(name)) return;
            Open();
            var target = Target(size);
            _view.SetViewport(viewport);
            var session = new PuzzleSession(level);
            _view.Show(session, chapter);
            act(session);
            Save(target, name);
        }

        private static void Monument(string name, Vector2Int size, Rect viewport, int chapter, int lit, int fresh, float seconds)
        {
            if (!Wanted(name)) return;
            Open();
            var target = Target(size);
            _monument.Show(chapter, lit, fresh, viewport);
            Run(seconds);
            Save(target, name);
        }

        private static void Open()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var rig = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BoardSetup.RigPath));
            _stage = rig.GetComponent<BoardStage>();
            _view = rig.GetComponentInChildren<BoardView>();
            _monument = rig.GetComponentInChildren<MonumentView>();
            _stage.ReducedMotion = false;
        }

        private static RenderTexture Target(Vector2Int size)
        {
            var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            target.Create();
            _stage.Camera.targetTexture = target;
            return target;
        }

        private static void Run(float seconds)
        {
            const float dt = 1 / 60f;
            for (float t = 0; t < seconds; t += dt)
            {
                _stage.Tick(dt);
                _view.Tick(dt);
                _monument.Tick(dt);
            }
        }

        private static void Drag(BoardState board, int from, Vector3 to)
        {
            Vector2 At(Vector3 p) => _stage.Camera.WorldToScreenPoint(p + Vector3.up * 0.2f);
            _view.PointerDown(At(BoardSpace.Centre(board, from)), true);
            _view.PointerMove(At(to));
        }

        private static void Save(RenderTexture target, string name)
        {
            _stage.Camera.Render();
            var flat = new RenderTexture(target.width, target.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(target, flat);
            RenderTexture.active = flat;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes($"{_folder}/{name}.png", image.EncodeToPNG());
            _stage.Camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(flat);
            UnityEngine.Object.DestroyImmediate(target);
        }

        // ---------------------------------------------------------------- demo boards

        private static LevelData Solved(LevelData level)
        {
            var session = new PuzzleSession(level);
            foreach (var move in level.Solution) session.TryMove(move);
            return Level(session.Board);
        }

        private static LevelData Level(BoardState board) => new LevelData { Id = "demo", Start = board, Solution = new Move[0] };

        private static void Put(BoardState b, int col, int row, PieceKind kind, int rotation = 0, LightColor color = LightColor.None, byte link = 0, bool turn = true) =>
            b.Cells[b.Index(col, row)] = new Cell { Kind = kind, Rotation = (byte)rotation, Color = color, Link = link, CanTurn = turn };

        /// <summary>Every kind of optic, each doing its job.</summary>
        internal static LevelData Optics()
        {
            var b = new BoardState(7, 9);
            Put(b, 3, 8, PieceKind.Source, 0, LightColor.White, 0, false);
            Put(b, 3, 6, PieceKind.Prism);
            Put(b, 1, 6, PieceKind.Mirror, 1);
            Put(b, 1, 4, PieceKind.Filter, 0, LightColor.Red, 0, false);
            Put(b, 1, 1, PieceKind.Target, 0, LightColor.Red, 0, false);
            Put(b, 5, 6, PieceKind.Mirror);
            Put(b, 5, 4, PieceKind.Dichroic, 0, LightColor.Blue);
            Put(b, 6, 4, PieceKind.Target, 0, LightColor.Magenta, 0, false);
            Put(b, 3, 5, PieceKind.Filter, 0, LightColor.Green, 0, false);
            Put(b, 3, 3, PieceKind.Wedge);
            Put(b, 5, 1, PieceKind.FlatMirror, 1);
            Put(b, 4, 0, PieceKind.Target, 0, LightColor.Green, 0, false);
            Put(b, 0, 8, PieceKind.Source, 1, LightColor.Cyan, 0, false);
            Put(b, 1, 8, PieceKind.Fiber, 3, LightColor.None, 1);
            Put(b, 5, 8, PieceKind.Fiber, 0, LightColor.None, 1, false);
            Put(b, 6, 6, PieceKind.Target, 0, LightColor.Cyan, 0, false);
            Put(b, 2, 8, PieceKind.Wall, 0, LightColor.None, 0, false);
            Put(b, 6, 0, PieceKind.Wall, 0, LightColor.None, 0, false);
            Put(b, 2, 2, PieceKind.Mirror);
            Put(b, 0, 2, PieceKind.Filter, 0, LightColor.Yellow, 0, false);
            Put(b, 0, 0, PieceKind.Source, 2, LightColor.Yellow);
            Put(b, 6, 2, PieceKind.Target, 0, LightColor.Yellow, 0, false);
            b.Sockets[b.Index(2, 2)] = b.Sockets[b.Index(0, 5)] = b.Sockets[b.Index(4, 7)] = b.Sockets[b.Index(1, 6)] = true;
            return Level(b);
        }

        internal static LevelData Small()
        {
            var b = new BoardState(5, 6);
            Put(b, 0, 5, PieceKind.Source, 0, LightColor.Red, 0, false);
            Put(b, 4, 5, PieceKind.Source, 0, LightColor.Blue, 0, false);
            Put(b, 0, 3, PieceKind.Mirror);
            Put(b, 3, 3, PieceKind.Mirror, 1);
            Put(b, 4, 1, PieceKind.Mirror, 1);
            Put(b, 1, 1, PieceKind.Mirror);
            Put(b, 1, 4, PieceKind.Target, 0, LightColor.Blue, 0, false);
            Put(b, 3, 5, PieceKind.Target, 0, LightColor.Red, 0, false);
            Put(b, 2, 0, PieceKind.Target, 0, LightColor.Magenta, 0, false);
            Put(b, 2, 4, PieceKind.Wall, 0, LightColor.None, 0, false);
            return Level(b);
        }

        /// <summary>Unlit pieces: nothing here may look like light, and every kind must be told apart by its shape.</summary>
        internal static LevelData Idle()
        {
            var b = new BoardState(6, 8);
            var kinds = new[] { PieceKind.Mirror, PieceKind.FlatMirror, PieceKind.Mirror, PieceKind.Prism, PieceKind.Wedge, PieceKind.Dichroic };
            for (int i = 0; i < 6; i++)
            {
                Put(b, i, 1, kinds[i], 0, i == 5 ? LightColor.Red : LightColor.None);
                Put(b, i, 2, kinds[i], 1, i == 5 ? LightColor.Green : LightColor.None);
                Put(b, i, 4, PieceKind.Filter, 0, (LightColor)(i + 1), 0, false);
                Put(b, i, 5, PieceKind.Target, 0, (LightColor)(i + 1), 0, false);
                Put(b, i, 6, PieceKind.Fiber, i % 4, LightColor.None, (byte)(i / 2 + 1));
            }
            Put(b, 0, 0, PieceKind.Source, 0, LightColor.Red, 0, false);
            Put(b, 5, 0, PieceKind.Source, 0, LightColor.Blue, 0, false);
            Put(b, 3, 0, PieceKind.Target, 0, LightColor.White, 0, false);
            // Gears that cannot turn, right under gears that can.
            Put(b, 1, 3, PieceKind.FlatMirror, 1, LightColor.None, 0, false);
            Put(b, 3, 3, PieceKind.Prism, 1, LightColor.None, 0, false);
            b.Sockets[b.Index(1, 3)] = b.Sockets[b.Index(3, 3)] = true;
            b.Sockets[b.Index(1, 2)] = b.Sockets[b.Index(3, 2)] = b.Sockets[b.Index(2, 7)] = true;
            return Level(b);
        }

        /// <summary>Spoiled and half-filled crystals, beams running against each other, all seven colours.</summary>
        internal static LevelData Trouble()
        {
            var b = new BoardState(6, 8);
            Put(b, 0, 0, PieceKind.Source, 1, LightColor.Red, 0, false);
            Put(b, 5, 0, PieceKind.Source, 3, LightColor.Blue, 0, false);
            Put(b, 2, 0, PieceKind.Target, 0, LightColor.Red, 0, false);
            Put(b, 0, 1, PieceKind.Source, 1, LightColor.Yellow, 0, false);
            Put(b, 5, 1, PieceKind.Dichroic, 0, LightColor.Blue);
            Put(b, 5, 4, PieceKind.Source, 0, LightColor.Magenta, 0, false);
            Put(b, 0, 2, PieceKind.Source, 1, LightColor.Red, 0, false);
            Put(b, 3, 2, PieceKind.Target, 0, LightColor.Yellow, 0, false);
            Put(b, 0, 3, PieceKind.Source, 1, LightColor.Cyan, 0, false);
            Put(b, 4, 3, PieceKind.Target, 0, LightColor.Cyan, 0, false);
            Put(b, 0, 4, PieceKind.Source, 1, LightColor.White, 0, false);
            Put(b, 3, 4, PieceKind.Target, 0, LightColor.White, 0, false);
            Put(b, 0, 5, PieceKind.Source, 1, LightColor.Green, 0, false);
            Put(b, 3, 5, PieceKind.Target, 0, LightColor.Green, 0, false);
            Put(b, 0, 6, PieceKind.Source, 1, LightColor.Blue, 0, false);
            Put(b, 4, 6, PieceKind.Mirror, 0);
            Put(b, 0, 7, PieceKind.Source, 1, LightColor.Red, 0, false);
            Put(b, 5, 7, PieceKind.Source, 3, LightColor.Green, 0, false);
            Put(b, 3, 7, PieceKind.Dichroic, 1, LightColor.Red);
            Put(b, 1, 7, PieceKind.Filter, 0, LightColor.Red, 0, false);
            return Level(b);
        }
    }
}
