using Voicer.Core.Diagnostics;

namespace Voicer.Diagnostics;

/// <summary>
/// Gives the reader of the memory of the video cards that fits the running system.
/// </summary>
public static class VideoMemoryReaders
{
    /// <summary>
    /// Creates the reader of this system: the performance counters on Windows, the DRM statistics on Linux; macOS shares
    /// one memory between the processor and the video card, so there is nothing apart to read.
    /// </summary>
    /// <returns>The reader.</returns>
    public static IVideoMemoryReader ForCurrentSystem()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsVideoMemoryReader();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxVideoMemoryReader();
        }

        return new UnknownVideoMemoryReader();
    }
}
