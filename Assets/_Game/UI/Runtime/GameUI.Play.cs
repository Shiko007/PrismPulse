using System;
using System.Collections.Generic;
using PrismPulse.Meta;
using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    /// <summary>The play screen, the solved sheet and the end of a chapter.</summary>
    public sealed partial class GameUI
    {
        private const int FirstStar = 120;
        private const int StarPause = 200;

        private readonly List<IVisualElementScheduledItem> _solvedShow = new List<IVisualElementScheduledItem>();
        private readonly Icon[] _stars = new Icon[3];
        private VisualElement _hudInfo, _hudBottom, _legend, _message, _boardArea, _solvedArea, _finishedArea, _offer;
        private Label _lesson, _crystals, _moves, _movesWord;
        private Button _undo;
        private HelpOffer _offered;
        private bool _hasLesson;
        private PlayInfo _play;
        private SolvedInfo _solvedInfo;

        /// <summary>The offer that is on screen now, if any.</summary>
        public HelpOffer CurrentOffer => _offered;

        private void BindPlay()
        {
            _hudInfo = _app.Q("hudInfo");
            _hudBottom = _app.Q("hudBottom");
            _legend = _app.Q("legend");
            _message = _app.Q("message");
            _boardArea = _app.Q("boardArea");
            _solvedArea = _app.Q("solvedArea");
            _finishedArea = _app.Q("finishedArea");
            _offer = _app.Q("offer");
            _lesson = _app.Q<Label>("lesson");
            _crystals = _app.Q<Label>("playCrystals");
            _moves = _app.Q<Label>("playMoves");
            _movesWord = _app.Q<Label>("playMovesWord");
            for (int i = 0; i < 3; i++) _stars[i] = _app.Q<Icon>("star" + (i + 1));

            On("playBack", UiScreen.Play, LeavePuzzle, UiSound.Back);
            _undo = On("playUndo", UiScreen.Play, () => { if (_play.CanUndo) UndoPressed?.Invoke(); });
            On("playRestart", UiScreen.Play, () => RestartPressed?.Invoke());
            On("playHint", UiScreen.Play, () => { ClearOffer(); HintPressed?.Invoke(); });
            On("offerYes", UiScreen.Play, AcceptOffer);
            On("offerNo", UiScreen.Play, ClearOffer, UiSound.Back);
            Text("playUndoText", Strings.Undo);
            Text("playRestartText", Strings.Restart);
            Text("playHintText", Strings.Hint);

            On("solvedNext", UiScreen.Solved, PressNext);
            On("solvedReplay", UiScreen.Solved, () => RestartPressed?.Invoke()).text = Strings.Replay;
            On("solvedLevels", UiScreen.Solved, () => { if (_play.Mode == PlayMode.Level) LeavePuzzle(); else GoHome(); }, UiSound.Back);
            On("solvedStory", UiScreen.Solved, () => ShowStory(_solvedInfo.Play.Level.Chapter, _solvedInfo.Gain.Story));
            Text("solvedStoryRead", Strings.Read);

            On("finishedNext", UiScreen.ChapterFinished, () => { if (_progress.TryNextLevel(out _)) NextPressed?.Invoke(); else GoHome(); });
            On("finishedStories", UiScreen.ChapterFinished, ShowStories).text = Strings.Stories;
            On("finishedHome", UiScreen.ChapterFinished, GoHome, UiSound.Back).text = Strings.Home;
        }

        private void LeavePuzzle()
        {
            if (_play.Mode == PlayMode.Level) ShowLevels(_play.Level.Chapter);
            else if (_play.Mode == PlayMode.Daily) ShowDaily();
            else GoHome();
        }

        // Play

        /// <summary>Show the play screen for a new puzzle, and again after Replay.</summary>
        public void ShowPlay(PlayInfo info)
        {
            if (info.Mode == PlayMode.Level) _chapter = info.Level.Chapter;
            Text("playTitle", Strings.PlayTitle(info));
            Text("playSub", Strings.PlaySub(info));
            Text("playPar", Strings.Par(info.Par));
            _legend.Query<Recipe>().ForEach(r => r.Symbols = _progress.Settings.ColorSymbols);
            ShowLesson(null);
            ClearOffer();
            FillPlay(info);
            Show(UiScreen.Play, _chapter);
        }

        /// <summary>Refresh the counters after a move, undo or restart. Cheap when nothing changed.</summary>
        public void UpdatePlay(PlayInfo info)
        {
            if (info.Moves == _play.Moves && info.Lit == _play.Lit && info.Total == _play.Total && info.CanUndo == _play.CanUndo) return;
            FillPlay(info);
        }

        private void FillPlay(in PlayInfo info)
        {
            _play = info;
            SetText(_crystals, Strings.Crystals(info.Lit, info.Total));
            SetText(_moves, Strings.Moves(info.Moves));
            SetText(_movesWord, Strings.MovesWord(info.Moves));
            _undo.EnableInClassList("off", !info.CanUndo);
        }

        /// <summary>One line of help under the board, or null to hide it. An open offer covers it until it is answered.</summary>
        public void ShowLesson(string line)
        {
            _hasLesson = !string.IsNullOrEmpty(line);
            if (_hasLesson) SetText(_lesson, line);
            _lesson.EnableInClassList("on", _hasLesson && _offered == HelpOffer.None);
        }

        public void OfferHint() => Offer(HelpOffer.Hint, IconKind.Hint, Strings.OfferHint, Strings.ShowHint);

        /// <summary>Offer to leave the level for later, or to skip an endless puzzle.</summary>
        public void OfferLeave()
        {
            bool endless = _play.Mode == PlayMode.Endless;
            Offer(HelpOffer.LeaveForLater, IconKind.Later, endless ? Strings.OfferSkip : Strings.OfferLeave, endless ? Strings.SkipIt : Strings.LeaveIt);
        }

        /// <summary>Show what StruggleDetector.Tick returned. None does nothing.</summary>
        public void Offer(HelpOffer offer)
        {
            if (offer == HelpOffer.Hint) OfferHint();
            else if (offer == HelpOffer.LeaveForLater) OfferLeave();
        }

        private void Offer(HelpOffer offer, IconKind icon, string text, string yes)
        {
            if (Screen != UiScreen.Play) return;
            _offered = offer;
            _app.Q<Icon>("offerIcon").Kind = icon;
            Text("offerText", text);
            _app.Q<Button>("offerYes").text = yes;
            _offer.AddToClassList("on");
            _lesson.RemoveFromClassList("on");
        }

        /// <summary>Take the offer away, for example because the player just lit a crystal.</summary>
        public void ClearOffer()
        {
            if (_offered == HelpOffer.None) return;
            _offered = HelpOffer.None;
            _offer.RemoveFromClassList("on");
            _lesson.EnableInClassList("on", _hasLesson);
        }

        private void AcceptOffer()
        {
            var offer = _offered;
            ClearOffer();
            if (offer == HelpOffer.Hint) HintPressed?.Invoke();
            else if (offer == HelpOffer.LeaveForLater) LeaveForLaterPressed?.Invoke();
        }

        // Solved

        /// <summary>Show the result after PlayerProgress has recorded it. BoardViewport shrinks to stay clear of the sheet.</summary>
        public void ShowSolved(SolvedInfo info)
        {
            _solvedInfo = info;
            _play = info.Play;
            var gain = info.Gain;
            bool level = info.Play.Mode == PlayMode.Level;
            bool endless = info.Play.Mode == PlayMode.Endless;
            if (level) _chapter = info.Play.Level.Chapter;

            Text("solvedTitle", Strings.SolvedTitle(info.Stars));
            Text("solvedMoves", Strings.SolvedMoves(info.Play));

            var pips = _app.Q<Pips>("solvedShards");
            pips.EnableInClassList("gone", !level);
            int shards = _progress.ShardsIn(_chapter);
            pips.Set(gain.Shard > 0 ? gain.Shard - 1 : shards);

            string news = gain.OpenedChapter > 0 ? Strings.ChapterOpened(gain.OpenedChapter)
                : gain.Shard > 0 ? Strings.ShardLit(gain.Shard)
                : !gain.FirstSolve && gain.NewStars > 0 ? Strings.BetterStars(gain.NewStars)
                : gain.BetterMoves ? Strings.BetterMoves : null;
            Text("solvedGainText", news ?? "");
            _app.Q("solvedGainText").EnableInClassList("gone", news == null);

            bool story = level && gain.Story > 0;
            _app.Q("solvedStory").EnableInClassList("gone", !story);
            if (story) Text("solvedStoryText", Strings.StoryFound(ChapterCatalog.Story(_chapter, gain.Story).Title));

            LevelRef next = default;
            bool any = level && _progress.TryNextLevel(info.Play.Level, out next);
            Text("solvedGoal", level ? (gain.FirstSolve ? Strings.GoalLine(_progress.NextGoal(_chapter)) : Strings.ReplayDone)
                : endless ? Strings.EndlessDone(_progress.EndlessStep)
                : info.Play.Day.Date == UtcToday().Date ? Strings.DailyDone : Strings.OlderDailyDone);
            Text("solvedNextText", level ? (gain.FinishedChapter ? Strings.SeeSculpture : any ? Strings.NextLevel(next) : Strings.Home)
                : endless ? Strings.Next : Strings.MoreDailies);
            _app.Q<Button>("solvedLevels").text = level ? Strings.Levels : Strings.Home;

            Show(UiScreen.Solved, _chapter);
            PlayStars(info.Stars, gain.Shard, shards);
        }

        private void PressNext()
        {
            if (_solvedInfo.Play.Mode == PlayMode.Daily) { ShowDaily(); return; }
            if (_solvedInfo.Play.Mode == PlayMode.Level)
            {
                if (_solvedInfo.Gain.FinishedChapter) { ShowChapterFinished(_solvedInfo.Play.Level.Chapter); return; }
                if (_progress.AllSolved) { GoHome(); return; }
            }
            NextPressed?.Invoke();
        }

        private void PlayStars(int stars, int newShard, int shards)
        {
            for (int i = 0; i < 3; i++) { _stars[i].RemoveFromClassList("lit"); _stars[i].EnableInClassList("waiting", i < stars); }
            if (_progress.Settings.ReducedMotion)
            {
                for (int i = 0; i < stars; i++) LightStar(i);
                Sound?.Invoke(UiSound.Star);
                LightShard();
                return;
            }
            for (int i = 0; i < stars; i++)
            {
                int star = i;
                Later(FirstStar + StarPause * i, () => { LightStar(star); Sound?.Invoke(UiSound.Star); });
            }
            if (newShard > 0) Later(FirstStar + 150 + StarPause * stars, LightShard);

            void LightStar(int i) { _stars[i].RemoveFromClassList("waiting"); _stars[i].AddToClassList("lit"); _stars[i].MarkDirtyRepaint(); }
            void LightShard()
            {
                if (newShard == 0) return;
                _app.Q<Pips>("solvedShards").Set(shards, newShard);
                Sound?.Invoke(UiSound.Shard);
            }
            void Later(int ms, Action action) => _solvedShow.Add(_app.schedule.Execute(action).StartingIn(ms));
        }

        private void StopSolvedShow()
        {
            foreach (var item in _solvedShow) item.Pause();
            _solvedShow.Clear();
        }

        // The end of a chapter

        /// <summary>The finished sculpture. The solved sheet leads here by itself; show the sculpture when ScreenChanged says ChapterFinished.</summary>
        public void ShowChapterFinished(int chapter)
        {
            _chapter = chapter;
            Text("finishedTitle", Strings.FinishedTitle(chapter));
            Text("finishedText", ChapterCatalog.Get(chapter).Ending);
            Text("finishedStats", Strings.FinishedStats(_progress.StarsIn(chapter)));
            bool any = _progress.TryNextLevel(out var next);
            Text("finishedNextText", any ? Strings.OpenChapter(next.Chapter) : Strings.Home);
            _app.Q("finishedHome").EnableInClassList("gone", !any);
            Show(UiScreen.ChapterFinished, chapter);
            Sound?.Invoke(UiSound.ChapterDone);
        }
    }
}
