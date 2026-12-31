#if WINDOWS
using System.Drawing;
using System.Windows.Forms;

namespace RePlays {
    // the page can only fill the window. When it asks for the full screen, the window is what has to fill the screen
    public partial class WindowsInterface {
        private bool fullScreen;
        private FormWindowState stateBefore;
        private Rectangle boundsBefore;

        private void SetFullScreen(bool on) {
            if (on == fullScreen) return;
            if (on) {
                stateBefore = WindowState;
                boundsBefore = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                var screen = Screen.FromControl(this).Bounds;
                // from here the size is not one to open the window with again
                fullScreen = true;
                // a maximized window without a border would leave the taskbar in view
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = screen;
            }
            else {
                // minimized, it comes back as it was before
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = boundsBefore;
                fullScreen = false;
                WindowState = stateBefore;
                _PreviousWindowState = stateBefore;
                _PreviousSize = boundsBefore.Size;
            }
        }
    }
}
#endif
