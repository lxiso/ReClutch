using RePlays.Capture;
using Xunit;

namespace RePlays.Tests {
    public class GameCaptureModeTests {
        const string Any = GameCaptureMode.AnyFullscreen, Window = GameCaptureMode.Window;

        [Theory]
        [InlineData(true, true, Any)]
        [InlineData(true, false, Window)] // the source would look at the window in front of the game
        [InlineData(false, true, Window)]
        [InlineData(false, false, Window)]
        public void Only_a_full_screen_game_in_front_is_looked_for_as_the_window_in_front(bool fullscreen, bool inFront, string mode) =>
            Assert.Equal(mode, GameCaptureMode.For(fullscreen, inFront));

        [Fact]
        public void A_game_left_before_it_was_hooked_is_looked_for_by_its_window() {
            var mode = new GameCaptureMode(Any);
            Assert.Null(mode.Look(hooked: false, fullscreen: true, inFront: false));
            Assert.Equal(Window, mode.Look(hooked: false, fullscreen: true, inFront: false));
            Assert.Null(mode.Look(hooked: false, fullscreen: true, inFront: false));
        }

        [Fact]
        public void A_game_that_is_not_found_by_its_window_is_looked_for_in_front_when_it_comes_back() {
            var mode = new GameCaptureMode(Window);
            for (int i = 0; i < 5; i++) Assert.Null(mode.Look(hooked: false, fullscreen: true, inFront: false));
            Assert.Null(mode.Look(hooked: false, fullscreen: true, inFront: true));
            Assert.Equal(Any, mode.Look(hooked: false, fullscreen: true, inFront: true));
        }

        [Fact]
        public void A_source_with_a_picture_is_never_touched() {
            var mode = new GameCaptureMode(Any);
            for (int i = 0; i < 5; i++) Assert.Null(mode.Look(hooked: true, fullscreen: true, inFront: false));
            // the picture was lost while the game was behind: it counts from there
            Assert.Null(mode.Look(hooked: false, fullscreen: true, inFront: false));
            Assert.Equal(Window, mode.Look(hooked: false, fullscreen: true, inFront: false));
        }

        [Fact]
        public void A_look_at_another_window_for_a_moment_changes_nothing() {
            var mode = new GameCaptureMode(Any);
            for (int i = 0; i < 5; i++) {
                Assert.Null(mode.Look(hooked: false, fullscreen: true, inFront: false));
                Assert.Null(mode.Look(hooked: false, fullscreen: true, inFront: true));
            }
        }
    }
}
