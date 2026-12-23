namespace Metis.Tests;

public class GraphConstructionTests
{
    [Fact]
    public void AdjacencyListOfManualGridMatchesManualCsr()
    {
        var graph = MetisGraph.FromAdjacencyList(TestGraphs.GridAdjacency(3, 5));

        Assert.Equal(15, graph.VertexCount);
        Assert.Equal(22, graph.EdgeCount);
        Assert.Equal(TestGraphs.ManualXadj, graph.Xadj.ToArray());
        Assert.Equal(TestGraphs.ManualAdjncy, graph.Adjacency.ToArray());
        Assert.False(graph.HasVertexWeights);
        Assert.False(graph.HasEdgeWeights);
        Assert.True(graph.VertexWeights.IsEmpty);
        Assert.True(graph.EdgeWeights.IsEmpty);
    }

    [Fact]
    public void EdgesListedFromOneEndAreMadeSymmetric()
    {
        // Each edge of the 4-cycle is listed once only.
        var graph = MetisGraph.FromAdjacencyList([[1], [2], [3], [0]]);

        Assert.Equal([0, 2, 4, 6, 8], graph.Xadj.ToArray());
        Assert.Equal([1, 3, 0, 2, 1, 3, 0, 2], graph.Adjacency.ToArray());
        Assert.Equal(4, graph.EdgeCount);
    }

    [Fact]
    public void RepeatedNeighboursAreMerged()
    {
        var graph = MetisGraph.FromAdjacencyList([[1, 1, 2], [0, 2], [0, 1, 1]]);

        Assert.Equal(3, graph.EdgeCount);
        Assert.Equal([1, 2], graph.GetNeighbors(0).ToArray());
        Assert.Equal([0, 2], graph.GetNeighbors(1).ToArray());
        Assert.Equal([0, 1], graph.GetNeighbors(2).ToArray());
    }

    [Fact]
    public void ListsOfListsAreAccepted()
    {
        var adjacency = new List<List<int>> { new() { 1 }, new() { 0, 2 }, new() { 1 } };

        var graph = MetisGraph.FromAdjacencyList(adjacency);

        Assert.Equal(2, graph.EdgeCount);
        Assert.Equal(2, graph.GetDegree(1));
    }

    [Fact]
    public void WeightedAdjacencyListKeepsWeights()
    {
        var graph = MetisGraph.FromAdjacencyList(
            [
                [(1, 5), (2, 7)],
                [(0, 5)],
                [(0, 7)],
            ],
            vertexWeights: [3, 1, 2]);

        Assert.True(graph.HasEdgeWeights);
        Assert.Equal([1, 2, 0, 0], graph.Adjacency.ToArray());
        Assert.Equal([5, 7, 5, 7], graph.EdgeWeights.ToArray());
        Assert.Equal([3, 1, 2], graph.VertexWeights.ToArray());
    }

