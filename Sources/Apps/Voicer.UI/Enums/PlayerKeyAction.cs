namespace Voicer.UI.Enums;

/// <summary>
/// What a key does to the player of a record.
/// </summary>
public enum PlayerKeyAction
{
    /// <summary>
    /// Plays the sound, or pauses it when it plays.
    /// </summary>
    TogglePlay = 0,

    /// <summary>
    /// Jumps ten seconds back.
    /// </summary>
    Back = 1,

    /// <summary>
    /// Jumps ten seconds forward.
    /// </summary>
    Forward = 2,
}
