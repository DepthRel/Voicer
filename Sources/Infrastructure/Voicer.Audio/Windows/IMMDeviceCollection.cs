using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// A collection of sound devices of Windows.
/// </summary>
[GeneratedComInterface]
[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
internal partial interface IMMDeviceCollection
{
    /// <summary>
    /// Counts the devices.
    /// </summary>
    /// <param name="count">Receives how many there are.</param>
    void GetCount(out uint count);

    /// <summary>
    /// Takes a device.
    /// </summary>
    /// <param name="index">Its place in the collection.</param>
    /// <param name="device">Receives the device.</param>
    void Item(uint index, out nint device);
}
