using System.Runtime.InteropServices;
using Voicer.Core.Enums;

namespace Voicer.Core.Updates;

/// <summary>
/// A package of a release on the project page: the system it is for and the field of <c>updates.json</c> that holds
/// its address (<c>url</c>, <c>zip</c>, <c>deb</c> or <c>intel</c>).
/// </summary>
/// <param name="System">The system the package is for.</param>
/// <param name="Field">The field of the entry of the system in <c>updates.json</c>.</param>
public sealed record ReleasePackage(ReleaseSystem System, string Field)
{
    /// <summary>
    /// The field of the main package of a system: the installer of Windows, the archive of Linux, the archive of macOS
    /// for Apple processors.
    /// </summary>
    public const string MAIN_FIELD = "url";

    /// <summary>
    /// The field of the portable archive of Windows.
    /// </summary>
    public const string ZIP_FIELD = "zip";

    /// <summary>
    /// The field of the package of Debian and Ubuntu.
    /// </summary>
    public const string DEB_FIELD = "deb";

    /// <summary>
    /// The field of the archive of macOS for Intel processors.
    /// </summary>
    public const string INTEL_FIELD = "intel";

    /// <summary>
    /// The file the installer of Windows leaves next to the program; a portable folder has none.
    /// </summary>
    public const string UNINSTALLER = "unins000.exe";

    /// <summary>
    /// The folder the package of Debian and Ubuntu installs the program into.
    /// </summary>
    public const string DEB_FOLDER = "/opt/voicer/";

    /// <summary>
    /// Gets the name of the package for the address of the page: <c>windows.url</c>, <c>linux.deb</c> and so on.
    /// </summary>
    public string Key => $"{SystemKey(System)}.{Field}";

    /// <summary>
    /// Gets the system this program runs on.
    /// </summary>
    public static ReleaseSystem CurrentSystem => OperatingSystem.IsWindows()
        ? ReleaseSystem.Windows
        : OperatingSystem.IsMacOS() ? ReleaseSystem.MacOs : ReleaseSystem.Linux;

    /// <summary>
    /// Chooses the package that replaces this program as it was installed: the installer replaces an installation, the
    /// archive replaces a folder unpacked from an archive, and a Mac gets the build for its processor.
    /// </summary>
    /// <param name="system">The system the program runs on.</param>
    /// <param name="architecture">The processor the program runs on.</param>
    /// <param name="programDirectory">The folder of the program (<see cref="AppContext.BaseDirectory"/>).</param>
    /// <param name="fileExists">Tells whether a file exists.</param>
    /// <returns>The package.</returns>
    public static ReleasePackage For(ReleaseSystem system, Architecture architecture, string programDirectory, Func<string, bool> fileExists)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programDirectory);
        ArgumentNullException.ThrowIfNull(fileExists);

        var field = system switch
        {
            ReleaseSystem.Windows => IsInstalledOnWindows(programDirectory, fileExists) ? MAIN_FIELD : ZIP_FIELD,
            ReleaseSystem.Linux => programDirectory.Replace('\\', '/').StartsWith(DEB_FOLDER, StringComparison.Ordinal) ? DEB_FIELD : MAIN_FIELD,
            _ => architecture == Architecture.X64 ? INTEL_FIELD : MAIN_FIELD,
        };

        return new ReleasePackage(system, field);
    }

    /// <summary>
    /// Gives the name of a system in <c>updates.json</c>.
    /// </summary>
    /// <param name="system">The system.</param>
    /// <returns>The name: <c>windows</c>, <c>linux</c> or <c>macos</c>.</returns>
    public static string SystemKey(ReleaseSystem system) => system switch
    {
        ReleaseSystem.Windows => "windows",
        ReleaseSystem.Linux => "linux",
        _ => "macos",
    };

    /// <summary>
    /// Tells whether the program was installed by the installer of Windows: its uninstaller lies at the root of the
    /// program, the folder above the folder of the window (<c>ui</c>), or next to it.
    /// </summary>
    /// <param name="programDirectory">The folder of the program.</param>
    /// <param name="fileExists">Tells whether a file exists.</param>
    /// <returns><see langword="true"/> for an installation, <see langword="false"/> for a portable folder.</returns>
    private static bool IsInstalledOnWindows(string programDirectory, Func<string, bool> fileExists)
    {
        var folder = Path.TrimEndingDirectorySeparator(programDirectory);
        var root = Path.GetDirectoryName(folder);

        return fileExists(Path.Combine(folder, UNINSTALLER)) ||
            (root is not null && fileExists(Path.Combine(root, UNINSTALLER)));
    }
}
