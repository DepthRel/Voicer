using FluentAssertions;
using Voicer.Audio.Linux;

namespace Voicer.Audio.Tests;

/// <summary>
/// Tests of how the streams applications play are read from the output of <c>pactl -f json list sink-inputs</c>.
/// </summary>
public sealed class PulseStreamsTests
{
    /// <summary>
    /// Every stream gives its index, program and name; one without a program is named by its application, and one with
    /// neither is left out.
    /// </summary>
    [Fact]
    public void Parse_ReadsTheStreams()
    {
        const string JSON = """
            [
              { "index": 42, "properties": { "application.name": "Firefox", "application.process.binary": "firefox" } },
              { "index": 43, "properties": { "application.name": "Spotify" } },
              { "index": 44, "properties": { "media.name": "nothing" } },
              { "properties": { "application.name": "no index" } }
            ]
            """;

        PulseStreams.Parse(JSON).Should().Equal(
            new SinkInput(42, "firefox", "Firefox"),
            new SinkInput(43, "Spotify", "Spotify"));
    }

    /// <summary>
    /// An answer that is not a list gives nothing.
    /// </summary>
    [Fact]
    public void Parse_OfSomethingElse_IsEmpty()
    {
        PulseStreams.Parse("{}").Should().BeEmpty();
    }
}
