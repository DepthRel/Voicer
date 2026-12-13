namespace Voicer.Core.Transcripts;

/// <summary>
/// A paragraph of the text of a record: one piece of speech, or, with voices, what one voice says before another speaks.
/// </summary>
/// <param name="Speaker">The name of the voice, or <see langword="null"/> for a paragraph without a voice.</param>
/// <param name="Text">The text of the paragraph, without the name.</param>
public sealed record TranscriptParagraph(string? Speaker, string Text);
