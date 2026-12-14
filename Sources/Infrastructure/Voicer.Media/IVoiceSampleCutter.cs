using Voicer.Core.Synthesis;

namespace Voicer.Media;

/// <summary>
/// Takes pieces of a sound and joins them into a sample of a voice.
/// </summary>
public interface IVoiceSampleCutter
{
    /// <summary>
    /// Joins pieces of a sound, in their order, into a FLAC file.
    /// </summary>
    /// <param name="source">The file of the sound (the kept sound of a record).</param>
    /// <param name="pieces">The pieces, in the order of time.</param>
    /// <param name="destination">The FLAC file to write; it is replaced.</param>
    /// <param name="cancellationToken">Stops the work and removes the output.</param>
    /// <returns>How long the sample lasts.</returns>
    /// <exception cref="FileNotFoundException">FFmpeg or the source is not found.</exception>
    /// <exception cref="InvalidDataException">The source has no sound, or FFmpeg failed.</exception>
    Task<TimeSpan> CutAsync(string source, IReadOnlyList<SamplePiece> pieces, string destination, CancellationToken cancellationToken);
}
