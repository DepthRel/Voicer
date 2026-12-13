using FluentAssertions;
using Voicer.Core.Search;
using Voicer.Core.Transcripts;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of where the phrases of a record lie in its text and which of them is being said at a moment of its sound.
/// </summary>
public sealed class TranscriptLayoutTests
{
    /// <summary>
    /// Every phrase has its place in the text of the record; an empty one has none and takes no place.
    /// </summary>
    [Fact]
    public void Ranges_FollowTheTextOfTheRecord()
    {
        var transcript = Record((0, 2, " Привет мир"), (2, 4, "   "), (5, 7, "Как дела?"));

        var ranges = TranscriptLayout.Ranges(transcript);

        ranges.Should().HaveCount(3);
        ranges[0].Should().Be(new TextMark(0, 10));
        ranges[1].Should().BeNull();
        ranges[2].Should().Be(new TextMark(10 + Environment.NewLine.Length, 9));
        transcript.Text.Substring(ranges[2]!.Value.Start, 9).Should().Be("Как дела?");
    }

    /// <summary>
    /// The phrase being said is the last one that has begun; an empty phrase and a pause keep the one before.
    /// </summary>
    [Fact]
    public void SegmentAt_FindsThePhraseBeingSaid()
    {
        var transcript = Record((0, 2, "Раз."), (2, 4, " "), (5, 7, "Три."));

        TranscriptLayout.SegmentAt(transcript, TimeSpan.FromSeconds(0.5)).Should().Be(0);
        TranscriptLayout.SegmentAt(transcript, TimeSpan.FromSeconds(3)).Should().Be(0);
        TranscriptLayout.SegmentAt(transcript, TimeSpan.FromSeconds(4.5)).Should().Be(0);
        TranscriptLayout.SegmentAt(transcript, TimeSpan.FromSeconds(5)).Should().Be(2);
        TranscriptLayout.SegmentAt(transcript, TimeSpan.FromSeconds(99)).Should().Be(2);
    }

    /// <summary>
    /// Before the first phrase, and in a record without speech, no phrase is being said.
    /// </summary>
    [Fact]
    public void SegmentAt_BeforeTheFirstPhrase_IsNothing()
    {
        TranscriptLayout.SegmentAt(Record((1, 2, "Раз.")), TimeSpan.FromSeconds(0.5)).Should().BeNull();
        TranscriptLayout.SegmentAt(Record(), TimeSpan.Zero).Should().BeNull();
    }

    /// <summary>
    /// Without voices the text is a line per phrase with text, as it always was.
    /// </summary>
    [Fact]
    public void Compose_WithoutVoices_IsALinePerPhrase()
    {
        var transcript = Record((0, 2, " Раз. "), (2, 3, ""), (3, 4, "Два."));

        var layout = TranscriptLayout.Compose(transcript);

        layout.Text.Should().Be("Раз." + Environment.NewLine + "Два.");
        layout.Paragraphs.Should().Equal(new TranscriptParagraph(null, "Раз."), new TranscriptParagraph(null, "Два."));
    }

    /// <summary>
    /// With voices the phrases of one voice in a row make a paragraph under its name, a line each, and every phrase keeps
    /// its place.
    /// </summary>
    [Fact]
    public void Compose_WithVoices_MakesAParagraphPerTurn()
    {
        var transcript = Voiced(
            ["Voice 1", "Voice 2"],
            (0, 1, " Are you sure?", 0),
            (1, 2, " Really?", 0),
            (2, 3, "   ", 1),
            (3, 4, " Absolutely!", 1));

        var layout = TranscriptLayout.Compose(transcript);

        var expected = "[Voice 1]: Are you sure?" + Environment.NewLine + "Really?" + Environment.NewLine + "[Voice 2]: Absolutely!";
        layout.Text.Should().Be(expected);
        transcript.Text.Should().Be(expected);
        layout.Paragraphs.Should().Equal(
            new TranscriptParagraph("Voice 1", "Are you sure?" + Environment.NewLine + "Really?"),
            new TranscriptParagraph("Voice 2", "Absolutely!"));
        layout.Ranges[2].Should().BeNull();
        foreach (var (index, phrase) in new[] { (0, "Are you sure?"), (1, "Really?"), (3, "Absolutely!") })
        {
            var range = layout.Ranges[index]!.Value;
            layout.Text.Substring(range.Start, range.Length).Should().Be(phrase);
        }
    }

