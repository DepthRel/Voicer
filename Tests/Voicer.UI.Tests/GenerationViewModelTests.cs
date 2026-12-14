using FluentAssertions;
using NSubstitute;
using Voicer.Core.Devices;
using Voicer.Core.Diagnostics;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Synthesis;
using Voicer.Core.Transcripts;
using Voicer.Media.Ffmpeg;
using Voicer.Speech.Llama.Tools;
using Voicer.UI.Enums;
using Voicer.UI.Services.Configuration;
using Voicer.UI.Services.Dialogs;
using Voicer.UI.Services.Generation;
using Voicer.UI.Services.History;
using Voicer.UI.Services.Voices;
using Voicer.UI.Services.Worker;
using Voicer.UI.ViewModels.Dialogs;
using Voicer.UI.ViewModels.Items;
using Voicer.UI.ViewModels.Pages;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the Generation tab: when the generation can start, the choices of a model, and the result.
/// </summary>
public sealed class GenerationViewModelTests
{
    /// <summary>
    /// The store of the voice models.
    /// </summary>
    private readonly IVoiceModelStore _store = Substitute.For<IVoiceModelStore>();

    /// <summary>
    /// The places of the settings the page opened, in order.
    /// </summary>
    private readonly List<SettingsSection> _opened = [];

    /// <summary>
    /// The worker that lists the devices.
    /// </summary>
    private readonly IWorkerClient _worker = Substitute.For<IWorkerClient>();

    /// <summary>
    /// The runner of the generation.
    /// </summary>
    private readonly IGenerationRunner _runner = Substitute.For<IGenerationRunner>();

    /// <summary>
    /// Keeps the generated speech in the history.
    /// </summary>
    private readonly IRecordKeeper _keeper = Substitute.For<IRecordKeeper>();

    /// <summary>
    /// The locator of llama.cpp.
    /// </summary>
    private readonly ILlamaCppLocator _llamaCpp = Substitute.For<ILlamaCppLocator>();

    /// <summary>
    /// Keeps the choices of the page.
    /// </summary>
    private readonly IGenerationPreferencesStore _preferences = Substitute.For<IGenerationPreferencesStore>();

    /// <summary>
    /// The player of the result.
    /// </summary>
    private readonly IAudioPlayer _player = Substitute.For<IAudioPlayer>();

    /// <summary>
    /// A sample of the voice library.
    /// </summary>
    private readonly VoiceSample _anna = new(5, "Anna", "calm", VoiceSampleOrigin.File, TimeSpan.FromSeconds(18), DateTimeOffset.UnixEpoch);

    /// <summary>
    /// The voice library; it holds <see cref="_anna"/> by default.
    /// </summary>
    private readonly IVoiceLibrary _library = Substitute.For<IVoiceLibrary>();

    /// <summary>
    /// The listening to a sample.
    /// </summary>
    private readonly ISamplePreview _preview = Substitute.For<ISamplePreview>();

    /// <summary>
    /// The dialogs.
    /// </summary>
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerationViewModelTests"/> class.
    /// </summary>
    public GenerationViewModelTests()
    {
        _store.Installed().Returns([VoiceModelCatalog.Qwen3Tts, VoiceModelCatalog.Kokoro]);
        _store.IsInstalled(default!).ReturnsForAnyArgs(true);
        _worker.ListDevicesAsync(default).ReturnsForAnyArgs([new ComputeDevice(ComputeDeviceKind.Cpu, -1, "CPU", 1, 2)]);
        _preferences.Load().Returns(GenerationPreferences.Empty);
        _llamaCpp.Locate().Returns("/tools/llama-tts");
        _library.ListAsync(Arg.Any<CancellationToken>()).Returns([_anna]);
    }

    /// <summary>
    /// Generate is available only with a text that is not only spaces.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Generate_NeedsAText()
    {
        var page = await ReadyPage();

        page.GenerateCommand.CanExecute(null).Should().BeFalse();
        page.Text = "   \n\t ";
        page.GenerateCommand.CanExecute(null).Should().BeFalse();
        page.Text = "Hello.";
        page.GenerateCommand.CanExecute(null).Should().BeTrue();
    }

    /// <summary>
    /// A model offers its own languages and voices; the remembered ones are chosen again.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Model_OffersItsLanguagesAndVoices_AndTheRememberedOnes()
    {
        _preferences.Load().Returns(new GenerationPreferences(VoiceModelCatalog.Kokoro.Id, "en", "bm_george", null));
        var page = await ReadyPage();

        page.SelectedModel.Should().Be(VoiceModelCatalog.Kokoro);
        page.HasLanguageChoice.Should().BeFalse();
        page.HasVoices.Should().BeTrue();
        page.VoiceColumn.Should().Be(0, "a model without a choice of language shows its voices in the first column");
        page.SelectedVoice!.Id.Should().Be("bm_george");
        page.SelectedVoice.Title.Should().Be("George · British English, male");
        page.CanUseSample.Should().BeFalse();

        page.SelectedModel = VoiceModelCatalog.Qwen3Tts;

        page.HasLanguageChoice.Should().BeTrue();
        page.SelectedLanguage!.Code.Should().Be("en");
        page.VoiceColumn.Should().Be(2);
        page.HasVoices.Should().BeFalse();
        page.CanUseSample.Should().BeTrue();
        page.ShowSampleHint.Should().BeTrue("Qwen3-TTS speaks well only with a sample");
    }

