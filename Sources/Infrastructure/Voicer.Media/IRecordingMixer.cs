using Voicer.Core.Capture;

namespace Voicer.Media;

/// <summary>
/// Mixes the tracks of a recording into one sound.
/// </summary>
public interface IRecordingMixer
{
    /// <summary>
    /// Mixes the tracks, each placed at the moment of the recording it began at.
    /// </summary>
    /// <param name="tracks">The tracks; at least one.</param>
    /// <param name="destination">The FLAC file to write; it is replaced.</param>
    /// <param name="cancellationToken">Stops the mixing and removes the output.</param>
    /// <returns>A task that completes when the mix is written.</returns>
    /// <exception cref="FileNotFoundException">FFmpeg or a track is not found.</exception>
    /// <exception cref="InvalidDataException">FFmpeg failed.</exception>
    Task MixAsync(IReadOnlyList<CaptureTrack> tracks, string destination, CancellationToken cancellationToken);
}