    /// <summary>
    /// Two voices with the same name are one speaker: their phrases in a row share a paragraph.
    /// </summary>
    [Fact]
    public void Compose_VoicesWithTheSameName_ShareAParagraph()
    {
        var transcript = Voiced(["Anna", "Anna"], (0, 1, "One.", 0), (1, 2, "Two.", 1));

        TranscriptLayout.Compose(transcript).Text.Should().Be("[Anna]: One." + Environment.NewLine + "Two.");
    }

    /// <summary>
    /// A phrase without a known voice in a record with voices stands in a paragraph of its own, without a name.
    /// </summary>
    [Fact]
    public void Compose_PhraseWithoutAVoice_HasNoName()
    {
        var transcript = Voiced(["Voice 1"], (0, 1, "One.", 0), (1, 2, "Two.", null), (2, 3, "Three.", 7));

        TranscriptLayout.Compose(transcript).Text.Should().Be("[Voice 1]: One." + Environment.NewLine + "Two." + Environment.NewLine + "Three.");
    }

    /// <summary>
    /// A word is said at its share of the phrase: the moment of its first letter, wherever in the word the place is.
    /// </summary>
    [Fact]
    public void MomentAt_TakesTheShareOfTheWordInItsPhrase()
    {
        // "Раз два три." lasts from 10 to 22 seconds; "три" starts at the 8th of its 12 characters.
        var transcript = Record((0, 2, "Привет."), (10, 22, "Раз два три."));
        var second = TranscriptLayout.Ranges(transcript)[1]!.Value;

        TranscriptLayout.MomentAt(transcript, second.Start).Should().Be(TimeSpan.FromSeconds(10));
        TranscriptLayout.MomentAt(transcript, second.Start + 8).Should().Be(TimeSpan.FromSeconds(18));
        TranscriptLayout.MomentAt(transcript, second.Start + 10).Should().Be(TimeSpan.FromSeconds(18));
        TranscriptLayout.MomentAt(transcript, 3).Should().Be(TimeSpan.Zero);
    }

    /// <summary>
    /// The name of a voice and the break between phrases lead to the beginning of the phrase after them; past the text
    /// there is no moment.
    /// </summary>
    [Fact]
    public void MomentAt_OutsideAPhrase_TakesTheNextOne()
    {
        var transcript = Voiced(["Anna", "Boris"], (1, 2, "One.", 0), (4, 6, "Two.", 1));
        var second = TranscriptLayout.Ranges(transcript)[1]!.Value;

        TranscriptLayout.MomentAt(transcript, 1).Should().Be(TimeSpan.FromSeconds(1));
        TranscriptLayout.MomentAt(transcript, second.Start - 3).Should().Be(TimeSpan.FromSeconds(4));
        TranscriptLayout.MomentAt(transcript, transcript.Text.Length).Should().BeNull();
    }

    /// <summary>
    /// Builds a record of phrases.
    /// </summary>
    /// <param name="phrases">The start and the end in seconds and the text of every phrase.</param>
    /// <returns>The record.</returns>
    private static Transcript Record(params (double Start, double End, string Text)[] phrases)
    {
        var segments = phrases.Select(p => new TranscriptSegment(TimeSpan.FromSeconds(p.Start), TimeSpan.FromSeconds(p.End), p.Text)).ToList();

        return new Transcript("talk.mp3", "Whisper Small", "CPU", "ru", DateTimeOffset.UnixEpoch, segments);
    }

    /// <summary>
    /// Builds a record of phrases said by voices.
    /// </summary>
    /// <param name="speakers">The names of the voices.</param>
    /// <param name="phrases">The start and the end in seconds, the text and the voice of every phrase.</param>
    /// <returns>The record.</returns>
    private static Transcript Voiced(string[] speakers, params (double Start, double End, string Text, int? Speaker)[] phrases)
    {
        var segments = phrases
            .Select(p => new TranscriptSegment(TimeSpan.FromSeconds(p.Start), TimeSpan.FromSeconds(p.End), p.Text, p.Speaker))
            .ToList();

        return new Transcript("talk.mp3", "Whisper Small", "CPU", "en", DateTimeOffset.UnixEpoch, segments) { Speakers = speakers };
    }
}
