using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Core.Media;
using Voicer.Core.Synthesis;
using Voicer.Localization;
using Voicer.Media.Ffmpeg;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.Services.Voices;
using Voicer.UI.ViewModels.Items;

namespace Voicer.UI.ViewModels.Dialogs;

/// <summary>
/// The window of the voice library: the samples, the newest first, each named and described in place, listened to
/// and deleted; a new one added from a file. Closing the window stops the listening.
/// </summary>
public sealed partial class VoiceLibraryViewModel : ObservableObject, IVoiceSampleActions, IDisposable
{
    /// <summary>
    /// The localizer of the texts.
    /// </summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// The library.
    /// </summary>
    private readonly IVoiceLibrary _library;

    /// <summary>
    /// Plays a sample to listen to it.
    /// </summary>
    private readonly ISamplePreview _preview;

    /// <summary>
    /// The dialogs: the file picker and the question before a deletion.
    /// </summary>
    private readonly IDialogService _dialogs;

    /// <summary>
    /// The locator of FFmpeg, which encodes an added file.
    /// </summary>
    private readonly IFfmpegLocator _ffmpeg;

    /// <summary>
    /// Creates the panel that records a sample.
    /// </summary>
    private readonly Func<SampleRecorderViewModel> _createRecorder;

    /// <summary>
    /// The problem to show, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    /// <summary>
    /// The open panel that records a sample, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecorder))]
    [NotifyCanExecuteChangedFor(nameof(RecordCommand))]
    private SampleRecorderViewModel? _recorder;

    /// <summary>
    /// Whether a file is being added.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportFromFileCommand))]
    private bool _isImporting;

    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceLibraryViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="library">The library.</param>
    /// <param name="preview">Plays a sample to listen to it.</param>
    /// <param name="dialogs">The dialogs.</param>
    /// <param name="ffmpeg">The locator of FFmpeg.</param>
    /// <param name="createRecorder">Creates the panel that records a sample.</param>
    public VoiceLibraryViewModel(
        ILocalizer localizer,
        IVoiceLibrary library,
        ISamplePreview preview,
        IDialogService dialogs,
        IFfmpegLocator ffmpeg,
        Func<SampleRecorderViewModel> createRecorder)
    {
        _createRecorder = createRecorder ?? throw new ArgumentNullException(nameof(createRecorder));
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _preview = preview ?? throw new ArgumentNullException(nameof(preview));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _ffmpeg = ffmpeg ?? throw new ArgumentNullException(nameof(ffmpeg));

        Samples.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        _preview.Changed += OnPreviewChanged;
    }

    /// <summary>
    /// Gets the samples, the newest first.
    /// </summary>
    public ObservableCollection<VoiceSampleItemViewModel> Samples { get; } = [];

    /// <summary>
    /// Gets a value indicating whether the library has no sample.
    /// </summary>
    public bool IsEmpty => Samples.Count == 0;

    /// <summary>
    /// Gets a value indicating whether a problem is shown.
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>
    /// Gets a value indicating whether the panel that records a sample is open.
    /// </summary>
    public bool HasRecorder => Recorder is not null;

