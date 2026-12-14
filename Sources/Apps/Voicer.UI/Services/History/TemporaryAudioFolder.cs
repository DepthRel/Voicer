using Voicer.Media;

namespace Voicer.UI.Services.History;

/// <summary>
/// The folder of the sound files that live only for a while: a sound compressed before it goes into the history, a
/// sound taken out of the history for the player, and a sample of the voice library on its way in or out. Files left
/// by a crash are removed on the next start.
/// </summary>
public sealed class TemporaryAudioFolder
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TemporaryAudioFolder"/> class.
    /// </summary>
    /// <param name="directory">The folder (<c>Data/Temp/Audio</c>).</param>
    public TemporaryAudioFolder(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        Directory = Path.GetFullPath(directory);
    }

    /// <summary>
    /// Gets the folder.
    /// </summary>
    public string Directory { get; }

    /// <summary>
    /// Names a new file of compressed sound (Ogg Opus) in the folder; the folder is created when it is missing.
    /// </summary>
    /// <returns>The full path of the file; it does not exist yet.</returns>
    public string NewFile()
    {
        return NewFile(FfmpegAudioEncoder.EXTENSION);
    }

    /// <summary>
    /// Names a new file of a kind in the folder; the folder is created when it is missing.
    /// </summary>
    /// <param name="extension">The extension of the file, with its dot.</param>
    /// <returns>The full path of the file; it does not exist yet.</returns>
    public string NewFile(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        System.IO.Directory.CreateDirectory(Directory);

        return Path.Combine(Directory, Guid.NewGuid().ToString("N") + extension);
    }

    /// <summary>
    /// Removes a file of the folder, if it can; one that stays is removed on the next start.
    /// </summary>
    /// <param name="file">The file.</param>
    public void Delete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still in use or locked: ClearLeftovers takes it on the next start.
        }
    }

    /// <summary>
    /// Removes the files a previous run left behind.
    /// </summary>
    public void ClearLeftovers()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return;
        }

        foreach (var file in System.IO.Directory.EnumerateFiles(Directory))
        {
            Delete(file);
        }
    }
}
