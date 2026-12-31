using RePlays.Capture;
using System;
using System.IO;
using Xunit;

namespace RePlays.Tests {
    public class InstalledGamesTests {
        static string Epic(string categories, string folder = @"D:\\Epic\\AlanWake2") =>
            $$"""{"DisplayName":"Alan Wake 2","InstallLocation":"{{folder}}","AppName":"x","AppCategories":{{categories}}}""";

        [Fact]
        public void A_game_of_Epic_is_recognized_by_its_folder() {
            var game = InstalledGames.FromEpicManifest(Epic("""["public","games","applications"]"""));
            Assert.Equal("Alan Wake 2", InstalledGames.Find([game], @"d:\epic\alanwake2\bin\AlanWake2.exe").Title);
            // the same start of the name is not the same folder
            Assert.Null(InstalledGames.Find([game], @"D:\Epic\AlanWake2 Tools\tool.exe"));
            Assert.Null(InstalledGames.Find([game], @"C:\Program Files\Google\Chrome\chrome.exe"));
            Assert.Null(InstalledGames.Find([game], ""));
        }

        [Theory]
        [InlineData("""["public","engines"]""")]
        [InlineData("""["addons","public"]""")]
        [InlineData("""["plugins","plugins/engine"]""")]
        public void What_Epic_installs_and_is_not_a_game_is_left_out(string categories) {
            Assert.Null(InstalledGames.FromEpicManifest(Epic(categories)));
        }

        [Theory]
        [InlineData("[]")]
        [InlineData("not json")]
        [InlineData("{}")]
        public void A_manifest_that_cannot_be_used_is_left_out(string json) {
            Assert.Null(InstalledGames.FromEpicManifest(json));
        }

        // the lines of the launcher 0.139.0
        [Fact]
        public void The_games_of_the_newer_Epic_launcher_are_the_last_line_of_each_installation() {
            var games = InstalledGames.FromEpicInstallations("""
                {"version":1,"writtenAt":"2026-12-30T00:00:00Z","entries":10}
                {"installationId":"a","complete":false,"dir":"C:\\Users\\me\\Old\\AlanWake2","namespace":"c4763f23","launchExecutable":"AlanWake2.exe"}
                {"installationId":"e","complete":true,"dir":"C:\\Users\\me\\Epic Games\\UE_5.8","namespace":"ue"}
                {"installationId":"p","complete":true,"dir":"C:\\Users\\me\\Epic Games\\Plugin","namespace":"ue","parentInstallationId":"e"}
                {"installationId":"d","complete":true,"dir":"C:\\Users\\me\\Epic Games\\Extra","namespace":"c4763f23","parentInstallationId":"a"}
                {"installationId":"a","complete":true,"dir":"C:\\Users\\me\\Epic Games\\AlanWake2","namespace":"c4763f23","launchExecutable":"AlanWake2.exe"}
                {"installationId":"b","dir":"C:\\Users\\me\\Epic Ga
                """);
            Assert.Equal("Alan Wake 2", Assert.Single(games).Title);
            Assert.NotNull(InstalledGames.Find(games, @"C:\Users\me\Epic Games\AlanWake2\AlanWake2.exe"));
            Assert.Null(InstalledGames.Find(games, @"C:\Users\me\Old\AlanWake2\AlanWake2.exe"));
            Assert.Empty(InstalledGames.FromEpicInstallations(null));
        }

        [Theory]
        [InlineData("RocketLeague", "Rocket League")]
        [InlineData("Cyberpunk 2077", "Cyberpunk 2077")]
        [InlineData("GTAV", "GTAV")]
        public void The_folder_becomes_a_title(string folder, string title) {
            Assert.Equal(title, Assert.Single(InstalledGames.FromEpicInstallations($$"""{"installationId":"a","dir":"D:\\Epic\\{{folder}}"}""")).Title);
        }

