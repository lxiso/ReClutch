using RePlays.Library;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace RePlays.Tests {
    public sealed class SafeCopyTests : IDisposable {
        readonly string root = Directory.CreateTempSubdirectory("copy").FullName;
        string Source => Path.Combine(root, "a.mp4");
        string Target => Path.Combine(root, "b.mp4");

        public SafeCopyTests() => File.WriteAllBytes(Source, Enumerable.Range(0, 3_000_000).Select(i => (byte)i).ToArray());
        public void Dispose() => Directory.Delete(root, true);

        [Fact]
        public void The_copy_is_whole() {
            var seen = new List<int>();
            SafeCopy.Copy(Source, Target, seen.Add);
            Assert.Equal(File.ReadAllBytes(Source), File.ReadAllBytes(Target));
            Assert.Equal([34, 69, 100], seen);
            Assert.Equal(2, Directory.GetFiles(root).Length);
        }

        [Fact]
        public void A_copy_that_stops_leaves_nothing_and_can_be_tried_again() {
            Assert.Throws<IOException>(() => SafeCopy.Copy(Source, Target, _ => throw new IOException("full")));
            Assert.Equal([Source], Directory.GetFiles(root));
            SafeCopy.Copy(Source, Target);
            Assert.True(File.Exists(Target));
        }

        [Fact]
        public void A_file_that_is_there_is_not_replaced() {
            File.WriteAllText(Target, "other");
            Assert.Throws<IOException>(() => SafeCopy.Copy(Source, Target));
            Assert.Equal("other", File.ReadAllText(Target));
        }

        [Fact]
        public void Progress_is_told_once_for_each_number_also_above_two_gigabytes() {
            var seen = new List<int>();
            var steps = new PercentSteps(seen.Add);
            const long total = 5_000_000_000;
            for (long done = 0; done <= total; done += 1_000_000) steps.Report(done, total);
            Assert.Equal(Enumerable.Range(0, 101), seen);
        }
    }
}
