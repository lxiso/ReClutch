using RePlays.Capture;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace RePlays.Tests {
    public class GameDetectionsTests {
        static GameDetections List(params string[] patterns) =>
            GameDetections.Parse(JsonSerializer.Serialize(patterns.Select((p, i) => new { title = "Game " + i, game_detection = new[] { new { gameexe = p } } })));

        [Theory]
        [InlineData(@"/Foo/Bar\.exe", "/Foo/Bar.exe")]
        [InlineData(@"/steamapps/*/gish/gish\.exe", "/gish/gish.exe")]
        [InlineData(@"/aaa\.exe|/bbbb\.exe", "/aaa.exe;/bbbb.exe")]
        [InlineData(@"cs2\.exe$", "cs2.exe")]
        [InlineData(@"/Notepad+/x\.exe", "/Notepad")]
        [InlineData(@"/Café/LDC\.exe", "/LDC.exe")]
        public void What_a_match_must_have(string pattern, string texts) {
            Assert.Equal(texts.Split(';'), GameDetections.RequiredTexts(pattern));
        }

        [Theory]
        [InlineData(@"/foo(bar)?\.exe")]
        [InlineData(@"/foo[0-9]\.exe")]
        [InlineData(@"/foo\d\.exe")]
        [InlineData(@"/foobar\.exe|a.")]
        [InlineData(@"/foobar\")]
        public void An_expression_that_is_not_understood_always_runs(string pattern) {
            Assert.Null(GameDetections.RequiredTexts(pattern));
        }

        [Fact]
        public void The_first_that_matches_is_the_answer_whatever_the_case_and_the_slashes() {
            var list = List(@"/other\.exe", @"/Foo/Bar\.exe", @"/bar\.exe");
            Assert.Equal("Game 1", list.Find(@"D:\Games\FOO\bar.EXE").Title);
            Assert.Equal("Game 2", list.Find("D:/Games/bar.exe").Title);
            Assert.Null(list.Find("D:/Games/baz.exe"));
        }

        [Fact]
        public void A_name_with_no_folder_is_compared_with_the_last_part() {
            var list = List(@"/Foo/Bar\.exe|/Foo/Baz\.exe");
            Assert.NotNull(list.Find("baz.exe"));
            Assert.Null(list.Find("xbaz.exe"));
        }

        [Fact]
        public void One_bad_expression_does_not_hide_the_others() {
            Assert.Equal("Game 1", List("*(", @"/bar\.exe").Find("C:/bar.exe").Title);
        }

        [Fact]
        public void What_forces_the_screen_is_read() {
            Assert.True(GameDetections.Parse("""[{"title":"A","game_detection":[{"longname":"x"},{"gameexe":"cs2\\.exe$","force_display_capture":true}]}]""").Find("C:/cs2.exe").ForceDisplayCapture);
        }

        [Fact]
        public void Something_else_than_a_list_is_refused() {
            Assert.ThrowsAny<JsonException>(() => GameDetections.Parse("{}"));
            Assert.ThrowsAny<JsonException>(() => GameDetections.Parse("<html>"));
            Assert.ThrowsAny<JsonException>(() => GameDetections.Parse("[]"));
        }

        // the list the app ships, asked the way it was asked before (every expression, in order) and through the index
        [Fact]
        public void The_answers_for_the_real_list_are_the_same_as_trying_every_expression() {
            string file = RealList();
            string json = File.ReadAllText(file);
            var list = GameDetections.Parse(json);
            using var document = JsonDocument.Parse(json);
            var all = (from game in document.RootElement.EnumerateArray()
                       from d in game.GetProperty("game_detection").EnumerateArray()
                       where d.TryGetProperty("gameexe", out var e) && !string.IsNullOrEmpty(e.GetString())
                       select (Title: game.GetProperty("title").ToString(), Regex: new Regex(d.GetProperty("gameexe").GetString(), RegexOptions.IgnoreCase))).ToList();
            Assert.Equal(all.Count, list.Count);

            var paths = new List<string> { "C:/Program Files/Google/Chrome/Application/chrome.exe", "C:/Users/a/AppData/Local/Discord/app-1.0/Discord.exe", "D:/x/", "C:/a/\u0130\u212A.exe" };
            // a path made from one in every sixty expressions, and one that is almost it
            for (int i = 0; i < all.Count; i += 60) {
                string path = "D:/Library" + Regex.Unescape(all[i].Regex.ToString().Split('|')[0].Replace("*", "").Replace("$", ""));
                paths.Add(path.ToUpperInvariant());
                paths.Add(path.Replace(".exe", "2.exe", StringComparison.OrdinalIgnoreCase));
            }
            int found = 0;
            foreach (string path in paths) {
                string expected = all.FirstOrDefault(e => e.Regex.IsMatch(path)).Title;
                Assert.Equal(expected, list.Find(path)?.Title);
                if (expected != null) found++;
            }
            Assert.True(found > 80, $"only {found} of {paths.Count} paths are of a game");
        }

        static string RealList() {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent) {
                string file = Path.Combine(folder.FullName, "Resources", "detections", "gameDetections.json");
                if (File.Exists(file)) return file;
            }
            throw new FileNotFoundException("gameDetections.json");
        }
    }
}
