using System.Globalization;
using System.Text;
using Voicer.Core.Search;

namespace Voicer.Core.Transcripts;

/// <summary>
/// Lays out the text of a record (<see cref="Transcript.Text"/>), finds where its phrases lie in it and which phrase is
/// being said at a moment of its sound.
/// </summary>
/// <remarks>
/// Without voices every phrase with text is a line of its own. With voices the phrases one voice says one after another
/// make a paragraph, a line each, the first under the name of the voice (<c>[Name]: phrase</c>) and the next ones without
/// it, so a long monologue reads like a text without voices. Two voices with the same name make one paragraph, so naming two voices alike joins them. The name is not a part of any phrase: the corrections, the marks
/// and the search never touch it.
/// </remarks>
public static class TranscriptLayout
{
    /// <summary>
    /// The format of the name of a voice before its paragraph.
    /// </summary>
    private const string SPEAKER_FORMAT = "[{0}]: ";

    /// <summary>
    /// Lays out the text of a record.
    /// </summary>
    /// <param name="transcript">The record.</param>
    /// <returns>The text, the place of every phrase in it, and its paragraphs.</returns>
    public static TranscriptText Compose(Transcript transcript)
    {
        ArgumentNullException.ThrowIfNull(transcript);

        var voiced = transcript.Speakers.Count > 0;
        var text = new StringBuilder();
        var ranges = new List<TextMark?>(transcript.Segments.Count);
        var paragraphs = new List<TranscriptParagraph>();
        string? speaker = null;
        var paragraphStart = -1;

        foreach (var segment in transcript.Segments)
        {
            var phrase = segment.Text.Trim();
            if (phrase.Length == 0)
            {
                ranges.Add(null);

                continue;
            }

            var name = voiced ? transcript.SpeakerName(segment.Speaker) : null;
            if (paragraphStart >= 0 && voiced && string.Equals(name, speaker, StringComparison.Ordinal))
            {
                // The same voice goes on: its next phrase is a line of its own, without the name again.
                text.Append(Environment.NewLine);
            }
            else
            {
                if (paragraphStart >= 0)
                {
                    paragraphs.Add(new TranscriptParagraph(speaker, text.ToString(paragraphStart, text.Length - paragraphStart)));
                    text.Append(Environment.NewLine);
                }

                if (name is not null)
                {
                    text.AppendFormat(CultureInfo.InvariantCulture, SPEAKER_FORMAT, name);
                }

                speaker = name;
                paragraphStart = text.Length;
            }

            ranges.Add(new TextMark(text.Length, phrase.Length));
            text.Append(phrase);
        }

        if (paragraphStart >= 0)
        {
            paragraphs.Add(new TranscriptParagraph(speaker, text.ToString(paragraphStart, text.Length - paragraphStart)));
        }

        return new TranscriptText(text.ToString(), ranges, paragraphs);
    }

    /// <summary>
    /// Finds the place of every phrase in the text of its record.
    /// </summary>
    /// <param name="transcript">The record.</param>
    /// <returns>
    /// The place of every phrase, at the index of the phrase; <see langword="null"/> for a phrase without text, which the
    /// text leaves out.
    /// </returns>
    public static IReadOnlyList<TextMark?> Ranges(Transcript transcript)
    {
        return Compose(transcript).Ranges;
    }

    /// <summary>
    /// Finds the moment of the sound a place of the text is said at: the beginning of the word at that place. The record
    /// keeps the times of its phrases, not of its words, so the moment of a word is taken from its share of the phrase;
    /// a place on the name of a voice or between phrases gives the beginning of the next phrase.
    /// </summary>
    /// <param name="transcript">The record.</param>
    /// <param name="index">The character, from the beginning of the text.</param>
    /// <returns>The moment, or <see langword="null"/> when no phrase lies at or after the place.</returns>
    public static TimeSpan? MomentAt(Transcript transcript, int index)
    {
        ArgumentNullException.ThrowIfNull(transcript);

        var composed = Compose(transcript);
        for (var i = 0; i < composed.Ranges.Count; i++)
        {
            if (composed.Ranges[i] is not { } range || index >= range.End)
            {
                continue;
            }

            var segment = transcript.Segments[i];
            if (index <= range.Start)
            {
                return segment.Start;
            }

            var word = index;
            while (word > range.Start && !char.IsWhiteSpace(composed.Text[word - 1]))
            {
                word--;
            }

            var share = (double)(word - range.Start) / range.Length;
            var length = segment.End > segment.Start ? segment.End - segment.Start : TimeSpan.Zero;

            return segment.Start + (length * share);
        }

        return null;
    }

    /// <summary>
    /// Finds the phrase being said: the last phrase with text that has begun by the moment, so a pause keeps the phrase
    /// before it.
    /// </summary>
    /// <param name="transcript">The record.</param>
    /// <param name="position">The moment of the sound.</param>
    /// <returns>The index of the phrase, or <see langword="null"/> before the first phrase and in a record without text.</returns>
    public static int? SegmentAt(Transcript transcript, TimeSpan position)
    {
        ArgumentNullException.ThrowIfNull(transcript);

        int? found = null;
        for (var i = 0; i < transcript.Segments.Count; i++)
        {
            var segment = transcript.Segments[i];
            if (segment.Start > position)
            {
                break;
            }

            if (segment.Text.Trim().Length > 0)
            {
                found = i;
            }
        }

        return found;
    }
}
