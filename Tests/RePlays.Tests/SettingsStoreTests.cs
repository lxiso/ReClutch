using RePlays.Capture;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;

namespace RePlays.Tests {
    public sealed class SettingsStoreTests : IDisposable {
        sealed class Shape {
            public string Folder { get; set; } = "default";
            public List<int> Numbers { get; set; } = [];
        }

        readonly string dir = Directory.CreateTempSubdirectory("replays-settings-").FullName;
        readonly List<string> log = [];
        string File1 => Path.Combine(dir, "userSettings.json");
        public void Dispose() => Directory.Delete(dir, true);

        SettingsStore<Shape> Open(IFileOps fs = null) => new(fs ?? DiskFileOps.Instance, File1, (JsonObject root) => root.Deserialize<Shape>(), log.Add);
        string[] Aside() => Directory.GetFiles(dir, "*.corrupt-*");

        [Fact]
        public void No_file_is_a_new_install() {
            Assert.Equal(SettingsSource.NoFile, Open().Load(out var settings));
            Assert.Null(settings);
        }

        [Theory]
        [InlineData("\0\0\0\0\0\0\0\0")]
        [InlineData("")]
        [InlineData("{\"Folder\": \"D:/Vid")]
        [InlineData("[1, 2]")]
        [InlineData("null")]
        [InlineData("{\"Folder\": {\"a\": 1}}")]
        public void A_damaged_file_gives_the_settings_of_the_last_time_and_is_kept(string damaged) {
            File.WriteAllText(File1, "{\"Folder\": \"D:/Videos\"}");
            Assert.Equal(SettingsSource.File, Open().Load(out _));
            File.WriteAllText(File1, damaged);

            var store = Open();
            Assert.Equal(SettingsSource.LastGood, store.Load(out var settings));
            Assert.Equal("D:/Videos", settings.Folder);
            Assert.Equal(damaged, File.ReadAllText(Assert.Single(Aside())));
            Assert.False(store.Protected);
            Assert.True(store.Write(() => JsonSerializer.Serialize(settings)));
            Assert.Equal(SettingsSource.File, Open().Load(out _));
        }

        [Fact]
        public void A_damaged_file_with_no_copy_gives_the_defaults() {
            File.WriteAllText(File1, "{");
            Assert.Equal(SettingsSource.Defaults, Open().Load(out var settings));
            Assert.Null(settings);
            Assert.Single(Aside());
        }

        [Fact]
        public void A_section_that_is_null_gets_its_defaults() {
            File.WriteAllText(File1, "{\"Folder\": null, \"Numbers\": [3]}");
            Assert.Equal(SettingsSource.File, Open().Load(out var settings));
            Assert.Equal("default", settings.Folder);
            Assert.Equal([3], settings.Numbers);
        }

        sealed class BusyFs(int times) : IFileOps {
            int left = times;
            readonly IFileOps disk = DiskFileOps.Instance;
            public bool Exists(string path) => disk.Exists(path);
            public string ReadAllText(string path) => left-- > 0 ? throw new IOException("in use") : disk.ReadAllText(path);
            public void WriteAllText(string path, string content) => disk.WriteAllText(path, content);
            public void Move(string source, string destination, bool overwrite) => disk.Move(source, destination, overwrite);
            public void Replace(string source, string destination) => disk.Replace(source, destination);
            public void Copy(string source, string destination, bool overwrite) => disk.Copy(source, destination, overwrite);
            public void Delete(string path) => disk.Delete(path);
        }

        [Fact]
        public void A_file_in_use_for_a_moment_is_read_again() {
            File.WriteAllText(File1, "{\"Folder\": \"D:/Videos\"}");
            Assert.Equal(SettingsSource.File, Open(new BusyFs(2)).Load(out var settings));
            Assert.Equal("D:/Videos", settings.Folder);
        }

        [Fact]
        public void A_file_that_stays_in_use_is_never_written_over() {
            File.WriteAllText(File1, "{\"Folder\": \"D:/Videos\"}");
            var store = Open(new BusyFs(100));
            Assert.Equal(SettingsSource.Unreadable, store.Load(out _));
            Assert.True(store.Protected);
            Assert.Empty(Aside());
        }

        [Fact]
        public void The_same_settings_are_not_written_twice() {
            var store = Open();
            Assert.True(store.Write(() => "{}"));
            var first = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(File1, first);
            Assert.True(store.Write(() => "{}"));
            Assert.Equal(first, File.GetLastWriteTimeUtc(File1));
            Assert.True(store.Write(() => "{\"Folder\": \"x\"}"));
            Assert.NotEqual(first, File.GetLastWriteTimeUtc(File1));
        }

        [Fact]
        public async Task Saves_at_the_same_time_leave_the_newest_and_a_whole_file() {
            var shape = new Shape();
            var store = Open();
            int next = 0;
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => {
                for (int i = 0; i < 10; i++) {
                    lock (shape) shape.Numbers.Add(++next);
                    Assert.True(store.Write(() => {
                        lock (shape) return JsonSerializer.Serialize(shape);
                    }));
                }
            })));
            Assert.Equal(80, JsonSerializer.Deserialize<Shape>(File.ReadAllText(File1)).Numbers.Count);
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }

        [Fact]
        public void A_list_that_changes_meanwhile_is_read_again() {
            int calls = 0;
            Assert.Equal("ok", SettingsFiles.Settled(() => ++calls < 3 ? throw new InvalidOperationException() : "ok"));
        }
    }
}
