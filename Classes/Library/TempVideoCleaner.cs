using System;
using System.IO;

namespace RePlays.Library {
    // the leftovers of the temporary folder, deleted when the application opens. Only in the folder the application makes for
    // itself: the one of the settings is chosen by the user and may be any folder, with videos of theirs in it
    public static class TempVideoCleaner {
        public static int Clean(string ownFolder, string configuredFolder, string recordingsFolder, Action<string> log) {
            string own = Full(ownFolder);
            if (!Same(own, Full(configuredFolder))) {
                log("The temporary folder was chosen by the user, nothing in it is deleted");
                return 0;
            }
            string recordings = Full(recordingsFolder);
            if (Within(own, recordings) || Within(recordings, own)) {
                log("The temporary folder and the recordings folder are one inside the other, nothing is deleted");
                return 0;
            }
            if (!Directory.Exists(own)) return 0;
            // a link or a junction in its place: what it leads to was not made by the application
            if (File.GetAttributes(own).HasFlag(FileAttributes.ReparsePoint)) {
                log("The temporary folder is a link to another one, nothing is deleted");
                return 0;
            }

            int deleted = 0;
            // a link inside the folder is not followed: what it leads to is not temporary
            var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };
            foreach (string video in Directory.GetFiles(own, "*.mp4*", options)) {
                try {
                    File.Delete(video);
                    deleted++;
                }
                catch (Exception e) {
                    log($"Failed to delete the temporary video {video}: {e.Message}");
                }
            }
            return deleted;
        }

        static StringComparison Comparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        static string Full(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

        static bool Same(string a, string b) => string.Equals(a, b, Comparison);

        // the folder itself, or anything under it. A root ("D:\") keeps its separator
        static bool Within(string path, string folder) =>
            Same(path, folder) || path.StartsWith(Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar, Comparison);
    }
}
