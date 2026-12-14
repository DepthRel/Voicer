using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Protocol;
using Voicer.Localization;
using Voicer.UI.Enums;
using Voicer.UI.Services.Capture;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.ViewModels.Dialogs;
using Voicer.UI.ViewModels.Formatting;
using Voicer.UI.ViewModels.Items;

namespace Voicer.UI.ViewModels.Pages;

/// <summary>
/// The panel of the Transcription tab that records sound: the microphones and the applications that play, each checked
/// to be recorded and shown with its level; the list can change during the recording. Stop mixes the tracks into the
/// source of the tab. The sound is taken by the capture process, away from the window; the tracks stay in
/// <c>Data/Recordings</c> until the record enters the history.
/// </summary>
public sealed partial class SoundRecorderViewModel : ObservableObject, IDisposable
{
    /// <summary>
    /// The setting of the sources checked last, one identifier per line.
    /// </summary>
    private const string SOURCES_SETTING = "capture.sources";

    /// <summary>
    /// How many reports of the levels pass between two refreshes of the list of the sources: two seconds.
    /// </summary>
    private const int LEVELS_PER_REFRESH = 20;

    /// <summary>
    /// A recording longer than this asks before it is dropped.
    /// </summary>
    private static readonly TimeSpan _confirmDropAfter = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The localizer of the texts.
    /// </summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// The capture process; the panel owns it.
    /// </summary>
    private readonly ICaptureClient _capture;

    /// <summary>
    /// The recordings.
    /// </summary>
    private readonly RecordingStore _store;

    /// <summary>
    /// Mixes a recording into its source.
    /// </summary>
    private readonly RecordingMixdown _mixdown;

    /// <summary>
    /// Lets one recording run at a time.
    /// </summary>
    private readonly RecordingGate _gate;

    /// <summary>
    /// The settings, where the checked sources are remembered.
    /// </summary>
    private readonly ISettingsStore _settings;

    /// <summary>
    /// The dialogs: the question before a long recording is dropped.
    /// </summary>
    private readonly IDialogService _dialogs;

    /// <summary>
    /// The clock that dates a recording.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The identifiers of the sources checked last.
    /// </summary>
    private readonly HashSet<string> _remembered;

    /// <summary>
    /// The folder of the running recording, or <see langword="null"/>.
    /// </summary>
    private string? _folder;

    /// <summary>
    /// Whether the panel holds the gate.
    /// </summary>
    private bool _holdsGate;

    /// <summary>
    /// Whether the running recording is being dropped.
    /// </summary>
    private bool _dropping;

    /// <summary>
    /// How many reports of the levels came since the last refresh of the sources.
    /// </summary>
    private int _levelsSinceRefresh;

    /// <summary>
    /// Whether the panel is closed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    /// What the panel is doing.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRecording), nameof(IsPaused), nameof(IsActive), nameof(IsMixing), nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(PauseCommand), nameof(ResumeCommand), nameof(StopCommand), nameof(CancelCommand))]
    private SoundRecorderState _state;

    /// <summary>
    /// The time of the recording, pauses left out.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ElapsedText))]
    private TimeSpan _elapsed;

