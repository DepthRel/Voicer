using System.Text.Json;
using System.Text.Json.Serialization;
using Voicer.Core.Enums;

namespace Voicer.Core.Updates;

/// <summary>
/// <c>updates.json</c> of the project page: the latest release for each system.
/// </summary>
/// <param name="Windows">The release for Windows, or <see langword="null"/>.</param>
/// <param name="Linux">The release for Linux, or <see langword="null"/>.</param>
/// <param name="MacOs">The release for macOS, or <see langword="null"/>.</param>
public sealed record ReleaseManifest(
    [property: JsonPropertyName("windows")] ReleaseEntry? Windows,
    [property: JsonPropertyName("linux")] ReleaseEntry? Linux,
    [property: JsonPropertyName("macos")] ReleaseEntry? MacOs)
{
    /// <summary>
    /// The largest file accepted, in bytes: the real one is a few hundred bytes.
    /// </summary>
    public const int MAX_BYTES = 64 * 1024;

    /// <summary>
    /// Reads the file.
    /// </summary>
    /// <param name="json">The bytes of the file, UTF-8.</param>
    /// <returns>The releases it names.</returns>
    /// <exception cref="InvalidDataException">The file is too large, or is not the JSON of a manifest.</exception>
    public static ReleaseManifest Parse(ReadOnlySpan<byte> json)
    {
        if (json.Length > MAX_BYTES)
        {
            throw new InvalidDataException($"The update manifest is larger than {MAX_BYTES} bytes.");
        }

        try
        {
            return JsonSerializer.Deserialize<ReleaseManifest>(json) ?? throw new InvalidDataException("The update manifest is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The update manifest is not valid JSON.", ex);
        }
    }

    /// <summary>
    /// Gives the release for a system.
    /// </summary>
    /// <param name="system">The system.</param>
    /// <returns>The release, or <see langword="null"/> when the file names none.</returns>
    public ReleaseEntry? For(ReleaseSystem system) => system switch
    {
        ReleaseSystem.Windows => Windows,
        ReleaseSystem.Linux => Linux,
        _ => MacOs,
    };
}
