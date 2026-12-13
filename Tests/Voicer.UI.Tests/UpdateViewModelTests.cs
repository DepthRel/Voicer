using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Voicer.Core.Enums;
using Voicer.Core.Updates;
using Voicer.Downloads.Updates;
using Voicer.UI.Enums;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.ViewModels.Items;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the new versions as the tab strip and the settings show them: when the page is asked, what is said and what
/// the link opens.
/// </summary>
public sealed class UpdateViewModelTests
{
    /// <summary>
    /// Reads the latest release.
    /// </summary>
    private readonly IReleaseFeed _feed = Substitute.For<IReleaseFeed>();

    /// <summary>
    /// Opens the page in the browser.
    /// </summary>
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    /// <summary>
    /// The clock of the tests.
    /// </summary>
    private readonly FakeTimeProvider _time = new();

    /// <summary>
    /// The settings of the user, empty: the page is asked by itself.
    /// </summary>
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();

    /// <summary>
    /// The view model under test: version 0.1.0 of a portable folder of Windows.
    /// </summary>
    private readonly UpdateViewModel _update;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateViewModelTests"/> class.
    /// </summary>
    public UpdateViewModelTests()
    {
        _update = new UpdateViewModel(
            TestTexts.Russian,
            _feed,
            _dialogs,
            _time,
            new Version(0, 1, 0, 0),
            new ReleasePackage(ReleaseSystem.Windows, ReleasePackage.ZIP_FIELD),
            _settings);
    }

    /// <summary>
    /// A newer version is offered as a link, and the settings say it is out.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Check_NewerVersion_IsOffered()
    {
        Release("1.2.3");

        await _update.CheckAsync();

        _update.Status.Should().Be(UpdateStatus.Available);
        _update.IsAvailable.Should().BeTrue();
        _update.LinkText.Should().Be(TestTexts.Russian.Format("Update.Available", "1.2.3"));
        _update.StatusText.Should().Be(TestTexts.Russian.Format("Update.NewVersion", "1.2.3"));
        _update.DownloadCommand.CanExecute(null).Should().BeTrue();
    }

    /// <summary>
    /// The same version is the latest: nothing is offered.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Check_SameVersion_IsTheLatest()
    {
        Release("0.1.0");

        await _update.CheckAsync();

        _update.IsLatest.Should().BeTrue();
        _update.IsAvailable.Should().BeFalse();
        _update.StatusText.Should().Be(TestTexts.Russian.Format("Update.Latest", "0.1.0"));
        _update.DownloadCommand.CanExecute(null).Should().BeFalse();
    }

    /// <summary>
    /// A page that does not answer is a failure, not "the latest"; a version found before stays offered.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Check_Failure_KeepsTheOffer()
    {
        Release("1.2.3");
        await _update.CheckAsync();
        _feed.ReadAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));

        await _update.CheckAsync();

        _update.IsFailed.Should().BeTrue();
        _update.StatusText.Should().Be(TestTexts.Russian.Get("Update.Failed"));
        _update.IsAvailable.Should().BeTrue();
    }

    /// <summary>
    /// The page is asked at the first tick, then once a day; not in between.
    /// </summary>
    [Fact]
    public void CheckIfDue_AsksAtTheStartAndOnceADay()
    {
        Release("0.1.0");

        _update.CheckIfDue();
        _time.Advance(TimeSpan.FromHours(23));
        _update.CheckIfDue();
        _feed.Received(1).ReadAsync(Arg.Any<CancellationToken>());

        _time.Advance(TimeSpan.FromHours(1));
        _update.CheckIfDue();
        _feed.Received(2).ReadAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// After a failure the page is asked again in an hour, not in a day.
    /// </summary>
    [Fact]
    public void CheckIfDue_RetriesAFailureInAnHour()
    {
        _feed.ReadAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException());

        _update.CheckIfDue();
        _time.Advance(TimeSpan.FromMinutes(59));
        _update.CheckIfDue();
        _feed.Received(1).ReadAsync(Arg.Any<CancellationToken>());

        _time.Advance(TimeSpan.FromMinutes(1));
        _update.CheckIfDue();
        _feed.Received(2).ReadAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// With the automatic check turned off, the page is asked only from the settings; the choice is kept and the card says
    /// so.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task AutomaticCheckOff_AsksOnlyFromTheSettings()
    {
        Release("1.2.3");
        _update.Hint.Should().Be(TestTexts.Russian.Get("Update.Hint"));

        _update.ChecksAutomatically = false;
        _update.CheckIfDue();

        _settings.Received(1).Set(UpdateViewModel.AUTO_SETTING, "False");
        _update.Hint.Should().Be(TestTexts.Russian.Get("Update.HintManual"));
        await _feed.DidNotReceive().ReadAsync(Arg.Any<CancellationToken>());

        await _update.CheckCommand.ExecuteAsync(null);
        _update.IsAvailable.Should().BeTrue();
    }

    /// <summary>
    /// A kept choice to check by hand is read back when the application starts.
    /// </summary>
    [Fact]
    public void AutomaticCheck_KeptChoiceIsRead()
    {
        var settings = Substitute.For<ISettingsStore>();
        settings.Get(UpdateViewModel.AUTO_SETTING).Returns("False");

        var update = new UpdateViewModel(
            TestTexts.Russian,
            _feed,
            _dialogs,
            _time,
            new Version(0, 1, 0),
            new ReleasePackage(ReleaseSystem.Windows, ReleasePackage.ZIP_FIELD),
            settings);
        update.CheckIfDue();

        update.ChecksAutomatically.Should().BeFalse();
        _feed.DidNotReceive().ReadAsync(Arg.Any<CancellationToken>());
        settings.DidNotReceive().Set(Arg.Any<string>(), Arg.Any<string>());
    }

    /// <summary>
    /// The link opens the project page, which downloads the package of this installation at once.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Download_OpensThePageOfThePackage()
    {
        Release("1.2.3");
        await _update.CheckAsync();

        await _update.DownloadCommand.ExecuteAsync(null);

        await _dialogs.Received(1).OpenLinkAsync(new Uri("https://depthrel.github.io/Voicer/?download=windows.zip#download"));
    }

    /// <summary>
    /// Makes the page name a release of Windows.
    /// </summary>
    /// <param name="version">The version of the release.</param>
    private void Release(string version)
    {
        _feed.ReadAsync(Arg.Any<CancellationToken>())
            .Returns(new ReleaseManifest(new ReleaseEntry(version), null, null));
    }
}
