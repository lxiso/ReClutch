using RePlays.Capture;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Xunit;

namespace RePlays.Tests {
    public class RecordingTransitionsTests {
        readonly List<Exception> errors = [];
        readonly RecordingTransitions transitions;
        // the recorder: how many files are open, and how many sessions were ended
        int open = 1, ended;

        public RecordingTransitionsTests() {
            transitions = new RecordingTransitions(errors.Add);
            Assert.True(transitions.TryBeginStart());
            transitions.EndStart(true);
        }

        Task Stop() {
            open = 0;
            ended++;
            return Task.CompletedTask;
        }

        [Fact]
        public async Task A_game_that_closes_while_the_old_file_is_closing_leaves_no_recording_behind() {
            var closing = new TaskCompletionSource<bool>();
            var restart = transitions.RestartAsync(async () => { await closing.Task; open = 0; return true; }, () => { open = 1; return Task.FromResult(true); }, Stop);
            var stop = transitions.StopAsync(Stop);
            Assert.False(stop.IsCompleted);
            closing.SetResult(true);
            Assert.False(await restart);
            Assert.True(await stop);
            Assert.Equal((0, 1), (open, ended));
            Assert.Equal(RecordingState.Idle, transitions.State);
        }

        [Fact]
        public async Task A_game_that_closes_while_the_next_file_opens_ends_that_one() {
            var opening = new TaskCompletionSource<bool>();
            var restart = transitions.RestartAsync(() => Task.FromResult(true), async () => { bool ok = await opening.Task; open = 1; return ok; }, Stop);
            var stop = transitions.StopAsync(Stop);
            opening.SetResult(true);
            Assert.False(await restart);
            await stop;
            Assert.Equal((0, 1), (open, ended));
        }

        [Fact]
        public async Task Two_stops_are_one_and_the_second_waits_for_the_file_to_close() {
            var closing = new TaskCompletionSource();
            var first = transitions.StopAsync(async () => { await closing.Task; await Stop(); });
            var second = transitions.StopAsync(Stop);
            Assert.False(second.IsCompleted);
            Assert.False(transitions.TryBeginStart());
            closing.SetResult();
            await Task.WhenAll(first, second);
            Assert.Equal(1, ended);
            Assert.True(transitions.TryBeginStart());
        }

        [Fact]
        public async Task A_restart_during_a_stop_does_nothing() {
            var closing = new TaskCompletionSource();
            var stop = transitions.StopAsync(() => closing.Task);
            Assert.False(await transitions.RestartAsync(() => throw new Exception("not here"), null, null));
            closing.SetResult();
            await stop;
            Assert.Empty(errors);
        }

        [Fact]
        public async Task A_restart_that_works_goes_on_recording() {
            Assert.True(await transitions.RestartAsync(() => Task.FromResult(true), () => Task.FromResult(true), Stop));
            Assert.Equal(RecordingState.Recording, transitions.State);
            Assert.Equal(0, ended);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public async Task A_restart_that_fails_ends_the_session(bool closed, bool opened) {
            Assert.False(await transitions.RestartAsync(() => Task.FromResult(closed), () => Task.FromResult(opened), Stop));
            Assert.Equal(1, ended);
            Assert.Equal(RecordingState.Idle, transitions.State);
        }

        [Fact]
        public async Task An_error_never_leaves_it_stuck() {
            Assert.True(await transitions.StopAsync(() => throw new InvalidOperationException()));
            Assert.Single(errors);
            Assert.True(transitions.TryBeginStart());
            transitions.EndStart(true);
            Assert.False(await transitions.RestartAsync(() => throw new InvalidOperationException(), null, Stop));
            Assert.Equal(RecordingState.Idle, transitions.State);
            Assert.False(await transitions.StopAsync(Stop));
        }

        [Fact]
        public async Task Leaving_ends_the_recording_and_nothing_starts_after_it() {
            Assert.True(await transitions.CloseAsync(Stop, TimeSpan.FromSeconds(30)));
            Assert.Equal((0, 1), (open, ended));
            Assert.False(transitions.TryBeginStart());
            // with nothing to end it does not wait
            Assert.True(await transitions.CloseAsync(Stop, TimeSpan.FromSeconds(30)));
            Assert.Equal(1, ended);
            transitions.Reopen();
            Assert.True(transitions.TryBeginStart());
        }

        [Fact]
        public async Task Leaving_waits_for_a_start_that_is_on_its_way() {
            await transitions.StopAsync(Stop);
            Assert.True(transitions.TryBeginStart());
            var leaving = transitions.CloseAsync(Stop, TimeSpan.FromSeconds(30));
            Assert.False(leaving.IsCompleted);
            transitions.EndStart(true);
            Assert.True(await leaving);
            Assert.Equal(2, ended);
        }

        [Fact]
        public async Task Leaving_does_not_wait_forever_for_a_recorder_that_hangs() {
            Assert.False(await transitions.CloseAsync(() => new TaskCompletionSource().Task, TimeSpan.FromMilliseconds(50)));
        }

        [Fact]
        public void A_lost_output_is_tried_again_once_and_never_on_a_full_disk() {
            long plenty = 50L * 1024 * 1024 * 1024;
            Assert.Equal(LostOutputAction.Restart, LostOutputPolicy.Decide(-4, plenty, null));
            Assert.Equal(LostOutputAction.Restart, LostOutputPolicy.Decide(-8, null, TimeSpan.FromMinutes(10)));
            Assert.Equal(LostOutputAction.Stop, LostOutputPolicy.Decide(-4, plenty, TimeSpan.FromSeconds(5)));
            Assert.Equal(LostOutputAction.StopDiskFull, LostOutputPolicy.Decide(-4, 1024, null));
            Assert.Equal(LostOutputAction.StopDiskFull, LostOutputPolicy.Decide(LostOutputPolicy.NoSpace, plenty, null));
        }

        [Fact]
        public void A_process_is_running_until_it_ends() {
            using var process = Process.Start(new ProcessStartInfo("dotnet", "--version") { RedirectStandardOutput = true });
            int pid = process.Id;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.False(ProcessLiveness.IsRunning(pid));
            Assert.True(ProcessLiveness.IsRunning(Environment.ProcessId));
        }
    }
}
