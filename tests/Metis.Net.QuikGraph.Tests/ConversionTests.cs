using QuikGraph;

namespace Metis.Tests;

public class ConversionTests
{
    [Fact]
    public void VerticesAreNumberedInTheOrderOfTheGraph()
    {
        var graph = new UndirectedGraph<string, Edge<string>>();
        graph.AddVertexRange(["c", "a", "lonely", "b"]);
        graph.AddEdge(new("a", "b"));
        graph.AddEdge(new("b", "c"));

        var converted = graph.ToMetisGraph();

        Assert.Equal(["c", "a", "lonely", "b"], converted.Vertices);
        Assert.Equal([0, 1, 2, 2, 4], converted.Graph.Xadj.ToArray());
        Assert.Equal([3, 3, 0, 1], converted.Graph.Adjacency.ToArray());
        Assert.False(converted.Graph.HasVertexWeights);
        Assert.False(converted.Graph.HasEdgeWeights);
    }

    [Fact]
    public void WeightsComeFromTheFunctions()
    {
        var graph = new UndirectedGraph<string, TaggedEdge<string, long>>();
        graph.AddVerticesAndEdge(new("a", "bb", 5_000_000_000));
        graph.AddVerticesAndEdge(new("ccc", "bb", 7));

        var converted = graph.ToMetisGraph(vertex => vertex.Length, edge => edge.Tag).Graph;

        Assert.Equal([1, 2, 3], converted.VertexWeights.ToArray());
        Assert.Equal([1, 0, 2, 1], converted.Adjacency.ToArray());
        Assert.Equal([5_000_000_000, 5_000_000_000, 7, 7], converted.EdgeWeights.ToArray());
    }

    [Fact]
    public void WeightsOfAllEdgesBetweenTwoVerticesAreAddedUp()
    {
        var graph = new BidirectionalGraph<int, TaggedEdge<int, int>>(allowParallelEdges: true);
        graph.AddVerticesAndEdgeRange([new(1, 2, 10), new(2, 3, 5), new(2, 1, 20), new(1, 2, 30), new(3, 1, 1)]);

        var weighted = graph.ToMetisGraph(edgeWeight: edge => edge.Tag).Graph;
        var unweighted = graph.ToMetisGraph().Graph;

        Assert.Equal([1, 2, 0, 2, 0, 1], weighted.Adjacency.ToArray());
        Assert.Equal([60, 1, 60, 5, 1, 5], weighted.EdgeWeights.ToArray());
        Assert.Equal([3, 1, 3, 1, 1, 1], unweighted.EdgeWeights.ToArray());
    }

    [Fact]
    public void SelfLoopsAreLeftOut()
    {
        var graph = new AdjacencyGraph<int, Edge<int>>();
        graph.AddVerticesAndEdgeRange([new(1, 1), new(1, 2), new(2, 2)]);

        var converted = graph.ToMetisGraph(edgeWeight: edge => edge.IsSelfEdge() ? 0 : 4).Graph;

        Assert.Equal(1, converted.EdgeCount);
        Assert.Equal([4, 4], converted.EdgeWeights.ToArray());
    }

