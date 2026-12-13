using Voicer.Core.Models;
using Voicer.Downloads;
using Voicer.Downloads.Models;

namespace Voicer.UI.Services.Transcription;

/// <summary>
/// <see cref="ISpeakerModelSource"/> over the models folder: the pinned models are downloaded by the installer of the
/// models and read from where the store keeps them.
/// </summary>
public sealed class SpeakerModelSource : ISpeakerModelSource
{
    /// <summary>
    /// The store that says where a model lives.
    /// </summary>
    private readonly IModelStore _store;

    /// <summary>
    /// The installer that downloads the models.
    /// </summary>
    private readonly IModelInstaller _installer;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerModelSource"/> class.
    /// </summary>
    /// <param name="store">The store that says where a model lives.</param>
    /// <param name="installer">The installer that downloads the models.</param>
    public SpeakerModelSource(IModelStore store, IModelInstaller installer)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _installer = installer ?? throw new ArgumentNullException(nameof(installer));
    }

    /// <inheritdoc />
    public bool IsReady => _store.IsDetectorInstalled(SpeechDetectorModel.SpeakerSegmentation) &&
        _store.IsDetectorInstalled(SpeechDetectorModel.SpeakerEmbedding);

    /// <inheritdoc />
    public long SizeBytes => SpeechDetectorModel.SpeakerSegmentation.SizeBytes + SpeechDetectorModel.SpeakerEmbedding.SizeBytes;

    /// <inheritdoc />
    public string SegmentationFile => _store.DetectorFileOf(SpeechDetectorModel.SpeakerSegmentation);

    /// <inheritdoc />
    public string EmbeddingFile => _store.DetectorFileOf(SpeechDetectorModel.SpeakerEmbedding);

    /// <inheritdoc />
    public Task InstallAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        return _installer.InstallSpeakerModelsAsync(progress, cancellationToken);
    }
}
