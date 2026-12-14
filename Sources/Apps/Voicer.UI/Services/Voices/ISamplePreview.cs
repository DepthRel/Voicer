using Voicer.Core.Synthesis;

namespace Voicer.UI.Services.Voices;

/// <summary>
/// Plays a sample of the voice library to listen to it, one at a time, for every page and window that offers it.
/// </summary>
public interface ISamplePreview : IDisposable
{
    /// <summary>
    /// Raised whenever <see cref="PlayingId"/> changes, on the thread the preview was created on.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Gets the identifier of the sample that plays, or <see langword="null"/>.
    /// </summary>
    long? PlayingId { get; }

    /// <summary>
    /// Stops the sample when it plays; otherwise stops what plays and plays the sample.
    /// </summary>
    /// <param name="sample">The sample.</param>
    /// <param name="cancellationToken">Stops the preparation of the sample.</param>
    /// <returns>A task that completes when the sample plays or stopped.</returns>
    /// <exception cref="IOException">The sample cannot be read.</exception>
    Task ToggleAsync(VoiceSample sample, CancellationToken cancellationToken);

    /// <summary>
    /// Stops what plays and gives its file back.
    /// </summary>
    void Stop();
}
