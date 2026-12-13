using FluentAssertions;
using NSubstitute;
using Voicer.UI.Services.Transcription;
using Voicer.UI.ViewModels.Items;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of a model the recognition uses besides Whisper, as the settings show it.
/// </summary>
public sealed class HelperModelItemViewModelTests
{
    /// <summary>
    /// The model; it is missing unless a test says otherwise.
    /// </summary>
    private readonly IModelPackage _package = Substitute.For<IModelPackage>();

    /// <summary>
    /// A missing model is marked and offered with its size; once downloaded it is not offered again.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Install_DownloadsAMissingModel()
    {
        _package.SizeBytes.Returns(2L << 20);
        var item = Item();

        item.IsMissing.Should().BeTrue();
        item.StatusText.Should().Be(TestTexts.English.Get("HelperModel.Missing"));
        item.SizeText.Should().Be(TestTexts.English.Format("Units.Megabytes", 2.0));
        item.InstallCommand.CanExecute(null).Should().BeTrue();

        _package.InstallAsync(default, default).ReturnsForAnyArgs(_ =>
        {
            _package.IsReady.Returns(true);

            return Task.CompletedTask;
        });
        await item.InstallCommand.ExecuteAsync(null);

        item.IsInstalled.Should().BeTrue();
        item.IsMissing.Should().BeFalse();
        item.StatusText.Should().Be(TestTexts.English.Get("Models.Installed"));
        item.InstallCommand.CanExecute(null).Should().BeFalse();
    }

    /// <summary>
    /// A download that failed says why, and the model stays offered.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Install_ThatFailed_SaysWhy()
    {
        _package.InstallAsync(default, default).ReturnsForAnyArgs(Task.FromException(new HttpRequestException("offline")));
        var item = Item();

        await item.InstallCommand.ExecuteAsync(null);

        item.Error.Should().Be(TestTexts.English.Format("HelperModel.SpeakersFailed", "offline"));
        item.IsMissing.Should().BeTrue();
        item.IsInstalling.Should().BeFalse();
    }

    /// <summary>
    /// A model downloaded elsewhere (with the first Whisper model) is seen once the settings look again.
    /// </summary>
    [Fact]
    public void Refresh_SeesAModelDownloadedElsewhere()
    {
        var item = Item();

        _package.IsReady.Returns(true);
        item.Refresh();

        item.IsInstalled.Should().BeTrue();
    }

    /// <summary>
    /// Creates the item over the fake model.
    /// </summary>
    /// <returns>The item.</returns>
    private HelperModelItemViewModel Item()
    {
        return new HelperModelItemViewModel(TestTexts.English, _package, "HelperModel.SpeakersFailed");
    }
}
