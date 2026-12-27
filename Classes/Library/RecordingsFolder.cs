using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RePlays.Library {
    // where the recordings go: the folder of the settings, or the default one while that cannot be reached. The settings are
    // not changed: an external disk that is late, or unplugged for a day, is used again the next time the application opens.
    // Until then the default folder stays, so that the library does not move from one to the other while it is in use
    public sealed class RecordingsFolder {
        readonly Func<string> configured;
        readonly Func<string> fallback;
        readonly Func<IEnumerable<string>> drives;
        readonly Action<string> onUnreachable;
        volatile string unreachable;

        public RecordingsFolder(Func<string> configured, Func<string> fallback, Func<IEnumerable<string>> drives, Action<string> onUnreachable) {
            this.configured = configured;
            this.fallback = fallback;
            this.drives = drives;
            this.onUnreachable = onUnreachable;
        }

        public string Get() {
            string folder = (configured() ?? "").Replace('\\', '/');
            bool known = folder == unreachable;
            if (!known) {
                if (folder.Length > 0 && Directory.Exists(folder)) return folder;
                if (TryCreate(folder)) return folder;
                unreachable = folder;
            }
            string instead = fallback().Replace('\\', '/');
            Directory.CreateDirectory(instead);
            if (!known) onUnreachable(folder);
            return instead;
        }

        bool TryCreate(string folder) {
            if (string.IsNullOrWhiteSpace(folder)) return false;
            // the drive is looked for by its letter, whatever its case; a network folder has none
            if (folder.Length >= 2 && folder[1] == ':' && !drives().Any(d => d.StartsWith(folder[..2], StringComparison.OrdinalIgnoreCase))) return false;
            try {
                Directory.CreateDirectory(folder);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                return false;
            }
        }
    }
}
