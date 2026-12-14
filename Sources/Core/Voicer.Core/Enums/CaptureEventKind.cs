namespace Voicer.Core.Enums;

/// <summary>
/// What a line of the capture process reports.
/// </summary>
public enum CaptureEventKind
{
    /// <summary>
    /// The sources that can be recorded.
    /// </summary>
    Sources,

    /// <summary>
    /// The levels of the open sources since the last report, with the time of the recording.
    /// </summary>
    Levels,

    /// <summary>
    /// A track began to be written.
    /// </summary>
    TrackOpened,

    /// <summary>
    /// A track was closed, with its length.
    /// </summary>
    TrackClosed,

    /// <summary>
    /// An open source stopped giving sound (a microphone was unplugged) and was closed.
    /// </summary>
    SourceLost,

    /// <summary>
    /// A command failed.
    /// </summary>
    Error,

    /// <summary>
    /// The recording ended, with its time.
    /// </summary>
    Stopped,
}
