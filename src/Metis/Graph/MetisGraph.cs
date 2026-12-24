namespace Metis;

/// <summary>
/// An undirected graph stored in the compressed sparse row (CSR) format that METIS uses, with
/// methods that partition it and compute fill-reducing orderings.
/// </summary>
/// <remarks>
/// <para>
/// Vertex <c>i</c>'s neighbours are <c>Adjacency[Xadj[i] .. Xadj[i + 1]]</c>, and every edge is
/// stored in both directions. Build one from an adjacency list with
/// <see cref="FromAdjacencyList(IReadOnlyList{IEnumerable{int}}, IReadOnlyList{int}?)"/>, from an edge
/// list with <see cref="FromEdges(int, IEnumerable{ValueTuple{int, int}}, IReadOnlyList{int}?)"/>,
/// from existing CSR arrays with <see cref="FromCsr(ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{int}, int)"/>, or incrementally with <see cref="MetisGraphBuilder"/>.
/// A <see cref="MetisMesh"/> can also be turned into one.
/// </para>
/// <para>
/// Weights are <see cref="long"/>. When they add up to more than the 32-bit METIS library can handle, the
/// methods use the 64-bit library that is also in the package. Nothing else changes.
/// </para>
/// <para>Instances are immutable and safe to share between threads.</para>
/// </remarks>
public sealed class MetisGraph
{
    private readonly int[] _xadj;
    private readonly int[] _adjncy;
    private readonly long[]? _vwgt;
    private readonly long[]? _adjwgt;

    internal MetisGraph(int vertexCount, int constraintCount, int[] xadj, int[] adjncy, long[]? vertexWeights, long[]? edgeWeights, bool needs64Bit)
    {
        VertexCount = vertexCount;
        ConstraintCount = constraintCount;
        _xadj = xadj;
        _adjncy = adjncy;
        _vwgt = vertexWeights;
        _adjwgt = edgeWeights;
        Needs64Bit = needs64Bit;
    }

    /// <summary>Number of vertices.</summary>
    public int VertexCount { get; }

    /// <summary>Number of undirected edges. Each is stored twice in <see cref="Adjacency"/>.</summary>
    public int EdgeCount => _adjncy.Length / 2;

    /// <summary>Number of weights per vertex (the <c>ncon</c> balancing constraints).</summary>
    public int ConstraintCount { get; }

    /// <summary>The CSR row offsets (<c>xadj</c>), with <see cref="VertexCount"/> + 1 entries.</summary>
    public ReadOnlySpan<int> Xadj => _xadj;

    /// <summary>The CSR neighbour lists (<c>adjncy</c>), with 2 × <see cref="EdgeCount"/> entries.</summary>
    public ReadOnlySpan<int> Adjacency => _adjncy;

    /// <summary>Whether the graph has vertex weights. Without them every vertex weighs 1.</summary>
    public bool HasVertexWeights => _vwgt is not null;

    /// <summary>Whether the graph has edge weights. Without them every edge weighs 1.</summary>
    public bool HasEdgeWeights => _adjwgt is not null;

    /// <summary>
    /// The vertex weights (<c>vwgt</c>), <see cref="ConstraintCount"/> per vertex, or empty when
    /// <see cref="HasVertexWeights"/> is false.
    /// </summary>
    public ReadOnlySpan<long> VertexWeights => _vwgt;

    /// <summary>
    /// The edge weights (<c>adjwgt</c>), parallel to <see cref="Adjacency"/>, or empty when
    /// <see cref="HasEdgeWeights"/> is false.
    /// </summary>
    public ReadOnlySpan<long> EdgeWeights => _adjwgt;

    /// <summary>
    /// The neighbours of a vertex. They are in ascending order, except in a graph from <c>FromCsr</c>, which
    /// keeps the order of the arrays it was given, or from a <see cref="MetisMesh"/>.
    /// </summary>
    public ReadOnlySpan<int> GetNeighbors(int vertex)
    {
        CheckVertex(vertex);
        return _adjncy.AsSpan(_xadj[vertex], _xadj[vertex + 1] - _xadj[vertex]);
    }

    /// <summary>The degree (number of neighbours) of a vertex.</summary>
    public int GetDegree(int vertex)
    {
        CheckVertex(vertex);
        return _xadj[vertex + 1] - _xadj[vertex];
    }

