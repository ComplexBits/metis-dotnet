using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Metis.Tests;

/// <summary>
/// METIS seeds every call, and the packaged native library keeps GKlib's random number state per
/// thread, so seeded results must not change when other METIS calls run at the same time.
/// </summary>
public class ReproducibilityTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SameSeedGivesSameResult(bool kway)
    {
        var graph = TestGraphs.Grid(25, 25);
        var options = new PartitionOptions { Seed = 42, Attempts = 2 };

        var first = Partition(graph, kway, options);
        var second = Partition(graph, kway, options);

        Assert.Equal(first.ToArray(), second.ToArray());
        Assert.Equal(first.ObjectiveValue, second.ObjectiveValue);
    }

    [Fact]
    public void SameSeedGivesSameOrdering()
    {
        var graph = TestGraphs.Grid(20, 20);
        var options = new OrderingOptions { Seed = 42 };

        var first = graph.ComputeOrdering(options);
        var second = graph.ComputeOrdering(options);

        Assert.Equal(first.Permutation.ToArray(), second.Permutation.ToArray());
    }

    /// <summary>
    /// The expected values are what every platform gives. A new METIS version or patch can change them;
    /// native/test/options.c compares many more cases in the same way.
    /// </summary>
    [Fact]
    public void SameSeedGivesSameResultOnEveryPlatform()
    {
        var graph = TestGraphs.Grid(60, 60);
        var options = new PartitionOptions { Seed = 42 };

        var kway = graph.PartitionKway(7, options);
        var recursive = graph.PartitionRecursive(7, options);
        var ordering = graph.ComputeOrdering(new OrderingOptions { Seed = 42 });

        Assert.Equal((250L, "97357CD75CBF3C08", 232L, "8BE5D558C1948D13", "1F2D72602D35F643"), (
            kway.EdgeCut, Fingerprint(kway.ToArray()),
            recursive.EdgeCut, Fingerprint(recursive.ToArray()),
            Fingerprint(ordering.Permutation)));
    }

    /// <summary>See <see cref="SameSeedGivesSameResultOnEveryPlatform"/>.</summary>
    [Fact]
    public void MeshesGiveSameResultOnEveryPlatform()
    {
        var mesh = MetisMesh.FromElements(41 * 41, TestMeshes.Triangles(40, 40));
        var options = new PartitionOptions { Seed = 42 };

        var dual = mesh.PartitionDual(7, commonNodes: 2, options);
        var nodal = mesh.PartitionNodal(7, options);

        Assert.Equal((154L, "1098EA5700E208BF", "796588577630CD3B", 289L, "DD9D417141E6BB06", "411BBDA31319D840"), (
            dual.ObjectiveValue, Fingerprint(dual.ElementParts), Fingerprint(dual.NodeParts),
            nodal.ObjectiveValue, Fingerprint(nodal.ElementParts), Fingerprint(nodal.NodeParts)));
    }

    [Fact]
    public void SeededResultsAreReproducibleUnderConcurrency()
    {
        var graph = TestGraphs.Grid(30, 30);
        var seeded = new PartitionOptions { Seed = 7 };
        var other = new PartitionOptions { Seed = 12345 };
        int[] expected = graph.PartitionKway(6, seeded).ToArray();

        // Seeded calls on several threads, interleaved with calls that use other seeds and the default seed.
        var results = new int[32][];
        Parallel.For(0, 64, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            if (i % 2 == 0)
            {
                results[i / 2] = graph.PartitionKway(6, seeded).ToArray();
            }
            else if (i % 4 == 1)
            {
                graph.PartitionKway(5, other);
            }
            else
            {
                graph.PartitionRecursive(4);
            }
        });

        Assert.All(results, result => Assert.Equal(expected, result));
    }

    private static string Fingerprint(ReadOnlySpan<int> values) =>
        Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(values)))[..16];

    private static GraphPartition Partition(MetisGraph graph, bool kway, PartitionOptions options) =>
        kway ? graph.PartitionKway(5, options) : graph.PartitionRecursive(5, options);
}
