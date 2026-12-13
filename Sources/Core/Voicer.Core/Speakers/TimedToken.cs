namespace Voicer.Core.Speakers;

/// <summary>
/// A piece of the text of a recognized phrase with the moments it is said at: a word, or a part of one.
/// </summary>
/// <param name="Start">Where the piece begins, in the original sound.</param>
/// <param name="End">Where the piece ends, in the original sound.</param>
/// <param name="Text">The text of the piece; a piece that begins a word begins with a space.</param>
public sealed record TimedToken(TimeSpan Start, TimeSpan End, string Text);
