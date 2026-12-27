using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace PrismPulse.Board.Tests
{
    /// <summary>Drives the real rig prefab. Time is stepped by hand, so results do not depend on the frame rate.</summary>
    public class BoardViewTests
    {
        private GameObject _rig;
        private BoardStage _stage;
        private BoardView _view;
        private PuzzleSession _session;
        private readonly List<Move> _moves = new List<Move>();
        private bool _accept;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!Application.isPlaying) yield return new EnterPlayMode();
            _rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Board/Prefabs/BoardRig.prefab"));
            _stage = _rig.GetComponent<BoardStage>();
            _view = _rig.GetComponentInChildren<BoardView>();
            _moves.Clear();
            _accept = true;
            _view.MoveRequested += move =>
            {
                _moves.Add(move);
                if (_accept && _session.TryMove(move)) _view.Apply(move, false);
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_rig);
            yield return null;
        }

        // A lamp shining north past a carried mirror, a turnable mirror and a target to the east of the top mirror.
        private static LevelData Level(int width = 5, int height = 6)
        {
            var b = new BoardState(width, height);
            b.Cells[b.Index(0, height - 1)] = new Cell { Kind = PieceKind.Source, Color = LightColor.Red };
            b.Cells[b.Index(0, 1)] = new Cell { Kind = PieceKind.Mirror, Rotation = 1, CanTurn = true };
            b.Cells[b.Index(3, 1)] = new Cell { Kind = PieceKind.Target, Color = LightColor.Red };
            b.Cells[b.Index(2, 3)] = new Cell { Kind = PieceKind.Prism, CanTurn = true };
            b.Sockets[b.Index(2, 3)] = b.Sockets[b.Index(4, 4)] = true;
            return new LevelData { Id = "test", Start = b, Par = 1, Solution = new[] { Move.Turn(b.Index(0, 1)) } };
        }

        private void Show(LevelData level, int chapter = 1)
        {
            _session = new PuzzleSession(level);
            _view.Show(_session, chapter);
            Step(2);
        }

        [UnityTest]
        public IEnumerator TheMountIsGlassInTheColourOfThePiece()
        {
            Show(Level());
            var library = AssetDatabase.LoadAssetAtPath<PieceLibrary>("Assets/_Game/Board/Data/PieceLibrary.asset");
            int mounts = 0;
            foreach (var renderer in _rig.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.transform.parent.name.StartsWith("Mount")) continue;
                mounts++;
                Vector4 glass = Vector4.zero, mount = Vector4.zero;
                foreach (var part in renderer.transform.parent.parent.GetComponentsInChildren<MeshRenderer>())
                    foreach (var material in part.sharedMaterials)
                    {
                        Assert.AreNotSame(library.Base, material, "every piece needs its own mount glass");
                        if (material.shader == library.Base.shader) mount = material.GetVector("_Tint");
                        if (material.shader == library.Glass.shader) glass = material.GetVector("_Tint");
                    }
                Assert.Greater(mount.w, 0, renderer.transform.parent.parent.name);
                if (glass != Vector4.zero) Assert.AreEqual((Vector3)glass, (Vector3)mount, renderer.transform.parent.parent.name);
            }
            Assert.AreEqual(4, mounts);
            yield return null;
        }

        private void Step(float seconds)
        {
            for (float t = 0; t < seconds; t += 1 / 60f)
            {
                _stage.Tick(1 / 60f);
                _view.Tick(1 / 60f);
            }
        }

        private int Cell(int col, int row) => _session.Board.Index(col, row);
        private Vector2 At(int cell) => _stage.Camera.WorldToScreenPoint(BoardSpace.Centre(_session.Board, cell) + Vector3.up * 0.2f);
        private void Tap(int cell) { _view.PointerDown(At(cell), true); _view.PointerUp(At(cell)); }

        [UnityTest]
        public IEnumerator TapsAreNeverLost()
        {
            Show(Level());
            for (int i = 0; i < 5; i++) Tap(Cell(2, 3));
            Assert.AreEqual(5, _moves.Count);
            Assert.AreEqual(5, _session.Moves);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FixedPiecesShakeAndEmptyCellsStaySilent()
        {
            Show(Level());
            int illegal = 0;
            _view.IllegalTap += () => illegal++;
            Tap(Cell(3, 1));
            Tap(Cell(4, 0));
            Assert.AreEqual(1, illegal);
            Assert.AreEqual(0, _moves.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DraggingCarriesToTheNearestSocket()
        {
            Show(Level());
            int grabbed = 0;
            _view.PieceGrabbed += () => grabbed++;
            _view.PointerDown(At(Cell(2, 3)), false);
            _view.PointerMove(At(Cell(3, 3)));
            _view.PointerMove(At(Cell(4, 4)) + new Vector2(4, 3));
            _view.PointerUp(At(Cell(4, 4)) + new Vector2(4, 3));
            Assert.AreEqual(1, grabbed);
            Assert.AreEqual(1, _moves.Count);
            Assert.AreEqual(MoveKind.Carry, _moves[0].Kind);
            Assert.AreEqual(Cell(4, 4), _moves[0].To);
            Assert.AreEqual(PieceKind.Prism, _session.Board.Cells[Cell(4, 4)].Kind);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RefusedAndCancelledDragsGoHome()
        {
            Show(Level());
            var prism = Find("Prism");
            var home = prism.localPosition;
            _accept = false;
            _view.PointerDown(At(Cell(2, 3)), false);
            _view.PointerMove(At(Cell(4, 4)));
            _view.PointerUp(At(Cell(4, 4)));
            Step(1);
            Assert.Less(Vector3.Distance(home, prism.localPosition), 0.001f);

            _moves.Clear();
            _view.PointerDown(At(Cell(2, 3)), false);
            _view.PointerMove(At(Cell(4, 4)));
            _view.PointerCancel();
            Step(1);
            Assert.AreEqual(0, _moves.Count);
            Assert.Less(Vector3.Distance(home, prism.localPosition), 0.001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UiAndDisabledInputBlockTheBoard()
        {
            Show(Level());
            _view.IsPointerOverUI = _ => true;
            Tap(Cell(2, 3));
            _view.IsPointerOverUI = null;
            _view.InputEnabled = false;
            Tap(Cell(2, 3));
            Assert.AreEqual(0, _moves.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SolvingReportsTargetsThenFinishesOnce()
        {
            Show(Level());
            int lit = -1, total = 0, finished = 0;
            _view.TargetsChanged += (l, t) => { lit = l; total = t; };
            Tap(Cell(0, 1));
            Assert.IsTrue(_session.Solved);
            Assert.AreEqual(-1, lit, "the target must wait for the light");
            _view.PlaySolved(() => finished++);
            Step(0.6f);
            Assert.AreEqual(1, lit);
            Assert.AreEqual(1, total);
            Step(3);
            Assert.AreEqual(1, finished);
            yield return null;
        }

        // Lamps in the left column, each with its own crystal at the end of the row.
        private static LevelData Rows(int count)
        {
            var b = new BoardState(4, count + 1);
            for (int row = 0; row < count; row++)
            {
                b.Cells[b.Index(0, row)] = new Cell { Kind = PieceKind.Source, Color = LightColor.Red, Rotation = 1 };
                b.Cells[b.Index(3, row)] = new Cell { Kind = PieceKind.Target, Color = LightColor.Red };
            }
            return new LevelData { Id = "rows", Start = b, Solution = new Move[0] };
        }

        private int Splinters()
        {
            int n = 0;
            foreach (var t in _view.GetComponentsInChildren<Transform>(false)) if (t.name == "Shatter") n++;
            return n;
        }

        [UnityTest]
        public IEnumerator EveryCrystalBreaksOnceBeforeTheEnd()
        {
            foreach (int count in new[] { 1, 3, 8 })
            {
                Show(Rows(count));
                Assert.IsTrue(_session.Solved);
                var order = new List<int>();
                System.Action<int, int> heard = (n, total) => { Assert.AreEqual(count, total); order.Add(n); };
                _view.CrystalBroke += heard;
                int brokenAtEnd = -1;
                _view.PlaySolved(() => brokenAtEnd = order.Count);
                Step(0.2f);
                Assert.AreEqual(0, order.Count, "the light swells first");
                Step(2.3f);
                Assert.AreEqual(count, brokenAtEnd, "the end must wait for the last crystal");
                for (int i = 0; i < count; i++) Assert.AreEqual(i + 1, order[i]);
                Step(2);
                Assert.AreEqual(count, order.Count);
                Assert.AreEqual(0, Splinters(), "all splinters are gone");
                _view.CrystalBroke -= heard;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator LeavingOrRestartingWhileGlassFliesCleansUp()
        {
            Show(Rows(4));
            _view.PlaySolved(null);
            Step(0.6f);
            Assert.Greater(Splinters(), 0);
            _view.Rebuild();
            Assert.AreEqual(0, Splinters());
            _view.PlaySolved(null);
            Step(0.6f);
            _view.Show(_session, 2);
            Assert.AreEqual(0, Splinters());
            int broke = 0;
            _view.CrystalBroke += (n, total) => { broke++; _view.Hide(); }; // a listener may leave at once
            _view.PlaySolved(null);
            Step(3);
            Assert.AreEqual(1, broke);
            Assert.AreEqual(0, Splinters());
            yield return null;
        }

        [UnityTest]
        public IEnumerator TimeSlowsOnlyForTheLastCrystal()
        {
            Show(Rows(3));
            var stage = _view._stage;
            float slowest = 1, atFirst = 0, atLast = 0;
            _view.CrystalBroke += (n, total) => { if (n == 1) atFirst = stage.Rate; if (n == total) atLast = stage.Rate; };
            _view.PlaySolved(null);
            for (int i = 0; i < 200; i++) { Step(1 / 60f); slowest = Mathf.Min(slowest, stage.Rate); }
            Assert.Greater(atFirst, 0.6f);
            Assert.Less(atLast, 0.4f);
            Assert.Greater(slowest, 0.3f, "slow, never stopped");
            Assert.AreEqual(1, stage.Rate);
            Show(Rows(1));
            _view.PlaySolved(null);
            while (stage.Rate > 0.5f) Step(1 / 60f);
            _view.Rebuild();
            Assert.AreEqual(1, stage.Rate, "a restart runs at full speed");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheBoardShakesWithEveryBreakAndComesToRest()
        {
            Show(Rows(3));
            var camera = _view._stage.Camera.transform;
            Vector3 at = camera.position;
            var turn = camera.rotation;
            bool Rests() => camera.position == at && Quaternion.Angle(camera.rotation, turn) < 0.001f;
            float Far() => Vector3.Distance(camera.position, at);
            foreach (bool finale in new[] { false, true })
            {
                int broke = 0;
                float most = 0;
                System.Action<int, int> heard = (n, total) => broke++;
                _view.CrystalBroke += heard;
                _view.PlaySolved(null, false, finale);
                while (broke == 0) { Assert.IsTrue(Rests(), "still until the first break"); Step(1 / 60f); }
                for (int i = 0; i < 360; i++) { most = Mathf.Max(most, Far()); Step(1 / 60f); }
                Assert.Greater(most, 0.05f);
                Assert.Less(most, 0.3f, "a jolt, not a jump");
                Assert.IsTrue(Rests(), "exactly in place again");
                _view.CrystalBroke -= heard;
                _view.Rebuild();
                Step(1);
            }
            _view.PlaySolved(null);
            for (int i = 0; i < 300 && Rests(); i++) Step(1 / 60f);
            Assert.IsFalse(Rests());
            _view.Rebuild();
            Assert.IsTrue(Rests(), "a restart ends the shaking");

            _view.ReducedMotion = true;
            _view.PlaySolved(null);
            for (int i = 0; i < 180; i++) { Step(1 / 60f); Assert.IsTrue(Rests()); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PerfectSolveBurstsInAllColours()
        {
            Show(Rows(2));
            int rainbows = 0, most = 0, finished = 0;
            _view.RainbowBurst += () => rainbows++;
            _view.PlaySolved(() => finished++);
            Step(4);
            Assert.AreEqual(0, rainbows);
            _view.Rebuild();
            _view.PlaySolved(() => finished++, true);
            for (int i = 0; i < 300; i++) { Step(1 / 60f); most = Mathf.Max(most, Splinters()); }
            Assert.AreEqual(1, rainbows);
            Assert.AreEqual(8, most, "two crystals and six colours");
            Assert.AreEqual(2, finished);
            Assert.AreEqual(0, Splinters());
            yield return null;
        }

        [UnityTest]
        public IEnumerator FinaleBreaksTheWholeBoardAndRestartBringsItBack()
        {
            Show(Rows(3));
            var before = Parts();
            int broke = 0;
            bool gone = false;
            _view.BoardBroke += () => broke++;
            _view.PlaySolved(() => gone = Parts().TrueForAll(p => p.scale.x < 0.01f), true, true);
            Step(6);
            Assert.AreEqual(1, broke);
            Assert.IsTrue(gone, "nothing is left when the result comes");
            Assert.AreEqual(0, Splinters());
            _session.Restart();
            _view.Rebuild();
            Step(2);
            Same(before, Parts());

            _view.PlaySolved(null, false, true);
            Step(2.2f);
            _view.Show(_session, 2); // leaving in the middle
            Step(2);
            Same(before, Parts());
            yield return null;
        }

        private List<(Vector3 at, Quaternion turn, Vector3 scale)> Parts()
        {
            var parts = new List<(Vector3, Quaternion, Vector3)>();
            foreach (Transform t in _view.transform.Find("Board content"))
                if (t.gameObject.activeSelf && t.name != "Shatter") parts.Add((t.localPosition, t.localRotation, t.localScale));
            return parts;
        }

        private static void Same(List<(Vector3 at, Quaternion turn, Vector3 scale)> a, List<(Vector3 at, Quaternion turn, Vector3 scale)> b)
        {
            Assert.AreEqual(a.Count, b.Count);
            foreach (var p in a)
                Assert.IsTrue(b.Exists(q => Vector3.Distance(p.at, q.at) < 0.01f && Quaternion.Angle(p.turn, q.turn) < 1 && Vector3.Distance(p.scale, q.scale) < 0.01f), $"a part at {p.at} is missing");
        }

        [UnityTest]
        public IEnumerator SplintersFlyIntoTheSculpture()
        {
            var monument = _view._stage.GetComponentInChildren<MonumentView>(true);
            Show(Rows(2));
            var at = new List<Vector3>();
            var light = new List<Vector4>();
            _view.PlaySolved(() => _view.CollectSplinters(at, light));
            Step(2.5f);
            Assert.Greater(at.Count, 8);
            Assert.AreEqual(at.Count, light.Count);
            int arrived = 0;
            monument.LightArrived += () => arrived++;
            var view = new Rect(0.05f, 0.4f, 0.9f, 0.5f);
            foreach (int solved in new[] { 1, 3, 36 })
            {
                arrived = 0;
                monument.ShowWin(1, solved - 1, solved, view, at, light);
                for (int i = 0; i < 180; i++) monument.Tick(1 / 60f);
                Assert.AreEqual(1, arrived);
            }
            monument.ShowWin(1, 1, 1, view, new List<Vector3>(), new List<Vector4>()); // no glass left is fine
            monument.Tick(1);
            monument.Hide();
            foreach (var renderer in monument.GetComponentsInChildren<MeshRenderer>(false)) Assert.Fail(renderer.name + " is still seen");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReducedMotionKeepsTheGlass()
        {
            _view.ReducedMotion = true;
            Show(Rows(2));
            int broke = 0, finished = 0;
            _view.CrystalBroke += (n, total) => broke++;
            _view.PlaySolved(() => finished++);
            Step(2);
            Assert.AreEqual(0, broke);
            Assert.AreEqual(1, finished);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RestartBringsCarriedPiecesBack()
        {
            Show(Level());
            var prism = Find("Prism");
            var home = prism.localPosition;
            var move = Move.Carry(Cell(2, 3), Cell(4, 4));
            _session.TryMove(move);
            _view.Apply(move, false);
            Step(1);
            Assert.Greater(Vector3.Distance(home, prism.localPosition), 1);
            _session.Restart();
            _view.Rebuild();
            Step(1);
            Assert.Less(Vector3.Distance(home, prism.localPosition), 0.001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BoardFitsEveryViewport()
        {
            var sizes = new[] { new Vector2Int(1179, 2556), new Vector2Int(2048, 2732), new Vector2Int(2556, 1179), new Vector2Int(1812, 2176) };
            var rects = new[] { new Rect(0, 0, 1, 1), new Rect(0.02f, 0.13f, 0.96f, 0.74f), new Rect(0.3f, 0.05f, 0.65f, 0.9f) };
            foreach (var size in sizes)
            {
                var target = new RenderTexture(size.x, size.y, 0);
                _stage.Camera.targetTexture = target;
                foreach (var rect in rects)
                    foreach (var board in new[] { new Vector2Int(5, 5), new Vector2Int(7, 9) })
                    {
                        _view.SetViewport(rect);
                        Show(Level(board.x, board.y));
                        foreach (int cell in new[] { 0, board.x - 1, board.x * (board.y - 1), board.x * board.y - 1 })
                        {
                            Vector2 p = _stage.Camera.WorldToViewportPoint(BoardSpace.Centre(_session.Board, cell) * ((board.x + 0.9f) / board.x));
                            Assert.IsTrue(rect.xMin - 0.01f <= p.x && p.x <= rect.xMax + 0.01f && rect.yMin - 0.01f <= p.y && p.y <= rect.yMax + 0.01f, $"{size} {rect} {board}: {p}");
                        }
                    }
                _stage.Camera.targetTexture = null;
                Object.Destroy(target);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator NothingIsAllocatedWhilePlaying()
        {
            Show(Level());
            Tap(Cell(2, 3));
            Tap(Cell(2, 3));
            Step(1);
            Assert.That(() => Step(0.1f), Is.Not.AllocatingGCMemory());
            var move = Move.Turn(Cell(2, 3));
            _session.TryMove(move);
            Assert.That(() => { _view.Apply(move, false); Step(0.5f); }, Is.Not.AllocatingGCMemory());
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReshowingReusesEveryObject()
        {
            Show(Level());
            int before = _view.GetComponentsInChildren<Transform>(true).Length;
            Show(Level());
            Assert.AreEqual(before, _view.GetComponentsInChildren<Transform>(true).Length);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RealTouchesArrive()
        {
            var settings = InputSystem.settings;
            var before = settings.backgroundBehavior;
            var editorBefore = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var screen = InputSystem.AddDevice<Touchscreen>();
            Show(Level());
            // A tap that begins and ends inside one frame, with a second finger resting on another piece.
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = At(Cell(2, 3)) });
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Began, position = At(Cell(0, 1)) });
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = At(Cell(2, 3)) });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = At(Cell(0, 1)) });
            yield return null;
            yield return null;
            int count = _moves.Count;
            InputSystem.RemoveDevice(screen);
            settings.backgroundBehavior = before;
            settings.editorInputBehaviorInPlayMode = editorBefore;
            Assert.AreEqual(1, count);
            Assert.AreEqual(Cell(2, 3), _moves[0].From);
        }

        [Test]
        public void ShadersCompileForIos()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Game/Board/Shaders" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                var data = ShaderUtil.GetShaderData(shader).GetSubshader(0);
                for (int p = 0; p < data.PassCount; p++)
                    foreach (var stage in new[] { UnityEditor.Rendering.ShaderType.Vertex, UnityEditor.Rendering.ShaderType.Fragment })
                    {
                        var result = data.GetPass(p).CompileVariant(stage, new string[0], UnityEditor.Rendering.ShaderCompilerPlatform.Metal, BuildTarget.iOS);
                        Assert.IsTrue(result.Success, $"{shader.name} pass {p} {stage}: {(result.Messages.Length > 0 ? result.Messages[0].message : "")}");
                    }
            }
        }

        [UnityTest, Explicit("Prints timings")]
        public IEnumerator Performance()
        {
            var level = LevelCodec.ReadAll(Resources.Load<TextAsset>("Levels/chapter10").text)[35];
            var target = new RenderTexture(1179, 2556, 24);
            _stage.Camera.targetTexture = target;
            var watch = Stopwatch.StartNew();
            Show(level, 10);
            double first = Lap(watch);
            _session = new PuzzleSession(level);
            _view.Show(_session, 10);
            double again = Lap(watch);
            Step(2);
            Lap(watch);
            Step(10);
            double idle = Lap(watch) / 600;
            int turnable = 0;
            while (!_session.Board.CanTurn(turnable)) turnable++;
            Lap(watch);
            for (int i = 0; i < 200; i++) { _session.TryMove(Move.Turn(turnable)); _view.Apply(Move.Turn(turnable), false); }
            double apply = Lap(watch) / 200;
            Step(0.15f);
            double moving = Lap(watch) / 9;
            Step(2);
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            for (int i = 0; i < 20; i++) yield return null;
            UnityEngine.Debug.Log($"BOARDPERF first show+2s {first:0.00} ms, show again {again:0.00} ms, idle tick {idle * 1000:0} us, apply {apply * 1000:0} us, moving tick {moving * 1000:0} us, "
                + $"draws {batches.LastValue}, setpass {passes.LastValue}, triangles {triangles.LastValue}, gc/frame {garbage.LastValue}");
            _stage.Camera.targetTexture = null;
        }

        private static double Lap(Stopwatch watch)
        {
            double ms = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            return ms;
        }

        private Transform Find(string name)
        {
            foreach (var t in _view.GetComponentsInChildren<Transform>(false))
                if (t.name == name) return t;
            return null;
        }
    }
}
