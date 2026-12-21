// Splits a grid into equal parts that share as few edges as possible, and compares the two METIS
// partitioning methods with simply cutting the vertex list into equal slices.
using Metis;

const int Width = 32;
const int Height = 12;
const int PartCount = 6;

// Each cell is a vertex, joined to the cells to its right and below it. Listing an edge once is enough.
var edges = new List<(int From, int To)>();
for (int y = 0; y < Height; y++)
{
    for (int x = 0; x < Width; x++)
    {
        int cell = y * Width + x;
        if (x + 1 < Width)
        {
            edges.Add((cell, cell + 1));
        }

        if (y + 1 < Height)
        {
            edges.Add((cell, cell + Width));
        }
    }
}

MetisGraph graph = MetisGraph.FromEdges(Width * Height, edges);
Console.WriteLine($"Grid of {Width} x {Height}: {graph.VertexCount} vertices, {graph.EdgeCount} edges, {PartCount} parts");

// The obvious split, without METIS: equal slices of the vertex list.
int[] slices = Enumerable.Range(0, graph.VertexCount).Select(v => v * PartCount / graph.VertexCount).ToArray();
Print("Slices of the vertex list", slices, graph.ComputeEdgeCut(slices));

// Try 10 partitions and keep the best. The seed makes the result the same on every run.
var options = new PartitionOptions { Attempts = 10, Seed = 1 };

// Recursive bisection splits the graph in two, then splits the halves. METIS recommends it for up to 8 parts.
GraphPartition recursive = graph.PartitionRecursive(PartCount, options);
Print("PartitionRecursive", recursive.Parts, recursive.EdgeCut);

// K-way partitioning makes all parts at once. It is faster for many parts, and lets part sizes
// differ by 3% unless UFactor says otherwise.
GraphPartition kway = graph.PartitionKway(PartCount, options);
Print("PartitionKway", kway.Parts, kway.EdgeCut);

static void Print(string title, ReadOnlySpan<int> parts, long edgeCut)
{
    var sizes = new int[PartCount];
    foreach (int part in parts)
    {
        sizes[part]++;
    }

    Console.WriteLine();
    Console.WriteLine($"{title}: {edgeCut} edges cut, part sizes {string.Join(", ", sizes)}");
    for (int y = 0; y < Height; y++)
    {
        Console.Write("  ");
        for (int x = 0; x < Width; x++)
        {
            Console.Write((char)('A' + parts[y * Width + x]));
        }

        Console.WriteLine();
    }
}
