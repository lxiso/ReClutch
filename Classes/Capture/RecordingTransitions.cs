using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace RePlays.Capture {
    public enum RecordingState { Idle, Starting, Recording, Restarting, Stopping }

    // one change of the recording at a time. The game closing, its window changing size, the shortcut and the disk filling up
    // come from different threads, and two of them together left a recording that nothing would end, or ended one whose file
    // was still being closed
    public sealed class RecordingTransitions {
        readonly object sync = new();
        readonly Action<Exception> onError;
        RecordingState state = RecordingState.Idle;
        // completes when the stop that is running, or that a restart was asked for, is over
        TaskCompletionSource ending;
        // completes when the start that is running is over
        TaskCompletionSource starting;
        bool closed;

        public RecordingTransitions(Action<Exception> onError = null) {
            this.onError = onError ?? (_ => { });
        }

        public RecordingState State { get { lock (sync) return state; } }

        public bool TryBeginStart() {
            lock (sync) {
                if (closed || state != RecordingState.Idle) return false;
                state = RecordingState.Starting;
                starting = NewSignal();
                return true;
            }
        }

        public void EndStart(bool started) {
            lock (sync) {
                state = started ? RecordingState.Recording : RecordingState.Idle;
                starting?.SetResult();
                starting = null;
            }
        }

        public bool Closed { get { lock (sync) return closed; } }

        // the application is leaving: nothing starts from here on, and what is being recorded is ended. A start that is on its
        // way is waited for, since there is no file to end until it is over. False when it did not end within the limit
        public async Task<bool> CloseAsync(Func<Task> stop, TimeSpan limit) {
            Task start;
            lock (sync) {
                closed = true;
                start = starting?.Task ?? Task.CompletedTask;
            }
            var end = EndAsync();
            return await Task.WhenAny(end, Task.Delay(limit)) == end;

            async Task EndAsync() {
                await start;
                await StopAsync(stop);
            }
        }

        // it did not leave after all
        public void Reopen() {
            lock (sync) closed = false;
        }

        // stop: closes the file and ends the session. Whoever asks while it runs waits for the same one, and a restart that is
        // running ends in it instead of opening another file. False when there is nothing to stop
        public async Task<bool> StopAsync(Func<Task> stop) {
            Task wait = null;
            TaskCompletionSource mine = null;
            lock (sync) {
                switch (state) {
                    case RecordingState.Recording:
                        state = RecordingState.Stopping;
                        ending = mine = NewSignal();
                        break;
                    case RecordingState.Restarting:
                        ending ??= NewSignal();
                        wait = ending.Task;
                        break;
                    case RecordingState.Stopping:
                        wait = ending.Task;
                        break;
                    default:
                        return false;
                }
            }
            if (wait != null) await wait;
            else await RunStop(stop, mine);
            return true;
        }

        // close: ends the file that is open, false when it could not. open: begins the next one, false when it could not
        public async Task<bool> RestartAsync(Func<Task<bool>> close, Func<Task<bool>> open, Func<Task> stop) {
            lock (sync) {
                if (state != RecordingState.Recording) return false;
                state = RecordingState.Restarting;
            }
            bool restarted = await Guard(close);
            if (restarted && !StopWanted) restarted = await Guard(open);
            TaskCompletionSource signal;
            lock (sync) {
                if (restarted && ending == null) {
                    state = RecordingState.Recording;
                    return true;
                }
                // it was asked to stop meanwhile, or there is no file open: better ended than a recording of nothing
                state = RecordingState.Stopping;
                signal = ending ??= NewSignal();
            }
            await RunStop(stop, signal);
            return false;
        }

        bool StopWanted { get { lock (sync) return ending != null; } }

        async Task RunStop(Func<Task> stop, TaskCompletionSource signal) {
            try {
                await stop();
            }
            catch (Exception e) {
                onError(e);
            }
            finally {
                lock (sync) {
                    state = RecordingState.Idle;
                    ending = null;
                }
                signal.SetResult();
            }
        }

        async Task<bool> Guard(Func<Task<bool>> step) {
            try {
                return await step();
            }
            catch (Exception e) {
                onError(e);
                return false;
            }
        }

        static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public enum LostOutputAction { Restart, Stop, StopDiskFull }

    // what to do when the recording ends by itself (the disk is full, the encoder or the program that writes the file failed)
    public static class LostOutputPolicy {
        // the code libobs gives for a disk with no space. The writer of the file says only that it failed, so the space is looked at too
        public const long NoSpace = -7;
        const long LowBytes = 500L * 1024 * 1024;
        static readonly TimeSpan Again = TimeSpan.FromMinutes(2);

        // one new file is worth a try, two failures close to each other are not
        public static LostOutputAction Decide(long code, long? freeBytes, TimeSpan? sinceLast) {
            if (code == NoSpace || freeBytes < LowBytes) return LostOutputAction.StopDiskFull;
            return sinceLast < Again ? LostOutputAction.Stop : LostOutputAction.Restart;
        }
    }

    public static class ProcessLiveness {
        // a game whose anti-cheat does not let it be opened is running: not being allowed to ask is not an answer
        public static bool IsRunning(int pid) {
            try {
                using var process = Process.GetProcessById(pid);
                return !process.HasExited;
            }
            catch (ArgumentException) {
                return false;
            }
            catch (InvalidOperationException) {
                return false;
            }
            catch (Exception) {
                return true;
            }
        }
    }
}
