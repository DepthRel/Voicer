namespace Voicer.UI.Services.Configuration;

/// <summary>
/// The choices of the Transcription tab about the speakers that the application remembers.
/// </summary>
/// <param name="FindsSpeakers">Whether a recognition tells the speakers apart.</param>
/// <param name="Count">How many voices to look for; <c>0</c> finds it out.</param>
public sealed record SpeakerPreferences(bool FindsSpeakers, int Count)
{
    /// <summary>
    /// Gets the choices of a first start: the speakers are not told apart, and their count would be found out.
    /// </summary>
    public static SpeakerPreferences Default { get; } = new(false, 0);
}
