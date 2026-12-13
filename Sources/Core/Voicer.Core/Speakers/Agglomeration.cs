namespace Voicer.Core.Speakers;

/// <summary>
/// Groups prints of voices from the bottom up: every print starts as a group, and the two closest groups are joined, again
/// and again. Two groups are as close as their prints are on average, pair by pair (average linkage), each print weighted
/// by how long its stretch lasts. Not the cosine of their means: the mean of a large group of several voices drifts to the
/// sound of the room and the microphone, which every voice shares, and two such groups would look alike. Each group remembers its closest neighbour, so a join costs a row of the
/// table, not the whole table.
/// </summary>
internal sealed class Agglomeration
{
    /// <summary>
    /// The weighted sum of the prints of every group.
    /// </summary>
    private readonly float[][] _sums;

    /// <summary>
    /// The weight of every group: how long its stretches last together.
    /// </summary>
    private readonly double[] _weights;

    /// <summary>
    /// Whether a group is still there; a joined group lives on in the one it joined.
    /// </summary>
    private readonly bool[] _alive;

    /// <summary>
    /// How close every two groups are: the mean cosine of their prints, pair by pair.
    /// </summary>
    private readonly double[][] _similarity;

    /// <summary>
    /// The closest neighbour of every group and how close it is.
    /// </summary>
    private readonly (int Index, double Similarity)[] _nearest;

    /// <summary>
    /// How many groups are left.
    /// </summary>
    private int _count;

    /// <summary>
    /// Initializes a new instance of the <see cref="Agglomeration"/> class with a group per print.
    /// </summary>
    /// <param name="vectors">The prints, of length one.</param>
    /// <param name="weights">How much each print counts.</param>
    public Agglomeration(IReadOnlyList<float[]> vectors, IReadOnlyList<double> weights)
    {
        var n = vectors.Count;
        _sums = new float[n][];
        _weights = new double[n];
        for (var i = 0; i < n; i++)
        {
            _sums[i] = new float[vectors[i].Length];
            _weights[i] = Math.Max(weights[i], 1e-3);
            SpeakerClustering.Add(_sums[i], vectors[i], (float)_weights[i]);
        }

        _alive = [.. Enumerable.Repeat(true, n)];
        _count = n;
        _similarity = new double[n][];
        for (var i = 0; i < n; i++)
        {
            _similarity[i] = new double[n];
            for (var j = 0; j < i; j++)
            {
                _similarity[i][j] = SpeakerClustering.Linkage(_sums[i], _weights[i], _sums[j], _weights[j]);
                _similarity[j][i] = _similarity[i][j];
            }
        }

        _nearest = new (int, double)[n];
        for (var i = 0; i < n; i++)
        {
            _nearest[i] = FindNearest(i);
        }
    }

    /// <summary>
    /// Joins the closest groups while they are at least this close.
    /// </summary>
    /// <param name="similarity">The least mean cosine of the prints of two groups that are joined.</param>
    public void MergeWhileCloser(double similarity)
    {
        while (_count > 1 && Best() is { } best && best.Similarity >= similarity)
        {
            Merge(best.A, best.B);
        }
    }

    /// <summary>
    /// Joins the closest groups until at most this many are left.
    /// </summary>
    /// <param name="count">The most groups left.</param>
    public void MergeDownTo(int count)
    {
        while (_count > Math.Max(1, count) && Best() is { } best)
        {
            Merge(best.A, best.B);
        }
    }

    /// <summary>
    /// Gives the mean print of every group left.
    /// </summary>
    /// <returns>The sums of the groups left, in the order of their first print.</returns>
    public IReadOnlyList<float[]> Centroids()
    {
        return [.. Enumerable.Range(0, _sums.Length).Where(i => _alive[i]).Select(i => _sums[i])];
    }

    /// <summary>
    /// Finds the two closest groups.
    /// </summary>
    /// <returns>The pair, or <see langword="null"/> when one group is left.</returns>
    private (int A, int B, double Similarity)? Best()
    {
        (int A, int B, double Similarity)? best = null;
        for (var i = 0; i < _sums.Length; i++)
        {
            if (_alive[i] && _nearest[i].Index >= 0 && (best is null || _nearest[i].Similarity > best.Value.Similarity))
            {
                best = (i, _nearest[i].Index, _nearest[i].Similarity);
            }
        }

        return best;
    }

    /// <summary>
    /// Joins group <paramref name="b"/> into group <paramref name="a"/> and brings the table and the neighbours up to date.
    /// </summary>
    /// <param name="a">The group that stays.</param>
    /// <param name="b">The group that joins it.</param>
    private void Merge(int a, int b)
    {
        for (var k = 0; k < _sums[a].Length; k++)
        {
            _sums[a][k] += _sums[b][k];
        }

        _weights[a] += _weights[b];

        _alive[b] = false;
        _count--;

        for (var i = 0; i < _sums.Length; i++)
        {
            if (_alive[i] && i != a)
            {
                _similarity[a][i] = SpeakerClustering.Linkage(_sums[a], _weights[a], _sums[i], _weights[i]);
                _similarity[i][a] = _similarity[a][i];
            }
        }

        for (var i = 0; i < _sums.Length; i++)
        {
            if (!_alive[i])
            {
                continue;
            }

            if (i == a || _nearest[i].Index == a || _nearest[i].Index == b)
            {
                _nearest[i] = FindNearest(i);
            }
            else if (_similarity[i][a] > _nearest[i].Similarity)
            {
                _nearest[i] = (a, _similarity[i][a]);
            }
        }
    }

    /// <summary>
    /// Finds the closest group left to a group.
    /// </summary>
    /// <param name="i">The group.</param>
    /// <returns>The closest group and how close it is; <c>-1</c> when it is alone.</returns>
    private (int Index, double Similarity) FindNearest(int i)
    {
        var best = (Index: -1, Similarity: double.MinValue);
        for (var j = 0; j < _sums.Length; j++)
        {
            if (j != i && _alive[j] && _similarity[i][j] > best.Similarity)
            {
                best = (j, _similarity[i][j]);
            }
        }

        return best;
    }
}