        [Theory]
        [InlineData(@"D:\")]
        [InlineData(@"C:\Program Files")]
        [InlineData(@"C:\Program Files\Epic Games\")]
        [InlineData("")]
        [InlineData(null)]
        public void A_folder_that_is_not_of_one_game_is_refused(string folder) {
            Assert.Null(InstalledGames.Create("Game", folder));
        }

        [Theory]
        [InlineData("start_protected_game.exe")]
        [InlineData("CrashReportClient.exe")]
        [InlineData("UnityCrashHandler64.exe")]
        [InlineData("unins000.exe")]
        public void What_comes_with_the_game_is_not_the_game(string exe) {
            Assert.Null(InstalledGames.Find([InstalledGames.Create("Game", @"D:\Games\Game")], @"D:\Games\Game\" + exe));
        }

        [Fact]
        public void The_deepest_folder_wins_and_the_title_is_clean() {
            var games = new[] { InstalledGames.Create("Collection", "D:/Ubisoft/All/"), InstalledGames.Create("Far Cry® 6", "D:/Ubisoft/All/Far Cry 6/") };
            Assert.Equal("Far Cry 6", InstalledGames.Find(games, @"D:\Ubisoft\All\Far Cry 6\bin\FarCry6.exe").Title);
            Assert.Equal("Far Cry 6", InstalledGames.Create(null, "D:/Ubisoft/Far Cry 6/").Title);
        }

        [Theory]
        [InlineData("\"C:\\ProgramData\\Battle.net\\Agent\\Blizzard Uninstaller.exe\" --lang=enUS --uid=prometheus --displayname=\"Overwatch\"", true)]
        [InlineData("\"C:\\Riot Games\\Riot Client\\RiotClientServices.exe\" --uninstall-product=valorant --uninstall-patchline=live", true)]
        [InlineData("\"C:\\Program Files\\Rockstar Games\\Launcher\\Launcher.exe\" -enableFullMode -uninstall=gta5", true)]
        [InlineData("\"C:\\ProgramData\\Amazon Games\\Uninstaller\\Amazon Game Remover.exe\" -m Game -p 123", true)]
        [InlineData("\"C:\\Program Files\\Rockstar Games\\Launcher\\Launcher.exe\" -uninstall=launcher", false)]
        [InlineData("\"C:\\Program Files (x86)\\Battle.net\\Battle.net Launcher.exe\" --uninstall", false)]
        [InlineData("\"C:\\Program Files\\Other\\uninstall.exe\"", false)]
        [InlineData(null, false)]
        public void Only_the_programs_that_a_store_removes_are_games(string command, bool game) {
            Assert.Equal(game, InstalledGames.FromProgram(new InstalledProgram("Name", @"D:\Games\Name", command)) != null);
        }

        [Fact]
        public void The_games_of_EA_and_of_Xbox_are_recognized_by_the_file_in_their_folder() {
            string root = Path.Combine(Path.GetTempPath(), "installed-games-" + Guid.NewGuid().ToString("N"));
            try {
                string ea = Path.Combine(root, "EA Games", "BF"), xbox = Path.Combine(root, "XboxGames", "Halo Infinite", "Content");
                Directory.CreateDirectory(Path.Combine(ea, "__Installer"));
                Directory.CreateDirectory(xbox);
                File.WriteAllText(Path.Combine(ea, "__Installer", "installerdata.xml"), """<?xml version="1.0"?><DiPManifest><gameTitles><gameTitle locale="de_DE">Schlacht</gameTitle><gameTitle locale="en_US">Battlefield™ 2042</gameTitle></gameTitles></DiPManifest>""");
                File.WriteAllText(Path.Combine(xbox, "MicrosoftGame.config"), """<Game configVersion="1"><ShellVisuals DefaultDisplayName="ms-resource:Name"/></Game>""");
                Assert.Equal("Battlefield 2042", InstalledGames.FromFolders(Path.Combine(ea, "bin", "BF2042.exe")).Title);
                Assert.Equal("Halo Infinite", InstalledGames.FromFolders(Path.Combine(xbox, "HaloInfinite.exe")).Title);
                Assert.Null(InstalledGames.FromFolders(Path.Combine(root, "EA Games", "Other", "other.exe")));
            }
            finally {
                Directory.Delete(root, true);
            }
        }
    }
}
