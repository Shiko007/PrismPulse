using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using PrismPulse.Audio;
using PrismPulse.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using PlayMode = PrismPulse.UI.PlayMode;

namespace PrismPulse.App
{
    /// <summary>
    /// Connects the rules, the board, the screens, the sound and the save. It owns the current puzzle.
    /// Nothing else in the game knows about more than its own part.
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        [SerializeField] private BoardView _board;
        [SerializeField] private MonumentView _monument;
        [SerializeField] private GameUI _ui;
        [SerializeField] private AudioDirector _audio;

        private readonly Campaign _campaign = new Campaign();
        private readonly PuzzleMaker _maker = new PuzzleMaker();
        private readonly StruggleDetector _struggle = new StruggleDetector();
        private readonly Haptics _haptics = new Haptics();

        private ProgressStore _store;
        private PlayerProgress _progress;
        private PuzzleSession _session;
        private PlayInfo _info;
        private int _visit;          // changes with every puzzle or restart, so late answers from other threads are dropped
        private bool _hinting;
        private int _hintAsked;     // changes with every hint, so an answer for an older position is dropped
        private string _lesson;
        private bool _guided;        // a lesson that shows every tap
        private bool _tour;          // "How to play": the first levels in order, solved or not
        private const int TourEnd = 10;
        private int _shardsShown = -1, _shardChapter;
        private int _litShown;
        private readonly List<Vector3> _splinters = new List<Vector3>(64);
        private readonly List<Vector4> _splinterLights = new List<Vector4>(64);
        private Rect _view, _viewFrom, _viewTo;
        private float _viewTime = 1;

        public PuzzleSession Session => _session;
        public PlayerProgress Progress => _progress;
        /// <summary>Where the save lives. Tests set another place before Start.</summary>
        public string SavePath { get; set; }

        private void Awake()
        {
            Application.targetFrameRate = 120;
        }

        private void Start()
        {
            _store = new ProgressStore(SavePath ?? Path.Combine(Application.persistentDataPath, "progress.json"));
            _store.Load(out _progress);

            _ui.Initialize(_progress);
            _ui.PlayPressed += PlayNext;
            _ui.NextPressed += PlayFollowing;
            _ui.LevelChosen += PlayLevel;
            _ui.TutorialPressed += () => { PlayLevel(new LevelRef(1, 1)); _tour = true; };
            _ui.DailyChosen += PlayDaily;
            _ui.EndlessChosen += PlayEndless;
            _ui.UndoPressed += Undo;
            _ui.RestartPressed += Restart;
            _ui.HintPressed += Hint;
            _ui.LeaveForLaterPressed += LeaveForLater;
            _ui.SettingsChanged += ApplySettings;
            _ui.SaveRequested += Save;
            _ui.ScreenChanged += OnScreen;
            _ui.ViewportsChanged += OnViewports;
            _ui.Sound += OnUiSound;

            _board.IsPointerOverUI = _ui.PointerOverUI;
            _board.MoveRequested += OnMove;
            _board.TargetsChanged += OnTargets;
            _board.CrystalBroke += (n, total) => { _audio.Play(Sfx.Shatter); _haptics.Medium(); };
            _board.RainbowBurst += () => { _audio.Play(Sfx.Perfect); _haptics.Success(); };
            _board.BoardBroke += () => { _audio.Play(Sfx.Finale); StartCoroutine(Rumble()); };
            _monument.LightArrived += () => _haptics.Medium();
            _board.PieceGrabbed += () => _haptics.Light();
            _board.IllegalTap += () => { _audio.Play(Sfx.Blocked); _haptics.Light(); };
            ApplySettings();

            // The first launch goes straight into the first puzzle.
            if (_progress.IsNewPlayer) PlayLevel(new LevelRef(1, 1));
            else { _ui.ShowHome(); _audio.PlayMusic(0); }
        }

        private void Update()
        {
            GlideBoard();
            if (_session == null || _session.Solved || _ui.Screen != UiScreen.Play) return;
            var offer = _struggle.Tick(Time.unscaledDeltaTime);
            if (offer != HelpOffer.None) { _ui.Offer(offer); _audio.Play(Sfx.Hint); }
        }

        private void OnApplicationPause(bool paused) { if (paused) Save(); }
        private void OnApplicationQuit() => Save();
        private void Save() { if (_progress != null) _store.Save(_progress); }

        // Starting puzzles

        private void PlayNext()
        {
            if (_progress.TryNextLevel(out var level)) PlayLevel(level);
            else PlayEndless();
        }

