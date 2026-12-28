using RePlays.Library;
using System;
using System.IO;
using Xunit;

namespace RePlays.Tests {
    public sealed class TempVideoCleanerTests : IDisposable {
        readonly string root = Directory.CreateTempSubdirectory("replays-temp-").FullName;
        public void Dispose() => Directory.Delete(root, true);

        string Video(params string[] parts) {
            string path = Path.Combine(root, Path.Combine(parts));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "video");
            return path;
        }

        string At(string name) => Path.Combine(root, name);
        int Clean(string configured, string recordings) => TempVideoCleaner.Clean(At("own"), configured, recordings, _ => { });

        [Fact]
        public void The_leftovers_of_the_folder_of_the_application_go() {
            string left = Video("own", "sub", "a.mp4.tmp"), other = Video("own", "tool.exe");
            Assert.Equal(1, Clean(At("own") + Path.DirectorySeparatorChar, At("library")));
            Assert.False(File.Exists(left));
            Assert.True(File.Exists(other));
        }

        [Fact]
        public void A_folder_the_user_chose_keeps_its_videos() {
            string mine = Video("my videos", "holiday.mp4");
            Assert.Equal(0, Clean(At("my videos"), At("library")));
            Assert.True(File.Exists(mine));
        }

        [Fact]
        public void The_recordings_folder_chosen_as_the_temporary_one_keeps_its_recordings() {
            string session = Video("library", "CS2", "2026-ses.mp4");
            Assert.Equal(0, Clean(At("library"), At("library")));
            Assert.True(File.Exists(session));
        }

        [Theory]
        [InlineData("own")]
        [InlineData("own/library")]
        [InlineData("")]
        public void Recordings_in_or_around_the_folder_of_the_application_are_kept(string recordings) {
            string session = Video("own", "library", "2026-ses.mp4");
            Assert.Equal(0, Clean(At("own"), At(recordings)));
            Assert.True(File.Exists(session));
        }

        [Fact]
        public void A_link_is_not_followed() {
            string mine = Video("elsewhere", "holiday.mp4");
            Directory.CreateDirectory(At("own"));
            try {
                Directory.CreateSymbolicLink(Path.Combine(At("own"), "link"), At("elsewhere"));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                return; // Windows without the permission to make links
            }
            Assert.Equal(0, Clean(At("own"), At("library")));
            Assert.True(File.Exists(mine));
        }

        [Fact]
        public void The_folder_itself_being_a_link_keeps_what_it_leads_to() {
            string mine = Video("elsewhere", "holiday.mp4");
            try {
                Directory.CreateSymbolicLink(At("own"), At("elsewhere"));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                return; // Windows without the permission to make links
            }
            Assert.Equal(0, Clean(At("own"), At("library")));
            Assert.True(File.Exists(mine));
        }

        [Fact]
        public void A_folder_that_does_not_exist_is_nothing_to_clean() => Assert.Equal(0, Clean(At("own"), At("library")));
    }
}
