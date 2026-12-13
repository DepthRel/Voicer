using Voicer.Core.Models;

namespace Voicer.Downloads.Models;

/// <summary>
/// <see cref="IModelInstaller"/> that downloads the pinned file of a model into the folder the store keeps it in.
/// </summary>
public sealed class ModelInstaller : IModelInstaller
{
    /// <summary>
    /// The downloader of the files.
    /// </summary>
    private readonly IFileDownloader _downloader;

    /// <summary>
    /// The store that says where a model lives.
    /// </summary>
    private readonly IModelStore _store;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelInstaller"/> class.
    /// </summary>
    /// <param name="downloader">The downloader of the files.</param>
    /// <param name="store">The store that says where a model lives.</param>
    public ModelInstaller(IFileDownloader downloader, IModelStore store)
    {
        _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <inheritdoc />
    public async Task InstallAsync(SpeechModel model, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        var request = new DownloadRequest(model.DownloadUri, _store.FileOf(model), model.SizeBytes, model.Sha256);
        await _downloader.DownloadAsync(request, progress, cancellationToken).ConfigureAwait(false);

        // The detector is small and every recognition needs it: it comes with the first model.
        await InstallDetectorAsync(null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task InstallDetectorAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        return InstallAsync(SpeechDetectorModel.SileroVad, progress, cancellationToken);
    }

    /// <inheritdoc />
    public async Task InstallSpeakerModelsAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        SpeechDetectorModel[] models = [SpeechDetectorModel.SpeakerSegmentation, SpeechDetectorModel.SpeakerEmbedding];
        var total = models.Sum(m => m.SizeBytes);

        long done = 0;
        foreach (var model in models)
        {
            var part = progress is null ? null : new OffsetProgress(progress, done, total);
            await InstallAsync(model, part, cancellationToken).ConfigureAwait(false);
            done += model.SizeBytes;
        }
    }

    /// <summary>
    /// Downloads the pinned file of a detector when it is not there yet.
    /// </summary>
    /// <param name="detector">The detector.</param>
    /// <param name="progress">Receives the progress of the download.</param>
    /// <param name="cancellationToken">Stops the download.</param>
    /// <returns>A task that completes when the detector is installed.</returns>
    private Task InstallAsync(SpeechDetectorModel detector, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        if (_store.IsDetectorInstalled(detector))
        {
            return Task.CompletedTask;
        }

        var request = new DownloadRequest(detector.DownloadUri, _store.DetectorFileOf(detector), detector.SizeBytes, detector.Sha256);

        return _downloader.DownloadAsync(request, progress, cancellationToken);
    }

    /// <summary>
    /// Reports the progress of one file of several as the progress of all of them: the files before it are done.
    /// </summary>
    /// <param name="inner">Receives the progress of all the files.</param>
    /// <param name="offset">The bytes of the files before this one.</param>
    /// <param name="total">The bytes of all the files.</param>
    private sealed class OffsetProgress(IProgress<DownloadProgress> inner, long offset, long total) : IProgress<DownloadProgress>
    {
        /// <inheritdoc />
        public void Report(DownloadProgress value)
        {
            inner.Report(value with { DoneBytes = offset + value.DoneBytes, TotalBytes = total });
        }
    }
}
