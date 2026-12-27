using RePlays.Capture;
using RePlays.Web;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace RePlays.Tests {
    public sealed class DetectionListTests : IDisposable {
        readonly string dir = Directory.CreateTempSubdirectory("replays-lists-").FullName;
        readonly List<string> log = [];
        public void Dispose() => Directory.Delete(dir, true);

        string Write(string name, string text) {
            string path = Path.Combine(dir, name);
            File.WriteAllText(path, text);
            return path;
        }

        const string Good = "[{\"title\": \"Hades\", \"game_detection\": []}]";

        [Theory]
        [InlineData("<html>Sign in to the network</html>")]
        [InlineData("[{\"title\": \"Ha")]
        [InlineData("{\"message\": \"API rate limit exceeded\"}")]
        [InlineData("[]")]
        [InlineData("[1]")]
        [InlineData("")]
        [InlineData("\0\0\0\0")]
        public void What_is_not_a_list_is_left_for_the_one_that_came_with_the_application(string bad) {
            Assert.False(DetectionList.TryParse(bad, out _));
            var list = DetectionList.FirstUsable([Write("downloaded.json", bad), Write("bundled.json", Good)], log.Add);
            Assert.Equal("Hades", Assert.Single(list).GetProperty("title").GetString());
            Assert.Single(log);
        }

        [Fact]
        public void No_list_at_all_is_an_empty_one() => Assert.Empty(DetectionList.FirstUsable([Path.Combine(dir, "none.json")], log.Add));

        static string Repository() {
            var at = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(at.FullName, "RePlays.csproj"))) at = at.Parent;
            return at.FullName;
        }

        // one pattern that cannot be read ends the search, and no game after it is found
        [Fact]
        public void Every_pattern_of_the_list_of_games_can_be_read() {
            string file = Path.Combine(Repository(), "Resources", "detections", "gameDetections.json");
            Assert.True(DetectionList.TryParse(File.ReadAllText(file), out var games));
            var bad = new List<string>();
            foreach (var game in games) {
                foreach (var detection in game.GetProperty("game_detection").EnumerateArray()) {
                    if (!detection.TryGetProperty("gameexe", out var exe) || exe.GetString() is not { Length: > 0 } pattern) continue;
                    foreach (string p in pattern.Split('|').Select(p => "^" + p.Split('/').Last() + "$").Append(pattern)) {
                        try {
                            _ = new Regex(p);
                        }
                        catch (ArgumentException) {
                            bad.Add($"{game.GetProperty("title")}: {p}");
                        }
                    }
                }
            }
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        [Theory]
        [InlineData("https://replays.app/preload.html", true)]
        [InlineData("file:///app/ClientApp/build/index.html?t=1#/settings", true)]
        [InlineData("file:///app/ClientApp/build/../../secret.html", false)]
        [InlineData("file:///app/ClientApp/build-other/index.html", false)]
        [InlineData("file://server/app/ClientApp/build/index.html", false)]
        [InlineData("http://replays.app/", false)]
        [InlineData("https://replays.app.example.com/", false)]
        [InlineData("https://example.com/", false)]
        [InlineData("http://localhost:3000/", false)]
        [InlineData("about:blank", false)]
        [InlineData(null, false)]
        public void Only_the_pages_of_the_application_are_its_interface(string address, bool allowed) =>
            Assert.Equal(allowed, InterfaceSource.Allows(address, "/app/ClientApp/build/", development: false));

        [Fact]
        public void A_user_name_with_an_accent_and_a_space_is_the_same_folder() =>
            Assert.True(InterfaceSource.Allows("file:///home/Lu%C3%ADs%20S/build/index.html", "/home/Luís S/build", development: false));

        [Fact]
        public void Development_has_its_own_server() => Assert.True(InterfaceSource.Allows("http://localhost:3000/#/", "/app", development: true));
    }
}
