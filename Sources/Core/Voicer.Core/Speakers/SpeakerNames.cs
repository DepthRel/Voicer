using Voicer.Core.Text;

namespace Voicer.Core.Speakers;

/// <summary>
/// Makes a name the user gave a voice fit for the text of a record: one line, no control characters, not too long.
/// </summary>
public static class SpeakerNames
{
    /// <summary>
    /// The longest name of a voice, in characters.
    /// </summary>
    public const int MAX_LENGTH = 60;

    /// <summary>
    /// Cleans a name: every run of white space and control characters becomes one space, the ends are trimmed, and a
    /// name longer than <see cref="MAX_LENGTH"/> is cut.
    /// </summary>
    /// <param name="name">The name as typed.</param>
    /// <returns>The clean name, or <see langword="null"/> when nothing is left of it.</returns>
    public static string? Clean(string? name)
    {
        return OneLine.Clean(name, MAX_LENGTH);
    }
}
