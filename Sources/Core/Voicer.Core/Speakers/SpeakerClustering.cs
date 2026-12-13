namespace Voicer.Core.Speakers;

/// <summary>
/// Tells the voices of a sound apart from the prints of its stretches. The prints of the longer stretches are grouped by
/// how close each group is on average, not by its farthest pair, so a voice that sounds a little different now and then
/// is not cut into many voices; the short stretches, whose prints are noisy, only join the group they are closest to.
/// Without a count chosen by the user, at most <see cref="MAX_AUTO_SPEAKERS"/> voices are found, and a voice that speaks
/// very little is taken for a part of the voice it is closest to.
/// </summary>
public static class SpeakerClustering
{
    /// <summary>
    /// The most voices found without a count chosen by the user.
    /// </summary>
    public const int MAX_AUTO_SPEAKERS = 10;

    /// <summary>
    /// How close two groups must be, as the mean cosine of their prints pair by pair, to be one voice. Measured on recordings
    /// in several languages, prints of one voice lie at 0.7 in the middle and above 0.38 nearly always, prints of two
    /// voices at 0.1 in the middle and below 0.32 nearly always.
    /// </summary>
    private const double MERGE_SIMILARITY = 0.4;

    /// <summary>
    /// The shortest stretch whose print is trusted to start or join a group by itself.
    /// </summary>
    private static readonly TimeSpan _reliable = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The least speech of a voice found without a count chosen by the user; less is taken for noise of another voice.
    /// </summary>
    private static readonly TimeSpan _minVoice = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The least share of all speech of a voice found without a count chosen by the user.
    /// </summary>
    private const double MIN_VOICE_SHARE = 0.01;

    /// <summary>
    /// The most rounds of giving the prints to the closest voices and joining close voices; it settles in a few.
    /// </summary>
    private const int MAX_ROUNDS = 50;

    /// <summary>
    /// Gives every stretch its voice.
    /// </summary>
    /// <param name="stretches">The stretches of the sound, with their prints where they have one.</param>
    /// <param name="count">How many voices there are, or <c>0</c> to find it out.</param>
    /// <returns>The stretches with their voices, numbered from <c>0</c> in the order they first speak, in time order.</returns>
    public static IReadOnlyList<SpeakerTurn> Assign(IReadOnlyList<VoicePrint> stretches, int count)
    {
        ArgumentNullException.ThrowIfNull(stretches);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var ordered = stretches.Where(s => s.End > s.Start).OrderBy(s => s.Start).ToList();
        var printed = ordered.Where(s => s.Vector is { Length: > 0 }).ToList();
        if (printed.Count == 0)
        {
            return [.. ordered.Select(s => new SpeakerTurn(s.Start, s.End, 0))];
        }

        var vectors = printed.Select(s => Normalized(s.Vector!)).ToList();
        var labels = GroupPrints(printed, vectors, count);

        var turns = new List<SpeakerTurn>(ordered.Count);
        foreach (var stretch in ordered)
        {
            var index = printed.IndexOf(stretch);
            var speaker = index >= 0 ? labels[index] : labels[Nearest(printed, stretch)];
            turns.Add(new SpeakerTurn(stretch.Start, stretch.End, speaker));
        }

        return Renumber(turns);
    }

    /// <summary>
    /// Groups the printed stretches into voices.
    /// </summary>
    /// <param name="printed">The stretches that have a print, in time order.</param>
    /// <param name="vectors">Their prints, of length one.</param>
    /// <param name="count">How many voices there are, or <c>0</c> to find it out.</param>
    /// <returns>The voice of every printed stretch.</returns>
    private static int[] GroupPrints(List<VoicePrint> printed, List<float[]> vectors, int count)
    {
        var reliable = Enumerable.Range(0, printed.Count).Where(i => printed[i].Duration >= _reliable).ToList();
        if (reliable.Count < 2)
        {
            reliable = [.. Enumerable.Range(0, printed.Count)];
        }

        var groups = new Agglomeration([.. reliable.Select(i => vectors[i])], [.. reliable.Select(i => printed[i].Duration.TotalSeconds)]);
        if (count > 0)
        {
            groups.MergeDownTo(count);
        }
        else
        {
            groups.MergeWhileCloser(MERGE_SIMILARITY);

            // Prints of one voice in noise may each be too far from the others to be joined; joined into larger groups,
            // their means come close, and the groups of one voice are joined after all.
            groups.MergeDownTo(MAX_AUTO_SPEAKERS);
            groups.MergeWhileCloser(MERGE_SIMILARITY);
        }

        // The groups of the trusted prints only start the voices. Every print then goes to the voice whose mean is closest,
        // the means are taken again over all prints, and, without a chosen count, two voices whose means are close are
        // joined; again, until nothing changes. A small group of noisy prints of one voice has a poor mean at first and
        // stays apart; once its mean is taken over all the prints that are closest to it, it comes close and is joined.
        var labels = Label(groups.Centroids().Select((c, i) => (i, c)).ToDictionary(p => p.i, p => p.c), vectors, printed, reliable);
        for (var round = 0; round < MAX_ROUNDS; round++)
        {
            var sums = Sums(labels, vectors, printed);
            if (count == 0 && ClosestPair(sums) is { } pair && pair.Similarity >= MERGE_SIMILARITY)
            {
                Relabel(labels, pair.B, pair.A);

                continue;
            }

            var next = Label(sums.ToDictionary(p => p.Key, p => p.Value.Sum), vectors, printed, reliable);
            if (next.SequenceEqual(labels))
            {
                break;
            }

            labels = next;
        }

        if (count == 0)
        {
            AbsorbMinorVoices(labels, vectors, printed);
        }

        return labels;
    }

