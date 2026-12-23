namespace Metis.Tests;

public class PartitionTests
{
    public static TheoryData<bool> Methods => new() { true, false };

    private static GraphPartition Partition(MetisGraph graph, int parts, bool kway, PartitionOptions? options = null) =>
        kway ? graph.PartitionKway(parts, options) : graph.PartitionRecursive(parts, options);

    private static void AssertValid(MetisGraph graph, GraphPartition partition, int parts)
    {
        Assert.Equal(parts, partition.PartCount);
        Assert.Equal(graph.VertexCount, partition.Parts.Length);
        foreach (int p in partition.Parts)
        {
            Assert.InRange(p, 0, parts - 1);
        }

        Assert.Equal(graph.ComputeEdgeCut(partition.Parts), partition.EdgeCut);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void TwoCliquesAreSplitAtTheirBridge(bool kway)
    {
        var graph = TestGraphs.TwoCliquesWithBridge(6);

        var partition = Partition(graph, 2, kway);

        AssertValid(graph, partition, 2);
        Assert.Equal(1, partition.EdgeCut);
        Assert.Equal(1, partition.ObjectiveValue);
        int left = partition[0];
        for (int v = 0; v < 6; v++)
        {
            Assert.Equal(left, partition[v]);
            Assert.NotEqual(left, partition[v + 6]);
        }
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void RingIsBisectedWithTwoCutEdges(bool kway)
    {
        var graph = TestGraphs.Ring(16);

        var partition = Partition(graph, 2, kway);

        AssertValid(graph, partition, 2);
        Assert.Equal(2, partition.EdgeCut);
        Assert.Equal([8, 8], partition.GetPartSizes());
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void ManualExampleIsBisectedNearOptimally(bool kway)
    {
        // The 3 x 5 grid from the METIS manual. The best bisection into 7 + 8 vertices cuts 3 edges.
        // 15 vertices cannot be split within the default 3% imbalance, so allow 10%.
        var graph = MetisGraph.FromCsr(TestGraphs.ManualXadj, TestGraphs.ManualAdjncy);

        var partition = Partition(graph, 2, kway, new PartitionOptions { UFactor = 100 });

        AssertValid(graph, partition, 2);
        Assert.InRange(partition.EdgeCut, 3, 5);
        Assert.All(partition.GetPartSizes(), size => Assert.InRange(size, 6, 9));
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void GridIsSplitIntoBalancedQuarters(bool kway)
    {
        // The optimal 4-way partition of a 16 x 16 grid is four 8 x 8 quadrants, cutting 32 edges.
        var graph = TestGraphs.Grid(16, 16);

        var partition = Partition(graph, 4, kway);

        AssertValid(graph, partition, 4);
        Assert.InRange(partition.EdgeCut, 32, 48);
        Assert.All(partition.GetPartSizes(), size => Assert.InRange(size, 56, 72));
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void HeavyEdgesAreNotCut(bool kway)
    {
        // A ring of 8 where every edge but (1, 2) and (5, 6) is heavy. The only cheap balanced cut uses those two.
        var edges = Enumerable.Range(0, 8)
            .Select(i => (i, (i + 1) % 8, i is 1 or 5 ? 1 : 100))
            .ToArray();
        var graph = MetisGraph.FromEdges(8, edges);

        var partition = Partition(graph, 2, kway);

        AssertValid(graph, partition, 2);
        Assert.Equal(2, partition.EdgeCut);
        Assert.NotEqual(partition[1], partition[2]);
        Assert.NotEqual(partition[5], partition[6]);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void VertexWeightsAreBalanced(bool kway)
    {
        // An 8 x 32 grid whose left half weighs 3 per vertex and right half 1. The cheap cuts are
        // vertical (8 edges, against 32 for a horizontal one), and balancing weight rather than
        // vertex count moves the cut well into the heavy half, leaving far fewer vertices on that side.
        const int rows = 8, columns = 32;
        var weights = Enumerable.Range(0, rows * columns).Select(v => v % columns < columns / 2 ? 3 : 1).ToArray();
        var graph = MetisGraph.FromAdjacencyList(TestGraphs.GridAdjacency(rows, columns), weights);

        var partition = Partition(graph, 2, kway);

        AssertValid(graph, partition, 2);
        var partWeights = new int[2];
        for (int v = 0; v < graph.VertexCount; v++)
        {
            partWeights[partition[v]] += weights[v];
        }

        int half = weights.Sum() / 2;
        Assert.All(partWeights, w => Assert.InRange(w, half * 0.95, half * 1.05));
        var sizes = partition.GetPartSizes();
        Assert.True(Math.Abs(sizes[0] - sizes[1]) > 50, $"Part sizes {sizes[0]} and {sizes[1]} should differ because the weights do.");
    }

    [Fact]
    public void KwayHandlesManyParts()
    {
        var graph = TestGraphs.Grid(20, 20);

        var partition = graph.PartitionKway(8);

        AssertValid(graph, partition, 8);
        Assert.All(partition.GetPartSizes(), size => Assert.InRange(size, 40, 60));
        Assert.Equal(400, partition.GetVerticesByPart().Sum(part => part.Length));
    }

    [Fact]
    public void RecursiveHandlesOddPartCounts()
    {
        var graph = TestGraphs.Grid(15, 15);

        var partition = graph.PartitionRecursive(3);

        AssertValid(graph, partition, 3);
        Assert.All(partition.GetPartSizes(), size => Assert.InRange(size, 70, 80));
    }

    [Fact]
    public void TargetPartWeightsAreHonoured()
    {
        var graph = TestGraphs.Ring(20);

        var partition = graph.PartitionKway(2, new PartitionOptions { TargetPartWeights = [0.25f, 0.75f] });

        AssertValid(graph, partition, 2);
        var sizes = partition.GetPartSizes();
        Assert.InRange(sizes[0], 4, 6);
        Assert.InRange(sizes[1], 14, 16);
    }

    [Fact]
    public void CommunicationVolumeObjectiveIsSupportedByKway()
    {
        var graph = TestGraphs.Grid(10, 10);

        var partition = graph.PartitionKway(4, new PartitionOptions { Objective = PartitionObjective.CommunicationVolume });

        AssertValid(graph, partition, 4);
        Assert.True(partition.ObjectiveValue > 0);
    }

    [Fact]
    public void ContiguousPartsAreConnected()
    {
        var graph = TestGraphs.Grid(12, 12);

        var partition = graph.PartitionKway(6, new PartitionOptions { Contiguous = true, Seed = 7 });

        AssertValid(graph, partition, 6);
        foreach (var part in partition.GetVerticesByPart())
        {
            Assert.True(TestGraphs.IsConnected(graph, part), "Each part should be connected.");
        }
    }

    [Fact]
    public void ContiguousPartsMayBeEmpty()
    {
        // A star cannot be split into many contiguous parts of equal size, so METIS leaves parts
        // empty. Unpatched METIS 5.2.1 then read before the start of an array.
        var graph = TestGraphs.Star(14);

        for (int parts = 3; parts <= 12; parts++)
        {
            var partition = graph.PartitionKway(parts, new PartitionOptions { Contiguous = true });

            AssertValid(graph, partition, parts);
            Assert.All(partition.GetVerticesByPart(), part => Assert.True(TestGraphs.IsConnected(graph, part)));
        }
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void EveryConstraintIsBalanced(bool kway)
    {
        // Constraint 0 counts vertices. Constraint 1 only weighs the left half of the grid, so a
        // vertical cut through the middle, the cheapest for constraint 0 alone, would break it.
        const int rows = 16, columns = 32;
        var builder = new MetisGraphBuilder(rows * columns, constraintCount: 2);
        var adjacency = TestGraphs.GridAdjacency(rows, columns);
        for (int u = 0; u < adjacency.Length; u++)
        {
            builder.SetVertexWeights(u, [1, u % columns < columns / 2 ? 1 : 0]);
            foreach (int v in adjacency[u].Where(v => v > u))
            {
                builder.AddEdge(u, v);
            }
        }

        var graph = builder.Build();

        var partition = Partition(graph, 2, kway, new PartitionOptions { ImbalanceTolerances = [1.1f, 1.1f] });

        AssertValid(graph, partition, 2);
        for (int c = 0; c < 2; c++)
        {
            var weights = new long[2];
            for (int v = 0; v < graph.VertexCount; v++)
            {
                weights[partition[v]] += graph.VertexWeights[2 * v + c];
            }

            double average = weights.Sum() / 2.0;
            Assert.All(weights, w => Assert.InRange(w, average * 0.88, average * 1.12));
        }
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void SinglePartAndEmptyGraphsNeedNoNativeCall(bool kway)
    {
        var single = Partition(TestGraphs.Ring(5), 1, kway);
        Assert.Equal([0, 0, 0, 0, 0], single.ToArray());
        Assert.Equal(0, single.EdgeCut);

        var empty = Partition(MetisGraph.FromEdges(0, Array.Empty<(int, int)>()), 3, kway);
        Assert.Equal(0, empty.Parts.Length);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void EdgelessGraphCanBePartitioned(bool kway)
    {
        var graph = MetisGraph.FromEdges(8, Array.Empty<(int, int)>());

        var partition = Partition(graph, 2, kway);

        AssertValid(graph, partition, 2);
        Assert.Equal(0, partition.EdgeCut);
    }

    [Theory]
    [InlineData(MetisInitialPartitioning.Grow)]
    [InlineData(MetisInitialPartitioning.Random)]
    [InlineData(MetisInitialPartitioning.MetisRb)]
    public void KwayRejectsInitialPartitioning(MetisInitialPartitioning algorithm)
    {
        var graph = TestGraphs.Ring(8);
        var options = new PartitionOptions { InitialPartitioning = algorithm };

        var exception = Assert.Throws<ArgumentException>(() => graph.PartitionKway(2, options));

        Assert.Contains("PartitionRecursive only", exception.Message);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void OptionsThatAreNotFiniteNumbersAreRejected(float value)
    {
        var graph = TestGraphs.Ring(8);
        PartitionOptions[] rejected =
        [
            new() { TargetPartWeights = [0.5f, value] },
            new() { ImbalanceTolerances = [value] },
        ];

        foreach (var options in rejected)
        {
            Assert.Contains("finite", Assert.Throws<ArgumentException>(() => graph.PartitionKway(2, options)).Message);
            Assert.Contains("finite", Assert.Throws<ArgumentException>(() => graph.PartitionRecursive(2, options)).Message);
        }
    }

    [Fact]
    public void InvalidOptionsAreRejected()
    {
        var graph = TestGraphs.Ring(8);

        Assert.Throws<ArgumentOutOfRangeException>(() => graph.PartitionKway(0));
        Assert.Throws<ArgumentException>(() => graph.PartitionKway(2, new PartitionOptions { TargetPartWeights = [1f] }));
        Assert.Throws<ArgumentException>(() => graph.PartitionKway(2, new PartitionOptions { ImbalanceTolerances = [1.1f, 1.1f] }));
        Assert.Throws<ArgumentException>(() => graph.PartitionRecursive(2, new PartitionOptions { Objective = PartitionObjective.CommunicationVolume }));
        Assert.Throws<ArgumentException>(() => graph.PartitionRecursive(2, new PartitionOptions { Contiguous = true }));
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void SizesThatOverflowInsideMetisAreRejected(bool kway)
    {
        // METIS allocates vertices x constraints and parts x constraints entries, and counts them in 32 bits.
        var manyConstraints = MetisGraph.FromCsr(TestGraphs.ManualXadj, TestGraphs.ManualAdjncy, constraintCount: int.MaxValue);
        var twoConstraints = MetisGraph.FromCsr(TestGraphs.ManualXadj, TestGraphs.ManualAdjncy, constraintCount: 2);

        Assert.Throws<ArgumentOutOfRangeException>(() => Partition(manyConstraints, 2, kway));
        Assert.Throws<ArgumentOutOfRangeException>(() => Partition(twoConstraints, int.MaxValue, kway));
    }

    [Fact]
    public void MetisErrorsBecomeMetisExceptions()
    {
        // Target weights that do not add up to 1 are rejected by METIS itself.
        var graph = TestGraphs.Ring(8);

        var error = Assert.Throws<MetisException>(() => graph.PartitionKway(2, new PartitionOptions { TargetPartWeights = [0.9f, 0.9f] }));

        Assert.Equal(MetisStatus.ErrorInput, error.Status);
        Assert.Equal("METIS_PartGraphKway", error.Function);
    }

    /// <summary>Renumbers parts in order of first appearance, so results compare regardless of labelling.</summary>
    private static int[] Normalize(ReadOnlySpan<int> parts)
    {
        var map = new Dictionary<int, int>();
        var result = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!map.TryGetValue(parts[i], out int label))
            {
                label = map.Count;
                map[parts[i]] = label;
            }

            result[i] = label;
        }

        return result;
    }
}
