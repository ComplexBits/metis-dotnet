namespace Metis;

/// <summary>
/// Builds an undirected <see cref="MetisGraph"/> one vertex and edge at a time, and produces the
/// symmetric CSR arrays that METIS expects.
/// </summary>
/// <remarks>
/// Each undirected edge is added once, in either direction. Adding the same edge again with the same
/// weight has no effect, so an adjacency list that names each edge from both ends is fine. Adding it
/// again with a different weight makes <see cref="Build"/> throw. Self-loops are rejected, because
/// METIS does not accept them. A builder must not be used by several threads at the same time.
/// </remarks>
/// <example>
/// <code>
/// var builder = new MetisGraphBuilder(vertexCount: 4);
/// builder.AddEdge(0, 1).AddEdge(1, 2).AddEdge(2, 3).AddEdge(3, 0);
/// MetisGraph ring = builder.Build();
/// GraphPartition halves = ring.PartitionKway(2);
/// </code>
/// </example>
public sealed class MetisGraphBuilder
{
    private readonly List<int> _from = [];
    private readonly List<int> _to = [];
    private readonly List<long> _edgeWeights = [];
    private readonly List<long> _vertexWeights = [];
    private bool _hasEdgeWeights;
    private bool _hasVertexWeights;

    /// <summary>Creates a builder.</summary>
    /// <param name="vertexCount">Number of vertices to start with, numbered from 0. More can be added with <see cref="AddVertex(long)"/>.</param>
    /// <param name="constraintCount">
    /// Number of weights per vertex (the <c>ncon</c> balancing constraints in METIS). Use 1 unless you
    /// balance several quantities at once.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="vertexCount"/> is negative, <paramref name="constraintCount"/> is less than 1, or the
    /// graph would have more vertex weights than a .NET array can hold.
    /// </exception>
    public MetisGraphBuilder(int vertexCount = 0, int constraintCount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(constraintCount, 1);
        ConstraintCount = constraintCount;
        EnsureVertexCount(vertexCount);
    }

    /// <summary>Number of vertices added so far.</summary>
    public int VertexCount { get; private set; }

    /// <summary>Number of weights per vertex.</summary>
    public int ConstraintCount { get; }

    /// <summary>Number of <see cref="AddEdge"/> calls so far. Repeated edges are counted each time.</summary>
    public int AddedEdgeCount => _from.Count;

    /// <summary>Adds a vertex and returns its index.</summary>
    /// <param name="weight">The vertex weight, used for every constraint. Must not be negative.</param>
    /// <exception cref="InvalidOperationException">The graph would have more vertex weights than a .NET array can hold.</exception>
    public int AddVertex(long weight = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(weight);
        if (VertexCount >= MaxVertexCount)
        {
            throw new InvalidOperationException($"A graph with {ConstraintCount} weights per vertex can have at most {MaxVertexCount} vertices.");
        }

        AppendVertices(1, weight);
        _hasVertexWeights |= weight != 1;
        return VertexCount - 1;
    }

    /// <summary>Adds a vertex with one weight per constraint and returns its index.</summary>
    /// <param name="weights">Exactly <see cref="ConstraintCount"/> weights. None may be negative.</param>
    /// <exception cref="InvalidOperationException">The graph would have more vertex weights than a .NET array can hold.</exception>
    public int AddVertex(ReadOnlySpan<long> weights)
    {
        CheckWeights(weights);
        int vertex = AddVertex();
        SetVertexWeights(vertex, weights);
        return vertex;
    }

    /// <summary>Adds vertices until there are at least <paramref name="vertexCount"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The graph would have more vertex weights than a .NET array can hold.</exception>
    public MetisGraphBuilder EnsureVertexCount(int vertexCount)
    {
        if (vertexCount > MaxVertexCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(vertexCount), vertexCount, $"A graph with {ConstraintCount} weights per vertex can have at most {MaxVertexCount} vertices.");
        }

        if (vertexCount > VertexCount)
        {
            AppendVertices(vertexCount - VertexCount, 1);
        }

