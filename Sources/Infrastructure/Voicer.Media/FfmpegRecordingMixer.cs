using System.Globalization;
using System.Text;
using Voicer.Core.Capture;
using Voicer.Media.Ffmpeg;

namespace Voicer.Media;

/// <summary>
/// <see cref="IRecordingMixer"/> that runs FFmpeg, without a shell: every track is levelled (<c>dynaudnorm</c>, so a
/// quiet microphone and a loud call are both heard), delayed to its moment (<c>adelay</c>) and the tracks are summed
/// without being divided by their number (<c>amix … normalize=0</c>), into mono, 48 kHz FLAC.
/// </summary>
public sealed class FfmpegRecordingMixer : IRecordingMixer
{
    /// <summary>
    /// The levelling of a track: frames of half a second, a gentle window, at most ten times louder.
    /// </summary>
    private const string LEVELLING = "dynaudnorm=f=500:g=31:m=10";

    /// <summary>
    /// The locator of FFmpeg.
    /// </summary>
    private readonly IFfmpegLocator _locator;

    /// <summary>
    /// Initializes a new instance of the <see cref="FfmpegRecordingMixer"/> class.
    /// </summary>
    /// <param name="locator">The locator of FFmpeg.</param>
    public FfmpegRecordingMixer(IFfmpegLocator locator)
    {
        _locator = locator ?? throw new ArgumentNullException(nameof(locator));
    }

    /// <inheritdoc />
    public Task MixAsync(IReadOnlyList<CaptureTrack> tracks, string destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        if (tracks.Count == 0)
        {
            throw new ArgumentException("At least one track is needed.", nameof(tracks));
        }

        return FfmpegConversion.RunAsync(_locator, [.. tracks.Select(t => t.FilePath)], destination, OutputOptions(tracks), null, cancellationToken);
    }

    /// <summary>
    /// Gives the options of the output: the filter graph of the mix and the format.
    /// </summary>
    /// <param name="tracks">The tracks, in the order of the inputs.</param>
    /// <returns>The options.</returns>
    internal static IReadOnlyList<string> OutputOptions(IReadOnlyList<CaptureTrack> tracks)
    {
        var graph = new StringBuilder();
        for (var i = 0; i < tracks.Count; i++)
        {
            var delay = (long)Math.Max(0, tracks[i].Start.TotalMilliseconds);
            graph.Append(CultureInfo.InvariantCulture, $"[{i}:a]{LEVELLING},adelay={delay}:all=1[a{i}];");
        }

        for (var i = 0; i < tracks.Count; i++)
        {
            graph.Append(CultureInfo.InvariantCulture, $"[a{i}]");
        }

        graph.Append(CultureInfo.InvariantCulture, $"amix=inputs={tracks.Count}:duration=longest:dropout_transition=0:normalize=0[out]");

        return
        [
            "-filter_complex", graph.ToString(),
            "-map", "[out]", "-map_metadata", "-1",
            "-ac", "1", "-ar", FfmpegVoiceSampleEncoder.SAMPLE_RATE.ToString(CultureInfo.InvariantCulture), "-c:a", "flac",
            "-f", "flac",
        ];
    }
}
