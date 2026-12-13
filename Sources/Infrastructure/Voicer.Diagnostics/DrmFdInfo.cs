using System.Globalization;

namespace Voicer.Diagnostics;

/// <summary>
/// Reads the DRM statistics of one open file of a video card, as Linux shows them in <c>/proc/&lt;pid&gt;/fdinfo</c>:
/// <c>drm-client-id</c> names the client, and the memory of each region is in <c>drm-resident-&lt;region&gt;</c>,
/// <c>drm-memory-&lt;region&gt;</c> or <c>drm-total-&lt;region&gt;</c>. The memory of the card itself is in the
/// regions named <c>vram…</c> (amdgpu, xe) and <c>local…</c> (i915).
/// </summary>
internal static class DrmFdInfo
{
    /// <summary>
    /// The key that names the client of the video card.
    /// </summary>
    private const string CLIENT_KEY = "drm-client-id";

    /// <summary>
    /// The keys of the memory of a region, from the most fitting: what is in the card now, then what is allocated.
    /// </summary>
    private static readonly string[] _memoryKeys = ["drm-resident-", "drm-memory-", "drm-total-"];

    /// <summary>
    /// The starts of the names of the regions in the memory of the card itself.
    /// </summary>
    private static readonly string[] _cardRegions = ["vram", "local"];

    /// <summary>
    /// Reads the client and the memory of the card it holds from the text of one open file.
    /// </summary>
    /// <param name="text">The text of the file in <c>fdinfo</c>.</param>
    /// <returns>The client and its memory, or <see langword="null"/> when the file is not of a video card.</returns>
    public static DrmClientMemory? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string? client = null;
        var values = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n'))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }

            var key = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            if (key == CLIENT_KEY)
            {
                client = value;
            }
            else if (key.StartsWith("drm-", StringComparison.Ordinal) && TryParseBytes(value, out var bytes))
            {
                values[key] = bytes;
            }
        }

        if (client is null)
        {
            return null;
        }

        return new DrmClientMemory(client, CardBytes(values));
    }

    /// <summary>
    /// Adds the memory of every region in the card, each taken from its most fitting key.
    /// </summary>
    /// <param name="values">The sizes by key.</param>
    /// <returns>The bytes.</returns>
    private static long CardBytes(Dictionary<string, long> values)
    {
        var regions = new Dictionary<string, long>(StringComparer.Ordinal);
        for (var rank = _memoryKeys.Length - 1; rank >= 0; rank--)
        {
            var prefix = _memoryKeys[rank];
            foreach (var (key, bytes) in values)
            {
                if (!key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var region = key[prefix.Length..];
                if (_cardRegions.Any(r => region.StartsWith(r, StringComparison.Ordinal)))
                {
                    regions[region] = bytes;
                }
            }
        }

        return regions.Values.Sum();
    }

    /// <summary>
    /// Reads a size: a number of bytes, or a number with <c>KiB</c>, <c>MiB</c> or <c>GiB</c>.
    /// </summary>
    /// <param name="value">The text of the size.</param>
    /// <param name="bytes">The bytes.</param>
    /// <returns><see langword="true"/> when the text is a size.</returns>
    private static bool TryParseBytes(string value, out long bytes)
    {
        bytes = 0;
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 1 or > 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        long? scale = parts.Length == 1 ? 1 : parts[1] switch
        {
            "KiB" => 1L << 10,
            "MiB" => 1L << 20,
            "GiB" => 1L << 30,
            _ => null,
        };
        if (scale is not { } factor)
        {
            return false;
        }

        bytes = number * factor;

        return true;
    }
}
