using System;
using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>The look of one chapter. The stage itself is pure black, so an OLED screen switches those pixels off. Beams must stay the brightest thing, so keep every colour here dark.</summary>
    [Serializable]
    public struct ChapterTheme
    {
        public string Name;
        public Color Slate, Rim;
        /// <summary>Tints reflections on metal and glass.</summary>
        public Color Studio;
        public Color MonumentLow, MonumentHigh;
    }

    [CreateAssetMenu(menuName = "Prism Pulse/Theme Library")]
    public sealed class ThemeLibrary : ScriptableObject
    {
        [Tooltip("Index 0 is used for the home screen, daily and endless puzzles; 1 to 10 are chapters.")]
        public ChapterTheme[] Themes = new ChapterTheme[0];

        public ChapterTheme For(int chapter) => Themes[chapter >= 0 && chapter < Themes.Length ? chapter : 0];
    }
}
