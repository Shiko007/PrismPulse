using System;
using System.Collections.Generic;
using System.Globalization;

namespace PrismPulse.Meta
{
    public enum LevelStatus : byte { Locked, Open, LeftForLater, Solved }

    /// <summary>Best result of one puzzle. Stars is 0 while it is unsolved.</summary>
    public readonly struct LevelRecord
    {
        public readonly int Stars;
        public readonly int BestMoves;
        public LevelRecord(int stars, int bestMoves) { Stars = stars; BestMoves = bestMoves; }
        public bool Solved => Stars > 0;
    }

    public enum GoalKind : byte
    {
        /// <summary>The next shard of the chapter's sculpture.</summary>
        Shard,
        /// <summary>A shard and a light story arrive together.</summary>
        Story,
        /// <summary>The next chapter opens (a shard and a story arrive too).</summary>
        NextChapter,
        /// <summary>The last shard: the sculpture is finished.</summary>
        Sculpture,
        /// <summary>Nothing left in this chapter.</summary>
        Done
    }

    /// <summary>The one next thing to look forward to in a chapter.</summary>
    public readonly struct Goal
    {
        public readonly GoalKind Kind;
        public readonly int Chapter;
        /// <summary>How many more levels it takes. 0 only for Done.</summary>
        public readonly int Remaining;
        public Goal(GoalKind kind, int chapter, int remaining) { Kind = kind; Chapter = chapter; Remaining = remaining; }
    }

    /// <summary>What one solve gave the player. All fields are 0 or false when nothing changed.</summary>
    public struct SolveGain
    {
        public bool FirstSolve;
        /// <summary>Stars above the previous best.</summary>
        public int NewStars;
        /// <summary>Fewer moves than the previous best (never set on the first solve).</summary>
        public bool BetterMoves;
        /// <summary>1-based number of the shard that just lit, or 0.</summary>
        public int Shard;
        /// <summary>1-based number of the light story that was just revealed, or 0.</summary>
        public int Story;
        /// <summary>The chapter that just opened, or 0.</summary>
        public int OpenedChapter;
        /// <summary>All 36 levels of the chapter are now solved.</summary>
        public bool FinishedChapter;
    }

    /// <summary>Everything the game remembers about the player, and the rules for what is open. No engine, no clock, no files.</summary>
    public sealed class PlayerProgress
    {
        public const int ChapterCount = 10;
        public const int LevelsPerChapter = 36;
        public const int OpenAtOnce = 3;
        public const int SolvedToOpenNext = 24;
        public const int LevelsPerShard = 3;
        public const int LevelsPerStory = 6;
        public const int ShardsPerChapter = LevelsPerChapter / LevelsPerShard;
        public const int StoriesPerChapter = LevelsPerChapter / LevelsPerStory;
        /// <summary>Daily and endless open after the four tutorial levels.</summary>
        public const int SolvedToOpenExtras = 4;
        /// <summary>Today and the six days before it can be played.</summary>
        public const int DailyWindow = 7;

        private readonly LevelRecord[] _levels = new LevelRecord[ChapterCount * LevelsPerChapter];
        private readonly bool[] _later = new bool[ChapterCount * LevelsPerChapter];
        private readonly int[] _solved = new int[ChapterCount];
        private readonly SortedDictionary<int, LevelRecord> _dailies = new SortedDictionary<int, LevelRecord>();
        private readonly SortedSet<string> _seen = new SortedSet<string>(StringComparer.Ordinal);

        public PlayerSettings Settings { get; } = new PlayerSettings();

        /// <summary>The chapter the player was last in. Continue and Home use it.</summary>
        public int CurrentChapter { get; private set; } = 1;

        /// <summary>The endless puzzle the player is on, starting at 1.</summary>
        public int EndlessStep { get; private set; } = 1;

        public int TotalSolved { get; private set; }
        public int TotalStars { get; private set; }

        /// <summary>True until the first level is solved. The App then skips Home and starts 1-1.</summary>
        public bool IsNewPlayer => TotalSolved == 0;
        public bool ExtrasOpen => TotalSolved >= SolvedToOpenExtras;
        public bool AllSolved => TotalSolved == ChapterCount * LevelsPerChapter;

        // Levels

        private static int Slot(LevelRef level)
        {
            if (!level.IsValid) throw new ArgumentOutOfRangeException(nameof(level), level.Label);
            return (level.Chapter - 1) * LevelsPerChapter + level.Number - 1;
        }

