using System.Globalization;
using System.Text.RegularExpressions;
using Voicer.Core.Enums;

namespace Voicer.Core.Updates;

/// <summary>
/// Compares the version of this program with the latest release of its system. A version is three numbers at most
/// (<c>1.2.3</c>); anything else in the file is not taken for a release.
/// </summary>
public static partial class ReleaseVersions
{
    /// <summary>
    /// Finds whether the file names a newer release for a system.
    /// </summary>
    /// <param name="manifest">The file of the project page.</param>
    /// <param name="system">The system the program runs on.</param>
    /// <param name="current">The version of this program.</param>
    /// <returns>The newer version, or <see langword="null"/> when this one is the latest or the file names none.</returns>
    public static Version? Newer(ReleaseManifest manifest, ReleaseSystem system, Version current)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(current);

        if (Parse(manifest.For(system)?.Version) is not { } latest)
        {
            return null;
        }

        return latest > Normalize(current) ? latest : null;
    }

    /// <summary>
    /// Reads a version of a release.
    /// </summary>
    /// <param name="text">The text, for example <c>1.2.3</c>.</param>
    /// <returns>The version with three numbers, or <see langword="null"/> when the text is not a version.</returns>
    public static Version? Parse(string? text)
    {
        if (text is null || !VersionPattern().IsMatch(text))
        {
            return null;
        }

        var parts = text.Split('.').Select(part => int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture)).ToArray();

        return new Version(parts[0], parts[1], parts.Length > 2 ? parts[2] : 0);
    }

    /// <summary>
    /// Gives a version three numbers, so <c>1.2</c>, <c>1.2.0</c> and <c>1.2.0.0</c> compare as equal.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns>The version with three numbers.</returns>
    public static Version Normalize(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);

        return new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
    }

    /// <summary>
    /// Matches a version of a release: two or three numbers of up to six digits, separated by dots.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"^[0-9]{1,6}\.[0-9]{1,6}(\.[0-9]{1,6})?\z",RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
