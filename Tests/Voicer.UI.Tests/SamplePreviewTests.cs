using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Synthesis;
using Voicer.UI.Services.Voices;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the listening to a sample of the library: one sample at a time, stopped by a second click, by another
/// sample or by its own end, and its file given back each time.
/// </summary>
public sealed class SamplePreviewTests : IDisposable
{
    /// <summary>
    /// The first sample.
    /// </summary>
    private static readonly VoiceSample _anna = new(5, "Anna", string.Empty, VoiceSampleOrigin.File, TimeSpan.FromSeconds(18), DateTimeOffset.UnixEpoch);

    /// <summary>
    /// The second sample.
    /// </summary>
    private static readonly VoiceSample _boris = new(6, "Boris", string.Empty, VoiceSampleOrigin.File, TimeSpan.FromSeconds(12), DateTimeOffset.UnixEpoch);

    /// <summary>
    /// The library that hands the files out.
    /// </summary>
    private readonly IVoiceLibrary _library = Substitute.For<IVoiceLibrary>();

    /// <summary>
    /// The players created, in order.
    /// </summary>
    private readonly List<IAudioPlayer> _players = [];

    /// <summary>
    /// The fake clock.
    /// </summary>
    private readonly FakeTimeProvider _time = new();

    /// <summary>
    /// The preview under test.
    /// </summary>
    private readonly SamplePreview _preview;

    /// <summary>
    /// Initializes a new instance of the <see cref="SamplePreviewTests"/> class.
    /// </summary>
    public SamplePreviewTests()
    {
        _library.ExportAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(call => $"sample-{call.Arg<long>()}.flac");
        _preview = new SamplePreview(
            _library,
            (_, _) =>
            {
                var player = Substitute.For<IAudioPlayer>();
                player.State.Returns(PlaybackState.Playing);
                _players.Add(player);

                return player;
            },
            _time);
    }

    /// <summary>
    /// Stops what plays.
    /// </summary>
    public void Dispose()
    {
        _preview.Dispose();
    }

    /// <summary>
    /// A first click plays the sample, a second one stops it and gives its file back.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Toggle_PlaysThenStops_AndReleasesTheFile()
    {
        var changes = 0;
        _preview.Changed += (_, _) => changes++;

        await _preview.ToggleAsync(_anna, CancellationToken.None);

        _players.Should().ContainSingle();
        _players[0].Received(1).Play();
        _preview.PlayingId.Should().Be(5);
        changes.Should().Be(1);

        await _preview.ToggleAsync(_anna, CancellationToken.None);

        _players[0].Received(1).Dispose();
        _library.Received(1).Release("sample-5.flac");
        _preview.PlayingId.Should().BeNull();
        changes.Should().Be(2);
    }

    /// <summary>
    /// Another sample stops the one that plays and plays itself.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Toggle_AnotherSample_StopsTheFirst()
    {
        await _preview.ToggleAsync(_anna, CancellationToken.None);
        await _preview.ToggleAsync(_boris, CancellationToken.None);

        _players.Should().HaveCount(2);
        _players[0].Received(1).Dispose();
        _library.Received(1).Release("sample-5.flac");
        _players[1].Received(1).Play();
        _preview.PlayingId.Should().Be(6);
    }

    /// <summary>
    /// A sample that has played to its end stops the preview by itself.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task TheEndOfTheSample_StopsThePreview()
    {
        await _preview.ToggleAsync(_anna, CancellationToken.None);

        _players[0].State.Returns(PlaybackState.Ended);
        _time.Advance(TimeSpan.FromMilliseconds(300));

        _preview.PlayingId.Should().BeNull();
        _players[0].Received(1).Dispose();
        _library.Received(1).Release("sample-5.flac");
    }

    /// <summary>
    /// A sample no longer in the library plays nothing.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Toggle_OfAGoneSample_PlaysNothing()
    {
        _library.ExportAsync(5, Arg.Any<CancellationToken>()).Returns((string?)null);

        await _preview.ToggleAsync(_anna, CancellationToken.None);

        _players.Should().BeEmpty();
        _preview.PlayingId.Should().BeNull();
    }
}