        public LevelRecord Record(LevelRef level) => _levels[Slot(level)];
        public bool IsSolved(LevelRef level) => _levels[Slot(level)].Solved;
        public bool IsLeftForLater(LevelRef level) => _later[Slot(level)];

        public LevelStatus Status(LevelRef level)
        {
            int slot = Slot(level);
            if (_levels[slot].Solved) return LevelStatus.Solved;
            if (!IsChapterOpen(level.Chapter)) return LevelStatus.Locked;
            if (_later[slot]) return LevelStatus.LeftForLater;
            // The first three unsolved levels are open. Levels left for later don't use up a place.
            int before = 0;
            for (int i = slot - level.Number + 1; i < slot; i++)
                if (!_levels[i].Solved && !_later[i] && ++before >= OpenAtOnce) return LevelStatus.Locked;
            return LevelStatus.Open;
        }

        public bool CanPlay(LevelRef level) => level.IsValid && Status(level) != LevelStatus.Locked;

        /// <summary>Remember where the player is, so Continue leads back here.</summary>
        public void Visit(LevelRef level) { Slot(level); CurrentChapter = level.Chapter; }

        /// <summary>Store a finished level and report what it gave. A worse result never replaces a better one.</summary>
        public SolveGain RecordSolve(LevelRef level, int moves, int stars)
        {
            int slot = Slot(level);
            stars = Math.Max(1, Math.Min(3, stars));
            moves = Math.Max(0, moves);
            var old = _levels[slot];
            var gain = new SolveGain { NewStars = Math.Max(0, stars - old.Stars) };
            CurrentChapter = level.Chapter;
            _later[slot] = false;
            if (old.Solved)
            {
                gain.BetterMoves = moves < old.BestMoves;
                Put(slot, new LevelRecord(Math.Max(stars, old.Stars), Math.Min(moves, old.BestMoves)));
                return gain;
            }

            bool nextWasOpen = level.Chapter < ChapterCount && IsChapterOpen(level.Chapter + 1);
            Put(slot, new LevelRecord(stars, moves));
            int solved = SolvedIn(level.Chapter);
            gain.FirstSolve = true;
            if (solved % LevelsPerShard == 0) gain.Shard = solved / LevelsPerShard;
            if (solved % LevelsPerStory == 0) gain.Story = solved / LevelsPerStory;
            if (level.Chapter < ChapterCount && !nextWasOpen && IsChapterOpen(level.Chapter + 1)) gain.OpenedChapter = level.Chapter + 1;
            gain.FinishedChapter = solved == LevelsPerChapter;
            return gain;
        }

        private void Put(int slot, LevelRecord record)
        {
            var old = _levels[slot];
            if (!old.Solved && record.Solved) { TotalSolved++; _solved[slot / LevelsPerChapter]++; }
            TotalStars += record.Stars - old.Stars;
            _levels[slot] = record;
        }

        /// <summary>Set an unsolved level aside so that another one opens. It stays playable. Returns false if it is solved or closed.</summary>
        public bool LeaveForLater(LevelRef level)
        {
            var status = Status(level);
            if (status == LevelStatus.Solved || status == LevelStatus.Locked) return false;
            _later[Slot(level)] = true;
            return true;
        }

        // Chapters

        private static void CheckChapter(int chapter)
        {
            if (chapter < 1 || chapter > ChapterCount) throw new ArgumentOutOfRangeException(nameof(chapter));
        }

        public int SolvedIn(int chapter) { CheckChapter(chapter); return _solved[chapter - 1]; }
        public int ShardsIn(int chapter) => SolvedIn(chapter) / LevelsPerShard;
        public int StoriesIn(int chapter) => SolvedIn(chapter) / LevelsPerStory;
        public bool IsStoryRevealed(int chapter, int story) => story >= 1 && story <= StoriesIn(chapter);

        public int StoriesTotal
        {
            get { int n = 0; for (int c = 1; c <= ChapterCount; c++) n += StoriesIn(c); return n; }
        }

        public int StarsIn(int chapter)
        {
            CheckChapter(chapter);
            int stars = 0;
            for (int i = 0, slot = (chapter - 1) * LevelsPerChapter; i < LevelsPerChapter; i++) stars += _levels[slot + i].Stars;
            return stars;
        }

