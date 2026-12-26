using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PrismPulse.Meta
{
    public enum LoadOutcome : byte
    {
        /// <summary>No save yet.</summary>
        New,
        Loaded,
        /// <summary>The main file was damaged or missing, and an older or half-moved copy was used.</summary>
        Recovered,
        /// <summary>Files exist, but none could be read. They are kept next to the new save as *.damaged.</summary>
        Lost
    }

    /// <summary>
    /// Keeps the progress on disk. A save is written completely to a second file first and then moved into place,
    /// and the previous save stays as a backup, so a crash at any moment leaves at least one good copy.
    /// </summary>
    public sealed class ProgressStore
    {
        private readonly string _main;
        private readonly string _temp;
        private readonly string _backup;
        private long _revision;
        private bool _mainIsGood;

        /// <param name="path">For example Path.Combine(Application.persistentDataPath, "progress.json").</param>
        public ProgressStore(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("A path is needed", nameof(path));
            _main = path;
            _temp = path + ".new";
            _backup = path + ".bak";
        }

        public LoadOutcome Load(out PlayerProgress progress)
        {
            progress = null;
            bool any = false;
            string used = null;
            _revision = 0;
            _mainIsGood = false;
            // The newest complete copy wins. On a tie the main file, which is read first, stays.
            foreach (string file in new[] { _main, _temp, _backup })
            {
                if (!Exists(file)) continue;
                any = true;
                if (!TryRead(file, out var candidate, out long revision)) continue;
                if (file == _main) _mainIsGood = true;
                if (progress != null && revision <= _revision) continue;
                progress = candidate;
                _revision = revision;
                used = file;
            }
            if (progress != null) return used == _main ? LoadOutcome.Loaded : LoadOutcome.Recovered;
            progress = new PlayerProgress();
            if (!any) return LoadOutcome.New;
            KeepDamaged(_main);
            KeepDamaged(_backup);
            return LoadOutcome.Lost;
        }

        /// <summary>Write the progress. Returns false if the disk refused; the last good save is still there then.</summary>
        public bool Save(PlayerProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            try
            {
                string folder = Path.GetDirectoryName(_main);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                var data = progress.ToData();
                data["revision"] = (double)(_revision + 1);
                byte[] bytes = Encoding.UTF8.GetBytes(Json.Write(data));
                using (var stream = new FileStream(_temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(_main))
                {
                    // Never let a damaged main file push out a good backup.
                    if (_mainIsGood) { File.Delete(_backup); File.Move(_main, _backup); }
                    else File.Delete(_main);
                }
                File.Move(_temp, _main);
                _mainIsGood = true;
                _revision++;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static bool Exists(string file) { try { return File.Exists(file); } catch (IOException) { return false; } }

        private static bool TryRead(string file, out PlayerProgress progress, out long revision)
        {
            progress = null;
            revision = 0;
            try
            {
                if (!(Json.Read(File.ReadAllText(file, Encoding.UTF8)) is Dictionary<string, object> data)) return false;
                if (Json.Int(data, "version", 0) < 1 || !(Json.Get(data, "levels") is Dictionary<string, object>)) return false;
                progress = PlayerProgress.FromData(data);
                revision = (long)Json.Number(data, "revision", 0);
                return true;
            }
            catch (FormatException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static void KeepDamaged(string file)
        {
            try { if (File.Exists(file)) { File.Delete(file + ".damaged"); File.Move(file, file + ".damaged"); } }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
