namespace Voicer.Audio.Capture;

/// <summary>
/// The sound of an open source as it arrives: mono, 48 kHz, signed 16-bit samples.
/// </summary>
public interface ICaptureStream : IDisposable
{
    /// <summary>
    /// Takes the samples that arrived, without waiting.
    /// </summary>
    /// <param name="samples">Receives the samples.</param>
    /// <returns>How many samples were taken; <c>0</c> when none waits.</returns>
    /// <exception cref="IOException">The source stopped giving sound (the device is gone).</exception>
    int Read(Span<short> samples);
}
