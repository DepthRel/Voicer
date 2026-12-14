using FluentAssertions;
using NSubstitute;
using Voicer.Core.Devices;
using Voicer.Core.Diagnostics;
using Voicer.Core.Enums;
using Voicer.Core.History;
using Voicer.Core.Models;
using Voicer.Core.Summaries;
using Voicer.Core.Transcripts;
using Voicer.Media;
using Voicer.Media.Ffmpeg;
using Voicer.Speech.Speakers;
using Voicer.UI.Enums;
using Voicer.UI.Services.Capture;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.Services.History;
using Voicer.UI.Services.Summaries;
using Voicer.UI.Services.Transcription;
using Voicer.UI.Services.Worker;
using Voicer.UI.ViewModels.Dialogs;
using Voicer.UI.ViewModels.Items;
using Voicer.UI.ViewModels.Pages;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the transcription page: when the recognition can start and which files are taken.
/// </summary>
public sealed class TranscriptionViewModelTests
{
    /// <summary>
    /// The store of the models.
    /// </summary>
    private readonly IModelStore _store = Substitute.For<IModelStore>();

    /// <summary>
    /// The worker.
    /// </summary>
    private readonly IWorkerClient _worker = Substitute.For<IWorkerClient>();

    /// <summary>
    /// The runner of the recognition.
    /// </summary>
    private readonly ITranscriptionRunner _runner = Substitute.For<ITranscriptionRunner>();

    /// <summary>
    /// The locator of FFmpeg.
    /// </summary>
    private readonly IFfmpegLocator _ffmpeg = Substitute.For<IFfmpegLocator>();

    /// <summary>
    /// Keeps the recognized texts in the history.
    /// </summary>
    private readonly IRecordKeeper _keeper = Substitute.For<IRecordKeeper>();

    /// <summary>
    /// Opens the window of a record.
    /// </summary>
    private readonly IRecordViewer _viewer = Substitute.For<IRecordViewer>();

    /// <summary>
    /// Writes and keeps the summaries.
    /// </summary>
    private readonly IRecordSummaryService _summaries = Substitute.For<IRecordSummaryService>();

    /// <summary>
    /// The dialogs: the file picker and the questions.
    /// </summary>
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    /// <summary>
    /// Checks the chosen files; every file is taken as it is named unless a test says otherwise.
    /// </summary>
    private readonly ISourceFileInspector _inspector = Substitute.For<ISourceFileInspector>();

    /// <summary>
    /// Gives the recognition the detector of speech; it is ready unless a test says otherwise.
    /// </summary>
    private readonly ISpeechDetectorSource _detector = Substitute.For<ISpeechDetectorSource>();

    /// <summary>
    /// Gives the recognition the models of the speakers; they are ready unless a test says otherwise.
    /// </summary>
    private readonly ISpeakerModelSource _speakerModels = Substitute.For<ISpeakerModelSource>();

    /// <summary>
    /// Keeps the choices about the speakers; none are kept unless a test says otherwise.
    /// </summary>
    private readonly ISpeakerPreferencesStore _speakerPreferences = Substitute.For<ISpeakerPreferencesStore>();

    /// <summary>
    /// The processes of the recognition the meter reads; none runs unless a test says otherwise.
    /// </summary>
    private readonly IProcessSampler _processes = Substitute.For<IProcessSampler>();

    /// <summary>
    /// The places of the settings the page opened, in order.
    /// </summary>
    private readonly List<SettingsSection> _opened = [];

    /// <summary>
    /// The page under test.
    /// </summary>
    private readonly TranscriptionViewModel _page;

    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionViewModelTests"/> class.
    /// </summary>
    public TranscriptionViewModelTests()
    {
        _inspector.InspectAsync(default!, default).ReturnsForAnyArgs(call => call.Arg<string>() is { } path ? new SourceFile(Path.GetFullPath(path), 1024) : null!);
        _detector.IsReady.Returns(true);
        _detector.File.Returns("vad.bin");
        _speakerModels.IsReady.Returns(true);
        _speakerModels.SegmentationFile.Returns("seg.onnx");
        _speakerModels.EmbeddingFile.Returns("emb.onnx");
        _processes.Sample().Returns([]);
        _speakerPreferences.Load().Returns(SpeakerPreferences.Default);
        _page = Page();
    }

