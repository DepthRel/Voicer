using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Protocol;
using Voicer.Core.Synthesis;
using Voicer.UI.Enums;
using Voicer.UI.Services.Capture;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Voices;
using Voicer.UI.ViewModels.Dialogs;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the panel that records a sample: it opens the remembered microphone, records up to thirty seconds, warns
/// about a silent microphone, and saves the recording into the library.
/// </summary>
public sealed class SampleRecorderViewModelTests : IDisposable
{
    /// <summary>
    /// The first microphone.
    /// </summary>
    private static readonly CaptureSource _a = new("mic:A", CaptureSourceKind.Microphone, "A");

    /// <summary>
    /// The second microphone.
    /// </summary>
    private static readonly CaptureSource _b = new("mic:B", CaptureSourceKind.Microphone, "B");

    /// <summary>
    /// The folder of the recordings of the test.
    /// </summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "voicer-recorder-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// The capture process.
    /// </summary>
    private readonly ICaptureClient _capture = Substitute.For<ICaptureClient>();

    /// <summary>
    /// The library.
    /// </summary>
    private readonly IVoiceLibrary _library = Substitute.For<IVoiceLibrary>();

    /// <summary>
    /// The settings.
    /// </summary>
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();

    /// <summary>
    /// The clock.
    /// </summary>
    private readonly FakeTimeProvider _clock = new();

    /// <summary>
    /// The panel under test.
    /// </summary>
    private readonly SampleRecorderViewModel _recorder;

