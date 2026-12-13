using System.Diagnostics;

namespace Voicer.Core.Diagnostics;

/// <summary>
/// Follows the processes a kind of work runs (the worker of a recognition, the llama-tts of a generation) while they
/// run, so what they take from the computer can be measured.
/// </summary>
public interface IProcessTracker
{
    /// <summary>
    /// Follows a started process until the returned handle is disposed.
    /// </summary>
    /// <param name="process">The started process; the caller keeps owning it.</param>
    /// <returns>The handle that stops following the process.</returns>
    IDisposable Track(Process process);
}
