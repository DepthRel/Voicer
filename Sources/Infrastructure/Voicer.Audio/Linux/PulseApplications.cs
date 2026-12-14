using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text.Json;
using Voicer.Audio.Capture;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Playback;

namespace Voicer.Audio.Linux;

/// <summary>
/// <see cref="ICaptureBackend"/> of the applications of Linux with PulseAudio or PipeWire (through
/// <c>pipewire-pulse</c>): <c>pactl</c> lists the streams applications play, and <c>parec</c> records the stream of a
/// chosen application alone, both started without a shell. A stream that ends (a call that hangs up) is followed by the
/// next stream of the same application.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class PulseApplications : ICaptureBackend
{
    /// <summary>
    /// The prefix of the identifiers of the applications.
    /// </summary>
    private const string ID_PREFIX = "app:";

    /// <summary>
    /// How long <c>pactl</c> may take to answer.
    /// </summary>
    private static readonly TimeSpan _listTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How often a new stream of an application is looked for after the last one ended.
    /// </summary>
    private static readonly TimeSpan _retryInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The clock of the retries.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="PulseApplications"/> class.
    /// </summary>
    /// <param name="time">The clock of the retries; the system clock by default.</param>
    public PulseApplications(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public IReadOnlyList<CaptureSource> List()
    {
        var own = Path.GetFileName(Environment.ProcessPath) ?? string.Empty;

        return [.. SinkInputs()
            .Where(s => !string.Equals(s.Binary, own, StringComparison.Ordinal))
            .GroupBy(s => s.Binary, StringComparer.Ordinal)
            .Select(g => new CaptureSource(ID_PREFIX + g.Key, CaptureSourceKind.Application, g.First().Name))];
    }

    /// <inheritdoc />
    public ICaptureStream? Open(string sourceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        if (!sourceId.StartsWith(ID_PREFIX, StringComparison.Ordinal))
        {
            return null;
        }

        var binary = sourceId[ID_PREFIX.Length..];
        var stream = new ParecStream(binary, _time);

        return stream.Attach() ? stream : null;
    }


    /// <summary>
    /// Lists the streams applications play now.
    /// </summary>
    /// <returns>The streams.</returns>
    /// <exception cref="IOException"><c>pactl</c> is missing or failed.</exception>
    private static IReadOnlyList<SinkInput> SinkInputs()
    {
        var start = new ProcessStartInfo("pactl")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[] { "-f", "json", "list", "sink-inputs" })
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(start) ?? throw new IOException("pactl did not start.");
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(_listTimeout))
            {
                process.Kill();
                throw new IOException("pactl did not answer in time.");
            }

            return process.ExitCode == 0 ? PulseStreams.Parse(output.GetAwaiter().GetResult()) : [];
        }
        catch (Win32Exception ex)
        {
            throw new IOException("pactl is not installed.", ex);
        }
        catch (JsonException ex)
        {
            throw new IOException("pactl gave no JSON; version 16 or later is needed.", ex);
        }
    }

    /// <summary>
    /// The sound of the streams of one application, recorded by <c>parec</c> one stream at a time.
    /// </summary>
    /// <param name="binary">The program of the application.</param>
    /// <param name="time">The clock of the retries.</param>
    private sealed class ParecStream(string binary, TimeProvider time) : ICaptureStream
    {
        /// <summary>
        /// The samples read from <c>parec</c> and not taken yet.
        /// </summary>
        private readonly Queue<short> _pending = new();

        /// <summary>
        /// Guards <see cref="_pending"/>.
        /// </summary>
        private readonly Lock _gate = new();

        /// <summary>
        /// The running <c>parec</c>, or <see langword="null"/>.
        /// </summary>
        private Process? _parec;

        /// <summary>
        /// When a new stream was last looked for.
        /// </summary>
        private long _lastTry;

        /// <summary>
        /// Whether the stream is closed.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Starts recording the newest stream of the application.
        /// </summary>
        /// <returns><see langword="false"/> when the application plays no stream.</returns>
        internal bool Attach()
        {
            _lastTry = time.GetTimestamp();
            var input = SinkInputs().LastOrDefault(s => s.Binary == binary);
            if (input is null)
            {
                return false;
            }

            var start = new ProcessStartInfo("parec")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var argument in new[]
            {
                "--monitor-stream=" + input.Index.ToString(CultureInfo.InvariantCulture),
                "--raw", "--format=s16le", "--rate=" + PcmFormat.SAMPLE_RATE.ToString(CultureInfo.InvariantCulture),
                "--channels=1", "--latency-msec=50",
            })
            {
                start.ArgumentList.Add(argument);
            }

            try
            {
                _parec = Process.Start(start) ?? throw new IOException("parec did not start.");
            }
            catch (Win32Exception ex)
            {
                throw new IOException("parec is not installed.", ex);
            }

            var parec = _parec;
            _ = Task.Run(() => PumpAsync(parec), CancellationToken.None);

            return true;
        }

        /// <inheritdoc />
        public int Read(Span<short> samples)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_parec is { HasExited: true } && time.GetElapsedTime(_lastTry) > _retryInterval)
            {
                _parec.Dispose();
                _parec = null;
                Attach();
            }

            var count = 0;
            lock (_gate)
            {
                while (count < samples.Length && _pending.TryDequeue(out var sample))
                {
                    samples[count++] = sample;
                }
            }

            return count;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_parec is { } parec)
            {
                try
                {
                    if (!parec.HasExited)
                    {
                        parec.Kill();
                    }
                }
                catch (InvalidOperationException)
                {
                    // It ended meanwhile.
                }

                parec.Dispose();
            }
        }

        /// <summary>
        /// Reads the samples <c>parec</c> writes until it ends.
        /// </summary>
        /// <param name="parec">The process.</param>
        /// <returns>A task that completes when it ended.</returns>
        private async Task PumpAsync(Process parec)
        {
            var buffer = new byte[9600];
            var odd = -1;
            try
            {
                var output = parec.StandardOutput.BaseStream;
                int read;
                while ((read = await output.ReadAsync(buffer, CancellationToken.None).ConfigureAwait(false)) > 0)
                {
                    lock (_gate)
                    {
                        var i = 0;
                        if (odd >= 0)
                        {
                            _pending.Enqueue((short)(odd | (buffer[0] << 8)));
                            odd = -1;
                            i = 1;
                        }

                        for (; i + 1 < read; i += 2)
                        {
                            _pending.Enqueue((short)(buffer[i] | (buffer[i + 1] << 8)));
                        }

                        if (i < read)
                        {
                            odd = buffer[i];
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                // parec ended; the next read looks for a new stream.
            }
        }
    }
}
