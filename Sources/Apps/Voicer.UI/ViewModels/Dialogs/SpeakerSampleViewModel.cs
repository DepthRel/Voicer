using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Synthesis;
using Voicer.Localization;
using Voicer.Media;
using Voicer.UI.Services.History;
using Voicer.UI.Services.Voices;

namespace Voicer.UI.ViewModels.Dialogs;

/// <summary>
/// The panel of the window of a record that makes a sample of the voice library from one voice: its longest phrases,
/// up to thirty seconds, taken from the kept sound, listened to, named and saved.
/// </summary>
public sealed partial class SpeakerSampleViewModel : ObservableObject, IDisposable
{
    /// <summary>
    /// The localizer of the texts.
    /// </summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// The library the sample is saved into.
    /// </summary>
    private readonly IVoiceLibrary _library;

    /// <summary>
    /// Takes the pieces of the voice out of the sound.
    /// </summary>
    private readonly IVoiceSampleCutter _cutter;

    /// <summary>
    /// The folder of the sample while it is made.
    /// </summary>
    private readonly TemporaryAudioFolder _temporary;

    /// <summary>
    /// Creates the player of a sound file of a known length.
    /// </summary>
    private readonly Func<string, TimeSpan, IAudioPlayer> _createPlayer;

    /// <summary>
    /// The kept sound of the record.
    /// </summary>
    private readonly string _audioFile;

    /// <summary>
    /// The pieces of the voice.
    /// </summary>
    private readonly IReadOnlyList<SamplePiece> _pieces;

    /// <summary>
    /// The sample, once made, or <see langword="null"/>.
    /// </summary>
    private string? _file;

    /// <summary>
    /// How long the sample lasts.
    /// </summary>
    private TimeSpan _duration;

    /// <summary>
    /// The player of the sample, or <see langword="null"/>.
    /// </summary>
    private IAudioPlayer? _player;

    /// <summary>
    /// Whether the sample is being made.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ListenCommand), nameof(SaveCommand))]
    private bool _isPreparing = true;

    /// <summary>
    /// The name the sample is saved under.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name;

    /// <summary>
    /// The description the sample is saved with.
    /// </summary>
    [ObservableProperty]
    private string _description;

    /// <summary>
    /// Whether the sample is in the library.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isSaved;

    /// <summary>
    /// Whether the sample is being listened to.
    /// </summary>
    [ObservableProperty]
    private bool _isListening;

    /// <summary>
    /// What became of the sample, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string? _status;

    /// <summary>
    /// The problem to show, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerSampleViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="library">The library the sample is saved into.</param>
    /// <param name="cutter">Takes the pieces of the voice out of the sound.</param>
    /// <param name="temporary">The folder of the sample while it is made.</param>
    /// <param name="createPlayer">Creates the player of a sound file of a known length.</param>
    /// <param name="audioFile">The kept sound of the record.</param>
    /// <param name="pieces">The pieces of the voice, in the order of time.</param>
    /// <param name="name">The name offered: the name of the voice.</param>
    /// <param name="description">The description offered: where the voice comes from.</param>
    public SpeakerSampleViewModel(
        ILocalizer localizer,
        IVoiceLibrary library,
        IVoiceSampleCutter cutter,
        TemporaryAudioFolder temporary,
        Func<string, TimeSpan, IAudioPlayer> createPlayer,
        string audioFile,
        IReadOnlyList<SamplePiece> pieces,
        string name,
        string description)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _cutter = cutter ?? throw new ArgumentNullException(nameof(cutter));
        _temporary = temporary ?? throw new ArgumentNullException(nameof(temporary));
        _createPlayer = createPlayer ?? throw new ArgumentNullException(nameof(createPlayer));
        ArgumentException.ThrowIfNullOrWhiteSpace(audioFile);
        _audioFile = audioFile;
        _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
        _name = name ?? string.Empty;
        _description = description ?? string.Empty;
    }

    /// <summary>
    /// Gets a value indicating whether a problem is shown.
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>
    /// Gets a value indicating whether what became of the sample is shown.
    /// </summary>
    public bool HasStatus => !string.IsNullOrEmpty(Status);

    /// <summary>
    /// Makes the sample from the pieces of the voice.
    /// </summary>
    /// <returns>A task that completes when the sample is made or the failure shown.</returns>
    public async Task PrepareAsync()
    {
        try
        {
            if (_pieces.Count == 0)
            {
                ErrorMessage = _localizer.Get("SpeakerSample.TooShort");

                return;
            }

            var file = _temporary.NewFile(FfmpegVoiceSampleEncoder.EXTENSION);
            try
            {
                _duration = await _cutter.CutAsync(_audioFile, _pieces, file, CancellationToken.None);
                _file = file;
            }
            catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException or IOException or UnauthorizedAccessException)
            {
                _temporary.Delete(file);
                ErrorMessage = _localizer.Format("SpeakerSample.Failed", _localizer.Describe(ex));
            }
        }
        finally
        {
            IsPreparing = false;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        StopListening();
        if (_file is { } file)
        {
            _file = null;
            _temporary.Delete(file);
        }
    }

    /// <summary>
    /// Plays the sample, or stops it.
    /// </summary>
    [RelayCommand(CanExecute = nameof(HasSample))]
    private void Listen()
    {
        if (_player is { State: PlaybackState.Playing })
        {
            StopListening();

            return;
        }

        StopListening();
        try
        {
            _player = _createPlayer(_file!, _duration);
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
    /// Tells whether the sample is made.
    /// </summary>
    /// <returns><see langword="true"/> when there is a sample.</returns>
    private bool HasSample()
    {
        return !IsPreparing && _file is not null;
    }

    /// <summary>
    /// Saves the sample into the library.
    /// </summary>
    /// <returns>A task that completes when the sample is saved or the failure shown.</returns>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        StopListening();
        ErrorMessage = null;
        try
        {
            var sample = await _library.ImportAsync(_file!, Name, Description, VoiceSampleOrigin.History, CancellationToken.None);
            IsSaved = true;
            Status = _localizer.Format("SpeakerSample.Saved", sample.Name);
        }
        catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException or IOException or UnauthorizedAccessException)
        {
            ErrorMessage = _localizer.Format("SpeakerSample.Failed", _localizer.Describe(ex));
        }
    }

    /// <summary>
    /// Tells whether the sample can be saved.
    /// </summary>
    /// <returns><see langword="true"/> when it is made, not saved yet, and has a name.</returns>
    private bool CanSave()
    {
        return HasSample() && !IsSaved && VoiceSampleText.CleanName(Name) is not null;
    }

    /// <summary>
    /// Stops listening to the sample.
    /// </summary>
    private void StopListening()
    {
        _player?.Dispose();
        _player = null;
        IsListening = false;
    }
}
