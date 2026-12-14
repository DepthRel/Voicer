using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Protocol;
using Voicer.Media;
using Voicer.UI.Enums;
using Voicer.UI.Services.Capture;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.ViewModels.Dialogs;
using Voicer.UI.ViewModels.Pages;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the panel that records sound on the Transcription tab: remembered sources, a recording mixed into the source,
/// one recording at a time, a long recording dropped only after asking, and an application that comes back.
/// </summary>
public sealed class SoundRecorderViewModelTests : IDisposable
{
    /// <summary>
    /// The microphone.
    /// </summary>
    private static readonly CaptureSource _microphone = new("mic:A", CaptureSourceKind.Microphone, "A");

    /// <summary>
    /// An application.
    /// </summary>
    private static readonly CaptureSource _teams = new("app:ms-teams.exe", CaptureSourceKind.Application, "Microsoft Teams");

    /// <summary>
    /// The folder of the recordings of the test.
    /// </summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "voicer-sound-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// The capture process.
    /// </summary>
    private readonly ICaptureClient _capture = Substitute.For<ICaptureClient>();

    /// <summary>
    /// The mixer.
    /// </summary>
    private readonly IRecordingMixer _mixer = Substitute.For<IRecordingMixer>();

    /// <summary>
    /// The dialogs.
    /// </summary>
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    /// <summary>
    /// The settings; the application was checked last time.
    /// </summary>
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();

    /// <summary>
    /// The gate of the recordings.
    /// </summary>
    private readonly RecordingGate _gate = new();

    /// <summary>
    /// The recordings.
    /// </summary>
    private readonly RecordingStore _store;

    /// <summary>
    /// The panel under test.
    /// </summary>
    private readonly SoundRecorderViewModel _recorder;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundRecorderViewModelTests"/> class.
    /// </summary>
    public SoundRecorderViewModelTests()
    {
        _settings.Get("capture.sources").Returns("app:ms-teams.exe");
        _store = new RecordingStore(_folder);
        var mixdown = new RecordingMixdown(_store, _mixer, TestTexts.English);
        _recorder = new SoundRecorderViewModel(TestTexts.English, _capture, _store, mixdown, _gate, _settings, _dialogs, new FakeTimeProvider());
    }

    /// <summary>
    /// Releases the panel and removes the folder.
    /// </summary>
    public void Dispose()
    {
        _recorder.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// The sources are listed, microphones first, and the one checked last time is checked and opened.
    /// </summary>
    [Fact]
    public void Begin_ChecksAndOpensTheRememberedSources()
    {
        _recorder.Begin();
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_teams, _microphone] });

        _recorder.Sources.Select(s => (s.Id, s.IsChecked)).Should().Equal(("mic:A", false), ("app:ms-teams.exe", true));
        _capture.Received(1).Send(new CaptureCommand(CaptureCommandKind.Open) { SourceId = "app:ms-teams.exe" });
        _recorder.State.Should().Be(SoundRecorderState.Ready);
        _recorder.StartCommand.CanExecute(null).Should().BeTrue();
    }

    /// <summary>
    /// A finished recording is mixed from its tracks into a file named after its time, which becomes the source.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Stop_MixesTheTracksIntoTheSource()
    {
        string? finished = null;
        _recorder.Finished += (_, file) => finished = file;
        Ready();

        _recorder.StartCommand.Execute(null);
        var folder = Directory.EnumerateDirectories(_folder).Single();
        var track = Path.Combine(folder, "track-01.wav");
        await File.WriteAllBytesAsync(track, [1, 2, 3]);
        Emit(new CaptureEvent(CaptureEventKind.TrackOpened) { Track = new CaptureTrack("app:ms-teams.exe", track, TimeSpan.Zero) });
        _recorder.StopCommand.Execute(null);
        Emit(new CaptureEvent(CaptureEventKind.TrackClosed) { Track = new CaptureTrack("app:ms-teams.exe", track, TimeSpan.Zero, TimeSpan.FromSeconds(40)) });
        Emit(new CaptureEvent(CaptureEventKind.Stopped) { Elapsed = TimeSpan.FromSeconds(40) });

        await _mixer.Received(1).MixAsync(
            Arg.Is<IReadOnlyList<CaptureTrack>>(t => t.Count == 1 && t[0].FilePath == track),
            Arg.Is<string>(f => Path.GetDirectoryName(f) == folder && Path.GetFileName(f).StartsWith("Recording ")),
            Arg.Any<CancellationToken>());
        finished.Should().NotBeNull().And.StartWith(folder);
        _gate.TryEnter().Should().BeTrue("the recording ended and gave the gate back");
    }

    /// <summary>
    /// While another recording runs, a new one does not start.
    /// </summary>
    [Fact]
    public void Start_WhileAnotherRecordingRuns_IsRefused()
    {
        Ready();
        _gate.TryEnter();

        _recorder.StartCommand.Execute(null);

        _recorder.State.Should().Be(SoundRecorderState.Ready);
        _recorder.ErrorMessage.Should().Be(TestTexts.English.Get("Recording.Busy"));
        _capture.DidNotReceive().Send(Arg.Is<CaptureCommand>(c => c.Kind == CaptureCommandKind.Start));
    }

    /// <summary>
    /// A recording longer than a minute is dropped only after the user agrees, and is then deleted.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Cancel_OfALongRecording_AsksFirst()
    {
        var closed = false;
        _recorder.Closed += (_, _) => closed = true;
        Ready();
        _recorder.StartCommand.Execute(null);
        Emit(new CaptureEvent(CaptureEventKind.Levels) { Levels = [], Elapsed = TimeSpan.FromMinutes(5) });
        _dialogs.ConfirmAsync(Arg.Any<ConfirmDialogViewModel>()).Returns(false, true);

        await _recorder.CancelCommand.ExecuteAsync(null);
        _capture.DidNotReceive().Send(new CaptureCommand(CaptureCommandKind.Stop));

        await _recorder.CancelCommand.ExecuteAsync(null);
        Emit(new CaptureEvent(CaptureEventKind.Stopped));

        closed.Should().BeTrue();
        Directory.EnumerateDirectories(_folder).Should().BeEmpty();
        await _mixer.DidNotReceiveWithAnyArgs().MixAsync(default!, default!, default);
    }

    /// <summary>
    /// A checked application that stopped playing is opened again when it plays again.
    /// </summary>
    [Fact]
    public void ACheckedApplicationThatComesBack_IsOpenedAgain()
    {
        Ready();
        Emit(new CaptureEvent(CaptureEventKind.SourceLost) { SourceId = "app:ms-teams.exe" });
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_microphone] });

        _recorder.Sources.Single(s => s.IsApplication).IsAvailable.Should().BeFalse();

        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_microphone, _teams] });

        _capture.Received(2).Send(new CaptureCommand(CaptureCommandKind.Open) { SourceId = "app:ms-teams.exe" });
    }

    /// <summary>
    /// Begins the panel with the microphone and the remembered application listed.
    /// </summary>
    private void Ready()
    {
        _recorder.Begin();
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_microphone, _teams] });
    }

    /// <summary>
    /// Raises an event of the capture process.
    /// </summary>
    /// <param name="captureEvent">The event.</param>
    private void Emit(CaptureEvent captureEvent)
    {
        _capture.EventReceived += Raise.Event<EventHandler<CaptureEvent>>(_capture, captureEvent);
    }
}
