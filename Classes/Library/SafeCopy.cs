using System;
using System.IO;

namespace RePlays.Library {
    // a copy that is only seen under its name when it is whole: a disk that fills up, or one that is pulled out, does not leave
    // half a video that looks like the real one and keeps the next try from working
    public static class SafeCopy {
        public static void Copy(string source, string target, Action<int> percent = null) {
            if (File.Exists(target)) throw new IOException("There is already a file with that name: " + target);
            string partial = target + ".part";
            try {
                using (var from = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var to = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None)) {
                    byte[] buffer = new byte[1024 * 1024];
                    var progress = new PercentSteps(percent);
                    long done = 0;
                    int read;
                    while ((read = from.Read(buffer, 0, buffer.Length)) > 0) {
                        to.Write(buffer, 0, read);
                        progress.Report(done += read, from.Length);
                    }
                    to.Flush(flushToDisk: true);
                }
                File.Move(partial, target);
            }
            catch (Exception) {
                try {
                    File.Delete(partial);
                }
                catch (Exception) {
                    // what stopped the copy is what the caller is told
                }
                throw;
            }
        }
    }

    // tells of a progress only when the number on screen changes: every piece of a video of gigabytes is a message to the window
    public sealed class PercentSteps(Action<int> report) {
        int last = -1;

        public void Report(long done, long total) {
            int now = total <= 0 ? 0 : (int)Math.Clamp(done * 100.0 / total, 0, 100);
            if (now == last) return;
            last = now;
            report?.Invoke(now);
        }
    }
}