    [Fact]
    public void EveryGraphTypeGivesTheSameResult()
    {
        SEquatableEdge<int>[] edges = [new(0, 1), new(1, 2), new(2, 3), new(3, 0), new(0, 2)];
        int[] vertices = [0, 1, 2, 3];
        var directed = edges.ToAdjacencyGraph<int, SEquatableEdge<int>>();
        var bidirectional = edges.ToBidirectionalGraph<int, SEquatableEdge<int>>();
        var undirected = edges.ToUndirectedGraph<int, SEquatableEdge<int>>();
        var edgeList = new EdgeListGraph<int, SEquatableEdge<int>>();
        edgeList.AddEdgeRange(edges);

        IEdgeListGraph<int, SEquatableEdge<int>>[] graphs =
        [
            directed, bidirectional, undirected, edgeList,
            new ArrayAdjacencyGraph<int, SEquatableEdge<int>>(directed),
            new ArrayBidirectionalGraph<int, SEquatableEdge<int>>(bidirectional),
            new ArrayUndirectedGraph<int, SEquatableEdge<int>>(undirected),
            CompressedSparseRowGraph<int>.FromGraph(directed),
            vertices.ToDelegateVertexAndEdgeListGraph(v => edges.Where(e => e.Source == v)),
        ];

        Assert.All(graphs, graph =>
        {
            var converted = graph.ToMetisGraph();
            Assert.Equal(vertices, converted.Vertices.Order());
            Assert.Equal(5, converted.Graph.EdgeCount);
            for (int u = 0; u < 4; u++)
            {
                int[] neighbours = [.. converted.Graph.GetNeighbors(u).ToArray().Select(v => converted.Vertices[v]).Order()];
                int vertex = converted.Vertices[u];
                Assert.Equal(edges.Where(e => e.IsAdjacent(vertex)).Select(e => e.GetOtherVertex(vertex)).Order(), neighbours);
            }
        });
    }

    [Fact]
    public void LaterChangesToTheGraphDoNotMatter()
    {
        var graph = new UndirectedGraph<int, Edge<int>>();
        graph.AddVerticesAndEdge(new(1, 2));

        var converted = graph.ToMetisGraph();
        graph.AddVerticesAndEdge(new(2, 3));

        Assert.Equal([1, 2], converted.Vertices);
        Assert.Equal(1, converted.Graph.EdgeCount);
    }

    [Fact]
    public void WeightsThatAreTooSmallAreRejected()
    {
        var graph = new UndirectedGraph<string, Edge<string>>();
        graph.AddVerticesAndEdge(new("a", "b"));

        var vertexError = Assert.Throws<ArgumentException>("vertexWeight", () => graph.ToMetisGraph(vertexWeight: v => v == "b" ? -1 : 0));
        var edgeError = Assert.Throws<ArgumentException>("edgeWeight", () => graph.ToMetisGraph(edgeWeight: _ => 0));

        Assert.Contains("vertex b has weight -1", vertexError.Message);
        Assert.Contains("edge a -> b has weight 0", edgeError.Message);
    }

    [Theory]
    [InlineData(long.MaxValue)] // the sum for the two edges is too large
    [InlineData(long.MaxValue / 4 + 1)] // the total of both directions is too large
    public void WeightsThatAreTooLargeAreRejected(long weight)
    {
        var graph = new UndirectedGraph<int, Edge<int>>(allowParallelEdges: true);
        graph.AddVerticesAndEdgeRange([new(1, 2), new(1, 2)]);

        Assert.Throws<InvalidOperationException>(() => graph.ToMetisGraph(edgeWeight: _ => weight));
    }

    [Fact]
    public void GraphsWithInconsistentVerticesAreRejected()
    {
        var repeated = new GraphWithVertices([1, 2, 1]);
        var missing = new GraphWithVertices([1]);
        repeated.AddVerticesAndEdge(new(1, 2));
        missing.AddVerticesAndEdge(new(1, 2));

        Assert.Contains("vertex 1 more than once", Assert.Throws<ArgumentException>("graph", () => repeated.ToMetisGraph()).Message);
        Assert.Contains("1 -> 2", Assert.Throws<ArgumentException>("graph", () => missing.ToMetisGraph()).Message);
    }

    [Fact]
    public void MissingGraphIsRejected()
    {
        Assert.Throws<ArgumentNullException>("graph", () => ((UndirectedGraph<int, Edge<int>>)null!).ToMetisGraph());
    }

    /// <summary>A graph that lists the given vertices, whatever its edges are.</summary>
    private sealed class GraphWithVertices(int[] vertices) : AdjacencyGraph<int, Edge<int>>
    {
        public override IEnumerable<int> Vertices => vertices;
    }
}
