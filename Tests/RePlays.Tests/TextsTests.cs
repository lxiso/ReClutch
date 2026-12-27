using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RePlays.Identity;
using Xunit;

namespace RePlays.Tests {
    public class TextsTests {
        // Texts.T reads the language of the whole app, which the other tests expect in English: only this
        // flow sees another one
        private static readonly System.Threading.AsyncLocal<string> language = new();
        static TextsTests() => Texts.Language = () => language.Value ?? "en";

        private static string Root() {
            string root = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(root, "RePlays.csproj"))) root = Path.GetDirectoryName(root);
            return root;
        }

        private static List<string> Used(string pattern) => Directory
            .EnumerateFiles(Path.Combine(Root(), "Classes"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), pattern).Select(m => m.Groups[1].Value))
            .Distinct().ToList();

        [Fact]
        public void EveryTextOfTheAppIsInPortuguese() {
            var used = Used(@"\bT\(""([^""]+)""");
            Assert.True(used.Count > 40, "the texts were not found in the source");
            Assert.Empty(used.Where(t => !Texts.Portuguese.ContainsKey(t)));
            // the reasons go through T as a value, not as a literal
            var reasons = Used(@"ReplaySaveResult\.Fail\(""([^""]+)""").Concat(Used(@"new ClipPlan\(false, ""([^""]+)""")).ToList();
            Assert.True(reasons.Count > 5, "the reasons were not found in the source");
            Assert.Empty(reasons.Where(t => !Texts.Portuguese.ContainsKey(t)));
            Assert.Empty(Texts.Portuguese.Keys.Except(used).Except(reasons));
        }

        [Theory]
        [InlineData("pt-BR", "pt")]
        [InlineData("pt", "pt")]
        [InlineData("en-US", "en")]
        [InlineData("ru_RU", "ru")]
        [InlineData("ja-JP", "en")]
        [InlineData("", "en")]
        [InlineData(null, "en")]
        public void AFirstRunIsInTheLanguageOfTheSystem(string culture, string language) => Assert.Equal(language, Texts.LanguageOf(culture));

        [Fact]
        public void TheLanguagesAreTheOnesOfTheInterface() {
            string locales = Path.Combine(Root(), "ClientApp", "src", "internationalization", "locales");
            var files = Directory.EnumerateFiles(locales, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(x => x);
            Assert.Equal(files, Texts.Interface.OrderBy(x => x));
            Assert.Equal("pt", Texts.LanguageOf("ja-JP", "pt-BR"));
        }

        [Fact]
        public void ATranslationKeepsThePlaceholdersAndIsSafeInTheMessages() {
            static string Holes(string text) => string.Join(",", Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order());
            foreach (var (english, translated) in Texts.Portuguese) {
                Assert.Equal(Holes(english), Holes(translated));
                Assert.DoesNotContain('"', translated);
                Assert.DoesNotContain('\\', translated);
            }
        }

        [Fact]
        public void ATextFollowsTheLanguageAndFallsBackToEnglish() {
            Assert.Equal("Clip saved: 30 s", Texts.T("Clip saved: {0}", "30 s"));
            language.Value = "pt";
            Assert.Equal("Clipe salvo: 30 s", Texts.T("Clip saved: {0}", "30 s"));
            Assert.Equal("not in the table", Texts.T("not in the table"));
            language.Value = "de";
            Assert.Equal("Clip saved: 30 s", Texts.T("Clip saved: {0}", "30 s"));
        }
    }
}
