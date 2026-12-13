namespace Voicer.Speech.Speakers;

/// <summary>
/// The models that tell the speakers apart could not be loaded.
/// </summary>
public sealed class SpeakerDetectorException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerDetectorException"/> class.
    /// </summary>
    public SpeakerDetectorException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerDetectorException"/> class with a message.
    /// </summary>
    /// <param name="message">What went wrong, for the developer.</param>
    public SpeakerDetectorException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerDetectorException"/> class with a message and its cause.
    /// </summary>
    /// <param name="message">What went wrong, for the developer.</param>
    /// <param name="innerException">The cause.</param>
    public SpeakerDetectorException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
