using System;
using System.Diagnostics;

namespace RePlays.Capture {
    // the tools the app runs (ffmpeg, ffprobe) work after the game that may be open: with the processor free they are as fast as ever
    public static class BackgroundTool {
        public static void Yield(Process process) {
            try {
                process.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (Exception) {
                // it ended already, or the system does not allow it: it runs as it is
            }
        }
    }
}
