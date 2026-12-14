using System.Globalization;
using Voicer.Media.Ffmpeg;

namespace Voicer.Media;

/// <summary>
/// <see cref="IVoiceSampleEncoder"/> that runs FFmpeg, without a shell: the first thirty seconds of the first sound
/// track, mono, 48 kHz, FLAC. The library keeps the sample without loss; it is prepared for a model only when used.
/// </summary>
public sealed class FfmpegVoiceSampleEncoder : IVoiceSampleEncoder
{
    /// <summary>
    /// The extension of the files it writes.
    /// </summary>
    public const string EXTENSION = ".flac";

    /// <summary>
    /// The sample rate of a sample, in hertz.
    /// </summary>
    public const int SAMPLE_RATE = 48000;

    /// <summary>
    /// The longest sample: as much as the voice models read.
    /// </summary>
    private static readonly TimeSpan _maxDuration = TimeSpan.FromSeconds(FfmpegVoiceSampleExtractor.MAX_SECONDS);

    /// <summary>
    /// The locator of FFmpeg.
    /// </summary>
    private readonly IFfmpegLocator _locator;

    /// <summary>
    /// Initializes a new instance of the <see cref="FfmpegVoiceSampleEncoder"/> class.
    /// </summary>
    /// <param name="locator">The locator of FFmpeg.</param>
    public FfmpegVoiceSampleEncoder(IFfmpegLocator locator)
    {
        _locator = locator ?? throw new ArgumentNullException(nameof(locator));
    }

    /// <summary>
    /// Gets the options of the output: the first sound track, its first thirty seconds, mono, 48 kHz, FLAC.
    /// </summary>
    internal static IReadOnlyList<string> OutputOptions { get; } =
    [
        "-map", "0:a:0", "-vn", "-sn", "-dn", "-map_metadata", "-1",
        "-t", FfmpegVoiceSampleExtractor.MAX_SECONDS.ToString(CultureInfo.InvariantCulture),
        "-ac", "1", "-ar", SAMPLE_RATE.ToString(CultureInfo.InvariantCulture), "-c:a", "flac",
        "-f", "flac",
    ];

    /// <inheritdoc />
    public async Task<TimeSpan> EncodeAsync(string source, string destination, CancellationToken cancellationToken)
    {
        var duration = await FfmpegConversion.RunAsync(_locator, source, destination, OutputOptions, null, cancellationToken).ConfigureAwait(false);

        return Capped(duration);
    }

    /// <summary>
    /// Tells how long the sample of a source lasts: the source, or the longest sample when the source is longer.
    /// </summary>
    /// <param name="sourceDuration">How long the sound of the source lasts.</param>
    /// <returns>How long the sample lasts.</returns>
    internal static TimeSpan Capped(TimeSpan sourceDuration)
    {
        return sourceDuration > _maxDuration ? _maxDuration : sourceDuration;
    }
}
