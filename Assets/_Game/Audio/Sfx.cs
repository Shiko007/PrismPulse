namespace PrismPulse.Audio
{
    /// <summary>Every sound the game can ask for. Order is serialized in the AudioLibrary: append only.</summary>
    public enum Sfx
    {
        Turn, Carry, Drop, Blocked, Undo,
        BeamOn, Merge, Split,
        TargetLit, TargetLost, Solved,
        ShardLit, StoryCard, Hint,
        UiTap, UiBack, ChapterDone,
        Shatter, Perfect, Finale
    }
}
