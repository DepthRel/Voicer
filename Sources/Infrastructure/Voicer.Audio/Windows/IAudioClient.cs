using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// A stream of sound of Windows (WASAPI); every method is declared for its place in the table.
/// </summary>
[GeneratedComInterface]
[Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2")]
internal partial interface IAudioClient
{
    /// <summary>
    /// Prepares the stream.
    /// </summary>
    /// <param name="shareMode">0 for shared.</param>
    /// <param name="streamFlags">The flags of the stream.</param>
    /// <param name="bufferDuration">The buffer, in units of 100 ns.</param>
    /// <param name="periodicity">0 in shared mode.</param>
    /// <param name="format">The format asked for.</param>
    /// <param name="sessionGuid">Zero for a new session.</param>
    void Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, in WaveFormatEx format, nint sessionGuid);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="frames">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetBufferSize(out uint frames);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="latency">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetStreamLatency(out long latency);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="frames">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetCurrentPadding(out uint frames);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="shareMode">Not used.</param>
    /// <param name="format">Not used.</param>
    /// <param name="closest">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int IsFormatSupported(int shareMode, nint format, out nint closest);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="format">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetMixFormat(out nint format);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="defaultPeriod">Not used.</param>
    /// <param name="minimumPeriod">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);

    /// <summary>
    /// Starts the stream.
    /// </summary>
    void Start();

    /// <summary>
    /// Stops the stream.
    /// </summary>
    /// <returns>An HRESULT.</returns>
    [PreserveSig]
    int Stop();

    /// <summary>
    /// Not used.
    /// </summary>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int Reset();

    /// <summary>
    /// Gives the event the stream sets when a buffer is ready.
    /// </summary>
    /// <param name="eventHandle">The event.</param>
    void SetEventHandle(nint eventHandle);

    /// <summary>
    /// Takes a service of the stream.
    /// </summary>
    /// <param name="iid">The interface of the service.</param>
    /// <param name="service">Receives it.</param>
    void GetService(in Guid iid, out nint service);
}
