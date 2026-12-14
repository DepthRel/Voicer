using Voicer.Core.Enums;
using Voicer.Core.Synthesis;

namespace Voicer.UI.Services.Voices;

/// <summary>
/// The voice library as the pages use it: samples added from files, renamed, deleted, and handed out as temporary files
/// for a generation or a listening.
/// </summary>
public interface IVoiceLibrary
{
    /// <summary>
    /// Lists the samples, the newest first.
    /// </summary>
    /// <param name="cancellationToken">Stops the reading before it starts.</param>
    /// <returns>The samples.</returns>
    /// <exception cref="IOException">The library cannot be read.</exception>
    Task<IReadOnlyList<VoiceSample>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Adds the beginning of the sound of an audio or video file, named after the file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Stops the addition.</param>
    /// <returns>The added sample.</returns>
    /// <exception cref="InvalidDataException">The file is not one Voicer reads, or it has no sound.</exception>
    /// <exception cref="FileNotFoundException">FFmpeg or the file is not found.</exception>
    /// <exception cref="IOException">The library cannot be written.</exception>
    Task<VoiceSample> ImportFileAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the beginning of the sound of a file under a given name: a recording made for the library, a voice of a record.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="name">The name as typed; an empty one is replaced by the name of the file.</param>
    /// <param name="description">The description as typed.</param>
    /// <param name="origin">Where the sample came from.</param>
    /// <param name="cancellationToken">Stops the addition.</param>
    /// <returns>The added sample.</returns>
    /// <exception cref="InvalidDataException">The file has no sound.</exception>
    /// <exception cref="FileNotFoundException">FFmpeg or the file is not found.</exception>
    /// <exception cref="IOException">The library cannot be written.</exception>
    Task<VoiceSample> ImportAsync(string path, string? name, string? description, VoiceSampleOrigin origin, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the name and the description of a sample, cleaned.
    /// </summary>
    /// <param name="sample">The sample as it is kept.</param>
    /// <param name="name">The name as typed.</param>
    /// <param name="description">The description as typed.</param>
    /// <param name="cancellationToken">Stops the change before it starts.</param>
    /// <returns>
    /// The sample as it is kept now: the same one when nothing changed; <see langword="null"/> when the name is empty or the
    /// sample is no longer in the library.
    /// </returns>
    /// <exception cref="IOException">The library cannot be written.</exception>
    Task<VoiceSample?> UpdateAsync(VoiceSample sample, string? name, string? description, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a sample.
    /// </summary>
    /// <param name="id">The identifier of the sample.</param>
    /// <param name="cancellationToken">Stops the deletion before it starts.</param>
    /// <returns><see langword="false"/> when the sample was no longer in the library.</returns>
    /// <exception cref="IOException">The library cannot be written.</exception>
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// Writes a sample into a new temporary FLAC file; the caller gives it back with <see cref="Release"/>.
    /// </summary>
    /// <param name="id">The identifier of the sample.</param>
    /// <param name="cancellationToken">Stops the writing before it starts.</param>
    /// <returns>The file, or <see langword="null"/> when the sample is no longer in the library.</returns>
    /// <exception cref="IOException">The library cannot be read or the file cannot be written.</exception>
    Task<string?> ExportAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a file <see cref="ExportAsync"/> gave.
    /// </summary>
    /// <param name="file">The file.</param>
    void Release(string file);
}
