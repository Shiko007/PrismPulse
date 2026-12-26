#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace PrismPulse.Audio.Tests
{
    public sealed class AudioDirectorTests
    {
        private GameObject _root;
        private AudioDirector _director;
        private AudioLibrary _library;

        [SetUp]
        public void SetUp()
        {
            _library = AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/_Game/Audio/AudioLibrary.asset");
            _root = new GameObject("Audio", typeof(AudioListener));
            _root.SetActive(false);
            _director = _root.AddComponent<AudioDirector>();
            var serialized = new SerializedObject(_director);
            serialized.FindProperty("library").objectReferenceValue = _library;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_root);

        private AudioSource[] Music => _root.GetComponentsInChildren<AudioSource>().Where(s => s.loop).ToArray();
        private AudioSource[] Voices => _root.GetComponents<AudioSource>();

        [UnityTest]
        public IEnumerator LibraryHasEverySoundAndElevenPieces()
        {
            foreach (Sfx id in System.Enum.GetValues(typeof(Sfx)))
            {
                var sound = _library.Sounds.Single(s => s.Id == id);
                Assert.That(sound.Variants, Is.Not.Empty.And.All.Not.Null, id.ToString());
            }

            Assert.That(_library.Music.Distinct().Count(c => c != null), Is.EqualTo(11));
            yield return null;
        }

        [Test]
        public void TheLastCrystalAlwaysSingsTheHomeNote()
        {
            for (int total = 1; total <= 12; total++)
            {
                Assert.That(AudioDirector.PhraseNote(total, total, 8), Is.EqualTo(7));
                for (int lit = 1; lit < total; lit++)
                    Assert.That(AudioDirector.PhraseNote(lit, total, 8), Is.LessThan(7).And.LessThanOrEqualTo(AudioDirector.PhraseNote(lit + 1, total, 8)));
            }
        }

        [UnityTest]
        public IEnumerator ManyBeamsAtOnceUseOneVoice()
        {
            for (int i = 0; i < 10; i++) _director.Play(Sfx.BeamOn);
            Assert.That(Voices.Count(v => v.clip != null), Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CrystalsLitTogetherAreAllHeard()
        {
            for (int i = 1; i <= 3; i++) _director.PlayTargetLit(i, 3);
            var names = Voices.Where(v => v.clip != null).Select(v => v.clip.name).OrderBy(n => n);
            Assert.That(names, Is.EqualTo(new[] { "TargetLit_6", "TargetLit_7", "TargetLit_8" }));
            yield return null;
        }

        [UnityTest]
        public IEnumerator MusicCrossfadesAndSurvivesQuickChanges()
        {
            _director.PlayMusic(0);
            yield return new WaitForSecondsRealtime(1f);
            _director.PlayMusic(1);
            yield return null;
            _director.PlayMusic(2);
            // Checked before the next frame: a long one can rightly end the piece that had only just begun to fade in.
            Assert.That(Music.Count(m => m.clip != null), Is.EqualTo(3), "nothing is cut off");
            yield return null;
            _director.PlayMusic(1);
            yield return new WaitForSecondsRealtime(3.5f);
            var left = Music.Where(m => m.clip != null).ToArray();
            Assert.That(left.Select(m => m.clip.name), Is.EqualTo(new[] { "Chapter01" }));
            float open = left[0].volume;
            Assert.That(open, Is.GreaterThan(0.2f));
            _director.SetCalm(true);
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(left[0].volume, Is.LessThan(open * 0.6f));
            _director.SetCalm(false);
            yield return new WaitForSecondsRealtime(3f);
            Assert.That(left[0].volume, Is.EqualTo(open).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator PlayingAllocatesNothing()
        {
            _director.PlayMusic(3);
            _director.Play(Sfx.Turn);
            _director.PlayTargetLit(1, 2);
            yield return null;
            yield return null;
            Assert.That(() =>
            {
                _director.Play(Sfx.Drop);
                _director.Play(Sfx.Merge);
                _director.PlayTargetLit(2, 2);
                _director.SetCalm(true);
            }, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }

        [UnityTest]
        public IEnumerator MusicGoesOnAfterTheSoundDeviceChanged()
        {
            _director.PlayMusic(1);
            yield return null;
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            yield return null;
            yield return null;
            Assert.That(Music.Count(m => m.isPlaying), Is.EqualTo(1));
        }
    }
}
#endif