    /// <summary>
    /// Gives every print the voice whose mean is closest. A short print close to none of them is noise: it takes the voice
    /// of the trusted stretch nearest in time.
    /// </summary>
    /// <param name="sums">The weighted sums of the prints of every voice.</param>
    /// <param name="vectors">The prints, of length one.</param>
    /// <param name="printed">The printed stretches.</param>
    /// <param name="reliable">The indexes of the trusted prints.</param>
    /// <returns>The voice of every print.</returns>
    private static int[] Label(Dictionary<int, float[]> sums, List<float[]> vectors, List<VoicePrint> printed, List<int> reliable)
    {
        var labels = new int[vectors.Count];
        var similarities = new double[vectors.Count];
        for (var i = 0; i < vectors.Count; i++)
        {
            (labels[i], similarities[i]) = sums.Select(p => (p.Key, Cosine(p.Value, vectors[i]))).MaxBy(p => p.Item2);
        }

        var trusted = reliable.Select(i => printed[i]).ToList();
        for (var i = 0; i < labels.Length; i++)
        {
            if (printed[i].Duration < _reliable && similarities[i] < MERGE_SIMILARITY)
            {
                labels[i] = labels[reliable[Nearest(trusted, printed[i])]];
            }
        }

        return labels;
    }

    /// <summary>
    /// Adds up the prints of every voice, each weighted by how long its stretch lasts.
    /// </summary>
    /// <param name="labels">The voice of every print.</param>
    /// <param name="vectors">The prints, of length one.</param>
    /// <param name="printed">The printed stretches.</param>
    /// <returns>The sum and the weight (the seconds of speech) of every voice that has a print.</returns>
    private static Dictionary<int, (float[] Sum, double Weight)> Sums(int[] labels, List<float[]> vectors, List<VoicePrint> printed)
    {
        var sums = new Dictionary<int, (float[] Sum, double Weight)>();
        for (var i = 0; i < labels.Length; i++)
        {
            var seconds = printed[i].Duration.TotalSeconds;
            var (sum, weight) = sums.TryGetValue(labels[i], out var known) ? known : (new float[vectors[i].Length], 0);
            Add(sum, vectors[i], (float)seconds);
            sums[labels[i]] = (sum, weight + seconds);
        }

        return sums;
    }

