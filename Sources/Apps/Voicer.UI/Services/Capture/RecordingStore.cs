using System.Globalization;
using System.Text.Json;
using Voicer.Core.Capture;
using Voicer.Core.Synthesis;

namespace Voicer.UI.Services.Capture;

/// <summary>
/// The recordings of the Transcription tab (<c>Data/Recordings</c>): a folder per recording with its tracks and its
/// manifest. A recording stays until its record enters the history or the user drops it, so a failure of the window or
/// of the capture process during a long meeting loses nothing; the next start offers to restore it.
/// </summary>
public sealed class RecordingStore
{
    /// <summary>
    /// The name of the manifest of a recording.
    /// </summary>
    private const string MANIFEST = "manifest.json";

    /// <summary>
    /// The options of the manifest.
    /// </summary>
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingStore"/> class.
    /// </summary>
    /// <param name="directory">The folder of the recordings.</param>
    public RecordingStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        Directory = Path.GetFullPath(directory);
    }

    /// <summary>
    /// Gets the folder of the recordings.
    /// </summary>
    public string Directory { get; }

    /// <summary>
    /// Creates the folder of a new recording with an empty manifest.
    /// </summary>
    /// <param name="createdAt">When the recording begins.</param>
    /// <returns>The full path of the folder.</returns>
    /// <exception cref="IOException">The folder cannot be written.</exception>
    public string Create(DateTimeOffset createdAt)
    {
        var name = createdAt.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8];
        var folder = Path.Combine(Directory, name);
        System.IO.Directory.CreateDirectory(folder);
        Write(folder, new RecordingManifest(createdAt, []));

        return folder;
    }

    /// <summary>
    /// Reads the manifest of a recording.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    /// <returns>The manifest, or <see langword="null"/> when it is missing or cannot be read.</returns>
    public RecordingManifest? Read(string folder)
    {
        try
        {
            return JsonSerializer.Deserialize<RecordingManifest>(File.ReadAllText(Path.Combine(folder, MANIFEST)), _json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Keeps a track in the manifest: a new one is added, a closed one replaces its open entry.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    /// <param name="track">The track.</param>
    /// <exception cref="IOException">The manifest cannot be written.</exception>
    public void SaveTrack(string folder, CaptureTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);

        var manifest = Read(folder) ?? new RecordingManifest(DateTimeOffset.MinValue, []);
        var tracks = manifest.Tracks.Where(t => !string.Equals(t.FilePath, track.FilePath, StringComparison.OrdinalIgnoreCase)).Append(track);
        Write(folder, manifest with { Tracks = [.. tracks.OrderBy(t => t.Start)] });
    }

    /// <summary>
    /// Keeps the mix of a recording in its manifest.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    /// <param name="file">The mixed file.</param>
    /// <exception cref="IOException">The manifest cannot be written.</exception>
    public void SetMixed(string folder, string file)
    {
        var manifest = Read(folder) ?? new RecordingManifest(DateTimeOffset.MinValue, []);
        Write(folder, manifest with { MixedFile = file });
    }

    /// <summary>
    /// Marks a recording whose record entered the history with its sound: it is dropped without a question.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    public void MarkKept(string folder)
    {
        if (Read(folder) is not { } manifest)
        {
            return;
        }

        try
        {
            Write(folder, manifest with { Kept = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not marked: the recording is offered again on the next start.
        }
    }

    /// <summary>
    /// Lists the recordings left from before, the oldest first.
    /// </summary>
    /// <returns>Their folders.</returns>
    public IReadOnlyList<string> Unfinished()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return [];
        }

        return [.. System.IO.Directory.EnumerateDirectories(Directory)
            .Where(folder => Read(folder) is not null)
            .OrderBy(folder => folder, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Tells which recording a file belongs to.
    /// </summary>
    /// <param name="path">A file, such as the source of the tab.</param>
    /// <returns>The folder of its recording, or <see langword="null"/> when it is not one.</returns>
    public string? FolderOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var full = Path.GetFullPath(path);
        var root = Directory + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var name = full[root.Length..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];

        return name.Length == 0 ? null : Path.Combine(Directory, name);
    }

    /// <summary>
    /// Removes a recording, if it can.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    public void Delete(string folder)
    {
        try
        {
            if (System.IO.Directory.Exists(folder))
            {
                System.IO.Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still in use: it is offered again on the next start.
        }
    }

    /// <summary>
    /// Gives the tracks of a recording that hold sound, each with its length: a track cut short by a failure gets the
    /// length its file holds.
    /// </summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>The tracks to mix.</returns>
    public static IReadOnlyList<CaptureTrack> Playable(RecordingManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var tracks = new List<CaptureTrack>();
        foreach (var track in manifest.Tracks)
        {
            var duration = track.Duration ?? LengthOf(track.FilePath);
            if (duration > TimeSpan.Zero && File.Exists(track.FilePath))
            {
                tracks.Add(track with { Duration = duration });
            }
        }

        return tracks;
    }

    /// <summary>
    /// Reads how long the sound of a WAV file lasts.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns>The length; zero when it cannot be read.</returns>
    private static TimeSpan LengthOf(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            return WaveFile.ReadLayout(stream, file).Duration;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Writes a manifest through a temporary file, so a failure never leaves half of one.
    /// </summary>
    /// <param name="folder">The folder of the recording.</param>
    /// <param name="manifest">The manifest.</param>
    private static void Write(string folder, RecordingManifest manifest)
    {
        var path = Path.Combine(folder, MANIFEST);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(manifest, _json));
        File.Move(temporary, path, overwrite: true);
    }
}
