using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Protocol;
using Voicer.Core.Synthesis;
using Voicer.Localization;
using Voicer.Media;
using Voicer.UI.Enums;
using Voicer.UI.Services.Capture;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Voices;
using Voicer.UI.ViewModels.Formatting;

namespace Voicer.UI.ViewModels.Dialogs;

/// <summary>
/// The panel of the voice library that records a sample with a microphone: the microphone and its level, a text to read
/// aloud, a recording of up to thirty seconds, then listening, recording again or saving under a name. The sound is
/// taken by the capture process, away from the window.
/// </summary>
public sealed partial class SampleRecorderViewModel : ObservableObject, IDisposable
{
    /// <summary>
    /// The setting of the microphone chosen last.
    /// </summary>
    private const string MICROPHONE_SETTING = "capture.microphone";

    /// <summary>
    /// The level under which the microphone counts as silent.
    /// </summary>
    private const double SILENCE_LEVEL = 0.01;

    /// <summary>
    /// The longest sample.
    /// </summary>
    private static readonly TimeSpan _maxDuration = TimeSpan.FromSeconds(FfmpegVoiceSampleExtractor.MAX_SECONDS);

    /// <summary>
    /// How long a microphone stays silent before the hint is shown.
    /// </summary>
    private static readonly TimeSpan _silenceHintDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The localizer of the texts.
    /// </summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// The capture process.
    /// </summary>
    private readonly ICaptureClient _capture;

    /// <summary>
    /// The library the sample is saved into.
    /// </summary>
    private readonly IVoiceLibrary _library;

    /// <summary>
    /// Creates the player of a sound file of a known length.
    /// </summary>
    private readonly Func<string, TimeSpan, IAudioPlayer> _createPlayer;

    /// <summary>
    /// The settings, where the chosen microphone is remembered.
    /// </summary>
    private readonly ISettingsStore _settings;

    /// <summary>
    /// The folder the recordings are made in (<c>Data/Temp/Recordings</c>).
    /// </summary>
    private readonly TemporaryRecordings _recordings;

    /// <summary>
    /// Lets one recording run at a time.
    /// </summary>
    private readonly RecordingGate _gate;

    /// <summary>
    /// Whether the panel holds the gate.
    /// </summary>
    private bool _holdsGate;

    /// <summary>
    /// The clock of the silence hint.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The folder of the current recording, or <see langword="null"/>.
    /// </summary>
    private string? _recordingFolder;

    /// <summary>
    /// The recorded file, or <see langword="null"/>.
    /// </summary>
    private string? _file;

    /// <summary>
    /// How long the recorded file lasts.
    /// </summary>
    private TimeSpan _duration;

    /// <summary>
    /// The player of the recorded file, or <see langword="null"/>.
    /// </summary>
    private IAudioPlayer? _player;

    /// <summary>
    /// When the microphone was last heard.
    /// </summary>
    private long _lastSound;

    /// <summary>
    /// Whether the stop of the recording was asked already.
    /// </summary>
    private bool _stopping;

    /// <summary>
    /// Whether the panel is closed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    /// The chosen microphone, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private CaptureSource? _selectedMicrophone;

    /// <summary>
    /// What the panel is doing.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWaiting), nameof(IsRecording), nameof(IsRecorded), nameof(CanChooseMicrophone))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand), nameof(ListenCommand), nameof(RecordAgainCommand), nameof(SaveCommand))]
    private SampleRecorderState _state;

    /// <summary>
    /// The level of the microphone, from 0 to 1.
    /// </summary>
    [ObservableProperty]
    private double _level;

    /// <summary>
    /// The time of the recording.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ElapsedText), nameof(ElapsedPercent))]
    private TimeSpan _elapsed;

    /// <summary>
    /// The name the sample is saved under.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name = string.Empty;

    /// <summary>
    /// The description the sample is saved with.
    /// </summary>
    [ObservableProperty]
    private string _description = string.Empty;

    /// <summary>
    /// Whether the microphone has stayed silent long enough to say so.
    /// </summary>
    [ObservableProperty]
    private bool _showSilenceHint;

