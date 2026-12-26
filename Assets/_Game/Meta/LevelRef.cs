using System;
using System.Globalization;

namespace PrismPulse.Meta
{
    /// <summary>Points at one of the 360 campaign levels. Both numbers are 1-based.</summary>
    public readonly struct LevelRef : IEquatable<LevelRef>
    {
        public readonly int Chapter;
        public readonly int Number;

        public LevelRef(int chapter, int number) { Chapter = chapter; Number = number; }

        public bool IsValid => Chapter >= 1 && Chapter <= PlayerProgress.ChapterCount
                            && Number >= 1 && Number <= PlayerProgress.LevelsPerChapter;

        /// <summary>The id used in saves and level files, such as "c03-012".</summary>
        public string Id => "c" + Chapter.ToString("00", CultureInfo.InvariantCulture)
                          + "-" + Number.ToString("000", CultureInfo.InvariantCulture);

        /// <summary>What players read, such as "3-12".</summary>
        public string Label => Chapter.ToString(CultureInfo.InvariantCulture) + "-" + Number.ToString(CultureInfo.InvariantCulture);

        public static bool TryParse(string id, out LevelRef level)
        {
            level = default;
            if (id == null || id.Length != 7 || id[0] != 'c' || id[3] != '-') return false;
            if (!int.TryParse(id.Substring(1, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int chapter)) return false;
            if (!int.TryParse(id.Substring(4, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int number)) return false;
            level = new LevelRef(chapter, number);
            return level.IsValid;
        }

        public bool Equals(LevelRef other) => Chapter == other.Chapter && Number == other.Number;
        public override bool Equals(object obj) => obj is LevelRef other && Equals(other);
        public override int GetHashCode() => Chapter * 1000 + Number;
        public static bool operator ==(LevelRef a, LevelRef b) => a.Equals(b);
        public static bool operator !=(LevelRef a, LevelRef b) => !a.Equals(b);
        public override string ToString() => Id;
    }
}
