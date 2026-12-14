using System.Runtime.InteropServices;
using Voicer.Core.Playback;
using Voicer.Core.Synthesis;

namespace Voicer.Audio.Capture;

/// <summary>
/// Writes the track of a source as a WAV file (mono, 48 kHz, 16-bit) whose header is brought up to date after every
/// piece, so the file stays readable when the process ends without closing it.
/// </summary>
internal sealed class WaveTrackWriter : IDisposable
{
    /// <summary>
    /// The format of every track.
    /// </summary>
    private static readonly WaveFormat _format = new(WaveFormat.PCM, PcmFormat.CHANNELS, PcmFormat.SAMPLE_RATE, PcmFormat.BYTES_PER_SAMPLE * 8);

    /// <summary>
    /// The file.
    /// </summary>
    private readonly FileStream _file;

    /// <summary>
    /// The bytes of samples written.
    /// </summary>
    private long _dataLength;

    /// <summary>
    /// Initializes a new instance of the <see cref="WaveTrackWriter"/> class: the file is created with an empty track.
    /// </summary>
    /// <param name="path">The file to create; an existing one is replaced.</param>
    /// <exception cref="IOException">The file cannot be created.</exception>
    internal WaveTrackWriter(string path)
    {
        _file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        WaveFile.WriteHeader(_file, _format, 0);
        _file.Flush();
    }

    /// <summary>
    /// Gets how long the written track lasts.
    /// </summary>
    internal TimeSpan Duration => _format.DurationOf(_dataLength);

    /// <summary>
    /// Adds samples to the end of the track and brings the header up to date.
    /// </summary>
    /// <param name="samples">The samples.</param>
    /// <exception cref="IOException">The file cannot be written, or it is full (4 GB).</exception>
    internal void Append(ReadOnlySpan<short> samples)
    {
        if (samples.IsEmpty)
        {
            return;
        }

        var bytes = MemoryMarshal.AsBytes(samples);
        if (_dataLength + bytes.Length > uint.MaxValue - WaveFile.HEADER_SIZE)
        {
            throw new IOException("The track reached the 4 GB a WAV file holds.");
        }

        _file.Seek(0, SeekOrigin.End);
        _file.Write(bytes);
        _dataLength += bytes.Length;

        _file.Seek(0, SeekOrigin.Begin);
        WaveFile.WriteHeader(_file, _format, _dataLength);
        _file.Flush();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _file.Dispose();
    }
}
