using UnityEngine;

namespace PrismPulse.Audio
{
    /// <summary>
    /// Plays effects from a fixed pool and crossfades the music. Add it to one object and give it an AudioLibrary.
    /// On iOS Unity's default Ambient session is kept: the mute switch works and the player's own music goes on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioDirector : MonoBehaviour
    {
        private const int VoiceCount = 12;
        private const float CrossfadeSeconds = 2.5f;
        private const float OpenCutoff = 22000f, CalmCutoff = 1400f, CalmLevel = 0.45f;
        private const float CalmInSeconds = 0.5f, CalmOutSeconds = 2.5f;
        // A phrase of crystals must not pile up when one turn lights several: they are spread as a quick run.
        private const float PhraseStep = 0.11f;

        [SerializeField] private AudioLibrary library;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.75f;
        [Range(0f, 1f)] [SerializeField] private float soundVolume = 0.75f;

        private struct Voice
        {
            public AudioSource Source;
            public Sfx Id;
            public double EndsAt;
            public float Level;
        }

        private sealed class Deck
        {
            public AudioSource Source;
            public AudioLowPassFilter Filter;
            public float Fade;        // 0 to 1
            public bool Wanted;
        }

        private readonly Voice[] _voices = new Voice[VoiceCount];
        private readonly Deck[] _decks = new Deck[3] /* the third lets a quick change of mind fade out too */;
        private AudioLibrary.Sound[] _byId;
        private double[] _lastPlayed;
        private int[] _lastVariant;
        private double _nextPhraseNote;
        private int _front;
        private float _calm;          // 0 = playing, 1 = calm
        private bool _calmWanted;
        private bool _ready;

        /// <summary>Slider position 0 to 1; loudness follows the ear, not the number.</summary>
        public float MusicVolume
        {
            get => musicVolume;
            set => musicVolume = Mathf.Clamp01(value);
        }

        public float SoundVolume
        {
            get => soundVolume;
            set
            {
                soundVolume = Mathf.Clamp01(value);
                if (!_ready) return;
                for (int i = 0; i < _voices.Length; i++) _voices[i].Source.volume = _voices[i].Level * Perceived(soundVolume);
            }
        }

        public void Play(Sfx sfx)
        {
            if (sfx == Sfx.TargetLit)
            {
                PlayTargetLit(1, 1);
                return;
            }

            if (!CanPlay(sfx, out var sound)) return;
            int count = sound.Variants.Length;
            int pick = count == 1 ? 0 : Random.Range(0, count - 1);
            if (count > 1 && pick >= _lastVariant[(int)sfx]) pick++;
            _lastVariant[(int)sfx] = pick;
            Fire(sound, sound.Variants[pick], 0d);
        }

        /// <summary>
        /// The crystals of a level sing one rising phrase, counted from its end: whatever the total,
        /// the last crystal lands on the home note.
        /// </summary>
        public void PlayTargetLit(int lit, int total)
        {
            // Not through the interval gate: two crystals in one frame are two notes, one after the other.
            Prepare();
            var sound = _byId[(int)Sfx.TargetLit];
            if (sound == null || sound.Variants.Length == 0 || soundVolume <= 0f) return;

            double now = AudioSettings.dspTime;
            double at = System.Math.Max(now, _nextPhraseNote);
            if (at - now > PhraseStep * 5) return;
            _nextPhraseNote = at + PhraseStep;
            Fire(sound, sound.Variants[PhraseNote(lit, total, sound.Variants.Length)], at - now);
        }

        /// <summary>Which note of a phrase of the given length the lit-th of total crystals sings.</summary>
        public static int PhraseNote(int lit, int total, int length) =>
            Mathf.Clamp(length - 1 - Mathf.Max(0, total - lit), 0, length - 1);

        /// <summary>0 = home, 1 to 10 = chapter. Asking for what already plays changes nothing.</summary>
        public void PlayMusic(int chapter)
        {
            Prepare();
            _calmWanted = false;
            var clip = library != null ? library.MusicFor(chapter) : null;
            var front = _decks[_front];
            if (front.Wanted && front.Source.clip == clip) return;

            front.Wanted = false;
            int next = -1;
            for (int i = 0; i < _decks.Length; i++)
            {
                if (i == _front) continue;
                if (clip != null && _decks[i].Source.clip == clip)
                {
                    // Turned back during the crossfade: the old piece returns from where it is.
                    _front = i;
                    _decks[i].Wanted = true;
                    return;
                }

                if (next < 0 || _decks[i].Fade < _decks[next].Fade) next = i;
            }

            if (clip == null) return;
            _front = next;
            var deck = _decks[next];
            deck.Source.Stop();
            deck.Source.clip = clip;
            deck.Fade = 0f;
            deck.Wanted = true;
            deck.Source.volume = 0f;
            deck.Source.Play();
        }

        /// <summary>true on a solve: the music steps back behind a soft filter; false: it opens again.</summary>
        public void SetCalm(bool solved) => _calmWanted = solved;

        private void Awake() => Prepare();
        private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += OnDeviceChanged;
        private void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= OnDeviceChanged;

        /// <summary>Another output, such as headphones, can restart the whole sound system: everything stops and its clock begins again.</summary>
        private void OnDeviceChanged(bool deviceWasChanged)
        {
            if (!_ready) return;
            _nextPhraseNote = 0d;
            for (int i = 0; i < _voices.Length; i++) _voices[i].EndsAt = 0d;
            foreach (var deck in _decks)
                if (deck.Wanted && !deck.Source.isPlaying) deck.Source.Play();
        }

        private void Update()
        {
            // Unscaled and capped, so a long frame or a return from the background does not jump the fade.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _calm = Mathf.MoveTowards(_calm, _calmWanted ? 1f : 0f, dt / (_calmWanted ? CalmInSeconds : CalmOutSeconds));

            float eased = _calm * _calm * (3f - 2f * _calm);
            float level = Perceived(musicVolume) * (library != null ? library.MusicLevel : 1f) * Mathf.Lerp(1f, CalmLevel, eased);
            for (int i = 0; i < _decks.Length; i++) UpdateDeck(_decks[i], dt, level, eased);
        }

        private static void UpdateDeck(Deck deck, float dt, float level, float calm)
        {
            if (!deck.Source.isPlaying && !deck.Wanted) return;
            deck.Fade = Mathf.MoveTowards(deck.Fade, deck.Wanted ? 1f : 0f, dt / CrossfadeSeconds);
            if (deck.Fade <= 0f && !deck.Wanted)
            {
                deck.Source.Stop();
                deck.Source.clip = null;
                return;
            }

            // Equal power, so the middle of the crossfade does not dip.
            deck.Source.volume = level * Mathf.Sin(deck.Fade * Mathf.PI * 0.5f);
            bool filtered = calm > 0.001f;
            if (deck.Filter.enabled != filtered) deck.Filter.enabled = filtered;
            if (filtered) deck.Filter.cutoffFrequency = OpenCutoff * Mathf.Pow(CalmCutoff / OpenCutoff, calm);
        }

        private void OnApplicationPause(bool paused)
        {
            if (!_ready) return;
            for (int i = 0; i < _decks.Length; i++)
            {
                if (paused) _decks[i].Source.Pause();
                else _decks[i].Source.UnPause();
            }

            if (!paused) return;
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].Source.Stop();
                _voices[i].EndsAt = 0d;
            }

