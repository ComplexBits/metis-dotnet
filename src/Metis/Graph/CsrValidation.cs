namespace Metis;

/// <summary>Checks that CSR arrays describe a graph METIS accepts.</summary>
internal static class CsrValidation
{
    private const string AdjacencyParam = "adjacency";
    private const string EdgeWeightsParam = "edgeWeights";

    // Parameter names match MetisGraph.FromCsr, so exceptions name the caller's arguments.
    public static void Validate(
        ReadOnlySpan<int> xadj,
        ReadOnlySpan<int> adjacency,
        ReadOnlySpan<int> vertexWeights,
        ReadOnlySpan<int> edgeWeights,
        int constraintCount)
    {
        if (xadj.IsEmpty)
        {
            throw new ArgumentException("xadj needs at least one entry (VertexCount + 1).", nameof(xadj));
        }

        int n = xadj.Length - 1;
        if (xadj[0] != 0)
        {
            throw new ArgumentException($"xadj[0] must be 0 but is {xadj[0]}.", nameof(xadj));
        }

        for (int i = 0; i < n; i++)
        {
            if (xadj[i + 1] < xadj[i])
            {
                throw new ArgumentException($"xadj must not decrease, but xadj[{i + 1}] = {xadj[i + 1]} is less than xadj[{i}] = {xadj[i]}.", nameof(xadj));
            }
        }

        if (xadj[n] != adjacency.Length)
        {
            throw new ArgumentException($"xadj[{n}] = {xadj[n]} must equal the adjacency length {adjacency.Length}.", nameof(adjacency));
        }

        if (!vertexWeights.IsEmpty)
        {
            if (vertexWeights.Length != (long)n * constraintCount)
            {
                throw new ArgumentException($"Expected {(long)n * constraintCount} vertex weights ({constraintCount} per vertex) but got {vertexWeights.Length}.", nameof(vertexWeights));
            }

            for (int i = 0; i < vertexWeights.Length; i++)
            {
                if (vertexWeights[i] < 0)
                {
                    throw new ArgumentException($"Vertex weights must not be negative, but entry {i} is {vertexWeights[i]}.", nameof(vertexWeights));
                }
            }
        }

        if (!edgeWeights.IsEmpty)
        {
            if (edgeWeights.Length != adjacency.Length)
            {
                throw new ArgumentException($"Expected {adjacency.Length} edge weights (one per adjacency entry) but got {edgeWeights.Length}.", nameof(edgeWeights));
            }

            for (int i = 0; i < edgeWeights.Length; i++)
            {
                if (edgeWeights[i] < 1)
                {
                    throw new ArgumentException($"Edge weights must be at least 1, but entry {i} is {edgeWeights[i]}.", nameof(edgeWeights));
                }
            }
        }

        for (int u = 0; u < n; u++)
        {
            for (int p = xadj[u]; p < xadj[u + 1]; p++)
            {
                int v = adjacency[p];
                if ((uint)v >= (uint)n)
                {
                    throw new ArgumentException($"Vertex {u} has neighbour {v}, which is outside 0..{n - 1}.", nameof(adjacency));
                }

                if (v == u)
                {
                    throw new ArgumentException($"Vertex {u} has a self-loop. METIS graphs cannot contain self-loops.", nameof(adjacency));
                }
            }
        }

        CheckSymmetric(n, xadj, adjacency, edgeWeights);
        if (FindWeightOverflow(vertexWeights, constraintCount, edgeWeights) is { } overflow)
        {
            throw new ArgumentException(overflow.Message, overflow.Vertex ? nameof(vertexWeights) : nameof(edgeWeights));
        }
    }

