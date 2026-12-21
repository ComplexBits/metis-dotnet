namespace Metis.Tests;

/// <summary>
/// Graphs whose weights add up to more than 32 bits, which <see cref="MetisGraph"/> has to pass to the
/// 64-bit library.
/// </summary>
public class LongWeightTests
{
    private const long Heavy = 3_000_000_000;

    /// <summary>A grid in which every vertex and edge weighs <paramref name="unit"/> times a small number.</summary>
    private static MetisGraph Grid(int rows, int columns, long unit, int constraints = 1)
    {
        var shape = TestGraphs.Grid(rows, columns);
        var builder = new MetisGraphBuilder(shape.VertexCount, constraints);
        for (int u = 0; u < shape.VertexCount; u++)
        {
            builder.SetVertexWeights(u, [.. Enumerable.Range(0, constraints).Select(c => unit * (1 + (u + c) % 3))]);
            foreach (int v in shape.GetNeighbors(u))
            {
                builder.AddEdge(u, v, unit * (1 + (u + v) % 4));
            }
        }

        return builder.Build();
    }

    private static long[] PartWeights(MetisGraph graph, GraphPartition partition, int constraint = 0)
    {
        var weights = new long[partition.PartCount];
        for (int v = 0; v < graph.VertexCount; v++)
        {
            weights[partition[v]] += graph.VertexWeights[v * graph.ConstraintCount + constraint];
        }

        return weights;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PartsAreBalancedAndTheCutIsRight(bool kway)
    {
        var graph = Grid(20, 20, Heavy);

        var partition = kway ? graph.PartitionKway(5) : graph.PartitionRecursive(5);

        long[] weights = PartWeights(graph, partition);
        Assert.InRange(weights.Max(), 0, weights.Sum() / 5 * 106 / 100);
        Assert.Equal(graph.ComputeEdgeCut(partition.Parts), partition.ObjectiveValue);
        Assert.Equal(partition.EdgeCut, partition.ObjectiveValue);
        Assert.True(partition.EdgeCut > int.MaxValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OptionsReachThe64BitLibrary(bool kway)
    {
        var graph = Grid(20, 20, Heavy, constraints: 2);
        var options = new PartitionOptions
        {
            TargetPartWeights = [0.25f, 0.25f, 0.75f, 0.75f],
            ImbalanceTolerances = [1.05f, 1.05f],
            Seed = 5,
        };

        var partition = kway ? graph.PartitionKway(2, options) : graph.PartitionRecursive(2, options);

        for (int constraint = 0; constraint < 2; constraint++)
        {
            long[] weights = PartWeights(graph, partition, constraint);
            Assert.InRange((double)weights[0] / weights.Sum(), 0.18, 0.27);
        }

        var invalid = Assert.Throws<MetisException>(() => graph.PartitionKway(2, new PartitionOptions { Iterations = 0 }));
        Assert.Equal(MetisStatus.ErrorInput, invalid.Status);
    }

    [Fact]
    public void CommunicationVolumeIsMinimized()
    {
        var graph = Grid(20, 20, Heavy);

        var partition = graph.PartitionKway(4, new PartitionOptions { Objective = PartitionObjective.CommunicationVolume });

        Assert.Equal(TestGraphs.CommunicationVolume(graph, partition.Parts), partition.ObjectiveValue);
    }

    [Fact]
    public void HeavyVerticesCanBeOrdered()
    {
        var graph = Grid(20, 20, Heavy);

        var ordering = graph.ComputeOrdering(new OrderingOptions { Seed = 1 });

        Assert.Equal(TestGraphs.Identity(400), ordering.Permutation.ToArray().Order());
        Assert.All(Enumerable.Range(0, 400), i => Assert.Equal(i, ordering.InversePermutation[ordering.Permutation[i]]));
    }

    [Fact]
    public void LargeEdgeWeightsAloneAreEnough()
    {
        // Only the edge weights exceed 32 bits. The light edge between the cliques is the one to cut.
        var builder = new MetisGraphBuilder(8);
        for (int u = 0; u < 8; u++)
        {
            for (int v = u + 1; v < 8; v++)
            {
                if (u / 4 == v / 4)
                {
                    builder.AddEdge(u, v, Heavy);
                }
            }
        }

        var partition = builder.AddEdge(3, 4, 7).Build().PartitionKway(2);

        Assert.Equal(7, partition.ObjectiveValue);
    }

    /// <summary>
    /// METIS multiplies weight totals by up to 3, so its 32-bit library already overflows, and cuts more
    /// edges, for totals that do fit in 32 bits.
    /// </summary>
    [Fact]
    public void TotalsThatOverflowInsideThe32BitLibraryUseThe64BitLibrary()
    {
        var builder = new MetisGraphBuilder(400);
        for (int v = 0; v < 400; v++)
        {
            builder.SetVertexWeight(v, int.MaxValue / 1000 * (1 + v % 3));
            foreach (int neighbour in TestGraphs.Grid(20, 20).GetNeighbors(v))
            {
                builder.AddEdge(v, neighbour);
            }
        }

        var graph = builder.Build();
        Assert.InRange(graph.VertexWeights.ToArray().Sum(), int.MaxValue / 3, int.MaxValue);
        var expected = new long[400];
        Assert.Equal(MetisStatus.Ok, Int64Calls.Instance.PartGraph(
            false, NativeCalls<long>.Convert(graph.Xadj), NativeCalls<long>.Convert(graph.Adjacency), 8, expected, out _,
            vwgt: graph.VertexWeights.ToArray()));

        var partition = graph.PartitionRecursive(8);

        Assert.Equal(expected, partition.ToArray().Select(p => (long)p));
    }
}
