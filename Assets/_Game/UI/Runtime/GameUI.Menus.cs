using System;
using System.Globalization;
using PrismPulse.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    /// <summary>Home, chapters, level grid, stories, daily and settings.</summary>
    public sealed partial class GameUI
    {
        private const float SwipeDistance = 48f;

        private sealed class ChapterCard { public Button Root; public Pips Shards; public Label Line, Count; public Icon Lock; }
        private sealed class LevelCell { public Button Root; public Pips Stars; public Icon Mark; }
        private sealed class StoryTile { public Button Root; public Label Text; public Icon Lock; public VisualElement Dot; }
        private sealed class DayRow { public Button Root; public Label Name, Date; public Pips Stars; public Icon Play; }

        private readonly ChapterCard[] _chapterCards = new ChapterCard[PlayerProgress.ChapterCount];
        private readonly LevelCell[] _cells = new LevelCell[PlayerProgress.LevelsPerChapter];
        private readonly StoryTile[] _storyTiles = new StoryTile[PlayerProgress.ChapterCount * PlayerProgress.StoriesPerChapter];
        private readonly DayRow[] _days = new DayRow[PlayerProgress.DailyWindow];

        private VisualElement _homeArea, _levelsBody, _levelsGrid, _levelsLocked, _levelsProgress, _card, _cardPanel;
        private Label _levelsNote;
        private Vector2 _swipeFrom;
        private bool _swiping, _swiped, _turningPage;
        private bool _cardOpen;
        private UiScreen _settingsFrom;
        private DateTime _today;
        private int _dayPicked;

        private void BindMenus()
        {
            // Home
            _homeArea = _app.Q("homeArea");
            On("homePlay", UiScreen.Home, () => PlayPressed?.Invoke());
            On("homeChapters", UiScreen.Home, ShowChapters);
            On("homeDaily", UiScreen.Home, () => { if (_progress.ExtrasOpen) ShowDaily(); else Text("homeGoal", Strings.ExtrasClosed); });
            On("homeEndless", UiScreen.Home, () => { if (_progress.ExtrasOpen) EndlessChosen?.Invoke(); else Text("homeGoal", Strings.ExtrasClosed); });
            On("homeStories", UiScreen.Home, ShowStories);
            On("homeSettings", UiScreen.Home, ShowSettings);
            Text("homeTitle", Strings.Title);
            Text("homeChaptersText", Strings.Chapters);
            Text("homeDailyText", Strings.Daily);
            Text("homeEndlessText", Strings.Endless);

            // Chapters
            On("chaptersBack", UiScreen.Chapters, GoHome, UiSound.Back);
            Text("chaptersTitle", Strings.Chapters);
            var list = Box("chapter-list");
            var scroll = _app.Q<ScrollView>("chaptersList");
            scroll.Clear();
            scroll.Add(list);
            for (int i = 0; i < _chapterCards.Length; i++) list.Add((_chapterCards[i] = MakeChapterCard(i + 1)).Root);

            // Levels
            On("levelsBack", UiScreen.Levels, ShowChapters, UiSound.Back);
            On("levelsSettings", UiScreen.Levels, ShowSettings);
            On("levelsPrevious", UiScreen.Levels, () => TurnPage(-1));
            On("levelsNext", UiScreen.Levels, () => TurnPage(1));
            On("levelsGoTo", UiScreen.Levels, () => ShowLevels(LastOpenUpTo(_chapter)));
            _levelsBody = _app.Q("levelsBody");
            _levelsGrid = _app.Q("levelsGrid");
            _levelsLocked = _app.Q("levelsLocked");
            _levelsProgress = _app.Q("levelsProgress");
            _levelsNote = _app.Q<Label>("levelsNote");
            _levelsGrid.Clear();
            for (int i = 0; i < _cells.Length; i++) _levelsGrid.Add((_cells[i] = MakeCell(i + 1)).Root);
            var levels = _screens[UiScreen.Levels];
            levels.RegisterCallback<PointerDownEvent>(e => { _swipeFrom = e.position; _swiping = true; _swiped = false; }, TrickleDown.TrickleDown);
            levels.RegisterCallback<PointerMoveEvent>(OnSwipe, TrickleDown.TrickleDown);
            levels.RegisterCallback<PointerUpEvent>(_ => _swiping = false, TrickleDown.TrickleDown);
            levels.RegisterCallback<PointerCancelEvent>(_ => _swiping = false, TrickleDown.TrickleDown);

            // Stories
            On("storiesBack", UiScreen.Stories, GoHome, UiSound.Back);
            Text("storiesTitle", Strings.Stories);
            scroll = _app.Q<ScrollView>("storiesList");
            scroll.Clear();
            for (int c = 1; c <= PlayerProgress.ChapterCount; c++) scroll.Add(MakeStoryChapter(c));
            _card = _app.Q("card");
            _cardPanel = _app.Q("cardPanel");
            var close = _app.Q<Button>("cardClose");
            close.text = Strings.Close;
            close.focusable = false;
            close.clicked += () => { if (!_cardOpen) return; Sound?.Invoke(UiSound.Back); CloseCard(); };
            // A touch beside the card closes it too.
            _card.RegisterCallback<ClickEvent>(e => { if (_cardOpen && !_cardPanel.worldBound.Contains(e.position)) CloseCard(); });

            // Daily
            On("dailyBack", UiScreen.Daily, GoHome, UiSound.Back);
            Text("dailyTitle", Strings.Daily);
            Text("dailyNote", Strings.DailyNote);
            var days = _app.Q("dailyList");
            days.Clear();
            for (int i = 0; i < _days.Length; i++) days.Add((_days[i] = MakeDay(i)).Root);

            // Settings
            On("settingsBack", UiScreen.Settings, LeaveSettings, UiSound.Back);
            Text("settingsTitle", Strings.Settings);
            On("tutorial", UiScreen.Settings, () => TutorialPressed?.Invoke());
            Text("tutorialText", Strings.Tutorial);
            Text("tutorialNote", Strings.TutorialNote);
            Text("musicText", Strings.Music);
            Text("soundText", Strings.Sound);
            Text("hapticsText", Strings.Haptics);
            Text("hapticsNote", Strings.HapticsNote);
            Text("guidesText", Strings.Guides);
            Text("guidesNote", Strings.GuidesNote);
            Text("symbolsText", Strings.Symbols);
            Text("symbolsNote", Strings.SymbolsNote);
            Text("motionText", Strings.Motion);
            Text("motionNote", Strings.MotionNote);
            Text("credits", Strings.Credits);
            _app.Q<Slider>("music").RegisterValueChangedCallback(e => { _progress.Settings.Music = e.newValue; SettingsChanged?.Invoke(); });
            _app.Q<Slider>("sound").RegisterValueChangedCallback(e => { _progress.Settings.Sound = e.newValue; SettingsChanged?.Invoke(); });
            Switch("haptics", s => s.Haptics = !s.Haptics);
            Switch("guides", s => s.LightGuides = !s.LightGuides);
            Switch("symbols", s => s.ColorSymbols = !s.ColorSymbols);
            Switch("motion", s => s.ReducedMotion = !s.ReducedMotion);
        }

        // Home

        public void ShowHome()
        {
            _today = UtcToday().Date;
            bool any = _progress.TryNextLevel(out var next);
            _chapter = any ? next.Chapter : _progress.CurrentChapter;
            Text("homePlayText", Strings.Continue(_progress, any, next));
            Text("homePlaySub", any ? ChapterCatalog.Get(next.Chapter).Name : Strings.EndlessSub(_progress));
            Text("homeGoal", Strings.GoalLine(_progress.NextGoal(_chapter)));
            _app.Q<Pips>("homeShards").Set(_progress.ShardsIn(_chapter));
            Text("homeChaptersSub", Strings.ChaptersSub(_progress));
            Text("homeDailySub", Strings.DailySub(_progress, _today));
            Text("homeEndlessSub", Strings.EndlessSub(_progress));
            _app.Q("homeDaily").EnableInClassList("closed", !_progress.ExtrasOpen);
            _app.Q("homeEndless").EnableInClassList("closed", !_progress.ExtrasOpen);
            _app.Q("homeStoriesDot").EnableInClassList("gone", _progress.UnreadStories == 0);
            Show(UiScreen.Home, _chapter);
        }

        // Chapters

        private ChapterCard MakeChapterCard(int chapter)
        {
            var info = ChapterCatalog.Get(chapter);
            var card = new ChapterCard { Root = MakeButton("chapter-card", UiScreen.Chapters, () => ShowLevels(chapter)) };
            card.Root.AddToClassList(AccentClass(chapter));
            var motif = new Motif { Chapter = chapter };
            motif.AddToClassList("accent");
            card.Root.Add(motif);
            var names = Box("chapter-names");
            names.Add(MakeLabel("chapter-name", info.Name));
            names.Add(card.Line = MakeLabel("chapter-line", info.Line));
            card.Shards = new Pips { Count = PlayerProgress.ShardsPerChapter, Shape = PipShape.Shard };
            card.Shards.AddToClassList("chapter-pips");
            card.Shards.AddToClassList("accent");
            names.Add(card.Shards);
            card.Root.Add(names);
            card.Root.Add(card.Count = MakeLabel("chapter-count", ""));
            card.Root.Add(card.Lock = new Icon(IconKind.Lock, "chapter-lock"));
            return card;
        }

        public void ShowChapters()
        {
            for (int c = 1; c <= _chapterCards.Length; c++)
            {
                var card = _chapterCards[c - 1];
                bool open = _progress.IsChapterOpen(c);
                card.Root.EnableInClassList("closed", !open);
                card.Root.EnableInClassList("current", c == _progress.CurrentChapter);
                card.Lock.EnableInClassList("gone", open);
                card.Count.EnableInClassList("gone", !open);
                card.Shards.EnableInClassList("gone", !open);
                card.Shards.Set(_progress.ShardsIn(c));
                card.Count.text = Strings.SolvedOf(_progress.SolvedIn(c));
                // Only the next closed chapter says what is missing. Later ones depend on that one anyway.
                card.Line.text = open || !_progress.IsChapterOpen(c - 1) ? ChapterCatalog.Get(c).Line : Strings.ChapterLocked(c, _progress.SolvedIn(c - 1));
            }
            Show(UiScreen.Chapters, _progress.CurrentChapter);
        }

        // Levels

        private LevelCell MakeCell(int number)
        {
            var cell = new LevelCell { Root = MakeButton("cell", UiScreen.Levels, () => PickLevel(number), silent: true) };
            var face = Box("cell-face");
            face.Add(MakeLabel("cell-number", number.ToString(CultureInfo.InvariantCulture)));
            cell.Stars = new Pips { Count = 3, Shape = PipShape.Star };
            cell.Stars.AddToClassList("cell-stars");
            face.Add(cell.Stars);
            face.Add(cell.Mark = new Icon(IconKind.Later, "cell-icon"));
            cell.Root.Add(face);
            return cell;
        }

        public void ShowLevels(int chapter)
        {
            _chapter = Mathf.Clamp(chapter, 1, PlayerProgress.ChapterCount);
            FillLevels();
            Show(UiScreen.Levels, _chapter);
        }

        private void FillLevels()
        {
            var info = ChapterCatalog.Get(_chapter);
            bool open = _progress.IsChapterOpen(_chapter);
            Text("levelsNumber", Strings.ChapterNumber(_chapter));
            Text("levelsName", info.Name);
            Text("levelsLine", info.Line);
            _app.Q("levelsPrevious").EnableInClassList("unseen", _chapter == 1);
            _app.Q("levelsNext").EnableInClassList("unseen", _chapter == PlayerProgress.ChapterCount);
            _levelsProgress.EnableInClassList("gone", !open);
            _levelsGrid.EnableInClassList("gone", !open);
            _levelsNote.EnableInClassList("gone", !open);
            _levelsLocked.EnableInClassList("gone", open);
            if (!open)
            {
                int before = _progress.SolvedIn(_chapter - 1);
                _app.Q<Motif>("levelsMotif").Chapter = _chapter;
                Text("levelsLockedText", Strings.ChapterLockedLong(_chapter));
                Text("levelsLockedCount", Strings.ChapterLockedCount(before));
                _app.Q("levelsLockedBar").style.width = Length.Percent(100f * before / PlayerProgress.SolvedToOpenNext);
                _app.Q<Button>("levelsGoTo").text = Strings.GoTo(LastOpenUpTo(_chapter));
                return;
            }

            _app.Q<Pips>("levelsShards").Set(_progress.ShardsIn(_chapter));
            Text("levelsShardsText", Strings.ShardsLine(_progress.ShardsIn(_chapter)));
            _app.Q<Pips>("levelsStories").Set(_progress.StoriesIn(_chapter));
            Text("levelsStoriesText", Strings.StoriesLine(_progress.StoriesIn(_chapter)));
            Text("levelsGoal", Strings.GoalLine(_progress.NextGoal(_chapter)));
            Text("levelsStars", Strings.StarsLine(_progress.StarsIn(_chapter)));
            bool later = false, closed = false;
            for (int n = 1; n <= _cells.Length; n++)
            {
                var cell = _cells[n - 1];
                var level = new LevelRef(_chapter, n);
                var status = _progress.Status(level);
                later |= status == LevelStatus.LeftForLater;
                closed |= status == LevelStatus.Locked;
                cell.Root.EnableInClassList("solved", status == LevelStatus.Solved);
                cell.Root.EnableInClassList("open", status == LevelStatus.Open);
                cell.Root.EnableInClassList("later", status == LevelStatus.LeftForLater);
                cell.Root.EnableInClassList("locked", status == LevelStatus.Locked);
                cell.Stars.EnableInClassList("gone", status != LevelStatus.Solved);
                cell.Stars.Set(_progress.Record(level).Stars);
                cell.Mark.EnableInClassList("gone", status != LevelStatus.LeftForLater);
            }
            SetText(_levelsNote, _progress.SolvedIn(_chapter) == _cells.Length ? Strings.FinishedNote
                : later ? Strings.LevelsLaterNote : closed ? Strings.LevelsNote : Strings.LevelsAllOpenNote);
        }

        private int LastOpenUpTo(int chapter)
        {
            while (chapter > 1 && !_progress.IsChapterOpen(chapter)) chapter--;
            return chapter;
        }

        private void PickLevel(int number)
        {
            if (_swiped || _turningPage) return;
            var level = new LevelRef(_chapter, number);
            Sound?.Invoke(UiSound.Tap);
            if (_progress.CanPlay(level)) { LevelChosen?.Invoke(level); return; }
            for (int n = 1; n <= PlayerProgress.LevelsPerChapter; n++)
            {
                var first = new LevelRef(_chapter, n);
                if (_progress.Status(first) != LevelStatus.Open) continue;
                SetText(_levelsNote, Strings.LevelLocked(first));
                return;
            }
        }

        private void OnSwipe(PointerMoveEvent e)
        {
            if (!_swiping || _cardOpen) return;
            Vector2 moved = (Vector2)e.position - _swipeFrom;
            if (Mathf.Abs(moved.x) < SwipeDistance || Mathf.Abs(moved.x) < Mathf.Abs(moved.y) * 1.5f) return;
            _swiping = false;
            _swiped = true;
            TurnPage(moved.x < 0f ? 1 : -1);
        }

        private void TurnPage(int by)
        {
            int target = _chapter + by;
            if (_turningPage || target < 1 || target > PlayerProgress.ChapterCount) return;
            if (_progress.Settings.ReducedMotion) { ShowLevels(target); return; }
            _turningPage = true;
            string leave = by > 0 ? "to-left" : "to-right", enter = by > 0 ? "to-right" : "to-left";
            _levelsBody.AddToClassList("moving");
            _levelsBody.AddToClassList(leave);
            _levelsBody.schedule.Execute(() =>
            {
                _turningPage = false;
                _levelsBody.RemoveFromClassList(leave);
                _levelsBody.AddToClassList(enter);
                if (Screen == UiScreen.Levels) ShowLevels(target);
                _levelsBody.schedule.Execute(() => { _levelsBody.RemoveFromClassList(enter); _levelsBody.RemoveFromClassList("moving"); }).StartingIn(30);
            }).StartingIn(140);
        }

        // Stories

        private VisualElement MakeStoryChapter(int chapter)
        {
            var box = Box("story-chapter");
            box.AddToClassList(AccentClass(chapter));
            box.Add(MakeLabel("story-heading", ChapterCatalog.Get(chapter).Name));
            var tiles = Box("story-tiles");
            for (int s = 1; s <= PlayerProgress.StoriesPerChapter; s++)
            {
                int story = s;
                var tile = new StoryTile { Root = MakeButton("story-tile", UiScreen.Stories, () => { if (_progress.IsStoryRevealed(chapter, story)) ShowStory(chapter, story); }, silent: true) };
                tile.Root.Add(tile.Lock = new Icon(IconKind.Lock, "story-lock"));
                tile.Root.Add(tile.Text = MakeLabel("story-tile-text", ""));
                tile.Root.Add(tile.Dot = Box("dot"));
                var slot = Box("story-slot");
                slot.Add(tile.Root);
                tiles.Add(slot);
                _storyTiles[(chapter - 1) * PlayerProgress.StoriesPerChapter + s - 1] = tile;
            }
            box.Add(tiles);
            return box;
        }

        public void ShowStories()
        {
            FillStories();
            Show(UiScreen.Stories, _chapter);
        }

        private void FillStories()
        {
            Text("storiesCount", Strings.StoriesFound(_progress.StoriesTotal));
            for (int i = 0; i < _storyTiles.Length; i++)
            {
                int chapter = i / PlayerProgress.StoriesPerChapter + 1, story = i % PlayerProgress.StoriesPerChapter + 1;
                bool found = _progress.IsStoryRevealed(chapter, story);
                var tile = _storyTiles[i];
                tile.Root.EnableInClassList("found", found);
                tile.Root.EnableInClassList("closed", !found);
                tile.Lock.EnableInClassList("gone", found);
                tile.Dot.EnableInClassList("gone", !found || _progress.HasSeen(PlayerProgress.StoryKey(chapter, story)));
                tile.Text.text = found ? ChapterCatalog.Story(chapter, story).Title : Strings.StoryAt(story);
            }
        }

        /// <summary>Open a light story as a card above the current screen.</summary>
        public void ShowStory(int chapter, int story)
        {
            var text = ChapterCatalog.Story(chapter, story);
            _app.Q<Motif>("cardMotif").Chapter = chapter;
            Text("cardNumber", Strings.StoryNumber(chapter, story));
            Text("cardTitle", text.Title);
            Text("cardText", text.Text);
            for (int c = 1; c <= PlayerProgress.ChapterCount; c++) _card.EnableInClassList(AccentClass(c), c == chapter);
            Redraw(_card);
            _card.AddToClassList("on");
            _cardOpen = true;
            Sound?.Invoke(UiSound.StoryCard);
            if (_progress.MarkSeen(PlayerProgress.StoryKey(chapter, story))) SaveRequested?.Invoke();
            if (Screen == UiScreen.Stories) FillStories();
        }

        private void CloseCard()
        {
            if (!_cardOpen) return;
            _cardOpen = false;
            _card.RemoveFromClassList("on");
        }

        // Daily

        private DayRow MakeDay(int age)
        {
            var row = new DayRow { Root = MakeButton("day", UiScreen.Daily, () => PickDay(age)) };
            if (age == 0) row.Root.AddToClassList("today");
            var names = Box("day-names");
            names.Add(row.Name = MakeLabel("day-name", ""));
            names.Add(row.Date = MakeLabel("day-date", ""));
            row.Root.Add(names);
            row.Stars = new Pips { Count = 3, Shape = PipShape.Star };
            row.Stars.AddToClassList("day-stars");
            row.Root.Add(row.Stars);
            row.Root.Add(row.Play = new Icon(IconKind.Play, "day-play"));
            return row;
        }

        private void PickDay(int age)
        {
            _days[_dayPicked].Date.text = Strings.Date(_today.AddDays(-_dayPicked));
            _dayPicked = age;
            DailyChosen?.Invoke(_today.AddDays(-age));
        }

        public void ShowDaily()
        {
            _today = UtcToday().Date;
            for (int i = 0; i < _days.Length; i++)
            {
                var day = _today.AddDays(-i);
                var record = _progress.Daily(day);
                _days[i].Name.text = Strings.Weekday(day, _today);
                _days[i].Date.text = Strings.Date(day);
                _days[i].Stars.Set(record.Stars);
                _days[i].Stars.EnableInClassList("gone", !record.Solved);
                _days[i].Play.EnableInClassList("gone", record.Solved);
            }
            Show(UiScreen.Daily, _chapter);
        }

        // Settings

        public void ShowSettings()
        {
            if (Screen != UiScreen.Settings) _settingsFrom = Screen;
            _app.Q<Slider>("music").SetValueWithoutNotify(_progress.Settings.Music);
            _app.Q<Slider>("sound").SetValueWithoutNotify(_progress.Settings.Sound);
            FillSwitches();
            Show(UiScreen.Settings, _chapter);
        }

        private void LeaveSettings()
        {
            if (_settingsFrom == UiScreen.Levels) ShowLevels(_chapter); else GoHome();
        }

        private void Switch(string elementName, Action<PlayerSettings> flip) => On(elementName, UiScreen.Settings, () =>
        {
            flip(_progress.Settings);
            FillSwitches();
            SettingsChanged?.Invoke();
        });

        private void FillSwitches()
        {
            var s = _progress.Settings;
            _app.Q("haptics").EnableInClassList("yes", s.Haptics);
            _app.Q("guides").EnableInClassList("yes", s.LightGuides);
            _app.Q("symbols").EnableInClassList("yes", s.ColorSymbols);
            _app.Q("motion").EnableInClassList("yes", s.ReducedMotion);
            _app.EnableInClassList("still", s.ReducedMotion);
        }

        // Small builders

        private Button MakeButton(string className, UiScreen owner, Action action, bool silent = false)
        {
            var button = new Button { focusable = false };
            button.AddToClassList(className);
            button.clicked += () =>
            {
                if (Screen != owner || _cardOpen) return;
                if (!silent) Sound?.Invoke(UiSound.Tap);
                action();
            };
            return button;
        }

        private static VisualElement Box(string className)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(className);
            return box;
        }

        private static Label MakeLabel(string className, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }
    }
}
