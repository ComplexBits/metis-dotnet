namespace Metis.Tests;

/// <summary>
/// <see cref="MetisGraph.PartitionKwayBestOf"/> and <see cref="MetisGraph.PartitionRecursiveBestOf"/> must
/// return what trying the seeds one by one and picking the best partition by hand gives.
/// </summary>
public class BestOfTests
{
    public static TheoryData<bool> Methods => [true, false];

    [Theory]
    [MemberData(nameof(Methods))]
    public void LowestCutWins(bool kway)
    {
        // All of these partitions are balanced, so only the cut counts. Several seeds share the lowest one.
        var graph = TestGraphs.Grid(30, 30);
        var expected = Enumerable.Range(100, 40).Select(seed => Partition(graph, 4, kway, new() { Seed = seed })).MinBy(p => p.EdgeCut)!;

        var best = BestOf(graph, 4, 40, kway, new() { Seed = 100 });

        Assert.Equal((expected.EdgeCut, expected.Seed), (best.EdgeCut, best.Seed));
        Assert.Equal(expected.ToArray(), best.ToArray());
        Assert.True(best.EdgeCut < Partition(graph, 4, kway, new() { Seed = 100 }).EdgeCut);
    }

    [Fact]
    public void LowestCommunicationVolumeWins()
    {
        var graph = TestGraphs.Irregular(400, 600, seed: 3);
        var options = new PartitionOptions { Objective = PartitionObjective.CommunicationVolume };
        var candidates = Enumerable.Range(1, 40).Select(seed => graph.PartitionKway(6, options with { Seed = seed })).ToArray();
        Assert.NotEqual(candidates.MinBy(p => p.EdgeCut)!.Seed, candidates.MinBy(p => p.ObjectiveValue)!.Seed);

        var best = graph.PartitionKwayBestOf(6, 40, options with { Seed = 1 });

        Assert.Equal(candidates.MinBy(p => p.ObjectiveValue)!.Seed, best.Seed);
    }

    /// <summary>
    /// METIS can exceed the tolerance when the vertices have different weights. Such a partition can have
    /// the lowest cut, but it is not what the caller asked for.
    /// </summary>
    [Theory]
    [InlineData(false, 1, 4, null, true)]
    [InlineData(false, 1, 4, 10, true)]
    [InlineData(false, 2, 5, null, true)]
    [InlineData(false, 2, 5, 20, true)]
    [InlineData(true, 2, 4, 5, true)]
    [InlineData(false, 1, 5, null, false)] // No seed gives a balanced partition.
    public void BalanceComesBeforeTheCut(bool kway, int constraints, int partCount, int? ufactor, bool canBeBalanced)
    {
        double tolerance = 1 + (ufactor ?? (constraints == 1 ? 1 : 10)) / 1000.0;
        AssertBalanceBeatsCut(kway, constraints, partCount, new() { UFactor = ufactor }, [.. Enumerable.Repeat(tolerance, constraints)], canBeBalanced);
    }

    [Fact]
    public void EveryConstraintHasItsOwnTolerance() =>
        AssertBalanceBeatsCut(false, 2, 4, new() { ImbalanceTolerances = [1.2f, 1.02f], UFactor = 500 }, [1.2, 1.02]);

    [Fact]
    public void BalanceIsMeasuredAgainstTheTargets() =>
        AssertBalanceBeatsCut(false, 1, 3, new() { TargetPartWeights = [0.5f, 0.3f, 0.2f], UFactor = 5 }, [1.005]);

