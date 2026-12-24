namespace Metis;

/// <summary>A partition of a QuikGraph graph, computed by <see cref="MetisGraph{TVertex}"/>.</summary>
/// <typeparam name="TVertex">The vertex type of the QuikGraph graph.</typeparam>
public sealed class GraphPartition<TVertex>
    where TVertex : notnull
{
    private readonly GraphPartition _partition;
    private readonly TVertex[] _vertices;
    private readonly Dictionary<TVertex, int> _indices;

    internal GraphPartition(GraphPartition partition, TVertex[] vertices, Dictionary<TVertex, int> indices)
    {
        _partition = partition;
        _vertices = vertices;
        _indices = indices;
    }

    /// <inheritdoc cref="GraphPartition.PartCount"/>
    public int PartCount => _partition.PartCount;

    /// <inheritdoc cref="GraphPartition.ObjectiveValue"/>
    public long ObjectiveValue => _partition.ObjectiveValue;

    /// <summary>Total weight of the QuikGraph edges whose ends are in different parts.</summary>
    public long EdgeCut => _partition.EdgeCut;

    /// <summary>The part of a vertex, a number from 0 to <see cref="PartCount"/> - 1.</summary>
    /// <exception cref="KeyNotFoundException">The graph does not have this vertex.</exception>
    public int this[TVertex vertex] => _partition[_indices[vertex]];

    /// <inheritdoc cref="GraphPartition.GetPartSizes"/>
    public int[] GetPartSizes() => _partition.GetPartSizes();

    /// <summary>Returns the vertices of each part, in the order of <see cref="MetisGraph{TVertex}.Vertices"/>.</summary>
    public TVertex[][] GetVerticesByPart() =>
        [.. _partition.GetVerticesByPart().Select(part => Array.ConvertAll(part, i => _vertices[i]))];
}