    [Fact]
    public void ConflictingEdgeWeightsAreRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MetisGraph.FromAdjacencyList([[(1, 5)], [(0, 6)]]));
        Assert.Contains("different weights", error.Message);
    }

    [Fact]
    public void SelfLoopsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => MetisGraph.FromAdjacencyList([[0, 1], [0]]));
    }

    [Fact]
    public void NeighboursOutOfRangeAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MetisGraph.FromAdjacencyList([[1], [2]]));
        Assert.Throws<ArgumentOutOfRangeException>(() => MetisGraph.FromEdges(2, [(0, -1)]));
    }

    [Fact]
    public void WrongNumberOfVertexWeightsIsRejected()
    {
        Assert.Throws<ArgumentException>(() => MetisGraph.FromEdges(3, [(0, 1)], vertexWeights: [1, 2]));
    }

    [Fact]
    public void WeightedEdgeListBuildsSymmetricWeights()
    {
        var graph = MetisGraph.FromEdges(3, [(0, 1, 4), (2, 1, 9)]);

        Assert.Equal([0, 1, 3, 4], graph.Xadj.ToArray());
        Assert.Equal([1, 0, 2, 1], graph.Adjacency.ToArray());
        Assert.Equal([4, 4, 9, 9], graph.EdgeWeights.ToArray());
    }

    [Fact]
    public void BuilderSupportsMultipleConstraints()
    {
        var builder = new MetisGraphBuilder(constraintCount: 2);
        int a = builder.AddVertex([1, 10]);
        int b = builder.AddVertex([2, 20]);
        builder.AddEdge(a, b);

        var graph = builder.Build();

        Assert.Equal(2, graph.ConstraintCount);
        Assert.Equal([1, 10, 2, 20], graph.VertexWeights.ToArray());
    }

    [Theory]
    [InlineData(5L, -1L)] // the first weight is fine
    [InlineData(-1L, 5L)]
    [InlineData(5L)] // one weight for two constraints
    [InlineData(5L, 6L, 7L)]
    public void RejectedVertexIsNotAdded(params long[] weights)
    {
        var builder = new MetisGraphBuilder(constraintCount: 2);

        Assert.ThrowsAny<ArgumentException>(() => builder.AddVertex(weights));

        Assert.Equal(0, builder.VertexCount);
        Assert.Equal(0, builder.AddVertex([1, 2]));
        Assert.Equal([1, 2], builder.Build().VertexWeights.ToArray());
    }

    [Fact]
    public void RejectedVertexWeightsKeepTheOldOnes()
    {
        var builder = new MetisGraphBuilder(constraintCount: 2);
        builder.AddVertex([3, 4]);

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetVertexWeights(0, [5, -1]));

        Assert.Equal([3, 4], builder.Build().VertexWeights.ToArray());
    }

    [Theory]
    [InlineData(1 << 30, 4)] // vertices x constraints is 2^32, which is 0 in 32 bits
    [InlineData(1 << 30, 2)] // 2^31, which is negative in 32 bits
    [InlineData(int.MaxValue, 1)] // longer than a .NET array can be
    public void MoreVertexWeightsThanAnArrayHoldsAreRejected(int vertexCount, int constraintCount)
    {
        var constructor = Assert.Throws<ArgumentOutOfRangeException>(() => new MetisGraphBuilder(vertexCount, constraintCount));
        Assert.Equal("vertexCount", constructor.ParamName);

        var builder = new MetisGraphBuilder(1, constraintCount);
        var ensure = Assert.Throws<ArgumentOutOfRangeException>(() => builder.EnsureVertexCount(vertexCount));
        Assert.Equal("vertexCount", ensure.ParamName);
        Assert.Equal(1, builder.VertexCount);
    }

    [Fact]
    public void VertexWithMoreWeightsThanAnArrayHoldsIsRejected()
    {
        var builder = new MetisGraphBuilder(constraintCount: int.MaxValue);

        Assert.Throws<InvalidOperationException>(() => builder.AddVertex());

        Assert.Equal(0, builder.VertexCount);
    }

    [Fact]
    public void BuilderCanBeReusedAfterBuild()
    {
        var builder = new MetisGraphBuilder(3).AddEdge(0, 1);
        var first = builder.Build();
        builder.AddEdge(1, 2);
        var second = builder.Build();

        Assert.Equal(1, first.EdgeCount);
        Assert.Equal(2, second.EdgeCount);
    }

    /// <summary>
    /// <see cref="MetisGraph"/> does not check its arrays again before it passes them to METIS, so the
    /// builder must never produce a graph that <c>FromCsr</c> would reject.
    /// </summary>
    [Fact]
    public void BuiltGraphsAreValidCsrGraphs()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            int n = random.Next(1, 40);
            var builder = new MetisGraphBuilder(n, constraintCount: random.Next(1, 4));
            for (int v = 0; v < n && seed % 3 == 0; v++)
            {
                builder.SetVertexWeight(v, random.Next(3));
            }

            // Sparse to dense, with isolated vertices and with edges repeated in either direction.
            for (int e = random.Next(4 * n); e > 0; e--)
            {
                int u = random.Next(n), v = random.Next(n);
                if (u != v)
                {
                    builder.AddEdge(u, v, seed % 2 == 0 ? 1 : 1 + (u + v) % 5);
                }
            }

            AssertValid(builder.Build());
        }
    }

    /// <summary>
    /// A builder is not meant for several threads. If they share one anyway, the lists of edges can end up with
    /// gaps, and METIS would corrupt memory on a graph with a self-loop or an edge of weight 0.
    /// </summary>
    [Fact]
    public void BuilderSharedByThreadsNeverBuildsAnInvalidGraph()
    {
        const int VertexCount = 2000;
        for (int round = 0; round < 300; round++)
        {
            var builder = new MetisGraphBuilder(VertexCount);
            using var start = new Barrier(2);
            void AddEdges()
            {
                start.SignalAndWait();
                try
                {
                    for (int v = 0; v < VertexCount; v++)
                    {
                        builder.AddEdge(v, (v + 1) % VertexCount, 2);
                    }
                }
                catch (Exception)
                {
                    // A list can also notice the misuse itself.
                }
            }

            var other = new Thread(AddEdges);
            other.Start();
            AddEdges();
            other.Join();

            MetisGraph graph;
            try
            {
                graph = builder.Build();
            }
            catch (Exception)
            {
                continue;
            }

            AssertValid(graph);
        }
    }

    private static void AssertValid(MetisGraph graph) =>
        Assert.Null(Record.Exception(() => MetisGraph.FromCsr(graph.Xadj, graph.Adjacency, graph.VertexWeights, graph.EdgeWeights, graph.ConstraintCount)));

    [Fact]
    public void EmptyAndEdgelessGraphsAreAllowed()
    {
        var empty = MetisGraph.FromAdjacencyList(Array.Empty<int[]>());
        Assert.Equal(0, empty.VertexCount);
        Assert.Equal([0], empty.Xadj.ToArray());

        var isolated = MetisGraph.FromEdges(3, Array.Empty<(int, int)>());
        Assert.Equal(3, isolated.VertexCount);
        Assert.Equal(0, isolated.EdgeCount);
    }

    [Fact]
    public void FromCsrAcceptsManualExample()
    {
        var graph = MetisGraph.FromCsr(TestGraphs.ManualXadj, TestGraphs.ManualAdjncy);

        Assert.Equal(15, graph.VertexCount);
        Assert.Equal(22, graph.EdgeCount);
    }

    [Fact]
    public void FromCsrCopiesItsInput()
    {
        int[] xadj = [0, 1, 2];
        int[] adjncy = [1, 0];
        var graph = MetisGraph.FromCsr(xadj, adjncy);

        adjncy[0] = 0;

        Assert.Equal([1, 0], graph.Adjacency.ToArray());
    }

    [Theory]
    [InlineData(new[] { 1, 1, 2 }, new[] { 1, 0 }, "xadj")] // xadj[0] != 0
    [InlineData(new[] { 0, 2, 1 }, new[] { 1, 0 }, "xadj")] // decreasing
    [InlineData(new[] { 0, 1, 3 }, new[] { 1, 0 }, "adjacency")] // xadj[n] != adjncy.Length
    [InlineData(new[] { 0, 1, 1 }, new[] { 1 }, "adjacency")] // one direction only
    [InlineData(new[] { 0, 1, 2 }, new[] { 0, 0 }, "adjacency")] // self-loop
    [InlineData(new[] { 0, 1, 2 }, new[] { 2, 0 }, "adjacency")] // out of range
    [InlineData(new[] { 0, 2, 4 }, new[] { 1, 1, 0, 0 }, "adjacency")] // repeated edge
    public void FromCsrRejectsInvalidGraphs(int[] xadj, int[] adjncy, string parameter)
    {
        var error = Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr(xadj, adjncy));
        Assert.Equal(parameter, error.ParamName);
    }

    [Fact]
    public void FromCsrRejectsAsymmetricEdgeWeights()
    {
        var error = Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], edgeWeights: [3, 4]));
        Assert.Equal("edgeWeights", error.ParamName);
    }

    [Fact]
    public void FromCsrRejectsBadWeights()
    {
        Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], vertexWeights: [1]));
        Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], vertexWeights: [1, -1]));
        Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], edgeWeights: [0, 0]));
    }

    [Fact]
    public void WeightTotalsThatOverflowIdxAreRejected()
    {
        // METIS sums weights in its 64-bit idx_t and overflows its own buffers when they do not fit.
        Assert.Throws<InvalidOperationException>(() => new MetisGraphBuilder(1).SetVertexWeight(0, long.MaxValue).EnsureVertexCount(2).Build());
        Assert.Throws<InvalidOperationException>(() => new MetisGraphBuilder(2).AddEdge(0, 1, long.MaxValue).Build());

        var vertex = Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], new[] { long.MaxValue, 1 }, default));
        var edge = Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], default, new[] { long.MaxValue, long.MaxValue }));
        Assert.Equal("vertexWeights", vertex.ParamName);
        Assert.Equal("edgeWeights", edge.ParamName);

        var builder = new MetisGraphBuilder(constraintCount: 2);
        builder.AddVertex([long.MaxValue, 1]);
        builder.AddVertex([1, 1]);
        var constraint = Assert.Throws<InvalidOperationException>(builder.Build);
        Assert.Contains("constraint 0", constraint.Message);
    }

    [Fact]
    public void BuilderKeepsWeightsOver32Bits()
    {
        var builder = new MetisGraphBuilder(1, constraintCount: 2).SetVertexWeight(0, 5_000_000_000);
        builder.AddVertex(6_000_000_000);
        builder.AddVertex([7_000_000_000, 1]);
        var graph = builder.AddEdge(0, 1, 8_000_000_000).AddEdge(1, 2).Build();

        Assert.Equal([5_000_000_000, 5_000_000_000, 6_000_000_000, 6_000_000_000, 7_000_000_000, 1], graph.VertexWeights.ToArray());
        Assert.Equal([8_000_000_000, 8_000_000_000, 1, 1], graph.EdgeWeights.ToArray());
        Assert.Equal(8_000_000_000, graph.ComputeEdgeCut([0, 1, 1]));
    }

    [Fact]
    public void FromCsrAcceptsIntAndLongWeights()
    {
        int[] xadj = [0, 1, 2], adjncy = [1, 0];

        var narrow = MetisGraph.FromCsr(xadj, adjncy, new[] { 3, 4 }, new[] { 5, 5 });
        var wide = MetisGraph.FromCsr(xadj, adjncy, new long[] { 3_000_000_000, 4 }, new long[] { 5_000_000_000, 5_000_000_000 });

        Assert.Equal([3, 4], narrow.VertexWeights.ToArray());
        Assert.Equal([5, 5], narrow.EdgeWeights.ToArray());
        Assert.Equal([3_000_000_000, 4], wide.VertexWeights.ToArray());
        Assert.Equal([5_000_000_000, 5_000_000_000], wide.EdgeWeights.ToArray());
    }

    [Fact]
    public void FromCsrRejectsBadLongWeights()
    {
        Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], new[] { 1L }, default));
        Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], new[] { 1L, -1L }, default));
        Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], default, new[] { 0L, 0L }));
        Assert.Throws<ArgumentException>(() => MetisGraph.FromCsr([0, 1, 2], [1, 0], default, new[] { 1L << 32, 1L << 33 }));
    }

    [Fact]
    public void ComputeEdgeCutCountsWeights()
    {
        var graph = MetisGraph.FromEdges(4, [(0, 1, 2), (1, 2, 3), (2, 3, 4)]);

        Assert.Equal(3, graph.ComputeEdgeCut([0, 0, 1, 1]));
        Assert.Equal(9, graph.ComputeEdgeCut([0, 1, 0, 1]));
        Assert.Equal(0, graph.ComputeEdgeCut([0, 0, 0, 0]));
    }
}
