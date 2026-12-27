using System;
using System.Collections.Generic;
using System.Threading;

namespace RePlays.Capture {
    // tells when a process ends, for the few processes the app cares about (the game that is recorded). The system wakes it at the
    // end of the process; nothing is asked meanwhile. Only a process that does not let itself be waited for (an anti-cheat may
    // refuse) is looked at from time to time.
    // open: a handle that is set when the process ends, or null when it cannot be had. isRunning: whether the process is there
    public sealed class ExitWatch {
        readonly Func<int, WaitHandle> open;
        readonly Func<int, bool> isRunning;
        readonly Action<int> exited;
        readonly TimeSpan poll;
        readonly object gate = new();
        readonly HashSet<int> watched = [];

        public ExitWatch(Func<int, WaitHandle> open, Func<int, bool> isRunning, Action<int> exited, TimeSpan? poll = null) {
            this.open = open;
            this.isRunning = isRunning;
            this.exited = exited;
            this.poll = poll ?? TimeSpan.FromSeconds(2);
        }

        // pid 0 is the desktop, which does not end. One already watched is not watched twice; one that ended already is told at once.
        // The answer comes on a thread of the pool
        public void Watch(int pid) {
            if (pid == 0) return;
            lock (gate) if (!watched.Add(pid)) return;
            var handle = open(pid);
            if (handle != null) {
                ThreadPool.RegisterWaitForSingleObject(handle, (_, _) => {
                    handle.Dispose();
                    Ended(pid);
                }, null, Timeout.Infinite, executeOnlyOnce: true);
                return;
            }
            Timer timer = null;
            timer = new Timer(_ => {
                if (isRunning(pid)) {
                    timer.Change(poll, Timeout.InfiniteTimeSpan);
                    return;
                }
                timer.Dispose();
                Ended(pid);
            }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }

        void Ended(int pid) {
            // forgotten before it is told: the system can give the number to another process
            lock (gate) watched.Remove(pid);
            exited(pid);
        }
    }
}
