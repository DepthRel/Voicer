using FluentAssertions;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Protocol;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of the lines between the application and its capture process: commands and events come back as they were
/// written, and a line that is not one is ignored.
/// </summary>
public sealed class CaptureProtocolTests
{
    /// <summary>
    /// A command is read back as it was written.
    /// </summary>
    [Fact]
    public void Command_RoundTrips()
    {
        var command = new CaptureCommand(CaptureCommandKind.Start) { Folder = @"C:\Data\Temp\Recordings\1" };

        var line = CaptureProtocol.Serialize(command);

        line.Should().NotContain("\n");
        CaptureProtocol.TryParseCommand(line, out var parsed).Should().BeTrue();
        parsed.Should().Be(command);
    }

    /// <summary>
    /// An event with its sources, levels and track is read back as it was written.
    /// </summary>
    [Fact]
    public void Event_RoundTrips()
    {
        var sources = new[] { new CaptureSource("mic:USB", CaptureSourceKind.Microphone, "USB") };
        var levels = new[] { new SourceLevel("mic:USB", 0.25) };
        var track = new CaptureTrack("mic:USB", @"C:\r\track-01.wav", TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(20));
        var captureEvent = new CaptureEvent(CaptureEventKind.TrackClosed)
        {
            Sources = sources,
            Levels = levels,
            Track = track,
            Elapsed = TimeSpan.FromSeconds(21.5),
            Error = CaptureErrorCode.WriteFailed,
        };

        CaptureProtocol.TryParseEvent(CaptureProtocol.Serialize(captureEvent), out var parsed).Should().BeTrue();

        parsed!.Kind.Should().Be(CaptureEventKind.TrackClosed);
        parsed.Sources.Should().Equal(sources);
        parsed.Levels.Should().Equal(levels);
        parsed.Track.Should().Be(track);
        parsed.Elapsed.Should().Be(TimeSpan.FromSeconds(21.5));
        parsed.Error.Should().Be(CaptureErrorCode.WriteFailed);
    }

    /// <summary>
    /// Text a native library printed by itself, or broken JSON, is not an event or a command.
    /// </summary>
    /// <param name="line">The line.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ALSA lib pcm.c: unknown PCM")]
    [InlineData("{ broken")]
    public void NotALine_IsIgnored(string? line)
    {
        CaptureProtocol.TryParseEvent(line, out _).Should().BeFalse();
        CaptureProtocol.TryParseCommand(line, out _).Should().BeFalse();
    }
}
