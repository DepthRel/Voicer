namespace Voicer.UI.Services.Transcription;

/// <summary>
/// The two models that tell the speakers apart: the segmentation that finds where and how many people speak, and the
/// model of voice prints. They are downloaded in the settings.
/// </summary>
public interface ISpeakerModelSource : IModelPackage
{
    /// <summary>
    /// Gets the file of the segmentation model; it is there when <see cref="IModelPackage.IsReady"/> is
    /// <see langword="true"/>.
    /// </summary>
    string SegmentationFile { get; }

    /// <summary>
    /// Gets the file of the model of voice prints; it is there when <see cref="IModelPackage.IsReady"/> is
    /// <see langword="true"/>.
    /// </summary>
    string EmbeddingFile { get; }
}