        private void PlayFollowing()
        {
            if (_info.Mode == PlayMode.Endless) { PlayEndless(); return; }
            if (_tour && _info.Mode == PlayMode.Level && _info.Level.Chapter == 1 && _info.Level.Number < TourEnd)
            {
                var next = new LevelRef(1, _info.Level.Number + 1);
                if (_progress.CanPlay(next)) { PlayLevel(next); return; }
            }
            _tour = false;
            if (_info.Mode == PlayMode.Level && _progress.TryNextLevel(_info.Level, out var level)) PlayLevel(level);
            else PlayNext();
        }

        private void PlayLevel(LevelRef level)
        {
            if (!_progress.CanPlay(level)) return;
            _progress.Visit(level);
            var data = _campaign.Get(level);
            Begin(data, PlayInfo.ForLevel(level, data.Par, 0), level.Chapter);
            _ui.ShowLesson(_lesson = LessonFor(data));
            _board.Focus = ChapterCatalog.ExplainsDots(data.Tag) ? MarkFocus.Dots : ChapterCatalog.ExplainsCurves(data.Tag) ? MarkFocus.Curves : MarkFocus.None;
            _guided = ChapterCatalog.IsGuided(data.Tag);
            Guide();
        }

        /// <summary>In a guided lesson, says what to do now and marks the piece to touch. It doesn't count as a hint.</summary>
        private async void Guide()
        {
            if (!_guided || _session == null || _session.Solved) return;
            var session = _session;
            int visit = _visit, moves = session.Moves;
            string step = ChapterCatalog.Step(session.Level.Tag, moves, _progress.Settings.LightGuides);
            if (step != null) _ui.ShowLesson(_lesson = step);
            Move? move = null;
            try { move = await _maker.Hint(session.Board); }
            catch (Exception e) { Debug.LogException(e); }
            if (this == null || visit != _visit || session != _session || session.Moves != moves || session.Solved || move == null) return;
            _board.ShowHint(move.Value);
        }

        private string LessonFor(LevelData level)
        {
            string line = ChapterCatalog.Lesson(level.Tag, level.Chapter, _progress.Settings.LightGuides);
            return string.IsNullOrEmpty(line) ? null : line;
        }

        private async void PlayDaily(DateTime day)
        {
            var level = await Make(_maker.Daily(day));
            if (level != null) Begin(level, PlayInfo.ForDaily(day, level.Par, 0), 0);
        }

        private async void PlayEndless()
        {
            int step = _progress.EndlessStep;
            var level = await Make(_maker.Endless(step));
            if (level == null) return;
            Begin(level, PlayInfo.ForEndless(step, level.Par, 0), 0);
            _maker.Prepare(step + 1);
        }

