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

    /// <summary>
    /// The expected values for <c>Glibc</c> come from conda-forge's METIS 5.2.1 for Linux, and those for
    /// <c>GKlib</c> from unmodified METIS built with <c>GKRAND</c>. native/test/stock compares many more cases,
    /// also with METIS built on Windows.
    /// </summary>
    [Theory]
    [InlineData(MetisRandomGenerator.Glibc, 265, "1869EB2F163D835E", 247, "266549A00C171D3A", "A1733F286FEA6D7C")]
    [InlineData(MetisRandomGenerator.WindowsCrt, 253, "FB3051AB05F60D07", 226, "8BB2BC6BBCAAAEBE", "B5029E1299B5CA8F")]
    [InlineData(MetisRandomGenerator.GKlib, 254, "D3CA43A93D419C4A", 240, "3342A4BA39372219", "531A8C88207368E7")]
    public void OtherGeneratorsGiveTheResultsOfOtherMetisBuilds(
        MetisRandomGenerator generator, long kwayCut, string kwayParts, long recursiveCut, string recursiveParts, string permutation)
    {
        var graph = TestGraphs.Grid(60, 60);
        var options = new PartitionOptions { Seed = 42, RandomGenerator = generator };

        var kway = graph.PartitionKway(7, options);
        var recursive = graph.PartitionRecursive(7, options);
        var ordering = graph.ComputeOrdering(new OrderingOptions { Seed = 42, RandomGenerator = generator });

        Assert.Equal((kwayCut, kwayParts, recursiveCut, recursiveParts, permutation), (
            kway.EdgeCut, Fingerprint(kway.ToArray()),
            recursive.EdgeCut, Fingerprint(recursive.ToArray()),
            Fingerprint(ordering.Permutation)));
    }

    /// <summary>See <see cref="OtherGeneratorsGiveTheResultsOfOtherMetisBuilds"/>.</summary>
    [Theory]
    [InlineData(MetisRandomGenerator.Glibc, 149, "06E381C46BB5E5C5", "86FB6259E835567F", 289, "7241D6D99F26B3EB", "39572BE0F917B764")]
    [InlineData(MetisRandomGenerator.WindowsCrt, 148, "A6BEFCCBC8B7C1AB", "2F9524BFE90C0CF1", 288, "9893F9008A87EBC1", "A0600FA484D35736")]
    [InlineData(MetisRandomGenerator.GKlib, 148, "3A1BA402F5378A3D", "DF0FDC8509E72345", 290, "5BD6C278048097A6", "842CD3822F795956")]
    public void OtherGeneratorsGiveTheMeshResultsOfOtherMetisBuilds(
        MetisRandomGenerator generator, long dualCut, string dualElements, string dualNodes, long nodalCut, string nodalElements, string nodalNodes)
    {
        var mesh = MetisMesh.FromElements(41 * 41, TestMeshes.Triangles(40, 40));
        var options = new PartitionOptions { Seed = 42, RandomGenerator = generator };

        var dual = mesh.PartitionDual(7, commonNodes: 2, options);
        var nodal = mesh.PartitionNodal(7, options);

        Assert.Equal((dualCut, dualElements, dualNodes, nodalCut, nodalElements, nodalNodes), (
            dual.ObjectiveValue, Fingerprint(dual.ElementParts), Fingerprint(dual.NodeParts),
            nodal.ObjectiveValue, Fingerprint(nodal.ElementParts), Fingerprint(nodal.NodeParts)));
    }

    [Fact]
    public void CallsWithDifferentGeneratorsDoNotAffectEachOther()
    {
        var graph = TestGraphs.Grid(30, 30);
        PartitionOptions?[] options =
        [
            null,
            .. Enum.GetValues<MetisRandomGenerator>().Select(generator => new PartitionOptions { Seed = 7, RandomGenerator = generator }),
        ];
        int[][] expected = [.. options.Select(o => graph.PartitionKway(6, o).ToArray())];

        // More calls than threads, so every thread also switches from one generator to another.
        var results = new int[100][];
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            results[i] = graph.PartitionKway(6, options[i % options.Length]).ToArray());

        Assert.Equal(options.Length, expected.Select(parts => Fingerprint(parts)).Distinct().Count());
        for (int i = 0; i < results.Length; i++)
        {
            Assert.Equal(expected[i % options.Length], results[i]);
        }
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