    /// <summary>
    /// Creates a graph from an adjacency list: <c>adjacency[i]</c> lists the neighbours of vertex <c>i</c>.
    /// </summary>
    /// <remarks>
    /// Each edge may be listed from one end or both. Listing it from one end only is enough, because
    /// the graph is made symmetric. Repeated neighbours are merged.
    /// </remarks>
    /// <param name="adjacency">One neighbour list per vertex, for example an <c>int[][]</c> or <c>List&lt;List&lt;int&gt;&gt;</c>.</param>
    /// <param name="vertexWeights">Optional weight per vertex, or <see langword="null"/> for weight 1 everywhere.</param>
    /// <example>
    /// <code>
    /// // A 4-cycle: 0-1-2-3-0
    /// var graph = MetisGraph.FromAdjacencyList([[1, 3], [0, 2], [1, 3], [2, 0]]);
    /// </code>
    /// </example>
    public static MetisGraph FromAdjacencyList(IReadOnlyList<IEnumerable<int>> adjacency, IReadOnlyList<int>? vertexWeights = null)
    {
        ArgumentNullException.ThrowIfNull(adjacency);
        var builder = CreateBuilder(adjacency.Count, vertexWeights);
        for (int u = 0; u < adjacency.Count; u++)
        {
            foreach (int v in adjacency[u] ?? throw new ArgumentException($"The neighbour list of vertex {u} is null.", nameof(adjacency)))
            {
                builder.AddEdge(u, v);
            }
        }

        return builder.Build();
    }

    /// <summary>
    /// Creates a graph with edge weights from an adjacency list: <c>adjacency[i]</c> lists
    /// <c>(neighbour, weight)</c> pairs for vertex <c>i</c>.
    /// </summary>
    /// <remarks>
    /// Each edge may be listed from one end or both. When it is listed from both ends, the two weights must match.
    /// </remarks>
    public static MetisGraph FromAdjacencyList(IReadOnlyList<IEnumerable<(int Neighbor, int Weight)>> adjacency, IReadOnlyList<int>? vertexWeights = null)
    {
        ArgumentNullException.ThrowIfNull(adjacency);
        var builder = CreateBuilder(adjacency.Count, vertexWeights);
        for (int u = 0; u < adjacency.Count; u++)
        {
            foreach (var (v, w) in adjacency[u] ?? throw new ArgumentException($"The neighbour list of vertex {u} is null.", nameof(adjacency)))
            {
                builder.AddEdge(u, v, w);
            }
        }

        return builder.Build();
    }

    /// <summary>Creates a graph from a list of undirected edges.</summary>
    /// <param name="vertexCount">Number of vertices, numbered 0 to <paramref name="vertexCount"/> - 1.</param>
    /// <param name="edges">The edges. Each edge needs to appear only once, in either direction.</param>
    /// <param name="vertexWeights">Optional weight per vertex.</param>
    public static MetisGraph FromEdges(int vertexCount, IEnumerable<(int From, int To)> edges, IReadOnlyList<int>? vertexWeights = null)
    {
        ArgumentNullException.ThrowIfNull(edges);
        var builder = CreateBuilder(vertexCount, vertexWeights);
        foreach (var (u, v) in edges)
        {
            builder.AddEdge(u, v);
        }

        return builder.Build();
    }

    /// <summary>Creates a graph from a list of weighted undirected edges.</summary>
    /// <param name="vertexCount">Number of vertices, numbered 0 to <paramref name="vertexCount"/> - 1.</param>
    /// <param name="edges">The edges with their weights. Each edge needs to appear only once, in either direction.</param>
    /// <param name="vertexWeights">Optional weight per vertex.</param>
    public static MetisGraph FromEdges(int vertexCount, IEnumerable<(int From, int To, int Weight)> edges, IReadOnlyList<int>? vertexWeights = null)
    {
        ArgumentNullException.ThrowIfNull(edges);
        var builder = CreateBuilder(vertexCount, vertexWeights);
        foreach (var (u, v, w) in edges)
        {
            builder.AddEdge(u, v, w);
        }

        return builder.Build();
    }

    /// <inheritdoc cref="FromCsr(ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{long}, ReadOnlySpan{long}, int)"/>
    public static MetisGraph FromCsr(
        ReadOnlySpan<int> xadj,
        ReadOnlySpan<int> adjacency,
        ReadOnlySpan<int> vertexWeights = default,
        ReadOnlySpan<int> edgeWeights = default,
        int constraintCount = 1)
        => FromCsr(xadj, adjacency, MetisCalls.Widen(vertexWeights), MetisCalls.Widen(edgeWeights), constraintCount);

