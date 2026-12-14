namespace Voicer.Core.Enums;

/// <summary>
/// Where a sample of the voice library came from; kept in the database as its number.
/// </summary>
public enum VoiceSampleOrigin
{
    /// <summary>
    /// Recorded with a microphone.
    /// </summary>
    Microphone = 0,

    /// <summary>
    /// Taken from an audio or video file.
    /// </summary>
    File = 1,

    /// <summary>
    /// Taken from the speech of a voice of a record of the history.
    /// </summary>
    History = 2,
}
