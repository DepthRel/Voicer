using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Core.Devices;
using Voicer.Core.Media;
using Voicer.Core.Models;
using Voicer.Core.Summaries;
using Voicer.Core.Transcripts;
using Voicer.Localization;
using Voicer.Media.Ffmpeg;
using Voicer.Speech.Speakers;
using Voicer.UI.Enums;
using Voicer.UI.Services.Capture;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Devices;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.Services.History;
using Voicer.UI.Services.Summaries;
using Voicer.UI.Services.Transcription;
using Voicer.UI.Services.Worker;
using Voicer.UI.ViewModels.Dialogs;
using Voicer.UI.ViewModels.Formatting;
using Voicer.UI.ViewModels.Items;

namespace Voicer.UI.ViewModels.Pages;

/// <summary>
/// The page that turns speech into text: a file, a model and a device, then the recognition and its result.
/// </summary>
public sealed partial class TranscriptionViewModel : PageViewModelBase
{
    /// <summary>
    /// The smallest count of voices the user can name; one voice needs no telling apart.
    /// </summary>
    private const int MIN_SPEAKER_COUNT = 2;

    /// <summary>
    /// The largest count of voices the user can name.
    /// </summary>
    private const int MAX_SPEAKER_COUNT = 10;

    /// <summary>
    /// The store that knows the installed models.
    /// </summary>
    private readonly IModelStore _store;

    /// <summary>
    /// Gives the recognition the models that tell the speakers apart, downloading them once.
    /// </summary>
    private readonly ISpeakerModelSource _speakerModels;

    /// <summary>
    /// Keeps the choices about the speakers.
    /// </summary>
    private readonly ISpeakerPreferencesStore _speakerPreferences;

    /// <summary>
    /// Whether the choices about the speakers are loaded, so a change of them is one the user made and is kept.
    /// </summary>
    private bool _speakerChoicesLoaded;

    /// <summary>
    /// The worker that lists the devices.
    /// </summary>
    private readonly IWorkerClient _worker;

    /// <summary>
    /// The runner of the recognition.
    /// </summary>
    private readonly ITranscriptionRunner _runner;

    /// <summary>
    /// The dialogs: the file picker.
    /// </summary>
    private readonly IDialogService _dialogs;

    /// <summary>
    /// The locator of FFmpeg, which the recognition needs.
    /// </summary>
    private readonly IFfmpegLocator _ffmpeg;

    /// <summary>
    /// Keeps every recognized text in the history, with its sound.
    /// </summary>
    private readonly IRecordKeeper _keeper;

    /// <summary>
    /// Opens the window of a recognized text.
    /// </summary>
    private readonly IRecordViewer _viewer;

    /// <summary>
    /// Writes and keeps the summaries.
    /// </summary>
    private readonly IRecordSummaryService _summaries;

    /// <summary>
    /// Checks a chosen file before the page takes it.
    /// </summary>
    private readonly ISourceFileInspector _inspector;

    /// <summary>
    /// Gives the recognition the detector of speech, downloading it once.
    /// </summary>
    private readonly ISpeechDetectorSource _detector;

    /// <summary>
    /// The clock that measures how long a recognition took.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Opens the settings at a place and lights it up, where models and FFmpeg are installed.
    /// </summary>
    private readonly Action<SettingsSection> _openSettings;

    /// <summary>
    /// What recording sound needs, or <see langword="null"/> when the tab only takes files.
    /// </summary>
    private readonly SoundRecording? _recording;

    /// <summary>
    /// Whether the recordings left from before were offered already.
    /// </summary>
    private bool _recoveryOffered;

    /// <summary>
    /// The open panel that records sound, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecorder))]
    [NotifyCanExecuteChangedFor(nameof(RecordCommand))]
    private SoundRecorderViewModel? _recorder;

    /// <summary>
    /// Stops the recognition in progress, or <see langword="null"/>.
    /// </summary>
    private CancellationTokenSource? _recognition;

    /// <summary>
    /// Whether the devices were asked for already.
    /// </summary>
    private bool _devicesRequested;

    /// <summary>
    /// How long the last recognition took.
    /// </summary>
    private TimeSpan _elapsed;

    /// <summary>
    /// The record of the last result in the history, or <see langword="null"/> when it could not be saved.
    /// </summary>
    private long? _recordId;

    /// <summary>
    /// The request of the summary being made, from 1.
    /// </summary>
    private int _summaryStep;

