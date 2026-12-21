namespace Metis.Tests;

/// <summary>Small graphs with known structure and known optimal partitions.</summary>
internal static class TestGraphs
{
    /// <summary>
    /// The 15-vertex example from the METIS manual (section 5.5, figure 3): a 3 × 5 grid, numbered
    /// row by row, given directly as CSR arrays.
    /// </summary>
    public static readonly int[] ManualXadj = [0, 2, 5, 8, 11, 13, 16, 20, 24, 28, 31, 33, 36, 39, 42, 44];

    public static readonly int[] ManualAdjncy =
    [
        1, 5, 0, 2, 6, 1, 3, 7, 2, 4, 8, 3, 9, 0, 6, 10, 1, 5, 7, 11, 2, 6, 8, 12, 3, 7, 9, 13, 4, 8, 14,
        5, 11, 6, 10, 12, 7, 11, 13, 8, 12, 14, 9, 13,
    ];

    /// <summary>The graph of <see cref="ManualXadj"/> and <see cref="ManualAdjncy"/>.</summary>
    public static MetisGraph Manual => MetisGraph.FromCsr(ManualXadj, ManualAdjncy);

    /// <summary>A rows × columns grid graph as an adjacency list, vertices numbered row by row.</summary>
    public static int[][] GridAdjacency(int rows, int columns)
    {
        var adjacency = new int[rows * columns][];
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                var neighbours = new List<int>(4);
                if (r > 0) neighbours.Add((r - 1) * columns + c);
                if (c > 0) neighbours.Add(r * columns + c - 1);
                if (c < columns - 1) neighbours.Add(r * columns + c + 1);
                if (r < rows - 1) neighbours.Add((r + 1) * columns + c);
                adjacency[r * columns + c] = [.. neighbours];
            }
        }

        return adjacency;
    }

    public static MetisGraph Grid(int rows, int columns) => MetisGraph.FromAdjacencyList(GridAdjacency(rows, columns));

    /// <summary>A cycle 0-1-...-(n-1)-0, given as an edge list.</summary>
    public static MetisGraph Ring(int n) => MetisGraph.FromEdges(n, Enumerable.Range(0, n).Select(i => (i, (i + 1) % n)));

    /// <summary>
    /// Two complete graphs on <paramref name="cliqueSize"/> vertices (0..k-1 and k..2k-1), joined by
    /// the single edge (k-1, k). The only optimal bisection cuts that one edge.
    /// </summary>
    public static MetisGraph TwoCliquesWithBridge(int cliqueSize)
    {
        var builder = new MetisGraphBuilder(2 * cliqueSize);
        for (int offset = 0; offset <= cliqueSize; offset += cliqueSize)
        {
            for (int i = 0; i < cliqueSize; i++)
            {
                for (int j = i + 1; j < cliqueSize; j++)
                {
                    builder.AddEdge(offset + i, offset + j);
                }
            }
        }

        builder.AddEdge(cliqueSize - 1, cliqueSize);
        return builder.Build();
    }

    /// <summary>A star: vertex 0 joined to every other vertex.</summary>
    public static MetisGraph Star(int n) => MetisGraph.FromEdges(n, Enumerable.Range(1, n - 1).Select(v => (0, v)));

    /// <summary>A connected graph with an irregular structure: a random tree plus random edges.</summary>
    public static MetisGraph Irregular(int n, int extraEdges, int seed)
    {
        var random = new Random(seed);
        var edges = new HashSet<(int, int)>();
        for (int v = 1; v < n; v++)
        {
            edges.Add((random.Next(v), v));
        }

        for (int i = 0; i < extraEdges; i++)
        {
            int u = random.Next(n), v = random.Next(n);
            if (u != v)
            {
                edges.Add((Math.Min(u, v), Math.Max(u, v)));
            }
        }

        return MetisGraph.FromEdges(n, edges);
    }

    /// <summary>
    /// Total communication volume, as METIS defines it: for each vertex, its size times the number of
    /// other parts that it has neighbours in.
    /// </summary>
    public static long CommunicationVolume(MetisGraph graph, ReadOnlySpan<int> part, ReadOnlySpan<int> vsize = default)
    {
        long volume = 0;
        var others = new HashSet<int>();
        for (int u = 0; u < graph.VertexCount; u++)
        {
            others.Clear();
            foreach (int v in graph.GetNeighbors(u))
            {
                if (part[v] != part[u])
                {
                    others.Add(part[v]);
                }
            }

            volume += (long)others.Count * (vsize.IsEmpty ? 1 : vsize[u]);
        }

        return volume;
    }

    /// <summary>Whether the vertices form one connected piece of the graph. No vertices count as connected.</summary>
    public static bool IsConnected(MetisGraph graph, int[] vertices)
    {
        if (vertices.Length == 0)
        {
            return true;
        }

        var inPart = new HashSet<int>(vertices);
        var seen = new HashSet<int> { vertices[0] };
        var queue = new Queue<int>([vertices[0]]);
        while (queue.TryDequeue(out int u))
        {
            foreach (int v in graph.GetNeighbors(u))
            {
                if (inPart.Contains(v) && seen.Add(v))
                {
                    queue.Enqueue(v);
                }
            }
        }

        return seen.Count == vertices.Length;
    }

    /// <summary>Number of off-diagonal non-zeros in the Cholesky factor of the graph's matrix under an ordering.</summary>
    public static long CholeskyFill(MetisGraph graph, ReadOnlySpan<int> perm, ReadOnlySpan<int> iperm)
    {
        // Row counts via the elimination tree (Liu's algorithm): for each row k of the permuted
        // matrix, walk up the tree from every earlier neighbour until reaching a vertex already
        // visited for row k. Each step is one non-zero L[k, i].
        int n = graph.VertexCount;
        var parent = new int[n];
        var flag = new int[n];
        long count = 0;
        for (int k = 0; k < n; k++)
        {
            parent[k] = -1;
            flag[k] = k;
            foreach (int original in graph.GetNeighbors(perm[k]))
            {
                int i = iperm[original];
                if (i >= k)
                {
                    continue;
                }

                while (flag[i] != k)
                {
                    if (parent[i] == -1)
                    {
                        parent[i] = k;
                    }

                    count++;
                    flag[i] = k;
                    i = parent[i];
                }
            }
        }

        return count;
    }

    public static int[] Identity(int n) => [.. Enumerable.Range(0, n)];
}
