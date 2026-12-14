using Voicer.Core.Capture;

namespace Voicer.Audio.Capture;

/// <summary>
/// The sources of a kind the system offers (microphones, applications) and the opening of their sound.
/// </summary>
public interface ICaptureBackend
{
    /// <summary>
    /// Lists the sources that can be recorded now.
    /// </summary>
    /// <returns>The sources.</returns>
    IReadOnlyList<CaptureSource> List();

    /// <summary>
    /// Opens the sound of a source.
    /// </summary>
    /// <param name="sourceId">The identifier of the source.</param>
    /// <returns>The sound, or <see langword="null"/> when the backend has no such source.</returns>
    /// <exception cref="IOException">The source cannot be opened.</exception>
    ICaptureStream? Open(string sourceId);
}
