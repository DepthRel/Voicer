namespace Voicer.Core.Enums;

/// <summary>
/// Why a command of the capture process failed; the application words it.
/// </summary>
public enum CaptureErrorCode
{
    /// <summary>
    /// The command could not be read or misses what it needs.
    /// </summary>
    BadCommand,

    /// <summary>
    /// The source is not among those that can be recorded.
    /// </summary>
    SourceNotFound,

    /// <summary>
    /// The source could not be opened.
    /// </summary>
    SourceFailed,

    /// <summary>
    /// A track could not be written.
    /// </summary>
    WriteFailed,

    /// <summary>
    /// The command needs a recording and none runs.
    /// </summary>
    NotRecording,

    /// <summary>
    /// A recording runs already.
    /// </summary>
    AlreadyRecording,
}