    /// <summary>
    /// How many requests the summary being made takes.
    /// </summary>
    private int _summarySteps;

    /// <summary>
    /// The checked file whose speech is recognized, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSource), nameof(SourcePath), nameof(SourceName), nameof(SourceDetails))]
    [NotifyCanExecuteChangedFor(nameof(RecognizeCommand), nameof(ClearSourceCommand))]
    private SourceFile? _source;

    /// <summary>
    /// Whether a chosen file is being checked.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTakeSource))]
    [NotifyCanExecuteChangedFor(nameof(RecognizeCommand), nameof(BrowseCommand), nameof(ClearSourceCommand), nameof(RecordCommand))]
    private bool _isLoadingSource;

    /// <summary>
    /// The chosen model, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecognizeCommand))]
    private SpeechModel? _selectedModel;

    /// <summary>
    /// The chosen device, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecognizeCommand))]
    private DeviceOptionViewModel? _selectedDevice;

    /// <summary>
    /// Whether the devices are being found out.
    /// </summary>
    [ObservableProperty]
    private bool _isDetectingDevices;

    /// <summary>
    /// Whether the recognition tells the speakers apart.
    /// </summary>
    [ObservableProperty]
    private bool _findsSpeakers;

    /// <summary>
    /// The chosen count of voices, as an index into <see cref="SpeakerCounts"/>: <c>0</c> finds it out.
    /// </summary>
    [ObservableProperty]
    private int _speakerCountIndex;

    /// <summary>
    /// Whether a recognition runs.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(CanTakeSource))]
    [NotifyCanExecuteChangedFor(nameof(RecognizeCommand), nameof(CancelCommand), nameof(BrowseCommand), nameof(ClearSourceCommand), nameof(SummarizeCommand), nameof(RecordCommand))]
    private bool _isBusy;

    /// <summary>
    /// What the recognition is doing, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StageText), nameof(IsIndeterminate))]
    private TranscriptionStage? _stage;

    /// <summary>
    /// How much of the current stage is done, from 0 to 100.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StageText))]
    private double _progress;

    /// <summary>
    /// The result of the last recognition, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(ResultSummary), nameof(ShowsResultNotice))]
    [NotifyCanExecuteChangedFor(nameof(ShowResultCommand), nameof(SummarizeCommand))]
    private Transcript? _result;

    /// <summary>
    /// Whether the user closed the notice of the last result; a new result shows its notice again.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsResultNotice))]
    private bool _isResultNoticeClosed;

    /// <summary>
    /// The problem to show, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    /// <summary>
    /// The place of the settings that fixes the problem shown (a missing model or FFmpeg), or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFixInSettings))]
    private SettingsSection? _fixSection;

