namespace Voicer.Core.Synthesis;

/// <summary>
/// Keeps the samples of the voice library with their sound.
/// </summary>
public interface IVoiceSampleStore
{
    /// <summary>
    /// Adds a sample, copying its sound into the library.
    /// </summary>
    /// <param name="sample">The sample and its sound file.</param>
    /// <param name="cancellationToken">Stops the addition before it starts.</param>
    /// <returns>The sample as the library keeps it.</returns>
    /// <exception cref="IOException">The library cannot be written.</exception>
    Task<VoiceSample> AddAsync(NewVoiceSample sample, CancellationToken cancellationToken);

    /// <summary>
    /// Lists the samples, the newest first.
    /// </summary>
    /// <param name="cancellationToken">Stops the reading before it starts.</param>
    /// <returns>The samples.</returns>
    /// <exception cref="IOException">The library cannot be read.</exception>
    Task<IReadOnlyList<VoiceSample>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Changes the name and the description of a sample.
    /// </summary>
    /// <param name="id">The identifier of the sample.</param>
    /// <param name="name">The new name.</param>
    /// <param name="description">The new description.</param>
    /// <param name="cancellationToken">Stops the change before it starts.</param>
    /// <returns><see langword="false"/> when the sample is no longer in the library.</returns>
    /// <exception cref="IOException">The library cannot be written.</exception>
    Task<bool> UpdateAsync(long id, string name, string description, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a sample with its sound.
    /// </summary>
    /// <param name="id">The identifier of the sample.</param>
    /// <param name="cancellationToken">Stops the deletion before it starts.</param>
    /// <returns><see langword="false"/> when the sample was no longer in the library.</returns>
    /// <exception cref="IOException">The library cannot be written.</exception>
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the sound of a sample into a file.
    /// </summary>
    /// <param name="id">The identifier of the sample.</param>
    /// <param name="destination">The FLAC file to write; it is replaced.</param>
    /// <param name="cancellationToken">Stops the writing before it starts.</param>
    /// <returns><see langword="false"/> when the sample is no longer in the library; no file is written then.</returns>
    /// <exception cref="IOException">The library cannot be read or the file cannot be written.</exception>
    Task<bool> ExportAsync(long id, string destination, CancellationToken cancellationToken);
}
