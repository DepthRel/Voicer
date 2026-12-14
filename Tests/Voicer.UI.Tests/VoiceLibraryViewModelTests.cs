using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Protocol;
using Voicer.Core.Synthesis;
using Voicer.Media.Ffmpeg;
using Voicer.UI.Services.Capture;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.Services.Voices;
using Voicer.UI.ViewModels.Dialogs;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the window of the voice library: it lists the samples, adds one from a file, keeps or reverts an edited
/// name, deletes after asking, and stops the listening it started.
/// </summary>
public sealed class VoiceLibraryViewModelTests : IDisposable
{
    /// <summary>
    /// The newest sample.
    /// </summary>
    private static readonly VoiceSample _anna = new(5, "Anna", "calm", VoiceSampleOrigin.Microphone, TimeSpan.FromSeconds(18), DateTimeOffset.UnixEpoch.AddDays(2));

    /// <summary>
    /// The older sample.
    /// </summary>
    private static readonly VoiceSample _boris = new(4, "Boris", string.Empty, VoiceSampleOrigin.File, TimeSpan.FromSeconds(30), DateTimeOffset.UnixEpoch.AddDays(1));

    /// <summary>
    /// The library.
    /// </summary>
    private readonly IVoiceLibrary _library = Substitute.For<IVoiceLibrary>();

    /// <summary>
    /// The listening to a sample.
    /// </summary>
    private readonly ISamplePreview _preview = Substitute.For<ISamplePreview>();

    /// <summary>
    /// The dialogs.
    /// </summary>
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    /// <summary>
    /// The locator of FFmpeg; FFmpeg is found by default.
    /// </summary>
    private readonly IFfmpegLocator _ffmpeg = Substitute.For<IFfmpegLocator>();

    /// <summary>
    /// The view model under test.
    /// </summary>
    private readonly VoiceLibraryViewModel _view;

    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceLibraryViewModelTests"/> class.
    /// </summary>
    public VoiceLibraryViewModelTests()
    {
        _ffmpeg.Locate().Returns(@"C:\tools\ffmpeg.exe");
        _library.ListAsync(Arg.Any<CancellationToken>()).Returns([_anna, _boris]);
        _view = new VoiceLibraryViewModel(TestTexts.English, _library, _preview, _dialogs, _ffmpeg, CreateRecorder);
    }

    /// <summary>
    /// Gets the capture process of the panel that records a sample.
    /// </summary>
    private ICaptureClient Capture { get; } = Substitute.For<ICaptureClient>();

    /// <summary>
    /// Releases the view model.
    /// </summary>
    public void Dispose()
    {
        _view.Dispose();
    }

    /// <summary>
    /// The samples are listed as the library gives them, the newest first; an empty library says it is empty.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Load_ListsTheSamples_NewestFirst()
    {
        await _view.LoadAsync();

        _view.Samples.Select(s => s.Name).Should().Equal("Anna", "Boris");
        _view.IsEmpty.Should().BeFalse();
        _view.Samples[0].OriginText.Should().Be(TestTexts.English.Get("VoiceLibrary.Origin.Microphone"));

        _library.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        await _view.LoadAsync();

        _view.IsEmpty.Should().BeTrue();
    }

    /// <summary>
    /// A sample added from a file comes first.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Import_AddsTheSampleOnTop()
    {
        await _view.LoadAsync();
        var carla = new VoiceSample(6, "Carla", string.Empty, VoiceSampleOrigin.File, TimeSpan.FromSeconds(9), DateTimeOffset.UnixEpoch.AddDays(3));
        _dialogs.PickMediaFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>()).Returns(@"C:\x\carla.mp3");
        _library.ImportFileAsync(@"C:\x\carla.mp3", Arg.Any<CancellationToken>()).Returns(carla);

        await _view.ImportFromFileCommand.ExecuteAsync(null);

