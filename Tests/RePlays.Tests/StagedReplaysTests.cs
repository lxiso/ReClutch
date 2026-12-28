using RePlays.Library;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace RePlays.Tests {
    public sealed class StagedReplaysTests : IDisposable {
        readonly string root = Directory.CreateTempSubdirectory("staged").FullName;
        string Staging => Path.Combine(root, ".staging");
        string Folder => Path.Combine(root, "Recovered");

        public StagedReplaysTests() => Directory.CreateDirectory(Staging);
        public void Dispose() => Directory.Delete(root, true);

        string File_(string name, string content = "video", int daysOld = 0) {
            string path = Path.Combine(Staging, name);
            File.WriteAllText(path, content);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-daysOld));
            return path;
        }

        string[] Recover(double duration) =>
            StagedReplays.Recover(StagedReplays.Find(Staging), Folder, _ => duration, DateTime.UtcNow, _ => { }).Select(Path.GetFileName).ToArray();

        [Fact]
        public void A_replay_that_was_not_cut_goes_to_the_library() {
            string file = File_("2026-12-15 20-11-03-stg.mp4");
            Assert.Equal(["2026-12-15 20-11-03-ses.mp4"], Recover(30));
            Assert.False(File.Exists(file));
            Assert.Equal("video", File.ReadAllText(Path.Combine(Folder, "2026-12-15 20-11-03-ses.mp4")));
        }

        [Fact]
        public void It_never_replaces_a_file_that_is_there() {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "a-ses.mp4"), "other");
            File_("a-stg.mp4");
            Assert.Equal(["a_2-ses.mp4"], Recover(30));
            Assert.Equal("other", File.ReadAllText(Path.Combine(Folder, "a-ses.mp4")));
        }

        [Fact]
        public void One_that_does_not_play_is_deleted_only_when_empty_or_old() {
            string recent = File_("recent-stg.mp4"), old = File_("old-stg.mp4", daysOld: 8), empty = File_("empty-stg.mp4", "");
            Assert.Empty(Recover(0));
            Assert.Equal((true, false, false), (File.Exists(recent), File.Exists(old), File.Exists(empty)));
        }

        [Fact]
        public void A_file_that_fails_does_not_keep_the_others() {
            File_("a-stg.mp4");
            File_("b-stg.mp4");
            var recovered = StagedReplays.Recover(StagedReplays.Find(Staging), Folder, f => f.EndsWith("a-stg.mp4") ? throw new IOException() : 5, DateTime.UtcNow, _ => { });
            Assert.Single(recovered);
            Assert.True(File.Exists(Path.Combine(Staging, "a-stg.mp4")));
        }

        [Theory]
        [InlineData("notes.txt")]
        [InlineData("holiday.mp4")]
        [InlineData("notes-stg.txt")]
        public void What_the_application_did_not_save_there_is_left_alone(string name) {
            string old = File_(name, daysOld: 30);
            Assert.Empty(Recover(0));
            Assert.Empty(Recover(30));
            File.WriteAllText(old, "");
            Assert.Empty(Recover(0));
            Assert.True(File.Exists(old));
        }

        // libobs does this when the name is taken
        [Fact]
        public void The_second_replay_of_the_same_second_is_recovered_too() {
            File_("2026-12-15 20-11-03-stg (2).mp4");
            Assert.Equal(["2026-12-15 20-11-03 (2)-ses.mp4"], Recover(30));
        }

        [Fact]
        public void A_link_in_the_place_of_the_folder_is_not_followed() {
            File_("a-stg.mp4");
            string link = Path.Combine(root, "link");
            try {
                Directory.CreateSymbolicLink(link, Staging);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                return; // Windows without the permission to make links
            }
            Assert.Empty(StagedReplays.Find(link));
        }

        [Fact]
        public void No_folder_is_nothing_to_recover() => Assert.Empty(StagedReplays.Find(Path.Combine(root, "none")));
    }
}
