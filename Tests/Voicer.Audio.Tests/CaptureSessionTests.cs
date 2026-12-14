using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Voicer.Audio.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Protocol;
using Voicer.Core.Synthesis;

namespace Voicer.Audio.Tests;

/// <summary>
/// Tests of a capture session: a track per open source from the moment it joins, nothing written in a pause, a lost
/// source reported and its track closed, levels as peaks since the last report, and tracks valid while they grow.
/// </summary>
public sealed class CaptureSessionTests : IDisposable
{
    /// <summary>
    /// The folder of the tracks.
    /// </summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "voicer-capture-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// The sources.
    /// </summary>
    private readonly FakeCaptureBackend _backend = new();

    /// <summary>
    /// The clock.
    /// </summary>
    private readonly FakeTimeProvider _clock = new();

    /// <summary>
    /// The events the session reported.
    /// </summary>
    private readonly List<CaptureEvent> _events = [];

    /// <summary>
    /// The session under test.
    /// </summary>
    private readonly CaptureSession _session;

    /// <summary>
    /// Initializes a new instance of the <see cref="CaptureSessionTests"/> class.
    /// </summary>
    public CaptureSessionTests()
    {
        _session = new CaptureSession(_backend, _clock, _events.Add);
    }

    /// <summary>
    /// Closes the session and removes the folder.
    /// </summary>
    public void Dispose()
    {
        _session.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// The sources are listed as the backend gives them.
    /// </summary>
    [Fact]
    public void ListSources_ReportsThem()
    {
        _session.ListSources();

        _events.Single().Should().Match<CaptureEvent>(e => e.Kind == CaptureEventKind.Sources && e.Sources!.Count == 2);
    }

    /// <summary>
    /// Every open source gets a track from the start; one opened later starts at its moment; each track holds what its
    /// source gave while recording.
    /// </summary>
    [Fact]
    public void Start_WritesATrackPerOpenSource_FromItsMoment()
    {
        _session.Open("mic:A");
        _session.Start(_folder);
        _backend.Streams["mic:A"].Give(1, 2, 3);
        _session.Pump();

        _clock.Advance(TimeSpan.FromSeconds(2));
        _session.Open("mic:B");
        _backend.Streams["mic:B"].Give(7);
        _session.Pump();
        _session.Stop();

        var opened = Tracks(CaptureEventKind.TrackOpened);
        opened.Select(t => (t.SourceId, t.Start)).Should().Equal(("mic:A", TimeSpan.Zero), ("mic:B", TimeSpan.FromSeconds(2)));
        Samples(opened[0].FilePath).Take(3).Should().Equal(1, 2, 3);
        Samples(opened[1].FilePath).Should().Equal(7);
        Tracks(CaptureEventKind.TrackClosed).Should().HaveCount(2);
        _events[^1].Should().Match<CaptureEvent>(e => e.Kind == CaptureEventKind.Stopped && e.Elapsed == TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// What a source gives in a pause is not written, and the time of the recording stands still.
    /// </summary>
    [Fact]
    public void Pause_DropsTheSamples()
    {
        _session.Open("mic:A");
        _session.Start(_folder);
        _backend.Streams["mic:A"].Give(1);
        _session.Pump();
        _session.Pause();
        _backend.Streams["mic:A"].Give(2, 2, 2);
        _session.Pump();
        _clock.Advance(TimeSpan.FromSeconds(5));
        _session.Resume();
        _backend.Streams["mic:A"].Give(3);
        _session.Pump();
        _session.Stop();

        Samples(Tracks(CaptureEventKind.TrackOpened)[0].FilePath).Should().Equal(1, 3);
        _events[^1].Elapsed.Should().Be(TimeSpan.Zero);
    }

    /// <summary>
    /// A closed source ends its track; the recording goes on.
    /// </summary>
    [Fact]
    public void Close_EndsTheTrackOfTheSource()
    {
        _session.Open("mic:A");
        _session.Open("mic:B");
        _session.Start(_folder);
        _session.Close("mic:B");

        _backend.Streams["mic:B"].IsDisposed.Should().BeTrue();
        Tracks(CaptureEventKind.TrackClosed).Single().SourceId.Should().Be("mic:B");
        _events.Should().NotContain(e => e.Kind == CaptureEventKind.Stopped);
    }

    /// <summary>
    /// A source that fails is reported lost, its track is closed, and the others go on.
    /// </summary>
    [Fact]
    public void FailingSource_IsLost_AndItsTrackClosed()
    {
        _session.Open("mic:A");
        _session.Open("mic:B");
        _session.Start(_folder);
        _backend.Streams["mic:A"].Fails = true;
        _backend.Streams["mic:B"].Give(5);

        _session.Pump();

        _events.Should().Contain(e => e.Kind == CaptureEventKind.SourceLost && e.SourceId == "mic:A");
        Tracks(CaptureEventKind.TrackClosed).Single().SourceId.Should().Be("mic:A");
        _session.ReportLevels();
        _events[^1].Levels!.Select(l => l.SourceId).Should().Equal("mic:B");
    }

    /// <summary>
    /// A level is the loudest sample since the last report, from 0 to 1, with the time of the recording.
    /// </summary>
    [Fact]
    public void ReportLevels_GivesThePeakSinceTheLastReport()
    {
        _session.Open("mic:A");
        _backend.Streams["mic:A"].Give(100, -16384, 200);
        _session.Pump();

        _session.ReportLevels();
        _session.ReportLevels();

        _events[^2].Levels!.Single().Peak.Should().BeApproximately(0.5, 0.0001);
        _events[^2].Elapsed.Should().BeNull("nothing is recorded");
        _events[^1].Levels!.Single().Peak.Should().Be(0);
    }

    /// <summary>
    /// Commands that do not fit are refused with their reason.
    /// </summary>
    [Fact]
    public void WrongCommands_AreRefused()
    {
        _session.Open("mic:Z");
        _session.Stop();
        _session.Start(null);
        _session.Start(_folder);
        _session.Start(_folder);

        _events.Where(e => e.Kind == CaptureEventKind.Error).Select(e => e.Error).Should().Equal(
            CaptureErrorCode.SourceNotFound,
            CaptureErrorCode.NotRecording,
            CaptureErrorCode.BadCommand,
            CaptureErrorCode.AlreadyRecording);
    }

    /// <summary>
    /// A source that gives nothing for a while (an application that is silent) gets silence in its track, so the track
    /// keeps to the time of the recording.
    /// </summary>
    [Fact]
    public void SilentSource_IsPaddedToTheTimeOfTheRecording()
    {
        _session.Open("mic:A");
        _session.Start(_folder);

        _clock.Advance(TimeSpan.FromSeconds(1));
        _session.Pump();
        _session.Stop();

        var closed = Tracks(CaptureEventKind.TrackClosed).Single();
        closed.Duration.Should().BeGreaterThan(TimeSpan.FromSeconds(0.9)).And.BeLessThanOrEqualTo(TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// The sources of every backend are listed together, and each opens through its own backend.
    /// </summary>
    [Fact]
    public void CompositeBackend_ListsAndOpensFromEveryBackend()
    {
        var other = new FakeCaptureBackend();
        other.Sources.Clear();
        other.Sources.Add(new Core.Capture.CaptureSource("app:teams.exe", CaptureSourceKind.Application, "Teams"));
        var both = new CompositeCaptureBackend([_backend, other]);

        both.List().Select(s => s.Id).Should().Equal("mic:A", "mic:B", "app:teams.exe");
        both.Open("app:teams.exe").Should().BeSameAs(other.Streams["app:teams.exe"]);
        both.Open("app:none").Should().BeNull();
    }

    /// <summary>
    /// A command read from the application does what it names; a line that was not a command is refused.
    /// </summary>
    [Fact]
    public void Execute_DoesWhatTheCommandNames()
    {
        _session.Execute(new CaptureCommand(CaptureCommandKind.Open) { SourceId = "mic:A" });
        _session.Execute(new CaptureCommand(CaptureCommandKind.Start) { Folder = _folder });
        _session.Execute(new CaptureCommand(CaptureCommandKind.Pause));
        _session.Execute(new CaptureCommand(CaptureCommandKind.Resume));
        _session.Execute(new CaptureCommand(CaptureCommandKind.Stop));
        _session.Execute(new CaptureCommand(CaptureCommandKind.Close) { SourceId = "mic:A" });
        _session.Execute(new CaptureCommand(CaptureCommandKind.Sources));
        _session.Execute(null);

        _events.Select(e => e.Kind).Should().Equal(
            CaptureEventKind.TrackOpened,
            CaptureEventKind.TrackClosed,
            CaptureEventKind.Stopped,
            CaptureEventKind.Sources,
            CaptureEventKind.Error);
        _backend.Streams["mic:A"].IsDisposed.Should().BeTrue();
        _events[^1].Error.Should().Be(CaptureErrorCode.BadCommand);
    }

    /// <summary>
    /// A track is a valid WAV file while it is still written, so a failure of the process leaves it readable.
    /// </summary>
    [Fact]
    public void Track_IsValidWhileItGrows()
    {
        _session.Open("mic:A");
        _session.Start(_folder);
        _backend.Streams["mic:A"].Give(4, 5);
        _session.Pump();

        var file = Tracks(CaptureEventKind.TrackOpened)[0].FilePath;
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var layout = WaveFile.ReadLayout(stream, file);

        layout.Format.Should().Be(new WaveFormat(WaveFormat.PCM, 1, 48000, 16));
        layout.DataLength.Should().Be(4);
    }

    /// <summary>
    /// Gets the tracks of the events of a kind.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The tracks.</returns>
    private List<Core.Capture.CaptureTrack> Tracks(CaptureEventKind kind)
    {
        return [.. _events.Where(e => e.Kind == kind).Select(e => e.Track!)];
    }

    /// <summary>
    /// Reads the samples of a closed track.
    /// </summary>
    /// <param name="file">The WAV file.</param>
    /// <returns>The samples.</returns>
    private static short[] Samples(string file)
    {
        var bytes = File.ReadAllBytes(file)[WaveFile.HEADER_SIZE..];

        return [.. Enumerable.Range(0, bytes.Length / 2).Select(i => BitConverter.ToInt16(bytes, i * 2))];
    }
}
