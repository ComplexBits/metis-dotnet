using System.Runtime.InteropServices;
using Metis;

// Partitions a 10 x 10 grid through both packaged libraries and checks the result, and that a
// RID-specific publish put the native libraries next to the managed assembly.
string[] nativeFiles = OperatingSystem.IsWindows() ? ["metis.dll", "metis64.dll"]
    : OperatingSystem.IsMacOS() ? ["libmetis.dylib", "libmetis64.dylib"]
    : ["libmetis.so", "libmetis64.so"];
Console.WriteLine($"{RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}, .NET {Environment.Version}");
Console.WriteLine($"Managed: {typeof(MetisGraph).Assembly.Location}");

int failures = 0;
void Check(bool ok, string what)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}");
    failures += ok ? 0 : 1;
}

foreach (string nativeFile in nativeFiles)
{
    Check(File.Exists(Path.Combine(AppContext.BaseDirectory, nativeFile)), $"{nativeFile} is next to the app");
}

Check(File.Exists(typeof(MetisGraph).Assembly.Location), "Metis.Net.dll is next to the app");

var adjacency = new int[100][];
for (int v = 0; v < 100; v++)
{
    int r = v / 10, c = v % 10;
    adjacency[v] = new[] { (r - 1, c), (r + 1, c), (r, c - 1), (r, c + 1) }
        .Where(p => p.Item1 is >= 0 and < 10 && p.Item2 is >= 0 and < 10)
        .Select(p => p.Item1 * 10 + p.Item2)
        .ToArray();
}

var graph = MetisGraph.FromAdjacencyList(adjacency);
var partition = graph.PartitionKway(4);
var sizes = partition.GetPartSizes();
Console.WriteLine($"4-way partition: sizes {string.Join(", ", sizes)}, edge cut {partition.EdgeCut}");
Check(sizes.All(s => s is >= 20 and <= 30), "parts are balanced");
Check(partition.EdgeCut is >= 20 and <= 30, "edge cut is near the optimum of 20");

var ordering = graph.ComputeOrdering();
Check(ordering.Permutation.ToArray().Order().SequenceEqual(Enumerable.Range(0, 100)), "nested dissection returns a permutation");

// The same grid with 64-bit integers, and edge weights that need them.
const long EdgeWeight = 5_000_000_000;
long[] xadj = [.. graph.Xadj], adjncy = [.. graph.Adjacency], adjwgt = new long[adjncy.Length], part = new long[100];
Array.Fill(adjwgt, EdgeWeight);
var status = MetisNative.PartGraphKway(xadj, adjncy, 4, part, out long cut, adjwgt: adjwgt);
Console.WriteLine($"4-way partition with 64-bit integers: {status}, edge cut {cut}");
Check(status == MetisStatus.Ok, "the 64-bit library partitions the grid");
Check(cut == EdgeWeight * graph.ComputeEdgeCut([.. part.Select(p => (int)p)]), "the edge cut is right and does not overflow");

return failures == 0 ? 0 : 1;
