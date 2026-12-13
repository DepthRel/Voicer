namespace Voicer.UI.Services.Configuration;

/// <summary>
/// Keeps the choices of the Transcription tab about the speakers.
/// </summary>
public interface ISpeakerPreferencesStore
{
    /// <summary>
    /// Reads the choices.
    /// </summary>
    /// <returns>The kept choices; <see cref="SpeakerPreferences.Default"/> when none are kept.</returns>
    SpeakerPreferences Load();

    /// <summary>
    /// Keeps the choices.
    /// </summary>
    /// <param name="preferences">The choices.</param>
    /// <exception cref="IOException">The settings could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The settings could not be written.</exception>
    void Save(SpeakerPreferences preferences);
}
