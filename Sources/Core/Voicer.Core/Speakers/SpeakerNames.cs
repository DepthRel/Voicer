using System.Text;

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
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var clean = new StringBuilder(name.Length);
        var space = false;
        foreach (var character in name)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                space = clean.Length > 0;

                continue;
            }

            if (space)
            {
                clean.Append(' ');
                space = false;
            }

            clean.Append(character);
        }

        var result = clean.Length > MAX_LENGTH ? clean.ToString(0, MAX_LENGTH).TrimEnd() : clean.ToString();

        return result.Length == 0 ? null : result;
    }
}
