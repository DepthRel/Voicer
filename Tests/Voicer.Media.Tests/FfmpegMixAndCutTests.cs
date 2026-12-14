using FluentAssertions;
using Voicer.Core.Capture;
using Voicer.Core.Synthesis;

namespace Voicer.Media.Tests;

/// <summary>
/// Tests of the arguments FFmpeg gets to mix the tracks of a recording and to cut a sample out of a record.
/// </summary>
public sealed class FfmpegMixAndCutTests
{
    /// <summary>
    /// Every track is levelled and delayed to its moment, and the tracks are summed without normalization.
    /// </summary>
    [Fact]
    public void Mix_DelaysEveryTrack_AndSumsThem()
    {
        CaptureTrack[] tracks =
        [
            new("mic:A", "a.wav", TimeSpan.Zero),
            new("app:teams.exe", "b.wav", TimeSpan.FromSeconds(2.5)),
        ];

        var options = FfmpegRecordingMixer.OutputOptions(tracks);
        var graph = options[options.ToList().IndexOf("-filter_complex") + 1];

        graph.Should().Contain("[0:a]dynaudnorm").And.Contain("adelay=0:all=1[a0]");
        graph.Should().Contain("[1:a]dynaudnorm").And.Contain("adelay=2500:all=1[a1]");
        graph.Should().EndWith("[a0][a1]amix=inputs=2:duration=longest:dropout_transition=0:normalize=0[out]");
        options.Should().ContainInOrder("-map", "[out]");
        options.Should().ContainInOrder("-ac", "1", "-ar", "48000", "-c:a", "flac");
    }

    /// <summary>
    /// The pieces of a sample are kept with one selection, written the same whatever the culture.
    /// </summary>
    [Fact]
    public void Cut_KeepsThePieces()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
        try
        {
            var options = FfmpegVoiceSampleCutter.OutputOptions([
                new SamplePiece(TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(4)),
                new SamplePiece(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12.25)),
            ]);

            options.Should().ContainInOrder("-af", "aselect='between(t,1.5,4)+between(t,10,12.25)',asetpts=N/SR/TB");
            options.Should().ContainInOrder("-c:a", "flac", "-f", "flac");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }
}
