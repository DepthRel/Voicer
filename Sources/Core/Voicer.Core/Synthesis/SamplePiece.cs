namespace Voicer.Core.Synthesis;

/// <summary>
/// A piece of a sound taken into a sample of a voice.
/// </summary>
/// <param name="Start">Where the piece starts.</param>
/// <param name="End">Where the piece ends.</param>
public sealed record SamplePiece(TimeSpan Start, TimeSpan End);
