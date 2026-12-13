using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Downloads;
using Voicer.Downloads.Enums;
using Voicer.Localization;
using Voicer.UI.Services.Transcription;
using Voicer.UI.ViewModels.Formatting;

namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// A model the recognition uses besides Whisper, in the settings: whether it is downloaded, the button that downloads
/// it with its size, the progress and the cancel. It is downloaded only here, when the user asks.
/// </summary>
public sealed partial class HelperModelItemViewModel : LocalizedViewModel
{
    /// <summary>
    /// The model.
    /// </summary>
    private readonly IModelPackage _package;

    /// <summary>
    /// The key of the text of a download that failed, with the reason in <c>{0}</c>.
    /// </summary>
    private readonly string _failureKey;

    /// <summary>
    /// Stops the download in progress, or <see langword="null"/>.
    /// </summary>
    private CancellationTokenSource? _download;

    /// <summary>
    /// Whether the model is on this computer.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsMissing))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _isInstalled;

    /// <summary>
    /// Whether the model is being downloaded.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsMissing))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(CancelCommand))]
    private bool _isInstalling;

    /// <summary>
    /// The progress of the download, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(ProgressPercent))]
    private DownloadProgress? _progress;

    /// <summary>
    /// Why the last download failed, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    /// <summary>
    /// Initializes a new instance of the <see cref="HelperModelItemViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="package">The model.</param>
    /// <param name="failureKey">The key of the text of a download that failed, with the reason in <c>{0}</c>.</param>
    public HelperModelItemViewModel(ILocalizer localizer, IModelPackage package, string failureKey)
        : base(localizer)
    {
        _package = package ?? throw new ArgumentNullException(nameof(package));
        ArgumentException.ThrowIfNullOrWhiteSpace(failureKey);
        _failureKey = failureKey;
        _isInstalled = package.IsReady;
    }

    /// <summary>
    /// Gets a value indicating whether the model is missing and not being downloaded: the settings mark it.
    /// </summary>
    public bool IsMissing => !IsInstalled && !IsInstalling;

    /// <summary>
    /// Gets the size of the download.
    /// </summary>
    public string SizeText => DisplayText.Bytes(Localizer, _package.SizeBytes);

    /// <summary>
    /// Gets how much of the download is done, from 0 to 100.
    /// </summary>
    public double ProgressPercent => Progress?.Percent ?? 0;

    /// <summary>
    /// Gets a value indicating whether a failure is shown.
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(Error);

    /// <summary>
    /// Gets the state of the model in words.
    /// </summary>
    public string StatusText
    {
        get
        {
            if (IsInstalling)
            {
                return Progress switch
                {
                    { Stage: DownloadStage.Verifying } p => Localizer.Format("Models.Verifying", p.Percent),
                    { } p => Localizer.Format("Models.Received", DisplayText.Bytes(Localizer, p.DoneBytes), DisplayText.Bytes(Localizer, p.TotalBytes)),
                    _ => Localizer.Get("Models.Starting"),
                };
            }

            return Localizer.Get(IsInstalled ? "Models.Installed" : "HelperModel.Missing");
        }
    }

    /// <summary>
    /// Looks again whether the model is on this computer.
    /// </summary>
    public void Refresh()
    {
        if (!IsInstalling)
        {
            IsInstalled = _package.IsReady;
        }
    }

    /// <summary>
    /// Downloads the model.
    /// </summary>
    /// <returns>A task that completes when the download ends.</returns>
    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        Error = null;
        IsInstalling = true;
        _download = new CancellationTokenSource();
        try
        {
            await _package.InstallAsync(new Progress<DownloadProgress>(p => Progress = p), _download.Token);
        }
        catch (OperationCanceledException)
        {
            // Nothing to report: the user stopped it; the part downloaded is kept for the next time.
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Error = Localizer.Format(_failureKey, Localizer.Describe(ex));
        }
        finally
        {
            _download.Dispose();
            _download = null;
            IsInstalling = false;
            Progress = null;
            IsInstalled = _package.IsReady;
        }
    }

    /// <summary>
    /// Tells whether the download can start now.
    /// </summary>
    /// <returns><see langword="true"/> when the model is missing and not being downloaded.</returns>
    private bool CanInstall()
    {
        return !IsInstalled && !IsInstalling;
    }

    /// <summary>
    /// Stops the download.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsInstalling))]
    private void Cancel()
    {
        _download?.Cancel();
    }
}