            _nextPhraseNote = 0d;
        }

        private void Prepare()
        {
            if (_ready) return;
            _ready = true;
            int count = System.Enum.GetValues(typeof(Sfx)).Length;
            _byId = new AudioLibrary.Sound[count];
            _lastPlayed = new double[count];
            _lastVariant = new int[count];
            for (int i = 0; i < count; i++)
            {
                _lastPlayed[i] = double.NegativeInfinity;
                _lastVariant[i] = count;
            }

            if (library == null) Debug.LogWarning("AudioDirector has no AudioLibrary: the game is silent.", this);
            else
            {
                foreach (var sound in library.Sounds)
                    if ((int)sound.Id < count) _byId[(int)sound.Id] = sound;
            }

            for (int i = 0; i < _voices.Length; i++) _voices[i].Source = NewSource(gameObject, false, 64);
            for (int i = 0; i < _decks.Length; i++)
            {
                // A filter acts on its whole object, so each deck lives on its own child.
                var holder = new GameObject("Music " + (i + 1));
                holder.transform.SetParent(transform, false);
                var source = NewSource(holder, true, 0);
                var filter = holder.AddComponent<AudioLowPassFilter>();
                filter.enabled = false;
                _decks[i] = new Deck { Source = source, Filter = filter };
            }
        }

        private static AudioSource NewSource(GameObject owner, bool loop, int priority)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.priority = priority;
            source.dopplerLevel = 0f;
            return source;
        }

        private bool CanPlay(Sfx sfx, out AudioLibrary.Sound sound)
        {
            Prepare();
            sound = _byId[(int)sfx];
            if (sound == null || sound.Variants.Length == 0 || soundVolume <= 0f) return false;
            double now = Time.unscaledTimeAsDouble;
            if (now - _lastPlayed[(int)sfx] < sound.MinInterval) return false;
            _lastPlayed[(int)sfx] = now;
            return true;
        }

        private void Fire(AudioLibrary.Sound sound, AudioClip clip, double delay)
        {
            if (clip == null) return;
            double now = AudioSettings.dspTime;
            int same = 0, oldestSame = -1, free = -1, oldest = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].EndsAt <= now)
                {
                    if (free < 0) free = i;
                    continue;
                }

                if (_voices[i].EndsAt < _voices[oldest].EndsAt) oldest = i;
                if (_voices[i].Id != sound.Id) continue;
                same++;
                if (oldestSame < 0 || _voices[i].EndsAt < _voices[oldestSame].EndsAt) oldestSame = i;
            }

            int slot = same >= sound.MaxVoices ? oldestSame : free >= 0 ? free : oldest;
            ref var voice = ref _voices[slot];
            float cents = sound.JitterCents > 0f ? Random.Range(-sound.JitterCents, sound.JitterCents) : 0f;
            float pitch = Mathf.Pow(2f, cents / 1200f);
            voice.Id = sound.Id;
            voice.EndsAt = now + delay + clip.length / pitch;
            // Overlapping copies get quieter, so a cascade stays as soft as a single sound.
            voice.Level = sound.Volume / Mathf.Sqrt(1f + 0.5f * Mathf.Min(same, sound.MaxVoices - 1));
            voice.Source.Stop();
            voice.Source.clip = clip;
            voice.Source.pitch = pitch;
            voice.Source.volume = voice.Level * Perceived(soundVolume);
            if (delay > 0.001d) voice.Source.PlayScheduled(now + delay);
            else voice.Source.Play();
        }

        /// <summary>Half the slider sounds about half as loud (minus 12 dB).</summary>
        private static float Perceived(float slider) => slider * slider;
    }
}