    /// <summary>
    /// METIS adds up the vertex weights of each constraint, and all edge weights, in its 32-bit
    /// <c>idx_t</c>, and overflows its own buffers when a total does not fit. Returns a description
    /// of the first total that is too large, or <see langword="null"/>.
    /// </summary>
    public static (string Message, bool Vertex)? FindWeightOverflow(ReadOnlySpan<int> vertexWeights, int constraintCount, ReadOnlySpan<int> edgeWeights)
    {
        for (int c = 0; c < constraintCount && !vertexWeights.IsEmpty; c++)
        {
            long total = 0;
            for (int i = c; i < vertexWeights.Length; i += constraintCount)
            {
                total += vertexWeights[i];
            }

            if (total > int.MaxValue)
            {
                string which = constraintCount > 1 ? $" for constraint {c}" : string.Empty;
                return ($"The vertex weights{which} add up to {total}, which does not fit in METIS's 32-bit idx_t.", true);
            }
        }

        long edgeTotal = 0;
        foreach (int w in edgeWeights)
        {
            edgeTotal += w;
        }

        if (edgeTotal > int.MaxValue)
        {
            return ($"The edge weights add up to {edgeTotal} (counting both directions of each edge), which does not fit in METIS's 32-bit idx_t.", false);
        }

        return null;
    }

    /// <summary>
    /// Checks that every (u, v, w) entry has a matching (v, u, w) entry and that no row repeats a
    /// neighbour, by comparing each sorted row with the matching sorted row of the transpose.
    /// </summary>
    private static void CheckSymmetric(int n, ReadOnlySpan<int> xadj, ReadOnlySpan<int> adjncy, ReadOnlySpan<int> adjwgt)
    {
        int m = adjncy.Length;
        bool weighted = !adjwgt.IsEmpty;

        // Sorted copy of each row.
        var rows = adjncy.ToArray();
        var rowWeights = weighted ? adjwgt.ToArray() : null;
        for (int u = 0; u < n; u++)
        {
            int start = xadj[u], length = xadj[u + 1] - xadj[u];
            if (rowWeights is null)
            {
                Array.Sort(rows, start, length);
            }
            else
            {
                Array.Sort(rows, rowWeights, start, length);
            }

            for (int p = start + 1; p < start + length; p++)
            {
                if (rows[p] == rows[p - 1])
                {
                    throw new ArgumentException($"Vertex {u} lists neighbour {rows[p]} more than once. METIS graphs cannot contain repeated edges.", AdjacencyParam);
                }
            }
        }

        // Transpose by counting sort. Walking sources in increasing order leaves each transposed row sorted.
        var tStart = new int[n + 1];
        for (int p = 0; p < m; p++)
        {
            tStart[adjncy[p] + 1]++;
        }

        for (int i = 0; i < n; i++)
        {
            tStart[i + 1] += tStart[i];
        }

        var tRows = new int[m];
        var tWeights = weighted ? new int[m] : null;
        var cursor = tStart.AsSpan(0, n).ToArray();
        for (int u = 0; u < n; u++)
        {
            for (int p = xadj[u]; p < xadj[u + 1]; p++)
            {
                int q = cursor[adjncy[p]]++;
                tRows[q] = u;
                if (tWeights is not null)
                {
                    tWeights[q] = adjwgt[p];
                }
            }
        }

        for (int u = 0; u < n; u++)
        {
            if (tStart[u + 1] - tStart[u] != xadj[u + 1] - xadj[u])
            {
                throw new ArgumentException($"The graph is not symmetric: vertex {u} has {xadj[u + 1] - xadj[u]} neighbours but appears in {tStart[u + 1] - tStart[u]} neighbour lists.", AdjacencyParam);
            }

            for (int k = 0; k < xadj[u + 1] - xadj[u]; k++)
            {
                int p = xadj[u] + k, q = tStart[u] + k;
                if (rows[p] != tRows[q])
                {
                    int missing = Math.Min(rows[p], tRows[q]);
                    throw new ArgumentException($"The graph is not symmetric: the edge between vertices {u} and {missing} is stored in only one direction.", AdjacencyParam);
                }

                if (rowWeights is not null && rowWeights[p] != tWeights![q])
                {
                    throw new ArgumentException($"The edge between vertices {u} and {rows[p]} has weight {rowWeights[p]} in one direction and {tWeights[q]} in the other.", EdgeWeightsParam);
                }
            }
        }
    }
}
