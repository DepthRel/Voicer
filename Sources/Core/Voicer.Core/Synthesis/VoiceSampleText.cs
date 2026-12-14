using Voicer.Core.Text;

namespace Voicer.Core.Synthesis;

/// <summary>
/// Makes the name and the description the user gives a sample of the voice library fit to keep: one line each, not too
/// long; a sample always has a name, its description may be empty.
/// </summary>
public static class VoiceSampleText
{
    /// <summary>
    /// The longest name of a sample, in characters.
    /// </summary>
    public const int NAME_MAX_LENGTH = 60;

    /// <summary>
    /// The longest description of a sample, in characters.
    /// </summary>
    public const int DESCRIPTION_MAX_LENGTH = 120;

    /// <summary>
    /// Cleans a name.
    /// </summary>
    /// <param name="name">The name as typed.</param>
    /// <returns>The clean name, or <see langword="null"/> when nothing is left of it.</returns>
    public static string? CleanName(string? name)
    {
        return OneLine.Clean(name, NAME_MAX_LENGTH);
    }

    /// <summary>
    /// Cleans a description.
    /// </summary>
    /// <param name="description">The description as typed.</param>
    /// <returns>The clean description; an empty text when nothing is left of it.</returns>
    public static string CleanDescription(string? description)
    {
        return OneLine.Clean(description, DESCRIPTION_MAX_LENGTH) ?? string.Empty;
    }
}