    /// <summary>
    /// Creates a graph from CSR arrays in METIS format, after checking that they describe a valid
    /// undirected graph. The arrays are copied.
    /// </summary>
    /// <param name="xadj">Row offsets, with one more entry than there are vertices, starting at 0.</param>
    /// <param name="adjacency">Neighbour lists. Every edge must appear in both directions.</param>
    /// <param name="vertexWeights">Optional vertex weights, <paramref name="constraintCount"/> per vertex. Empty for none.</param>
    /// <param name="edgeWeights">Optional edge weights parallel to <paramref name="adjacency"/>. Empty for none.</param>
    /// <param name="constraintCount">Number of weights per vertex.</param>
    /// <exception cref="ArgumentException">The arrays are inconsistent, have self-loops or repeated edges, or are not symmetric.</exception>
    public static MetisGraph FromCsr(
        ReadOnlySpan<int> xadj,
        ReadOnlySpan<int> adjacency,
        ReadOnlySpan<long> vertexWeights,
        ReadOnlySpan<long> edgeWeights,
        int constraintCount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(constraintCount, 1);

        // Check the copies, not the caller's arrays, which another thread could still change.
        int[] ownXadj = xadj.ToArray(), ownAdjacency = adjacency.ToArray();
        long[]? ownVertexWeights = vertexWeights.IsEmpty ? null : vertexWeights.ToArray();
        long[]? ownEdgeWeights = edgeWeights.IsEmpty ? null : edgeWeights.ToArray();
        CsrValidation.Validate(ownXadj, ownAdjacency, ownVertexWeights, ownEdgeWeights, constraintCount, out bool needs64Bit);
        return new MetisGraph(ownXadj.Length - 1, constraintCount, ownXadj, ownAdjacency, ownVertexWeights, ownEdgeWeights, needs64Bit);
    }

    /// <summary>
    /// Partitions the graph into <paramref name="partCount"/> parts with multilevel k-way
    /// partitioning (<c>METIS_PartGraphKway</c>).
    /// </summary>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="options">
    /// Optional settings. <see langword="null"/> uses the METIS defaults. K-way partitioning does not
    /// support <see cref="PartitionOptions.InitialPartitioning"/>.
    /// </param>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public GraphPartition PartitionKway(int partCount, PartitionOptions? options = null) =>
        MetisCalls.Partition(this, partCount, options, kway: true);

    /// <summary>
    /// Partitions the graph into <paramref name="partCount"/> parts with multilevel recursive
    /// bisection (<c>METIS_PartGraphRecursive</c>).
    /// </summary>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="options">
    /// Optional settings. <see langword="null"/> uses the METIS defaults. Recursive bisection always
    /// minimizes the edge cut, and does not support <see cref="PartitionOptions.Objective"/>,
    /// <see cref="PartitionOptions.Contiguous"/> or <see cref="PartitionOptions.MinimizeConnectivity"/>.
    /// </param>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public GraphPartition PartitionRecursive(int partCount, PartitionOptions? options = null) =>
        MetisCalls.Partition(this, partCount, options, kway: false);

    /// <summary>
    /// Runs <see cref="PartitionKway"/> with <paramref name="seedCount"/> different seeds, on several threads
    /// at the same time, and returns the best partition.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The best partition is the one with the lowest <see cref="GraphPartition.ObjectiveValue"/> among those
    /// within the imbalance tolerance. If METIS exceeds the tolerance with every seed, it is the one that
    /// exceeds it the least. Between equally good partitions, the earlier seed wins, so the result does not
    /// depend on the number of threads or on timing.
    /// </para>
    /// <para>
    /// The seeds are <see cref="PartitionOptions.Seed"/> and the numbers that follow it. Without a seed, the
    /// first one is the METIS default. <see cref="GraphPartition.Seed"/> of the result tells which one won,
    /// and <see cref="PartitionKway"/> with that seed gives the same partition again.
    /// </para>
    /// <para>
    /// Every call that runs at the same time needs its own memory. By default there are as many as the
    /// computer has processors.
    /// </para>
    /// </remarks>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="seedCount">Number of seeds to try. Must be at least 1.</param>
    /// <param name="options">Optional settings for every call, as for <see cref="PartitionKway"/>.</param>
    /// <param name="parallelOptions">
    /// Optional limit for the number of threads, and a token to cancel with. METIS itself cannot be
    /// interrupted, so cancelling waits for the calls that have started.
    /// </param>
    /// <exception cref="MetisException">METIS reported an error for one of the seeds.</exception>
    /// <exception cref="OperationCanceledException">The token in <paramref name="parallelOptions"/> was cancelled.</exception>
    /// <example>
    /// <code>
    /// GraphPartition best = graph.PartitionKwayBestOf(partCount: 8, seedCount: 100);
    /// </code>
    /// </example>
    public GraphPartition PartitionKwayBestOf(int partCount, int seedCount, PartitionOptions? options = null, ParallelOptions? parallelOptions = null) =>
        SeedSearch.PartitionBestOf(this, partCount, seedCount, options, parallelOptions, kway: true);