        /// <summary>Chapter 1 is always open. Others open at 24 solved levels in the one before. Solved levels of a closed chapter (moved there from an old save) don't open it, or its new pieces would come without their lessons.</summary>
        public bool IsChapterOpen(int chapter)
        {
            CheckChapter(chapter);
            for (int c = 1; c < chapter; c++) if (_solved[c - 1] < SolvedToOpenNext) return false;
            return true;
        }

        public Goal NextGoal(int chapter)
        {
            int solved = SolvedIn(chapter);
            if (solved >= LevelsPerChapter) return new Goal(GoalKind.Done, chapter, 0);
            int remaining = LevelsPerShard - solved % LevelsPerShard;
            int then = solved + remaining;
            var kind = then == LevelsPerChapter ? GoalKind.Sculpture
                : then == SolvedToOpenNext && chapter < ChapterCount && !IsChapterOpen(chapter + 1) ? GoalKind.NextChapter
                : then % LevelsPerStory == 0 ? GoalKind.Story
                : GoalKind.Shard;
            return new Goal(kind, chapter, remaining);
        }

        // What to play next

        /// <summary>The level behind Continue. False only when every level is solved.</summary>
        public bool TryNextLevel(out LevelRef next) => TryNextLevel(new LevelRef(CurrentChapter, 0), out next);

        /// <summary>
        /// The best level to play after another one: later in the same chapter, then anything open in it, then the
        /// following open chapters, then earlier ones, and only then levels the player left for later.
        /// </summary>
        public bool TryNextLevel(LevelRef after, out LevelRef next)
        {
            if (Find(after.Chapter, after.Number + 1, LevelStatus.Open, default, out next)) return true;
            if (Find(after.Chapter, 1, LevelStatus.Open, after, out next)) return true;
            for (int pass = 0; pass < 2; pass++)
            {
                var wanted = pass == 0 ? LevelStatus.Open : LevelStatus.LeftForLater;
                for (int i = 0; i < ChapterCount; i++)
                    if (Find((after.Chapter - 1 + i) % ChapterCount + 1, 1, wanted, after, out next)) return true;
            }
            // Only the level itself is left.
            next = after;
            return after.IsValid && !IsSolved(after);
        }

        private bool Find(int chapter, int from, LevelStatus wanted, LevelRef except, out LevelRef found)
        {
            for (int n = from; n <= LevelsPerChapter; n++)
            {
                found = new LevelRef(chapter, n);
                if (found != except && Status(found) == wanted) return true;
            }
            found = default;
            return false;
        }

        // Daily and endless

        private static int DayKey(DateTime day) => day.Year * 10000 + day.Month * 100 + day.Day;

        public LevelRecord Daily(DateTime utcDay) => _dailies.TryGetValue(DayKey(utcDay), out var r) ? r : default;
        public bool IsDailySolved(DateTime utcDay) => _dailies.ContainsKey(DayKey(utcDay));
        public int DailiesSolved => _dailies.Count;

        /// <summary>Today and the six days before it.</summary>
        public static bool IsDailyPlayable(DateTime utcDay, DateTime utcToday)
        {
            int age = (utcToday.Date - utcDay.Date).Days;
            return age >= 0 && age < DailyWindow;
        }

        public SolveGain RecordDaily(DateTime utcDay, int moves, int stars)
        {
            stars = Math.Max(1, Math.Min(3, stars));
            var old = Daily(utcDay);
            _dailies[DayKey(utcDay)] = new LevelRecord(Math.Max(stars, old.Stars), old.Solved ? Math.Min(moves, old.BestMoves) : moves);
            return new SolveGain { FirstSolve = !old.Solved, NewStars = Math.Max(0, stars - old.Stars), BetterMoves = old.Solved && moves < old.BestMoves };
        }

        /// <summary>Finish an endless step. Only the current step moves the player on.</summary>
        public void RecordEndless(int step) { if (step == EndlessStep) EndlessStep++; }

        /// <summary>Pass over an endless puzzle the player doesn't enjoy. Free, like everything else.</summary>
        public void SkipEndless() => EndlessStep++;

        // Things shown once

        /// <summary>Marks a lesson or card as seen. True the first time.</summary>
        public bool MarkSeen(string key) => !string.IsNullOrEmpty(key) && _seen.Add(key);
        public bool HasSeen(string key) => key != null && _seen.Contains(key);
        public static string StoryKey(int chapter, int story) => "story:" + chapter.ToString(CultureInfo.InvariantCulture) + "-" + story.ToString(CultureInfo.InvariantCulture);

