namespace Voicer.Core.Speakers;

/// <summary>
/// A stretch of a sound where one voice speaks, as the detector of speakers found it.
/// </summary>
/// <param name="Start">Where the voice begins, in the original sound.</param>
/// <param name="End">Where the voice ends, in the original sound.</param>
/// <param name="Speaker">The number the detector gave the voice; the same voice has the same number in the whole sound.</param>
public sealed record SpeakerTurn(TimeSpan Start, TimeSpan End, int Speaker);
