using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// Hears that an activation of a stream of sound has completed.
/// </summary>
[GeneratedComInterface]
[Guid("41D949AB-9862-444A-80F6-C261334DA5EB")]
internal partial interface IActivateAudioInterfaceCompletionHandler
{
    /// <summary>
    /// Called when the activation has completed.
    /// </summary>
    /// <param name="activateOperation">The operation.</param>
    void ActivateCompleted(nint activateOperation);
}
