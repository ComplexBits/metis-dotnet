namespace Metis.Tests;

/// <summary>Small meshes, as one node list per element.</summary>
internal static class TestMeshes
{
    /// <summary>
    /// A rectangle of rows × columns squares, each cut into two triangles. The corners are numbered row by
    /// row, so there are (rows + 1) × (columns + 1) nodes.
    /// </summary>
    public static int[][] Triangles(int rows, int columns) =>
    [
        .. from square in Squares(rows, columns)
           from triangle in new int[][] { [square[0], square[1], square[3]], [square[1], square[2], square[3]] }
           select triangle,
    ];

    /// <summary>The same rectangle without the cuts.</summary>
    public static int[][] Squares(int rows, int columns)
    {
        int width = columns + 1;
        return
        [
            .. from row in Enumerable.Range(0, rows)
               from column in Enumerable.Range(0, columns)
               let corner = row * width + column
               select new[] { corner, corner + 1, corner + width + 1, corner + width },
        ];
    }

    /// <summary>Elements with 2 to 8 random nodes, so of mixed types. Not every node is in one.</summary>
    public static int[][] Mixed(int nodeCount, int elementCount, int seed)
    {
        // Nodes with close numbers, so that elements often share several.
        var random = new Random(seed);
        return
        [
            .. Enumerable.Range(0, elementCount).Select(_ =>
            {
                int size = random.Next(2, 9), start = random.Next(nodeCount - 12);
                return Enumerable.Range(start, 12).OrderBy(_ => random.Next()).Take(size).ToArray();
            }),
        ];
    }

    public static int[] Offsets(int[][] elements)
    {
        var offsets = new int[elements.Length + 1];
        for (int i = 0; i < elements.Length; i++)
        {
            offsets[i + 1] = offsets[i] + elements[i].Length;
        }

        return offsets;
    }

    public static int[] Nodes(int[][] elements) => [.. elements.SelectMany(nodes => nodes)];

    /// <summary>The dual graph by its definition, comparing all pairs of elements.</summary>
    public static MetisGraph DualGraph(int[][] elements, int ncommon) => MetisGraph.FromEdges(
        elements.Length,
        from i in Enumerable.Range(0, elements.Length)
        from j in Enumerable.Range(0, i)
        let shared = elements[i].Intersect(elements[j]).Count()
        let smallest = Math.Min(elements[i].Length, elements[j].Length)
        where shared > 0 && shared >= Math.Min(ncommon, smallest - 1)
        select (i, j));

    /// <summary>The nodal graph by its definition.</summary>
    public static MetisGraph NodalGraph(int nodeCount, int[][] elements) => MetisGraph.FromEdges(
        nodeCount,
        from element in elements
        from a in element
        from b in element
        where a < b
        select (a, b));
}
