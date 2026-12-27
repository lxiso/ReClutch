using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RePlays.Capture {
    public enum SettingsSource {
        // there is no file yet
        NoFile,
        File,
        // the file could not be used, these are the ones of the last time the application opened well
        LastGood,
        // the file could not be used and there is no other
        Defaults,
        // the file could not even be read, so nothing is known about it
        Unreadable,
    }

    // userSettings.json on the disk: read once when the application opens, written when something changes. A file that cannot
    // be used is kept under another name, and the copy made the last time it could be is used instead
    public sealed class SettingsStore<T> where T : class {
        static readonly int[] RetryAfterMs = [50, 150, 400];

        readonly IFileOps fs;
        readonly string path;
        readonly Func<JsonObject, T> parse;
        readonly Action<string> log;
        readonly object writing = new();
        string onDisk;

        // true while the file holds something that is not in memory and could not be put aside: it is never written over
        public bool Protected { get; private set; }

        public string LastGoodPath => path + ".last-good";

        public SettingsStore(IFileOps fs, string path, Func<JsonObject, T> parse, Action<string> log) {
            this.fs = fs;
            this.path = path;
            this.parse = parse;
            this.log = log;
        }

        // settings is null when there are none to use and the caller goes on with the defaults
        public SettingsSource Load(out T settings) {
            settings = null;
            Protected = false;
            if (!fs.Exists(path)) return SettingsSource.NoFile;
            try {
                string content = Read(path);
                settings = Parse(content);
                KeepAsLastGood(content);
                return SettingsSource.File;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                log("Could not read the settings: " + e.Message);
                Protected = true;
                return SettingsSource.Unreadable;
            }
            catch (Exception e) {
                log($"The settings cannot be used: {e.GetType().Name}: {e.Message}");
            }

            string aside = SettingsMigration.CorruptFileName(path, DateTime.Now);
            var kept = SettingsFiles.SetAside(fs, path, aside, log);
            if (kept == AsideResult.Failed) Protected = true;
            log(Protected ? $"They stay in {path} and are not written over" : $"They were kept as {aside}");

            try {
                if (fs.Exists(LastGoodPath)) {
                    settings = Parse(Read(LastGoodPath));
                    log("Using the settings of the last time the application opened");
                    return SettingsSource.LastGood;
                }
            }
            catch (Exception e) {
                log("The copy of the settings cannot be used either: " + e.Message);
            }
            settings = null;
            return SettingsSource.Defaults;
        }

        // serialize runs inside the lock, so that of two saves at the same time the last one on the disk is the newest
        public bool Write(Func<string> serialize) {
            lock (writing) {
                string content = SettingsFiles.Settled(serialize);
                if (content == onDisk && fs.Exists(path)) return true;
                if (!SettingsFiles.WriteAtomic(fs, path, content, log, durable: true)) return false;
                onDisk = content;
                return true;
            }
        }

        T Parse(string content) {
            // characters after the last bracket have been seen, on a disk that did not finish a write
            if (JsonNode.Parse(SettingsMigration.TrimTrailingJunk(content)) is not JsonObject root) throw new JsonException("the settings are not an object");
            // a section that is null is one that is not there: it gets its defaults
            foreach (string name in Names(root)) {
                if (root[name] is null) root.Remove(name);
            }
            return parse(root) ?? throw new JsonException("the settings are empty");
        }

        static string[] Names(JsonObject root) {
            var names = new string[root.Count];
            int i = 0;
            foreach (var pair in root) names[i++] = pair.Key;
            return names;
        }

        // another program (an antivirus, a backup) that has the file open lets go of it in a moment
        string Read(string file) {
            for (int attempt = 0; ; attempt++) {
                try {
                    return fs.ReadAllText(file);
                }
                catch (Exception e) when (attempt < RetryAfterMs.Length && (e is IOException or UnauthorizedAccessException)) {
                    System.Threading.Thread.Sleep(RetryAfterMs[attempt]);
                }
            }
        }

        void KeepAsLastGood(string content) {
            try {
                if (fs.Exists(LastGoodPath) && fs.ReadAllText(LastGoodPath) == content) return;
            }
            catch (Exception) {
                // it is written again below
            }
            SettingsFiles.WriteAtomic(fs, LastGoodPath, content, log, durable: true);
        }
    }
}
