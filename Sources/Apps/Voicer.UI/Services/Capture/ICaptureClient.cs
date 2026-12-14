using Voicer.Core.Protocol;

namespace Voicer.UI.Services.Capture;

/// <summary>
/// The capture process as the window uses it: started on demand, given commands, heard through its events. Disposing
/// it ends the process, which closes its tracks first.
/// </summary>
public interface ICaptureClient : IDisposable
{
    /// <summary>
    /// Raised for every event of the process, on the thread the client was created on.
    /// </summary>
    event EventHandler<CaptureEvent>? EventReceived;

    /// <summary>
    /// Raised when the process ended without being asked to, on the thread the client was created on.
    /// </summary>
    event EventHandler? Exited;

    /// <summary>
    /// Starts the process; nothing happens when it runs already.
    /// </summary>
    /// <exception cref="System.ComponentModel.Win32Exception">The program cannot be started.</exception>
    void Start();

    /// <summary>
    /// Sends a command to the process; nothing happens when it does not run.
    /// </summary>
    /// <param name="command">The command.</param>
    void Send(CaptureCommand command);
}