    /// <summary>
    /// Recognize is available only once a file, a model and a device are chosen.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_NeedsFileModelAndDevice()
    {
        _store.Installed().Returns([SpeechModelCatalog.WhisperLargeV3]);
        _worker.ListDevicesAsync(default).ReturnsForAnyArgs([new ComputeDevice(ComputeDeviceKind.Cpu, -1, "CPU", 1, 2)]);

        _page.RecognizeCommand.CanExecute(null).Should().BeFalse();
        (await _page.SetSourceAsync("talk.mp3")).Should().BeTrue();
        _page.RecognizeCommand.CanExecute(null).Should().BeFalse();

        _page.RefreshModels();
        await _page.LoadDevicesAsync();

        _page.SelectedModel.Should().Be(SpeechModelCatalog.WhisperLargeV3);
        _page.SelectedDevice.Should().NotBeNull();
        _page.RecognizeCommand.CanExecute(null).Should().BeTrue();
    }

    /// <summary>
    /// A discrete video card is chosen before an integrated one and before the processor.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task LoadDevices_PrefersADiscreteVideoCard()
    {
        _worker.ListDevicesAsync(default).ReturnsForAnyArgs(
        [
            new ComputeDevice(ComputeDeviceKind.IntegratedGpu, 0, "iGPU", 1, 2),
            new ComputeDevice(ComputeDeviceKind.Gpu, 1, "GPU", 1, 2),
            new ComputeDevice(ComputeDeviceKind.Cpu, -1, "CPU", 1, 2),
        ]);

        await _page.LoadDevicesAsync();

        _page.SelectedDevice!.Device.Name.Should().Be("GPU");
        _page.Devices.Should().HaveCount(3);
    }

    /// <summary>
    /// When the worker cannot list the devices, the processor is offered alone.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task LoadDevices_FallsBackToTheProcessor()
    {
        _worker.ListDevicesAsync(default).ReturnsForAnyArgs(Task.FromException<IReadOnlyList<ComputeDevice>>(new WorkerException("crash", null, 1)));

        await _page.LoadDevicesAsync();

        _page.Devices.Should().ContainSingle().Which.Device.Kind.Should().Be(ComputeDeviceKind.Cpu);
        _page.SelectedDevice!.Title.Should().Be(TestTexts.English.Get("Device.CpuUnnamed"));
    }

    /// <summary>
    /// A file that cannot hold sound is refused with a message.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task SetSource_RefusesOtherFiles()
    {
        (await _page.SetSourceAsync("notes.txt")).Should().BeFalse();

        _page.HasSource.Should().BeFalse();
        _page.ErrorMessage.Should().Be(TestTexts.English.Format("Transcription.Unsupported", "notes.txt"));
        await _inspector.DidNotReceiveWithAnyArgs().InspectAsync(default!, default);
    }

    /// <summary>
    /// A file that cannot be read is reported on the page, and the page stays as it was instead of failing.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task SetSource_ReportsAFileThatCannotBeRead()
    {
        _inspector.InspectAsync(default!, default).ReturnsForAnyArgs(Task.FromException<SourceFile>(new IOException("locked")));

        (await _page.SetSourceAsync("talk.mp3")).Should().BeFalse();

        _page.HasSource.Should().BeFalse();
        _page.IsLoadingSource.Should().BeFalse();
        _page.ErrorMessage.Should().Be(TestTexts.English.Format("Transcription.SourceFailed", "talk.mp3", "locked"));
    }