    /// <summary>
    /// Runs <see cref="PartitionRecursive"/> with <paramref name="seedCount"/> different seeds, on several
    /// threads at the same time, and returns the best partition.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="PartitionKwayBestOf"/> describes how the best partition is chosen, which seeds are used, and
    /// how many calls run at the same time.
    /// </para>
    /// <para>
    /// <see cref="PartitionOptions.Attempts"/> works differently: it repeats each bisection and keeps the best
    /// one, even if its halves are harder to split again. For the same work it often gives a lower cut than
    /// more seeds, but it uses one thread. Both can be combined.
    /// </para>
    /// </remarks>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="seedCount">Number of seeds to try. Must be at least 1.</param>
    /// <param name="options">Optional settings for every call, as for <see cref="PartitionRecursive"/>.</param>
    /// <param name="parallelOptions">
    /// Optional limit for the number of threads, and a token to cancel with. METIS itself cannot be
    /// interrupted, so cancelling waits for the calls that have started.
    /// </param>
    /// <exception cref="MetisException">METIS reported an error for one of the seeds.</exception>
    /// <exception cref="OperationCanceledException">The token in <paramref name="parallelOptions"/> was cancelled.</exception>
    public GraphPartition PartitionRecursiveBestOf(int partCount, int seedCount, PartitionOptions? options = null, ParallelOptions? parallelOptions = null) =>
        SeedSearch.PartitionBestOf(this, partCount, seedCount, options, parallelOptions, kway: false);

    /// <summary>
    /// Computes a fill-reducing ordering of the graph, seen as the sparsity pattern of a symmetric
    /// matrix, with multilevel nested dissection (<c>METIS_NodeND</c>).
    /// </summary>
    /// <param name="options">Optional settings. <see langword="null"/> uses the METIS defaults.</param>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public GraphOrdering ComputeOrdering(OrderingOptions? options = null) => MetisCalls.NodeND(this, options);

    /// <summary>
    /// Returns the total weight of the edges whose ends are in different parts.
    /// </summary>
    /// <param name="parts">The part of each vertex, with <see cref="VertexCount"/> entries.</param>
    public long ComputeEdgeCut(ReadOnlySpan<int> parts)
    {
        if (parts.Length != VertexCount)
        {
            throw new ArgumentException($"Expected {VertexCount} part numbers but got {parts.Length}.", nameof(parts));
        }

        long cut = 0;
        for (int u = 0; u < VertexCount; u++)
        {
            for (int p = _xadj[u]; p < _xadj[u + 1]; p++)
            {
                int v = _adjncy[p];
                if (u < v && parts[u] != parts[v])
                {
                    cut += _adjwgt is null ? 1 : _adjwgt[p];
                }
            }
        }

        return cut;
    }

    internal int[] RawXadj => _xadj;

    internal int[] RawAdjacency => _adjncy;

    internal long[]? RawVertexWeights => _vwgt;

    internal long[]? RawEdgeWeights => _adjwgt;

    /// <summary>Whether the weights add up to more than the 32-bit library can handle.</summary>
    internal bool Needs64Bit { get; }

    private static MetisGraphBuilder CreateBuilder(int vertexCount, IReadOnlyList<int>? vertexWeights)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexCount);
        var builder = new MetisGraphBuilder(vertexCount);
        if (vertexWeights is not null)
        {
            if (vertexWeights.Count != vertexCount)
            {
                throw new ArgumentException($"Expected {vertexCount} vertex weights but got {vertexWeights.Count}.", nameof(vertexWeights));
            }

            for (int i = 0; i < vertexCount; i++)
            {
                builder.SetVertexWeight(i, vertexWeights[i]);
            }
        }

        return builder;
    }

    private void CheckVertex(int vertex)
    {
        if ((uint)vertex >= (uint)VertexCount)
        {
            throw new ArgumentOutOfRangeException(nameof(vertex), vertex, $"Vertex {vertex} is outside 0..{VertexCount - 1}.");
        }
    }
}
