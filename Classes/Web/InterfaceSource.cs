using System;
using System.IO;

namespace RePlays.Web {
    // which pages are the interface of the application. Only they are shown in its window, and only what they say is listened to:
    // a page from elsewhere could ask for recordings to be deleted
    public static class InterfaceSource {
        // the address the files of the application have before the interface itself is loaded
        public const string Host = "replays.app";

        // folder is the one of the interface that was built; development also has the page of the local server
        public static bool Allows(string address, string folder, bool development) {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)) return false;
            if (uri.IsFile) {
                if (uri.IsUnc) return false;
                var root = new Uri(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar);
                var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                // both were made whole by Uri: there is no .. left in them
                return uri.LocalPath.StartsWith(root.LocalPath, cmp);
            }
            if (uri.Scheme == Uri.UriSchemeHttps && uri.Host == Host) return true;
            return development && uri.Scheme == Uri.UriSchemeHttp && uri.Host == "localhost" && uri.Port == 3000;
        }
    }
}
