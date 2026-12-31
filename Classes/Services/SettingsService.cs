using RePlays.Capture;
using RePlays.Highlights;
using RePlays.Recorders;
using RePlays.Utils;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static RePlays.Identity.Texts;
using static RePlays.Utils.Functions;

namespace RePlays.Services {
    public static class SettingsService {
        private static SettingsJson _Settings = new();
        public static SettingsJson Settings { get { return _Settings; } }
        private static string settingsFile = Path.Join(GetCfgFolder(), "userSettings.json");

        public class SettingsJson {
            // 1 for every file written before the field existed. See SettingsMigration
            public int schemaVersion { get; set; } = SettingsMigration.CurrentVersion;

            private GeneralSettings _generalSettings = new();
            public GeneralSettings generalSettings { get { return _generalSettings; } set { _generalSettings = value; } }

            private CaptureSettings _captureSettings = new();
            public CaptureSettings captureSettings { get { return _captureSettings; } set { _captureSettings = value; } }
            private ClipSettings _clipSettings = new();
            public ClipSettings clipSettings { get { return _clipSettings; } set { _clipSettings = value; } }

            private StorageSettings _storageSettings = new();
            public StorageSettings storageSettings { get { return _storageSettings; } set { _storageSettings = value; } }

            private UploadSettings _uploadSettings = new();
            public UploadSettings uploadSettings { get { return _uploadSettings; } set { _uploadSettings = value; } }

            private DetectionSettings _detectionSettings = new();
            public DetectionSettings detectionSettings { get { return _detectionSettings; } set { _detectionSettings = value; } }

            private KeybindSettings _keybindSettings = new();
            public KeybindSettings keybindSettings { get { return _keybindSettings; } set { _keybindSettings = value; } }

            // a userSettings.json from before the auto highlights has no such section and gets the (all off) defaults
            private HighlightSettings _highlightSettings = new();
            public HighlightSettings highlightSettings { get { return _highlightSettings; } set { _highlightSettings = value ?? new(); } }

            // the shortcuts of the clips cut from the replay buffer, global. A game's own list replaces it
            private List<ClipHotkey> _clipHotkeys = new();
            public List<ClipHotkey> clipHotkeys { get { return _clipHotkeys; } set { _clipHotkeys = value ?? new(); } }

            // by game title, like highlightSettings.games. Only what a profile changes is in it
            private Dictionary<string, GameProfile> _gameProfiles = new();
            public Dictionary<string, GameProfile> gameProfiles { get { return _gameProfiles; } set { _gameProfiles = value ?? new(); } }

            // what the settings of the new sections are made of after loading or before saving
            public void NormalizeStageTwo() {
                clipHotkeys = ProfileResolver.Normalize(clipHotkeys);
                foreach (var key in gameProfiles.Keys.ToList()) {
                    var profile = gameProfiles[key] ?? new GameProfile();
                    profile.overrides ??= new ProfileOverrides();
                    if (profile.overrides.clipHotkeys != null) profile.overrides.clipHotkeys = ProfileResolver.Normalize(profile.overrides.clipHotkeys);
                    gameProfiles[key] = profile;
                }
                captureSettings.experimental ??= new();
                if (captureSettings.sourceMode is not ("game" or "window" or "monitor")) captureSettings.sourceMode = "game";
                if (captureSettings.idleCapture is not ("off" or "desktop")) captureSettings.idleCapture = "off";
                if (captureSettings.focusLossPolicy is not ("keep" or "monitor")) captureSettings.focusLossPolicy = "keep";
                if (captureSettings.replayBufferSizeMode is not ("manual" or "auto")) captureSettings.replayBufferSizeMode = "manual";
                if (captureSettings.bufferBackend is not ("ram" or "disk")) captureSettings.bufferBackend = "ram";
            }
        }

        // what the last load did, for the log and the tests
        public static MigrationResult LastMigration { get; private set; } = new(false, SettingsMigration.CurrentVersion, SettingsMigration.CurrentVersion);

        private static readonly SettingsStore<SettingsJson> store = new(DiskFileOps.Instance, settingsFile, Parse, m => Logger.WriteLine(m));

        // true while the file on disk holds something that is not in memory and could not be put aside: it is
        // never written over, so the user's old settings are not lost to a save of defaults
        public static bool FileProtected => store.Protected;

        private static string SystemLanguage() => LanguageOf(CultureInfo.CurrentUICulture.Name, CultureInfo.InstalledUICulture.Name);

        private static SettingsJson NewDefaults() {
            var defaults = new SettingsJson();
            defaults.NormalizeStageTwo();
            // nobody chose a language yet: the one of Windows, when the interface has it
            defaults.generalSettings.language = SystemLanguage();
            return defaults;
        }

        private static void ReportProtected() {
            try {
                WebMessage.DisplayModal(T("Your settings file could not be read. ReClutch is running with default settings and will not overwrite the file until it is restarted."), T("Settings"), "warning");
            }
            catch (Exception e) {
                Logger.WriteLine("Could not show the settings warning: " + e.Message);
            }
        }

        private static SettingsJson Parse(JsonObject root) {
            var migration = SettingsMigration.Apply(root);
            LastMigration = migration;
            if (migration.Changed) {
                // the file of the version before is kept once, before anything of the new version is written
                string backup = SettingsMigration.BackupFileName(settingsFile, migration.FromVersion);
                if (!File.Exists(backup) && File.Exists(settingsFile)) File.Copy(settingsFile, backup);
                Logger.WriteLine($"Migrated userSettings.json from v{migration.FromVersion} to v{migration.ToVersion}, the old file is {backup}");
            }
            var settings = JsonSerializer.Deserialize<SettingsJson>(root.ToJsonString());
            settings.highlightSettings.Normalize();
            settings.NormalizeStageTwo();
            return settings;
        }

