using System;
using System.Globalization;
using PrismPulse.Meta;

namespace PrismPulse.UI
{
    /// <summary>Every sentence of the interface. Chapter names, stories and lessons are in ChapterCatalog.</summary>
    public static class Strings
    {
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        public const string Title = "Prism Pulse";
        public const string Chapters = "Chapters";
        public const string Daily = "Daily";
        public const string Endless = "Endless";
        public const string Stories = "Light stories";
        public const string Settings = "Settings";
        public const string Undo = "Undo";
        public const string Restart = "Restart";
        public const string Hint = "Hint";
        public const string Next = "Next";
        public const string Replay = "Replay";
        public const string Levels = "Levels";
        public const string Home = "Home";
        public const string Close = "Close";
        public const string Read = "Read";
        public const string NotNow = "Not now";
        public const string ShowHint = "Show hint";
        public const string LeaveIt = "Leave it";
        public const string SkipIt = "Skip it";
        public const string OfferHint = "Tricky one. Want a free hint?";
        public const string OfferLeave = "Leave it for later? It will wait for you.";
        public const string OfferSkip = "Not your puzzle? Skipping is free.";

        public const string Tutorial = "How to play";
        public const string TutorialNote = "Play the guided first levels again.";
        public const string Music = "Music";
        public const string Sound = "Sound";
        public const string Haptics = "Vibration";
        public const string HapticsNote = "A light tap when pieces turn and crystals light up.";
        public const string Guides = "Light preview";
        public const string GuidesNote = "Dots: where light goes after your next tap. Curves: how a mirror will bend light.";
        public const string Symbols = "Colour symbols";
        public const string SymbolsNote = "Shows a shape for each colour, for easier telling apart.";
        public const string Motion = "Less motion";
        public const string MotionNote = "Calmer screens without sliding and growing.";
        public const string Credits = "Typeface: Roboto by Christian Robertson, Apache License 2.0.";

        public const string DailyNote = "One puzzle a day, the same for everyone. Each stays for a week. Play the ones you like.";
        public const string Today = "Today";
        public const string Yesterday = "Yesterday";
        public const string Play = "Play";
        public const string Making = "Making it...";
        public const string MakingFailed = "Please try again";

        public const string LevelsNote = "Three levels are open at a time. Solve one and the next opens.";
        public const string LevelsLaterNote = "Marked levels are left for later. They wait for you.";
        public const string LevelsAllOpenNote = "Solved levels can be played again at any time.";
        public const string FinishedNote = "The sculpture is finished. Play any level again for more stars.";

        private static string N(int n) => n.ToString(Culture);
        private static string Of(int n, string one, string many) => N(n) + " " + (n == 1 ? one : many);
        private static string MoreLevels(int n) => n == 1 ? "1 more level" : N(n) + " more levels";
        private static string S(int n) => n == 1 ? "s" : "";

        public static string Continue(PlayerProgress p, bool any, LevelRef next)
            => !any ? "Play endless" : p.IsNewPlayer ? "Begin" : "Continue: " + next.Label;

        public static string GoalLine(Goal goal)
        {
            string more = MoreLevels(goal.Remaining);
            string s = S(goal.Remaining);
            switch (goal.Kind)
            {
                case GoalKind.Shard: return more + " light" + s + " the next shard";
                case GoalKind.Story: return more + " reveal" + s + " a light story";
                case GoalKind.NextChapter: return more + " open" + s + " " + ChapterCatalog.Get(goal.Chapter + 1).Name;
                case GoalKind.Sculpture: return more + " finish" + (goal.Remaining == 1 ? "es" : "") + " the sculpture";
                default: return ChapterCatalog.Get(goal.Chapter).Name + " is finished";
            }
        }

        public static string ChapterNumber(int chapter) => "Chapter " + N(chapter);
        public static string SolvedOf(int solved) => N(solved) + " / " + N(PlayerProgress.LevelsPerChapter);
        public static string SolvedLine(int solved) => N(solved) + " of " + N(PlayerProgress.LevelsPerChapter) + " solved";
        public static string StarsLine(int stars) => N(stars) + " / " + N(PlayerProgress.LevelsPerChapter * 3);
        public static string ShardsLine(int shards) => N(shards) + " of " + N(PlayerProgress.ShardsPerChapter) + " shards";
        public static string StoriesLine(int stories) => N(stories) + " of " + N(PlayerProgress.StoriesPerChapter) + " stories";

