using System.ComponentModel;
using System.Diagnostics;

namespace Voicer.Core.Diagnostics;

/// <summary>
/// <see cref="IProcessTracker"/> and <see cref="IProcessSampler"/> over a list of processes: a launcher adds the process
/// it started, the meter reads what the processes take.
/// </summary>
public sealed class ProcessTracker : IProcessTracker, IProcessSampler
{
    /// <summary>
    /// Guards the list, which launchers and the meter use from different threads.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// The followed processes.
    /// </summary>
    private readonly List<Process> _processes = [];

    /// <inheritdoc />
    public IDisposable Track(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);

        lock (_gate)
        {
            _processes.Add(process);
        }

        return new Tracking(this, process);
    }

    /// <inheritdoc />
    public IReadOnlyList<ProcessSample> Sample()
    {
        Process[] processes;
        lock (_gate)
        {
            processes = [.. _processes];
        }

        var samples = new List<ProcessSample>(processes.Length);
        foreach (var process in processes)
        {
            if (Read(process) is { } sample)
            {
                samples.Add(sample);
            }
        }

        return samples;
    }

    /// <summary>
    /// Reads one process.
    /// </summary>
    /// <param name="process">The process.</param>
    /// <returns>Its reading, or <see langword="null"/> when it ended or cannot be read.</returns>
    private static ProcessSample? Read(Process process)
    {
        try
        {
            process.Refresh();
            if (process.HasExited)
            {
                return null;
            }

            return new ProcessSample(process.Id, process.WorkingSet64, process.TotalProcessorTime);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // It ended between the check and the reading, or was disposed by its launcher.
            return null;
        }
    }

    /// <summary>
    /// Stops following a process.
    /// </summary>
    /// <param name="process">The process.</param>
    private void Forget(Process process)
    {
        lock (_gate)
        {
            _processes.Remove(process);
        }
    }

    /// <summary>
    /// The handle that stops following a process once.
    /// </summary>
    /// <param name="owner">The tracker.</param>
    /// <param name="process">The process.</param>
    private sealed class Tracking(ProcessTracker owner, Process process) : IDisposable
    {
        /// <summary>
        /// Whether the process is forgotten already.
        /// </summary>
        private int _disposed;

        /// <inheritdoc />
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                owner.Forget(process);
            }
        }
    }
}