        // when the application opens. From then on the settings in memory are the ones that count: reading them again while
        // another thread writes them could find the file busy, and the defaults would take their place
        public static void LoadSettings() {
            var source = store.Load(out var loaded);
            _Settings = loaded ?? NewDefaults();
            Logger.WriteLine($"Settings: {source}");
            if (FileProtected) ReportProtected();
            if (source == SettingsSource.NoFile) _Settings.generalSettings.language = SystemLanguage();
        }

        public static void SaveSettings(WebMessage webMessage) {
            // sections that the interface that sent this does not know of (a page cached from an
            // older build) are not turned into defaults
            string json = webMessage.data;
            try {
                var incoming = JsonNode.Parse(json).AsObject();
                var current = JsonNode.Parse(JsonSerializer.Serialize(Settings)).AsObject();
                int kept = SettingsMigration.PreserveAbsent(incoming, current);
                if (kept > 0) {
                    Logger.WriteLine($"Kept {kept} section(s) of the settings that the interface did not send");
                    json = incoming.ToJsonString();
                }
                // the folders are the host's (RootsUpsert/RootsRemove): a copy from the page may be older than the last change
                if (SettingsMigration.PreserveHostOwned(incoming, current)) {
                    Logger.WriteLine("Kept the watched folders that are saved: the interface sent others");
                    json = incoming.ToJsonString();
                }
            }
            catch (Exception e) {
                Logger.WriteLine("Could not check the settings against the saved ones: " + e.Message);
            }
            SettingsJson data = JsonSerializer.Deserialize<SettingsJson>(json);
            data.uploadSettings.streamableSettings.password =
                data.uploadSettings.streamableSettings.password != Settings.uploadSettings.streamableSettings.password
                ? EncryptString(data.uploadSettings.streamableSettings.password)
                : Settings.uploadSettings.streamableSettings.password;
            data.uploadSettings.rePlaysSettings.password =
                data.uploadSettings.rePlaysSettings.password != Settings.uploadSettings.rePlaysSettings.password
                ? EncryptString(data.uploadSettings.rePlaysSettings.password)
                : Settings.uploadSettings.rePlaysSettings.password;
            if (data.captureSettings.useReplayBuffer == true && data.captureSettings.fileFormat.isReplayBufferCompatible == false) {
                data.captureSettings.fileFormat = new FileFormat("mp4", "MP4 (.mp4)", true);
            }
            data.highlightSettings.Normalize();
            data.NormalizeStageTwo();

            // the shortcuts are checked here too, not only in the interface: a chord that two actions
            // share is refused and what was saved stays as it was
            // only a conflict that this save introduces refuses it: one that is already in what is saved (a
            // file edited by hand, a chord that became reserved) must not make every other setting unsavable
            var already = HotkeyRegistry.Validate(Settings).Select(c => (c.ActionId, c.OtherActionId, c.Chord)).ToHashSet();
            var blocking = HotkeyRegistry.Validate(data).Where(c => !already.Contains((c.ActionId, c.OtherActionId, c.Chord))).ToList();
            if (blocking.Count > 0) {
                string what = string.Join(", ", blocking.Select(c => $"{c.ActionId} / {c.OtherActionId ?? "reserved"} ({c.Chord})"));
                Logger.WriteLine("Settings refused, shortcut conflict: " + what);
                WebMessage.DisplayModal(T("These shortcuts are already in use or reserved, and were not saved: {0}", string.Join(", ", blocking.Select(c => c.Chord).Distinct()).Replace('"', '\'')), T("Shortcuts"), "warning");
                return;
            }
            SaveSettings(data);
        }

        // true only when the settings are in the file: a write that fails still applies them for this session (the user is told),
        // and the callers that must not say "saved" for that (the watched folders) look at the answer
        public static bool SaveSettings(SettingsJson settings = null) {
            bool written = false;
            SettingsJson oldSettings = Settings;
            if (settings == null) settings = Settings;
            _Settings = settings;
            var options = new JsonSerializerOptions { WriteIndented = true };
            if (FileProtected) {
                Logger.WriteLine("userSettings.json holds settings that could not be read or set aside, it was not overwritten");
                WebMessage.DisplayModal(T("Your settings were not written to disk: the file on disk could not be read and is kept as it is. They apply until ReClutch is closed."), T("Settings"), "warning");
            }
            else if (store.Write(() => JsonSerializer.Serialize(Settings, options))) {
                written = true;
            }
            else {
                WebMessage.DisplayModal(T("Your settings could not be written to disk, the previous file was kept. They apply until ReClutch is closed."), T("Settings"), "warning");
            }
            if (oldSettings.captureSettings.encoder != Settings.captureSettings.encoder) {
                ((LibObsRecorder)RecordingService.ActiveRecorder).GetAvailableRateControls();
            }
            // the folders watched by the library and the interval may have changed
            try {
                Functions.ReloadLibraryWatch();
            }
            catch (Exception e) {
                Logger.WriteLine("Could not reload the watched folders: " + e.Message);
            }
            // the shortcuts may have changed, and what the profile of the running game says with them
            try {
                HotkeyRegistry.Reload();
            }
            catch (Exception e) {
                Logger.WriteLine("Could not reload the shortcuts: " + e.Message);
            }
            return written;
        }

        public static void UpdateGpuManufacturer() {
            // it is the same card almost every time, and then there is nothing to write
            string found = GetGpuManufacturer();
            var device = _Settings.generalSettings?.device;
            if (device == null || device.gpuManufacturer == found) return;
            device.gpuManufacturer = found;
            SaveSettings();
        }
    }
}