    /// <summary>
    /// The problem to show, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundRecorderViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="capture">The capture process; the panel owns it.</param>
    /// <param name="store">The recordings.</param>
    /// <param name="mixdown">Mixes a recording into its source.</param>
    /// <param name="gate">Lets one recording run at a time.</param>
    /// <param name="settings">The settings, where the checked sources are remembered.</param>
    /// <param name="dialogs">The dialogs.</param>
    /// <param name="time">The clock that dates a recording; the system clock by default.</param>
    public SoundRecorderViewModel(
        ILocalizer localizer,
        ICaptureClient capture,
        RecordingStore store,
        RecordingMixdown mixdown,
        RecordingGate gate,
        ISettingsStore settings,
        IDialogService dialogs,
        TimeProvider? time = null)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _mixdown = mixdown ?? throw new ArgumentNullException(nameof(mixdown));
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _time = time ?? TimeProvider.System;
        _remembered = [.. (settings.Get(SOURCES_SETTING) ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries)];
    }

    /// <summary>
    /// Raised when the recording is mixed, with the file that becomes the source of the tab.
    /// </summary>
    public event EventHandler<string>? Finished;

    /// <summary>
    /// Raised when the panel is closed without a recording.
    /// </summary>
    public event EventHandler? Closed;

    /// <summary>
    /// Gets the sources: the microphones, then the applications that play.
    /// </summary>
    public ObservableCollection<RecordingSourceItemViewModel> Sources { get; } = [];

    /// <summary>
    /// Gets a value indicating whether the sources are recorded now.
    /// </summary>
    public bool IsRecording => State == SoundRecorderState.Recording;

    /// <summary>
    /// Gets a value indicating whether the recording is paused.
    /// </summary>
    public bool IsPaused => State == SoundRecorderState.Paused;

    /// <summary>
    /// Gets a value indicating whether a recording runs, paused or not.
    /// </summary>
    public bool IsActive => State is SoundRecorderState.Recording or SoundRecorderState.Paused;

    /// <summary>
    /// Gets a value indicating whether the tracks are being mixed.
    /// </summary>
    public bool IsMixing => State == SoundRecorderState.Mixing;

    /// <summary>
    /// Gets a value indicating whether no recording runs and nothing is mixed.
    /// </summary>
    public bool IsIdle => State is SoundRecorderState.Preparing or SoundRecorderState.Ready or SoundRecorderState.Unavailable;

    /// <summary>
    /// Gets the time of the recording.
    /// </summary>
    public string ElapsedText => DisplayText.Duration(Elapsed);

    /// <summary>
    /// Gets a value indicating whether a problem is shown.
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>
    /// Gets what the system allows with the sound of applications.
    /// </summary>
    public string ApplicationsHint => _localizer.Get(
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) ? "Recording.ApplicationsHint"
        : OperatingSystem.IsLinux() ? "Recording.ApplicationsHintLinux"
        : "Recording.ApplicationsUnavailable");

    /// <summary>
    /// Starts the capture process and asks for the sources.
    /// </summary>
    public void Begin()
    {
        _capture.EventReceived += OnCaptureEvent;
        _capture.Exited += OnCaptureExited;
        State = SoundRecorderState.Preparing;
        try
        {
            _capture.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            ErrorMessage = _localizer.Format("Recording.CaptureFailed", _localizer.Describe(ex));
            State = SoundRecorderState.Unavailable;

            return;
        }

        _capture.Send(new CaptureCommand(CaptureCommandKind.Sources));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _capture.EventReceived -= OnCaptureEvent;
        _capture.Exited -= OnCaptureExited;

        // The process closes its tracks before it ends; a recording cut so is offered on the next start.
        _capture.Dispose();
        ReleaseGate();
    }

    /// <summary>
    /// Starts recording the checked sources into a new recording.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        ErrorMessage = null;
        if (!_gate.TryEnter())
        {
            ErrorMessage = _localizer.Get("Recording.Busy");

            return;
        }

        _holdsGate = true;
        try
        {
            _folder = _store.Create(_time.GetLocalNow());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ReleaseGate();
            ErrorMessage = _localizer.Format("Recording.MixFailed", _localizer.Describe(ex));

            return;
        }

        _dropping = false;
        Elapsed = TimeSpan.Zero;
        State = SoundRecorderState.Recording;
        _capture.Send(new CaptureCommand(CaptureCommandKind.Start) { Folder = _folder });
    }

    /// <summary>
    /// Tells whether a recording can start.
    /// </summary>
    /// <returns><see langword="true"/> when nothing runs and a source is checked.</returns>
    private bool CanStart()
    {
        return State == SoundRecorderState.Ready && Sources.Any(s => s.IsChecked && s.IsOpen);
    }

    /// <summary>
    /// Pauses the recording.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsRecording))]
    private void Pause()
    {
        _capture.Send(new CaptureCommand(CaptureCommandKind.Pause));
        State = SoundRecorderState.Paused;
    }

    /// <summary>
    /// Goes on with a paused recording.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsPaused))]
    private void Resume()
    {
        _capture.Send(new CaptureCommand(CaptureCommandKind.Resume));
        State = SoundRecorderState.Recording;
    }

    /// <summary>
    /// Ends the recording; its tracks are then mixed into the source of the tab.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsActive))]
    private void Stop()
    {
        _capture.Send(new CaptureCommand(CaptureCommandKind.Stop));
    }

    /// <summary>
    /// Drops the recording, after asking when it is longer than a minute, or closes the panel when nothing is recorded.
    /// </summary>
    /// <returns>A task that completes when the recording is dropped or kept.</returns>
    [RelayCommand(CanExecute = nameof(CanCancel))]
    private async Task CancelAsync()
    {
        if (!IsActive)
        {
            Closed?.Invoke(this, EventArgs.Empty);

            return;
        }

        if (Elapsed > _confirmDropAfter)
        {
            var question = new ConfirmDialogViewModel(
                _localizer.Get("Recording.DropTitle"),
                _localizer.Format("Recording.CancelMessage", ElapsedText),
                _localizer.Get("Recording.DropConfirm"));
            if (!await _dialogs.ConfirmAsync(question))
            {
                return;
            }
        }

        _dropping = true;
        _capture.Send(new CaptureCommand(CaptureCommandKind.Stop));
    }

    /// <summary>
    /// Tells whether the panel can be cancelled.
    /// </summary>
    /// <returns><see langword="true"/> unless the tracks are being mixed.</returns>
    private bool CanCancel()
    {
        return State != SoundRecorderState.Mixing;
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
    /// Follows the capture process.
    /// </summary>
    /// <param name="sender">The capture client.</param>
    /// <param name="e">The event of the process.</param>
    private void OnCaptureEvent(object? sender, CaptureEvent e)
    {
        if (_disposed)
        {
            return;
        }

        switch (e.Kind)
        {
            case CaptureEventKind.Sources:
                ShowSources(e.Sources ?? []);
                break;
            case CaptureEventKind.Levels:
                ShowLevels(e);
                break;
            case CaptureEventKind.TrackOpened or CaptureEventKind.TrackClosed when e.Track is { } track && _folder is { } folder:
                KeepTrack(folder, track);
                break;
            case CaptureEventKind.SourceLost when Find(e.SourceId) is { } lost:
                lost.IsOpen = false;
                lost.Level = 0;
                break;
            case CaptureEventKind.Error:
                ShowError(e);
                break;
            case CaptureEventKind.Stopped:
                _ = FinishAsync();
                break;
            default:
                break;
        }

        StartCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Says that the capture process ended by itself; what it recorded is mixed.
    /// </summary>
    /// <param name="sender">The capture client.</param>
    /// <param name="e">The event arguments.</param>
    private void OnCaptureExited(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        ErrorMessage = _localizer.Get("Recording.CaptureEnded");
        foreach (var source in Sources)
        {
            source.IsOpen = false;
            source.Level = 0;
        }

        if (_folder is not null)
        {
            _ = FinishAsync();
        }
        else
        {
            State = SoundRecorderState.Unavailable;
        }
    }

    /// <summary>
    /// Brings the list of the sources up to date: new ones are added, checked as last time; checked ones that came back
    /// are opened again; ones that left stay, shown as not available.
    /// </summary>
    /// <param name="sources">The sources the process offers.</param>
    private void ShowSources(IReadOnlyList<CaptureSource> sources)
    {
        foreach (var source in sources)
        {
            var item = Find(source.Id);
            if (item is null)
            {
                item = new RecordingSourceItemViewModel(source, _remembered.Contains(source.Id), OnSourceToggled);
                var at = source.Kind == CaptureSourceKind.Microphone ? Sources.Count(s => !s.IsApplication) : Sources.Count;
                Sources.Insert(at, item);
            }
            else
            {
                item.Source = source;
            }

            item.IsAvailable = true;
            if (item.IsChecked && !item.IsOpen)
            {
                Open(item);
            }
        }

        foreach (var item in Sources.Where(s => sources.All(o => o.Id != s.Id)))
        {
            item.IsAvailable = false;
        }

        if (State == SoundRecorderState.Preparing)
        {
            State = SoundRecorderState.Ready;
        }
    }

    /// <summary>
    /// Shows the levels and the time of the recording, and asks for the sources again from time to time.
    /// </summary>
    /// <param name="e">The event of the levels.</param>
    private void ShowLevels(CaptureEvent e)
    {
        foreach (var item in Sources)
        {
            item.Level = e.Levels?.FirstOrDefault(l => l.SourceId == item.Id)?.Peak ?? 0;
        }

        if (IsActive && e.Elapsed is { } elapsed)
        {
            Elapsed = elapsed;
        }

        if (++_levelsSinceRefresh >= LEVELS_PER_REFRESH)
        {
            _levelsSinceRefresh = 0;
            _capture.Send(new CaptureCommand(CaptureCommandKind.Sources));
        }
    }

    /// <summary>
    /// Opens or closes a source the user checked or unchecked, and remembers the choice.
    /// </summary>
    /// <param name="item">The source.</param>
    private void OnSourceToggled(RecordingSourceItemViewModel item)
    {
        if (item.IsChecked && !item.IsOpen && item.IsAvailable)
        {
            Open(item);
        }
        else if (!item.IsChecked && item.IsOpen)
        {
            _capture.Send(new CaptureCommand(CaptureCommandKind.Close) { SourceId = item.Id });
            item.IsOpen = false;
            item.Level = 0;
        }

        if (item.IsChecked)
        {
            _remembered.Add(item.Id);
        }
        else
        {
            _remembered.Remove(item.Id);
        }

        try
        {
            _settings.Set(SOURCES_SETTING, string.Join('\n', _remembered.Order(StringComparer.Ordinal)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not remembered: the sources are checked again next time.
        }

        StartCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Opens a source in the capture process.
    /// </summary>
    /// <param name="item">The source.</param>
    private void Open(RecordingSourceItemViewModel item)
    {
        _capture.Send(new CaptureCommand(CaptureCommandKind.Open) { SourceId = item.Id });
        item.IsOpen = true;
    }

    /// <summary>
    /// Keeps a track in the manifest of the recording.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    /// <param name="track">The track.</param>
    private void KeepTrack(string folder, CaptureTrack track)
    {
        try
        {
            _store.SaveTrack(folder, track);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = _localizer.Format("Recording.MixFailed", _localizer.Describe(ex));
        }
    }

    /// <summary>
    /// Shows a failure of the process.
    /// </summary>
    /// <param name="e">The event of the failure.</param>
    private void ShowError(CaptureEvent e)
    {
        if (Find(e.SourceId) is { } item && e.Error is CaptureErrorCode.SourceFailed or CaptureErrorCode.SourceNotFound)
        {
            item.IsOpen = false;
            ErrorMessage = _localizer.Format("Recording.SourceFailed", item.Name);

            return;
        }

        ErrorMessage = _localizer.Get(e.Error == CaptureErrorCode.WriteFailed ? "SampleRecorder.WriteFailed" : "SampleRecorder.Failed");
    }

    /// <summary>
    /// Ends a recording: a dropped one is deleted, a kept one is mixed into the source of the tab.
    /// </summary>
    /// <returns>A task that completes when the recording is mixed or dropped.</returns>
    private async Task FinishAsync()
    {
        ReleaseGate();
        if (_folder is not { } folder)
        {
            return;
        }

        _folder = null;
        if (_dropping)
        {
            _store.Delete(folder);
            State = SoundRecorderState.Ready;
            Closed?.Invoke(this, EventArgs.Empty);

            return;
        }

        State = SoundRecorderState.Mixing;
        try
        {
            var file = await _mixdown.MixAsync(folder, CancellationToken.None);
            State = SoundRecorderState.Ready;
            Finished?.Invoke(this, file);
        }
        catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException or IOException or UnauthorizedAccessException)
        {
            ErrorMessage = _localizer.Format("Recording.MixFailed", _localizer.Describe(ex));
            State = SoundRecorderState.Ready;
        }
    }

    /// <summary>
    /// Finds a source by its identifier.
    /// </summary>
    /// <param name="id">The identifier, or <see langword="null"/>.</param>
    /// <returns>The source, or <see langword="null"/>.</returns>
    private RecordingSourceItemViewModel? Find(string? id)
    {
        return id is null ? null : Sources.FirstOrDefault(s => s.Id == id);
    }

    /// <summary>
    /// Gives the gate back when the panel holds it.
    /// </summary>
    private void ReleaseGate()
    {
        if (_holdsGate)
        {
            _holdsGate = false;
            _gate.Exit();
        }
    }
}