        _view.Samples.Select(s => s.Name).Should().Equal("Carla", "Anna", "Boris");
        _view.HasError.Should().BeFalse();
    }

    /// <summary>
    /// Without FFmpeg the window says so and does not open the picker.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Import_WithoutFfmpeg_ShowsTheProblem_AndOpensNoPicker()
    {
        _ffmpeg.Locate().Returns((string?)null);

        await _view.ImportFromFileCommand.ExecuteAsync(null);

        _view.ErrorMessage.Should().Be(TestTexts.English.Get("Transcription.FfmpegMissing"));
        await _dialogs.DidNotReceiveWithAnyArgs().PickMediaFileAsync(default!, default!, default!);
    }

    /// <summary>
    /// A file that cannot be added is reported, and nothing is added.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Import_Failure_ShowsTheProblem_AndAddsNothing()
    {
        await _view.LoadAsync();
        _dialogs.PickMediaFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>()).Returns(@"C:\x\silent.mp4");
        _library.ImportFileAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidDataException("no sound"));

        await _view.ImportFromFileCommand.ExecuteAsync(null);

        _view.Samples.Should().HaveCount(2);
        _view.ErrorMessage.Should().Be(TestTexts.English.Format("VoiceLibrary.ImportFailed", "no sound"));
        _view.IsImporting.Should().BeFalse();
    }

    /// <summary>
    /// A name typed empty gives the field the kept name back.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Commit_WithAnEmptyName_RevertsTheItem()
    {
        await _view.LoadAsync();
        var item = _view.Samples[0];
        _library.UpdateAsync(_anna, "  ", "calm", Arg.Any<CancellationToken>()).Returns((VoiceSample?)null);

        item.Name = "  ";
        await item.CommitCommand.ExecuteAsync(null);

        item.Name.Should().Be("Anna");
    }

    /// <summary>
    /// A change that cannot be kept is reported, and the field gets the kept name back.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Commit_Failure_RevertsAndShowsTheProblem()
    {
        await _view.LoadAsync();
        var item = _view.Samples[0];
        _library.UpdateAsync(Arg.Any<VoiceSample>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("locked"));

        item.Description = "expressive";
        await item.CommitCommand.ExecuteAsync(null);

        item.Description.Should().Be("calm");
        _view.ErrorMessage.Should().Be(TestTexts.English.Format("VoiceLibrary.UpdateFailed", "locked"));
    }

    /// <summary>
    /// A kept change becomes what the item keeps, so Escape later puts the new value back.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Commit_KeepsTheChange()
    {
        await _view.LoadAsync();
        var item = _view.Samples[0];
        _library.UpdateAsync(_anna, "Anna", "expressive", Arg.Any<CancellationToken>()).Returns(_anna with { Description = "expressive" });

        item.Description = "expressive";
        await item.CommitCommand.ExecuteAsync(null);
        item.Description = "something else";
        item.RevertCommand.Execute(null);

        item.Description.Should().Be("expressive");
    }

    /// <summary>
    /// A refused question keeps the sample.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Delete_AsksFirst_AndKeepsTheSampleWhenRefused()
    {
        await _view.LoadAsync();
        _dialogs.ConfirmAsync(Arg.Any<ConfirmDialogViewModel>()).Returns(false);

        await _view.Samples[0].DeleteCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ConfirmAsync(Arg.Is<ConfirmDialogViewModel>(q => q.Message == TestTexts.English.Format("VoiceLibrary.DeleteMessage", "Anna")));
        await _library.DidNotReceiveWithAnyArgs().DeleteAsync(default, default);
        _view.Samples.Should().HaveCount(2);
    }

    /// <summary>
    /// Deleting the sample that plays stops it first, then removes it from the list.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Delete_OfThePlayingSample_StopsThePreview()
    {
        await _view.LoadAsync();
        _dialogs.ConfirmAsync(Arg.Any<ConfirmDialogViewModel>()).Returns(true);
        _preview.PlayingId.Returns(5L);
        _library.DeleteAsync(5, Arg.Any<CancellationToken>()).Returns(true);

        await _view.Samples[0].DeleteCommand.ExecuteAsync(null);

        Received.InOrder(() =>
        {
            _preview.Stop();
            _library.DeleteAsync(5, Arg.Any<CancellationToken>());
        });
        _view.Samples.Select(s => s.Name).Should().Equal("Boris");
    }

    /// <summary>
    /// The item that plays is marked as playing when the preview changes.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Play_MarksTheItemThatPlays()
    {
        await _view.LoadAsync();
        _preview.PlayingId.Returns(4L);

        await _view.Samples[1].PlayCommand.ExecuteAsync(null);
        _preview.Changed += Raise.Event();

        await _preview.Received(1).ToggleAsync(_boris, Arg.Any<CancellationToken>());
        _view.Samples.Select(s => s.IsPlaying).Should().Equal(false, true);
    }

    /// <summary>
    /// Closing the window stops the listening.
    /// </summary>
    [Fact]
    public void Dispose_StopsThePreview()
    {
        _view.Dispose();

        _preview.Received().Stop();
    }

    /// <summary>
    /// Record opens the panel, which starts the capture process; a saved recording comes on top and the panel closes.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Record_OpensThePanel_AndASavedSampleComesOnTop()
    {
        await _view.LoadAsync();
        var mine = new VoiceSample(7, "My voice", string.Empty, VoiceSampleOrigin.Microphone, TimeSpan.FromSeconds(12), DateTimeOffset.UnixEpoch.AddDays(3));
        _library.ImportAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), VoiceSampleOrigin.Microphone, Arg.Any<CancellationToken>()).Returns(mine);

        _view.RecordCommand.Execute(null);
        var recorder = _view.Recorder!;
        Capture.EventReceived += Raise.Event<EventHandler<CaptureEvent>>(Capture, new CaptureEvent(CaptureEventKind.Sources) { Sources = [new CaptureSource("mic:A", CaptureSourceKind.Microphone, "A")] });
        recorder.StartCommand.Execute(null);
        Capture.EventReceived += Raise.Event<EventHandler<CaptureEvent>>(Capture, new CaptureEvent(CaptureEventKind.TrackClosed) { Track = new CaptureTrack("mic:A", "track-01.wav", TimeSpan.Zero, TimeSpan.FromSeconds(12)) });
        Capture.EventReceived += Raise.Event<EventHandler<CaptureEvent>>(Capture, new CaptureEvent(CaptureEventKind.Stopped));
        await recorder.SaveCommand.ExecuteAsync(null);

        Capture.Received(1).Start();
        _view.HasRecorder.Should().BeFalse();
        _view.Samples[0].Name.Should().Be("My voice");
        Capture.Received(1).Dispose();
    }

    /// <summary>
    /// Creates the panel that records a sample, over <see cref="Capture"/>.
    /// </summary>
    /// <returns>The panel.</returns>
    private SampleRecorderViewModel CreateRecorder()
    {
        return new SampleRecorderViewModel(
            TestTexts.English,
            Capture,
            _library,
            (_, _) => Substitute.For<IAudioPlayer>(),
            Substitute.For<ISettingsStore>(),
            new TemporaryRecordings(Path.Combine(Path.GetTempPath(), "voicer-recorder-" + Guid.NewGuid().ToString("N"))),
            new RecordingGate());
    }
}
