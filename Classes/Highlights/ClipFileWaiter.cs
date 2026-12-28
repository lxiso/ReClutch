using System;
using System.Threading.Tasks;

namespace RePlays.Highlights {
    public readonly record struct FileSnapshot(bool Exists, long Size);

    // waits for the file of a save to be there and finished. libobs can report the path before the
    // file shows up, and the muxer keeps writing for a while after that. Gives up after a fixed
    // time; the result says which of the stages was not reached, so the caller never takes a file
    // that is still being written for a broken one
    public static class ClipFileWaiter {
        public const int TimeoutMs = 20000;
        public const int PollMs = 250;
        // how long a file that does not play has to stay the same before that is taken as an answer: whoever asked deletes it
        public const int UnreadableMs = 3000;

        // the size must be the same, and above zero, in two reads PollMs apart
        public static async Task<ClipFileInfo> WaitAsync(
            Func<FileSnapshot> snapshot, Func<double> probeDuration, Func<int, Task> delay, Func<long> elapsedMs) {
            long lastSize = -1, sameSince = 0;
            while (true) {
                var now = snapshot();
                if (now.Exists) {
                    if (now.Size > 0 && now.Size == lastSize) {
                        double duration = probeDuration();
                        // it can be gone by now (deleted, or moved by the user)
                        var after = snapshot();
                        if (!after.Exists) return new ClipFileInfo(false, 0, 0, false);
                        // it grew while it was read: what was measured is not the whole file
                        bool same = after.Size == now.Size;
                        if (same && (duration > 0 || elapsedMs() - sameSince >= UnreadableMs)) return new ClipFileInfo(true, after.Size, duration, true);
                        now = after;
                    }
                    if (now.Size != lastSize) sameSince = elapsedMs();
                    lastSize = now.Size;
                }
                else {
                    // disappeared while waiting: start the stability check over
                    lastSize = -1;
                }

                if (elapsedMs() >= TimeoutMs) {
                    return now.Exists
                        ? new ClipFileInfo(true, now.Size, 0, false)
                        : new ClipFileInfo(false, 0, 0, false);
                }
                await delay(PollMs);
            }
        }
    }
}
