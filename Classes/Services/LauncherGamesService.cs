using RePlays.Capture;
using RePlays.Utils;
using System;
using System.Collections.Generic;
using System.IO;
#if WINDOWS
using Microsoft.Win32;
#endif

namespace RePlays.Services {
    // asks the stores other than Steam which games are installed, and where
    public static class LauncherGamesService {
        // a game installed while the app is open is known after this
        static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(1);
        static readonly object gate = new();
        static List<InstalledGame> games = [];
        static long readAt;
        static bool wasRead;

        // null when the executable is not in the folder of a game of these stores
        public static InstalledGame Find(string executable) {
            if (string.IsNullOrEmpty(executable) || InstalledGames.IsHelper(executable)) return null;
            return InstalledGames.Find(Installed(), executable) ?? InstalledGames.FromFolders(executable);
        }

        static List<InstalledGame> Installed() {
            lock (gate) {
                if (wasRead && Environment.TickCount64 - readAt < KeepFor.TotalMilliseconds) return games;
                var found = new List<InstalledGame>();
#if WINDOWS
                Try("Epic", () => ReadEpic(found));
                Try("GOG", () => ReadGog(found));
                Try("Ubisoft", () => ReadUbisoft(found));
                Try("installed programs", () => ReadPrograms(found));
#endif
                if (!wasRead || found.Count != games.Count) Logger.WriteLine($"Games of other stores installed: {found.Count}");
                games = found;
                readAt = Environment.TickCount64;
                wasRead = true;
                return games;
            }
        }

#if WINDOWS
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        // one store that cannot be read does not hide the others
        static void Try(string store, Action read) {
            try {
                read();
            }
            catch (Exception e) {
                Logger.WriteLine($"Unable to read the games of {store}: {e.Message}");
            }
        }

        static void Add(List<InstalledGame> found, InstalledGame game) {
            if (game != null) found.Add(game);
        }

        static void ReadEpic(List<InstalledGame> found) {
            // the launcher that is installed for the whole computer and the newer one, for one user, may both be there
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "com.epicgames.eglv2")
            };
            foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) }) {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var key = root.OpenSubKey(@"SOFTWARE\Epic Games\EpicGamesLauncher");
                if (key?.GetValue("AppDataPath") is string data && !string.IsNullOrWhiteSpace(data)) folders.Add(data.Trim().TrimEnd('\\', '/'));
            }
            foreach (string folder in folders) {
                string manifests = Path.Combine(folder, "Manifests");
                if (Directory.Exists(manifests)) {
                    foreach (string file in Directory.EnumerateFiles(manifests, "*.item")) {
                        Try($"Epic ({Path.GetFileName(file)})", () => Add(found, InstalledGames.FromEpicManifest(ReadShared(file))));
                    }
                }
                string installations = Path.Combine(folder, "installations.jsonl");
                if (File.Exists(installations)) {
                    Try("Epic (installations.jsonl)", () => found.AddRange(InstalledGames.FromEpicInstallations(ReadShared(installations)).FindAll(g => Directory.Exists(g.Folder))));
                }
            }
        }

        // the launcher may have the file open to write
        static string ReadShared(string file) {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        static void ReadGog(List<InstalledGame> found) {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            ForEachKey(machine, @"SOFTWARE\GOG.com\Games", (_, key) => {
                // additional content is in the folder of its game
                if (!string.IsNullOrEmpty(key.GetValue("dependsOn") as string)) return;
                Add(found, InstalledGames.Create(key.GetValue("gameName") as string, key.GetValue("path") as string));
            });
        }

        static void ReadUbisoft(List<InstalledGame> found) {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            ForEachKey(machine, @"SOFTWARE\Ubisoft\Launcher\Installs", (id, key) => {
                using var program = machine.OpenSubKey($@"{UninstallKey}\Uplay Install {id}");
                Add(found, InstalledGames.Create(program?.GetValue("DisplayName") as string, key.GetValue("InstallDir") as string));
            });
        }

        static void ReadPrograms(List<InstalledGame> found) {
            foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.CurrentUser, RegistryView.Default) }) {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                ForEachKey(root, UninstallKey, (_, key) => {
                    if (key.GetValue("UninstallString") is not string command) return;
                    Add(found, InstalledGames.FromProgram(new InstalledProgram(key.GetValue("DisplayName") as string, key.GetValue("InstallLocation") as string, command)));
                });
            }
        }

        static void ForEachKey(RegistryKey root, string path, Action<string, RegistryKey> read) {
            using var parent = root.OpenSubKey(path);
            if (parent == null) return;
            foreach (string name in parent.GetSubKeyNames()) {
                Try($"{path}\\{name}", () => {
                    using var key = parent.OpenSubKey(name);
                    if (key != null) read(name, key);
                });
            }
        }
#endif
    }
}