    /// <summary>
    /// Whether FFmpeg, which reads the sound of files, is not found, as read when the page was shown: the page says so
    /// before the user tries.
    /// </summary>
    [ObservableProperty]
    private bool _isFfmpegMissing;

    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="store">The store that knows the installed models.</param>
    /// <param name="worker">The worker that lists the devices.</param>
    /// <param name="runner">The runner of the recognition.</param>
    /// <param name="dialogs">The dialogs: the file picker.</param>
    /// <param name="keeper">Keeps every recognized text in the history, with its sound.</param>
    /// <param name="viewer">Opens the window of a recognized text.</param>
    /// <param name="summaries">Writes and keeps the summaries.</param>
    /// <param name="ffmpeg">The locator of FFmpeg.</param>
    /// <param name="inspector">Checks a chosen file before the page takes it.</param>
    /// <param name="detector">Gives the recognition the detector of speech, downloading it once.</param>
    /// <param name="speakerModels">Gives the recognition the models that tell the speakers apart, downloading them once.</param>
    /// <param name="speakerPreferences">Keeps the choices about the speakers.</param>
    /// <param name="meter">Measures what the recognition takes from the computer.</param>
    /// <param name="openSettings">Opens the settings at a place and lights it up.</param>
    /// <param name="time">The clock that measures a recognition; the system clock by default.</param>
    /// <param name="recording">What recording sound needs, or <see langword="null"/> when the tab only takes files.</param>
    public TranscriptionViewModel(
        ILocalizer localizer,
        IModelStore store,
        IWorkerClient worker,
        ITranscriptionRunner runner,
        IDialogService dialogs,
        IRecordKeeper keeper,
        IRecordViewer viewer,
        IRecordSummaryService summaries,
        IFfmpegLocator ffmpeg,
        ISourceFileInspector inspector,
        ISpeechDetectorSource detector,
        ISpeakerModelSource speakerModels,
        ISpeakerPreferencesStore speakerPreferences,
        ResourceMeterViewModel meter,
        Action<SettingsSection> openSettings,
        TimeProvider? time = null,
        SoundRecording? recording = null)
        : base(localizer)
    {
        _inspector = inspector ?? throw new ArgumentNullException(nameof(inspector));
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _speakerModels = speakerModels ?? throw new ArgumentNullException(nameof(speakerModels));
        _speakerPreferences = speakerPreferences ?? throw new ArgumentNullException(nameof(speakerPreferences));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _worker = worker ?? throw new ArgumentNullException(nameof(worker));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
        _viewer = viewer ?? throw new ArgumentNullException(nameof(viewer));
        _summaries = summaries ?? throw new ArgumentNullException(nameof(summaries));
        _ffmpeg = ffmpeg ?? throw new ArgumentNullException(nameof(ffmpeg));
        Meter = meter ?? throw new ArgumentNullException(nameof(meter));
        _openSettings = openSettings ?? throw new ArgumentNullException(nameof(openSettings));
        _time = time ?? TimeProvider.System;
        _recording = recording;

        var speakers = _speakerPreferences.Load();
        FindsSpeakers = speakers.FindsSpeakers;
        SpeakerCountIndex = speakers.Count is >= MIN_SPEAKER_COUNT and <= MAX_SPEAKER_COUNT ? speakers.Count - MIN_SPEAKER_COUNT + 1 : 0;
        _speakerChoicesLoaded = true;
    }

    /// <summary>
    /// Gets the choices of the count of voices: to find it out, then every count the user can name.
    /// </summary>
    public IReadOnlyList<string> SpeakerCounts =>
    [
        Localizer.Get("Transcription.SpeakersAuto"),
        .. Enumerable.Range(MIN_SPEAKER_COUNT, MAX_SPEAKER_COUNT - MIN_SPEAKER_COUNT + 1).Select(n => n.ToString(Localizer.Culture)),
    ];

    /// <summary>
    /// Gets the chosen count of voices; <see cref="SpeakerSearch.AUTO_COUNT"/> finds it out.
    /// </summary>
    private int SpeakerCount => SpeakerCountIndex <= 0 ? SpeakerSearch.AUTO_COUNT : SpeakerCountIndex + MIN_SPEAKER_COUNT - 1;

    /// <summary>
    /// Gets what the recognition takes from the computer while it runs, and what it took.
    /// </summary>
    public ResourceMeterViewModel Meter { get; }

    /// <summary>
    /// Gets a value indicating whether the problem shown is fixed in the settings.
    /// </summary>
    public bool CanFixInSettings => FixSection is not null;

    /// <summary>
    /// Gets a value indicating whether a model is there but the detector of speech is not: the recognition runs without
    /// it, and the page says what that costs.
    /// </summary>
    public bool IsDetectorMissing => HasModels && !_detector.IsReady;

    /// <summary>
    /// Gets the installed models.
    /// </summary>
    public ObservableCollection<SpeechModel> Models { get; } = [];

    /// <summary>
    /// Gets the devices a model can run on.
    /// </summary>
    public ObservableCollection<DeviceOptionViewModel> Devices { get; } = [];

    /// <summary>
    /// Gets a value indicating whether a file is chosen.
    /// </summary>
    public bool HasSource => Source is not null;

    /// <summary>
    /// Gets the full path of the chosen file, or <see langword="null"/>.
    /// </summary>
    public string? SourcePath => Source?.FullPath;

    /// <summary>
    /// Gets the name of the chosen file.
    /// </summary>
    public string SourceName => Source is null ? string.Empty : Path.GetFileName(Source.FullPath);

    /// <summary>
    /// Gets the size and the folder of the chosen file, as they were when it was checked.
    /// </summary>
    public string SourceDetails => Source is null
        ? string.Empty
        : Localizer.Format(
            "Transcription.SourceDetails",
            DisplayText.Bytes(Localizer, Source.SizeBytes),
            Path.GetDirectoryName(Source.FullPath) ?? string.Empty);

