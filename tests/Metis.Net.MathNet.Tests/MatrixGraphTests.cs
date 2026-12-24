using System.Numerics;
using MathNet.Numerics.LinearAlgebra;

namespace Metis.Tests;

public class MatrixGraphTests
{
    [Fact]
    public void NonzerosBecomeEdgesAndTheDiagonalIsLeftOut()
    {
        // The 1D Laplacian, whose graph is the path 0-1-2-3.
        Matrix<double> matrix = Laplacian(1, 4);

        MetisGraph graph = matrix.ToMetisGraph();

        Assert.Equal(4, graph.VertexCount);
        Assert.Equal([0, 1, 3, 5, 6], graph.Xadj.ToArray());
        Assert.Equal([1, 0, 2, 1, 3, 2], graph.Adjacency.ToArray());
        Assert.False(graph.HasEdgeWeights);
        Assert.False(graph.HasVertexWeights);
    }

    [Fact]
    public void NonzeroOnOneSideOfTheDiagonalIsEnough()
    {
        // (0, 1) is only above the diagonal, (2, 0) only below, and (1, 2) on both sides with different values.
        Matrix<double> matrix = Matrix<double>.Build.SparseOfIndexed(3, 3, [(0, 1, 5.0), (2, 0, -1.0), (1, 2, 3.0), (2, 1, 4.0)]);

        MetisGraph graph = matrix.ToMetisGraph();

        Assert.Equal(3, graph.EdgeCount);
        Assert.Equal([1, 2], graph.GetNeighbors(0).ToArray());
        Assert.Equal([0, 2], graph.GetNeighbors(1).ToArray());
        Assert.Equal([0, 1], graph.GetNeighbors(2).ToArray());
    }

    [Fact]
    public void StoredZerosAreNotEdges()
    {
        Matrix<double> matrix = Matrix<double>.Build.SparseFromCompressedSparseRowFormat(
            3, 3, valueCount: 4, rowPointers: [0, 2, 3, 4], columnIndices: [1, 2, 0, 0], values: [1.0, 0.0, 1.0, -0.0]);

        MetisGraph graph = matrix.ToMetisGraph();

        Assert.Equal(1, graph.EdgeCount);
        Assert.Equal([1], graph.GetNeighbors(0).ToArray());
        Assert.Equal(0, graph.GetDegree(2));
    }

    [Fact]
    public void EveryStorageGivesTheSameGraph()
    {
        Matrix<double> sparse = Laplacian(4, 5);
        Matrix<double> dense = Matrix<double>.Build.DenseOfMatrix(sparse);

        MetisGraph expected = sparse.ToMetisGraph(), actual = dense.ToMetisGraph();

        Assert.Equal(expected.Xadj.ToArray(), actual.Xadj.ToArray());
        Assert.Equal(expected.Adjacency.ToArray(), actual.Adjacency.ToArray());
        Assert.Equal(0, Matrix<double>.Build.Diagonal(5, 5, 2.0).ToMetisGraph().EdgeCount);
    }

    [Fact]
    public void EveryElementTypeWorks()
    {
        (int, int)[] cells = [(0, 1), (1, 0), (1, 2), (2, 1), (2, 2)];

        MetisGraph[] graphs =
        [
            Matrix<float>.Build.SparseOfIndexed(3, 3, cells.Select(c => (c.Item1, c.Item2, 1f))).ToMetisGraph(),
            Matrix<Complex>.Build.SparseOfIndexed(3, 3, cells.Select(c => (c.Item1, c.Item2, Complex.ImaginaryOne))).ToMetisGraph(),
            Matrix<MathNet.Numerics.Complex32>.Build.SparseOfIndexed(3, 3, cells.Select(c => (c.Item1, c.Item2, MathNet.Numerics.Complex32.One))).ToMetisGraph(),
        ];

        Assert.All(graphs, graph => Assert.Equal([1, 0, 2, 1], graph.Adjacency.ToArray()));
    }

