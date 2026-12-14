using Voicer.Core.Transcripts;

namespace Voicer.Core.Synthesis;

/// <summary>
/// Chooses the speech of one voice of a record for a sample of the voice library: the longest fragments first, so the
/// sample holds whole phrases, up to the longest sample, then joined in the order of time.
/// </summary>
public static class SampleSegments
{
    /// <summary>
    /// The shortest fragment worth taking: shorter ones are mostly a word or a sound.
    /// </summary>
    private static readonly TimeSpan _shortest = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The longest sample the voice models read.
    /// </summary>
    private static readonly TimeSpan _longest = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Chooses the pieces of a voice.
    /// </summary>
    /// <param name="segments">The fragments of the record.</param>
    /// <param name="speaker">The number of the voice.</param>
    /// <returns>The pieces in the order of time; empty when the voice says nothing long enough.</returns>
    public static IReadOnlyList<SamplePiece> Choose(IEnumerable<TranscriptSegment> segments, int speaker)
    {
        ArgumentNullException.ThrowIfNull(segments);

        var chosen = new List<SamplePiece>();
        var total = TimeSpan.Zero;
        var candidates = segments
            .Where(s => s.Speaker == speaker && s.End - s.Start >= _shortest)
            .OrderByDescending(s => s.End - s.Start)
            .ThenBy(s => s.Start);
        foreach (var segment in candidates)
        {
            var left = _longest - total;
            if (left < _shortest)
            {
                break;
            }

            var length = segment.End - segment.Start;
            var end = length > left ? segment.Start + left : segment.End;
            chosen.Add(new SamplePiece(segment.Start, end));
            total += end - segment.Start;
        }

        return [.. chosen.OrderBy(p => p.Start)];
    }
}
