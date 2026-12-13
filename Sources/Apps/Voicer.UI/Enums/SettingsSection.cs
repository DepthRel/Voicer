namespace Voicer.UI.Enums;

/// <summary>
/// A place of the settings a page leads to when something it needs is not downloaded or not chosen: the settings open
/// there and light it up.
/// </summary>
public enum SettingsSection
{
    /// <summary>
    /// The Whisper models of the recognition.
    /// </summary>
    SpeechModels,

    /// <summary>
    /// The detector of speech the recognition uses.
    /// </summary>
    SpeechDetector,

    /// <summary>
    /// The models that tell the speakers apart.
    /// </summary>
    SpeakerModels,

    /// <summary>
    /// The voice models of the generation.
    /// </summary>
    VoiceModels,

    /// <summary>
    /// The model of the summaries and the answers.
    /// </summary>
    Summaries,

    /// <summary>
    /// The search by meaning.
    /// </summary>
    Search,

    /// <summary>
    /// FFmpeg, which reads the sound of files.
    /// </summary>
    Ffmpeg,

    /// <summary>
    /// llama.cpp, which runs the voice models and the models of Voicer.
    /// </summary>
    LlamaCpp,
}
