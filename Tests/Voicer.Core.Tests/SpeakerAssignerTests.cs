using FluentAssertions;
using Voicer.Core.Speakers;
using Voicer.Core.Transcripts;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of how the recognized phrases get their voices.
/// </summary>
public sealed class SpeakerAssignerTests
{
    /// <summary>
    /// Without any turn of a voice a phrase stays as it is, without a voice.
    /// </summary>
    [Fact]
    public void Assign_WithoutTurns_KeepsThePhrase()
    {
        var assigner = new SpeakerAssigner([]);
        var phrase = Phrase(0, 2, " Hello there");

        assigner.Assign(phrase, [Token(0, 1, " Hello"), Token(1, 2, " there")]).Should().Equal(phrase);
        assigner.Count.Should().Be(0);
    }

    /// <summary>
    /// A phrase said by one voice gets that voice whole, numbered from zero whatever the detector called it.
    /// </summary>
    [Fact]
    public void Assign_OneVoice_GivesTheWholePhrase()
    {
        var assigner = new SpeakerAssigner([Turn(0, 5, 3)]);

        var pieces = assigner.Assign(Phrase(1, 3, " Hello there"), [Token(1, 2, " Hello"), Token(2, 3, " there")]);

        pieces.Should().Equal(Phrase(1, 3, " Hello there", 0));
        assigner.Count.Should().Be(1);
    }

    /// <summary>
    /// A phrase where the voice changes is cut at the word where it changes, and the voices are numbered in the order they
    /// first speak.
    /// </summary>
    [Fact]
    public void Assign_VoiceChanges_CutsAtTheWord()
    {
        var assigner = new SpeakerAssigner([Turn(2, 4, 5), Turn(0, 2, 9)]);
        var tokens = new[]
        {
            Token(0, 0.6, " Are"), Token(0.6, 1.2, " you"), Token(1.2, 1.8, " sure"), Token(1.8, 1.9, "?"),
            Token(2.1, 3.0, " Absolutely"), Token(3.0, 3.2, " I"), Token(3.2, 3.5, " am"), Token(3.5, 3.6, "!"),
        };

        var pieces = assigner.Assign(Phrase(0, 4, " Are you sure? Absolutely I am!"), tokens);

        pieces.Should().Equal(Phrase(0, 1.9, " Are you sure?", 0), Phrase(2.1, 4, " Absolutely I am!", 1));
        assigner.Count.Should().Be(2);
    }

    /// <summary>
    /// A voice that changes inside a word does not cut it: the part of the word stays with its beginning.
    /// </summary>
    [Fact]
    public void Assign_ChangeInsideAWord_DoesNotCutIt()
    {
        var assigner = new SpeakerAssigner([Turn(0, 1.5, 0), Turn(1.5, 4, 1)]);
        var tokens = new[]
        {
            Token(0, 0.4, " We"), Token(0.4, 0.8, " said"), Token(0.8, 1.3, " abso"), Token(1.3, 2, "lutely"),
            Token(2, 2.6, " yes"), Token(2.6, 3.2, " we"), Token(3.2, 4, " did"),
        };

        var pieces = assigner.Assign(Phrase(0, 4, " We said absolutely yes we did"), tokens);

        pieces.Should().Equal(Phrase(0, 2, " We said absolutely", 0), Phrase(2, 4, " yes we did", 1));
    }

    /// <summary>
    /// A piece of another voice shorter than the shortest allowed joins its neighbour.
    /// </summary>
    [Fact]
    public void Assign_ShortPiece_JoinsItsNeighbour()
    {
        var assigner = new SpeakerAssigner([Turn(0, 1, 0), Turn(1, 1.2, 1), Turn(1.2, 3, 0)]);
        var tokens = new[] { Token(0, 1, " One"), Token(1, 1.2, " two"), Token(1.2, 3, " three") };

        var pieces = assigner.Assign(Phrase(0, 3, " One two three"), tokens);

        pieces.Should().Equal(Phrase(0, 3, " One two three", 0));
        assigner.Count.Should().Be(1);
    }

