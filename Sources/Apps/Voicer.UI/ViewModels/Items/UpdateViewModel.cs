using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Core.Updates;
using Voicer.Downloads.Updates;
using Voicer.Localization;
using Voicer.UI.Enums;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Dialogs;

namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// The new versions of Voicer, as the tab strip and the settings show them: the project page is asked when the
/// application starts and once a day while it runs (unless the user turned that off), or at once from the settings; a newer version is offered as a link
/// that opens the page, which downloads the package of this system at once. Nothing is installed by itself.
/// </summary>
public sealed partial class UpdateViewModel : LocalizedViewModel
{
    /// <summary>
    /// The setting that keeps whether the page is asked by itself: <c>True</c> or <c>False</c>, asked when missing.
    /// </summary>
    public const string AUTO_SETTING = "updates.auto";

    /// <summary>
    /// How long an answer of the page holds before it is asked again.
    /// </summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

    /// <summary>
    /// How long after a failed check the page is asked again: the computer may have been offline for a while.
    /// </summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    /// <summary>
    /// Reads the latest release from the project page.
    /// </summary>
    private readonly IReleaseFeed _feed;

    /// <summary>
    /// Opens the project page in the browser.
    /// </summary>
    private readonly IDialogService _dialogs;

    /// <summary>
    /// The clock of the checks.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The version of this program, three numbers.
    /// </summary>
    private readonly Version _current;

    /// <summary>
    /// The package that replaces this program as it was installed.
    /// </summary>
    private readonly ReleasePackage _package;

    /// <summary>
    /// When the page was asked last, or <see langword="null"/> before the first check.
    /// </summary>
    private DateTimeOffset? _lastCheck;

    /// <summary>
    /// The settings of the user, which keep whether the page is asked by itself.
    /// </summary>
    private readonly ISettingsStore _settings;

    /// <summary>
    /// Whether the page is asked by itself, when the application starts and once a day; the check from the settings works
    /// either way.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    private bool _checksAutomatically;

    /// <summary>
    /// What the last check found.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChecking), nameof(IsLatest), nameof(IsFailed), nameof(HasStatus), nameof(StatusText))]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    private UpdateStatus _status;

