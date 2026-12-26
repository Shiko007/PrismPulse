using System;

namespace PrismPulse.Meta
{
    /// <summary>What the player chose in Settings. Volumes run from 0 to 1.</summary>
    public sealed class PlayerSettings
    {
        private float _music = 0.7f;
        private float _sound = 0.9f;

        public float Music { get => _music; set => _music = Clamp(value); }
        public float Sound { get => _sound; set => _sound = Clamp(value); }
        public bool Haptics { get; set; } = true;
        public bool ColorSymbols { get; set; }
        public bool LightGuides { get; set; } = true;
        public bool ReducedMotion { get; set; }

        private static float Clamp(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));
    }
}
