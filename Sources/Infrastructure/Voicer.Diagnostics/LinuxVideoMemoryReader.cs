using System.Globalization;
using Voicer.Core.Diagnostics;

namespace Voicer.Diagnostics;

/// <summary>
/// <see cref="IVideoMemoryReader"/> of Linux: the DRM statistics of the open files of a process, each client counted
/// once. The drivers of AMD and Intel tell them; a driver that does not (the proprietary one of NVIDIA) leaves the
/// memory unknown.
/// </summary>
public sealed class LinuxVideoMemoryReader : IVideoMemoryReader
{
    /// <summary>
    /// The folder of the processes, <c>/proc</c>.
    /// </summary>
    private readonly string _processes;

    /// <summary>
    /// Initializes a new instance of the <see cref="LinuxVideoMemoryReader"/> class.
    /// </summary>
    /// <param name="processes">The folder of the processes; <c>/proc</c> when not given.</param>
    public LinuxVideoMemoryReader(string processes = "/proc")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processes);
        _processes = processes;
    }

    /// <inheritdoc />
    public long? Read(int processId)
    {
        var folder = Path.Combine(_processes, processId.ToString(CultureInfo.InvariantCulture), "fdinfo");

        string[] files;
        try
        {
            files = Directory.GetFiles(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var clients = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (ReadClient(file) is { } client)
            {
                clients[client.Client] = Math.Max(clients.GetValueOrDefault(client.Client), client.Bytes);
            }
        }

        return clients.Count == 0 ? null : clients.Values.Sum();
    }

    /// <summary>
    /// Reads the DRM client of one open file.
    /// </summary>
    /// <param name="file">The file in <c>fdinfo</c>.</param>
    /// <returns>The client and its memory, or <see langword="null"/> when the file is not of a video card or is gone.</returns>
    private static DrmClientMemory? ReadClient(string file)
    {
        try
        {
            return DrmFdInfo.Parse(File.ReadAllText(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The file was closed meanwhile.
            return null;
        }
    }
}