    /// <summary>
    /// A generation gives the result to the player, keeps it in the history and remembers the choices.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Generate_OpensThePlayer_AndKeepsTheRecord()
    {
        var transcript = new Transcript("/tmp/Hello.wav", "Kokoro 82M", "CPU", "en", DateTimeOffset.UnixEpoch, [], RecordKind.Generation);
        _runner.RunAsync(default!, default, default).ReturnsForAnyArgs(new GenerationResult("/tmp/Hello.wav", TimeSpan.FromSeconds(3), transcript));
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));
        var page = await ReadyPage();
        page.SelectedModel = VoiceModelCatalog.Kokoro;
        page.Text = "Hello.";

        await page.GenerateCommand.ExecuteAsync(null);

        page.HasError.Should().BeFalse();
        page.HasResult.Should().BeTrue();
        page.HasPlayer.Should().BeTrue();
        page.IsBusy.Should().BeFalse();
        await _runner.Received(1).RunAsync(
            Arg.Is<GenerationRequest>(r => r.Text == "Hello." && r.Voice.Model == VoiceModelCatalog.Kokoro && r.Voice.Voice == "af_heart" && r.Voice.SamplePath == null),
            Arg.Any<IProgress<GenerationProgress>?>(),
            Arg.Any<CancellationToken>());
        await _keeper.Received(1).KeepAsync(transcript, Arg.Any<IProgress<double>?>(), Arg.Any<CancellationToken>());
        _preferences.Received(1).Save(new GenerationPreferences(VoiceModelCatalog.Kokoro.Id, "en", "af_heart", null));
    }

    /// <summary>
    /// Without llama.cpp nothing runs: the page says so and offers the settings.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Generate_WithoutTheEngine_SendsToTheSettings()
    {
        _llamaCpp.Locate().Returns((string?)null);
        var page = await ReadyPage();
        page.Text = "Hello.";

        await page.GenerateCommand.ExecuteAsync(null);

        page.ErrorMessage.Should().Be(TestTexts.English.Get("Generation.EngineMissing"));
        page.FixSection.Should().Be(SettingsSection.LlamaCpp);
        await _runner.DidNotReceiveWithAnyArgs().RunAsync(default!, default, default);

        page.FixInSettingsCommand.Execute(null);
        _opened.Should().Equal(SettingsSection.LlamaCpp);
    }

    /// <summary>
    /// The page says that llama.cpp is missing as soon as it is shown, before the user tries.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Activate_WithoutTheEngine_SaysSo()
    {
        _llamaCpp.Locate().Returns((string?)null);
        var page = await ReadyPage();

        page.Activate();
        page.IsEngineMissing.Should().BeTrue();

        _llamaCpp.Locate().Returns("llama-tts");
        page.Activate();
        page.IsEngineMissing.Should().BeFalse();
    }

    /// <summary>
    /// The sample remembered from the last generation is chosen again.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task LoadSamples_SelectsTheRememberedSample()
    {
        _preferences.Load().Returns(new GenerationPreferences(null, null, null, 5));
        var page = await ReadyPage();

        await page.LoadSamplesAsync();

        page.Samples.Should().ContainSingle().Which.Title.Should().Be("Anna · calm · 0:18");
        page.SelectedSample!.Id.Should().Be(5);
        page.HasSample.Should().BeTrue();
    }

    /// <summary>
    /// The file a previous version remembered is brought into the library once, chosen, and forgotten as a path.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task LoadSamples_ImportsTheLegacyPath_Once()
    {
        var legacy = Path.GetTempFileName();
        try
        {
            _preferences.Load().Returns(new GenerationPreferences("kokoro-82m", "en", null, null, legacy));
            _library.ImportFileAsync(legacy, Arg.Any<CancellationToken>()).Returns(_anna);
            var page = await ReadyPage();

            await page.LoadSamplesAsync();
            await page.LoadSamplesAsync();

            await _library.Received(1).ImportFileAsync(legacy, Arg.Any<CancellationToken>());
            page.SelectedSample!.Id.Should().Be(5);
            _preferences.Received(1).Save(new GenerationPreferences("kokoro-82m", "en", null, 5));
        }
        finally
        {
            File.Delete(legacy);
        }
    }

    /// <summary>
    /// A remembered file that is gone is forgotten without a word.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task LoadSamples_ForgetsAMissingLegacyPath()
    {
        _preferences.Load().Returns(new GenerationPreferences(null, null, null, null, @"C:\gone\voice.wav"));
        var page = await ReadyPage();

        await page.LoadSamplesAsync();

        await _library.DidNotReceiveWithAnyArgs().ImportFileAsync(default!, default);
        _preferences.Received(1).Save(new GenerationPreferences(null, null, null, null));
        page.SelectedSample.Should().BeNull();
        page.HasError.Should().BeFalse();
    }

    /// <summary>
    /// The chosen sample goes to the model as a temporary file, given back after the generation.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Generate_UsesTheExportedSample_AndReleasesIt()
    {
        var transcript = new Transcript("/tmp/Hello.wav", "Qwen3-TTS 1.7B", "CPU", "en", DateTimeOffset.UnixEpoch, [], RecordKind.Generation);
        _runner.RunAsync(default!, default, default).ReturnsForAnyArgs(new GenerationResult("/tmp/Hello.wav", TimeSpan.FromSeconds(3), transcript));
        _keeper.KeepAsync(default!, default, default).ReturnsForAnyArgs(new KeptRecord(7, true, null));
        _library.ExportAsync(5, Arg.Any<CancellationToken>()).Returns("/tmp/sample.flac");
        _preferences.Load().Returns(new GenerationPreferences(VoiceModelCatalog.Qwen3Tts.Id, "en", null, 5));
        var page = await ReadyPage(ffmpeg: "/tools/ffmpeg");
        await page.LoadSamplesAsync();
        page.Text = "Hello.";

        await page.GenerateCommand.ExecuteAsync(null);

        page.HasError.Should().BeFalse();
        await _runner.Received(1).RunAsync(
            Arg.Is<GenerationRequest>(r => r.Voice.SamplePath == "/tmp/sample.flac"),
            Arg.Any<IProgress<GenerationProgress>?>(),
            Arg.Any<CancellationToken>());
        _library.Received(1).Release("/tmp/sample.flac");
    }

    /// <summary>
    /// A chosen sample that left the library meanwhile stops the generation with a word about it.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Generate_WhenTheSampleIsGone_ShowsTheProblem_AndDoesNotRun()
    {
        _library.ExportAsync(5, Arg.Any<CancellationToken>()).Returns((string?)null);
        _preferences.Load().Returns(new GenerationPreferences(VoiceModelCatalog.Qwen3Tts.Id, "en", null, 5));
        var page = await ReadyPage(ffmpeg: "/tools/ffmpeg");
        await page.LoadSamplesAsync();
        _library.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        page.Text = "Hello.";

        await page.GenerateCommand.ExecuteAsync(null);

        page.ErrorMessage.Should().Be(TestTexts.English.Get("Generation.SampleGone"));
        page.SelectedSample.Should().BeNull();
        await _runner.DidNotReceiveWithAnyArgs().RunAsync(default!, default, default);
    }

    /// <summary>
    /// A chosen sample deleted in the library is no longer chosen when the window closes, and a model that needs a
    /// sample asks for one again.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task OpenLibrary_ThenTheChosenSampleIsDeleted_LeavesNoSelection()
    {
        _preferences.Load().Returns(new GenerationPreferences(VoiceModelCatalog.Qwen3Tts.Id, "en", null, 5));
        var page = await ReadyPage();
        await page.LoadSamplesAsync();
        page.ShowSampleHint.Should().BeFalse();
        _dialogs.ShowVoiceLibraryAsync(Arg.Any<VoiceLibraryViewModel>())
            .Returns(_ =>
            {
                _library.ListAsync(Arg.Any<CancellationToken>()).Returns([]);

                return Task.CompletedTask;
            });

        await page.OpenLibraryCommand.ExecuteAsync(null);

        page.SelectedSample.Should().BeNull();
        page.ShowSampleHint.Should().BeTrue();
    }

    /// <summary>
    /// Creates the page with its models and devices found.
    /// </summary>
    /// <param name="ffmpeg">Where FFmpeg is found, or <see langword="null"/> when it is not.</param>
    /// <returns>The page.</returns>
    private async Task<GenerationViewModel> ReadyPage(string? ffmpeg = null)
    {
        var locator = Substitute.For<IFfmpegLocator>();
        locator.Locate().Returns(ffmpeg);
        var page = new GenerationViewModel(
            TestTexts.English,
            _store,
            _worker,
            _runner,
            _dialogs,
            _keeper,
            locator,
            _llamaCpp,
            _preferences,
            (_, _) => _player,
            _library,
            _preview,
            () => new VoiceLibraryViewModel(TestTexts.English, _library, _preview, _dialogs, locator, () => throw new InvalidOperationException("No recording in these tests.")),
            new ResourceMeterViewModel(TestTexts.English, new ResourceMeter(Substitute.For<IProcessSampler>(), Substitute.For<IVideoMemoryReader>(), TimeProvider.System)),
            _opened.Add);

        page.RefreshModels();
        await page.LoadDevicesAsync();

        return page;
    }
}
