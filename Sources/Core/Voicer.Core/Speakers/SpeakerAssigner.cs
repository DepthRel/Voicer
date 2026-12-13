using Voicer.Core.Transcripts;

namespace Voicer.Core.Speakers;

/// <summary>
/// Gives the recognized phrases of a sound their voices: the voice that speaks when a phrase is said, and when the voice
/// changes inside a phrase, the phrase is cut at the word where it changes.
/// </summary>
/// <remarks>
/// The voices are numbered in the order they first speak in the text (0, 1, 2…), whatever numbers the detector gave
/// them. A piece of a phrase shorter than <see cref="_shortestPiece"/> or of fewer than <see cref="MIN_WORDS"/> words
/// joins its neighbour: the moments of single words are rough (a word next to a pause cut out by the detector of speech can
/// seem to last many seconds), and a voice is not told by a word or two. A phrase that stays whole gets the voice most of
/// its words are said in. A phrase whose pieces carry no moments, or whose pieces do not make its text, gets the voice that speaks
/// longest over it.
/// </remarks>
public sealed class SpeakerAssigner
{
    /// <summary>
    /// The shortest piece of a phrase that may have a voice of its own.
    /// </summary>
    private static readonly TimeSpan _shortestPiece = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The fewest words of a piece of a phrase that may have a voice of its own.
    /// </summary>
    private const int MIN_WORDS = 3;

    /// <summary>
    /// The turns of the voices, in the order they begin.
    /// </summary>
    private readonly List<SpeakerTurn> _turns;

    /// <summary>
    /// The number of every voice in the text, by the number the detector gave it.
    /// </summary>
    private readonly Dictionary<int, int> _numbers = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerAssigner"/> class.
    /// </summary>
    /// <param name="turns">The turns of the voices the detector found, in any order; empty ones are left out.</param>
    public SpeakerAssigner(IReadOnlyList<SpeakerTurn> turns)
    {
        ArgumentNullException.ThrowIfNull(turns);

        _turns = [.. turns.Where(t => t.End > t.Start).OrderBy(t => t.Start)];
    }

    /// <summary>
    /// Gets how many voices the phrases given so far have.
    /// </summary>
    public int Count => _numbers.Count;

    /// <summary>
    /// Gives a phrase its voice, cutting it where the voice changes.
    /// </summary>
    /// <param name="segment">The phrase, in the moments of the original sound.</param>
    /// <param name="tokens">The pieces of its text with their moments in the original sound, in order; may be empty.</param>
    /// <returns>
    /// The phrase, or its pieces, each with its voice; the phrase as it is when the detector found no voice at all.
    /// </returns>
    public IReadOnlyList<TranscriptSegment> Assign(TranscriptSegment segment, IReadOnlyList<TimedToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(tokens);

        if (_turns.Count == 0)
        {
            return [segment];
        }

        var timed = tokens.Where(t => t.Text.Length > 0 && t.End >= t.Start).ToList();
        if (timed.Count == 0 || !string.Equals(string.Concat(timed.Select(t => t.Text)).Trim(), segment.Text.Trim(), StringComparison.Ordinal))
        {
            return [segment with { Speaker = Number(SpeakerOver(segment.Start, segment.End)) }];
        }

        var pieces = Split(timed);
        var mostWords = pieces.GroupBy(p => p.Speaker).MaxBy(g => g.Sum(p => p.Words))!.Key;
        JoinShort(pieces);
        JoinAlike(pieces);

        if (pieces.Count == 1)
        {
            return [segment with { Speaker = Number(mostWords) }];
        }

        var result = new List<TranscriptSegment>(pieces.Count);
        var previousEnd = segment.Start;
        for (var i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            var start = i == 0 ? segment.Start : Clamp(piece.Tokens[0].Start, previousEnd, segment.End);
            var end = i == pieces.Count - 1 ? segment.End : Clamp(piece.Tokens[^1].End, start, segment.End);
            result.Add(new TranscriptSegment(start, end, string.Concat(piece.Tokens.Select(t => t.Text)), Number(piece.Speaker)));
            previousEnd = end;
        }

        return result;
    }

    /// <summary>
    /// Cuts the pieces of a phrase into runs of one voice; a run changes only where a word begins.
    /// </summary>
    /// <param name="tokens">The pieces of the phrase.</param>
    /// <returns>The runs, in order.</returns>
    private List<Piece> Split(List<TimedToken> tokens)
    {
        var pieces = new List<Piece>();
        foreach (var token in tokens)
        {
            var speaker = SpeakerAt(token.Start + ((token.End - token.Start) / 2));
            if (pieces.Count == 0 || (speaker != pieces[^1].Speaker && char.IsWhiteSpace(token.Text[0])))
            {
                pieces.Add(new Piece(speaker, [token]));
            }
            else
            {
                pieces[^1].Tokens.Add(token);
            }
        }

        return pieces;
    }

