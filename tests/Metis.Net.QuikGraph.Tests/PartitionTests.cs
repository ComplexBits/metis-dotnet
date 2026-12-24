using QuikGraph;

namespace Metis.Tests;

public class PartitionTests
{
    /// <summary>The example in the README of the package.</summary>
    [Fact]
    public void ReadmeExampleKeepsServicesThatTalkALotTogether()
    {
        var calls = new UndirectedGraph<string, TaggedEdge<string, int>>();
        calls.AddVerticesAndEdgeRange(
        [
            new("web", "cart", 900),
            new("web", "search", 700),
            new("cart", "search", 100),
            new("cart", "orders", 50),
            new("orders", "billing", 800),
            new("orders", "email", 300),
            new("billing", "email", 200),
        ]);

        GraphPartition<string> servers = calls
            .ToMetisGraph(edgeWeight: call => call.Tag)
            .PartitionKway(2);

        Assert.Equal(2, servers.PartCount);
        Assert.Equal(50, servers.EdgeCut);
        Assert.Equal(50, servers.ObjectiveValue);
        Assert.Equal([3, 3], servers.GetPartSizes());
        Assert.Equal(["web", "cart", "search"], servers.GetVerticesByPart()[servers["web"]]);
        Assert.Equal(["orders", "billing", "email"], servers.GetVerticesByPart()[servers["orders"]]);
        var between = Assert.Single(calls.Edges, call => servers[call.Source] != servers[call.Target]);
        Assert.Equal(50, between.Tag);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResultsMatchTheNumberedGraph(bool recursive)
    {
        var graph = Grid(12, 9);
        var converted = graph.ToMetisGraph();
        var options = new PartitionOptions { Seed = 7 };

        var partition = recursive ? converted.PartitionRecursive(5, options) : converted.PartitionKway(5, options);

        var numbered = recursive ? converted.Graph.PartitionRecursive(5, options) : converted.Graph.PartitionKway(5, options);
        Assert.Equal(numbered.ToArray(), converted.Vertices.Select(v => partition[v]));
        Assert.Equal(numbered.GetPartSizes(), partition.GetPartSizes());
        Assert.Equal(graph.Edges.Count(e => partition[e.Source] != partition[e.Target]), partition.EdgeCut);
        Assert.Equal(
            Enumerable.Range(0, 5).Select(part => converted.Vertices.Where(v => partition[v] == part)),
            partition.GetVerticesByPart());
    }

    [Fact]
    public void EdgeCutCountsEveryEdgeOfAGraphWithParallelEdges()
    {
        var graph = new BidirectionalGraph<(int, int), Edge<(int, int)>>();
        foreach (var edge in Grid(6, 6).Edges)
        {
            graph.AddVerticesAndEdgeRange([edge, new(edge.Target, edge.Source), new(edge.Source, edge.Target)]);
        }

        var partition = graph.ToMetisGraph().PartitionKway(3);

        Assert.Equal(graph.Edges.Count(e => partition[e.Source] != partition[e.Target]), partition.EdgeCut);
    }

    [Fact]
    public void VertexWeightsAreBalanced()
    {
        // A path whose first vertex weighs as much as all the others together.
        var path = new UndirectedGraph<int, Edge<int>>();
        path.AddVerticesAndEdgeRange(Enumerable.Range(0, 10).Select(v => new Edge<int>(v, v + 1)));

        var halves = path.ToMetisGraph(vertexWeight: v => v == 0 ? 10 : 1).PartitionRecursive(2);

        Assert.Equal([0], halves.GetVerticesByPart()[halves[0]]);
        Assert.Equal(1, halves.EdgeCut);
    }

    [Fact]
    public void EmptyGraphHasEmptyParts()
    {
        var partition = new UndirectedGraph<int, Edge<int>>().ToMetisGraph().PartitionKway(2);

        Assert.Equal([0, 0], partition.GetPartSizes());
        Assert.All(partition.GetVerticesByPart(), Assert.Empty);
    }

    [Fact]
    public void UnknownVerticesAreRejected()
    {
        var partition = Grid(2, 2).ToMetisGraph().PartitionKway(2);

        Assert.Throws<KeyNotFoundException>(() => partition[(2, 0)]);
    }

    [Fact]
    public void PartitionsOfOtherGraphsAreRejected()
    {
        var converted = Grid(3, 3).ToMetisGraph();

        Assert.Throws<ArgumentException>("partition", () => converted.MapPartition(Grid(2, 2).ToMetisGraph().Graph.PartitionKway(2)));
        Assert.Throws<ArgumentNullException>("partition", () => converted.MapPartition(null!));
    }

    [Fact]
    public void OrderingUsesTheVerticesOfTheGraph()
    {
        var converted = Grid(8, 8).ToMetisGraph();

        var order = converted.Graph.ComputeOrdering().Permutation.ToArray().Select(i => converted.Vertices[i]);

        Assert.Equal(converted.Vertices.Order(), order.Order());
    }

    /// <summary>A grid whose vertices are (row, column) pairs.</summary>
    private static UndirectedGraph<(int Row, int Column), Edge<(int, int)>> Grid(int rows, int columns)
    {
        var graph = new UndirectedGraph<(int, int), Edge<(int, int)>>();
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                graph.AddVertex((r, c));
                if (r > 0) graph.AddEdge(new((r - 1, c), (r, c)));
                if (c > 0) graph.AddEdge(new((r, c - 1), (r, c)));
            }
        }

        return graph;
    }
}
