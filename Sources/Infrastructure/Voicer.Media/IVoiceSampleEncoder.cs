namespace Voicer.Media;

/// <summary>
/// Turns the sound of any audio or video file into a sample of the voice library.
/// </summary>
public interface IVoiceSampleEncoder
{
    /// <summary>
    /// Encodes the beginning of the sound of a file as a sample.
    /// </summary>
    /// <param name="source">The audio or video file with the voice.</param>
    /// <param name="destination">The FLAC file to write; it is replaced.</param>
    /// <param name="cancellationToken">Stops the encoding and removes the output.</param>
    /// <returns>How long the sample lasts.</returns>
    /// <exception cref="FileNotFoundException">FFmpeg or the source is not found.</exception>
    /// <exception cref="InvalidDataException">The file has no sound or cannot be read.</exception>
    Task<TimeSpan> EncodeAsync(string source, string destination, CancellationToken cancellationToken);
}
