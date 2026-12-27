using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RePlays.Library {
    // the replays that were saved to be cut and never were, because the application or the computer went down in between. What
    // the user asked to keep is in them, so the ones that play go to the library whole
    public static class StagedReplays {
        // one that does not play is kept for a while, in case it is what reads it that fails
        static readonly TimeSpan KeepBroken = TimeSpan.FromDays(7);

        // read before anything records, so that a replay of now is never among them
        public static IReadOnlyList<string> Find(string staging) =>
            Directory.Exists(staging)
                ? new DirectoryInfo(staging).GetFiles().Where(f => !f.Attributes.HasFlag(FileAttributes.ReparsePoint)).Select(f => f.FullName).ToList()
                : [];

        // durationOf: seconds, zero when the file does not play. Returns where the recovered ones are now
        public static IReadOnlyList<string> Recover(IEnumerable<string> files, string folder, Func<string, double> durationOf, DateTime nowUtc, Action<string> log) {
            var recovered = new List<string>();
            foreach (string file in files) {
                try {
                    var info = new FileInfo(file);
                    if (!info.Exists) continue;
                    if (info.Length > 0 && durationOf(file) > 0) {
                        Directory.CreateDirectory(folder);
                        string target = FreeName(folder, file);
                        File.Move(file, target);
                        recovered.Add(target);
                        log($"Recovered a replay that was not cut: {target}");
                    }
                    else if (info.Length == 0 || nowUtc - info.LastWriteTimeUtc > KeepBroken) File.Delete(file);
                    else log($"A replay that was not cut does not play, kept for now: {file}");
                }
                catch (Exception e) {
                    log($"Could not recover the replay {file}: {e.Message}");
                }
            }
            return recovered;
        }

        // 2026-12-15 20-11-03-stg.mp4 -> 2026-12-15 20-11-03-ses.mp4, never over a file that is there
        static string FreeName(string folder, string file) {
            string name = Path.GetFileNameWithoutExtension(file), extension = Path.GetExtension(file);
            if (name.EndsWith("-stg", StringComparison.Ordinal)) name = name[..^4];
            string target = Path.Combine(folder, name + "-ses" + extension);
            for (int n = 2; File.Exists(target); n++) target = Path.Combine(folder, $"{name}_{n}-ses{extension}");
            return target;
        }
    }
}