    /// <summary>
    /// Words of other voices scattered through a phrase do not cut it into a word each: the rough moments of single words
    /// (one seeming to last many seconds) are not trusted, and the phrase gets the voice most of its words are said in.
    /// </summary>
    [Fact]
    public void Assign_ScatteredWords_KeepThePhraseWhole()
    {
        var assigner = new SpeakerAssigner([Turn(0, 1, 0), Turn(1, 22, 1), Turn(22, 23, 0), Turn(23, 24, 1), Turn(24, 26, 1)]);
        var tokens = new[]
        {
            Token(0, 0.5, " and"), Token(1, 22, " she"), Token(22, 22.5, " said"), Token(23, 24, " that"), Token(24, 25, " it"),
            Token(25, 26, " works"),
        };

        var pieces = assigner.Assign(Phrase(0, 26, " and she said that it works"), tokens);

        pieces.Should().Equal(Phrase(0, 26, " and she said that it works", 0));
        assigner.Count.Should().Be(1);
    }

    /// <summary>
    /// A phrase without moments of its pieces gets the voice that speaks longest over it.
    /// </summary>
    [Fact]
    public void Assign_WithoutTokens_TakesTheLongestVoice()
    {
        var assigner = new SpeakerAssigner([Turn(0, 1, 4), Turn(1, 4, 7)]);

        assigner.Assign(Phrase(0, 3, " Hello"), []).Should().Equal(Phrase(0, 3, " Hello", 0));
    }

    /// <summary>
    /// Pieces that do not make the text of the phrase are not trusted: the phrase is given whole.
    /// </summary>
    [Fact]
    public void Assign_TokensDoNotMakeTheText_GivesThePhraseWhole()
    {
        var assigner = new SpeakerAssigner([Turn(0, 1, 0), Turn(1, 4, 1)]);

        var pieces = assigner.Assign(Phrase(0, 3, " Hello world"), [Token(0, 1, " Bye"), Token(1, 3, " world")]);

        pieces.Should().Equal(Phrase(0, 3, " Hello world", 0));
    }

    /// <summary>
    /// A phrase in a pause between the turns gets the nearest voice.
    /// </summary>
    [Fact]
    public void Assign_InAPause_TakesTheNearestVoice()
    {
        var assigner = new SpeakerAssigner([Turn(0, 1, 0), Turn(5, 6, 1)]);

        assigner.Assign(Phrase(4, 4.5, " Hm"), [Token(4, 4.5, " Hm")]).Should().Equal(Phrase(4, 4.5, " Hm", 0));
    }

    /// <summary>
    /// Builds a phrase.
    /// </summary>
    /// <param name="start">Where it begins, in seconds.</param>
    /// <param name="end">Where it ends, in seconds.</param>
    /// <param name="text">Its text.</param>
    /// <param name="speaker">Its voice.</param>
    /// <returns>The phrase.</returns>
    private static TranscriptSegment Phrase(double start, double end, string text, int? speaker = null)
    {
        return new TranscriptSegment(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), text, speaker);
    }

    /// <summary>
    /// Builds a piece of a phrase.
    /// </summary>
    /// <param name="start">Where it begins, in seconds.</param>
    /// <param name="end">Where it ends, in seconds.</param>
    /// <param name="text">Its text.</param>
    /// <returns>The piece.</returns>
    private static TimedToken Token(double start, double end, string text)
    {
        return new TimedToken(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), text);
    }

    /// <summary>
    /// Builds a turn of a voice.
    /// </summary>
    /// <param name="start">Where it begins, in seconds.</param>
    /// <param name="end">Where it ends, in seconds.</param>
    /// <param name="speaker">The number the detector gave the voice.</param>
    /// <returns>The turn.</returns>
    private static SpeakerTurn Turn(double start, double end, int speaker)
    {
        return new SpeakerTurn(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), speaker);
    }
}
