using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Voicer.Core.Capture;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of the time of a recording: it runs while recording, stands still in a pause, and stops with the recording.
/// </summary>
public sealed class RecordingTimelineTests
{
    /// <summary>
    /// The time of a recording leaves out its pauses and freezes when it stops.
    /// </summary>
    [Fact]
    public void Elapsed_LeavesOutThePauses()
    {
        var clock = new FakeTimeProvider();
        var timeline = new RecordingTimeline(clock);

        timeline.Elapsed.Should().Be(TimeSpan.Zero);
        timeline.Start();
        clock.Advance(TimeSpan.FromSeconds(10));
        timeline.Pause();
        clock.Advance(TimeSpan.FromSeconds(5));

        timeline.IsPaused.Should().BeTrue();
        timeline.Elapsed.Should().Be(TimeSpan.FromSeconds(10));

        timeline.Resume();
        clock.Advance(TimeSpan.FromSeconds(3));
        timeline.Elapsed.Should().Be(TimeSpan.FromSeconds(13));

        timeline.Stop();
        clock.Advance(TimeSpan.FromSeconds(7));

        timeline.IsRecording.Should().BeFalse();
        timeline.Elapsed.Should().Be(TimeSpan.FromSeconds(13));
    }

    /// <summary>
    /// A new start begins from nothing.
    /// </summary>
    [Fact]
    public void Start_BeginsAnew()
    {
        var clock = new FakeTimeProvider();
        var timeline = new RecordingTimeline(clock);
        timeline.Start();
        clock.Advance(TimeSpan.FromSeconds(4));
        timeline.Stop();

        timeline.Start();
        clock.Advance(TimeSpan.FromSeconds(1));

        timeline.Elapsed.Should().Be(TimeSpan.FromSeconds(1));
    }
}