    /// <summary>
    /// Joins the runs too short for a voice of their own (shorter than <see cref="_shortestPiece"/> or of fewer than
    /// <see cref="MIN_WORDS"/> words) to their neighbours: the shortest first, each to the neighbour with more words,
    /// whose voice it takes; neighbours of one voice then become one run.
    /// </summary>
    /// <param name="pieces">The runs; changed in place.</param>
    private static void JoinShort(List<Piece> pieces)
    {
        while (pieces.Count > 1)
        {
            var shortest = pieces
                .Select((piece, index) => (piece, index))
                .Where(p => p.piece.Duration < _shortestPiece || p.piece.Words < MIN_WORDS)
                .OrderBy(p => p.piece.Words)
                .ThenBy(p => p.piece.Duration)
                .Select(p => (int?)p.index)
                .FirstOrDefault();
            if (shortest is not { } index)
            {
                return;
            }

            var before = index > 0 ? pieces[index - 1] : null;
            var after = index < pieces.Count - 1 ? pieces[index + 1] : null;
            if (before is not null && (after is null || before.Words >= after.Words))
            {
                before.Tokens.AddRange(pieces[index].Tokens);
            }
            else
            {
                after!.Tokens.InsertRange(0, pieces[index].Tokens);
            }

            pieces.RemoveAt(index);
            JoinAlike(pieces);
        }
    }

    /// <summary>
    /// Joins the runs of one voice that follow each other.
    /// </summary>
    /// <param name="pieces">The runs; changed in place.</param>
    private static void JoinAlike(List<Piece> pieces)
    {
        for (var i = pieces.Count - 1; i > 0; i--)
        {
            if (pieces[i].Speaker == pieces[i - 1].Speaker)
            {
                pieces[i - 1].Tokens.AddRange(pieces[i].Tokens);
                pieces.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Finds the voice that speaks at a moment: the one that began last among those speaking then, or the nearest one
    /// when nobody speaks.
    /// </summary>
    /// <param name="moment">The moment, in the original sound.</param>
    /// <returns>The number the detector gave the voice.</returns>
    private int SpeakerAt(TimeSpan moment)
    {
        SpeakerTurn? speaking = null;
        foreach (var turn in _turns)
        {
            if (turn.Start > moment)
            {
                break;
            }

            if (turn.End > moment)
            {
                speaking = turn;
            }
        }

        return speaking?.Speaker ?? _turns.MinBy(t => Distance(t, moment))!.Speaker;
    }

    /// <summary>
    /// Finds the voice that speaks longest over a stretch, or the one nearest to its middle when nobody speaks then.
    /// </summary>
    /// <param name="start">Where the stretch begins.</param>
    /// <param name="end">Where the stretch ends.</param>
    /// <returns>The number the detector gave the voice.</returns>
    private int SpeakerOver(TimeSpan start, TimeSpan end)
    {
        var longest = _turns
            .GroupBy(t => t.Speaker)
            .Select(g => (Speaker: g.Key, Time: g.Sum(t => Overlap(t, start, end).Ticks)))
            .Where(s => s.Time > 0)
            .OrderByDescending(s => s.Time)
            .ThenBy(s => s.Speaker)
            .FirstOrDefault();

        return longest.Time > 0 ? longest.Speaker : SpeakerAt(start + ((end - start) / 2));
    }

    /// <summary>
    /// Gives the voice the detector numbered its number in the text, the next free one when it speaks for the first time.
    /// </summary>
    /// <param name="speaker">The number the detector gave the voice.</param>
    /// <returns>The number of the voice in the text.</returns>
    private int Number(int speaker)
    {
        if (!_numbers.TryGetValue(speaker, out var number))
        {
            number = _numbers.Count;
            _numbers[speaker] = number;
        }

        return number;
    }

    /// <summary>
    /// Measures how far a moment lies from a turn.
    /// </summary>
    /// <param name="turn">The turn.</param>
    /// <param name="moment">The moment.</param>
    /// <returns>Zero inside the turn, otherwise the time to its nearer end.</returns>
    private static TimeSpan Distance(SpeakerTurn turn, TimeSpan moment)
    {
        if (moment < turn.Start)
        {
            return turn.Start - moment;
        }

        return moment > turn.End ? moment - turn.End : TimeSpan.Zero;
    }

    /// <summary>
    /// Measures how long a turn and a stretch go together.
    /// </summary>
    /// <param name="turn">The turn.</param>
    /// <param name="start">Where the stretch begins.</param>
    /// <param name="end">Where the stretch ends.</param>
    /// <returns>The time they share, zero when they do not meet.</returns>
    private static TimeSpan Overlap(SpeakerTurn turn, TimeSpan start, TimeSpan end)
    {
        var from = turn.Start > start ? turn.Start : start;
        var to = turn.End < end ? turn.End : end;

        return to > from ? to - from : TimeSpan.Zero;
    }

    /// <summary>
    /// Keeps a moment between two others.
    /// </summary>
    /// <param name="moment">The moment.</param>
    /// <param name="min">The earliest moment allowed.</param>
    /// <param name="max">The latest moment allowed.</param>
    /// <returns>The moment, moved inside the bounds when it lies outside.</returns>
    private static TimeSpan Clamp(TimeSpan moment, TimeSpan min, TimeSpan max)
    {
        if (max < min)
        {
            return min;
        }

        return moment < min ? min : moment > max ? max : moment;
    }

    /// <summary>
    /// A run of the pieces of a phrase said by one voice.
    /// </summary>
    /// <param name="Speaker">The number the detector gave the voice.</param>
    /// <param name="Tokens">The pieces, in order.</param>
    private sealed record Piece(int Speaker, List<TimedToken> Tokens)
    {
        /// <summary>
        /// Gets how long the run is said.
        /// </summary>
        public TimeSpan Duration => Tokens[^1].End - Tokens[0].Start;

        /// <summary>
        /// Gets how many words the piece has: a token that begins with a space begins a word, and so does the first one.
        /// </summary>
        public int Words => 1 + Tokens.Skip(1).Count(t => char.IsWhiteSpace(t.Text[0]));
    }
}
