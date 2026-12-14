namespace Voicer.UI.Enums;

/// <summary>
/// What the panel that records sound on the Transcription tab is doing.
/// </summary>
public enum SoundRecorderState
{
    /// <summary>
    /// The capture process starts and lists the sources.
    /// </summary>
    Preparing,

    /// <summary>
    /// The sources are listed with their levels; a recording can start.
    /// </summary>
    Ready,

    /// <summary>
    /// The checked sources are recorded.
    /// </summary>
    Recording,

    /// <summary>
    /// The recording is paused.
    /// </summary>
    Paused,

    /// <summary>
    /// The tracks are mixed into the source of the tab.
    /// </summary>
    Mixing,

    /// <summary>
    /// The capture process could not start; nothing can be recorded.
    /// </summary>
    Unavailable,
}
