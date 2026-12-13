using System.Text;
using FluentAssertions;
using Voicer.Core.Enums;
using Voicer.Core.Updates;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of how the version of the program is compared with the latest release of its system.
/// </summary>
public sealed class ReleaseVersionsTests
{
    /// <summary>
    /// A newer release of the own system is offered; the releases of other systems do not count.
    /// </summary>
    [Fact]
    public void Newer_TakesTheReleaseOfTheOwnSystem()
    {
        var manifest = Manifest("""{ "windows": { "version": "0.2.0" }, "linux": { "version": "0.1.0" } }""");

        ReleaseVersions.Newer(manifest, ReleaseSystem.Windows, new Version(0, 1, 0, 0)).Should().Be(new Version(0, 2, 0));
        ReleaseVersions.Newer(manifest, ReleaseSystem.Linux, new Version(0, 1, 0, 0)).Should().BeNull();
        ReleaseVersions.Newer(manifest, ReleaseSystem.MacOs, new Version(0, 1, 0, 0)).Should().BeNull();
    }

    /// <summary>
    /// The same version, written with more or fewer numbers, and an older one are not newer.
    /// </summary>
    [Theory]
    [InlineData("1.2")]
    [InlineData("1.2.0")]
    [InlineData("1.1.9")]
    public void Newer_SameOrOlder_IsNothing(string latest)
    {
        var manifest = Manifest($$"""{ "windows": { "version": "{{latest}}" } }""");

        ReleaseVersions.Newer(manifest, ReleaseSystem.Windows, new Version(1, 2, 0, 0)).Should().BeNull();
    }

    /// <summary>
    /// Anything that is not two or three plain numbers is not a version.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1.2.3.4")]
    [InlineData("v1.2.3")]
    [InlineData("1.2.3-beta")]
    [InlineData("1.2.3\n")]
    [InlineData("١.٢.٣")]
    [InlineData("1234567.0.0")]
    public void Parse_RefusesWhatIsNotAVersion(string? text)
    {
        ReleaseVersions.Parse(text).Should().BeNull();
    }

    /// <summary>
    /// A version of two numbers gets a zero for the third one.
    /// </summary>
    [Fact]
    public void Parse_GivesThreeNumbers()
    {
        ReleaseVersions.Parse("2.5").Should().Be(new Version(2, 5, 0));
        ReleaseVersions.Parse("10.0.12").Should().Be(new Version(10, 0, 12));
    }

    /// <summary>
    /// A file that is not the JSON of a manifest, or is far too large, is refused.
    /// </summary>
    [Fact]
    public void Parse_OfTheManifest_RefusesNonsense()
    {
        var notJson = () => ReleaseManifest.Parse(Encoding.UTF8.GetBytes("<html>"));
        var tooLarge = () => ReleaseManifest.Parse(new byte[ReleaseManifest.MAX_BYTES + 1]);
        var empty = () => ReleaseManifest.Parse(Encoding.UTF8.GetBytes("null"));

        notJson.Should().Throw<InvalidDataException>();
        tooLarge.Should().Throw<InvalidDataException>();
        empty.Should().Throw<InvalidDataException>();
    }

    /// <summary>
    /// The file of the project page as it is: the fields of the files are read past.
    /// </summary>
    [Fact]
    public void Parse_OfTheManifest_ReadsTheFileOfThePage()
    {
        var manifest = Manifest("""
            {
              "windows": { "version": "0.3.1", "url": "https://example.org/setup.exe", "zip": "https://example.org/win.zip" },
              "macos": { "version": "0.3.0", "intel": "https://example.org/osx-x64.tar.gz" }
            }
            """);

        manifest.For(ReleaseSystem.Windows)!.Version.Should().Be("0.3.1");
        manifest.For(ReleaseSystem.MacOs)!.Version.Should().Be("0.3.0");
        manifest.For(ReleaseSystem.Linux).Should().BeNull();
    }

    /// <summary>
    /// Reads a manifest from its text.
    /// </summary>
    /// <param name="json">The text of the file.</param>
    /// <returns>The manifest.</returns>
    private static ReleaseManifest Manifest(string json) => ReleaseManifest.Parse(Encoding.UTF8.GetBytes(json));
}
