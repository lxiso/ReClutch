using RePlays.Capture;
using Xunit;

namespace RePlays.Tests {
    public class MouseKeysTests {
        [Fact]
        public void The_default_shortcuts_do_not_use_the_mouse() {
            var bindings = HotkeySets.Build(null, HotkeySets.FixedDefaults.Keys, null, null);
            Assert.False(MouseKeys.UsedBy(bindings));
        }

        [Theory]
        [InlineData("MouseRight")]
        [InlineData("MouseMiddle")]
        [InlineData("Mouse4")]
        [InlineData("Mouse5")]
        public void A_shortcut_with_a_button_uses_it_alone_or_with_a_key(string button) {
            Assert.True(MouseKeys.UsedBy([new HotkeyBinding("a", ["F9"]), new HotkeyBinding("b", [button])]));
            Assert.True(MouseKeys.UsedBy([new HotkeyBinding("a", ["LeftControl", button])]));
        }

        [Fact]
        public void A_shortcut_that_is_off_or_has_no_keys_does_not_count() {
            Assert.False(MouseKeys.UsedBy([new HotkeyBinding("a", ["Mouse4"], Disabled: true), new HotkeyBinding("b", null), new HotkeyBinding("c", [])]));
        }
    }
}
