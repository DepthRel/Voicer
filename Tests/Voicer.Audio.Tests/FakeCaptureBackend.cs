using Voicer.Audio.Capture;
using Voicer.Core.Capture;
using Voicer.Core.Enums;

namespace Voicer.Audio.Tests;

/// <summary>
/// A backend of sources for the tests: its streams give the samples the test queues and fail when asked to.
/// </summary>
internal sealed class FakeCaptureBackend : ICaptureBackend
{
    /// <summary>
    /// Gets the streams opened so far, by source.
    /// </summary>
    internal Dictionary<string, FakeCaptureStream> Streams { get; } = [];

    /// <summary>
    /// Gets the sources the backend offers.
    /// </summary>
    internal List<CaptureSource> Sources { get; } =
    [
        new("mic:A", CaptureSourceKind.Microphone, "A"),
        new("mic:B", CaptureSourceKind.Microphone, "B"),
    ];

    /// <inheritdoc />
    public IReadOnlyList<CaptureSource> List()
    {
        return Sources;
    }

    /// <inheritdoc />
    public ICaptureStream? Open(string sourceId)
    {
        if (Sources.All(s => s.Id != sourceId))
        {
            return null;
        }

        var stream = new FakeCaptureStream();
        Streams[sourceId] = stream;

        return stream;
    }
}
