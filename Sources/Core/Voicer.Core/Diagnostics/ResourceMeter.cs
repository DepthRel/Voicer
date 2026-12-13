namespace Voicer.Core.Diagnostics;

/// <summary>
/// Measures what a kind of work takes from the computer: the share of the processor, the memory and the memory of the
/// video cards of all of its processes together, and what it took from its start. The figures are approximate: the
/// share of the processor is measured between two readings, and the memory of the video cards only where the system
/// tells it.
/// </summary>
public sealed class ResourceMeter
{
    /// <summary>
    /// Reads the followed processes.
    /// </summary>
    private readonly IProcessSampler _sampler;

    /// <summary>
    /// Reads the memory of the video cards of a process.
    /// </summary>
    private readonly IVideoMemoryReader _videoMemory;

    /// <summary>
    /// The clock of the readings.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// How many cores the processor has: the share of the processor is of all of them.
    /// </summary>
    private readonly int _cores;

    /// <summary>
    /// Guards the state, which a reading on a worker thread and a reset on the window share.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// The last reading of every process: when, and how much processor time it had used.
    /// </summary>
    private Dictionary<int, (DateTimeOffset At, TimeSpan Used)> _last = [];

    /// <summary>
    /// The sum of the measured shares of the processor since the reset.
    /// </summary>
    private double _processorTotal;

    /// <summary>
    /// How many shares of the processor were measured since the reset.
    /// </summary>
    private int _processorCount;

    /// <summary>
    /// The most memory held at once since the reset.
    /// </summary>
    private long _peakMemory;

    /// <summary>
    /// The most memory of the video cards held at once since the reset, or <see langword="null"/>.
    /// </summary>
    private long? _peakVideoMemory;

    /// <summary>
    /// Whether anything was measured since the reset.
    /// </summary>
    private bool _measured;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceMeter"/> class.
    /// </summary>
    /// <param name="sampler">Reads the followed processes.</param>
    /// <param name="videoMemory">Reads the memory of the video cards of a process.</param>
    /// <param name="time">The clock of the readings.</param>
    /// <param name="cores">How many cores the processor has; the cores of this computer when not given.</param>
    public ResourceMeter(IProcessSampler sampler, IVideoMemoryReader videoMemory, TimeProvider time, int? cores = null)
    {
        _sampler = sampler ?? throw new ArgumentNullException(nameof(sampler));
        _videoMemory = videoMemory ?? throw new ArgumentNullException(nameof(videoMemory));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _cores = Math.Max(1, cores ?? Environment.ProcessorCount);
    }

    /// <summary>
    /// Gets what the work took since the reset, or <see langword="null"/> when nothing was measured.
    /// </summary>
    public ResourceSummary? Summary
    {
        get
        {
            lock (_gate)
            {
                if (!_measured)
                {
                    return null;
                }

                double? average = _processorCount > 0 ? _processorTotal / _processorCount : null;

                return new ResourceSummary(average, _peakMemory, _peakVideoMemory);
            }
        }
    }

    /// <summary>
    /// Forgets what was measured: a new work starts.
    /// </summary>
    public void Reset()
    {
        lock (_gate)
        {
            _last = [];
            _processorTotal = 0;
            _processorCount = 0;
            _peakMemory = 0;
            _peakVideoMemory = null;
            _measured = false;
        }
    }

    /// <summary>
    /// Reads the processes of the work once.
    /// </summary>
    /// <returns>What the work takes now, or <see langword="null"/> when none of its processes runs.</returns>
    public ResourceUsage? Measure()
    {
        var samples = _sampler.Sample();
        if (samples.Count == 0)
        {
            return null;
        }

        var now = _time.GetUtcNow();
        long? video = null;
        foreach (var sample in samples)
        {
            if (_videoMemory.Read(sample.ProcessId) is { } bytes)
            {
                video = (video ?? 0) + bytes;
            }
        }

        lock (_gate)
        {
            var percent = ProcessorShare(samples, now);
            var memory = samples.Sum(s => s.MemoryBytes);

            _measured = true;
            _peakMemory = Math.Max(_peakMemory, memory);
            if (video is { } videoBytes)
            {
                _peakVideoMemory = Math.Max(_peakVideoMemory ?? 0, videoBytes);
            }

            if (percent is { } share)
            {
                _processorTotal += share;
                _processorCount++;
            }

            return new ResourceUsage(percent, memory, video);
        }
    }

    /// <summary>
    /// Measures the share of the processor the processes took since their last readings, and keeps these readings for
    /// the next time. A process read for the first time adds nothing yet.
    /// </summary>
    /// <param name="samples">The readings of the running processes.</param>
    /// <param name="now">When they were read.</param>
    /// <returns>The share, from 0 to 100, or <see langword="null"/> when no process was read before.</returns>
    private double? ProcessorShare(IReadOnlyList<ProcessSample> samples, DateTimeOffset now)
    {
        double? percent = null;
        var next = new Dictionary<int, (DateTimeOffset At, TimeSpan Used)>(samples.Count);
        foreach (var sample in samples)
        {
            if (_last.TryGetValue(sample.ProcessId, out var last) && now > last.At)
            {
                var used = (sample.ProcessorTime - last.Used).TotalSeconds;
                var share = used / ((now - last.At).TotalSeconds * _cores) * 100;
                percent = (percent ?? 0) + Math.Max(0, share);
            }

            next[sample.ProcessId] = (now, sample.ProcessorTime);
        }

        _last = next;

        return percent is { } total ? Math.Min(total, 100) : null;
    }
}
