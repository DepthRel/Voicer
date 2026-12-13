using Voicer.Core.Search;

namespace Voicer.Core.Transcripts;

/// <summary>
/// The text of a record as it is shown, with the place of every phrase in it and its paragraphs.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Ranges">
/// The place of every phrase in <paramref name="Text"/>, at the index of the phrase; <see langword="null"/> for a phrase
/// without text.
/// </param>
/// <param name="Paragraphs">The paragraphs of the text, in order.</param>
public sealed record TranscriptText(string Text, IReadOnlyList<TextMark?> Ranges, IReadOnlyList<TranscriptParagraph> Paragraphs);
