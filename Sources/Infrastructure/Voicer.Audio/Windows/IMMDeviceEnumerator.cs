using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// The enumerator of the sound devices of Windows (Core Audio); only the method the capture needs is declared.
/// </summary>
[GeneratedComInterface]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
internal partial interface IMMDeviceEnumerator
{
    /// <summary>
    /// Lists the devices of a direction and states.
    /// </summary>
    /// <param name="dataFlow">The direction: 0 for playing.</param>
    /// <param name="stateMask">The states: 1 for active.</param>
    /// <param name="devices">Receives the collection.</param>
    void EnumAudioEndpoints(int dataFlow, uint stateMask, out nint devices);
}