        /// <summary>Null if the player went somewhere else meanwhile, or if making the puzzle failed.</summary>
        private async Task<LevelData> Make(Task<LevelData> work)
        {
            int visit = ++_visit;
            if (!work.IsCompleted) _ui.ShowMaking(Strings.Making);
            try
            {
                var level = await work;
                return this != null && visit == _visit ? level : null;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this != null && visit == _visit) _ui.ShowMaking(Strings.MakingFailed);
                return null;
            }
        }

        private void Begin(LevelData level, PlayInfo info, int chapter)
        {
            _visit++;
            _hinting = false;
            _lesson = null;
            _guided = false;
            _session = new PuzzleSession(level);
            _info = info;
            _info.Total = _session.Light.TargetCount;
            _info.Lit = _session.Light.LitTargets;
            _litShown = 0;
            _struggle.Begin(level.Par, _info.Lit, _info.Total, info.Mode != PlayMode.Daily);
            _monument.Hide();
            _ui.ShowPlay(_info);
            _view = _ui.BoardViewport;
            _viewTime = 1;
            _board.SetViewport(_view);
            _board.Show(_session, chapter);
            _board.InputEnabled = true;
            _audio.SetCalm(false);
            _audio.PlayMusic(chapter);
        }

        // Playing

        private void OnMove(Move move)
        {
            if (_session == null) return;
            int split = LitPrisms(), mixed = Mixed();
            if (!_session.TryMove(move)) { _audio.Play(Sfx.Blocked); return; }

            _hinting = false;
            _board.Apply(move, false);
            _audio.Play(move.Kind == MoveKind.Turn ? Sfx.Turn : Sfx.Drop);
            _haptics.Light();
            if (Mixed() > mixed) _audio.Play(Sfx.Merge);
            else if (LitPrisms() > split) _audio.Play(Sfx.Split);

            _struggle.Moved(_session.Light.LitTargets);
            Refresh();
            if (_session.Solved) Finish();
            else Guide();
        }

        private void Undo()
        {
            if (_session == null || !_session.TryUndo(out var move)) return;
            _hinting = false;
            _board.Apply(move, true);
            _audio.Play(Sfx.Undo);
            _struggle.Undone(_session.Light.LitTargets);
            Refresh();
            Guide();
        }

        private void Restart()
        {
            if (_session == null) return;
            bool replay = _session.Solved;
            _visit++;
            _hinting = false;
            _session.Restart();
            Refresh();
            if (replay)
            {
                _struggle.Begin(_info.Par, _info.Lit, _info.Total, _info.Mode != PlayMode.Daily);
                _ui.ShowPlay(_info);
                _audio.SetCalm(false);
            }
            else _struggle.Restarted(_info.Lit);
            _ui.ShowLesson(_lesson);
            _board.Rebuild();
            _board.InputEnabled = true;
            Guide();
            _audio.Play(Sfx.Undo);
        }

        private async void Hint()
        {
            if (_session == null || _session.Solved || _hinting) return;
            _hinting = true;
            int visit = _visit, asked = ++_hintAsked;
            var session = _session;
            Move? move = null;
            try { move = await _maker.Hint(session.Board); }
            catch (Exception e) { Debug.LogException(e); }
            // The player moved on while the solver was thinking.
            if (this == null || asked != _hintAsked || !_hinting || visit != _visit) return;
            _hinting = false;
            if (move == null) { _ui.ShowLesson(HintFallback); return; }
            session.CountHint();
            _struggle.HintTaken();
            _board.ShowHint(move.Value);
            _audio.Play(Sfx.Hint);
        }

        private const string HintFallback = "This one got tangled. Restart is free, and hints work best from there.";

        private void LeaveForLater()
        {
            if (_session == null) return;
            if (_info.Mode == PlayMode.Endless) { _progress.SkipEndless(); Save(); PlayEndless(); return; }
            if (_info.Mode != PlayMode.Level) return;
            _progress.LeaveForLater(_info.Level);
            Save();
            // With nothing else left, starting the same level again would only throw the board away.
            if (_progress.TryNextLevel(_info.Level, out var next) && next != _info.Level) PlayLevel(next);
            else _ui.ShowHome();
        }

        private void Refresh()
        {
            _info.Moves = _session.Moves;
            _info.Lit = _session.Light.LitTargets;
            _info.CanUndo = _session.CanUndo;
            _ui.UpdatePlay(_info);
        }

        private void Finish()
        {
            _struggle.Finished();
            _ui.ClearOffer();
            _ui.ShowLesson(null);
            _board.InputEnabled = false;

            int stars = _session.Stars;
            bool level = _info.Mode == PlayMode.Level;
            int solvedBefore = level ? _progress.SolvedIn(_info.Level.Chapter) : 0;
            var gain = default(SolveGain);
            switch (_info.Mode)
            {
                case PlayMode.Level: gain = _progress.RecordSolve(_info.Level, _session.Moves, stars); break;
                case PlayMode.Daily: gain = _progress.RecordDaily(_info.Day, _session.Moves, stars); break;
                case PlayMode.Endless: _progress.RecordEndless(_info.Step); break;
            }
            Save();

            var solved = new SolvedInfo { Play = _info, Stars = stars, Gain = gain };
            int visit = _visit;
            bool finale = level && (gain.FinishedChapter || _info.Level.Number == PlayerProgress.LevelsPerChapter);
            _audio.SetCalm(true);
            _audio.Play(Sfx.Solved);
            _haptics.Success();
            _board.PlaySolved(() =>
            {
                if (visit != _visit || _ui.Screen != UiScreen.Play) return;
                _splinters.Clear();
                _splinterLights.Clear();
                _board.CollectSplinters(_splinters, _splinterLights);
                _ui.ShowSolved(solved);
                if (level && (gain.FirstSolve || finale) && !_progress.Settings.ReducedMotion) ShowWin(solvedBefore);
            }, stars == 3, finale);
        }

        /// <summary>The light of the crystals flies into the sculpture, so every new level visibly builds it.</summary>
        private void ShowWin(int solvedBefore)
        {
            int chapter = _info.Level.Chapter;
            _monument.ShowWin(chapter, solvedBefore, _progress.SolvedIn(chapter), _view, _splinters, _splinterLights);
            _shardChapter = chapter;
            _shardsShown = _progress.ShardsIn(chapter);
        }

        private IEnumerator Rumble()
        {
            for (int i = 0; i < 6; i++)
            {
                _haptics.Medium();
                yield return new WaitForSecondsRealtime(0.13f);
            }
        }

        /// <summary>How full the next shard is.</summary>
        private float NextShard(int chapter) => _progress.SolvedIn(chapter) % PlayerProgress.LevelsPerShard / (float)PlayerProgress.LevelsPerShard;

        // How many prisms carry light, and how many pieces send out mixed colours. Only used to choose a sound.
        private int LitPrisms()
        {
            int n = 0;
            var cells = _session.Board.Cells;
            for (int i = 0; i < cells.Length; i++)
                if (cells[i].Kind == PieceKind.Prism && _session.Light.Arriving[i] != LightColor.None) n++;
            return n;
        }

        private int Mixed()
        {
            int n = 0;
            var cells = _session.Board.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].IsEmpty) continue;
                LightColor all = _session.Light.Arriving[i], one = LightColor.None;
                for (int d = 0; d < 8; d++) if (_session.Light.In[i * 8 + d] == all) one = all;
                if (all != one) n++;
            }
            return n;
        }

        // Screens, sound, settings

        private void OnTargets(int lit, int total)
        {
            if (lit > _litShown) { _audio.PlayTargetLit(lit, total); _haptics.Medium(); _ui.ClearOffer(); }
            else if (lit < _litShown) _audio.Play(Sfx.TargetLost);
            _litShown = lit;
        }

        private void OnScreen(UiScreen screen)
        {
            bool puzzle = screen == UiScreen.Play || screen == UiScreen.Solved;
            if (!puzzle) _tour = false;
            if (!puzzle) _visit++; // also stops a puzzle that is still being made from opening over the menus
            if (!puzzle && _session != null)
            {
                _session = null;
                _board.Hide();
                _audio.SetCalm(false);
            }
            if (screen == UiScreen.Home || screen == UiScreen.ChapterFinished) ShowMonument(screen == UiScreen.ChapterFinished);
            else _monument.Hide();
            if (screen != UiScreen.Home) return;
            _audio.PlayMusic(0);
            Save();
            if (_progress.ExtrasOpen) _maker.Prepare(_progress.EndlessStep);
        }

        private void ShowMonument(bool finished)
        {
            int chapter = _ui.Chapter;
            int lit = _progress.ShardsIn(chapter);
            int fresh = finished ? lit : _shardChapter == chapter && _shardsShown >= 0 ? Mathf.Max(0, lit - _shardsShown) : 0;
            _monument.Show(chapter, lit, fresh, _ui.MonumentViewport, NextShard(chapter));
            _shardChapter = chapter;
            _shardsShown = lit;
        }

        private void OnViewports()
        {
            if (_session != null) MoveBoard(_ui.BoardViewport);
            if (_ui.Screen == UiScreen.Home || _ui.Screen == UiScreen.ChapterFinished)
            {
                int chapter = _shardChapter > 0 ? _shardChapter : _progress.CurrentChapter;
                _monument.Show(chapter, Mathf.Max(0, _shardsShown), 0, _ui.MonumentViewport, NextShard(chapter));
            }
        }

        // Glides to make room for the solved sheet. Anything else, such as a rotated phone, is followed at once.
        private void MoveBoard(Rect to)
        {
            bool glide = _ui.Screen == UiScreen.Solved && !_progress.Settings.ReducedMotion;
            _viewFrom = _view;
            _viewTo = to;
            _viewTime = glide ? 0 : 1;
            if (glide) return;
            _board.SetViewport(_view = to);
            if (_ui.Screen == UiScreen.Solved) _monument.Place(_view);
        }

        private void GlideBoard()
        {
            if (_viewTime >= 1 || _session == null) return;
            _viewTime = Mathf.Min(1, _viewTime + Time.unscaledDeltaTime / 0.4f);
            float t = 1 - Mathf.Pow(1 - _viewTime, 3);
            _view = new Rect(Vector2.Lerp(_viewFrom.position, _viewTo.position, t), Vector2.Lerp(_viewFrom.size, _viewTo.size, t));
            _board.SetViewport(_view);
            _monument.Place(_view);
        }

        private void OnUiSound(UiSound sound)
        {
            switch (sound)
            {
                case UiSound.Back: _audio.Play(Sfx.UiBack); break;
                case UiSound.Shard: _audio.Play(Sfx.ShardLit); _haptics.Medium(); break;
                case UiSound.StoryCard: _audio.Play(Sfx.StoryCard); break;
                case UiSound.ChapterDone: _audio.SetCalm(true); _audio.Play(Sfx.ChapterDone); _haptics.Success(); break;
                default: _audio.Play(Sfx.UiTap); break;
            }
        }

        private void ApplySettings()
        {
            var s = _progress.Settings;
            _audio.MusicVolume = s.Music;
            _audio.SoundVolume = s.Sound;
            _haptics.Enabled = s.Haptics;
            _board.ColorSymbols = s.ColorSymbols;
            _board.LightGuides = s.LightGuides;
            _board.ReducedMotion = s.ReducedMotion;
            _monument.ReducedMotion = s.ReducedMotion;
        }
    }
}
