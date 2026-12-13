using Voicer.Core.Updates;

namespace Voicer.Downloads.Updates;

/// <summary>
/// Reads which release of Voicer is the latest.
/// </summary>
public interface IReleaseFeed
{
    /// <summary>
    /// Reads the file of the project page that names the latest release of every system.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The releases.</returns>
    /// <exception cref="HttpRequestException">The page did not answer or answered with an error.</exception>
    /// <exception cref="InvalidDataException">The answer is not a manifest of releases.</exception>
    /// <exception cref="TimeoutException">The page did not answer in time.</exception>
    Task<ReleaseManifest> ReadAsync(CancellationToken cancellationToken);
}
