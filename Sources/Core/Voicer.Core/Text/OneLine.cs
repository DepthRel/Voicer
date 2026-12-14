using System.Text;

namespace Voicer.Core.Text;

/// <summary>
/// Makes a text the user typed into one clean line of a limited length: no line breaks, no control characters, no runs
/// of spaces, no spaces at the ends.
/// </summary>
public static class OneLine
{
    /// <summary>
    /// Cleans a text: every run of white space and control characters becomes one space, the ends are trimmed, and a
    /// text longer than the limit is cut.
    /// </summary>
    /// <param name="text">The text as typed.</param>
    /// <param name="maxLength">The longest result, in characters.</param>
    /// <returns>The clean text, or <see langword="null"/> when nothing is left of it.</returns>
    public static string? Clean(string? text, int maxLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var clean = new StringBuilder(text.Length);
        var space = false;
        foreach (var character in text)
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

        var result = clean.Length > maxLength ? clean.ToString(0, maxLength).TrimEnd() : clean.ToString();

        return result.Length == 0 ? null : result;
    }
}
