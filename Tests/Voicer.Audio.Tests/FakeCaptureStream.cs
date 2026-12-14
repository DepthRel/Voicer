using Voicer.Audio.Capture;

namespace Voicer.Audio.Tests;

/// <summary>
/// A stream of a source for the tests: it gives the samples the test queues, then nothing, or fails when asked to.
/// </summary>
internal sealed class FakeCaptureStream : ICaptureStream
{
    /// <summary>
    /// The samples waiting to be read.
    /// </summary>
    private readonly Queue<short> _pending = [];

    /// <summary>
    /// Gets or sets a value indicating whether the next read fails, as an unplugged device does.
    /// </summary>
    internal bool Fails { get; set; }

    /// <summary>
    /// Gets a value indicating whether the stream was closed.
    /// </summary>
    internal bool IsDisposed { get; private set; }

    /// <summary>
    /// Queues samples to be read.
    /// </summary>
    /// <param name="samples">The samples.</param>
    internal void Give(params short[] samples)
    {
        foreach (var sample in samples)
        {
            _pending.Enqueue(sample);
        }
    }

    /// <inheritdoc />
    public int Read(Span<short> samples)
    {
        if (Fails)
        {
            throw new IOException("The device is gone.");
        }

        var count = 0;
        while (count < samples.Length && _pending.TryDequeue(out var sample))
        {
            samples[count++] = sample;
        }

        return count;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        IsDisposed = true;
    }
}
