namespace Voicer.Core.Transcripts;

/// <summary>
/// A recognized piece of speech.
/// </summary>
/// <param name="Start">Where the piece starts in the recording.</param>
/// <param name="End">Where the piece ends in the recording.</param>
/// <param name="Text">The recognized text.</param>
/// <param name="Speaker">
/// The number of the voice that says it, counted from zero in the order the voices first speak; <see langword="null"/>
/// when the speakers were not told apart.
/// </param>
public sealed record TranscriptSegment(TimeSpan Start, TimeSpan End, string Text, int? Speaker = null);
