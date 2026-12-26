using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PrismPulse.Board;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace PrismPulse.App.Tests
{
    /// <summary>
    /// Pictures of the running game, board and screens together. Runs only when GAME_SHOTS names a folder.
    /// The camera and the interface draw into two textures that are put together here, so it works without a window.
    /// </summary>
    public class GameShots
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly (string name, int w, int h, Rect safe)[] Devices =
        {
            ("phone", 1179, 2556, Rect.MinMaxRect(0, 102, 1179, 2556 - 177)),
            ("small", 750, 1334, Rect.MinMaxRect(0, 0, 750, 1294)),
            ("ipad", 2048, 2732, Rect.MinMaxRect(0, 40, 2048, 2684)),
            ("side", 2556, 1179, Rect.MinMaxRect(177, 63, 2556 - 177, 1179))
        };

        private string _folder, _save;
        private GameDirector _game;
        private BoardView _board;
        private GameUI _ui;
        private Camera _camera;
        private RenderTexture _picture, _overlay;

        [UnityTest, Timeout(900000)]
        public IEnumerator Take()
        {
            _folder = Environment.GetEnvironmentVariable("GAME_SHOTS");
            if (string.IsNullOrEmpty(_folder)) Assert.Ignore("GAME_SHOTS is not set");
            string only = Environment.GetEnvironmentVariable("GAME_SHOTS_DEVICE");
            Directory.CreateDirectory(_folder);
            _save = Path.Combine(_folder, "save-" + only, "progress.json");
            Directory.CreateDirectory(Path.GetDirectoryName(_save));

            foreach (var device in Devices)
            {
                if (!string.IsNullOrEmpty(only) && device.name != only) continue;
                // The backup must go too, or the game rightly recovers the old progress from it.
                foreach (var file in Directory.GetFiles(Path.GetDirectoryName(_save))) File.Delete(file);
                yield return Load(device.w, device.h, device.safe);
                yield return Wait(1.6f);
                Shot(device.name + "-01-first");
                yield return Solve();
                yield return Wait(4.5f);
                Shot(device.name + "-02-solved");

                var progress = new PlayerProgress();
                for (int c = 1; c <= 9; c++) for (int n = 1; n <= 26; n++) progress.RecordSolve(new LevelRef(c, n), 9, 1 + n % 3);
                progress.Visit(new LevelRef(6, 27));
                new ProgressStore(_save).Save(progress);
                yield return Load(device.w, device.h, device.safe);
                yield return Wait(2f);
                Shot(device.name + "-03-home");
                foreach (var level in new[] { new LevelRef(1, 5), new LevelRef(1, 30), new LevelRef(3, 12), new LevelRef(5, 14), new LevelRef(6, 20), new LevelRef(8, 27), new LevelRef(9, 24), new LevelRef(10, 1) })
                {
                    typeof(GameDirector).GetMethod("PlayLevel", Private).Invoke(_game, new object[] { level });
                    if (_game.Session.Level.Id != level.Id) continue;
                    yield return Wait(1.8f);
                    Shot(device.name + "-04-" + level.Id + "-start");
                    if (device.name != "phone" && level.Chapter != 9) continue;
                    var solution = _game.Session.Level.Solution;
                    for (int i = 0; i < solution.Length - 1; i++) { Raise(_board, "MoveRequested", solution[i]); yield return null; }
                    yield return Wait(1.2f);
                    Shot(device.name + "-05-" + level.Id + "-nearly");
                }
            }
            Directory.Delete(Path.GetDirectoryName(_save), true);
        }

        private IEnumerator Load(int w, int h, Rect safe)
        {
            SceneManager.sceneLoaded += Prepare;
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            SceneManager.sceneLoaded -= Prepare;
            Release();
            _picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _overlay = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _camera.targetTexture = _picture;
            yield return null;
            var panel = _ui.GetComponent<UIDocument>().panelSettings;
            panel.targetTexture = _overlay;
            panel.clearColor = true;
            panel.colorClearValue = Color.clear;
            typeof(GameUI).GetMethod("ForceScreen", Private).Invoke(_ui, new object[] { new Vector2Int(w, h), safe });
            yield return null;
            yield return null;
        }

        private void Prepare(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out GameDirector game)) _game = game;
                _board = root.GetComponentInChildren<BoardView>(true) ?? _board;
                _ui = root.GetComponentInChildren<GameUI>(true) ?? _ui;
                _camera = root.GetComponentInChildren<Camera>(true) ?? _camera;
            }
            _game.SavePath = _save;
        }

        private static void Raise(object target, string name, params object[] args) =>
            ((Delegate)target.GetType().GetField(name, Private).GetValue(target))?.DynamicInvoke(args);

        private IEnumerator Solve()
        {
            foreach (var move in _game.Session.Level.Solution) { Raise(_board, "MoveRequested", move); yield return Wait(0.2f); }
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        private void Shot(string name)
        {
            var below = Read(_picture);
            var above = Read(_overlay);
            var a = below.GetPixels32();
            var b = above.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                int rest = 255 - b[i].a;
                a[i] = new Color32((byte)Mathf.Min(255, b[i].r + a[i].r * rest / 255), (byte)Mathf.Min(255, b[i].g + a[i].g * rest / 255), (byte)Mathf.Min(255, b[i].b + a[i].b * rest / 255), 255);
            }
            below.SetPixels32(a);
            File.WriteAllBytes(Path.Combine(_folder, name + ".jpg"), below.EncodeToJPG(88));
            UnityEngine.Object.Destroy(below);
            UnityEngine.Object.Destroy(above);
        }

        private static Texture2D Read(RenderTexture source)
        {
            var flat = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, flat);
            RenderTexture.active = flat;
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(flat);
            return texture;
        }

        private void Release()
        {
            if (_picture != null) _picture.Release();
            if (_overlay != null) _overlay.Release();
        }
    }
}