    /// <summary>
    /// Gets a value indicating whether a file can be chosen now: nothing runs and no file is being checked.
    /// </summary>
    public bool CanTakeSource => !IsBusy && !IsLoadingSource;

    /// <summary>
    /// Gets a value indicating whether a model is installed.
    /// </summary>
    public bool HasModels => Models.Count > 0;

    /// <summary>
    /// Gets a value indicating whether no recognition runs.
    /// </summary>
    public bool IsIdle => !IsBusy;

    /// <summary>
    /// Gets a value indicating whether the progress of the stage cannot be measured (the model is loading).
    /// </summary>
    public bool IsIndeterminate => Stage is TranscriptionStage.LoadingModel;

    /// <summary>
    /// Gets what the recognition is doing, in words.
    /// </summary>
    public string StageText => Stage switch
    {
        TranscriptionStage.ExtractingAudio => Localizer.Format("Transcription.Stage.ExtractingAudio", Progress),
        TranscriptionStage.FindingSpeakers => Localizer.Format("Transcription.Stage.FindingSpeakers", Progress),
        TranscriptionStage.LoadingModel => Localizer.Get("Transcription.Stage.LoadingModel"),
        TranscriptionStage.Recognizing => Localizer.Format("Transcription.Stage.Recognizing", Progress),
        TranscriptionStage.SavingRecord => Localizer.Format("Transcription.Stage.SavingRecord", Progress),
        TranscriptionStage.Summarizing => Localizer.Format("Transcription.Stage.Summarizing", _summaryStep, _summarySteps),
        _ => string.Empty,
    };

    /// <summary>
    /// Gets a value indicating whether a result is there.
    /// </summary>
    public bool HasResult => Result is not null;

    /// <summary>
    /// Gets a value indicating whether the notice of the result is shown: there is a result and its notice is not closed.
    /// </summary>
    public bool ShowsResultNotice => HasResult && !IsResultNoticeClosed;

    /// <summary>
    /// Gets how the last result was made, in words.
    /// </summary>
    public string ResultSummary
    {
        get
        {
            if (Result is null)
            {
                return string.Empty;
            }

            return Localizer.Format(
                "Transcription.ResultSummary",
                Result.Segments.Count,
                DisplayText.Duration(_elapsed),
                DisplayText.Language(Localizer, Result.Language));
        }
    }

    /// <summary>
    /// Gets a value indicating whether a problem is shown.
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>
    /// Gets a value indicating whether the panel that records sound is open.
    /// </summary>
    public bool HasRecorder => Recorder is not null;

    /// <summary>
    /// Gets a value indicating whether the tab can record sound at all.
    /// </summary>
    public bool CanRecordSound => _recording is not null;

    /// <inheritdoc />
    public override void Activate()
    {
        IsFfmpegMissing = _ffmpeg.Locate() is null;
        RefreshModels();
        if (!_devicesRequested)
        {
            _devicesRequested = true;
            _ = LoadDevicesAsync();
        }

        if (_recording is { CanRecover: true } && !_recoveryOffered)
        {
            _recoveryOffered = true;
            _ = OfferRecoveryAsync();
        }
    }