    /// <summary>
    /// While a file is checked the page says so, takes no other file and cannot start; then it shows the file.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task SetSource_ShowsTheCheckWhileItRuns()
    {
        var check = new TaskCompletionSource<SourceFile>();
        _inspector.InspectAsync(default!, default).ReturnsForAnyArgs(check.Task);

        var taking = _page.SetSourceAsync("talk.mp3");

        _page.IsLoadingSource.Should().BeTrue();
        _page.CanTakeSource.Should().BeFalse();
        _page.BrowseCommand.CanExecute(null).Should().BeFalse();
        (await _page.SetSourceAsync("other.mp3")).Should().BeFalse();

        check.SetResult(new SourceFile(Path.GetFullPath("talk.mp3"), 3 * 1024 * 1024));
        (await taking).Should().BeTrue();

        _page.IsLoadingSource.Should().BeFalse();
        _page.SourceName.Should().Be("talk.mp3");
        _page.SourceDetails.Should().Contain(TestTexts.English.Format("Units.Megabytes", 3.0));
    }
    /// <summary>
    /// A recognized text is kept in the history, and the result opens from there.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_KeepsTheTextInTheHistory()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>()).Returns(new KeptRecord(7, true, null));
        _viewer.OpenAsync(7, Arg.Any<CancellationToken>()).Returns(true);

        await _page.RecognizeCommand.ExecuteAsync(null);
        await _page.ShowResultCommand.ExecuteAsync(null);