    [Theory]
    [MemberData(nameof(Methods))]
    public void ResultDoesNotDependOnTheNumberOfThreads(bool kway)
    {
        // Every seed cuts 5 edges, so the first one has to win, whichever call finishes first.
        var graph = TestGraphs.Ring(200);

        for (int i = 0; i < 10; i++)
        {
            var best = BestOf(graph, 5, 60, kway, new() { Seed = 1 }, new() { MaxDegreeOfParallelism = 1 + i });
            Assert.Equal((5, 1), (best.EdgeCut, best.Seed));
        }
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void SeedGivesTheSamePartitionAgain(bool kway)
    {
        var graph = TestGraphs.Grid(30, 30);
        var best = BestOf(graph, 5, 20, kway, null);

        var again = Partition(graph, 5, kway, new() { Seed = best.Seed });

        Assert.Equal(best.Seed, again.Seed);
        Assert.Equal(best.ToArray(), again.ToArray());
    }

    /// <summary>So that the best of many seeds is never worse than a call without a seed.</summary>
    [Theory]
    [MemberData(nameof(Methods))]
    public void FirstSeedIsTheDefaultOfMetis(bool kway)
    {
        var graph = TestGraphs.Irregular(500, 1000, seed: 8);
        var plain = Partition(graph, 7, kway, null);

        var bestOfOne = BestOf(graph, 7, 1, kway, null);
        var seeded = Partition(graph, 7, kway, new() { Seed = plain.Seed });

        Assert.Equal(plain.Seed, bestOfOne.Seed);
        Assert.Equal(plain.ToArray(), bestOfOne.ToArray());
        Assert.Equal(plain.ToArray(), seeded.ToArray());
    }

    [Fact]
    public void WeightsMayNeed64Bits()
    {
        const long Unit = 3_000_000_000;
        var light = WeightedGrid(16, 16, 1);
        var heavy = WeightedGrid(16, 16, 1, Unit);

        var expected = light.PartitionRecursiveBestOf(4, 40);
        var best = heavy.PartitionRecursiveBestOf(4, 40);

        Assert.Equal((expected.Seed, expected.EdgeCut * Unit), (best.Seed, best.EdgeCut));
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void SinglePartAndEmptyGraphsWork(bool kway)
    {
        Assert.Equal(new int[8], BestOf(TestGraphs.Ring(8), 1, 10, kway, null).ToArray());
        Assert.Empty(BestOf(MetisGraph.FromEdges(0, Array.Empty<(int, int)>()), int.MaxValue, 10, kway, null).ToArray());
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void ErrorsAreThrownAsByASingleCall(bool kway)
    {
        var graph = TestGraphs.Ring(8);

        Assert.Equal("seedCount", Assert.Throws<ArgumentOutOfRangeException>(() => BestOf(graph, 2, 0, kway, null)).ParamName);
        Assert.Equal("partCount", Assert.Throws<ArgumentOutOfRangeException>(() => BestOf(graph, 0, 10, kway, null)).ParamName);
        Assert.Throws<ArgumentException>(() => BestOf(graph, 2, 10, kway, new() { ImbalanceTolerances = [1.1f, 1.1f] }));
        Assert.Equal(MetisStatus.ErrorInput, Assert.Throws<MetisException>(() => BestOf(graph, 2, 10, kway, new() { Iterations = 0 })).Status);
    }

    [Fact]
    public void CanBeCancelled()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            TestGraphs.Ring(8).PartitionKwayBestOf(2, 10, null, new() { CancellationToken = source.Token }));
    }

    /// <summary>
    /// Compares the result with the best of 60 single calls, on a graph for which the lowest cut is over the
    /// tolerance and another seed gives a more balanced partition.
    /// </summary>
    private static void AssertBalanceBeatsCut(
        bool kway, int constraints, int partCount, PartitionOptions options, double[] tolerances, bool canBeBalanced = true)
    {
        var graph = WeightedGrid(16, 16, constraints);
        var candidates = Enumerable.Range(1, 60).Select(seed => Partition(graph, partCount, kway, options with { Seed = seed })).ToArray();
        var expected = candidates.OrderBy(GetExcess).ThenBy(p => p.EdgeCut).First();
        Assert.True(expected.EdgeCut > candidates.Min(p => p.EdgeCut), "This case tests nothing, because the lowest cut is balanced.");
        Assert.Equal(canBeBalanced, GetExcess(expected) == 0);

        var best = BestOf(graph, partCount, 60, kway, options with { Seed = 1 });

        Assert.Equal((expected.EdgeCut, expected.Seed), (best.EdgeCut, best.Seed));

        double GetExcess(GraphPartition partition)
        {
            double excess = 0;
            for (int c = 0; c < constraints; c++)
            {
                var weights = new double[partCount];
                for (int v = 0; v < graph.VertexCount; v++)
                {
                    weights[partition[v]] += graph.VertexWeights[v * constraints + c];
                }

                for (int p = 0; p < partCount; p++)
                {
                    double target = weights.Sum() * (options.TargetPartWeights?[p * constraints + c] ?? 1.0 / partCount);
                    excess = Math.Max(excess, weights[p] / target - tolerances[c]);
                }
            }

            // METIS counts a partition as balanced up to this much over the tolerance.
            return excess <= 0.00055 ? 0 : excess;
        }
    }

    /// <summary>A grid with vertex weights of 1 to 30 units, and edges that weigh one unit.</summary>
    private static MetisGraph WeightedGrid(int rows, int columns, int constraints, long unit = 1)
    {
        var shape = TestGraphs.Grid(rows, columns);
        var random = new Random(7);
        var builder = new MetisGraphBuilder(shape.VertexCount, constraints);
        for (int u = 0; u < shape.VertexCount; u++)
        {
            builder.SetVertexWeights(u, [.. Enumerable.Range(0, constraints).Select(_ => unit * random.Next(1, 31))]);
            foreach (int v in shape.GetNeighbors(u))
            {
                builder.AddEdge(u, v, unit);
            }
        }

        return builder.Build();
    }

    private static GraphPartition Partition(MetisGraph graph, int partCount, bool kway, PartitionOptions? options) =>
        kway ? graph.PartitionKway(partCount, options) : graph.PartitionRecursive(partCount, options);

    private static GraphPartition BestOf(
        MetisGraph graph, int partCount, int seedCount, bool kway, PartitionOptions? options, ParallelOptions? parallelOptions = null) =>
        kway
            ? graph.PartitionKwayBestOf(partCount, seedCount, options, parallelOptions)
            : graph.PartitionRecursiveBestOf(partCount, seedCount, options, parallelOptions);
}
