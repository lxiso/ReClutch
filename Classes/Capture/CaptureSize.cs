using System;
using System.Threading.Tasks;

namespace RePlays.Capture {
    public readonly record struct FrameSize(int Width, int Height);

    // the video of a recording is opened with the size the window of the game has at that moment, and keeps it until the end.
    // A game that changes its size while the recording is being prepared (it opens small and goes to full screen a few seconds
    // later) tells nobody who listens, so the size is looked at again before and after the file is opened
    public static class CaptureSize {
        const int SettleMs = 500;
        const int MaxReadings = 10;

        // below this a window is still opening (see GetValidWindowSize)
        const int SmallestSum = 1120;

        public static bool Differs(FrameSize opened, FrameSize now, Func<FrameSize, bool> accepted) =>
            now != opened && now.Width > 1 && now.Height > 1 && now.Width + now.Height >= SmallestSum && accepted(now);

        // whether the window has another size than the one the video was opened with. A window that is still changing is waited
        // for, so that one change does not make a file for each size on the way
        public static async Task<bool> ChangedAsync(FrameSize opened, Func<FrameSize> read, Func<FrameSize, bool> accepted, Func<int, Task> delay) {
            var now = read();
            if (now == opened) return false;
            for (int i = 0; i < MaxReadings; i++) {
                await delay(SettleMs);
                var next = read();
                if (next == now) break;
                now = next;
            }
            return Differs(opened, now, accepted);
        }

        // prepares a recording again while the size changes during its preparation. prepare is told whether it may still give up
        // because of the size: the last time it may not, since a cut picture is better than no recording
        public static async Task<bool> PrepareAsync(int tries, Func<bool, Task<(bool Started, bool SizeChanged)>> prepare) {
            for (int left = tries - 1; ; left--) {
                var (started, sizeChanged) = await prepare(left > 0);
                if (started || !sizeChanged || left <= 0) return started;
            }
        }
    }
}
