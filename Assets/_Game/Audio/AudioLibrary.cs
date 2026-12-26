using System;
using UnityEngine;

namespace PrismPulse.Audio
{
    /// <summary>All clips and how they are played. Built by AudioSetup, tuned by hand in the inspector.</summary>
    [CreateAssetMenu(menuName = "Prism Pulse/Audio Library")]
    public sealed class AudioLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            public Sfx Id;
            [Tooltip("One is picked at random, never the same twice in a row. TargetLit: the steps of the phrase, lowest first.")]
            public AudioClip[] Variants = Array.Empty<AudioClip>();
            [Range(0f, 1f)] public float Volume = 1f;
            [Tooltip("Random detune in cents, up or down. Keep pitched sounds near 0 so they stay in the key of the music.")]
            [Range(0f, 100f)] public float JitterCents;
            [Tooltip("Requests closer together than this many seconds are dropped.")]
            [Min(0f)] public float MinInterval = 0.05f;
            [Tooltip("How many may sound at once.")]
            [Range(1, 8)] public int MaxVoices = 2;
        }

        [SerializeField] private Sound[] sounds = Array.Empty<Sound>();
        [Tooltip("0 = home, 1 to 10 = chapters.")]
        [SerializeField] private AudioClip[] music = Array.Empty<AudioClip>();
        [Tooltip("Level of the music against the effects when both sliders are full.")]
        [Range(0f, 1f)] [SerializeField] private float musicLevel = 1f;

        public Sound[] Sounds => sounds;
        public AudioClip[] Music => music;
        public float MusicLevel => musicLevel;

        public AudioClip MusicFor(int chapter) =>
            music.Length == 0 ? null : music[Mathf.Clamp(chapter, 0, music.Length - 1)];
    }
}
