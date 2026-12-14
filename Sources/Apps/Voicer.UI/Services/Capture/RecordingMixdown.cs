using System.Globalization;
using Voicer.Localization;
using Voicer.Media;

namespace Voicer.UI.Services.Capture;

/// <summary>
/// Turns a recording of the Transcription tab into its source: the tracks mixed into one FLAC file named after the time
/// the recording began, kept in the folder of the recording.
/// </summary>
public sealed class RecordingMixdown
{
    /// <summary>
    /// The recordings.
    /// </summary>
    private readonly RecordingStore _store;

    /// <summary>
    /// Mixes the tracks.
    /// </summary>
    private readonly IRecordingMixer _mixer;

    /// <summary>
    /// The localizer of the name of the file.
    /// </summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingMixdown"/> class.
    /// </summary>
    /// <param name="store">The recordings.</param>
    /// <param name="mixer">Mixes the tracks.</param>
    /// <param name="localizer">The localizer of the name of the file.</param>
    public RecordingMixdown(RecordingStore store, IRecordingMixer mixer, ILocalizer localizer)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _mixer = mixer ?? throw new ArgumentNullException(nameof(mixer));
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
    }

    /// <summary>
    /// Mixes a recording, or gives the mix made before.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    /// <param name="cancellationToken">Stops the mixing.</param>
    /// <returns>The mixed file.</returns>
    /// <exception cref="InvalidDataException">The recording holds no sound, or FFmpeg failed.</exception>
    /// <exception cref="FileNotFoundException">FFmpeg is not found.</exception>
    /// <exception cref="IOException">The recording cannot be read or written.</exception>
    public async Task<string> MixAsync(string folder, CancellationToken cancellationToken)
    {
        var manifest = _store.Read(folder) ?? throw LocalizedError.Create(m => new InvalidDataException(m), "Recording.Empty");
        if (manifest.MixedFile is { } mixed && File.Exists(mixed))
        {
            return mixed;
        }

        var tracks = RecordingStore.Playable(manifest);
        if (tracks.Count == 0)
        {
            throw LocalizedError.Create(m => new InvalidDataException(m), "Recording.Empty");
        }

        var stamp = manifest.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH-mm", CultureInfo.InvariantCulture);
        var name = string.Concat(_localizer.Format("Recording.FileName", stamp).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));
        var file = Path.Combine(folder, name + ".flac");
        await _mixer.MixAsync(tracks, file, cancellationToken);
        _store.SetMixed(folder, file);

        return file;
    }
}