    /// <summary>
    /// Lists the samples of the library.
    /// </summary>
    /// <returns>A task that completes when the list is filled or the failure is shown.</returns>
    public async Task LoadAsync()
    {
        IReadOnlyList<VoiceSample> samples;
        try
        {
            samples = await _library.ListAsync(CancellationToken.None);
        }
        catch (IOException ex)
        {
            ErrorMessage = _localizer.Format("VoiceLibrary.LoadFailed", _localizer.Describe(ex));

            return;
        }

        Samples.Clear();
        foreach (var sample in samples)
        {
            Samples.Add(new VoiceSampleItemViewModel(_localizer, sample, this));
        }

        OnPreviewChanged(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public async Task CommitAsync(VoiceSampleItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);

        try
        {
            if (await _library.UpdateAsync(item.Sample, item.Name, item.Description, CancellationToken.None) is { } saved)
            {
                item.Accept(saved);
            }
            else
            {
                item.Revert();
            }
        }
        catch (IOException ex)
        {
            item.Revert();
            ErrorMessage = _localizer.Format("VoiceLibrary.UpdateFailed", _localizer.Describe(ex));
        }
    }

    /// <inheritdoc />
    public async Task PlayAsync(VoiceSampleItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);

        try
        {
            await _preview.ToggleAsync(item.Sample, CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
        {
            ErrorMessage = _localizer.Format("VoiceLibrary.PlayFailed", _localizer.Describe(ex));
        }
    }

    /// <inheritdoc />
    public async Task DeleteAsync(VoiceSampleItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var question = new ConfirmDialogViewModel(
            _localizer.Get("VoiceLibrary.DeleteTitle"),
            _localizer.Format("VoiceLibrary.DeleteMessage", item.Sample.Name),
            _localizer.Get("VoiceLibrary.DeleteConfirm"));
        if (!await _dialogs.ConfirmAsync(question))
        {
            return;
        }

        if (_preview.PlayingId == item.Id)
        {
            _preview.Stop();
        }

        try
        {
            await _library.DeleteAsync(item.Id, CancellationToken.None);
            Samples.Remove(item);
        }
        catch (IOException ex)
        {
            ErrorMessage = _localizer.Format("VoiceLibrary.DeleteFailed", _localizer.Describe(ex));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        CloseRecorder();
        _preview.Changed -= OnPreviewChanged;
        _preview.Stop();
    }

    /// <summary>
    /// Opens the panel that records a sample with a microphone.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRecord))]
    private void Record()
    {
        ErrorMessage = null;
        _preview.Stop();
        var recorder = _createRecorder();
        recorder.Saved += OnRecorderSaved;
        Recorder = recorder;
        recorder.Begin();
    }

    /// <summary>
    /// Tells whether the panel that records a sample can open.
    /// </summary>
    /// <returns><see langword="true"/> when it is not open.</returns>
    private bool CanRecord()
    {
        return Recorder is null;
    }

    /// <summary>
    /// Closes the panel that records a sample; a recording not saved is dropped.
    /// </summary>
    [RelayCommand]
    private void CloseRecorder()
    {
        if (Recorder is not { } recorder)
        {
            return;
        }

        Recorder = null;
        recorder.Saved -= OnRecorderSaved;
        recorder.Dispose();
    }

    /// <summary>
    /// Puts a recorded sample on top of the list and closes the panel.
    /// </summary>
    /// <param name="sender">The panel.</param>
    /// <param name="sample">The saved sample.</param>
    private void OnRecorderSaved(object? sender, VoiceSample sample)
    {
        Samples.Insert(0, new VoiceSampleItemViewModel(_localizer, sample, this));
        CloseRecorder();
    }

    /// <summary>
    /// Adds the beginning of the sound of a file the user picks, on top of the list.
    /// </summary>
    /// <returns>A task that completes when the sample is added, the picker closed or the failure shown.</returns>
    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task ImportFromFileAsync()
    {
        ErrorMessage = null;
        if (_ffmpeg.Locate() is null)
        {
            ErrorMessage = _localizer.Get("Transcription.FfmpegMissing");

            return;
        }

        var path = await _dialogs.PickMediaFileAsync(
            _localizer.Get("VoiceLibrary.PickerTitle"),
            _localizer.Get("Transcription.PickerFilter"),
            MediaFormats.AllExtensions);
        if (path is null)
        {
            return;
        }

        IsImporting = true;
        try
        {
            var sample = await _library.ImportFileAsync(path, CancellationToken.None);
            Samples.Insert(0, new VoiceSampleItemViewModel(_localizer, sample, this));
        }
        catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException or IOException or UnauthorizedAccessException)
        {
            ErrorMessage = _localizer.Format("VoiceLibrary.ImportFailed", _localizer.Describe(ex));
        }
        finally
        {
            IsImporting = false;
        }
    }

    /// <summary>
    /// Tells whether a file can be added now.
    /// </summary>
    /// <returns><see langword="true"/> when no file is being added.</returns>
    private bool CanImport()
    {
        return !IsImporting;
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
    /// Marks the row whose sample plays.
    /// </summary>
    /// <param name="sender">The preview.</param>
    /// <param name="e">The event arguments.</param>
    private void OnPreviewChanged(object? sender, EventArgs e)
    {
        var playing = _preview.PlayingId;
        foreach (var item in Samples)
        {
            item.IsPlaying = item.Id == playing;
        }
    }
}
