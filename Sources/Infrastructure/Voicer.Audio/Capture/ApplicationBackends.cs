using Voicer.Audio.Linux;
using Voicer.Audio.Windows;

namespace Voicer.Audio.Capture;

/// <summary>
/// Chooses how the sound of applications is taken on this system: the loopback of a process on Windows 10 2004 and
/// later, the streams of PulseAudio or PipeWire on Linux; none elsewhere (macOS, older Windows).
/// </summary>
public static class ApplicationBackends
{
    /// <summary>
    /// Gets the backend of the applications of this system.
    /// </summary>
    /// <returns>The backend, or <see langword="null"/> when the system offers none.</returns>
    public static ICaptureBackend? ForCurrentSystem()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        {
            return new WasapiApplications();
        }

        if (OperatingSystem.IsLinux())
        {
            return new PulseApplications();
        }

        return null;
    }
}
