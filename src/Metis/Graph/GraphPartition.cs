namespace Metis;

/// <summary>The result of partitioning a <see cref="MetisGraph"/>.</summary>
public sealed class GraphPartition
{
    private readonly int[] _parts;

    internal GraphPartition(int partCount, long objectiveValue, long edgeCut, int seed, int[] parts)
    {
        PartCount = partCount;
        ObjectiveValue = objectiveValue;
        EdgeCut = edgeCut;
        Seed = seed;
        _parts = parts;
    }

    /// <summary>Number of parts that were requested. Some may be empty on very small graphs.</summary>
    public int PartCount { get; }

    /// <summary>
    /// The value METIS minimized: the edge cut, or the total communication volume when
    /// <see cref="PartitionOptions.Objective"/> is <see cref="PartitionObjective.CommunicationVolume"/>.
    /// </summary>
    public long ObjectiveValue { get; }

    /// <summary>Total weight of the edges whose ends are in different parts.</summary>
    public long EdgeCut { get; }

    /// <summary>
    /// The seed that gave this partition: <see cref="PartitionOptions.Seed"/>, or the METIS default if it was not
    /// set. After trying many seeds with <see cref="MetisGraph.PartitionKwayBestOf"/> or
    /// <see cref="MetisGraph.PartitionRecursiveBestOf"/>, it is the one that won.
    /// </summary>
    public int Seed { get; }

    /// <summary>The part of each vertex, a number from 0 to <see cref="PartCount"/> - 1.</summary>
    public ReadOnlySpan<int> Parts => _parts;

    /// <summary>The part of a vertex.</summary>
    public int this[int vertex] => _parts[vertex];

    /// <summary>Returns a copy of <see cref="Parts"/> as an array.</summary>
    public int[] ToArray() => (int[])_parts.Clone();

    /// <summary>Returns the number of vertices in each part.</summary>
    public int[] GetPartSizes()
    {
        var sizes = new int[PartCount];
        foreach (int p in _parts)
        {
            sizes[p]++;
        }

        return sizes;
    }

    /// <summary>Returns the vertices of each part, in ascending order.</summary>
    public int[][] GetVerticesByPart()
    {
        var sizes = GetPartSizes();
        var result = new int[PartCount][];
        for (int p = 0; p < PartCount; p++)
        {
            result[p] = new int[sizes[p]];
        }

        var fill = new int[PartCount];
        for (int v = 0; v < _parts.Length; v++)
        {
            int p = _parts[v];
            result[p][fill[p]++] = v;
        }

        return result;
    }
}