    /// <summary>
    /// The newer version found, or <see langword="null"/>; it stays offered when a later check fails.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAvailable), nameof(LinkText), nameof(LinkHint), nameof(DownloadText), nameof(StatusText))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private Version? _available;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="feed">Reads the latest release from the project page.</param>
    /// <param name="dialogs">Opens the project page in the browser.</param>
    /// <param name="time">The clock of the checks.</param>
    /// <param name="current">The version of this program.</param>
    /// <param name="package">The package that replaces this program as it was installed.</param>
    /// <param name="settings">The settings of the user, which keep whether the page is asked by itself.</param>
    public UpdateViewModel(
        ILocalizer localizer,
        IReleaseFeed feed,
        IDialogService dialogs,
        TimeProvider time,
        Version current,
        ReleasePackage package,
        ISettingsStore settings)
        : base(localizer)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _checksAutomatically = !bool.TryParse(settings.Get(AUTO_SETTING), out var automatic) || automatic;
        _feed = feed ?? throw new ArgumentNullException(nameof(feed));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _current = ReleaseVersions.Normalize(current ?? throw new ArgumentNullException(nameof(current)));
        _package = package ?? throw new ArgumentNullException(nameof(package));
    }

    /// <summary>
    /// Gets a value indicating whether a newer version is offered.
    /// </summary>
    public bool IsAvailable => Available is not null;

    /// <summary>
    /// Gets a value indicating whether the page is being asked now.
    /// </summary>
    public bool IsChecking => Status == UpdateStatus.Checking;

    /// <summary>
    /// Gets a value indicating whether this is the latest version.
    /// </summary>
    public bool IsLatest => Status == UpdateStatus.Latest;

    /// <summary>
    /// Gets a value indicating whether the last check failed.
    /// </summary>
    public bool IsFailed => Status == UpdateStatus.Failed;

    /// <summary>
    /// Gets a value indicating whether the settings tell what the last check found.
    /// </summary>
    public bool HasStatus => Status != UpdateStatus.Unknown;

    /// <summary>
    /// Gets the link of the tab strip: <c>Update available: 1.2.3</c>.
    /// </summary>
    public string LinkText => Available is { } version ? Localizer.Format("Update.Available", version.ToString(3)) : string.Empty;

    /// <summary>
    /// Gets what the link does.
    /// </summary>
    public string LinkHint => Available is { } version ? Localizer.Format("Update.AvailableHint", version.ToString(3)) : string.Empty;

    /// <summary>
    /// Gets the label of the button of the settings that downloads the newer version.
    /// </summary>
    public string DownloadText => Available is { } version ? Localizer.Format("Update.Download", version.ToString(3)) : string.Empty;

    /// <summary>
    /// Gets the line under the title of the card: whether the page is asked by itself.
    /// </summary>
    public string Hint => Localizer.Get(ChecksAutomatically ? "Update.Hint" : "Update.HintManual");

    /// <summary>
    /// Gets what the last check found, in words.
    /// </summary>
    public string StatusText => Status switch
    {
        UpdateStatus.Checking => Localizer.Get("Update.Checking"),
        UpdateStatus.Latest => Localizer.Format("Update.Latest", _current.ToString(3)),
        UpdateStatus.Available when Available is { } version => Localizer.Format("Update.NewVersion", version.ToString(3)),
        UpdateStatus.Failed => Localizer.Get("Update.Failed"),
        _ => string.Empty,
    };

    /// <summary>
    /// Asks the page when it is time: at the first call, a day after the last answer, an hour after a failure. The main
    /// window calls it on every tick of its timer.
    /// </summary>
    public void CheckIfDue()
    {
        if (!ChecksAutomatically || IsChecking)
        {
            return;
        }

        var wait = IsFailed ? RetryInterval : CheckInterval;
        if (_lastCheck is { } last && _time.GetUtcNow() - last < wait)
        {
            return;
        }

        _ = CheckAsync();
    }

    /// <summary>
    /// Asks the project page at once whether a newer version is out.
    /// </summary>
    /// <returns>A task that completes when the answer is shown.</returns>
    [RelayCommand(CanExecute = nameof(CanCheck))]
    public async Task CheckAsync()
    {
        _lastCheck = _time.GetUtcNow();
        Status = UpdateStatus.Checking;

        ReleaseManifest manifest;
        try
        {
            manifest = await _feed.ReadAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or TimeoutException or IOException)
        {
            // Not knowing is not "the latest": the settings say the check failed, and an offer found before stays.
            Status = UpdateStatus.Failed;

            return;
        }

        Available = ReleaseVersions.Newer(manifest, _package.System, _current);
        Status = Available is null ? UpdateStatus.Latest : UpdateStatus.Available;
    }

    /// <summary>
    /// Keeps the choice whether the page is asked by itself; once it is on again, the next tick asks when it is time.
    /// </summary>
    /// <param name="value">Whether the page is asked by itself.</param>
    partial void OnChecksAutomaticallyChanged(bool value)
    {
        _settings.Set(AUTO_SETTING, value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Tells whether the page can be asked now: not while it is being asked.
    /// </summary>
    /// <returns><see langword="true"/> when a check can start.</returns>
    private bool CanCheck() => !IsChecking;

    /// <summary>
    /// Opens the project page at its downloads; the page downloads the package of this system at once.
    /// </summary>
    /// <returns>A task that completes when the browser was asked.</returns>
    [RelayCommand(CanExecute = nameof(IsAvailable))]
    private Task DownloadAsync()
    {
        return _dialogs.OpenLinkAsync(ProjectSite.DownloadPage(_package));
    }
}
