using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RePlays.Capture {
    // the lists that say which programs are games. They come from the internet, so what arrives (the sign-in page of a hotel, half
    // a file) is only used, and only kept on the disk, when it is a list
    public static class DetectionList {
        public static bool TryParse(string text, out JsonElement[] list) {
            list = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            try {
                var root = JsonDocument.Parse(text).RootElement;
                if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return false;
                var entries = root.EnumerateArray().ToArray();
                if (!entries.All(e => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("title", out _))) return false;
                list = entries;
                return true;
            }
            catch (JsonException) {
                return false;
            }
        }

        // the first of the files that holds a list: the one downloaded last, then the one that came with the application
        public static JsonElement[] FirstUsable(IEnumerable<string> paths, Action<string> log) {
            foreach (string path in paths) {
                try {
                    if (!File.Exists(path)) continue;
                    if (TryParse(File.ReadAllText(path), out var list)) return list;
                    log($"{path} does not hold a list of programs");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                    log($"Could not read {path}: {e.Message}");
                }
            }
            return [];
        }
    }
}
