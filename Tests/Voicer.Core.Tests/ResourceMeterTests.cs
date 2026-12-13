using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Voicer.Core.Diagnostics;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of how what a work takes from the computer is measured.
/// </summary>
public sealed class ResourceMeterTests
{
    /// <summary>
    /// The clock of the readings.
    /// </summary>
    private readonly FakeTimeProvider _time = new();

    /// <summary>
    /// The processes of the work, as the test sets them.
    /// </summary>
    private readonly IProcessSampler _sampler = Substitute.For<IProcessSampler>();

    /// <summary>
    /// The memory of the video cards, as the test sets it.
    /// </summary>
    private readonly IVideoMemoryReader _video = Substitute.For<IVideoMemoryReader>();

    /// <summary>
    /// Without a running process there is nothing to show, and nothing was taken.
    /// </summary>
    [Fact]
    public void Measure_WithoutProcesses_IsNothing()
    {
        _sampler.Sample().Returns([]);
        var meter = Meter();

        meter.Measure().Should().BeNull();
        meter.Summary.Should().BeNull();
    }

    /// <summary>
    /// The share of the processor comes from the second reading: processor time over the time passed and all cores.
    /// </summary>
    [Fact]
    public void Measure_SharesTheProcessorOverAllCores()
    {
        _video.Read(Arg.Any<int>()).Returns((long?)null);
        _sampler.Sample().Returns(
            [new ProcessSample(10, 1000, TimeSpan.FromSeconds(1))],
            [new ProcessSample(10, 3000, TimeSpan.FromSeconds(3))]);
        var meter = Meter();

        var first = meter.Measure();
        _time.Advance(TimeSpan.FromSeconds(1));
        var second = meter.Measure();

        first.Should().Be(new ResourceUsage(null, 1000, null));
        second.Should().Be(new ResourceUsage(50, 3000, null));
        meter.Summary.Should().Be(new ResourceSummary(50, 3000, null));
    }

    /// <summary>
    /// The processes of one work add up, a new process adds its share from its second reading, and the memory of the video
    /// cards is the sum of what is known.
    /// </summary>
    [Fact]
    public void Measure_AddsProcessesUp()
    {
        _video.Read(10).Returns(500L);
        _video.Read(11).Returns((long?)null);
        _sampler.Sample().Returns(
            [new ProcessSample(10, 100, TimeSpan.Zero)],
            [new ProcessSample(10, 100, TimeSpan.FromSeconds(1)), new ProcessSample(11, 200, TimeSpan.FromSeconds(5))]);
        var meter = Meter();

        meter.Measure();
        _time.Advance(TimeSpan.FromSeconds(1));
        var usage = meter.Measure();

        usage.Should().Be(new ResourceUsage(25, 300, 500));
    }

    /// <summary>
    /// The summary keeps the most memory held at once and the mean share of the processor; a reset forgets it.
    /// </summary>
    [Fact]
    public void Summary_KeepsPeaksUntilReset()
    {
        _video.Read(1).Returns(800L, 300L, 100L);
        _sampler.Sample().Returns(
            [new ProcessSample(1, 900, TimeSpan.Zero)],
            [new ProcessSample(1, 400, TimeSpan.FromSeconds(4))],
            [new ProcessSample(1, 200, TimeSpan.FromSeconds(4))]);
        var meter = Meter();

        meter.Measure();
        _time.Advance(TimeSpan.FromSeconds(1));
        meter.Measure();
        _time.Advance(TimeSpan.FromSeconds(1));
        meter.Measure();

        meter.Summary.Should().Be(new ResourceSummary(50, 900, 800));
        meter.Reset();
        meter.Summary.Should().BeNull();
    }

    /// <summary>
    /// The followed processes are read while they are followed: the current process is read, and forgotten once its
    /// handle is disposed.
    /// </summary>
    [Fact]
    public void ProcessTracker_ReadsWhileTracking()
    {
        var tracker = new ProcessTracker();
        using var process = System.Diagnostics.Process.GetCurrentProcess();

        var tracking = tracker.Track(process);
        var samples = tracker.Sample();
        tracking.Dispose();

        samples.Should().ContainSingle().Which.ProcessId.Should().Be(Environment.ProcessId);
        samples[0].MemoryBytes.Should().BePositive();
        tracker.Sample().Should().BeEmpty();
    }

    /// <summary>
    /// Creates the meter of a processor of four cores.
    /// </summary>
    /// <returns>The meter.</returns>
    private ResourceMeter Meter()
    {
        return new ResourceMeter(_sampler, _video, _time, cores: 4);
    }
}