        _page.Result.Should().Be(transcript);
        _page.HasError.Should().BeFalse();
        await _keeper.Received(1).KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>());
        await _viewer.Received(1).OpenAsync(7, Arg.Any<CancellationToken>());
        await _viewer.DidNotReceive().ShowAsync(Arg.Any<Transcript>());
    }

    /// <summary>
    /// When the history cannot keep the text, the failure is shown and the text of the session still opens.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_WhenTheHistoryFails_KeepsTheResult()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<KeptRecord>(new IOException("disk full")));

        await _page.RecognizeCommand.ExecuteAsync(null);
        await _page.ShowResultCommand.ExecuteAsync(null);

        _page.Result.Should().Be(transcript);
        _page.ErrorMessage.Should().Be(TestTexts.English.Format("Transcription.SaveFailed", "disk full"));
        await _viewer.DidNotReceiveWithAnyArgs().OpenAsync(default, default);
        await _viewer.Received(1).ShowAsync(transcript);
    }

    /// <summary>
    /// A sound that could not be kept is reported, and the text kept without it still opens from the history.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_WhenTheSoundIsNotKept_SaysSo()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>()).Returns(new KeptRecord(8, false, new InvalidDataException("no libopus")));
        _viewer.OpenAsync(8, Arg.Any<CancellationToken>()).Returns(true);

        await _page.RecognizeCommand.ExecuteAsync(null);
        await _page.ShowResultCommand.ExecuteAsync(null);

        _page.ErrorMessage.Should().Be(TestTexts.English.Format("Transcription.AudioNotSaved", "no libopus"));
        await _viewer.Received(1).OpenAsync(8, Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Without a server and a model the summary is not tried, and the settings are offered.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Summarize_WithoutSettings_OffersTheSettings()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>()).Returns(new KeptRecord(7, true, null));
        await _page.RecognizeCommand.ExecuteAsync(null);

        await _page.SummarizeCommand.ExecuteAsync(null);

        _page.ErrorMessage.Should().Be(TestTexts.English.Get("Summary.NotConfigured"));
        _page.FixSection.Should().Be(SettingsSection.Summaries);
        await _summaries.DidNotReceiveWithAnyArgs().SummarizeKeptAsync(default, default, default);

        _page.FixInSettingsCommand.Execute(null);
        _opened.Should().Equal(SettingsSection.Summaries);
    }

    /// <summary>
    /// The summary is written for the kept record, from the text the history keeps, then the record opens with it.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Summarize_WritesTheSummaryAndOpensTheRecord()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>()).Returns(new KeptRecord(7, true, null));
        _summaries.IsConfigured.Returns(true);
        _viewer.OpenAsync(7, Arg.Any<CancellationToken>()).Returns(true);
        await _page.RecognizeCommand.ExecuteAsync(null);

        await _page.SummarizeCommand.ExecuteAsync(null);

        await _summaries.Received(1).SummarizeKeptAsync(7, Arg.Any<IProgress<SummaryProgress>?>(), Arg.Any<CancellationToken>());
        await _viewer.Received(1).OpenAsync(7, Arg.Any<CancellationToken>());
        _page.IsBusy.Should().BeFalse();
        _page.HasError.Should().BeFalse();
    }

    /// <summary>
    /// A server that does not answer is reported on the page.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Summarize_ShowsAFailureOfTheServer()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>()).Returns(new KeptRecord(7, true, null));
        _summaries.IsConfigured.Returns(true);
        _summaries.SummarizeKeptAsync(default, default, default).ReturnsForAnyArgs(Task.FromException<RecordSummary>(new HttpRequestException("refused")));
        await _page.RecognizeCommand.ExecuteAsync(null);

        await _page.SummarizeCommand.ExecuteAsync(null);

        _page.ErrorMessage.Should().Be(TestTexts.English.Format("Transcription.SummaryFailed", "refused"));
        await _viewer.DidNotReceiveWithAnyArgs().OpenAsync(default, default);
    }

    /// <summary>
    /// The cancel button asks first: a declined question lets the recognition run on, a confirmed one stops it and
    /// leaves no result.
    /// </summary>
    /// <param name="confirmed">Whether the user confirms the question.</param>
    /// <returns>A task that completes with the test.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancel_AsksBeforeStopping(bool confirmed)
    {
        var transcript = await PrepareRecognitionAsync();
        var running = new TaskCompletionSource<Transcript>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        _runner.RunAsync(default!, default, default).ReturnsForAnyArgs(call =>
        {
            token = call.ArgAt<CancellationToken>(2);
            token.Register(() => running.TrySetCanceled(token));

            return running.Task;
        });
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));
        _dialogs.ConfirmAsync(default!).ReturnsForAnyArgs(confirmed);

        var recognition = _page.RecognizeCommand.ExecuteAsync(null);
        await _page.CancelCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ConfirmAsync(Arg.Is<ConfirmDialogViewModel>(q => q.Title == TestTexts.English.Get("Transcription.StopTitle")));
        token.IsCancellationRequested.Should().Be(confirmed);
        if (!confirmed)
        {
            _page.IsBusy.Should().BeTrue();
            running.SetResult(transcript);
        }

        await recognition;
        _page.IsBusy.Should().BeFalse();
        _page.HasResult.Should().Be(!confirmed);
    }

    /// <summary>
    /// The recognition hears only the speech: the detector of speech goes with the request.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_UsesTheDetectorOfSpeech()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));

        await _page.RecognizeCommand.ExecuteAsync(null);

        await _runner.Received(1).RunAsync(Arg.Is<TranscriptionRequest>(r => r.DetectorPath == "vad.bin"), Arg.Any<IProgress<TranscriptionProgress>?>(), Arg.Any<CancellationToken>());
        _page.Result.Should().Be(transcript);
        _page.HasError.Should().BeFalse();
    }

    /// <summary>
    /// A detector that is not downloaded is not downloaded by the recognition: the page says what it costs before, with the
    /// way to the settings, and the whole sound is recognized.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_WithoutTheDetector_RecognizesWithoutDownloading()
    {
        _detector.IsReady.Returns(false);
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));

        _page.IsDetectorMissing.Should().BeTrue();
        await _page.RecognizeCommand.ExecuteAsync(null);

        await _runner.Received(1).RunAsync(Arg.Is<TranscriptionRequest>(r => r.DetectorPath == null), Arg.Any<IProgress<TranscriptionProgress>?>(), Arg.Any<CancellationToken>());
        await _detector.DidNotReceiveWithAnyArgs().InstallAsync(default, default);
        _page.Result.Should().Be(transcript);
        _page.HasError.Should().BeFalse();

        _page.OpenSettingsCommand.Execute(SettingsSection.SpeechDetector);
        _opened.Should().Equal(SettingsSection.SpeechDetector);
    }

    /// <summary>
    /// The notice of a result can be closed; the result stays, and the next result shows its notice again.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task ResultNotice_ClosesAndComesBackWithTheNextResult()
    {
        await PrepareRecognitionAsync();
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));
        await _page.RecognizeCommand.ExecuteAsync(null);
        _page.ShowsResultNotice.Should().BeTrue();

        _page.CloseResultNoticeCommand.Execute(null);

        _page.ShowsResultNotice.Should().BeFalse();
        _page.HasResult.Should().BeTrue();

        await _page.RecognizeCommand.ExecuteAsync(null);
        _page.ShowsResultNotice.Should().BeTrue();
    }

    /// <summary>
    /// A recognition that tells the speakers apart passes the models and the chosen count, and names the voices of the
    /// result in the language of the user.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_WithSpeakers_PassesTheModelsAndNamesTheVoices()
    {
        await PrepareRecognitionAsync();
        var voiced = new Transcript("talk.mp3", "Whisper", "CPU", "en", DateTimeOffset.UnixEpoch,
        [
            new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(1), "Are you sure?", 0),
            new TranscriptSegment(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "Absolutely!", 1),
        ]);
        _runner.RunAsync(default!, default, default).ReturnsForAnyArgs(voiced);
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));
        _page.FindsSpeakers = true;
        _page.SpeakerCountIndex = 2;

        await _page.RecognizeCommand.ExecuteAsync(null);

        await _runner.Received(1).RunAsync(
            Arg.Is<TranscriptionRequest>(r => r.Speakers == new SpeakerSearch("seg.onnx", "emb.onnx", 3)),
            Arg.Any<IProgress<TranscriptionProgress>?>(),
            Arg.Any<CancellationToken>());
        _page.Result!.Speakers.Should().Equal(TestTexts.English.Format("Speaker.Default", 1), TestTexts.English.Format("Speaker.Default", 2));
        _page.HasError.Should().BeFalse();
    }

    /// <summary>
    /// Without the choice the speakers are not told apart and their models are not asked for.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_WithoutSpeakers_DoesNotAskForTheirModels()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));

        await _page.RecognizeCommand.ExecuteAsync(null);

        await _runner.Received(1).RunAsync(Arg.Is<TranscriptionRequest>(r => r.Speakers == null), Arg.Any<IProgress<TranscriptionProgress>?>(), Arg.Any<CancellationToken>());
        _page.Result.Should().Be(transcript);
        _page.Result!.Speakers.Should().BeEmpty();
    }

    /// <summary>
    /// The user asked for the voices, so models that are not downloaded stop the recognition, which never downloads them,
    /// and the problem leads to the place of the settings where they are downloaded.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_WithoutTheSpeakerModels_StopsAndLeadsToTheSettings()
    {
        await PrepareRecognitionAsync();
        _page.FindsSpeakers = true;
        _speakerModels.IsReady.Returns(false);

        await _page.RecognizeCommand.ExecuteAsync(null);

        await _runner.DidNotReceiveWithAnyArgs().RunAsync(default!, default, default);
        await _speakerModels.DidNotReceiveWithAnyArgs().InstallAsync(default, default);
        _page.ErrorMessage.Should().Be(TestTexts.English.Get("Transcription.SpeakersMissing"));
        _page.FixSection.Should().Be(SettingsSection.SpeakerModels);
        _page.IsBusy.Should().BeFalse();
    }

    /// <summary>
    /// Turning the voices on while their models are not downloaded opens the settings where they are, and keeps the
    /// choice; with the models there, or when the choice is only read at the start, nothing opens.
    /// </summary>
    [Fact]
    public void FindsSpeakers_WithoutTheModels_LeadsToTheSettings()
    {
        _speakerModels.IsReady.Returns(false);
        _speakerPreferences.Load().Returns(new SpeakerPreferences(true, 0));
        var page = Page();
        _opened.Should().BeEmpty();

        page.FindsSpeakers = false;
        page.FindsSpeakers = true;

        _opened.Should().Equal(SettingsSection.SpeakerModels);
        page.FindsSpeakers.Should().BeTrue();

        _speakerModels.IsReady.Returns(true);
        page.FindsSpeakers = false;
        page.FindsSpeakers = true;
        _opened.Should().HaveCount(1);
    }

    /// <summary>
    /// While the recognition runs the page shows what it takes from the computer; once it ended, what it took at most.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recognize_MeasuresWhatItTakes()
    {
        var transcript = await PrepareRecognitionAsync();
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));
        _processes.Sample().Returns([new ProcessSample(5, 3L << 30, TimeSpan.Zero)]);
        string? during = null;
        _runner.RunAsync(default!, default, default).ReturnsForAnyArgs(async _ =>
        {
            await _page.Meter.RefreshAsync();
            during = _page.Meter.MemoryText;

            return transcript;
        });

        await _page.RecognizeCommand.ExecuteAsync(null);

        during.Should().Be(TestTexts.English.Format("Metrics.Memory", TestTexts.English.Format("Units.Gigabytes", 3.0)));
        _page.Meter.IsMeasuring.Should().BeFalse();
        _page.Meter.HasUsage.Should().BeFalse();
        _page.Meter.SummaryText.Should().Be(TestTexts.English.Format("Metrics.PeakMemory", TestTexts.English.Format("Units.Gigabytes", 3.0)));
    }

    /// <summary>
    /// The choices about the speakers are read when the page opens and kept when the user changes them.
    /// </summary>
    [Fact]
    public void SpeakerChoices_AreRememberedBetweenStarts()
    {
        _speakerPreferences.Load().Returns(new SpeakerPreferences(true, 4));

        var page = Page();

        page.FindsSpeakers.Should().BeTrue();
        page.SpeakerCountIndex.Should().Be(3);
        page.SpeakerCounts[page.SpeakerCountIndex].Should().Be("4");
        page.SpeakerCounts[0].Should().Be(TestTexts.English.Get("Transcription.SpeakersAuto"));
        _speakerPreferences.DidNotReceiveWithAnyArgs().Save(default!);

        page.SpeakerCountIndex = 0;
        page.FindsSpeakers = false;

        _speakerPreferences.Received(1).Save(new SpeakerPreferences(true, 0));
        _speakerPreferences.Received(1).Save(new SpeakerPreferences(false, 0));
    }

    /// <summary>
    /// Builds the page over the fakes of the test.
    /// </summary>
    /// <param name="recording">What recording sound needs, or <see langword="null"/>.</param>
    /// <returns>The page.</returns>
    private TranscriptionViewModel Page(SoundRecording? recording = null)
    {
        return new TranscriptionViewModel(
            TestTexts.English,
            _store,
            _worker,
            _runner,
            _dialogs,
            _keeper,
            _viewer,
            _summaries,
            _ffmpeg,
            _inspector,
            _detector,
            _speakerModels,
            _speakerPreferences,
            new ResourceMeterViewModel(TestTexts.English, new ResourceMeter(_processes, Substitute.For<IVideoMemoryReader>(), TimeProvider.System)),
            _opened.Add,
            recording: recording);
    }

    /// <summary>
    /// Makes everything a recognition needs ready: a file, an installed model, FFmpeg, a device and the runner's result.
    /// </summary>
    /// <returns>The text the runner recognizes.</returns>
    private async Task<Transcript> PrepareRecognitionAsync()
    {
        var model = SpeechModelCatalog.WhisperLargeV3;
        var transcript = new Transcript("talk.mp3", model.Title, "CPU", "en", DateTimeOffset.UnixEpoch, [new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(1), "Hello.")]);
        _store.Installed().Returns([model]);
        _store.IsInstalled(model).Returns(true);
        _store.FileOf(model).Returns("model.bin");
        _ffmpeg.Locate().Returns("ffmpeg");
        _worker.ListDevicesAsync(default).ReturnsForAnyArgs([new ComputeDevice(ComputeDeviceKind.Cpu, -1, "CPU", 1, 2)]);
        _runner.RunAsync(default!, default, default).ReturnsForAnyArgs(transcript);

        await _page.SetSourceAsync("talk.mp3");
        _page.RefreshModels();
        await _page.LoadDevicesAsync();

        return transcript;
    }

    /// <summary>
    /// A recording left unfinished is offered on the start and, restored, becomes the source.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Recovery_MakesTheUnfinishedRecordingTheSource()
    {
        var root = Path.Combine(Path.GetTempPath(), "voicer-recovery-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (store, mixed) = Recorded(root);
            _dialogs.ConfirmAsync(default!).ReturnsForAnyArgs(true);
            var page = Page(Recording(store, canRecover: true));

            page.Activate();
            await Task.Yield();

            await _dialogs.Received(1).ConfirmAsync(Arg.Is<ConfirmDialogViewModel>(q => q.Title == TestTexts.English.Get("Recording.RestoreTitle")));
            page.SourcePath.Should().Be(mixed);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A recorded source that is not in the history yet is dropped only after the user agrees, and is then deleted.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task ClearingARecordingNotInTheHistory_AsksFirst()
    {
        var root = Path.Combine(Path.GetTempPath(), "voicer-drop-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (store, mixed) = Recorded(root);
            var page = Page(Recording(store, canRecover: false));
            await page.SetSourceAsync(mixed);
            _dialogs.ConfirmAsync(default!).ReturnsForAnyArgs(false, true);

            await page.ClearSourceCommand.ExecuteAsync(null);
            page.HasSource.Should().BeTrue();
            File.Exists(mixed).Should().BeTrue();

            await page.ClearSourceCommand.ExecuteAsync(null);
            page.HasSource.Should().BeFalse();
            Directory.EnumerateDirectories(root).Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A recorded source whose record is in the history goes without a question.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task ClearingARecordingKeptInTheHistory_DoesNotAsk()
    {
        var root = Path.Combine(Path.GetTempPath(), "voicer-kept-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (store, mixed) = Recorded(root);
            store.MarkKept(store.FolderOf(mixed)!);
            var page = Page(Recording(store, canRecover: false));
            await page.SetSourceAsync(mixed);

            await page.ClearSourceCommand.ExecuteAsync(null);

            await _dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!);
            Directory.EnumerateDirectories(root).Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Makes a recording already mixed in a folder of recordings.
    /// </summary>
    /// <param name="root">The folder of the recordings.</param>
    /// <returns>The recordings and the mixed file.</returns>
    private static (RecordingStore Store, string Mixed) Recorded(string root)
    {
        var store = new RecordingStore(root);
        var folder = store.Create(DateTimeOffset.UnixEpoch);
        var mixed = Path.Combine(folder, "Recording 1970-01-01 00-00.flac");
        File.WriteAllBytes(mixed, [1]);
        store.SetMixed(folder, mixed);

        return (store, mixed);
    }

    /// <summary>
    /// Gives the page what recording needs, without a panel.
    /// </summary>
    /// <param name="store">The recordings.</param>
    /// <param name="canRecover">Whether the page offers to restore recordings.</param>
    /// <returns>What recording needs.</returns>
    private static SoundRecording Recording(RecordingStore store, bool canRecover)
    {
        return new SoundRecording(
            () => throw new InvalidOperationException("No panel in these tests."),
            store,
            new RecordingMixdown(store, Substitute.For<IRecordingMixer>(), TestTexts.English),
            canRecover);
    }
}
