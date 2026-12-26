using System;
using PrismPulse.Meta;

namespace PrismPulse.UI
{
    public enum UiScreen : byte { None, Home, Chapters, Levels, Play, Solved, ChapterFinished, Stories, Daily, Settings }

    /// <summary>Moments the App turns into sounds and haptics.</summary>
    public enum UiSound : byte { Tap, Back, Star, Shard, StoryCard, ChapterDone }

    public enum PlayMode : byte { Level, Daily, Endless }

    /// <summary>What the play screen shows. A plain value: fill it again after every move and pass it to UpdatePlay.</summary>
    public struct PlayInfo
    {
        public PlayMode Mode;
        /// <summary>Used for PlayMode.Level.</summary>
        public LevelRef Level;
        /// <summary>Used for PlayMode.Daily.</summary>
        public DateTime Day;
        /// <summary>Used for PlayMode.Endless.</summary>
        public int Step;
        public int Moves;
        public int Par;
        public int Lit;
        public int Total;
        public bool CanUndo;

        public static PlayInfo ForLevel(LevelRef level, int par, int total) => new PlayInfo { Mode = PlayMode.Level, Level = level, Par = par, Total = total };
        public static PlayInfo ForDaily(DateTime utcDay, int par, int total) => new PlayInfo { Mode = PlayMode.Daily, Day = utcDay, Par = par, Total = total };
        public static PlayInfo ForEndless(int step, int par, int total) => new PlayInfo { Mode = PlayMode.Endless, Step = step, Par = par, Total = total };
    }

    /// <summary>The result of a finished puzzle. Record it in PlayerProgress first, then show it.</summary>
    public struct SolvedInfo
    {
        public PlayInfo Play;
        public int Stars;
        public SolveGain Gain;
    }
}
