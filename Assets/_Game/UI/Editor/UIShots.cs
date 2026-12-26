using System;
using System.IO;
using PrismPulse.Meta;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI.Editor
{
    /// <summary>
    /// Renders every screen with invented progress to PNG files at several device sizes. Run it without -quit and without -nographics:
    /// Unity -batchmode -projectPath . -executeMethod PrismPulse.UI.Editor.UIShots.Render
    /// PRISM_SHOTS sets the folder. PRISM_SHOTS_ONLY keeps the names that contain one of its comma separated parts.
    /// It also reports small buttons, text outside the screen and touches that would go to the wrong place ("UIShots PROBLEM").
    /// </summary>
    public static class UIShots
    {
        private const string Active = "PrismPulse.UIShots";

        private readonly struct Device
        {
            public readonly string Name;
            public readonly Vector2Int Size;
            public readonly Rect Safe;
            public Device(string name, int w, int h, float left, float bottom, float right, float top)
            { Name = name; Size = new Vector2Int(w, h); Safe = Rect.MinMaxRect(left, bottom, w - right, h - top); }
        }

        private static readonly Device[] Devices =
        {
            new Device("phone", 1179, 2556, 0, 102, 0, 177),
            new Device("small", 750, 1334, 0, 0, 0, 40),
            new Device("ipad", 2048, 2732, 0, 40, 0, 48),
            new Device("side", 2556, 1179, 177, 63, 177, 0),
            new Device("ipadside", 2732, 2048, 0, 40, 0, 48),
            new Device("fold", 1968, 2184, 0, 0, 0, 60)
        };

        private static readonly (string name, Action<GameUI, PlayerProgress> show)[] Scenes =
        {
            ("home", (ui, p) => ui.ShowHome()),
            ("home-new", (ui, p) => { ui.Initialize(new PlayerProgress()); ui.ShowHome(); }),
            ("chapters", (ui, p) => ui.ShowChapters()),
            ("levels", (ui, p) => ui.ShowLevels(3)),
            ("levels-locked", (ui, p) => ui.ShowLevels(4)),
            ("play-lesson", (ui, p) => { ui.ShowPlay(Play(0, 0)); ui.ShowLesson(ChapterCatalog.Step("teach:prism", 0)); }),
            ("play-marks", (ui, p) => { ui.ShowPlay(Play(0, 0)); ui.ShowLesson(ChapterCatalog.Lesson("teach:path", 1)); }),
            ("play-symbols", (ui, p) => { p.Settings.ColorSymbols = true; ui.ShowPlay(Play(3, 1)); p.Settings.ColorSymbols = false; }),
            ("play-hint", (ui, p) => { ui.ShowPlay(Play(14, 3)); ui.OfferHint(); }),
            ("play-leave", (ui, p) => { ui.ShowPlay(Play(31, 2)); ui.OfferLeave(); }),
            ("solved", (ui, p) => Solve(ui, p, new LevelRef(3, 14), 11, 2)),
            ("solved-story", (ui, p) =>
            {
                for (int n = 14; n < 19; n++) p.RecordSolve(new LevelRef(3, n), 9, 3);
                Solve(ui, p, new LevelRef(3, 19), 9, 3);
            }),
            ("solved-daily", (ui, p) => ui.ShowSolved(new SolvedInfo { Play = Done(PlayInfo.ForDaily(Today, 12, 5), 13), Stars = 2, Gain = p.RecordDaily(Today, 13, 2) })),
            ("finished", (ui, p) => ui.ShowChapterFinished(1)),
            ("stories", (ui, p) => ui.ShowStories()),
            ("story", (ui, p) => { ui.ShowStories(); ui.ShowStory(2, 5); }),
            ("daily", (ui, p) => ui.ShowDaily()),
            ("settings", (ui, p) => ui.ShowSettings())
        };

        private static readonly DateTime Today = new DateTime(2026, 12, 26);

        private static PlayInfo Play(int moves, int lit)
        {
            var info = PlayInfo.ForLevel(new LevelRef(3, 14), 9, 5);
            info.Moves = moves;
            info.Lit = lit;
            info.CanUndo = moves > 0;
            return info;
        }

        private static PlayInfo Done(PlayInfo info, int moves) { info.Moves = moves; info.Lit = info.Total; return info; }

        private static void Solve(GameUI ui, PlayerProgress p, LevelRef level, int moves, int stars)
            => ui.ShowSolved(new SolvedInfo { Play = Done(PlayInfo.ForLevel(level, 9, 5), moves), Stars = stars, Gain = p.RecordSolve(level, moves, stars) });

        private static PlayerProgress Invent()
        {
            var p = new PlayerProgress();
            for (int n = 1; n <= 36; n++) p.RecordSolve(new LevelRef(1, n), 8, 1 + (n * 7 + n / 3) % 3);
            for (int n = 1; n <= 28; n++) if (n != 19) p.RecordSolve(new LevelRef(2, n), 8, 1 + (n * 5 + 1) % 3);
            for (int n = 1; n <= 13; n++)
            {
                if (n == 9) p.LeaveForLater(new LevelRef(3, n));
                else p.RecordSolve(new LevelRef(3, n), 8, 1 + (n * 5) % 3);
            }
            p.RecordDaily(Today.AddDays(-1), 10, 3);
            p.RecordDaily(Today.AddDays(-4), 14, 2);
            for (int i = 1; i < 12; i++) p.RecordEndless(i);
            for (int c = 1; c <= 3; c++) for (int s = 1; s <= 6; s++) if (c * 10 + s != 32) p.MarkSeen(PlayerProgress.StoryKey(c, s));
            return p;
        }

        [MenuItem("Prism Pulse/UI/Render shots")]
        public static void Render()
        {
            UISetup.Build();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Active, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (SessionState.GetBool(Active, false)) EditorApplication.update += Step;
        }

        private static GameUI _ui;
        private static RenderTexture _target;
        private static int _device, _scene, _frames;
        private static double _shownAt;
        private static bool _failed;

        private static string Name => Devices[_device].Name + "-" + Scenes[_scene].name;

        private static void Step()
        {
            if (!EditorApplication.isPlaying) return;
            try { Advance(); }
            catch (Exception e) { Debug.LogException(e); _failed = true; Finish(); }
        }

        private static void Advance()
        {
            if (_ui == null)
            {
                while (_device < Devices.Length && !Wanted()) Skip();
                if (_device >= Devices.Length) { Finish(); return; }
                var device = Devices[_device];
                _target = new RenderTexture(device.Size.x, device.Size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UISetup.PrefabPath);
                _ui = UnityEngine.Object.Instantiate(prefab).GetComponent<GameUI>();
                var panel = _ui.GetComponent<UIDocument>().panelSettings;
                panel.targetTexture = _target;
                panel.clearColor = true;
                panel.colorClearValue = new Color(0.05f, 0.05f, 0.12f, 1f);
                _ui.UtcToday = () => Today;
                _ui.ForceScreen(device.Size, device.Safe);
                var progress = Invent();
                _ui.Initialize(progress);
                Scenes[_scene].show(_ui, progress);
                _frames = 0;
                _shownAt = EditorApplication.timeSinceStartup;
                return;
            }

            _frames++;
            if (_frames == 4) DrawBackdrop();
            // Wait for transitions and for the stars.
            if (_frames < 12 || EditorApplication.timeSinceStartup - _shownAt < 1.7) return;
            Save(Name);
            Check();
            UnityEngine.Object.DestroyImmediate(_ui.gameObject);
            _ui = null;
            _target.Release();
            Skip();
        }

        private static bool Wanted()
        {
            string only = Environment.GetEnvironmentVariable("PRISM_SHOTS_ONLY");
            if (string.IsNullOrEmpty(only)) return true;
            foreach (string part in only.Split(',')) if (Name.Contains(part)) return true;
            return false;
        }

        private static void Skip() { if (++_scene >= Scenes.Length) { _scene = 0; _device++; } }

        /// <summary>A stand-in for the 3D scene: a 7 x 9 board or a crystal exactly in the free area.</summary>
        private static void DrawBackdrop()
        {
            bool board = _ui.Screen == UiScreen.Play || _ui.Screen == UiScreen.Solved;
            if (!board && _ui.Screen != UiScreen.Home && _ui.Screen != UiScreen.ChapterFinished) return;
            var area = board ? _ui.BoardViewport : _ui.MonumentViewport;
            var back = new VisualElement { pickingMode = PickingMode.Ignore };
            back.style.position = Position.Absolute;
            back.style.left = back.style.top = back.style.right = back.style.bottom = 0;
            back.generateVisualContent += context =>
            {
                var full = back.contentRect;
                var r = new Rect(area.x * full.width, (1f - area.yMax) * full.height, area.width * full.width, area.height * full.height);
                var p = context.painter2D;
                p.strokeColor = new Color(1f, 1f, 1f, 0.25f);
                p.lineWidth = 1f;
                Box(p, r);
                p.Stroke();
                if (board)
                {
                    float cell = Mathf.Min(r.width / 7f, r.height / 9f);
                    p.fillColor = new Color(0.13f, 0.14f, 0.26f);
                    for (int i = 0; i < 63; i++)
                    {
                        Box(p, new Rect(r.center.x + (i % 7 - 3.5f) * cell + 1.5f, r.center.y + (i / 7 - 4.5f) * cell + 1.5f, cell - 3f, cell - 3f));
                        p.Fill();
                    }
                    return;
                }
                float s = Mathf.Min(r.width, r.height) * 0.42f;
                p.fillColor = new Color(0.35f, 0.4f, 0.75f);
                p.BeginPath();
                p.MoveTo(r.center + new Vector2(0, -s));
                p.LineTo(r.center + new Vector2(s * 0.6f, 0));
                p.LineTo(r.center + new Vector2(0, s));
                p.LineTo(r.center + new Vector2(-s * 0.6f, 0));
                p.ClosePath();
                p.Fill();
            };
            _ui.GetComponent<UIDocument>().rootVisualElement.Insert(0, back);
        }

        private static void Box(Painter2D p, Rect r)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
        }

        private static void Check()
        {
            bool open = _ui.Screen == UiScreen.Play || _ui.Screen == UiScreen.Solved;
            Vector2 middle = Vector2.Scale(_ui.BoardViewport.center, Devices[_device].Size);
            if (_ui.Screen != UiScreen.Home && _ui.Screen != UiScreen.ChapterFinished && _ui.PointerOverUI(middle) == open) Complain("a touch on the board goes to the wrong place");
            var root = _ui.GetComponent<UIDocument>().rootVisualElement;
            root.Query<Button>().ForEach(b =>
            {
                if (Showing(b) && (b.layout.width < 43.5f || b.layout.height < 43.5f)) Complain("small button " + b.name + " " + b.layout.size);
            });
            root.Query<Label>().ForEach(l =>
            {
                if (!Showing(l) || string.IsNullOrEmpty(l.text)) return;
                var full = root.worldBound;
                var r = l.worldBound;
                bool scrolls = l.GetFirstAncestorOfType<ScrollView>() != null;
                if (r.xMin < full.xMin - 0.5f || r.xMax > full.xMax + 0.5f || !scrolls && (r.yMin < full.yMin - 0.5f || r.yMax > full.yMax + 0.5f))
                    Complain("text outside the screen: " + l.text);
            });
            Debug.Log("UIShots: " + Name + " board " + _ui.BoardViewport + " monument " + _ui.MonumentViewport);
        }

        private static bool Showing(VisualElement e)
        {
            if (e.resolvedStyle.visibility != Visibility.Visible) return false;
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private static void Complain(string text) => Debug.LogWarning("UIShots PROBLEM " + Name + ": " + text);

        private static void Save(string name)
        {
            string folder = Environment.GetEnvironmentVariable("PRISM_SHOTS");
            if (string.IsNullOrEmpty(folder)) folder = "Temp/UIShots";
            Directory.CreateDirectory(folder);
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var picture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            CheckStars(picture);
            UnityEngine.Object.DestroyImmediate(picture);
        }

        /// <summary>Reads the picture itself: the classes can be right while the stars are still drawn in the old colour.</summary>
        private static void CheckStars(Texture2D picture)
        {
            if (_ui.Screen != UiScreen.Solved) return;
            var root = _ui.GetComponent<UIDocument>().rootVisualElement;
            int gold = 0, lit = 0;
            for (int i = 1; i <= 3; i++)
            {
                var star = root.Q<Icon>("star" + i);
                if (star.ClassListContains("lit")) lit++;
                Vector2 at = star.worldBound.center / root.worldBound.size;
                var c = picture.GetPixel(Mathf.RoundToInt(at.x * picture.width), Mathf.RoundToInt((1f - at.y) * picture.height));
                if (c.r > 0.85f && c.g > 0.65f && c.b < 0.6f) gold++;
            }
            if (lit == 0 || gold != lit) Complain("stars lit " + lit + ", but golden in the picture " + gold);
        }

        private static void Finish()
        {
            EditorApplication.update -= Step;
            SessionState.EraseBool(Active);
            Debug.Log("UIShots: finished");
            if (Application.isBatchMode) EditorApplication.Exit(_failed ? 1 : 0);
            else EditorApplication.ExitPlaymode();
        }
    }
}