    /// <summary>
    /// Initializes a new instance of the <see cref="SampleRecorderViewModelTests"/> class.
    /// </summary>
    public SampleRecorderViewModelTests()
    {
        _recorder = new SampleRecorderViewModel(TestTexts.English, _capture, _library, (_, _) => Substitute.For<IAudioPlayer>(), _settings, new TemporaryRecordings(_folder), new RecordingGate(), _clock);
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
    /// The panel starts the process, asks for the sources and opens the remembered microphone.
    /// </summary>
    [Fact]
    public void Begin_OpensTheRememberedMicrophone()
    {
        _settings.Get("capture.microphone").Returns("mic:B");

        _recorder.Begin();
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_a, _b] });

        _capture.Received(1).Start();
        _capture.Received(1).Send(new CaptureCommand(CaptureCommandKind.Sources));
        _capture.Received(1).Send(new CaptureCommand(CaptureCommandKind.Open) { SourceId = "mic:B" });
        _recorder.SelectedMicrophone.Should().Be(_b);
        _recorder.State.Should().Be(SampleRecorderState.Ready);
    }

    /// <summary>
    /// Another microphone closes the first one and is remembered.
    /// </summary>
    [Fact]
    public void ChangingTheMicrophone_ClosesTheOld_AndRemembersTheNew()
    {
        _recorder.Begin();
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_a, _b] });

        _recorder.SelectedMicrophone = _b;

        _capture.Received(1).Send(new CaptureCommand(CaptureCommandKind.Close) { SourceId = "mic:A" });
        _capture.Received(1).Send(new CaptureCommand(CaptureCommandKind.Open) { SourceId = "mic:B" });
        _settings.Received().Set("capture.microphone", "mic:B");
    }

    /// <summary>
    /// A recording stops by itself at thirty seconds.
    /// </summary>
    [Fact]
    public void Recording_StopsByItselfAtThirtySeconds()
    {
        _recorder.Begin();
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_a] });

        _recorder.StartCommand.Execute(null);
        Emit(new CaptureEvent(CaptureEventKind.Levels) { Levels = [new SourceLevel("mic:A", 0.5)], Elapsed = TimeSpan.FromSeconds(12) });

        _recorder.State.Should().Be(SampleRecorderState.Recording);
        _recorder.ElapsedText.Should().Be("0:12 / 0:30");
        _capture.Received(1).Send(Arg.Is<CaptureCommand>(c => c.Kind == CaptureCommandKind.Start && c.Folder!.StartsWith(_folder)));
        _capture.DidNotReceive().Send(new CaptureCommand(CaptureCommandKind.Stop));

        Emit(new CaptureEvent(CaptureEventKind.Levels) { Levels = [new SourceLevel("mic:A", 0.5)], Elapsed = TimeSpan.FromSeconds(30) });

        _capture.Received(1).Send(new CaptureCommand(CaptureCommandKind.Stop));
    }

    /// <summary>
    /// A finished recording is offered to save; saving adds it to the library as a microphone sample under the typed name.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Stopped_IsRecorded_AndSaveAddsItToTheLibrary()
    {
        var saved = new VoiceSample(9, "Me", "calm", VoiceSampleOrigin.Microphone, TimeSpan.FromSeconds(12), DateTimeOffset.UnixEpoch);
        _library.ImportAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<VoiceSampleOrigin>(), Arg.Any<CancellationToken>()).Returns(saved);
        VoiceSample? reported = null;
        _recorder.Saved += (_, sample) => reported = sample;
        _recorder.Begin();
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_a] });
        _recorder.StartCommand.Execute(null);

        Emit(new CaptureEvent(CaptureEventKind.TrackClosed) { Track = new CaptureTrack("mic:A", @"C:\r\track-01.wav", TimeSpan.Zero, TimeSpan.FromSeconds(12)) });
        Emit(new CaptureEvent(CaptureEventKind.Stopped) { Elapsed = TimeSpan.FromSeconds(12) });

        _recorder.State.Should().Be(SampleRecorderState.Recorded);
        _recorder.Name.Should().Be(TestTexts.English.Get("SampleRecorder.DefaultName"));

        _recorder.Name = "Me";
        _recorder.Description = "calm";
        await _recorder.SaveCommand.ExecuteAsync(null);

        await _library.Received(1).ImportAsync(@"C:\r\track-01.wav", "Me", "calm", VoiceSampleOrigin.Microphone, Arg.Any<CancellationToken>());
        reported.Should().Be(saved);
    }

    /// <summary>
    /// A microphone that stays silent for three seconds brings a hint; a sound takes it away.
    /// </summary>
    [Fact]
    public void Silence_ShowsTheHint_AfterThreeSeconds()
    {
        _recorder.Begin();
        Emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = [_a] });

        _clock.Advance(TimeSpan.FromSeconds(2));
        Emit(new CaptureEvent(CaptureEventKind.Levels) { Levels = [new SourceLevel("mic:A", 0)] });
        _recorder.ShowSilenceHint.Should().BeFalse();

        _clock.Advance(TimeSpan.FromSeconds(1.5));
        Emit(new CaptureEvent(CaptureEventKind.Levels) { Levels = [new SourceLevel("mic:A", 0)] });
        _recorder.ShowSilenceHint.Should().BeTrue();

        Emit(new CaptureEvent(CaptureEventKind.Levels) { Levels = [new SourceLevel("mic:A", 0.3)] });
        _recorder.ShowSilenceHint.Should().BeFalse();
        _recorder.Level.Should().Be(0.3);
    }

    /// <summary>
    /// A process that ends by itself leaves the panel unable to record, with a word about it.
    /// </summary>
    [Fact]
    public void ProcessEnd_ShowsTheProblem()
    {
        _recorder.Begin();

        _capture.Exited += Raise.Event();

        _recorder.State.Should().Be(SampleRecorderState.Unavailable);
        _recorder.ErrorMessage.Should().Be(TestTexts.English.Get("SampleRecorder.CaptureEnded"));
        _recorder.StartCommand.CanExecute(null).Should().BeFalse();
    }

    /// <summary>
    /// Closing the panel ends the capture process.
    /// </summary>
    [Fact]
    public void Dispose_EndsTheProcess()
    {
        _recorder.Begin();

        _recorder.Dispose();

        _capture.Received(1).Dispose();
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
