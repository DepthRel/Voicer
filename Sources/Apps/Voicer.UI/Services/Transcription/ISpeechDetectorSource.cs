namespace Voicer.UI.Services.Transcription;

/// <summary>
/// The detector of speech: it finds where people speak, so the recognition does not hear made-up phrases in silence and
/// noise. It comes with the first Whisper model and can be downloaded in the settings by itself.
/// </summary>
public interface ISpeechDetectorSource : IModelPackage
{
    /// <summary>
    /// Gets the file of the detector; it is there when <see cref="IModelPackage.IsReady"/> is <see langword="true"/>.
    /// </summary>
    string File { get; }
}
