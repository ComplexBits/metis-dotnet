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

    private static GraphPartition Partition(MetisGraph graph, bool kway, PartitionOptions options) =>
        kway ? graph.PartitionKway(5, options) : graph.PartitionRecursive(5, options);
}
