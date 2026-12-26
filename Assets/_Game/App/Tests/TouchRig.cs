using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PrismPulse.Board;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace PrismPulse.App.Tests
{
    /// <summary>The running game with a pretend touch screen and mouse. Everything goes through the Input System, as on a phone.</summary>
    internal sealed class TouchRig
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        public readonly string Save = Path.Combine(Application.temporaryCachePath, "touch-" + Guid.NewGuid().ToString("N"), "progress.json");
        public GameDirector Game;
        public BoardView Board;
        public GameUI Ui;
        public Touchscreen Screen;
        public Mouse Mouse;

        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editor;
        private readonly int _frameRate = Application.targetFrameRate;

        public PuzzleSession Session => Game.Session;
        private VisualElement Root => Ui.GetComponent<UIDocument>().rootVisualElement;

        public IEnumerator Start(PlayerProgress progress = null, int width = 1179, int height = 2556)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Save));
            if (progress != null) new ProgressStore(Save).Save(progress);
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Screen = InputSystem.AddDevice<Touchscreen>();
            Mouse = InputSystem.AddDevice<Mouse>();
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Test " + width + "x" + height);
#endif
            yield return Load();
            Assert.AreEqual(new Vector2Int(width, height), new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height), "size of the pretend screen");
        }

        public IEnumerator Load()
        {
            SceneManager.sceneLoaded += Prepare;
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            SceneManager.sceneLoaded -= Prepare;
            yield return Frames(4);
        }

        // Runs between Awake and Start.
        private void Prepare(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out GameDirector game)) Game = game;
                Board = root.GetComponentInChildren<BoardView>(true) ?? Board;
                Ui = root.GetComponentInChildren<GameUI>(true) ?? Ui;
            }
            Game.SavePath = Save;
        }

        public void Stop()
        {
            InputSystem.RemoveDevice(Screen);
            InputSystem.RemoveDevice(Mouse);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
            Time.captureDeltaTime = 0;
            Application.targetFrameRate = _frameRate;
            Directory.Delete(Path.GetDirectoryName(Save), true);
        }

        // Time

        public static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }

        public static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        public static IEnumerator Until(Func<bool> done, string what, float seconds = 15)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Waited too long for: " + what);
                yield return null;
            }
        }

        // Fingers and mouse

        public void Down(int finger, Vector2 at) => Queue(finger, TouchPhase.Began, at);
        public void Slide(int finger, Vector2 at) => Queue(finger, TouchPhase.Moved, at);
        public void Up(int finger, Vector2 at) => Queue(finger, TouchPhase.Ended, at);
        public void Lose(int finger, Vector2 at) => Queue(finger, TouchPhase.Canceled, at);

        private void Queue(int finger, TouchPhase phase, Vector2 at) =>
            InputSystem.QueueStateEvent(Screen, new TouchState { touchId = finger, phase = phase, position = at, pressure = 1 });

        public IEnumerator Tap(Vector2 at, int finger = 1)
        {
            Down(finger, at);
            yield return Frames(2);
            Up(finger, at);
            yield return Frames(2);
        }

        public IEnumerator Drag(Vector2 from, Vector2 to, int finger = 1, bool lift = true)
        {
            Down(finger, from);
            yield return null;
            for (int i = 1; i <= 5; i++)
            {
                Slide(finger, Vector2.Lerp(from, to, i / 5f));
                yield return null;
            }
            if (!lift) yield break;
            Up(finger, to);
            yield return Frames(2);
        }

        public IEnumerator Click(Vector2 at)
        {
            InputSystem.QueueStateEvent(Mouse, new MouseState { position = at });
            yield return null;
            InputSystem.QueueStateEvent(Mouse, new MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return Frames(2);
            InputSystem.QueueStateEvent(Mouse, new MouseState { position = at });
            yield return Frames(2);
        }

        // Places on the screen

        public Vector2 At(int cell) => At(BoardSpace.Centre(Session.Board, cell));

        public Vector2 At(Vector3 world) => Board._stage.Camera.WorldToScreenPoint(world + new Vector3(0, 0.2f, 0));

        public Vector2 At(VisualElement e)
        {
            var full = Root.layout;
            var p = e.worldBound.center;
            return new Vector2(p.x / full.width * UnityEngine.Screen.width, (1 - p.y / full.height) * UnityEngine.Screen.height);
        }

        public Vector2 At(string button) => At(Find<Button>(button));

        public T Find<T>(string name) where T : VisualElement => Root.Q<T>(name);

        public List<Button> Buttons() => Root.Query<Button>().ToList();

        // Puzzles

        public void Begin(LevelData level) =>
            typeof(GameDirector).GetMethod("Begin", Private).Invoke(Game, new object[] { level, PlayInfo.ForLevel(new LevelRef(1, 1), level.Par, 0), 1 });

        public static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Private).GetValue(target);

        public static void Raise(object target, string name, params object[] args) => Get<Delegate>(target, name)?.DynamicInvoke(args);

        /// <summary>One of everything. It can never be solved, because no lamp has the colour of the crystal.</summary>
        public static LevelData Everything()
        {
            var b = new BoardState(5, 6);
            void Put(int col, int row, PieceKind kind, bool turn, LightColor color = LightColor.None, bool socket = false, byte link = 0)
            {
                b.Cells[b.Index(col, row)] = new Cell { Kind = kind, CanTurn = turn, Color = color, Link = link };
                b.Sockets[b.Index(col, row)] = socket;
            }
            Put(0, 0, PieceKind.Mirror, true);
            Put(1, 0, PieceKind.FlatMirror, true);
            Put(2, 0, PieceKind.Dichroic, true, LightColor.Blue);
            Put(3, 0, PieceKind.Prism, true);
            Put(4, 0, PieceKind.Dichroic, true, LightColor.Red);
            Put(0, 1, PieceKind.Wedge, true);
            Put(2, 1, PieceKind.Fiber, true, link: 1);
            Put(4, 1, PieceKind.Fiber, true, link: 1);
            Put(0, 2, PieceKind.Source, true, LightColor.Red);
            Put(2, 2, PieceKind.Wall, false);
            Put(4, 2, PieceKind.Target, false, LightColor.Blue);
            Put(0, 3, PieceKind.Mirror, false);
            Put(2, 3, PieceKind.Filter, false, LightColor.Green);
            Put(4, 3, PieceKind.Source, false, LightColor.Green);
            Put(0, 4, PieceKind.Prism, true, socket: true);
            Put(2, 4, PieceKind.Filter, false, LightColor.Red, socket: true);
            b.Sockets[b.Index(4, 4)] = b.Sockets[b.Index(2, 5)] = true;
            return new LevelData { Id = "everything", Start = b, Par = 5, Solution = new Move[0] };
        }

        /// <summary>A mirror to turn once lights the given number of crystals, up to three: colour mirrors share white light out.</summary>
        public static LevelData OneTurn(int crystals = 1)
        {
            var b = new BoardState(5, 5);
            b.Cells[b.Index(0, 4)] = new Cell { Kind = PieceKind.Source, Color = crystals == 1 ? LightColor.Red : LightColor.White };
            b.Cells[b.Index(0, 1)] = new Cell { Kind = PieceKind.Mirror, Rotation = 1, CanTurn = true };
            var left = b.Cells[b.Index(0, 4)].Color;
            for (int i = 1; i < crystals; i++)
            {
                var own = i == 1 ? LightColor.Red : LightColor.Green;
                b.Cells[b.Index(i, 1)] = new Cell { Kind = PieceKind.Dichroic, Color = own };
                b.Cells[b.Index(i, 0)] = new Cell { Kind = PieceKind.Target, Color = own };
                left &= ~own;
            }
            b.Cells[b.Index(4, 1)] = new Cell { Kind = PieceKind.Target, Color = left };
            return new LevelData { Id = "turn", Start = b, Par = 1, Solution = new[] { Move.Turn(b.Index(0, 1)) } };
        }

        // Checks

        /// <summary>Wait until nothing moves on the board any more. Even the longest solve is over in a few seconds.</summary>
        public IEnumerator Settle(string when)
        {
            float end = Time.time + 6;
            yield return Wait(0.3f);
            while (Board.IsShown && (Get<bool>(Board, "_piecesMoving") || Get<bool>(Board, "_anyLightPending") || Get<bool>(Board, "_solving")))
            {
                Assert.Less(Time.time, end, "the board never comes to rest, " + when);
                yield return null;
            }
        }

        public void AssertBoardIsGone(string when)
        {
            int parts = 0;
            foreach (Transform part in Board.transform.Find("Board content"))
            {
                if (!part.gameObject.activeSelf || part.name == "Shatter") continue;
                parts++;
                Assert.Less(part.localScale.x, 0.01f, part.name + " is still there, " + when);
            }
            Assert.Greater(parts, Session.Board.Count, when);
        }

        /// <summary>Once everything has settled, the picture must say exactly what the session says.</summary>
        public void AssertBoardMatches(string when)
        {
            if (Session == null) { Assert.IsFalse(Board.IsShown, "board without a puzzle, " + when); return; }
            Assert.AreSame(Session, Get<PuzzleSession>(Board, "_session"), when);
            var at = Get<PieceView[]>(Board, "_at");
            var board = Session.Board;
            Assert.AreEqual(board.Count, at.Length, when);
            int pieces = 0;
            for (int i = 0; i < board.Count; i++)
            {
                var cell = board.Cells[i];
                if (cell.IsEmpty && at[i] == null) continue;
                string where = $"cell {i} ({cell.Kind}) of {Session.Level.Id}, {when}";
                Assert.AreEqual(cell.IsEmpty, at[i] == null, where);
                pieces++;
                Assert.IsTrue(at[i].Fits(cell, board.CanCarry(i)), "piece in " + where);
                var body = Get<Transform>(at[i], "_transform");
                Assert.IsTrue(body.gameObject.activeInHierarchy, "hidden " + where);
                Assert.Less(Vector3.Distance(BoardSpace.Centre(board, i), body.localPosition), 0.01f, "position of " + where);
                Assert.AreEqual(1, body.localScale.x, 0.01f, "size of " + where);
                float period = 90 * OpticCatalog.Period(cell.Kind);
                float off = Mathf.Repeat(body.localEulerAngles.y - 90 * cell.Rotation + period / 2, period) - period / 2;
                Assert.AreEqual(0, off, 0.5f, "rotation of " + where);
            }
            Assert.AreEqual(pieces, Get<List<PieceView>>(Board, "_active").Count, when);
            Assert.AreEqual(Session.Light.LitTargets, Get<int>(Board, "_litShown"), "lit crystals, " + when);
            Assert.AreEqual(Session.Moves.ToString(), Find<Label>("playMoves").text, "move counter, " + when);
        }
    }
}
