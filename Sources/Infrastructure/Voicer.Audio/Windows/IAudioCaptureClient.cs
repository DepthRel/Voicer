using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// The capturing side of a stream of sound of Windows: the packets of samples as they arrive.
/// </summary>
[GeneratedComInterface]
[Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317")]
internal partial interface IAudioCaptureClient
{
    /// <summary>
    /// Takes the next packet.
    /// </summary>
    /// <param name="data">Receives the first byte of the samples.</param>
    /// <param name="frames">Receives how many frames there are.</param>
    /// <param name="flags">Receives the flags: 2 for silence.</param>
    /// <param name="devicePosition">Receives the position in the stream.</param>
    /// <param name="counterPosition">Receives the time of the performance counter.</param>
    /// <returns>An HRESULT; <c>0x08890001</c> when no packet waits.</returns>
    [PreserveSig]
    int GetBuffer(out nint data, out uint frames, out uint flags, out ulong devicePosition, out ulong counterPosition);

    /// <summary>
    /// Gives the packet back.
    /// </summary>
    /// <param name="frames">How many frames were taken.</param>
    void ReleaseBuffer(uint frames);

    /// <summary>
    /// Tells how many frames the next packet has.
    /// </summary>
    /// <param name="frames">Receives the frames; 0 when none waits.</param>
    void GetNextPacketSize(out uint frames);
}
