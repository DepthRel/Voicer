using Voicer.Downloads;

namespace Voicer.UI.Services.Transcription;

/// <summary>
/// A pinned model the recognition can use besides Whisper. The user downloads it in the settings; the recognition only
/// takes it when it is there and never downloads it by itself.
/// </summary>
public interface IModelPackage
{
    /// <summary>
    /// Gets a value indicating whether the model is on this computer.
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    /// Gets the size of the download, in bytes.
    /// </summary>
    long SizeBytes { get; }

    /// <summary>
    /// Downloads the model, the files that are not there yet; an interrupted download continues where it stopped.
    /// </summary>
    /// <param name="progress">Receives the progress, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Stops the download.</param>
    /// <returns>A task that completes when the model is ready.</returns>
    /// <exception cref="HttpRequestException">The model could not be downloaded.</exception>
    /// <exception cref="IOException">A file could not be written.</exception>
    /// <exception cref="InvalidDataException">A downloaded file is not the pinned one.</exception>
    Task InstallAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken);
}