        public static string ChapterLocked(int chapter, int solvedBefore)
            => chapter == 1 ? "" : MoreLevels(PlayerProgress.SolvedToOpenNext - solvedBefore) + " in " + ChapterCatalog.Get(chapter - 1).Name;

        public static string ChapterLockedLong(int chapter)
            => "Opens when " + N(PlayerProgress.SolvedToOpenNext) + " levels of " + ChapterCatalog.Get(chapter - 1).Name + " are solved.";

        public static string ChapterLockedCount(int solvedBefore) => N(solvedBefore) + " of " + N(PlayerProgress.SolvedToOpenNext) + " so far";
        public static string GoTo(int chapter) => "Go to " + ChapterCatalog.Get(chapter).Name;

        public static string LevelLocked(LevelRef firstOpen)
            => "Still closed. Solve " + firstOpen.Label + " or another open level first.";

        public static string DailySub(PlayerProgress p, DateTime today)
            => !p.ExtrasOpen ? "After 1-4" : p.IsDailySolved(today) ? "Solved today" : "New today";
        public static string EndlessSub(PlayerProgress p) => !p.ExtrasOpen ? "After 1-4" : "Puzzle " + N(p.EndlessStep);
        public static string ChaptersSub(PlayerProgress p) => N(p.TotalSolved) + " solved";
        public static string ExtrasClosed => "Opens after the first " + N(PlayerProgress.SolvedToOpenExtras) + " levels.";

        public static string Date(DateTime day) => day.ToString("d MMMM", Culture);
        public static string Weekday(DateTime day, DateTime today)
        {
            int age = (today.Date - day.Date).Days;
            return age == 0 ? Today : age == 1 ? Yesterday : day.ToString("dddd", Culture);
        }

        public static string PlayTitle(in PlayInfo info) => info.Mode == PlayMode.Level ? info.Level.Label : info.Mode == PlayMode.Daily ? Daily : Endless;
        public static string PlaySub(in PlayInfo info) => info.Mode == PlayMode.Level ? ChapterCatalog.Get(info.Level.Chapter).Name
            : info.Mode == PlayMode.Daily ? Date(info.Day) : "Puzzle " + N(info.Step);

        public static string Moves(int moves) => N(moves);
        public static string MovesWord(int moves) => moves == 1 ? "move," : "moves,";
        public static string Par(int par) => "par " + N(par);
        public static string Crystals(int lit, int total) => N(lit) + " / " + N(total);

        public static string SolvedTitle(int stars) => stars >= 3 ? "Perfectly clear" : stars == 2 ? "Beautifully lit" : "Solved";

        public static string SolvedMoves(in PlayInfo play)
        {
            string moves = Of(play.Moves, "move", "moves");
            return play.Moves < play.Par ? moves + ", better than par " + N(play.Par)
                : play.Moves == play.Par ? moves + ", exactly par"
                : moves + ". Three stars at " + N(play.Par);
        }

        public static string ShardLit(int shard) => "Shard " + N(shard) + " of " + N(PlayerProgress.ShardsPerChapter) + " is lit";
        public static string StoryFound(string title) => "New light story: " + title;
        public static string ChapterOpened(int chapter) => ChapterCatalog.Get(chapter).Name + " is open";
        public static string BetterStars(int stars) => Of(stars, "more star", "more stars") + " than before";
        public const string BetterMoves = "Your best solution so far";
        public const string DailyDone = "Today's light is yours. The next one comes tomorrow.";
        public const string OlderDailyDone = "Solved. The other days of the week are open too.";
        public static string EndlessDone(int step) => "Puzzle " + N(step) + " is next, whenever you like.";
        public const string ReplayDone = "Every solved level can be played again.";
        public static string NextLevel(LevelRef next) => "Next: " + next.Label;
        public const string SeeSculpture = "See the finished sculpture";
        public const string MoreDailies = "All dailies";

        public static string FinishedTitle(int chapter) => ChapterCatalog.Get(chapter).Name + " is complete";
        public static string FinishedStats(int stars) => "36 levels, " + Of(stars, "star", "stars") + ", 6 light stories";
        public static string OpenChapter(int chapter) => "On to " + ChapterCatalog.Get(chapter).Name;

        public static string StoriesFound(int found) => N(found) + " of " + N(PlayerProgress.ChapterCount * PlayerProgress.StoriesPerChapter) + " found";
        public static string StoryAt(int story) => "At " + N(story * PlayerProgress.LevelsPerStory) + " solved";
        public static string StoryNumber(int chapter, int story) => ChapterCatalog.Get(chapter).Name + ", story " + N(story) + " of 6";
    }
}
