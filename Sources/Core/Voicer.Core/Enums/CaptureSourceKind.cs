namespace Voicer.Core.Enums;

/// <summary>
/// What a source of a recording is.
/// </summary>
public enum CaptureSourceKind
{
    /// <summary>
    /// A microphone or another input device.
    /// </summary>
    Microphone,

    /// <summary>
    /// The sound an application plays.
    /// </summary>
    Application,
}