    /// <summary>
    /// Whether the recording is being listened to.
    /// </summary>
    [ObservableProperty]
    private bool _isListening;

    /// <summary>
    /// The problem to show, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="SampleRecorderViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="capture">The capture process; the panel owns it.</param>
    /// <param name="library">The library the sample is saved into.</param>
    /// <param name="createPlayer">Creates the player of a sound file of a known length.</param>
    /// <param name="settings">The settings, where the chosen microphone is remembered.</param>
    /// <param name="recordings">The folder the recordings are made in.</param>
    /// <param name="gate">Lets one recording run at a time.</param>
    /// <param name="time">The clock of the silence hint; the system clock by default.</param>
    public SampleRecorderViewModel(
        ILocalizer localizer,
        ICaptureClient capture,
        IVoiceLibrary library,
        Func<string, TimeSpan, IAudioPlayer> createPlayer,
        ISettingsStore settings,
        TemporaryRecordings recordings,
        RecordingGate gate,
        TimeProvider? time = null)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _createPlayer = createPlayer ?? throw new ArgumentNullException(nameof(createPlayer));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _recordings = recordings ?? throw new ArgumentNullException(nameof(recordings));
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _time = time ?? TimeProvider.System;
    }

    /// <summary>
    /// Raised when the recording is saved into the library, with the new sample.
    /// </summary>
    public event EventHandler<VoiceSample>? Saved;

    /// <summary>
    /// Gets the microphones of the system, the default one first.
    /// </summary>
    public ObservableCollection<CaptureSource> Microphones { get; } = [];

    /// <summary>
    /// Gets the text to read aloud, in the language of the interface.
    /// </summary>
    public string ReadingText => _localizer.Get("SampleRecorder.ReadingText");

    /// <summary>
    /// Gets a value indicating whether nothing is recorded or waits to be saved: the button that starts a recording shows.
    /// </summary>
    public bool IsWaiting => State is SampleRecorderState.Preparing or SampleRecorderState.Ready or SampleRecorderState.Unavailable;

    /// <summary>
    /// Gets a value indicating whether the microphone is recorded.
    /// </summary>
    public bool IsRecording => State == SampleRecorderState.Recording;

    /// <summary>
    /// Gets a value indicating whether a recording is there to listen to and save.
    /// </summary>
    public bool IsRecorded => State is SampleRecorderState.Recorded or SampleRecorderState.Saving;

    /// <summary>
    /// Gets a value indicating whether the microphone can be changed now.
    /// </summary>
    public bool CanChooseMicrophone => State == SampleRecorderState.Ready;

    /// <summary>
    /// Gets the time of the recording against the longest sample.
    /// </summary>
    public string ElapsedText => _localizer.Format("SampleRecorder.Elapsed", DisplayText.Duration(Elapsed), DisplayText.Duration(_maxDuration));

    /// <summary>
    /// Gets how much of the longest sample is recorded, from 0 to 100.
    /// </summary>
    public double ElapsedPercent => Math.Clamp(Elapsed / _maxDuration * 100, 0, 100);

    /// <summary>
    /// Gets a value indicating whether a problem is shown.
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>
    /// Starts the capture process and asks for the microphones.
    /// </summary>
    public void Begin()
    {
        _capture.EventReceived += OnCaptureEvent;
        _capture.Exited += OnCaptureExited;
        State = SampleRecorderState.Preparing;
        try
        {
            _capture.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            Fail(_localizer.Format("SampleRecorder.CaptureFailed", _localizer.Describe(ex)));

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
        StopListening();
        _capture.EventReceived -= OnCaptureEvent;
        _capture.Exited -= OnCaptureExited;
        _capture.Dispose();
        DeleteRecording();
        ReleaseGate();
    }

    /// <summary>
    /// Closes the microphone that was chosen and opens the new one, and remembers it.
    /// </summary>
    /// <param name="oldValue">The microphone chosen before.</param>
    /// <param name="newValue">The microphone chosen now.</param>
    partial void OnSelectedMicrophoneChanged(CaptureSource? oldValue, CaptureSource? newValue)
    {
        Level = 0;
        _lastSound = _time.GetTimestamp();
        ShowSilenceHint = false;
        if (oldValue is not null)
        {
            _capture.Send(new CaptureCommand(CaptureCommandKind.Close) { SourceId = oldValue.Id });
        }

        if (newValue is null)
        {
            return;
        }

        _capture.Send(new CaptureCommand(CaptureCommandKind.Open) { SourceId = newValue.Id });
        try
        {
            _settings.Set(MICROPHONE_SETTING, newValue.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not remembered: the microphone is chosen again next time.
        }
    }

    /// <summary>
    /// Starts recording the chosen microphone into a new folder.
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
        DeleteRecording();
        _recordingFolder = _recordings.NewFolder();
        _stopping = false;
        Elapsed = TimeSpan.Zero;
        State = SampleRecorderState.Recording;
        _capture.Send(new CaptureCommand(CaptureCommandKind.Start) { Folder = _recordingFolder });
    }

    /// <summary>
    /// Tells whether a recording can start.
    /// </summary>
    /// <returns><see langword="true"/> when a microphone is open and nothing is recorded.</returns>
    private bool CanStart()
    {
        return State == SampleRecorderState.Ready && SelectedMicrophone is not null;
    }

    /// <summary>
    /// Ends the recording.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsRecording))]
    private void Stop()
    {
        if (_stopping)
        {
            return;
        }

        _stopping = true;
        _capture.Send(new CaptureCommand(CaptureCommandKind.Stop));
    }

    /// <summary>
    /// Plays the recording, or stops it.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsRecorded))]
    private void Listen()
    {
        if (_player is not null)
        {
            StopListening();

            return;
        }

        if (_file is null)
        {
            return;
        }

        try
        {
            _player = _createPlayer(_file, _duration);
            _player.Play();
            IsListening = true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException)
        {
            StopListening();
            ErrorMessage = _localizer.Format("VoiceLibrary.PlayFailed", _localizer.Describe(ex));
        }
    }

    /// <summary>
    /// Drops the recording and gets ready for a new one.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsRecorded))]
    private void RecordAgain()
    {
        StopListening();
        DeleteRecording();
        Elapsed = TimeSpan.Zero;
        State = SampleRecorderState.Ready;
    }

    /// <summary>
    /// Saves the recording into the library under its name.
    /// </summary>
    /// <returns>A task that completes when the sample is saved or the failure shown.</returns>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        StopListening();
        ErrorMessage = null;
        State = SampleRecorderState.Saving;
        try
        {
            var sample = await _library.ImportAsync(_file!, Name, Description, VoiceSampleOrigin.Microphone, CancellationToken.None);
            Saved?.Invoke(this, sample);
        }
        catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException or IOException or UnauthorizedAccessException)
        {
            ErrorMessage = _localizer.Format("SampleRecorder.SaveFailed", _localizer.Describe(ex));
            State = SampleRecorderState.Recorded;
        }
    }

    /// <summary>
    /// Tells whether the recording can be saved.
    /// </summary>
    /// <returns><see langword="true"/> when there is a recording with a name.</returns>
    private bool CanSave()
    {
        return State == SampleRecorderState.Recorded && _file is not null && VoiceSampleText.CleanName(Name) is not null;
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
                ShowMicrophones(e.Sources ?? []);
                break;
            case CaptureEventKind.Levels:
                ShowLevels(e);
                break;
            case CaptureEventKind.TrackClosed when e.Track is { } track:
                _file = track.FilePath;
                _duration = track.Duration ?? TimeSpan.Zero;
                break;
            case CaptureEventKind.Stopped:
                Finish(e.Elapsed);
                break;
            case CaptureEventKind.SourceLost when e.SourceId == SelectedMicrophone?.Id:
                ErrorMessage = _localizer.Get("SampleRecorder.MicrophoneLost");
                Stop();
                break;
            case CaptureEventKind.Error:
                ErrorMessage = _localizer.Get(e.Error switch
                {
                    CaptureErrorCode.SourceFailed or CaptureErrorCode.SourceNotFound => "SampleRecorder.MicrophoneFailed",
                    CaptureErrorCode.WriteFailed => "SampleRecorder.WriteFailed",
                    _ => "SampleRecorder.Failed",
                });
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Says that the capture process ended by itself.
    /// </summary>
    /// <param name="sender">The capture client.</param>
    /// <param name="e">The event arguments.</param>
    private void OnCaptureExited(object? sender, EventArgs e)
    {
        if (!_disposed)
        {
            Fail(_localizer.Get("SampleRecorder.CaptureEnded"));
        }
    }

    /// <summary>
    /// Fills the list of the microphones and chooses the remembered one, or the first.
    /// </summary>
    /// <param name="sources">The sources of the process.</param>
    private void ShowMicrophones(IReadOnlyList<CaptureSource> sources)
    {
        Microphones.Clear();
        foreach (var source in sources.Where(s => s.Kind == CaptureSourceKind.Microphone))
        {
            Microphones.Add(source);
        }

        var remembered = _settings.Get(MICROPHONE_SETTING);
        if (State == SampleRecorderState.Preparing)
        {
            State = SampleRecorderState.Ready;
        }

        SelectedMicrophone = Microphones.FirstOrDefault(m => m.Id == remembered) ?? Microphones.FirstOrDefault();
        if (SelectedMicrophone is null)
        {
            ErrorMessage = _localizer.Get("SampleRecorder.NoMicrophones");
        }
    }

    /// <summary>
    /// Shows the level of the chosen microphone and the time of the recording, says when the microphone stays silent,
    /// and stops the recording at the longest sample.
    /// </summary>
    /// <param name="e">The event of the levels.</param>
    private void ShowLevels(CaptureEvent e)
    {
        var level = e.Levels?.FirstOrDefault(l => l.SourceId == SelectedMicrophone?.Id)?.Peak ?? 0;
        Level = level;
        if (level >= SILENCE_LEVEL)
        {
            _lastSound = _time.GetTimestamp();
        }

        ShowSilenceHint = SelectedMicrophone is not null && _time.GetElapsedTime(_lastSound) >= _silenceHintDelay;

        if (State == SampleRecorderState.Recording && e.Elapsed is { } elapsed)
        {
            Elapsed = elapsed;
            if (elapsed >= _maxDuration)
            {
                Stop();
            }
        }

        if (_player is { State: not PlaybackState.Playing })
        {
            StopListening();
        }
    }

    /// <summary>
    /// Ends the recording: a recorded file is offered to listen to and save, otherwise a new recording can start.
    /// </summary>
    /// <param name="elapsed">The time of the recording.</param>
    private void Finish(TimeSpan? elapsed)
    {
        ReleaseGate();
        Elapsed = elapsed ?? Elapsed;
        if (_file is null || _duration <= TimeSpan.Zero)
        {
            State = SampleRecorderState.Ready;

            return;
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            Name = _localizer.Get("SampleRecorder.DefaultName");
        }

        State = SampleRecorderState.Recorded;
    }

    /// <summary>
    /// Leaves the panel unable to record, with the reason.
    /// </summary>
    /// <param name="message">The reason.</param>
    private void Fail(string message)
    {
        ReleaseGate();
        ErrorMessage = message;
        Level = 0;
        State = SampleRecorderState.Unavailable;
    }

    /// <summary>
    /// Stops listening to the recording.
    /// </summary>
    private void StopListening()
    {
        _player?.Dispose();
        _player = null;
        IsListening = false;
    }

    /// <summary>
    /// Removes the folder of the last recording, if it can.
    /// </summary>
    private void DeleteRecording()
    {
        _file = null;
        _duration = TimeSpan.Zero;
        if (_recordingFolder is not { } folder)
        {
            return;
        }

        _recordingFolder = null;
        _recordings.Delete(folder);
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
