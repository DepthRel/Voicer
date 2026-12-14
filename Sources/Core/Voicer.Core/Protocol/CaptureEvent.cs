using Voicer.Core.Capture;
using Voicer.Core.Enums;

namespace Voicer.Core.Protocol;

/// <summary>
/// A line the capture process writes to its standard output. Only the members of the kind are set.
/// </summary>
/// <param name="Kind">What the line reports.</param>
public sealed record CaptureEvent(CaptureEventKind Kind)
{
    /// <summary>
    /// Gets the sources that can be recorded, for <see cref="CaptureEventKind.Sources"/>.
    /// </summary>
    public IReadOnlyList<CaptureSource>? Sources { get; init; }

    /// <summary>
    /// Gets the levels of the open sources, for <see cref="CaptureEventKind.Levels"/>.
    /// </summary>
    public IReadOnlyList<SourceLevel>? Levels { get; init; }

    /// <summary>
    /// Gets the track, for <see cref="CaptureEventKind.TrackOpened"/> and <see cref="CaptureEventKind.TrackClosed"/>.
    /// </summary>
    public CaptureTrack? Track { get; init; }

    /// <summary>
    /// Gets the identifier of the source, for <see cref="CaptureEventKind.SourceLost"/> and a failure about a source.
    /// </summary>
    public string? SourceId { get; init; }

    /// <summary>
    /// Gets why a command failed, for <see cref="CaptureEventKind.Error"/>.
    /// </summary>
    public CaptureErrorCode? Error { get; init; }

    /// <summary>
    /// Gets the technical detail of a failure, in English.
    /// </summary>
    public string? Detail { get; init; }

    /// <summary>
    /// Gets the time of the recording, pauses left out, for <see cref="CaptureEventKind.Levels"/> while recording and
    /// for <see cref="CaptureEventKind.Stopped"/>.
    /// </summary>
    public TimeSpan? Elapsed { get; init; }
}
