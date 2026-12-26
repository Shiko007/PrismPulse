using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PrismPulse.Audio.Editor
{
    /// <summary>Import settings for every clip, and the AudioLibrary that lists them. Safe to run again.</summary>
    public static class AudioSetup
    {
        private const string Root = "Assets/_Game/Audio";
        private const string LibraryPath = Root + "/AudioLibrary.asset";
        private const int MusicCount = 11;

        // Id, volume, jitter in cents, shortest interval, voices. Only used for entries the asset does not have yet.
        private static readonly (Sfx id, float volume, float cents, float interval, int voices)[] Defaults =
        {
            (Sfx.Turn, 0.80f, 14f, 0.04f, 3), (Sfx.Carry, 0.80f, 8f, 0.06f, 2), (Sfx.Drop, 0.85f, 8f, 0.06f, 2),
            (Sfx.Blocked, 0.80f, 25f, 0.12f, 1), (Sfx.Undo, 0.80f, 6f, 0.05f, 2),
            (Sfx.BeamOn, 0.65f, 0f, 0.14f, 2), (Sfx.Merge, 0.70f, 0f, 0.20f, 1), (Sfx.Split, 0.70f, 0f, 0.20f, 1),
            (Sfx.TargetLit, 0.80f, 0f, 0f, 5), (Sfx.TargetLost, 0.65f, 0f, 0.18f, 1), (Sfx.Solved, 0.85f, 0f, 0.5f, 1),
            (Sfx.ShardLit, 0.90f, 0f, 0.10f, 3), (Sfx.StoryCard, 0.90f, 0f, 0.30f, 1), (Sfx.Hint, 0.85f, 0f, 0.30f, 1),
            (Sfx.UiTap, 0.70f, 8f, 0.04f, 2), (Sfx.UiBack, 0.70f, 8f, 0.04f, 2), (Sfx.ChapterDone, 0.85f, 0f, 1f, 1),
            (Sfx.Shatter, 0.75f, 0f, 0.05f, 4), (Sfx.Perfect, 0.80f, 0f, 0.5f, 1), (Sfx.Finale, 0.90f, 0f, 1f, 1),
        };

        [MenuItem("Prism Pulse/Audio/Set up clips and library")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            foreach (string path in Clips("Sfx")) Import(path, false);
            foreach (string path in Clips("Music")) Import(path, true);

            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            Fill(library);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"AudioSetup: {library.Sounds.Length} sounds, {library.Sounds.Sum(s => s.Variants.Length)} variants, {library.Music.Length} pieces of music.");
        }

        private static string[] Clips(string folder) =>
            Directory.GetFiles($"{Root}/{folder}", "*.wav").Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal).ToArray();

        private static void Import(string path, bool music)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = !music;
            importer.loadInBackground = music;
            importer.ambisonic = false;
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = music ? 0.5f : 1f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = !music;
            importer.defaultSampleSettings = settings;

            // Force to mono normalises by default, which would undo the measured balance between effects.
            var serialized = new SerializedObject(importer);
            var normalize = serialized.FindProperty("m_Normalize");
            if (normalize != null) normalize.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
        }

        private static void Fill(AudioLibrary library)
        {
            var kept = library.Sounds.ToDictionary(s => s.Id);
            var sounds = new List<AudioLibrary.Sound>();
            string[] files = Clips("Sfx");
            foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
            {
                if (!kept.TryGetValue(id, out var sound))
                {
                    var d = Array.Find(Defaults, x => x.id == id);
                    if (d.voices == 0) d = (id, 0.8f, 0f, 0.1f, 1);
                    sound = new AudioLibrary.Sound { Id = id, Volume = d.volume, JitterCents = d.cents, MinInterval = d.interval, MaxVoices = d.voices };
                }

                sound.Variants = files.Where(f => Path.GetFileName(f).StartsWith(id + "_", StringComparison.Ordinal))
                    .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
                if (sound.Variants.Length == 0) throw new InvalidOperationException($"No clip for {id}");
                sounds.Add(sound);
            }

            var music = new AudioClip[MusicCount];
            for (int i = 0; i < MusicCount; i++)
            {
                string path = $"{Root}/Music/{(i == 0 ? "Home" : $"Chapter{i:00}")}.wav";
                music[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (music[i] == null) throw new InvalidOperationException($"Missing {path}");
            }

            var serialized = new SerializedObject(library);
            var list = serialized.FindProperty("sounds");
            list.arraySize = sounds.Count;
            for (int i = 0; i < sounds.Count; i++)
            {
                var item = list.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("Id").intValue = (int)sounds[i].Id;
                item.FindPropertyRelative("Volume").floatValue = sounds[i].Volume;
                item.FindPropertyRelative("JitterCents").floatValue = sounds[i].JitterCents;
                item.FindPropertyRelative("MinInterval").floatValue = sounds[i].MinInterval;
                item.FindPropertyRelative("MaxVoices").intValue = sounds[i].MaxVoices;
                Assign(item.FindPropertyRelative("Variants"), sounds[i].Variants);
            }

            Assign(serialized.FindProperty("music"), music);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Assign(SerializedProperty array, AudioClip[] clips)
        {
            array.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }
    }
}
