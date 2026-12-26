using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace PrismPulse.App.Tests
{
    /// <summary>
    /// The whole campaign in order, from a new save to the last level. Every move, hint and button is a real touch.
    /// Takes minutes, so it runs only when named in the test filter. FULL_GAME_SHOTS names a folder for a picture of each level.
    /// </summary>
    public class FullGameTests
    {
        private TouchRig _rig;
        private readonly List<string> _problems = new List<string>();
        private string _folder;

        [TearDown]
        public void TearDown() => _rig.Stop();

        // In halves, so that copies of the project can play them at the same time.
        [UnityTest, Explicit, Timeout(1800000)] public IEnumerator PhoneFirstHalf() => Play(1179, 2556, 3, 1, 5);
        [UnityTest, Explicit, Timeout(1800000)] public IEnumerator PhoneSecondHalf() => Play(1179, 2556, 3, 6, 10);
        [UnityTest, Explicit, Timeout(1800000)] public IEnumerator SmallPhoneFirstHalf() => Play(750, 1334, 2, 1, 5);
        [UnityTest, Explicit, Timeout(1800000)] public IEnumerator SmallPhoneSecondHalf() => Play(750, 1334, 2, 6, 10);

        private IEnumerator Play(int width, int height, float scale, int first, int last)
        {
            bool pictures = scale == 3;
            _folder = pictures ? Environment.GetEnvironmentVariable("FULL_GAME_SHOTS") : null;
            if (!string.IsNullOrEmpty(_folder)) Directory.CreateDirectory(_folder);
            _rig = new TouchRig();
            PlayerProgress progress = null;
            if (first > 1)
            {
                progress = new PlayerProgress();
                for (int c = 1; c < first; c++) for (int n = 1; n <= PlayerProgress.LevelsPerChapter; n++) progress.RecordSolve(new LevelRef(c, n), 9, 3);
            }
            yield return _rig.Start(progress, width, height);
            // Time runs in fixed steps, so animations settle in few frames.
            Time.captureDeltaTime = 1 / 30f;
            Application.targetFrameRate = -1;

            if (first > 1)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                yield return _rig.Tap(_rig.At("homePlay"));
            }

            int moves = 0, stories = 0;
            float slowestHint = 0, smallest = float.MaxValue;
            string slowestAt = "", smallestAt = "";
            int total = last * PlayerProgress.LevelsPerChapter;
            for (int i = (first - 1) * PlayerProgress.LevelsPerChapter; i < total; i++)
            {
                var level = new LevelRef(i / PlayerProgress.LevelsPerChapter + 1, i % PlayerProgress.LevelsPerChapter + 1);
                yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Play && _rig.Session != null && !_rig.Session.Solved, level.Id + " to open");
                Assert.AreEqual(level.Id, _rig.Session.Level.Id);
                yield return new WaitForSecondsRealtime(0.3f); // screens fade in real time, and take no touches before
                yield return _rig.Settle("start of " + level.Id);
                _rig.AssertBoardMatches("start of " + level.Id);
                if (_rig.Session.Solved) _problems.Add(level.Id + " is solved before the first move");
                CheckLabels(level.Id);
                CheckLegend(level.Id);
                Picture(level.Id + "-a");

                float gap = Vector2.Distance(_rig.At(0), _rig.At(1)) / scale;
                if (gap < smallest) { smallest = gap; smallestAt = level.Id; }
                for (int cell = 0; cell < _rig.Session.Board.Count; cell++)
                {
                    var at = _rig.At(cell);
                    if (at.x < 0 || at.y < 0 || at.x > width || at.y > height || _rig.Ui.PointerOverUI(at)) _problems.Add($"{level.Id} cell {cell} cannot be reached");
                }

                float asked = Time.realtimeSinceStartup;
                yield return _rig.Tap(_rig.At("playHint"));
                while (_rig.Session.HintsUsed == 0 && Time.realtimeSinceStartup - asked < 20) yield return null;
                float took = Time.realtimeSinceStartup - asked;
                if (_rig.Session.HintsUsed == 0) _problems.Add(level.Id + " gives no hint");
                if (took > slowestHint) { slowestHint = took; slowestAt = level.Id; }
                yield return _rig.Tap(_rig.At("playRestart"));
                yield return _rig.Settle("restart of " + level.Id);

                int done = 0;
                foreach (var move in _rig.Session.Level.Solution)
                {
                    if (move.Kind == MoveKind.Turn) yield return _rig.Tap(_rig.At(move.From));
                    else yield return _rig.Drag(_rig.At(move.From), _rig.At(move.To));
                    Assert.AreEqual(++done, _rig.Session.Moves, $"{level.Id}: '{move}' was not taken");
                    moves++;
                }
                Assert.IsTrue(_rig.Session.Solved, level.Id + " is not solved by its solution");
                if (_rig.Session.Stars != 3) _problems.Add($"{level.Id} gives {_rig.Session.Stars} stars at par");
                yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet of " + level.Id);
                yield return _rig.Settle("end of " + level.Id);
                // The last level of a chapter breaks its whole board into light.
                if (level.Number == PlayerProgress.LevelsPerChapter) _rig.AssertBoardIsGone("end of " + level.Id);
                else _rig.AssertBoardMatches("end of " + level.Id);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return TouchRig.Wait(0.5f);
                Picture(level.Id + "-b");
                if (_rig.Find<VisualElement>("solvedStory").resolvedStyle.display != DisplayStyle.None) stories++;

                yield return _rig.Tap(_rig.At("solvedNext"));
                if (level.Number == PlayerProgress.LevelsPerChapter)
                {
                    yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.ChapterFinished, "the end of chapter " + level.Chapter);
                    Assert.AreEqual(12, _rig.Game.Progress.ShardsIn(level.Chapter));
                    yield return new WaitForSecondsRealtime(0.5f);
                    if (level.Chapter < PlayerProgress.ChapterCount) yield return _rig.Tap(_rig.At("finishedNext"));
                }
            }

            if (last < PlayerProgress.ChapterCount) yield return TouchRig.Until(() => _rig.Session != null && _rig.Session.Level.Id == new LevelRef(last + 1, 1).Id, "the next chapter");

            new ProgressStore(_rig.Save).Load(out var saved);
            Debug.Log($"FULLGAME {width}x{height} chapters {first}-{last}: {saved.TotalSolved} solved in {moves} touches, {stories} stories, " +
                      $"slowest hint {slowestHint:0.00} s ({slowestAt}), smallest cell {smallest:0} points ({smallestAt}), {_problems.Count} problems\n" + string.Join("\n", _problems));
            Assert.AreEqual(total, saved.TotalSolved, "solved and saved");
            Assert.IsEmpty(_problems, string.Join("\n", _problems));
        }

        /// <summary>The colour legend is on every level: whole, on the screen and clear of the board.</summary>
        private void CheckLegend(string level)
        {
            var legend = _rig.Find<VisualElement>("legend");
            var recipes = legend.Query<Recipe>().ToList();
            if (recipes.Count != 4) _problems.Add(level + " has " + recipes.Count + " colour recipes");
            var screen = legend.panel.visualTree.worldBound;
            var board = _rig.Find<VisualElement>("boardArea").worldBound;
            foreach (var r in recipes)
                if (r.worldBound.width < 60 || r.worldBound.xMin < screen.xMin || r.worldBound.xMax > screen.xMax || r.worldBound.Overlaps(board)) _problems.Add($"{level}: the legend for {r.Result} is at {r.worldBound}");
        }

        /// <summary>One word may never break, and no line of the play screen may leave the picture.</summary>
        private void CheckLabels(string level)
        {
            foreach (string name in new[] { "playUndoText", "playRestartText", "playHintText", "playMoves" })
            {
                var label = _rig.Find<Label>(name);
                if (label == null) { _problems.Add(level + " has no " + name); continue; }
                if (label.layout.height > label.resolvedStyle.fontSize * 1.9f) _problems.Add($"{level} breaks '{label.text}'");
            }
        }

        // The board only. The interface is checked above.
        private void Picture(string name)
        {
            if (string.IsNullOrEmpty(_folder)) return;
            var camera = _rig.Board._stage.Camera;
            var target = RenderTexture.GetTemporary(393, 852, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var before = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = before;
            var flat = RenderTexture.GetTemporary(393, 852, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(target, flat);
            RenderTexture.active = flat;
            var texture = new Texture2D(393, 852, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 393, 852), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(flat);
            File.WriteAllBytes(Path.Combine(_folder, name + ".jpg"), texture.EncodeToJPG(85));
            UnityEngine.Object.Destroy(texture);
        }
    }
}
