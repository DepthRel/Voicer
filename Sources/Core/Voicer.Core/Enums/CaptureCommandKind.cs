namespace Voicer.Core.Enums;

/// <summary>
/// What the application asks its capture process to do.
/// </summary>
public enum CaptureCommandKind
{
    /// <summary>
    /// List the sources that can be recorded.
    /// </summary>
    Sources,

    /// <summary>
    /// Open a source: its level is reported, and while recording it is written to a track of its own.
    /// </summary>
    Open,

    /// <summary>
    /// Close a source: its level is no longer reported, and its track, if any, ends.
    /// </summary>
    Close,

    /// <summary>
    /// Start a recording in a folder: every open source gets a track.
    /// </summary>
    Start,

    /// <summary>
    /// Pause the recording: what the sources give meanwhile is not written.
    /// </summary>
    Pause,

    /// <summary>
    /// Go on with a paused recording.
    /// </summary>
    Resume,

    /// <summary>
    /// End the recording: every track is closed; the sources stay open.
    /// </summary>
    Stop,
}