    /// <summary>
    /// Finds the two closest voices, by the mean cosine of their prints pair by pair.
    /// </summary>
    /// <param name="sums">The sums and weights of the voices.</param>
    /// <returns>The pair, or <see langword="null"/> when there is one voice.</returns>
    private static (int A, int B, double Similarity)? ClosestPair(Dictionary<int, (float[] Sum, double Weight)> sums)
    {
        (int A, int B, double Similarity)? best = null;
        var keys = sums.Keys.Order().ToList();
        for (var i = 0; i < keys.Count; i++)
        {
            for (var j = i + 1; j < keys.Count; j++)
            {
                var (a, b) = (sums[keys[i]], sums[keys[j]]);
                var similarity = Linkage(a.Sum, a.Weight, b.Sum, b.Weight);
                if (best is null || similarity > best.Value.Similarity)
                {
                    best = (keys[i], keys[j], similarity);
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Gives the prints of one voice to another.
    /// </summary>
    /// <param name="labels">The voice of every print; changed in place.</param>
    /// <param name="from">The voice that goes.</param>
    /// <param name="to">The voice that takes its prints.</param>
    private static void Relabel(int[] labels, int from, int to)
    {
        for (var i = 0; i < labels.Length; i++)
        {
            if (labels[i] == from)
            {
                labels[i] = to;
            }
        }
    }

    /// <summary>
    /// Takes a voice that speaks too little for a voice of its own into the voice it is closest to, the least speaking
    /// first, until every voice left speaks enough or one voice is left.
    /// </summary>
    /// <param name="labels">The voice of every print; changed in place.</param>
    /// <param name="vectors">The prints, of length one.</param>
    /// <param name="printed">The printed stretches.</param>
    private static void AbsorbMinorVoices(int[] labels, List<float[]> vectors, List<VoicePrint> printed)
    {
        var total = printed.Sum(s => s.Duration.TotalSeconds);
        var least = Math.Max(_minVoice.TotalSeconds, MIN_VOICE_SHARE * total);

        while (true)
        {
            var sums = Sums(labels, vectors, printed);
            if (sums.Count < 2)
            {
                return;
            }

            var minor = sums.MinBy(p => p.Value.Weight).Key;
            if (sums[minor].Weight >= least)
            {
                return;
            }

            var target = sums.Keys.Where(k => k != minor)
                .MaxBy(k => Linkage(sums[k].Sum, sums[k].Weight, sums[minor].Sum, sums[minor].Weight));
            Relabel(labels, minor, target);
        }
    }

    /// <summary>
    /// Finds the printed stretch nearest in time to a stretch: one that overlaps it, else the one with the shortest gap.
    /// </summary>
    /// <param name="printed">The printed stretches.</param>
    /// <param name="stretch">The stretch.</param>
    /// <returns>The index of the nearest printed stretch.</returns>
    private static int Nearest(List<VoicePrint> printed, VoicePrint stretch)
    {
        var best = 0;
        var bestGap = TimeSpan.MaxValue;
        for (var i = 0; i < printed.Count; i++)
        {
            var gap = printed[i].End < stretch.Start
                ? stretch.Start - printed[i].End
                : printed[i].Start > stretch.End ? printed[i].Start - stretch.End : TimeSpan.Zero;
            if (gap < bestGap)
            {
                best = i;
                bestGap = gap;
            }
        }

        return best;
    }

    /// <summary>
    /// Numbers the voices from <c>0</c> in the order they first speak.
    /// </summary>
    /// <param name="turns">The turns in time order.</param>
    /// <returns>The turns with the new numbers.</returns>
    private static List<SpeakerTurn> Renumber(List<SpeakerTurn> turns)
    {
        var numbers = new Dictionary<int, int>();

        return
        [
            .. turns.Select(t =>
            {
                if (!numbers.TryGetValue(t.Speaker, out var number))
                {
                    number = numbers.Count;
                    numbers[t.Speaker] = number;
                }

                return t with { Speaker = number };
            }),
        ];
    }

    /// <summary>
    /// Gives a copy of a vector of length one; a vector of zeros stays as it is.
    /// </summary>
    /// <param name="vector">The vector.</param>
    /// <returns>The copy.</returns>
    private static float[] Normalized(float[] vector)
    {
        var length = Math.Sqrt(vector.Sum(x => (double)x * x));
        var copy = new float[vector.Length];
        for (var i = 0; i < vector.Length; i++)
        {
            copy[i] = length > 0 ? (float)(vector[i] / length) : 0;
        }

        return copy;
    }

    /// <summary>
    /// Adds a weighted vector to a sum.
    /// </summary>
    /// <param name="sum">The sum; changed in place.</param>
    /// <param name="vector">The vector.</param>
    /// <param name="weight">Its weight.</param>
    internal static void Add(float[] sum, float[] vector, float weight)
    {
        for (var i = 0; i < sum.Length && i < vector.Length; i++)
        {
            sum[i] += vector[i] * weight;
        }
    }

    /// <summary>
    /// Measures how close two groups of prints are: the mean cosine of their prints, pair by pair, each weighted by its
    /// seconds. For prints of length one it is the dot product of the weighted sums over the product of the weights.
    /// </summary>
    /// <param name="sumA">The weighted sum of the prints of the first group.</param>
    /// <param name="weightA">The weight of the first group.</param>
    /// <param name="sumB">The weighted sum of the prints of the second group.</param>
    /// <param name="weightB">The weight of the second group.</param>
    /// <returns>The mean cosine, from -1 to 1; <c>0</c> for a group without weight.</returns>
    internal static double Linkage(float[] sumA, double weightA, float[] sumB, double weightB)
    {
        double dot = 0;
        for (var i = 0; i < sumA.Length && i < sumB.Length; i++)
        {
            dot += (double)sumA[i] * sumB[i];
        }

        return weightA > 0 && weightB > 0 ? dot / (weightA * weightB) : 0;
    }

    /// <summary>
    /// Measures the cosine of two vectors.
    /// </summary>
    /// <param name="a">The first vector.</param>
    /// <param name="b">The second vector.</param>
    /// <returns>The cosine, from -1 to 1; <c>0</c> for a vector of zeros.</returns>
    internal static double Cosine(float[] a, float[] b)
    {
        double dot = 0;
        double aa = 0;
        double bb = 0;
        for (var i = 0; i < a.Length && i < b.Length; i++)
        {
            dot += (double)a[i] * b[i];
            aa += (double)a[i] * a[i];
            bb += (double)b[i] * b[i];
        }

        return aa > 0 && bb > 0 ? dot / Math.Sqrt(aa * bb) : 0;
    }
}
