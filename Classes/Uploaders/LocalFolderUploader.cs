using RePlays.Services;
using RePlays.Utils;
using System.IO;
using System.Threading.Tasks;
using static RePlays.Identity.Texts;

namespace RePlays.Uploaders {
    public class LocalFolderUploader : BaseUploader {
        public override async Task<string> Upload(string id, string title, string file, string game, bool makePublic = true) {
            var result = await Task.Run(() => {
                var destFile = Path.Combine(SettingsService.Settings.uploadSettings.localFolderSettings.dir, Path.GetFileName(file));
                RePlays.Library.SafeCopy.Copy(file, destFile, percent => WebMessage.DisplayToast(id, title, T("Upload"), "none", percent, 100));
                return destFile;
            });
            return result;
        }
    }
}