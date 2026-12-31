namespace RePlays.Capture {
    // how the game_capture source of OBS looks for the game. With "any_fullscreen" it only ever looks at the window in front, and
    // takes whichever is there: a game behind another window is never hooked, and another program in full screen is recorded in its
    // place. With "window" it looks for the window of the game wherever it is, but does not find a game whose anti-cheat does not
    // let its process be asked for a name (EasyAntiCheat). So the first is for a game in full screen that is in front, and only then
    public sealed class GameCaptureMode {
        public const string AnyFullscreen = "any_fullscreen";
        public const string Window = "window";

        // a change makes the source begin again, so one that lasts less than this many looks (a second each) is let go
        const int LooksBeforeChange = 2;

        public static string For(bool fullscreen, bool inFront) => fullscreen && inFront ? AnyFullscreen : Window;

        int different;

        public string Current { get; private set; }

        public GameCaptureMode(string opened) => Current = opened;

        // called once in a while for as long as the source exists: the mode to change to, or null to leave it as it is. A source
        // that has a picture is never touched
        public string Look(bool hooked, bool fullscreen, bool inFront) {
            string wanted = For(fullscreen, inFront);
            if (hooked || wanted == Current) {
                different = 0;
                return null;
            }
            if (++different < LooksBeforeChange) return null;
            different = 0;
            return Current = wanted;
        }
    }
}
