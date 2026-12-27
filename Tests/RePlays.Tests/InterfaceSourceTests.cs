using RePlays.Web;
using Xunit;

namespace RePlays.Tests {
    public class InterfaceSourceTests {
        [Theory]
        [InlineData("https://replays.app/preload.html", true)]
        [InlineData("file:///app/ClientApp/build/index.html?t=1#/settings", true)]
        [InlineData("file:///app/ClientApp/build/../../secret.html", false)]
        [InlineData("file:///app/ClientApp/build-other/index.html", false)]
        [InlineData("file://server/app/ClientApp/build/index.html", false)]
        [InlineData("http://replays.app/", false)]
        [InlineData("https://replays.app.example.com/", false)]
        [InlineData("https://example.com/", false)]
        [InlineData("http://localhost:3000/", false)]
        [InlineData("about:blank", false)]
        [InlineData(null, false)]
        public void Only_the_pages_of_the_application_are_its_interface(string address, bool allowed) =>
            Assert.Equal(allowed, InterfaceSource.Allows(address, "/app/ClientApp/build/", development: false));

        [Fact]
        public void A_user_name_with_an_accent_and_a_space_is_the_same_folder() =>
            Assert.True(InterfaceSource.Allows("file:///home/Lu%C3%ADs%20S/build/index.html", "/home/Luís S/build", development: false));

        [Fact]
        public void Development_has_its_own_server() => Assert.True(InterfaceSource.Allows("http://localhost:3000/#/", "/app", development: true));
    }
}
