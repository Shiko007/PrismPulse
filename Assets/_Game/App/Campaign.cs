using System.Collections.Generic;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using UnityEngine;

namespace PrismPulse.App
{
    /// <summary>The 360 levels, read one chapter at a time from Resources/Levels.</summary>
    public sealed class Campaign
    {
        private readonly List<LevelData>[] _chapters = new List<LevelData>[PlayerProgress.ChapterCount];

        public LevelData Get(LevelRef level)
        {
            var chapter = _chapters[level.Chapter - 1];
            if (chapter == null)
            {
                var file = Resources.Load<TextAsset>("Levels/chapter" + level.Chapter.ToString("00"));
                chapter = _chapters[level.Chapter - 1] = LevelCodec.ReadAll(file.text);
                Resources.UnloadAsset(file);
            }
            return chapter[level.Number - 1];
        }
    }
}
