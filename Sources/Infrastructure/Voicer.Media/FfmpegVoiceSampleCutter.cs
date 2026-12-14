using System.Globalization;
using Voicer.Core.Synthesis;
using Voicer.Media.Ffmpeg;

namespace Voicer.Media;

/// <summary>
/// <see cref="IVoiceSampleCutter"/> that runs FFmpeg, without a shell: an <c>aselect</c> filter keeps the pieces and
/// closes the gaps between them, and the result is mono, 48 kHz FLAC, as the voice library keeps it.
/// </summary>
public sealed class FfmpegVoiceSampleCutter : IVoiceSampleCutter
{
    /// <summary>
    /// The locator of FFmpeg.
    /// </summary>
    private readonly IFfmpegLocator _locator;

    /// <summary>
    /// Initializes a new instance of the <see cref="FfmpegVoiceSampleCutter"/> class.
    /// </summary>
    /// <param name="locator">The locator of FFmpeg.</param>
    public FfmpegVoiceSampleCutter(IFfmpegLocator locator)
    {
        _locator = locator ?? throw new ArgumentNullException(nameof(locator));
    }

    /// <inheritdoc />
    public async Task<TimeSpan> CutAsync(string source, IReadOnlyList<SamplePiece> pieces, string destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        if (pieces.Count == 0)
        {
            throw new ArgumentException("At least one piece is needed.", nameof(pieces));
        }

        await FfmpegConversion.RunAsync(_locator, source, destination, OutputOptions(pieces), null, cancellationToken).ConfigureAwait(false);

        return pieces.Aggregate(TimeSpan.Zero, (total, piece) => total + (piece.End - piece.Start));
    }

    /// <summary>
    /// Gives the options of the output that keep the pieces of the first sound track.
    /// </summary>
    /// <param name="pieces">The pieces.</param>
    /// <returns>The options.</returns>
    internal static IReadOnlyList<string> OutputOptions(IReadOnlyList<SamplePiece> pieces)
    {
        var ranges = string.Join(
            '+',
            pieces.Select(p => string.Create(CultureInfo.InvariantCulture, $"between(t,{p.Start.TotalSeconds:0.###},{p.End.TotalSeconds:0.###})")));

        return
        [
            "-map", "0:a:0", "-vn", "-sn", "-dn", "-map_metadata", "-1",
            "-af", $"aselect='{ranges}',asetpts=N/SR/TB",
            "-ac", "1", "-ar", FfmpegVoiceSampleEncoder.SAMPLE_RATE.ToString(CultureInfo.InvariantCulture), "-c:a", "flac",
            "-f", "flac",
        ];
    }
}
