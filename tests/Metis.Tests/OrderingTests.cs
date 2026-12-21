namespace Metis.Tests;

public class OrderingTests
{
    private static void AssertIsPermutationPair(int n, GraphOrdering ordering)
    {
        Assert.Equal(n, ordering.Permutation.Length);
        Assert.Equal(n, ordering.InversePermutation.Length);
        Assert.Equal(TestGraphs.Identity(n), ordering.Permutation.ToArray().Order().ToArray());
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(i, ordering.InversePermutation[ordering.Permutation[i]]);
        }
    }

    [Fact]
    public void ManualExampleGetsValidOrdering()
    {
        var graph = MetisGraph.FromCsr(TestGraphs.ManualXadj, TestGraphs.ManualAdjncy);

        var ordering = graph.ComputeOrdering();

        AssertIsPermutationPair(15, ordering);
    }

    [Fact]
    public void NestedDissectionReducesFillOnGrid()
    {
        // The natural (row by row) order of a k x k grid is banded and fills about k^3 entries;
        // nested dissection should do much better.
        var graph = TestGraphs.Grid(30, 30);
        var natural = TestGraphs.Identity(graph.VertexCount);

        var ordering = graph.ComputeOrdering(new OrderingOptions { Seed = 1 });

        AssertIsPermutationPair(graph.VertexCount, ordering);
        long naturalFill = TestGraphs.CholeskyFill(graph, natural, natural);
        long metisFill = TestGraphs.CholeskyFill(graph, ordering.Permutation, ordering.InversePermutation);
        Assert.True(metisFill < naturalFill * 0.6, $"METIS fill {metisFill} should be well below natural fill {naturalFill}.");
    }

    [Fact]
    public void PermutationPlacesSeparatorLast()
    {
        // In two cliques joined by a bridge, the separator is one bridge endpoint, so nested
        // dissection orders a bridge endpoint last.
        var graph = TestGraphs.TwoCliquesWithBridge(5);

        var ordering = graph.ComputeOrdering(new OrderingOptions { Compress = false });

        AssertIsPermutationPair(10, ordering);
        Assert.Contains(ordering.Permutation[^1], new[] { 4, 5 });
    }

    [Fact]
    public void OptionsAreAccepted()
    {
        var graph = TestGraphs.Grid(12, 12);

        var ordering = graph.ComputeOrdering(new OrderingOptions
        {
            Seed = 3,
            SeparatorAttempts = 2,
            Iterations = 5,
            Compress = false,
            OrderComponentsSeparately = true,
            PruningFactor = 0,
        });

        AssertIsPermutationPair(144, ordering);
    }

    [Fact]
    public void EdgelessAndEmptyGraphsGetIdentity()
    {
        var edgeless = MetisGraph.FromEdges(4, Array.Empty<(int, int)>()).ComputeOrdering();
        Assert.Equal([0, 1, 2, 3], edgeless.Permutation.ToArray());

        var empty = MetisGraph.FromEdges(0, Array.Empty<(int, int)>()).ComputeOrdering();
        Assert.Equal(0, empty.Permutation.Length);
    }
}
