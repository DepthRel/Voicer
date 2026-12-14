using System.Runtime.InteropServices;

namespace Voicer.Audio.Windows;

/// <summary>
/// The format of the samples of a stream of Windows (<c>WAVEFORMATEX</c>), integer PCM.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal struct WaveFormatEx
{
    /// <summary>
    /// The format tag: 1 for integer PCM.
    /// </summary>
    public ushort FormatTag;

    /// <summary>
    /// The channels.
    /// </summary>
    public ushort Channels;

    /// <summary>
    /// The sample rate.
    /// </summary>
    public uint SamplesPerSecond;

    /// <summary>
    /// The bytes of a second.
    /// </summary>
    public uint AverageBytesPerSecond;

    /// <summary>
    /// The bytes of a frame.
    /// </summary>
    public ushort BlockAlign;

    /// <summary>
    /// The bits of a sample.
    /// </summary>
    public ushort BitsPerSample;

    /// <summary>
    /// The size of the extra part: none.
    /// </summary>
    public ushort ExtraSize;
}
