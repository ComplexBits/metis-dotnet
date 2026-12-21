using System.Runtime.InteropServices;
using Metis;

// Partitions a 10 x 10 grid through the packaged library and checks the result, and that a
// RID-specific publish put the native library next to the managed assembly.
string nativeFile = OperatingSystem.IsWindows() ? "metis.dll" : OperatingSystem.IsMacOS() ? "libmetis.dylib" : "libmetis.so";
Console.WriteLine($"{RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}, .NET {Environment.Version}");
Console.WriteLine($"Managed: {typeof(MetisGraph).Assembly.Location}");

int failures = 0;
void Check(bool ok, string what)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}");
    failures += ok ? 0 : 1;
}

Check(File.Exists(Path.Combine(AppContext.BaseDirectory, nativeFile)), $"{nativeFile} is next to the app");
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

return failures == 0 ? 0 : 1;
