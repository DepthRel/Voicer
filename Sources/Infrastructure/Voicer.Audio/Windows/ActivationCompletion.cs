using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// The completion of an activation of a stream of sound: it sets an event the waiting thread watches.
/// </summary>
[GeneratedComClass]
internal sealed partial class ActivationCompletion : IActivateAudioInterfaceCompletionHandler, IAgileObject, IDisposable
{
    /// <summary>
    /// Gets the event set when the activation has completed.
    /// </summary>
    internal ManualResetEventSlim Completed { get; } = new();

    /// <inheritdoc />
    public void ActivateCompleted(nint activateOperation)
    {
        Completed.Set();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Completed.Dispose();
    }
}
