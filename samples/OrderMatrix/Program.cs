// Reorders sparse symmetric matrices with nested dissection, so that their Cholesky factors have
// fewer nonzeros and take less memory and time to compute. Draws the smallest one before and after as an
// SVG image.
//
//   dotnet run [output.svg]
using System.Text;
using Metis;

string output = args.Length > 0 ? args[0] : "factor.svg";

Console.WriteLine("Nonzeros in the Cholesky factor L of a 2D Laplacian");
Console.WriteLine();
Console.WriteLine($"{"grid",9} {"rows",7} {"lower(A)",9} {"natural",10} {"METIS",10} {"saved",6}");

foreach (int size in new[] { 10, 30, 100, 200 })
{
    MetisGraph graph = LaplacianPattern(size);
    GraphOrdering ordering = graph.ComputeOrdering();

    int[] natural = [.. Enumerable.Range(0, graph.VertexCount)];
    long before = FactorNonzeros(graph, natural, natural).LongCount();
    long after = FactorNonzeros(graph, ordering.Permutation.ToArray(), ordering.InversePermutation.ToArray()).LongCount();

    int lower = graph.VertexCount + graph.EdgeCount;
    Console.WriteLine($"{$"{size} x {size}",9} {graph.VertexCount,7} {lower,9} {before,10} {after,10} {1 - (double)after / before,6:P0}");
}

File.WriteAllText(output, Draw());
Console.WriteLine();
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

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

// Finds the nonzeros of L, where L * L^T is the matrix with its rows and columns reordered, without
// computing any values. Row i of the reordered matrix is row permutation[i] of the original, and row v
// of the original moves to inverse[v].
static IEnumerable<(int Row, int Column)> FactorNonzeros(MetisGraph graph, int[] permutation, int[] inverse)
{
    int n = graph.VertexCount;
    var parent = new int[n]; // the elimination tree
    var visited = new int[n];
    for (int i = 0; i < n; i++)
    {
        parent[i] = -1;
        visited[i] = i;
        yield return (i, i);

        // Row i of L is nonzero in every column on the tree paths from the nonzeros of row i of the
        // matrix up towards i. The copy is needed because an iterator cannot keep a span.
        foreach (int neighbor in graph.GetNeighbors(permutation[i]).ToArray())
        {
            for (int j = inverse[neighbor]; j < i && visited[j] != i; j = parent[j])
            {
                if (parent[j] == -1)
                {
                    parent[j] = i;
                }

                visited[j] = i;
                yield return (i, j);
            }
        }
    }
}

// Draws a 10 x 10 grid and the nonzeros of L, first with the rows in natural order and then in METIS order.
string Draw()
{
    const int Size = 10;
    MetisGraph graph = LaplacianPattern(Size);
    GraphOrdering ordering = graph.ComputeOrdering();
    int[] natural = [.. Enumerable.Range(0, graph.VertexCount)];

    var svg = new StringBuilder();
    svg.AppendLine("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 1280 1350' font-family='sans-serif' font-size='28' fill='#191919'>");
    svg.AppendLine("<rect width='1280' height='1350' fill='#ffffff'/>");
    DrawOrder(20, "Natural order", natural, natural);
    DrawOrder(660, "METIS order", ordering.Permutation.ToArray(), ordering.InversePermutation.ToArray());
    svg.AppendLine("</svg>");
    return svg.ToString();

    void DrawOrder(int left, string title, int[] permutation, int[] inverse)
    {
        var nonzeros = FactorNonzeros(graph, permutation, inverse).ToList();

        // METIS numbers one half of the grid, then the other half, and then the separator between them. To
        // find where these start, walk down the elimination tree from the last row. The separator is a line
        // without branches, and the halves are the two branches below it. Natural order has no branches.
        var children = nonzeros
            .Where(entry => entry.Row != entry.Column)
            .GroupBy(entry => entry.Column, entry => entry.Row)
            .ToLookup(column => column.Min(), column => column.Key);
        int separator = graph.VertexCount - 1;
        while (children[separator].Count() == 1)
        {
            separator--;
        }

        int secondHalf = children[separator].Any() ? children[separator].Min() + 1 : graph.VertexCount;
        string ColorOf(int row) => row < secondHalf ? "#257de0" : row < separator ? "#f47230" : "#191919";

        svg.AppendLine($"<g transform='translate({left},0)'>");
        svg.AppendLine($"<text y='40'>{title}</text>");
        svg.AppendLine("<g font-size='22' fill='#ffffff' text-anchor='middle'>");
        for (int v = 0; v < graph.VertexCount; v++)
        {
            int x = v % Size * 60, y = v / Size * 60 + 60, row = inverse[v];
            svg.AppendLine($"<rect x='{x}' y='{y}' width='58' height='58' fill='{ColorOf(row)}'/>");
            svg.AppendLine($"<text x='{x + 29}' y='{y + 37}'>{row + 1}</text>");
        }

        svg.AppendLine("</g>");
        svg.AppendLine($"<text y='712'>L has {nonzeros.Count} nonzeros</text>");
        svg.AppendLine("<rect y='730' width='600' height='600' fill='#f4f4f4'/>");
        foreach (var (row, column) in nonzeros)
        {
            // The nonzeros that the matrix does not have, only its factor, are lighter.
            bool isInMatrix = row == column || graph.GetNeighbors(permutation[row]).Contains(permutation[column]);
            svg.AppendLine($"<rect x='{column * 6}' y='{row * 6 + 730}' width='5' height='5' fill='{ColorOf(row)}' fill-opacity='{(isInMatrix ? "1" : "0.4")}'/>");
        }

        svg.AppendLine("</g>");
    }
}