    /// <summary>
    /// Takes a file to recognize, when its kind can hold sound and it can be read; while it is checked the drop area
    /// shows it, and a file that cannot be taken is reported instead of breaking the page.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns><see langword="true"/> when the file was taken.</returns>
    public async Task<bool> SetSourceAsync(string? path)
    {
        if (!CanTakeSource || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var name = Path.GetFileName(path);
        if (!MediaFormats.IsSupported(path))
        {
            ShowError(Localizer.Format("Transcription.Unsupported", name));

            return false;
        }

        if (!await DropRecordingAsync(path))
        {
            return false;
        }

        ErrorMessage = null;
        IsLoadingSource = true;
        try
        {
            var file = await _inspector.InspectAsync(path, CancellationToken.None);
            Result = null;
            Source = file;

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            ShowError(Localizer.Format("Transcription.SourceFailed", name, Localizer.Describe(ex)));

            return false;
        }
        finally
        {
            IsLoadingSource = false;
        }
    }

    /// <summary>
    /// Brings the list of installed models up to date, keeping the chosen one when it is still there.
    /// </summary>
    public void RefreshModels()
    {
        var chosen = SelectedModel;
        Models.Clear();
        foreach (var model in _store.Installed())
        {
            Models.Add(model);
        }

        SelectedModel = Models.FirstOrDefault(m => m == chosen) ?? Models.FirstOrDefault();
        OnPropertyChanged(nameof(HasModels));
        OnPropertyChanged(nameof(IsDetectorMissing));
    }

    /// <summary>
    /// Asks the worker for the devices; when it cannot answer, the processor is offered alone.
    /// </summary>
    /// <returns>A task that completes when the list is filled.</returns>
    public async Task LoadDevicesAsync()
    {
        IsDetectingDevices = true;
        IReadOnlyList<ComputeDevice> devices;
        try
        {
            devices = await DeviceDetection.ListAsync(_worker, CancellationToken.None);
        }
        finally
        {
            IsDetectingDevices = false;
        }

        Devices.Clear();
        foreach (var device in devices)
        {
            Devices.Add(new DeviceOptionViewModel(Localizer, device));
        }

        SelectedDevice = DeviceDetection.Preferred(Devices);
    }

    /// <summary>
    /// Picks a file to recognize.
    /// </summary>
    /// <returns>A task that completes when the picker is closed.</returns>
    [RelayCommand(CanExecute = nameof(CanTakeSource))]
    private async Task BrowseAsync()
    {
        var path = await _dialogs.PickMediaFileAsync(
            Localizer.Get("Transcription.PickerTitle"),
            Localizer.Get("Transcription.PickerFilter"),
            MediaFormats.AllExtensions);
        await SetSourceAsync(path);
    }

    /// <summary>
    /// Forgets the chosen file.
    /// </summary>
    /// <returns>A task that completes when the file is forgotten, or kept because the user kept its recording.</returns>
    [RelayCommand(CanExecute = nameof(CanClearSource))]
    private async Task ClearSourceAsync()
    {
        if (!await DropRecordingAsync(null))
        {
            return;
        }

        Source = null;
        Result = null;
    }

    /// <summary>
    /// Tells whether the chosen file can be forgotten.
    /// </summary>
    /// <returns><see langword="true"/> when a file is chosen, it is not being checked and no recognition runs.</returns>
    private bool CanClearSource()
    {
        return HasSource && CanTakeSource;
    }

    /// <summary>
    /// Recognizes the speech of the chosen file.
    /// </summary>
    /// <returns>A task that completes when the recognition ends.</returns>
    [RelayCommand(CanExecute = nameof(CanRecognize))]
    private async Task RecognizeAsync()
    {
        ErrorMessage = null;
        if (_ffmpeg.Locate() is null)
        {
            ShowError(Localizer.Get("Transcription.FfmpegMissing"), SettingsSection.Ffmpeg);

            return;
        }

        if (!_store.IsInstalled(SelectedModel!))
        {
            RefreshModels();
            ShowError(Localizer.Get("Transcription.ModelMissing"), SettingsSection.SpeechModels);

            return;
        }

        // Nothing is downloaded here: the voices need their models from the settings, the detector is taken when it is there.
        if (FindsSpeakers && !_speakerModels.IsReady)
        {
            ShowError(Localizer.Get("Transcription.SpeakersMissing"), SettingsSection.SpeakerModels);

            return;
        }

        var detector = _detector.IsReady ? _detector.File : null;
        var speakers = FindsSpeakers ? new SpeakerSearch(_speakerModels.SegmentationFile, _speakerModels.EmbeddingFile, SpeakerCount) : null;
        var device = SelectedDevice!;
        var started = _time.GetTimestamp();

        Result = null;
        _recordId = null;
        Progress = 0;
        IsBusy = true;
        _recognition = new CancellationTokenSource();
        try
        {
            var request = new TranscriptionRequest(SourcePath!, SelectedModel!, _store.FileOf(SelectedModel!), device.Device, device.Title, detector, speakers);
            var progress = new Progress<TranscriptionProgress>(p =>
            {
                if (IsBusy)
                {
                    Stage = p.Stage;
                    Progress = p.Percent;
                }
            });

            Transcript transcript;
            Meter.Start();
            try
            {
                transcript = NameSpeakers(await _runner.RunAsync(request, progress, _recognition.Token));
            }
            finally
            {
                Meter.Stop();
            }

            _elapsed = _time.GetElapsedTime(started);
            Result = transcript;

            await SaveAsync(transcript, _recognition.Token);
        }
        catch (OperationCanceledException)
        {
            // The user stopped it: nothing to report.
        }
        catch (Exception ex) when (ex is WorkerException or IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            ShowError(Localizer.Describe(ex));
        }
        finally
        {
            _recognition.Dispose();
            _recognition = null;
            IsBusy = false;
            Stage = null;
        }
    }

    /// <summary>
    /// Gives the voices of a recognized text their first names, "Voice 1", "Voice 2" and so on, in the language of the
    /// user; the user can rename them in the window of the record.
    /// </summary>
    /// <param name="transcript">The recognized text.</param>
    /// <returns>The text with the names of its voices; the text itself when it has no voices.</returns>
    private Transcript NameSpeakers(Transcript transcript)
    {
        var count = transcript.Segments.Max(s => s.Speaker + 1) ?? 0;
        if (count == 0)
        {
            return transcript;
        }

        return transcript with { Speakers = [.. Enumerable.Range(1, count).Select(n => Localizer.Format("Speaker.Default", n))] };
    }

    /// <summary>
    /// Keeps the choices about the speakers once the user changed them; a choice that cannot be kept is made again
    /// next time.
    /// </summary>
    private void RememberSpeakerChoices()
    {
        if (!_speakerChoicesLoaded)
        {
            return;
        }

        try
        {
            _speakerPreferences.Save(new SpeakerPreferences(FindsSpeakers, SpeakerCount));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not remembered: the recognition uses the choices anyway.
        }
    }

    /// <summary>
    /// Keeps the choice whether the speakers are told apart. When the user turns it on and the models that tell the
    /// speakers apart are not downloaded, the settings open where they are downloaded; the choice stays, so the
    /// recognition uses the voices once the models are there.
    /// </summary>
    /// <param name="value">The new choice.</param>
    partial void OnFindsSpeakersChanged(bool value)
    {
        RememberSpeakerChoices();

        if (value && _speakerChoicesLoaded && !_speakerModels.IsReady)
        {
            _openSettings(SettingsSection.SpeakerModels);
        }
    }

    /// <summary>
    /// Keeps the chosen count of voices.
    /// </summary>
    /// <param name="value">The new index of the choice.</param>
    partial void OnSpeakerCountIndexChanged(int value)
    {
        RememberSpeakerChoices();
    }

    /// <summary>
    /// Tells whether the recognition can start: a file, a model and a device are chosen and nothing runs.
    /// </summary>
    /// <returns><see langword="true"/> when everything is chosen, no file is being checked and nothing runs.</returns>
    private bool CanRecognize()
    {
        return HasSource && SelectedModel is not null && SelectedDevice is not null && CanTakeSource;
    }

    /// <summary>
    /// Stops the recognition or the summary once the user confirms it: an hour of speech is not thrown away by a slip
    /// of the mouse. Work that ended while the question was open is kept.
    /// </summary>
    /// <returns>A task that completes when the question is answered.</returns>
    [RelayCommand(CanExecute = nameof(IsBusy))]
    private async Task CancelAsync()
    {
        var summary = Stage == TranscriptionStage.Summarizing;
        var question = new ConfirmDialogViewModel(
            Localizer.Get(summary ? "Transcription.StopSummaryTitle" : "Transcription.StopTitle"),
            Localizer.Get(summary ? "Transcription.StopSummaryMessage" : "Transcription.StopMessage"),
            Localizer.Get("Transcription.StopConfirm"));
        if (await _dialogs.ConfirmAsync(question))
        {
            _recognition?.Cancel();
        }
    }

    /// <summary>
    /// Shows the recognized text in the window of its record, read from the history; a text that could not be saved is
    /// shown as it is.
    /// </summary>
    /// <returns>A task that completes when the window is closed.</returns>
    [RelayCommand(CanExecute = nameof(HasResult))]
    private async Task ShowResultAsync()
    {
        if (_recordId is { } id)
        {
            try
            {
                if (await _viewer.OpenAsync(id, CancellationToken.None))
                {
                    return;
                }
            }
            catch (IOException ex)
            {
                ShowError(Localizer.Format("History.OpenFailed", Localizer.Describe(ex)));

                return;
            }
        }

        // Not saved, or deleted from the history meanwhile: the text of this session is still here.
        await _viewer.ShowAsync(Result!);
    }

    /// <summary>
    /// Writes the summary of the recognized text, with the corrections the user made in the history, with the model of
    /// the settings, keeps it in the history and opens the
    /// window of the record with it. The speech engine is not in memory by then: its worker ended with the recognition.
    /// </summary>
    /// <returns>A task that completes when the window of the record is closed, or the summary failed or was stopped.</returns>
    [RelayCommand(CanExecute = nameof(CanSummarize))]
    private async Task SummarizeAsync()
    {
        ErrorMessage = null;
        if (!_summaries.IsConfigured)
        {
            ShowError(Localizer.Get("Summary.NotConfigured"), SettingsSection.Summaries);

            return;
        }

        var id = _recordId!.Value;

        _summaryStep = 1;
        _summarySteps = 1;
        Progress = 0;
        Stage = TranscriptionStage.Summarizing;
        IsBusy = true;
        _recognition = new CancellationTokenSource();
        var progress = new Progress<SummaryProgress>(p =>
        {
            if (IsBusy)
            {
                _summaryStep = p.Step;
                _summarySteps = p.Steps;
                Progress = 100.0 * (p.Step - 1) / p.Steps;
                OnPropertyChanged(nameof(StageText));
            }
        });

        var done = false;
        try
        {
            // The text as the history keeps it: the user may have corrected it in the window of the record meanwhile.
            await _summaries.SummarizeKeptAsync(id, progress, _recognition.Token);
            done = true;
        }
        catch (OperationCanceledException)
        {
            // The user stopped it: nothing to report.
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or IOException or InvalidOperationException)
        {
            ShowError(Localizer.Format("Transcription.SummaryFailed", Localizer.Describe(ex)));
        }
        finally
        {
            _recognition.Dispose();
            _recognition = null;
            IsBusy = false;
            Stage = null;
        }

        if (done)
        {
            await ShowResultAsync();
        }
    }

    /// <summary>
    /// Tells whether the recognized text can be summarized now.
    /// </summary>
    /// <returns><see langword="true"/> when the text is in the history and nothing else runs.</returns>
    private bool CanSummarize()
    {
        return HasResult && _recordId is not null && !IsBusy;
    }

    /// <summary>
    /// Keeps a recognized text in the history with its sound; a failure is shown, the result stays on the page.
    /// </summary>
    /// <param name="transcript">The recognized text.</param>
    /// <param name="cancellationToken">Stops the compression of the sound; the text is kept anyway.</param>
    /// <returns>A task that completes when the text is saved or the failure is shown.</returns>
    private async Task SaveAsync(Transcript transcript, CancellationToken cancellationToken)
    {
        Stage = TranscriptionStage.SavingRecord;
        Progress = 0;
        var progress = new Progress<double>(p =>
        {
            if (IsBusy)
            {
                Stage = TranscriptionStage.SavingRecord;
                Progress = p;
            }
        });

        try
        {
            var kept = await _keeper.KeepAsync(transcript, progress, cancellationToken);
            _recordId = kept.Id;
            if (kept.AudioFailure is null && _recording?.Store.FolderOf(Source?.FullPath) is { } recordingFolder)
            {
                // The history holds the sound now: the recording is no longer needed.
                _recording.Store.MarkKept(recordingFolder);
            }

            if (kept.AudioFailure is { } failure)
            {
                ShowError(Localizer.Format("Transcription.AudioNotSaved", Localizer.Describe(failure)));
            }
        }
        catch (IOException ex)
        {
            ShowError(Localizer.Format("Transcription.SaveFailed", Localizer.Describe(ex)));
        }
    }

    /// <summary>
    /// Opens the settings at the place where a missing model or FFmpeg is installed, and lights it up.
    /// </summary>
    /// <param name="section">The place of the settings.</param>
    [RelayCommand]
    private void OpenSettings(SettingsSection section)
    {
        _openSettings(section);
    }

    /// <summary>
    /// Opens the settings at the place that fixes the problem shown.
    /// </summary>
    [RelayCommand]
    private void FixInSettings()
    {
        if (FixSection is { } section)
        {
            _openSettings(section);
        }
    }

    /// <summary>
    /// Shows the notice of every new result, even after the previous one was closed.
    /// </summary>
    /// <param name="value">The new result.</param>
    partial void OnResultChanged(Transcript? value)
    {
        IsResultNoticeClosed = false;
    }

    /// <summary>
    /// Closes the notice of the result; the result itself stays.
    /// </summary>
    [RelayCommand]
    private void CloseResultNotice()
    {
        IsResultNoticeClosed = true;
    }

    /// <summary>
    /// Hides the problem.
    /// </summary>
    [RelayCommand]
    private void DismissError()
    {
        ErrorMessage = null;
    }

    /// <summary>
    /// Shows a problem.
    /// </summary>
    /// <param name="message">The problem.</param>
    /// <param name="fix">The place of the settings that fixes it, or <see langword="null"/>.</param>
    private void ShowError(string message, SettingsSection? fix = null)
    {
        FixSection = fix;
        ErrorMessage = message;
    }

    /// <summary>
    /// Opens the panel that records sound in place of the file.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRecord))]
    private void Record()
    {
        ErrorMessage = null;
        var recorder = _recording!.CreateRecorder();
        recorder.Finished += OnRecorderFinished;
        recorder.Closed += OnRecorderClosed;
        Recorder = recorder;
        recorder.Begin();
    }

    /// <summary>
    /// Tells whether the panel that records sound can open.
    /// </summary>
    /// <returns><see langword="true"/> when the tab records sound, it is not open and a source can be taken.</returns>
    private bool CanRecord()
    {
        return _recording is not null && Recorder is null && CanTakeSource;
    }

    /// <summary>
    /// Closes the panel that records sound.
    /// </summary>
    private void CloseRecorder()
    {
        if (Recorder is not { } recorder)
        {
            return;
        }

        Recorder = null;
        recorder.Finished -= OnRecorderFinished;
        recorder.Closed -= OnRecorderClosed;
        recorder.Dispose();
    }

    /// <summary>
    /// Takes a finished recording as the source of the tab.
    /// </summary>
    /// <param name="sender">The panel.</param>
    /// <param name="file">The mixed recording.</param>
    private void OnRecorderFinished(object? sender, string file)
    {
        CloseRecorder();
        _ = SetSourceAsync(file);
    }

    /// <summary>
    /// Closes the panel the user closed.
    /// </summary>
    /// <param name="sender">The panel.</param>
    /// <param name="e">The event arguments.</param>
    private void OnRecorderClosed(object? sender, EventArgs e)
    {
        CloseRecorder();
    }

    /// <summary>
    /// Lets go of the recording that is the source of the tab before another source replaces it: one whose record is in
    /// the history goes without a question; one that is not asks first.
    /// </summary>
    /// <param name="next">The file that comes in its place, or <see langword="null"/> when the source is cleared.</param>
    /// <returns><see langword="false"/> when the user keeps the recording.</returns>
    private async Task<bool> DropRecordingAsync(string? next)
    {
        if (_recording is not { } recording || recording.Store.FolderOf(Source?.FullPath) is not { } folder ||
            folder == recording.Store.FolderOf(next))
        {
            return true;
        }

        if (recording.Store.Read(folder) is not { Kept: true })
        {
            var question = new ConfirmDialogViewModel(
                Localizer.Get("Recording.DropTitle"),
                Localizer.Get("Recording.DropMessage"),
                Localizer.Get("Recording.DropConfirm"));
            if (!await _dialogs.ConfirmAsync(question))
            {
                return false;
            }
        }

        Source = null;
        recording.Store.Delete(folder);

        return true;
    }

    /// <summary>
    /// Offers to restore a recording a failure or a closed window left unfinished: its tracks are mixed and it becomes
    /// the source. Recordings whose record is in the history are removed; one the user does not restore now is offered
    /// again on the next start.
    /// </summary>
    /// <returns>A task that completes when the offer is answered.</returns>
    private async Task OfferRecoveryAsync()
    {
        var recording = _recording!;
        foreach (var folder in recording.Store.Unfinished())
        {
            var manifest = recording.Store.Read(folder);
            if (manifest is null or { Kept: true })
            {
                recording.Store.Delete(folder);

                continue;
            }

            var question = new ConfirmDialogViewModel(
                Localizer.Get("Recording.RestoreTitle"),
                Localizer.Format("Recording.RestoreMessage", DisplayText.Moment(Localizer, manifest.CreatedAt)),
                Localizer.Get("Recording.RestoreConfirm"));
            if (!await _dialogs.ConfirmAsync(question))
            {
                return;
            }

            try
            {
                await SetSourceAsync(await recording.Mixdown.MixAsync(folder, CancellationToken.None));
            }
            catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException or IOException or UnauthorizedAccessException)
            {
                ShowError(Localizer.Format("Recording.MixFailed", Localizer.Describe(ex)));
            }

            return;
        }
    }
}
