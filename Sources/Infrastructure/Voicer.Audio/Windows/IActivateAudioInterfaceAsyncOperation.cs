using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// An activation of a stream of sound that completes later: the stream of a process, say.
/// </summary>
[GeneratedComInterface]
[Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D")]
internal partial interface IActivateAudioInterfaceAsyncOperation
{
    /// <summary>
    /// Reads the result of the activation.
    /// </summary>
    /// <param name="activateResult">Receives the HRESULT of the activation.</param>
    /// <param name="activatedInterface">Receives the object.</param>
    void GetActivateResult(out int activateResult, out nint activatedInterface);
}
