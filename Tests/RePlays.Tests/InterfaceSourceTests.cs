using RePlays.Web;
using System;
using System.IO;
using Xunit;

namespace RePlays.Tests {
    public class InterfaceSourceTests {
        // an absolute folder of this system, and its address
        static readonly string Drive = OperatingSystem.IsWindows() ? "C:" : "";
        static string Here(string address) => address?.Replace("file:///", OperatingSystem.IsWindows() ? "file:///C:/" : "file:///");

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
            Assert.Equal(allowed, InterfaceSource.Allows(Here(address), Drive + "/app/ClientApp/build/", development: false));

        [Fact]
        public void A_user_name_with_an_accent_and_a_space_is_the_same_folder() =>
            Assert.True(InterfaceSource.Allows(Here("file:///home/Lu%C3%ADs%20S/build/index.html"), Drive + "/home/Luís S/build", development: false));

        // the way the application makes the address, with the slashes of the folder as the system gives them
        [Fact]
        public void The_address_the_application_opens_is_its_interface() {
            string folder = Path.GetFullPath(Drive + "/app");
            Assert.True(InterfaceSource.Allows("file://" + folder + "/ClientApp/build/index.html", folder + "/ClientApp/build/", development: false));
        }

        [Fact]
        public void Development_has_its_own_server() => Assert.True(InterfaceSource.Allows("http://localhost:3000/#/", "/app", development: true));
    }
}