    [Fact]
    public void EdgeWeightsComeFromTheValues()
    {
        Matrix<double> matrix = Matrix<double>.Build.SparseOfIndexed(3, 3, [(0, 0, 9.0), (0, 1, -0.25), (1, 0, -0.25), (1, 2, 0.5)]);

        MetisGraph graph = matrix.ToMetisGraph(edgeWeight: value => (long)Math.Round(100 * Math.Abs(value)));

        Assert.Equal([1, 0, 2, 1], graph.Adjacency.ToArray());
        Assert.Equal([25, 25, 50, 50], graph.EdgeWeights.ToArray());
    }

    [Fact]
    public void DifferentWeightsAcrossTheDiagonalAreRejected()
    {
        Matrix<double> matrix = Matrix<double>.Build.SparseOfIndexed(2, 2, [(0, 1, 1.0), (1, 0, 2.0)]);

        var error = Assert.Throws<InvalidOperationException>(() => matrix.ToMetisGraph(edgeWeight: value => (long)value));

        Assert.Contains("different weights", error.Message);
        Assert.Equal(1, matrix.ToMetisGraph().EdgeCount);
    }

    [Fact]
    public void EdgeWeightBelowOneNamesTheEntry()
    {
        Matrix<double> matrix = Matrix<double>.Build.SparseOfIndexed(8, 8, [(0, 1, 1.0), (3, 7, 0.4)]);

        var error = Assert.Throws<ArgumentException>(() => matrix.ToMetisGraph(edgeWeight: value => (long)value));

        Assert.Equal("edgeWeight", error.ParamName);
        Assert.Contains("(3, 7)", error.Message);
    }

    [Fact]
    public void VertexWeightsComeFromTheRowNumbers()
    {
        // The work of multiplying each row with a vector: its number of nonzeros.
        Matrix<double> matrix = Laplacian(1, 4);
        int[] nonzeros = matrix.FoldByRow((count, _) => count + 1, 0);

        MetisGraph graph = matrix.ToMetisGraph(vertexWeight: row => nonzeros[row]);

        Assert.Equal([2, 3, 3, 2], graph.VertexWeights.ToArray());
        Assert.False(graph.HasEdgeWeights);
    }

    [Fact]
    public void WeightsMayNeed64Bits()
    {
        const long Heavy = 5_000_000_000;

        MetisGraph graph = Laplacian(10, 10).ToMetisGraph(edgeWeight: _ => Heavy, vertexWeight: _ => Heavy);
        GraphPartition partition = graph.PartitionKway(2);

        Assert.InRange(partition.EdgeCut, 10 * Heavy, 13 * Heavy);
    }

    [Fact]
    public void NegativeVertexWeightNamesTheRow()
    {
        var error = Assert.Throws<ArgumentException>(() => Laplacian(1, 4).ToMetisGraph(vertexWeight: row => 1 - row));

        Assert.Equal("vertexWeight", error.ParamName);
        Assert.Contains("row 2", error.Message);
    }

    [Fact]
    public void OnlySquareMatricesHaveAGraph()
    {
        var error = Assert.Throws<ArgumentException>(() => Matrix<double>.Build.Sparse(3, 4).ToMetisGraph());

        Assert.Equal("matrix", error.ParamName);
        Assert.Contains("3 x 4", error.Message);
    }

    [Fact]
    public void NullMatrixIsRejected()
    {
        Assert.Throws<ArgumentNullException>("matrix", () => ((Matrix<double>)null!).ToMetisGraph());
    }

    [Fact]
    public void MatrixCanBePartitioned()
    {
        GraphPartition partition = Laplacian(10, 10).ToMetisGraph().PartitionKway(4);

        Assert.InRange(partition.EdgeCut, 20, 30);
        Assert.All(partition.GetPartSizes(), size => Assert.InRange(size, 20, 30));
    }

    /// <summary>The 5-point Laplacian of a grid, with its rows and columns numbered row by row.</summary>
    internal static Matrix<double> Laplacian(int rows, int columns)
    {
        int n = rows * columns;
        return Matrix<double>.Build.SparseOfIndexed(n, n, Entries());

        IEnumerable<(int, int, double)> Entries()
        {
            for (int v = 0; v < n; v++)
            {
                yield return (v, v, 4);
                if (v % columns < columns - 1)
                {
                    yield return (v, v + 1, -1);
                    yield return (v + 1, v, -1);
                }

                if (v + columns < n)
                {
                    yield return (v, v + columns, -1);
                    yield return (v + columns, v, -1);
                }
            }
        }
    }
}
