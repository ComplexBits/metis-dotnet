// Reorders sparse symmetric matrices with nested dissection, so that their Cholesky factors have
// fewer nonzeros and take less memory and time to compute.
using Metis;

Console.WriteLine("Nonzeros in the Cholesky factor L of a 2D Laplacian");
Console.WriteLine();
Console.WriteLine($"{"grid",9} {"rows",7} {"lower(A)",9} {"natural",10} {"METIS",10} {"saved",6}");

foreach (int size in new[] { 10, 30, 100, 200 })
{
    MetisGraph graph = LaplacianPattern(size);
    GraphOrdering ordering = graph.ComputeOrdering();

    int[] natural = [.. Enumerable.Range(0, graph.VertexCount)];
    long before = CountFactorNonzeros(graph, natural, natural);
    long after = CountFactorNonzeros(graph, ordering.Permutation, ordering.InversePermutation);

    int lower = graph.VertexCount + graph.EdgeCount;
    Console.WriteLine($"{$"{size} x {size}",9} {graph.VertexCount,7} {lower,9} {before,10} {after,10} {1 - (double)after / before,6:P0}");
}

// The sparsity pattern of the 5-point Laplacian on a size x size grid. Vertices are matrix rows, and
// an edge (i, j) stands for the nonzeros at (i, j) and (j, i). The diagonal is left out, because METIS
// graphs have no self-loops.
static MetisGraph LaplacianPattern(int size)
{
    // Solvers usually have the matrix in CSR form already. Without its diagonal, those arrays are what
    // METIS needs.
    var rowStart = new List<int> { 0 };
    var columns = new List<int>();
    for (int row = 0; row < size * size; row++)
    {
        int x = row % size, y = row / size;
        if (y > 0)
        {
            columns.Add(row - size);
        }

        if (x > 0)
        {
            columns.Add(row - 1);
        }

        if (x + 1 < size)
        {
            columns.Add(row + 1);
        }

        if (y + 1 < size)
        {
            columns.Add(row + size);
        }

        rowStart.Add(columns.Count);
    }

    return MetisGraph.FromCsr([.. rowStart], [.. columns]);
}

// Counts the nonzeros of L, where L * L^T is the matrix with its rows and columns reordered, without
// computing any values. Row i of the reordered matrix is row permutation[i] of the original, and row v
// of the original moves to inverse[v].
static long CountFactorNonzeros(MetisGraph graph, ReadOnlySpan<int> permutation, ReadOnlySpan<int> inverse)
{
    int n = graph.VertexCount;
    var parent = new int[n]; // the elimination tree
    var visited = new int[n];
    long nonzeros = n; // the diagonal
    for (int i = 0; i < n; i++)
    {
        parent[i] = -1;
        visited[i] = i;

        // Row i of L is nonzero in every column on the tree paths from the nonzeros of row i of the
        // matrix up towards i.
        foreach (int neighbor in graph.GetNeighbors(permutation[i]))
        {
            for (int j = inverse[neighbor]; j < i && visited[j] != i; j = parent[j])
            {
                if (parent[j] == -1)
                {
                    parent[j] = i;
                }

                visited[j] = i;
                nonzeros++;
            }
        }
    }

    return nonzeros;
}
