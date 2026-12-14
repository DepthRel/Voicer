using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// A sound device of Windows; only the method the capture needs is declared.
/// </summary>
[GeneratedComInterface]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
internal partial interface IMMDevice
{
    /// <summary>
    /// Creates an object of the device.
    /// </summary>
    /// <param name="iid">The interface asked for.</param>
    /// <param name="clsCtx">Where the object may run.</param>
    /// <param name="activationParams">The parameters; zero for none.</param>
    /// <param name="instance">Receives the object.</param>
    void Activate(in Guid iid, uint clsCtx, nint activationParams, out nint instance);
}
