using FluentAssertions;

namespace Voicer.Media.Tests;

/// <summary>
/// Tests of how a sample of the voice library is encoded: its first thirty seconds, mono, 48 kHz FLAC.
/// </summary>
public sealed class FfmpegVoiceSampleEncoderTests
{
    /// <summary>
    /// FFmpeg is asked for thirty seconds of mono 48 kHz sound in FLAC.
    /// </summary>
    [Fact]
    public void OutputOptions_TakeThirtySecondsMonoFlac()
    {
        var options = FfmpegVoiceSampleEncoder.OutputOptions;

        options.Should().ContainInOrder("-t", "30");
        options.Should().ContainInOrder("-ac", "1", "-ar", "48000");
        options.Should().ContainInOrder("-c:a", "flac", "-f", "flac");
    }

    /// <summary>
    /// A short source keeps its length; a long one is kept for thirty seconds only.
    /// </summary>
    [Fact]
    public void Capped_KeepsShortAndCutsLong()
    {
        FfmpegVoiceSampleEncoder.Capped(TimeSpan.FromSeconds(18)).Should().Be(TimeSpan.FromSeconds(18));
        FfmpegVoiceSampleEncoder.Capped(TimeSpan.FromMinutes(5)).Should().Be(TimeSpan.FromSeconds(30));
    }
}
