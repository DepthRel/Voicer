using FluentAssertions;
using Voicer.Core.Capture;
using Voicer.Core.Synthesis;
using Voicer.UI.Services.Capture;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the recordings of the Transcription tab: the manifest follows the tracks, a recording left from before is
/// found again, a track cut short gets the length its file holds, and a source is known as a recording.
/// </summary>
public sealed class RecordingStoreTests : IDisposable
{
    /// <summary>
    /// The folder of the recordings of the test.
    /// </summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "voicer-recordings-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Removes the folder.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// A track opened, then closed, is one entry with its length; the recording is listed as left from before.
    /// </summary>
    [Fact]
    public void Tracks_AreKept_AndTheRecordingIsFoundAgain()
    {
        var store = new RecordingStore(_folder);
        var recording = store.Create(new DateTimeOffset(2026, 12, 14, 15, 30, 0, TimeSpan.Zero));
        var file = Path.Combine(recording, "track-01.wav");

        store.SaveTrack(recording, new CaptureTrack("mic:A", file, TimeSpan.Zero));
        store.SaveTrack(recording, new CaptureTrack("mic:A", file, TimeSpan.Zero, TimeSpan.FromSeconds(9)));

        store.Read(recording)!.Tracks.Should().ContainSingle().Which.Duration.Should().Be(TimeSpan.FromSeconds(9));
        new RecordingStore(_folder).Unfinished().Should().Equal(recording);
    }

    /// <summary>
    /// A track the failure left open gets the length its WAV file holds; a track without sound is left out.
    /// </summary>
    [Fact]
    public void Playable_ReadsTheLengthOfATrackCutShort()
    {
        var store = new RecordingStore(_folder);
        var recording = store.Create(DateTimeOffset.UnixEpoch);
        var cut = Path.Combine(recording, "track-01.wav");
        using (var stream = File.Create(cut))
        {
            var format = new WaveFormat(WaveFormat.PCM, 1, 48000, 16);
            WaveFile.WriteHeader(stream, format, 96000);
            stream.Write(new byte[96000]);
        }

        var manifest = new RecordingManifest(DateTimeOffset.UnixEpoch, [
            new CaptureTrack("mic:A", cut, TimeSpan.Zero),
            new CaptureTrack("app:x.exe", Path.Combine(recording, "missing.wav"), TimeSpan.Zero, TimeSpan.FromSeconds(3)),
        ]);

        RecordingStore.Playable(manifest).Should().ContainSingle().Which.Duration.Should().Be(TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// A file inside a recording belongs to it; one elsewhere does not.
    /// </summary>
    [Fact]
    public void FolderOf_KnowsTheRecordingOfAFile()
    {
        var store = new RecordingStore(_folder);
        var recording = store.Create(DateTimeOffset.UnixEpoch);

        store.FolderOf(Path.Combine(recording, "Recording.flac")).Should().Be(recording);
        store.FolderOf(Path.Combine(Path.GetTempPath(), "talk.mp3")).Should().BeNull();
        store.FolderOf(null).Should().BeNull();
    }
}
