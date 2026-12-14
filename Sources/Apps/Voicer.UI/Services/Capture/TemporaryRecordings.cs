namespace Voicer.UI.Services.Capture;

/// <summary>
/// The folder of the recordings that live only for a while (<c>Data/Temp/Recordings</c>): a sample recorded for the
/// voice library waits there until it is saved or dropped. Folders left by a crash are removed on the next start.
/// </summary>
public sealed class TemporaryRecordings
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TemporaryRecordings"/> class.
    /// </summary>
    /// <param name="directory">The folder.</param>
    public TemporaryRecordings(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        Directory = Path.GetFullPath(directory);
    }

    /// <summary>
    /// Gets the folder.
    /// </summary>
    public string Directory { get; }

    /// <summary>
    /// Names a new folder for the tracks of a recording; the capture process creates it.
    /// </summary>
    /// <returns>The full path of the folder.</returns>
    public string NewFolder()
    {
        return Path.Combine(Directory, Guid.NewGuid().ToString("N"));
    }

    /// <summary>
    /// Removes the folder of a recording, if it can; one that stays is removed on the next start.
    /// </summary>
    /// <param name="folder">The folder.</param>
    public void Delete(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        try
        {
            if (System.IO.Directory.Exists(folder))
            {
                System.IO.Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still in use or locked: ClearLeftovers takes it on the next start.
        }
    }

    /// <summary>
    /// Removes the recordings a previous run left behind.
    /// </summary>
    public void ClearLeftovers()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return;
        }

        foreach (var folder in System.IO.Directory.EnumerateDirectories(Directory))
        {
            Delete(folder);
        }
    }
}
