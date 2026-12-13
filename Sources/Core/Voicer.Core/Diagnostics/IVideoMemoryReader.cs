namespace Voicer.Core.Diagnostics;

/// <summary>
/// Reads how much memory of the video cards a process holds, where the system tells it.
/// </summary>
public interface IVideoMemoryReader
{
    /// <summary>
    /// Reads the memory of the video cards a process holds.
    /// </summary>
    /// <param name="processId">The identifier of the process.</param>
    /// <returns>The bytes, or <see langword="null"/> when the system does not tell it.</returns>
    long? Read(int processId);
}
