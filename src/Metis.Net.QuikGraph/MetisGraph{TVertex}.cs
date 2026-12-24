namespace Metis;

/// <summary>
/// A <see cref="MetisGraph"/> together with the QuikGraph vertices it was made from. Create one with
/// <see cref="QuikGraphExtensions.ToMetisGraph"/>.
/// </summary>
/// <remarks>
/// METIS numbers vertices from 0. This class translates between those numbers and the original vertices, which
/// it compares with their default equality. Instances are safe to share between threads.
/// </remarks>
/// <typeparam name="TVertex">The vertex type of the QuikGraph graph.</typeparam>
public sealed class MetisGraph<TVertex>
    where TVertex : notnull
{
    private readonly TVertex[] _vertices;
    private readonly Dictionary<TVertex, int> _indices;

    internal MetisGraph(MetisGraph graph, TVertex[] vertices, Dictionary<TVertex, int> indices)
    {
        Graph = graph;
        _vertices = vertices;
        _indices = indices;
        Vertices = Array.AsReadOnly(vertices);
    }

    /// <summary>
    /// The graph with numbered vertices, for everything that this class has no method for, such as
    /// <see cref="MetisGraph.ComputeOrdering"/>. <see cref="Vertices"/> tells which vertex a number stands for.
    /// </summary>
    public MetisGraph Graph { get; }

    /// <summary>
    /// The original vertices: entry <c>i</c> is vertex <c>i</c> of <see cref="Graph"/>. They are in the order in
    /// which the QuikGraph graph listed them.
    /// </summary>
    public IReadOnlyList<TVertex> Vertices { get; }

    /// <summary>Partitions the graph with <see cref="MetisGraph.PartitionKway"/>.</summary>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="options">Optional settings. <see langword="null"/> uses the METIS defaults.</param>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public GraphPartition<TVertex> PartitionKway(int partCount, PartitionOptions? options = null) =>
        MapPartition(Graph.PartitionKway(partCount, options));

    /// <summary>Partitions the graph with <see cref="MetisGraph.PartitionRecursive"/>.</summary>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="options">Optional settings. <see langword="null"/> uses the METIS defaults.</param>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public GraphPartition<TVertex> PartitionRecursive(int partCount, PartitionOptions? options = null) =>
        MapPartition(Graph.PartitionRecursive(partCount, options));

    /// <summary>Gives access to a partition of <see cref="Graph"/> by the original vertices.</summary>
    /// <param name="partition">A partition that was computed from <see cref="Graph"/>.</param>
    /// <exception cref="ArgumentException">The partition has another number of vertices than the graph.</exception>
    public GraphPartition<TVertex> MapPartition(GraphPartition partition)
    {
        ArgumentNullException.ThrowIfNull(partition);
        if (partition.Parts.Length != _vertices.Length)
        {
            throw new ArgumentException($"The partition has {partition.Parts.Length} vertices, but the graph has {_vertices.Length}.", nameof(partition));
        }

        return new GraphPartition<TVertex>(partition, _vertices, _indices);
    }
}
