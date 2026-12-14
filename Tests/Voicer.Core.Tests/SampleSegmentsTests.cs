using FluentAssertions;
using Voicer.Core.Synthesis;
using Voicer.Core.Transcripts;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of the choice of the speech of one voice for a sample: the longest pieces first, up to thirty seconds, none
/// shorter than a second, then in the order of time.
/// </summary>
public sealed class SampleSegmentsTests
{
    /// <summary>
    /// The longest pieces of the voice fill thirty seconds, the last one cut to fit, and come in the order of time.
    /// </summary>
    [Fact]
    public void Choose_TakesTheLongestPieces_UpToThirtySeconds()
    {
        TranscriptSegment[] segments =
        [
            Piece(0, 12, 0),
            Piece(12, 14, 1),
            Piece(14, 34, 0),
            Piece(40, 40.5, 0),
            Piece(50, 58, 0),
        ];

        var pieces = SampleSegments.Choose(segments, 0);

        pieces.Should().Equal(
            new SamplePiece(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(10)),
            new SamplePiece(TimeSpan.FromSeconds(14), TimeSpan.FromSeconds(34)));
        pieces.Sum(p => (p.End - p.Start).TotalSeconds).Should().Be(30);
    }

    /// <summary>
    /// A voice with nothing longer than a second gives nothing.
    /// </summary>
    [Fact]
    public void Choose_OfShortSpeechOnly_IsEmpty()
    {
        SampleSegments.Choose([Piece(0, 0.8, 2), Piece(5, 9, 1)], 2).Should().BeEmpty();
    }

    /// <summary>
    /// Creates a fragment of a voice.
    /// </summary>
    /// <param name="start">Where it starts, in seconds.</param>
    /// <param name="end">Where it ends, in seconds.</param>
    /// <param name="speaker">The voice.</param>
    /// <returns>The fragment.</returns>
    private static TranscriptSegment Piece(double start, double end, int speaker)
    {
        return new TranscriptSegment(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), "text", speaker);
    }
}
