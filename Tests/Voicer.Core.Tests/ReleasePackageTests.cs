using System.Runtime.InteropServices;
using FluentAssertions;
using Voicer.Core.Enums;
using Voicer.Core.Updates;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of the choice of the package that replaces the program as it was installed, and of the link to the page that
/// downloads it.
/// </summary>
public sealed class ReleasePackageTests
{
    /// <summary>
    /// The root of a Windows package of the tests; the window lives in its <c>ui</c> folder.
    /// </summary>
    private static readonly string _root = Path.Combine(Path.GetTempPath(), "Voicer");

    /// <summary>
    /// An installation of Windows, with the uninstaller at its root, gets the installer; a portable folder gets the
    /// archive.
    /// </summary>
    [Fact]
    public void Windows_InstallerForAnInstallation_ArchiveForAFolder()
    {
        var program = Path.Combine(_root, "ui") + Path.DirectorySeparatorChar;
        var uninstaller = Path.Combine(_root, ReleasePackage.UNINSTALLER);

        ReleasePackage.For(ReleaseSystem.Windows, Architecture.X64, program, path => path == uninstaller)
            .Should().Be(new ReleasePackage(ReleaseSystem.Windows, ReleasePackage.MAIN_FIELD));
        ReleasePackage.For(ReleaseSystem.Windows, Architecture.X64, program, _ => false)
            .Should().Be(new ReleasePackage(ReleaseSystem.Windows, ReleasePackage.ZIP_FIELD));
    }

    /// <summary>
    /// The program of the package of Debian and Ubuntu gets that package; an unpacked archive gets the archive.
    /// </summary>
    [Fact]
    public void Linux_DebForTheSystemPackage_ArchiveForAFolder()
    {
        ReleasePackage.For(ReleaseSystem.Linux, Architecture.X64, "/opt/voicer/ui/", _ => false).Field.Should().Be(ReleasePackage.DEB_FIELD);
        ReleasePackage.For(ReleaseSystem.Linux, Architecture.X64, "/home/user/Voicer/ui/", _ => false).Field.Should().Be(ReleasePackage.MAIN_FIELD);
    }

    /// <summary>
    /// A Mac gets the build for its processor.
    /// </summary>
    [Fact]
    public void MacOs_TheBuildOfTheProcessor()
    {
        ReleasePackage.For(ReleaseSystem.MacOs, Architecture.Arm64, "/Applications/Voicer/ui/", _ => false).Field.Should().Be(ReleasePackage.MAIN_FIELD);
        ReleasePackage.For(ReleaseSystem.MacOs, Architecture.X64, "/Applications/Voicer/ui/", _ => false).Field.Should().Be(ReleasePackage.INTEL_FIELD);
    }

    /// <summary>
    /// The link opens the page at its downloads and names the package the page downloads at once.
    /// </summary>
    [Fact]
    public void DownloadPage_NamesThePackage()
    {
        var link = ProjectSite.DownloadPage(new ReleasePackage(ReleaseSystem.Linux, ReleasePackage.DEB_FIELD));

        link.Should().Be(new Uri("https://depthrel.github.io/Voicer/?download=linux.deb#download"));
    }
}
