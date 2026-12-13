namespace Voicer.Core.Speakers;

/// <summary>
/// A stretch of sound where one voice speaks, with the print of that voice: a vector that is close for the same voice
/// and far for another one.
/// </summary>
/// <param name="Start">Where the stretch begins in the sound.</param>
/// <param name="End">Where the stretch ends in the sound.</param>
/// <param name="Vector">The print of the voice, or <see langword="null"/> when the stretch is too short to have one.</param>
public sealed record VoicePrint(TimeSpan Start, TimeSpan End, float[]? Vector)
{
    /// <summary>
    /// Gets how long the stretch lasts.
    /// </summary>
    public TimeSpan Duration => End - Start;
}
