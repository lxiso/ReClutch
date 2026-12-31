using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace RePlays.Capture {
    // a game that a store (Epic, GOG, Ubisoft...) says is installed, and the folder it is in
    public sealed record InstalledGame(string Title, string Folder);

    // an entry of the list of installed programs of Windows
    public sealed record InstalledProgram(string Name, string Folder, string UninstallCommand);

    // the rules that tell the games of the stores by where they are, the way everything under steamapps/common is a game of
    // Steam. What reads the registry and the files of the stores is in LauncherGamesService
    public static class InstalledGames {
        // programs that come in the folder of a game and are not it: some open a window with the shape of a game, such as the
        // one that Easy Anti-Cheat shows while the game loads
        static readonly string[] Helpers = ["start_protected_game", "easyanticheat", "eac_launcher", "beservice", "crashreport", "crashhandler", "crashpad", "crashsender",
            "bugreport", "errorreport", "redist", "unins", "setup", "installer", "touchup", "cleanup", "activationui", "launcher", "webhelper", "subprocess", "cefprocess"];

        // folders that a broken entry could point to, and where everything would be a game
        static readonly string[] SharedFolders = ["program files", "program files (x86)", "programdata", "windows", "users", "games", "epic games", "ea games", "gog games", "riot games", "xboxgames",
            "gog galaxy/games", "amazon games/library", "ubisoft game launcher/games", "rockstar games"];

        // the game whose folder has this executable, or null. A folder inside another is the more exact answer
        public static InstalledGame Find(IEnumerable<InstalledGame> games, string executable) {
            if (IsHelper(executable)) return null;
            string path = ExecutableMatcher.Normalize(executable);
            InstalledGame best = null;
            int length = 0;
            foreach (var game in games) {
                string folder = FolderOf(game.Folder);
                if (folder == null || folder.Length <= length || !path.StartsWith(folder + "/", StringComparison.Ordinal)) continue;
                best = game;
                length = folder.Length;
            }
            return best;
        }

        public static bool IsHelper(string executable) {
            string name = Path.GetFileNameWithoutExtension(ExecutableMatcher.FileName(executable));
            return name.Length == 0 || Helpers.Any(h => name.Contains(h, StringComparison.Ordinal));
        }

        // null when it is not the folder of one game
        static string FolderOf(string folder) {
            string path = ExecutableMatcher.Normalize(folder).TrimEnd('/');
            int root = path.IndexOf('/');
            if (root < 0 || root == path.Length - 1) return null;
            return SharedFolders.Any(s => path.EndsWith("/" + s, StringComparison.Ordinal)) ? null : path;
        }

        // the title for a person to read: without the marks, and the name of the folder when there is none
        public static InstalledGame Create(string title, string folder) {
            if (FolderOf(folder) == null) return null;
            string name = (title ?? "").Replace("\u00AE", "").Replace("\u2122", "").Replace("\u00A9", "").Trim();
            // a reference to a text that is inside the package
            if (name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase)) name = "";
            string clean = folder.Trim().Trim('"').Replace('\\', '/').TrimEnd('/');
            if (name.Length == 0) name = clean[(clean.LastIndexOf('/') + 1)..];
            return new InstalledGame(name, clean);
        }

        // a manifest of the Epic launcher (Data/Manifests/*.item). Null for what is not a game: the Unreal Engine, its plugins and
        // the additional content
        public static InstalledGame FromEpicManifest(string json) {
            try {
                using var document = JsonDocument.Parse(json);
                var item = document.RootElement;
                if (item.ValueKind != JsonValueKind.Object) return null;
                string Text(string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : "";
                if (item.TryGetProperty("AppCategories", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0) {
                    var categories = list.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString().ToLowerInvariant()).ToList();
                    if (!categories.Contains("games") && !categories.Contains("addons/launchable")) return null;
                }
                return Create(Text("DisplayName"), Text("InstallLocation"));
            }
            catch (JsonException) {
                return null;
            }
        }

        // the newer Epic launcher, which installs for one user, has no manifests: it adds a line to installations.jsonl at every step
        // of an installation, and the last one of each is what holds. A line that is not complete still counts, because what asks
        // is a program that is already running from that folder. No line has the title of the game
        public static List<InstalledGame> FromEpicInstallations(string lines) {
            var last = new Dictionary<string, InstalledGame>();
            foreach (string line in (lines ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
                try {
                    using var document = JsonDocument.Parse(line);
                    var item = document.RootElement;
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    string Text(string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : "";
                    // the first line is about the file
                    string id = Text("installationId");
                    if (id.Length == 0) continue;
                    // the Unreal Engine, and what is installed into something else
                    bool isGame = !Text("namespace").Equals("ue", StringComparison.OrdinalIgnoreCase) && Text("parentInstallationId").Length == 0;
                    var game = isGame ? Create(null, Text("dir")) : null;
                    last[id] = game == null ? null : game with { Title = SpacedName(game.Title) };
                }
                catch (JsonException) {
                    // the launcher may be writing the last line
                }
            }
            return last.Values.Where(g => g != null).ToList();
        }

        // AlanWake2 is Alan Wake 2. A name that has spaces already is left as it is
        static string SpacedName(string name) =>
            name.Contains(' ') ? name : Regex.Replace(name, "(?<=[a-z])(?=[A-Z0-9])", " ");

        // Battle.net, Riot, Rockstar and Amazon leave the folder of a game in the list of installed programs, and the command that
        // removes it goes through the store: that is what tells a game from any other program
        public static InstalledGame FromProgram(InstalledProgram program) {
            string command = (program.UninstallCommand ?? "").ToLowerInvariant();
            bool fromStore = After(command, "blizzard uninstaller.exe", "--uid=") is not (null or "battle.net" or "agent")
                || After(command, "riotclientservices.exe", "--uninstall-product=") is not (null or "riot_client")
                || After(command, "launcher.exe", "-uninstall=") is not (null or "launcher" or "rgl" or "socialclub" or "social_club") && command.Contains("rockstar", StringComparison.Ordinal)
                || command.Contains("amazon game remover.exe", StringComparison.Ordinal);
            return fromStore ? Create(program.Name, program.Folder) : null;
        }

        // the value of an option of a command, or null when it is not of that program or has no such option
        static string After(string command, string program, string option) {
            int start = command.IndexOf(program, StringComparison.Ordinal);
            if (start < 0) return null;
            int at = command.IndexOf(option, start, StringComparison.Ordinal);
            if (at < 0) return null;
            string value = command[(at + option.Length)..].Split(' ')[0].Trim('"');
            return value.Length == 0 ? null : value;
        }

        // the games of the EA app and of the Xbox app have a file of their own in the folder, wherever it is: it is looked for from
        // the executable up
        public static InstalledGame FromFolders(string executable) {
            if (string.IsNullOrWhiteSpace(executable) || IsHelper(executable)) return null;
            try {
                for (string folder = Path.GetDirectoryName(executable); !string.IsNullOrEmpty(folder); folder = Path.GetDirectoryName(folder)) {
                    if (FolderOf(folder) == null) return null;
                    string ea = Path.Combine(folder, "__Installer", "installerdata.xml");
                    if (File.Exists(ea)) return Create(EaTitle(ReadOrEmpty(ea)), folder);
                    string xbox = Path.Combine(folder, "MicrosoftGame.config");
                    if (File.Exists(xbox)) {
                        // XboxGames/<game>/Content
                        string named = string.Equals(Path.GetFileName(folder), "Content", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(folder) : folder;
                        return Create(XboxTitle(ReadOrEmpty(xbox)), named);
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
            return null;
        }

        // the file being there is what tells the game: when it cannot be read, only the title is lost
        static string ReadOrEmpty(string file) {
            try {
                return File.ReadAllText(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                return "";
            }
        }

        public static string EaTitle(string xml) {
            // the older manifests call it title, and the newer ones gameTitle
            var titles = Elements(xml).Where(e => e.Name.LocalName is "gameTitle" or "title" && !string.IsNullOrWhiteSpace(e.Value)).ToList();
            return (titles.FirstOrDefault(t => t.Attribute("locale")?.Value == "en_US") ?? titles.FirstOrDefault())?.Value.Trim();
        }

        public static string XboxTitle(string xml) =>
            Elements(xml).FirstOrDefault(e => e.Name.LocalName == "ShellVisuals")?.Attribute("DefaultDisplayName")?.Value;

        static IEnumerable<XElement> Elements(string xml) {
            try {
                return XDocument.Parse(xml).Descendants();
            }
            catch (XmlException) {
                return [];
            }
        }
    }
}
