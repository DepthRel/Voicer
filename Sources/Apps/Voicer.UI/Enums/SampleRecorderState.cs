namespace Voicer.UI.Enums;

/// <summary>
/// What the panel that records a sample of the voice library is doing.
/// </summary>
public enum SampleRecorderState
{
    /// <summary>
    /// The capture process starts and lists the microphones.
    /// </summary>
    Preparing,

    /// <summary>
    /// A microphone is open and its level shown; a recording can start.
    /// </summary>
    Ready,

    /// <summary>
    /// The microphone is recorded.
    /// </summary>
    Recording,

    /// <summary>
    /// A recording is there to listen to, record again or save.
    /// </summary>
    Recorded,

    /// <summary>
    /// The recording is being added to the library.
    /// </summary>
    Saving,

    /// <summary>
    /// The capture process could not start or ended; nothing can be recorded.
    /// </summary>
    Unavailable,
}