        /// <summary>Stories that are revealed but were never opened.</summary>
        public int UnreadStories
        {
            get
            {
                int unread = 0;
                for (int c = 1; c <= ChapterCount; c++)
                    for (int s = StoriesIn(c); s >= 1; s--)
                        if (!HasSeen(StoryKey(c, s))) unread++;
                return unread;
            }
        }

        // Saving

        public const int FormatVersion = 2;

        internal Dictionary<string, object> ToData()
        {
            var levels = new Dictionary<string, object>();
            for (int i = 0; i < _levels.Length; i++)
                if (_levels[i].Solved || _later[i])
                    levels[new LevelRef(i / LevelsPerChapter + 1, i % LevelsPerChapter + 1).Id] =
                        new List<object> { (double)_levels[i].Stars, (double)_levels[i].BestMoves, _later[i] ? 1d : 0d };
            var dailies = new Dictionary<string, object>();
            foreach (var day in _dailies)
                dailies[day.Key.ToString(CultureInfo.InvariantCulture)] = new List<object> { (double)day.Value.Stars, (double)day.Value.BestMoves };
            var seen = new List<object>();
            foreach (string key in _seen) seen.Add(key);
            return new Dictionary<string, object>
            {
                ["version"] = (double)FormatVersion,
                ["chapter"] = (double)CurrentChapter,
                ["endless"] = (double)EndlessStep,
                ["levels"] = levels,
                ["dailies"] = dailies,
                ["seen"] = seen,
                ["settings"] = new Dictionary<string, object>
                {
                    ["music"] = (double)Settings.Music,
                    ["sound"] = (double)Settings.Sound,
                    ["haptics"] = Settings.Haptics,
                    ["symbols"] = Settings.ColorSymbols,
                    ["guides"] = Settings.LightGuides,
                    ["reducedMotion"] = Settings.ReducedMotion
                }
            };
        }

        /// <summary>Reads what it understands and skips single damaged entries, so one bad value never costs a whole save.</summary>
        internal static PlayerProgress FromData(Dictionary<string, object> data)
        {
            var p = new PlayerProgress();
            // Version 1 had one idea per chapter. The levels are the same, but most of them stand elsewhere now.
            bool moved = Json.Int(data, "version", 1) < 2;
            if (Json.Get(data, "levels") is Dictionary<string, object> levels)
                foreach (var pair in levels)
                {
                    if (!LevelRef.TryParse(pair.Key, out var level) || !(pair.Value is List<object> v)) continue;
                    int stars = Json.Int(v, 0), moves = Json.Int(v, 1);
                    int slot = moved ? LevelMoves.FromVersion1[Slot(level)] : Slot(level);
                    if (stars >= 1 && stars <= 3 && moves >= 0) p.Put(slot, new LevelRecord(stars, moves));
                    else p._later[slot] = Json.Int(v, 2) == 1;
                }
            if (Json.Get(data, "dailies") is Dictionary<string, object> dailies)
                foreach (var pair in dailies)
                {
                    if (!DateTime.TryParseExact(pair.Key, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) continue;
                    if (!(pair.Value is List<object> v)) continue;
                    int stars = Json.Int(v, 0);
                    if (stars >= 1 && stars <= 3) p._dailies[DayKey(day)] = new LevelRecord(stars, Math.Max(0, Json.Int(v, 1)));
                }
            if (Json.Get(data, "seen") is List<object> seen)
                foreach (object key in seen) p.MarkSeen(key as string);
            p.CurrentChapter = Math.Max(1, Math.Min(ChapterCount, Json.Int(data, "chapter", 1)));
            if (moved || !p.IsChapterOpen(p.CurrentChapter)) p.CurrentChapter = 1;
            while (moved && p.CurrentChapter < ChapterCount && p.IsChapterOpen(p.CurrentChapter + 1)) p.CurrentChapter++;
            p.EndlessStep = Math.Max(1, Json.Int(data, "endless", 1));
            if (Json.Get(data, "settings") is Dictionary<string, object> s)
            {
                p.Settings.Music = (float)Json.Number(s, "music", p.Settings.Music);
                p.Settings.Sound = (float)Json.Number(s, "sound", p.Settings.Sound);
                p.Settings.Haptics = Json.Bool(s, "haptics", true);
                p.Settings.ColorSymbols = Json.Bool(s, "symbols", false);
                p.Settings.LightGuides = Json.Bool(s, "guides", true);
                p.Settings.ReducedMotion = Json.Bool(s, "reducedMotion", false);
            }
            return p;
        }
    }
}
