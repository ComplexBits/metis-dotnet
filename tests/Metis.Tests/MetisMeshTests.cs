namespace Metis.Tests;

public class MetisMeshTests
{
    private const long Heavy = 3_000_000_000;

    private static MeshPartition Partition(MetisMesh mesh, int parts, bool dual, PartitionOptions? options = null) =>
        dual ? mesh.PartitionDual(parts, 2, options) : mesh.PartitionNodal(parts, options);

    private static MetisGraph Graph(MetisMesh mesh, bool dual) => dual ? mesh.ToDualGraph(2) : mesh.ToNodalGraph();

    [Fact]
    public void ElementsAndArraysGiveTheSameMesh()
    {
        // A triangle, a quadrilateral and a bar.
        int[][] elements = [[0, 1, 2], [2, 1, 3, 4], [4, 5]];

        var fromElements = MetisMesh.FromElements(7, elements, [1, 2, 3], [1, 1, 1, 1, 1, 1, 9]);
        var fromCsr = MetisMesh.FromCsr(7, [0, 3, 7, 9], [0, 1, 2, 2, 1, 3, 4, 4, 5], [1, 2, 3], [1, 1, 1, 1, 1, 1, 9]);

        foreach (var mesh in new[] { fromElements, fromCsr })
        {
            Assert.Equal(7, mesh.NodeCount);
            Assert.Equal(3, mesh.ElementCount);
            Assert.Equal([0, 3, 7, 9], mesh.ElementOffsets.ToArray());
            Assert.Equal([0, 1, 2, 2, 1, 3, 4, 4, 5], mesh.ElementNodes.ToArray());
            Assert.Equal([2, 1, 3, 4], mesh.GetElementNodes(1).ToArray());
            Assert.Equal([1, 2, 3], mesh.ElementWeights.ToArray());
            Assert.Equal([1, 1, 1, 1, 1, 1, 9], mesh.NodeWeights.ToArray());
            Assert.Throws<ArgumentOutOfRangeException>(() => mesh.GetElementNodes(3));
        }
    }

    [Fact]
    public void RepeatedNodesCountOnce()
    {
        // A square squeezed into a triangle. It shares only the node 2 with the other triangle, but twice.
        int[][] elements = [[0, 1, 2, 2], [2, 3, 4]];
        MetisMesh[] meshes = [MetisMesh.FromElements(5, elements), MetisMesh.FromCsr(5, [0, 4, 7], TestMeshes.Nodes(elements))];

        Assert.All(meshes, mesh =>
        {
            Assert.Equal([0, 1, 2], mesh.GetElementNodes(0).ToArray());
            Assert.Equal(0, mesh.ToDualGraph(2).EdgeCount);
            Assert.Equal(1, mesh.ToDualGraph(1).EdgeCount);
        });
    }

