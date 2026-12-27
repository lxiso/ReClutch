using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RePlays.Capture {
    public sealed record DetectedGame(string Title, bool ForceDisplayCapture, string Pattern);

    // the list of games that are recognized by their executable (Resources/detections/gameDetections.json): thousands of regular
    // expressions, and it is asked at every window that opens or comes to the front. Only what the search needs is kept of the
    // file, and an expression only runs when the path has a piece of text that it cannot match without
    public sealed class GameDetections {
        sealed record Entry(string Title, bool Force, string Pattern, string[] Needs);

        readonly Entry[] entries;

        GameDetections(Entry[] entries) => this.entries = entries;

        public static readonly GameDetections Empty = new([]);

        public int Count => entries.Length;

        // throws a JsonException when it is not the list, or has no game: with that one the app would recognize nothing
        public static GameDetections Parse(string json) {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("the game detections are not a list");
            var entries = new List<Entry>();
            foreach (var game in document.RootElement.EnumerateArray()) {
                string title = null;
                if (!game.TryGetProperty("game_detection", out var detections) || detections.ValueKind != JsonValueKind.Array) continue;
                foreach (var detection in detections.EnumerateArray()) {
                    string pattern = detection.TryGetProperty("gameexe", out var exe) && exe.ValueKind == JsonValueKind.String ? exe.GetString() : null;
                    if (string.IsNullOrEmpty(pattern)) continue;
                    title ??= game.TryGetProperty("title", out var name) ? name.ToString() : "";
                    bool force = detection.TryGetProperty("force_display_capture", out var forced) && forced.ValueKind == JsonValueKind.True;
                    entries.Add(new Entry(title, force, pattern, RequiredTexts(pattern)));
                }
            }
            if (entries.Count == 0) throw new JsonException("the list of games is empty");
            return new GameDetections(entries.ToArray());
        }

        // the first of the list that matches, or null. A path is searched as a whole; a name with no folder is compared with the last
        // part of each expression
        public DetectedGame Find(string executable) {
            string path = (executable ?? "").Replace('\\', '/');
            bool isName = path == Path.GetFileName(path);
            // letters that ignoring the case makes equal to an ascii one (the Turkish I, the Kelvin sign): every expression is tried
            bool plain = path.IndexOfAny(['\u0130', '\u0131', '\u212A']) < 0;
            foreach (var entry in entries) {
                try {
                    if (isName ? MatchesName(entry, path) : MatchesPath(entry, path, plain)) return new DetectedGame(entry.Title, entry.Force, entry.Pattern);
                }
                catch (RegexParseException) {
                    // one bad expression in the list does not hide the others
                }
            }
            return null;
        }

        static bool MatchesPath(Entry entry, string path, bool plain) {
            if (plain && entry.Needs != null) {
                bool possible = false;
                foreach (string text in entry.Needs) possible |= path.Contains(text, StringComparison.OrdinalIgnoreCase);
                if (!possible) return false;
            }
            return Regex.IsMatch(path, entry.Pattern, RegexOptions.IgnoreCase);
        }

        static bool MatchesName(Entry entry, string name) {
            foreach (string part in entry.Pattern.Split('|')) {
                if (part.Length > 0 && Regex.IsMatch(name, "^" + part.Split('/').Last() + "$", RegexOptions.IgnoreCase)) return true;
            }
            return false;
        }

        // for each alternative of the expression, the longest text that whatever it matches must have. Null when that cannot be
        // told, and then it always runs
        public static string[] RequiredTexts(string pattern) {
            // groups, classes and counts are rare in the list, and not worth being understood here
            if (pattern.IndexOfAny(['(', ')', '[', ']', '{', '}', '#']) >= 0) return null;
            var texts = new List<string>();
            string best = "", run = "";
            void EndRun() {
                if (run.Length > best.Length) best = run;
                run = "";
            }
            for (int i = 0; i <= pattern.Length; i++) {
                char c = i < pattern.Length ? pattern[i] : '|';
                if (c == '|') {
                    EndRun();
                    if (best.Length < 3) return null;
                    texts.Add(best);
                    best = "";
                    continue;
                }
                bool literal;
                if (c == '\\') {
                    if (++i == pattern.Length) return null;
                    c = pattern[i];
                    // \d, \b, \u0041... are not the letter
                    if (char.IsLetterOrDigit(c) || c == '_') return null;
                    literal = true;
                }
                else literal = c is not ('.' or '^' or '$' or '*' or '+' or '?');
                char next = i + 1 < pattern.Length ? pattern[i + 1] : '\0';
                // what comes before these may not be there at all; with a + it is there once, and may repeat
                bool optional = next is '*' or '?';
                if (literal && !optional && c < 128) {
                    run += c;
                    if (next == '+') EndRun();
                }
                else EndRun();
            }
            return texts.ToArray();
        }
    }
}
