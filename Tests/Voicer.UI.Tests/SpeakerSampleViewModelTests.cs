using FluentAssertions;
using NSubstitute;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Synthesis;
using Voicer.Media;
using Voicer.UI.Services.History;
using Voicer.UI.Services.Voices;
using Voicer.UI.ViewModels.Dialogs;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the sample made from a voice of a record: the chosen pieces are cut from the kept sound and saved into the
/// library as a sample from the history; a voice that says too little gets a word instead.
/// </summary>
public sealed class SpeakerSampleViewModelTests : IDisposable
{
    /// <summary>
    /// The temporary folder of the test.
    /// </summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "voicer-speaker-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// The library.
    /// </summary>
    private readonly IVoiceLibrary _library = Substitute.For<IVoiceLibrary>();

    /// <summary>
    /// The cutter of the pieces; it writes a few bytes and reports twenty seconds.
    /// </summary>
    private readonly IVoiceSampleCutter _cutter = Substitute.For<IVoiceSampleCutter>();

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerSampleViewModelTests"/> class.
    /// </summary>
    public SpeakerSampleViewModelTests()
    {
        _cutter.CutAsync(default!, default!, default!, default).ReturnsForAnyArgs(call =>
        {
            File.WriteAllBytes(call.ArgAt<string>(2), [1]);

            return TimeSpan.FromSeconds(20);
        });
    }

    /// <summary>
    /// Removes the temporary folder.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// The pieces of the voice are cut from the kept sound; saving adds a sample from the history under the voice's name,
    /// and closing removes the temporary file.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Prepare_ThenSave_AddsASampleFromTheHistory()
    {
        SamplePiece[] pieces = [new(TimeSpan.Zero, TimeSpan.FromSeconds(20))];
        _library.ImportAsync(default!, default, default, default, default).ReturnsForAnyArgs(
            new VoiceSample(3, "Anna", "from \"talk.mp4\"", VoiceSampleOrigin.History, TimeSpan.FromSeconds(20), DateTimeOffset.UnixEpoch));
        var panel = Panel(pieces);

        await panel.PrepareAsync();
        await panel.SaveCommand.ExecuteAsync(null);

        await _cutter.Received(1).CutAsync("record.ogg", pieces, Arg.Is<string>(f => f.EndsWith(".flac")), Arg.Any<CancellationToken>());
        await _library.Received(1).ImportAsync(Arg.Any<string>(), "Anna", "from \"talk.mp4\"", VoiceSampleOrigin.History, Arg.Any<CancellationToken>());
        panel.Status.Should().Be(TestTexts.English.Format("SpeakerSample.Saved", "Anna"));
        panel.SaveCommand.CanExecute(null).Should().BeFalse("it is saved already");

        panel.Dispose();
        Directory.EnumerateFiles(_folder).Should().BeEmpty();
    }

    /// <summary>
    /// A voice with nothing long enough to take says so and offers nothing to save.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Prepare_OfTooLittleSpeech_SaysSo()
    {
        var panel = Panel([]);

        await panel.PrepareAsync();

        panel.ErrorMessage.Should().Be(TestTexts.English.Get("SpeakerSample.TooShort"));
        panel.SaveCommand.CanExecute(null).Should().BeFalse();
        await _cutter.DidNotReceiveWithAnyArgs().CutAsync(default!, default!, default!, default);
    }

    /// <summary>
    /// Creates the panel of a voice named Anna of the record <c>talk.mp4</c>.
    /// </summary>
    /// <param name="pieces">The pieces of the voice.</param>
    /// <returns>The panel.</returns>
    private SpeakerSampleViewModel Panel(IReadOnlyList<SamplePiece> pieces)
    {
        return new SpeakerSampleViewModel(
            TestTexts.English,
            _library,
            _cutter,
            new TemporaryAudioFolder(_folder),
            (_, _) => Substitute.For<IAudioPlayer>(),
            "record.ogg",
            pieces,
            "Anna",
            "from \"talk.mp4\"");
    }
}
