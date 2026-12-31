using RePlays.Library;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace RePlays.Tests {
    public sealed class RecordingsFolderTests : IDisposable {
        readonly string root = Directory.CreateTempSubdirectory("replays-folder-").FullName.Replace('\\', '/');
        readonly List<string> notices = [];
        string configured;
        public void Dispose() => Directory.Delete(root, true);

        RecordingsFolder New(params string[] drives) => new(() => configured, () => root + "/default", () => drives, notices.Add);

        [Fact]
        public void The_folder_of_the_settings_is_made_and_used() {
            configured = root + "/mine";
            Assert.Equal(configured, New(Path.GetPathRoot(root)).Get());
            Assert.True(Directory.Exists(configured));
            Assert.Empty(notices);
        }

        [Fact]
        public void A_disk_that_is_not_there_is_told_once_and_the_setting_stays() {
            configured = "Q:\\Videos";
            var folder = New("C:\\");
            Assert.Equal(root + "/default", folder.Get());
            Assert.Equal(root + "/default", folder.Get());
            Assert.Equal("Q:\\Videos", configured);
            Assert.Single(notices);
            // another one chosen meanwhile is used at once
            configured = root + "/other";
            Assert.Equal(configured, folder.Get());
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void No_folder_at_all_is_the_default_one(string none) {
            configured = none;
            Assert.Equal(root + "/default", New("C:\\").Get());
        }

        [Fact]
        public void A_folder_that_cannot_be_made_is_the_default_one() {
            File.WriteAllText(root + "/file", "");
            configured = root + "/file/inside";
            Assert.Equal(root + "/default", New(Path.GetPathRoot(root)).Get());
        }

        [Fact]
        public void The_case_of_the_drive_letter_does_not_matter() {
            if (!OperatingSystem.IsWindows()) return;
            configured = char.ToLowerInvariant(root[0]) + root[1..] + "/mine";
            Assert.Equal(configured, New(Path.GetPathRoot(root).ToUpperInvariant()).Get());
        }
    }
}
