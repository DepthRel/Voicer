using FluentAssertions;
using NSubstitute;
using Voicer.Core.Models;
using Voicer.Downloads.Enums;
using Voicer.Downloads.Models;

namespace Voicer.Downloads.Tests;

/// <summary>
/// Tests of the download of a speech model with the detector of speech.
/// </summary>
public sealed class ModelInstallerTests : IDisposable
{
    /// <summary>
    /// A temporary models folder.
    /// </summary>
    private readonly string _root = Path.Combine(Path.GetTempPath(), "voicer-install-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// The downloader of the files: it writes a file of the pinned size, as a real download does.
    /// </summary>
    private readonly IFileDownloader _downloader = Substitute.For<IFileDownloader>();

    /// <summary>
    /// The requests the downloader received.
    /// </summary>
    private readonly List<DownloadRequest> _requests = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelInstallerTests"/> class.
    /// </summary>
    public ModelInstallerTests()
    {
        _downloader.DownloadAsync(default!, default, default).ReturnsForAnyArgs(call =>
        {
            var request = call.Arg<DownloadRequest>();
            _requests.Add(request);
            Directory.CreateDirectory(Path.GetDirectoryName(request.Destination)!);
            using (var file = File.Create(request.Destination))
            {
                file.SetLength(request.SizeBytes);
            }

            call.Arg<IProgress<DownloadProgress>?>()?.Report(new DownloadProgress(DownloadStage.Downloading, request.SizeBytes, request.SizeBytes, 0));

            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// The first model brings the detector with its pin into its own folder; the next model does not download it again.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Install_BringsTheDetectorOnce()
    {
        var small = SpeechModelCatalog.All.Last();
        var store = new ModelStore(_root);
        var installer = new ModelInstaller(_downloader, store);
        var detector = SpeechDetectorModel.SileroVad;

        await installer.InstallAsync(small, null, CancellationToken.None);
        await installer.InstallAsync(small, null, CancellationToken.None);

        _requests.Should().HaveCount(3);
        _requests[1].Should().Be(new DownloadRequest(detector.DownloadUri, Path.Combine(_root, "silero-vad", "ggml-silero-v6.2.0.bin"), detector.SizeBytes, detector.Sha256));
        store.IsDetectorInstalled(detector).Should().BeTrue();
    }

    /// <summary>
    /// The detector is pinned: HTTPS from a fixed revision, an exact size and a SHA-256.
    /// </summary>
    [Fact]
    public void Detector_IsPinned()
    {
        var detector = SpeechDetectorModel.SileroVad;

        detector.DownloadUri.Scheme.Should().Be("https");
        detector.DownloadUri.AbsolutePath.Should().Contain("/resolve/9ffd54a1e1ee413ddf265af9913beaf518d1639b/");
        detector.SizeBytes.Should().BePositive();
        detector.Sha256.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    /// <summary>
    /// The models of the speakers are both brought into their folder once, and later calls download nothing.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task InstallSpeakerModels_BringsBothOnce()
    {
        var store = new ModelStore(_root);
        var installer = new ModelInstaller(_downloader, store);
        var segmentation = SpeechDetectorModel.SpeakerSegmentation;
        var embedding = SpeechDetectorModel.SpeakerEmbedding;

        await installer.InstallSpeakerModelsAsync(null, CancellationToken.None);
        await installer.InstallSpeakerModelsAsync(null, CancellationToken.None);

        _requests.Should().Equal(
            new DownloadRequest(segmentation.DownloadUri, Path.Combine(_root, "speakers", "pyannote-segmentation-3.0.onnx"), segmentation.SizeBytes, segmentation.Sha256),
            new DownloadRequest(embedding.DownloadUri, Path.Combine(_root, "speakers", "3dspeaker-eres2net-voxceleb-16k.onnx"), embedding.SizeBytes, embedding.Sha256));
        store.IsDetectorInstalled(segmentation).Should().BeTrue();
        store.IsDetectorInstalled(embedding).Should().BeTrue();
    }

    /// <summary>
    /// The two models of the speakers report their progress as one download: the second goes on from where the first ended.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task InstallSpeakerModels_ReportsOneProgress()
    {
        var installer = new ModelInstaller(_downloader, new ModelStore(_root));
        var segmentation = SpeechDetectorModel.SpeakerSegmentation.SizeBytes;
        var total = segmentation + SpeechDetectorModel.SpeakerEmbedding.SizeBytes;
        var reports = new List<DownloadProgress>();

        await installer.InstallSpeakerModelsAsync(new SyncProgress(reports.Add), CancellationToken.None);

        reports.Select(r => (r.DoneBytes, r.TotalBytes)).Should().Equal((segmentation, total), (total, total));
    }

    /// <summary>
    /// The models of the speakers are pinned: HTTPS, an exact size and a SHA-256; the segmentation from a fixed revision.
    /// </summary>
    [Fact]
    public void SpeakerModels_ArePinned()
    {
        foreach (var model in new[] { SpeechDetectorModel.SpeakerSegmentation, SpeechDetectorModel.SpeakerEmbedding })
        {
            model.DownloadUri.Scheme.Should().Be("https");
            model.SizeBytes.Should().BePositive();
            model.Sha256.Should().MatchRegex("^[0-9a-f]{64}$");
        }

        SpeechDetectorModel.SpeakerSegmentation.DownloadUri.AbsolutePath.Should().Contain("/resolve/9403a6902bb58e3d5ae8c7e77c3422de279db2e0/");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>
    /// A progress that reports on the calling thread, so the test sees every report at once.
    /// </summary>
    /// <param name="report">Receives the reports.</param>
    private sealed class SyncProgress(Action<DownloadProgress> report) : IProgress<DownloadProgress>
    {
        /// <inheritdoc />
        public void Report(DownloadProgress value)
        {
            report(value);
        }
    }
}