        return this;
    }

    /// <summary>Sets the weight of a vertex for every constraint.</summary>
    public MetisGraphBuilder SetVertexWeight(int vertex, long weight)
    {
        CheckVertex(vertex, nameof(vertex));
        ArgumentOutOfRangeException.ThrowIfNegative(weight);
        for (int c = 0; c < ConstraintCount; c++)
        {
            _vertexWeights[vertex * ConstraintCount + c] = weight;
        }

        _hasVertexWeights |= weight != 1;
        return this;
    }

    /// <summary>Sets one weight per constraint for a vertex.</summary>
    public MetisGraphBuilder SetVertexWeights(int vertex, ReadOnlySpan<long> weights)
    {
        CheckVertex(vertex, nameof(vertex));
        CheckWeights(weights);
        for (int c = 0; c < weights.Length; c++)
        {
            _vertexWeights[vertex * ConstraintCount + c] = weights[c];
            _hasVertexWeights |= weights[c] != 1;
        }

        return this;
    }

    /// <summary>Adds the undirected edge between <paramref name="u"/> and <paramref name="v"/>.</summary>
    /// <param name="u">One end of the edge.</param>
    /// <param name="v">The other end. Must differ from <paramref name="u"/>.</param>
    /// <param name="weight">The edge weight. Must be at least 1.</param>
    public MetisGraphBuilder AddEdge(int u, int v, long weight = 1)
    {
        CheckVertex(u, nameof(u));
        CheckVertex(v, nameof(v));
        if (u == v)
        {
            throw new ArgumentException($"Vertex {u} has a self-loop. METIS graphs cannot contain self-loops.", nameof(v));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(weight, 1);
        _from.Add(u);
        _to.Add(v);
        _edgeWeights.Add(weight);
        _hasEdgeWeights |= weight != 1;
        return this;
    }

    /// <summary>Builds the graph. The builder can keep being used afterwards.</summary>
    /// <exception cref="InvalidOperationException">
    /// An edge was added twice with different weights, the vertex or edge weights add up to more
    /// than METIS's 64-bit <c>idx_t</c> can hold, or several threads used the builder at the same time.
    /// </exception>
    public MetisGraph Build()
    {
        int n = VertexCount;
        int added = _from.Count;
        if ((long)added * 2 > Array.MaxLength)
        {
            throw new InvalidOperationException("The graph has too many edges for one .NET array.");
        }

        // Count both directions of every edge, then place them with a counting sort by source vertex.
        var xadj = new int[n + 1];
        for (int e = 0; e < added; e++)
        {
            xadj[_from[e] + 1]++;
            xadj[_to[e] + 1]++;
        }

        for (int i = 0; i < n; i++)
        {
            xadj[i + 1] += xadj[i];
        }

        var adjncy = new int[2 * added];
        var adjwgt = new long[2 * added];
        var cursor = xadj.AsSpan(0, n).ToArray();
        for (int e = 0; e < added; e++)
        {
            int u = _from[e], v = _to[e];
            long w = _edgeWeights[e];
            int pu = cursor[u]++;
            adjncy[pu] = v;
            adjwgt[pu] = w;
            int pv = cursor[v]++;
            adjncy[pv] = u;
            adjwgt[pv] = w;
        }

        // Sort each row by neighbour and drop repeats, compacting in place.
        int write = 0;
        int rowStart = 0;
        for (int u = 0; u < n; u++)
        {
            int rowEnd = xadj[u + 1];
            Array.Sort(adjncy, adjwgt, rowStart, rowEnd - rowStart);
            int newRowStart = write;
            for (int p = rowStart; p < rowEnd; p++)
            {
                // AddEdge rejects these, but threads that share a builder can leave gaps in its lists. METIS
                // would corrupt memory on such a graph, and nothing checks it after this point.
                if (adjncy[p] == u || adjwgt[p] < 1)
                {
                    throw new InvalidOperationException("The list of edges is damaged, probably because several threads used the builder at the same time.");
                }

                if (write > newRowStart && adjncy[write - 1] == adjncy[p])
                {
                    if (adjwgt[write - 1] != adjwgt[p])
                    {
                        throw new InvalidOperationException(
                            $"The edge between vertices {u} and {adjncy[p]} was added with different weights ({adjwgt[write - 1]} and {adjwgt[p]}).");
                    }

                    continue;
                }

                adjncy[write] = adjncy[p];
                adjwgt[write] = adjwgt[p];
                write++;
            }

            xadj[u] = newRowStart;
            rowStart = rowEnd;
        }

        xadj[n] = write;
        Array.Resize(ref adjncy, write);
        long[]? edgeWeights = null;
        if (_hasEdgeWeights)
        {
            Array.Resize(ref adjwgt, write);
            edgeWeights = adjwgt;
        }

        long[]? vertexWeights = _hasVertexWeights ? [.. _vertexWeights] : null;
        if (CsrValidation.FindWeightOverflow(vertexWeights, ConstraintCount, edgeWeights, out bool needs64Bit) is { } overflow)
        {
            throw new InvalidOperationException(overflow.Message);
        }

        return new MetisGraph(n, ConstraintCount, xadj, adjncy, vertexWeights, edgeWeights, needs64Bit);
    }

    /// <summary>
    /// The largest number of vertices whose weights, and whose row offsets (one more than the vertices),
    /// fit in a .NET array.
    /// </summary>
    private int MaxVertexCount => (Array.MaxLength - 1) / ConstraintCount;

    /// <summary>Adds vertices that all have the same weight. The caller checks <see cref="MaxVertexCount"/>.</summary>
    private void AppendVertices(int count, long weight)
    {
        int added = count * ConstraintCount;

        // Reserve the memory first, so that nothing has changed if there is not enough of it.
        _vertexWeights.EnsureCapacity(_vertexWeights.Count + added);
        for (int i = 0; i < added; i++)
        {
            _vertexWeights.Add(weight);
        }

        VertexCount += count;
    }

    /// <summary>Checks all weights of a vertex, so that callers can do it before they change anything.</summary>
    private void CheckWeights(ReadOnlySpan<long> weights)
    {
        if (weights.Length != ConstraintCount)
        {
            throw new ArgumentException($"Expected {ConstraintCount} weights (one per constraint) but got {weights.Length}.", nameof(weights));
        }

        foreach (long weight in weights)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(weight, nameof(weights));
        }
    }

    private void CheckVertex(int vertex, string paramName)
    {
        if ((uint)vertex >= (uint)VertexCount)
        {
            throw new ArgumentOutOfRangeException(paramName, vertex, $"Vertex {vertex} is outside 0..{VertexCount - 1}.");
        }
    }
}
