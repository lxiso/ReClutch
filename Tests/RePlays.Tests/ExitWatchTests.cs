using RePlays.Capture;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using Xunit;

namespace RePlays.Tests {
    public class ExitWatchTests {
        static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);

        [Fact]
        public void It_is_told_once_when_the_process_ends_and_nothing_is_asked_before() {
            var end = new ManualResetEvent(false);
            var told = new BlockingCollection<int>();
            var watch = new ExitWatch(_ => end, _ => throw new InvalidOperationException("asked"), told.Add);
            watch.Watch(7);
            watch.Watch(7);
            Assert.False(told.TryTake(out _, 100));
            end.Set();
            Assert.True(told.TryTake(out int pid, Soon));
            Assert.Equal(7, pid);
            Assert.False(told.TryTake(out _, 100));
        }

        [Fact]
        public void One_that_ended_already_is_told() {
            var told = new BlockingCollection<int>();
            new ExitWatch(_ => new ManualResetEvent(true), _ => true, told.Add).Watch(7);
            Assert.True(told.TryTake(out _, Soon));
        }

        [Fact]
        public void One_that_refuses_is_looked_at_until_it_ends() {
            var told = new BlockingCollection<int>();
            int looks = 0;
            new ExitWatch(_ => null, _ => Interlocked.Increment(ref looks) < 4, told.Add, TimeSpan.FromMilliseconds(10)).Watch(7);
            Assert.True(told.TryTake(out _, Soon));
            Assert.Equal(4, looks);
        }

        [Fact]
        public void The_same_number_can_be_watched_again_after_it_ended() {
            var told = new BlockingCollection<int>();
            var watch = new ExitWatch(_ => new ManualResetEvent(true), _ => true, told.Add);
            watch.Watch(7);
            Assert.True(told.TryTake(out _, Soon));
            watch.Watch(7);
            Assert.True(told.TryTake(out _, Soon));
        }

        [Fact]
        public void The_desktop_is_not_a_process() {
            new ExitWatch(_ => throw new InvalidOperationException(), _ => throw new InvalidOperationException(), _ => { }).Watch(0);
        }

        [Fact]
        public void A_real_process_that_is_closed_is_told() {
            var info = OperatingSystem.IsWindows() ? new ProcessStartInfo("ping", "-n 60 127.0.0.1") : new ProcessStartInfo("sleep", "60");
            info.RedirectStandardOutput = true;
            info.CreateNoWindow = true;
            using var process = Process.Start(info);
            var told = new BlockingCollection<int>();
            var watch = new ExitWatch(_ => null, ProcessLiveness.IsRunning, told.Add, TimeSpan.FromMilliseconds(50));
            watch.Watch(process.Id);
            Assert.False(told.TryTake(out _, 200));
            process.Kill();
            Assert.True(told.TryTake(out int ended, Soon));
            Assert.Equal(process.Id, ended);
        }
    }
}
