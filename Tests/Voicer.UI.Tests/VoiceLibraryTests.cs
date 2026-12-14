using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Voicer.Core.Enums;
using Voicer.Core.Synthesis;
using Voicer.Media;
using Voicer.UI.Services.History;
using Voicer.UI.Services.Voices;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the voice library service: a file is encoded and kept under its cleaned name, nothing is kept or left behind
/// when it fails, and a name or a description that does not change touches nothing.
/// </summary>
public sealed class VoiceLibraryTests : IDisposable
{
    /// <summary>
    /// The moment of the fake clock.
    /// </summary>
    private static readonly DateTimeOffset _now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A sample the library keeps.
    /// </summary>
    private static readonly VoiceSample _anna = new(5, "Anna", "calm", VoiceSampleOrigin.File, TimeSpan.FromSeconds(18), _now);

    /// <summary>
    /// The temporary folder of the test.
    /// </summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "voicer-library-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// The store of the samples.
    /// </summary>
    private readonly IVoiceSampleStore _store = Substitute.For<IVoiceSampleStore>();

    /// <summary>
    /// The encoder of the samples; by default it writes a few bytes and reports eighteen seconds.
    /// </summary>
    private readonly IVoiceSampleEncoder _encoder = Substitute.For<IVoiceSampleEncoder>();

    /// <summary>
    /// The service under test.
    /// </summary>
    private readonly VoiceLibrary _library;

    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceLibraryTests"/> class.
    /// </summary>
    public VoiceLibraryTests()
    {
        _encoder.EncodeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                File.WriteAllBytes(call.ArgAt<string>(1), [1, 2, 3]);

                return TimeSpan.FromSeconds(18);
            });
        _store.AddAsync(Arg.Any<NewVoiceSample>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var sample = call.Arg<NewVoiceSample>();

                return new VoiceSample(1, sample.Name, sample.Description, sample.Origin, sample.Duration, sample.CreatedAt);
            });
        _library = new VoiceLibrary(_store, _encoder, new TemporaryAudioFolder(_folder), new FakeTimeProvider(_now));
    }

    /// <summary>
    /// Removes the temporary folder.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// A file is encoded and kept under its cleaned name, as a file, with its length and the time of the clock, and its
    /// temporary sample is gone afterwards.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Import_EncodesStoresAndCleansUp()
    {
        var sample = await _library.ImportFileAsync(Path.Combine("x", "Anna   calm.mp3"),CancellationToken.None);

        sample.Name.Should().Be("Anna calm");
        await _store.Received(1).AddAsync(
            Arg.Is<NewVoiceSample>(s => s.Name == "Anna calm" && s.Description == string.Empty && s.Origin == VoiceSampleOrigin.File &&
                s.Duration == TimeSpan.FromSeconds(18) && s.CreatedAt == _now),
            Arg.Any<CancellationToken>());
        Directory.EnumerateFiles(_folder).Should().BeEmpty();
    }

    /// <summary>
    /// A recording is kept under the name and description typed, cleaned, with its origin.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Import_KeepsTheTypedNameAndOrigin()
    {
        await _library.ImportAsync(@"C:\x\track-01.wav", "  My voice ", "calm\n", VoiceSampleOrigin.Microphone, CancellationToken.None);

        await _store.Received(1).AddAsync(
            Arg.Is<NewVoiceSample>(s => s.Name == "My voice" && s.Description == "calm" && s.Origin == VoiceSampleOrigin.Microphone),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// A file Voicer cannot read is refused before anything is encoded or kept.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Import_OfAnUnsupportedFile_Throws_AndStoresNothing()
    {
        var import = () => _library.ImportFileAsync(@"C:\x\notes.txt", CancellationToken.None);

        await import.Should().ThrowAsync<InvalidDataException>();
        await _encoder.DidNotReceiveWithAnyArgs().EncodeAsync(default!, default!, default);
        await _store.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    /// <summary>
    /// A file without sound fails the encoding: the failure passes on, nothing is kept and no file stays.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Import_WhenTheEncoderFails_StoresNothing_AndLeavesNoFile()
    {
        _encoder.EncodeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                File.WriteAllBytes(call.ArgAt<string>(1), [1]);

                return Task.FromException<TimeSpan>(new InvalidDataException("no sound"));
            });

        var import = () => _library.ImportFileAsync(@"C:\x\silent.mp4", CancellationToken.None);

        await import.Should().ThrowAsync<InvalidDataException>();
        await _store.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        Directory.EnumerateFiles(_folder).Should().BeEmpty();
    }

    /// <summary>
    /// A name of nothing is refused without touching the library.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Update_WithAnEmptyName_ChangesNothing()
    {
        var updated = await _library.UpdateAsync(_anna, "  \n ", "expressive", CancellationToken.None);

        updated.Should().BeNull();
        await _store.DidNotReceiveWithAnyArgs().UpdateAsync(default, default!, default!, default);
    }

    /// <summary>
    /// A name and a description that clean to what is kept touch nothing; a changed one is kept cleaned.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Update_Unchanged_DoesNotTouchTheStore()
    {
        _store.UpdateAsync(5, "Anna", "expressive", Arg.Any<CancellationToken>()).Returns(true);

        var same = await _library.UpdateAsync(_anna, " Anna ", "calm\n", CancellationToken.None);
        await _store.DidNotReceiveWithAnyArgs().UpdateAsync(default, default!, default!, default);
        var changed = await _library.UpdateAsync(_anna, "Anna", " expressive ", CancellationToken.None);

        same.Should().Be(_anna);
        changed.Should().Be(_anna with { Description = "expressive" });
    }

    /// <summary>
    /// A sample that is gone gives no file, and none stays in the temporary folder.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Export_OfAGoneSample_IsNull_AndLeavesNoFile()
    {
        _store.ExportAsync(9, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var file = await _library.ExportAsync(9, CancellationToken.None);

        file.Should().BeNull();
        (Directory.Exists(_folder) ? Directory.EnumerateFiles(_folder) : []).Should().BeEmpty();
    }

    /// <summary>
    /// A kept sample is written to a FLAC file of the temporary folder, which is removed when released.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Export_GivesAFlacFile_ThatReleaseRemoves()
    {
        _store.ExportAsync(5, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                File.WriteAllBytes(call.ArgAt<string>(1), [7]);

                return true;
            });

        var file = await _library.ExportAsync(5, CancellationToken.None);
        File.Exists(file).Should().BeTrue();
        _library.Release(file!);

        Path.GetExtension(file).Should().Be(".flac");
        Path.GetDirectoryName(file).Should().Be(_folder);
        File.Exists(file).Should().BeFalse();
    }
}