    [Fact]
    public void InvalidMeshesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MetisMesh.FromElements(-1, []));
        Assert.Contains("node 3", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(3, [[0, 1, 3]])).Message);
        Assert.Contains("node -1", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(3, [[0, 1], [-1, 1]])).Message);
        Assert.Contains("Element 1", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(3, [[0, 1], [2]])).Message);
        Assert.Contains("Element 0", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(3, [[2, 2]])).Message);
        Assert.Contains("element 0", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(3, [null!])).Message);

        Assert.Equal("elementOffsets", Assert.Throws<ArgumentException>(() => MetisMesh.FromCsr(3, [], [])).ParamName);
        Assert.Equal("elementOffsets", Assert.Throws<ArgumentException>(() => MetisMesh.FromCsr(3, [1, 3], [0, 1, 2])).ParamName);
        Assert.Equal("elementOffsets", Assert.Throws<ArgumentException>(() => MetisMesh.FromCsr(3, [0, 2], [0, 1, 2])).ParamName);
        Assert.Equal("elementOffsets", Assert.Throws<ArgumentException>(() => MetisMesh.FromCsr(3, [0, 2, 1, 3], [0, 1, 2])).ParamName);
        Assert.Equal("elementOffsets", Assert.Throws<ArgumentException>(() => MetisMesh.FromCsr(3, [0, 9, 3], [0, 1, 2])).ParamName);
        Assert.Equal("elementNodes", Assert.Throws<ArgumentException>(() => MetisMesh.FromCsr(3, [0, 3], [0, 1, 3])).ParamName);

        Assert.Equal("elementWeights", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(2, [[0, 1]], [1, 2])).ParamName);
        Assert.Equal("nodeWeights", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(2, [[0, 1]], null, [1, -1])).ParamName);
        Assert.Equal("nodeWeights", Assert.Throws<ArgumentException>(() => MetisMesh.FromElements(2, [[0, 1]], null, [long.MaxValue, 1])).ParamName);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void GraphsMatchTheirDefinition(int commonNodes)
    {
        int[][] elements = TestMeshes.Mixed(60, 80, seed: 5);
        var mesh = MetisMesh.FromElements(60, elements);

        // FromCsr checks everything that METIS needs from a graph.
        foreach (var (graph, expected) in new[]
        {
            (mesh.ToDualGraph(commonNodes), TestMeshes.DualGraph(elements, commonNodes)),
            (mesh.ToNodalGraph(), TestMeshes.NodalGraph(60, elements)),
        })
        {
            var checkedGraph = MetisGraph.FromCsr(graph.Xadj, graph.Adjacency);
            Assert.All(Enumerable.Range(0, expected.VertexCount), v =>
                Assert.Equal(expected.GetNeighbors(v).ToArray(), checkedGraph.GetNeighbors(v).ToArray().Order()));
        }
    }

    [Fact]
    public void SquaresAreSplitNearOptimally()
    {
        // 16 x 16 squares in 4 parts: at best, two straight cuts of 16 sides.
        var mesh = MetisMesh.FromElements(17 * 17, TestMeshes.Squares(16, 16));

        var partition = mesh.PartitionDual(4, commonNodes: 2);

        Assert.Equal(4, partition.PartCount);
        Assert.InRange(partition.ObjectiveValue, 32, 48);
        Assert.All(partition.GetElementsByPart(), elements => Assert.InRange(elements.Length, 56, 72));
        Assert.All(partition.GetNodesByPart(), nodes => Assert.InRange(nodes.Length, 56, 90));
        Assert.Equal(TestGraphs.Identity(256), partition.GetElementsByPart().SelectMany(e => e).Order());
        Assert.Equal(TestGraphs.Identity(289), partition.GetNodesByPart().SelectMany(n => n).Order());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PartitioningTheGraphGivesTheSameParts(bool dual)
    {
        var mesh = MetisMesh.FromElements(21 * 21, TestMeshes.Triangles(20, 20));
        var options = new PartitionOptions
        {
            Objective = PartitionObjective.CommunicationVolume, Contiguous = true, Seed = 3, Attempts = 2,
        };

        var partition = Partition(mesh, 7, dual, options);
        var ofGraph = Graph(mesh, dual).PartitionKway(7, options);

        Assert.Equal(ofGraph.ToArray(), (dual ? partition.ElementParts : partition.NodeParts).ToArray());
        Assert.Equal(ofGraph.ObjectiveValue, partition.ObjectiveValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WeightsAreBalancedInBothLibraries(bool dual)
    {
        // The left half weighs three times as much. With large weights, the total needs 64 bits.
        int[][] squares = TestMeshes.Squares(20, 20);
        foreach (long unit in new[] { 1, Heavy })
        {
            var weights = new long[dual ? 400 : 441];
            for (int v = 0; v < weights.Length; v++)
            {
                weights[v] = unit * (v % (dual ? 20 : 21) < 10 ? 3 : 1);
            }

            var mesh = MetisMesh.FromElements(441, squares, dual ? weights : null, dual ? null : weights);
            var partition = Partition(mesh, 4, dual, new PartitionOptions { TargetPartWeights = [0.1f, 0.2f, 0.3f, 0.4f] });

            var graph = Graph(mesh, dual);
            Assert.Equal(weights, graph.VertexWeights.ToArray());
            int[] parts = (dual ? partition.ElementParts : partition.NodeParts).ToArray();
            Assert.Equal(graph.ComputeEdgeCut(parts), partition.ObjectiveValue);
            for (int p = 0; p < 4; p++)
            {
                double share = (double)weights.Where((_, v) => parts[v] == p).Sum() / weights.Sum();
                Assert.InRange(share, 0.1 * (p + 1) - 0.03, 0.1 * (p + 1) + 0.03);
            }
        }
    }

    [Fact]
    public void NodesWithoutElementsGetAPartOnlyFromNodalPartitioning()
    {
        var mesh = MetisMesh.FromElements(12, TestMeshes.Triangles(2, 2));

        var dual = mesh.PartitionDual(2, commonNodes: 2);
        var nodal = mesh.PartitionNodal(2);

        Assert.Equal([-1, -1, -1], dual.NodeParts[9..].ToArray());
        Assert.Equal(TestGraphs.Identity(9), dual.GetNodesByPart().SelectMany(n => n).Order());
        Assert.All(nodal.NodeParts.ToArray(), p => Assert.InRange(p, 0, 1));
        Assert.Equal(0, mesh.ToNodalGraph().GetDegree(11));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnePartAndNoElementsWork(bool dual)
    {
        var single = Partition(MetisMesh.FromElements(9, TestMeshes.Triangles(2, 2)), 1, dual);
        Assert.Equal(new int[8], single.ElementParts.ToArray());
        Assert.Equal(new int[9], single.NodeParts.ToArray());
        Assert.Equal(0, single.ObjectiveValue);

        var withoutElements = MetisMesh.FromElements(2, []);
        Assert.Empty(Partition(withoutElements, 2, dual).ElementParts.ToArray());
        Assert.Equal(dual ? 0 : 2, Graph(withoutElements, dual).VertexCount);
        Assert.Empty(Partition(MetisMesh.FromElements(0, []), 2, dual).NodeParts.ToArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvalidArgumentsAreRejected(bool dual)
    {
        var mesh = MetisMesh.FromElements(9, TestMeshes.Triangles(2, 2));

        Assert.Throws<ArgumentOutOfRangeException>(() => Partition(mesh, 0, dual));
        Assert.Throws<ArgumentOutOfRangeException>(() => mesh.PartitionDual(2, commonNodes: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => mesh.ToDualGraph(0));
        Assert.Throws<ArgumentException>(() => Partition(mesh, 2, dual, new PartitionOptions { InitialPartitioning = MetisInitialPartitioning.Grow }));
        Assert.Contains("UFactor", Assert.Throws<ArgumentException>(() => Partition(mesh, 2, dual, new PartitionOptions { ImbalanceTolerances = [1.1f] })).Message);

        var error = Assert.Throws<MetisException>(() => Partition(mesh, 2, dual, new PartitionOptions { Iterations = 0 }));
        Assert.Equal(dual ? "METIS_PartMeshDual" : "METIS_PartMeshNodal", error.Function);
    }
}
