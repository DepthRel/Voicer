using Voicer.Core.Enums;
using Voicer.Core.Media;
using Voicer.Core.Synthesis;
using Voicer.Localization;
using Voicer.Media;
using Voicer.UI.Services.History;

namespace Voicer.UI.Services.Voices;

/// <summary>
/// <see cref="IVoiceLibrary"/> over the store of the samples: a file is encoded by FFmpeg into the temporary folder,
/// copied into the library and the temporary file removed, whether the addition succeeds or not.
/// </summary>
public sealed class VoiceLibrary : IVoiceLibrary
{
    /// <summary>
    /// The store of the samples.
    /// </summary>
    private readonly IVoiceSampleStore _store;

    /// <summary>
    /// Encodes the sound of a file as a sample.
    /// </summary>
    private readonly IVoiceSampleEncoder _encoder;

    /// <summary>
    /// The folder of the samples on their way in or out.
    /// </summary>
    private readonly TemporaryAudioFolder _temporary;

    /// <summary>
    /// The clock that dates an added sample.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceLibrary"/> class.
    /// </summary>
    /// <param name="store">The store of the samples.</param>
    /// <param name="encoder">Encodes the sound of a file as a sample.</param>
    /// <param name="temporary">The folder of the samples on their way in or out.</param>
    /// <param name="time">The clock that dates an added sample; the system clock by default.</param>
    public VoiceLibrary(IVoiceSampleStore store, IVoiceSampleEncoder encoder, TemporaryAudioFolder temporary, TimeProvider? time = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
        _temporary = temporary ?? throw new ArgumentNullException(nameof(temporary));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<VoiceSample>> ListAsync(CancellationToken cancellationToken)
    {
        return _store.ListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<VoiceSample> ImportFileAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!MediaFormats.IsSupported(path))
        {
            throw LocalizedError.Create(m => new InvalidDataException(m), "Transcription.Unsupported", Path.GetFileName(path));
        }

        return await ImportAsync(path, null, null, VoiceSampleOrigin.File, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<VoiceSample> ImportAsync(string path, string? name, string? description, VoiceSampleOrigin origin, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var cleanName = VoiceSampleText.CleanName(name) ??
            VoiceSampleText.CleanName(Path.GetFileNameWithoutExtension(path)) ??
            Path.GetFileName(path);
        var file = _temporary.NewFile(FfmpegVoiceSampleEncoder.EXTENSION);
        try
        {
            var duration = await _encoder.EncodeAsync(path, file, cancellationToken);
            var sample = new NewVoiceSample(cleanName, VoiceSampleText.CleanDescription(description), origin, duration, _time.GetLocalNow(), file);

            return await _store.AddAsync(sample, cancellationToken);
        }
        finally
        {
            _temporary.Delete(file);
        }
    }

    /// <inheritdoc />
    public async Task<VoiceSample?> UpdateAsync(VoiceSample sample, string? name, string? description, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sample);

        var cleanName = VoiceSampleText.CleanName(name);
        if (cleanName is null)
        {
            return null;
        }

        var cleanDescription = VoiceSampleText.CleanDescription(description);
        if (cleanName == sample.Name && cleanDescription == sample.Description)
        {
            return sample;
        }

        var updated = await _store.UpdateAsync(sample.Id, cleanName, cleanDescription, cancellationToken);

        return updated ? sample with { Name = cleanName, Description = cleanDescription } : null;
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken)
    {
        return _store.DeleteAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string?> ExportAsync(long id, CancellationToken cancellationToken)
    {
        var file = _temporary.NewFile(FfmpegVoiceSampleEncoder.EXTENSION);
        var exported = false;
        try
        {
            exported = await _store.ExportAsync(id, file, cancellationToken);

            return exported ? file : null;
        }
        finally
        {
            if (!exported)
            {
                _temporary.Delete(file);
            }
        }
    }

    /// <inheritdoc />
    public void Release(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        _temporary.Delete(file);
    }
}
