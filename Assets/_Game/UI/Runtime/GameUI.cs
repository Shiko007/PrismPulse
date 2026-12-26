using System;
using System.Collections.Generic;
using PrismPulse.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    /// <summary>
    /// All screens of the game. Menus navigate among themselves; everything that touches a puzzle is an event for the App.
    /// It reads PlayerProgress and only ever writes to its settings and to the list of seen story cards.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class GameUI : MonoBehaviour
    {
        /// <summary>A phone is this many units wide, so a unit is about one point.</summary>
        private const float PhoneWidth = 390f;
        private const float TabletWidth = 680f;

        // Events for the App

        /// <summary>A level was picked in the grid. It is always playable.</summary>
        public event Action<LevelRef> LevelChosen;
        /// <summary>The big button on Home. Start PlayerProgress.TryNextLevel, or endless if that returns false.</summary>
        public event Action PlayPressed;
        /// <summary>"How to play" in the settings.</summary>
        public event Action TutorialPressed;
        public event Action<DateTime> DailyChosen;
        public event Action EndlessChosen;
        public event Action UndoPressed;
        /// <summary>Restart during play, and Replay after a solve.</summary>
        public event Action RestartPressed;
        public event Action HintPressed;
        /// <summary>The player accepted OfferLeave. In endless mode this means: skip this puzzle.</summary>
        public event Action LeaveForLaterPressed;
        /// <summary>After a level, a finished chapter or an endless puzzle: start the next one.</summary>
        public event Action NextPressed;
        /// <summary>The player went to Home (which is already showing).</summary>
        public event Action HomePressed;
        /// <summary>A value in PlayerProgress.Settings changed. Apply it; saving can wait for SaveRequested.</summary>
        public event Action SettingsChanged;
        /// <summary>Settings were closed or a story was read: a good moment to save.</summary>
        public event Action SaveRequested;
        public event Action<UiSound> Sound;
        /// <summary>After every change of screen. Hide the board unless it is Play or Solved; show the sculpture for Home and ChapterFinished.</summary>
        public event Action<UiScreen> ScreenChanged;
        /// <summary>BoardViewport or MonumentViewport changed: rotation, resize, or the solved sheet needs room.</summary>
        public event Action ViewportsChanged;

        [SerializeField] private UIDocument _document;

        private readonly Dictionary<UiScreen, VisualElement> _screens = new Dictionary<UiScreen, VisualElement>();
        private readonly List<VisualElement> _safeAreas = new List<VisualElement>();
        private PanelSettings _panel;
        private VisualElement _root;
        private VisualElement _app;
        private PlayerProgress _progress;
        private int _chapter = 1;
        private int _accent = 1;
        private bool _landscape;
        private Vector2Int _size;
        private Rect _safe;
        private Vector2Int _forcedSize;
        private Rect _forcedSafe;

        public UiScreen Screen { get; private set; }

        /// <summary>The chapter the current screen is about.</summary>
        public int Chapter => _chapter;

        /// <summary>Gives the current UTC day. The App can replace it, for example with a trusted clock.</summary>
        public Func<DateTime> UtcToday { get; set; } = () => DateTime.UtcNow.Date;

        /// <summary>Free area for the board, from 0 to 1 with the origin at the bottom left, like Camera.rect. Smaller while the solved sheet shows.</summary>
        public Rect BoardViewport { get; private set; } = new Rect(0f, 0.15f, 1f, 0.75f);

        /// <summary>Free area for the sculpture on Home and on the chapter finished screen, in the same space.</summary>
        public Rect MonumentViewport { get; private set; } = new Rect(0f, 0.4f, 1f, 0.45f);

        private void Reset() => _document = GetComponent<UIDocument>();
        private void OnEnable() => Bind();
        private void OnDestroy() { if (_panel != null) Destroy(_panel); }

        private void Update()
        {
            // Rotation, split view and folding change these without any event.
            if (_forcedSize == default && (_size.x != UnityEngine.Screen.width || _size.y != UnityEngine.Screen.height || _safe != UnityEngine.Screen.safeArea)) Fit();
        }

        /// <summary>Give the UI the loaded progress. Call it once, before showing anything. The UI keeps the reference.</summary>
        public void Initialize(PlayerProgress progress)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            Bind();
            _chapter = progress.CurrentChapter;
            _app.EnableInClassList("still", progress.Settings.ReducedMotion);
        }

        // Setup

        private void Bind()
        {
            var root = _document.rootVisualElement;
            if (root == null || root == _root) return;
            if (_panel == null)
            {
                // A copy, because the scale depends on the device and the asset must not change.
                _panel = Instantiate(_document.panelSettings);
                _panel.name = "GameUI Panel";
                _document.panelSettings = _panel;
                root = _document.rootVisualElement;
            }
            _root = root;
            _app = root.Q("app");
            _screens.Clear();
            Add(UiScreen.Home, "home");
            Add(UiScreen.Chapters, "chapters");
            Add(UiScreen.Levels, "levels");
            Add(UiScreen.Play, "play");
            Add(UiScreen.Solved, "solved");
            Add(UiScreen.ChapterFinished, "finished");
            Add(UiScreen.Stories, "stories");
            Add(UiScreen.Daily, "daily");
            Add(UiScreen.Settings, "settings");
            _safeAreas.Clear();
            _root.Query(className: "safe").ForEach(_safeAreas.Add);

            BindMenus();
            BindPlay();

            // Above the board, only buttons and panels may catch touches.
            _root.pickingMode = PickingMode.Ignore;
            _app.pickingMode = PickingMode.Ignore;
            foreach (var screen in new[] { UiScreen.Home, UiScreen.Play, UiScreen.Solved, UiScreen.ChapterFinished })
                _screens[screen].Query<VisualElement>().ForEach(LetThrough);

            _homeArea.RegisterCallback<GeometryChangedEvent>(_ => UpdateViewports());
            _boardArea.RegisterCallback<GeometryChangedEvent>(_ => UpdateViewports());
            _solvedArea.RegisterCallback<GeometryChangedEvent>(_ => UpdateViewports());
            _finishedArea.RegisterCallback<GeometryChangedEvent>(_ => UpdateViewports());
            Fit();
            if (Screen != UiScreen.None) _screens[Screen].AddToClassList("on");
        }

        private void Add(UiScreen screen, string elementName) => _screens[screen] = _app.Q(elementName);

        private static void LetThrough(VisualElement e)
        {
            if (!(e is Button) && !e.ClassListContains("blocks")) e.pickingMode = PickingMode.Ignore;
        }

        /// <summary>A button works only while its own screen is showing, so a fast double tap can't act twice.</summary>
        private Button On(string elementName, UiScreen owner, Action action, UiSound sound = UiSound.Tap)
        {
            var button = _app.Q<Button>(elementName);
            button.focusable = false;
            button.clicked += () =>
            {
                if (Screen != owner || _cardOpen) return;
                Sound?.Invoke(sound);
                action();
            };
            return button;
        }

        private void Text(string elementName, string text) => _app.Q<Label>(elementName).text = text;

        private static void SetText(Label label, string text) { if (label.text != text) label.text = text; }

        // Screens

        private void Show(UiScreen screen, int chapter)
        {
            StopSolvedShow();
            CloseCard();
            SetAccent(chapter);
            var before = Screen;
            Screen = screen;
            foreach (var pair in _screens) pair.Value.EnableInClassList("on", pair.Key == screen);
            if (screen != UiScreen.None) Redraw(_screens[screen]);
            if (before == UiScreen.Settings && screen != UiScreen.Settings) SaveRequested?.Invoke();
            UpdateViewports();
            ScreenChanged?.Invoke(screen);
        }

        /// <summary>Drawings read their colour while drawing, and a change of colour alone doesn't make Unity draw them again.</summary>
        private static void Redraw(VisualElement parent) => parent.Query<Drawing>().ForEach(d => d.MarkDirtyRepaint());

        private void SetAccent(int chapter)
        {
            _app.RemoveFromClassList(AccentClass(_accent));
            _app.AddToClassList(AccentClass(chapter));
            _accent = chapter;
        }

        internal static string AccentClass(int chapter) => "ch-" + chapter;

        /// <summary>Hide everything, for example during the first loading.</summary>
        public void HideAll() => Show(UiScreen.None, _accent);

        /// <summary>One step back, for a hardware back button or Escape. False if there is nowhere to go.</summary>
        public bool GoBack()
        {
            if (_cardOpen) { CloseCard(); return true; }
            switch (Screen)
            {
                case UiScreen.Chapters: case UiScreen.Stories: case UiScreen.Daily: case UiScreen.ChapterFinished: GoHome(); return true;
                case UiScreen.Levels: ShowChapters(); return true;
                case UiScreen.Play: case UiScreen.Solved: LeavePuzzle(); return true;
                case UiScreen.Settings: LeaveSettings(); return true;
                default: return false;
            }
        }

        private void GoHome() { ShowHome(); HomePressed?.Invoke(); }

        /// <summary>A daily or endless puzzle takes a moment to make. Say so where the player tapped; the next screen takes it away.</summary>
        public void ShowMaking(string line)
        {
            switch (Screen)
            {
                case UiScreen.Home:
                    Text("homeEndlessSub", line);
                    if (_progress.AllSolved) Text("homePlaySub", line);
                    break;
                case UiScreen.Daily: _days[_dayPicked].Date.text = line; break;
                case UiScreen.Solved: Text("solvedNextText", line); break;
                case UiScreen.Play: ShowLesson(line); break;
            }
        }

        /// <summary>The app may sleep for days: come back to the right day.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused || _progress == null || _today == UtcToday().Date) return;
            if (Screen == UiScreen.Home) ShowHome();
            else if (Screen == UiScreen.Daily) ShowDaily();
        }

        // Layout

        /// <summary>For tests and pictures: pretend the screen has this size and safe area (pixels, origin bottom left).</summary>
        internal void ForceScreen(Vector2Int size, Rect safe) { _forcedSize = size; _forcedSafe = safe; Fit(); }

        /// <summary>Pixels per unit: phones are 390 units wide, squarer screens up to 680, so tablets show more and not only bigger.</summary>
        internal static float ScaleFor(int width, int height)
        {
            float shorter = Mathf.Max(1, Mathf.Min(width, height)), longer = Mathf.Max(width, height);
            float units = Mathf.Lerp(PhoneWidth, TabletWidth, Mathf.InverseLerp(1.7f, 1.4f, longer / shorter));
            return shorter / units;
        }

        private void Fit()
        {
            if (_app == null) return;
            bool forced = _forcedSize != default;
            _size = forced ? _forcedSize : new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            _safe = forced ? _forcedSafe : UnityEngine.Screen.safeArea;
            if (_size.x < 1 || _size.y < 1) return;
            float scale = ScaleFor(_size.x, _size.y);
            _panel.scale = scale;

            float width = _size.x / scale, height = _size.y / scale;
            _landscape = width > height * 1.05f;
            _app.EnableInClassList("landscape", _landscape);
            _app.EnableInClassList("portrait", !_landscape);
            _app.EnableInClassList("wide", width >= 640f);
            _app.EnableInClassList("roomy", !_landscape && width >= 600f && height >= 860f);
            _app.EnableInClassList("tall", !_landscape && height / width > 1.95f);
            _app.EnableInClassList("low", _landscape && height < 500f);

            // Next to a notch or home bar a small gap is enough; at a plain edge the content needs its own margin.
            float left = Inset(_safe.xMin, 16f, 4f), right = Inset(_size.x - _safe.xMax, 16f, 4f);
            float top = Inset(_size.y - _safe.yMax, 8f, 2f), bottom = Inset(_safe.yMin, 12f, 0f);
            foreach (var area in _safeAreas)
            {
                area.style.paddingLeft = left;
                area.style.paddingRight = right;
                area.style.paddingTop = top;
                area.style.paddingBottom = bottom;
            }

            // The colour legend stands over the board, or in the left column in landscape.
            var above = _landscape ? _hudInfo : _hudInfo.parent;
            if (_legend.parent != above) above.Insert(_landscape ? above.childCount : above.IndexOf(_hudInfo) + 1, _legend);

            // The message belongs near the thumb: above the buttons, or in the left column in landscape.
            var parent = _landscape ? _hudInfo : _hudBottom;
            if (_message.parent != parent) parent.Insert(_landscape ? parent.childCount : 0, _message);

            float Inset(float pixels, float plain, float extra) => Mathf.Max(plain, Mathf.Max(0f, pixels) / scale + extra);
        }

        private void UpdateViewports()
        {
            var board = Normalized(Screen == UiScreen.Solved ? _solvedArea : _boardArea, BoardViewport);
            var monument = Normalized(Screen == UiScreen.ChapterFinished ? _finishedArea : _homeArea, MonumentViewport);
            if (Same(board, BoardViewport) && Same(monument, MonumentViewport)) return;
            BoardViewport = board;
            MonumentViewport = monument;
            ViewportsChanged?.Invoke();
        }

        private static bool Same(Rect a, Rect b)
            => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) + Mathf.Abs(a.width - b.width) + Mathf.Abs(a.height - b.height) < 0.001f;

        /// <summary>From layout only, so running transitions don't matter.</summary>
        private Rect Normalized(VisualElement area, Rect fallback)
        {
            var full = _root.layout;
            var r = area.layout;
            if (!(full.width > 1f) || !(full.height > 1f) || !(r.width > 1f) || !(r.height > 1f)) return fallback;
            float x = r.x, y = r.y;
            for (var e = area.hierarchy.parent; e != null && e != _root; e = e.hierarchy.parent) { x += e.layout.x; y += e.layout.y; }
            return new Rect(x / full.width, 1f - (y + r.height) / full.height, r.width / full.width, r.height / full.height);
        }

        /// <summary>True if a touch at this screen position (pixels, origin bottom left) belongs to the interface and not to the board.</summary>
        public bool PointerOverUI(Vector2 screenPosition)
        {
            if (_root?.panel == null || _size.x < 1 || _size.y < 1) return false;
            var full = _root.layout;
            var point = new Vector2(screenPosition.x / _size.x * full.width, (1f - screenPosition.y / _size.y) * full.height);
            return _root.panel.Pick(point) != null;
        }
    }
}
