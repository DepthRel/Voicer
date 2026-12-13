using System.Runtime.InteropServices;

namespace Voicer.Speech.Speakers;

/// <summary>
/// Makes the path of a file fit for sherpa-onnx, which takes paths as narrow strings: on Windows they go in the ANSI code
/// page, so a letter outside it (a name of a user in another script) would be lost. Such a path is replaced by its short
/// form (8.3), which is plain ASCII; on Linux and macOS paths go as UTF-8 and stay as they are.
/// </summary>
internal static partial class NativePaths
{
    /// <summary>
    /// The longest short path asked for, in characters.
    /// </summary>
    private const int MAX_PATH_LENGTH = 32767;

    /// <summary>
    /// Gives a path that sherpa-onnx can open.
    /// </summary>
    /// <param name="path">The full path of an existing file.</param>
    /// <returns>
    /// The path itself when it is ASCII or not on Windows, otherwise its short form; the path itself when the volume keeps
    /// no short forms, which still works for letters of the ANSI code page.
    /// </returns>
    public static string Narrow(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!OperatingSystem.IsWindows() || IsAscii(path))
        {
            return path;
        }

        return ShortPathOf(path) is { } shortPath && IsAscii(shortPath) ? shortPath : path;
    }

    /// <summary>
    /// Tells whether a text has only ASCII characters.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when every character is ASCII.</returns>
    private static bool IsAscii(string text)
    {
        return text.All(char.IsAscii);
    }

    /// <summary>
    /// Asks Windows for the short form of a path.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The short form, or <see langword="null"/> when the volume keeps none.</returns>
    private static unsafe string? ShortPathOf(string path)
    {
        var buffer = new char[MAX_PATH_LENGTH];
        uint length;
        fixed (char* pointer = buffer)
        {
            length = GetShortPathName(path, pointer, (uint)buffer.Length);
        }

        return length == 0 || length >= buffer.Length ? null : new string(buffer, 0, (int)length);
    }

    /// <summary>
    /// Gets the short form of a path (<c>GetShortPathNameW</c> of kernel32).
    /// </summary>
    /// <param name="longPath">The path.</param>
    /// <param name="shortPath">The buffer of the short form.</param>
    /// <param name="length">The size of the buffer, in characters.</param>
    /// <returns>The length of the short form, or zero on a failure.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "GetShortPathNameW", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial uint GetShortPathName(string longPath, char* shortPath, uint length);
}
