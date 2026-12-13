using Voicer.Core.Speakers;

namespace Voicer.Speech.Speakers;

/// <summary>
/// Tells the speakers of a sound apart: finds who speaks when.
/// </summary>
public interface ISpeakerDetector
{
    /// <summary>
    /// Finds the turns of the voices of a sound.
    /// </summary>
    /// <param name="search">The models and the count of voices.</param>
    /// <param name="samples">The samples of the sound, 16 kHz mono.</param>
    /// <param name="progress">Told how much of the sound is done, in percent.</param>
    /// <param name="cancellationToken">Stops the search between its steps.</param>
    /// <returns>The turns, in the order they begin; empty when nobody speaks.</returns>
    /// <exception cref="SpeakerDetectorException">The models could not be loaded.</exception>
    IReadOnlyList<SpeakerTurn> Detect(SpeakerSearch search, float[] samples, Action<double> progress, CancellationToken cancellationToken);
}
