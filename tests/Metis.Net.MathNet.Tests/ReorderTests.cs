using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Storage;

namespace Metis.Tests;

public class ReorderTests
{
    [Fact]
    public void RowsAndColumnsMoveToTheirNewPositions()
    {
        Matrix<double> matrix = Numbered(MatrixGraphTests.Laplacian(4, 5));
        GraphOrdering ordering = matrix.ToMetisGraph().ComputeOrdering();
        Assert.NotEqual(Enumerable.Range(0, 20), ordering.Permutation.ToArray());

        Matrix<double> reordered = matrix.Reorder(ordering);

        for (int i = 0; i < 20; i++)
        {
            for (int j = 0; j < 20; j++)
            {
                Assert.Equal(matrix[ordering.Permutation[i], ordering.Permutation[j]], reordered[i, j]);
            }
        }
    }

    [Fact]
    public void ReorderedMatrixKeepsItsStorage()
    {
        Matrix<double> sparse = MatrixGraphTests.Laplacian(4, 5);
        GraphOrdering ordering = sparse.ToMetisGraph().ComputeOrdering();
        Matrix<double> dense = Matrix<double>.Build.DenseOfMatrix(sparse);
        Matrix<double> diagonal = Matrix<double>.Build.Diagonal(20, 20, i => i + 1);

        Assert.IsType<SparseCompressedRowMatrixStorage<double>>(sparse.Reorder(ordering).Storage);
        Assert.IsType<DenseColumnMajorMatrixStorage<double>>(dense.Reorder(ordering).Storage);
        Assert.Equal(sparse.Reorder(ordering), dense.Reorder(ordering));

        Matrix<double> reorderedDiagonal = diagonal.Reorder(ordering);
        Assert.IsType<DiagonalMatrixStorage<double>>(reorderedDiagonal.Storage);
        Assert.Equal(ordering.Permutation.ToArray().Select(v => v + 1.0), reorderedDiagonal.Diagonal());
    }

    [Fact]
    public void StoredZerosAreKept()
    {
        Matrix<double> matrix = MatrixGraphTests.Laplacian(4, 5) - Matrix<double>.Build.SparseIdentity(20, 20) * 4;
        ((SparseCompressedRowMatrixStorage<double>)matrix.Storage).PopulateExplicitZerosOnDiagonal();
        GraphOrdering ordering = matrix.ToMetisGraph().ComputeOrdering();

        var before = (SparseCompressedRowMatrixStorage<double>)matrix.Storage;
        var after = (SparseCompressedRowMatrixStorage<double>)matrix.Reorder(ordering).Storage;

        Assert.Equal(62 + 20, before.ValueCount);
        Assert.Equal(before.ValueCount, after.ValueCount);
    }

    [Fact]
    public void MatrixItselfDoesNotChange()
    {
        Matrix<double> matrix = Numbered(MatrixGraphTests.Laplacian(4, 5)), copy = matrix.Clone();

        matrix.Reorder(matrix.ToMetisGraph().ComputeOrdering());

        Assert.Equal(copy, matrix);
    }

    [Fact]
    public void SolutionOfAReorderedSystemIsRestored()
    {
        Matrix<double> matrix = MatrixGraphTests.Laplacian(6, 7);
        Vector<double> expected = Vector<double>.Build.Dense(42, i => i * i - 3);
        Vector<double> rightSide = matrix * expected;
        GraphOrdering ordering = matrix.ToMetisGraph().ComputeOrdering();

        Matrix<double> dense = Matrix<double>.Build.DenseOfMatrix(matrix.Reorder(ordering));
        Vector<double> solution = dense.Cholesky().Solve(rightSide.Reorder(ordering)).RestoreOrder(ordering);

        Assert.True((solution - expected).L2Norm() < 1e-9);
    }

    [Fact]
    public void RestoreOrderUndoesReorder()
    {
        GraphOrdering ordering = MatrixGraphTests.Laplacian(4, 5).ToMetisGraph().ComputeOrdering();
        Vector<double> dense = Vector<double>.Build.Dense(20, i => i);
        Vector<double> sparse = Vector<double>.Build.SparseOfIndexed(20, [(3, 1.5), (17, -2.0)]);

        Assert.Equal(ordering.Permutation.ToArray().Select(v => (double)v), dense.Reorder(ordering));
        Assert.Equal(dense, dense.Reorder(ordering).RestoreOrder(ordering));

        Vector<double> reordered = sparse.Reorder(ordering);
        Assert.IsType<SparseVectorStorage<double>>(reordered.Storage);
        Assert.Equal(1.5, reordered[ordering.InversePermutation[3]]);
        Assert.Equal(-2.0, reordered[ordering.InversePermutation[17]]);
        Assert.Equal(sparse, reordered.RestoreOrder(ordering));
    }

    [Fact]
    public void OtherSizesAreRejected()
    {
        GraphOrdering ordering = MatrixGraphTests.Laplacian(4, 5).ToMetisGraph().ComputeOrdering();

        Assert.Throws<ArgumentException>("matrix", () => MatrixGraphTests.Laplacian(4, 4).Reorder(ordering));
        Assert.Throws<ArgumentException>("matrix", () => Matrix<double>.Build.Sparse(20, 21).Reorder(ordering));
        Assert.Throws<ArgumentException>("vector", () => Vector<double>.Build.Dense(19).Reorder(ordering));
        Assert.Throws<ArgumentException>("vector", () => Vector<double>.Build.Dense(21).RestoreOrder(ordering));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Matrix<double> matrix = MatrixGraphTests.Laplacian(4, 5);
        Vector<double> vector = Vector<double>.Build.Dense(20);
        GraphOrdering ordering = matrix.ToMetisGraph().ComputeOrdering();

        Assert.Throws<ArgumentNullException>("matrix", () => ((Matrix<double>)null!).Reorder(ordering));
        Assert.Throws<ArgumentNullException>("ordering", () => matrix.Reorder(null!));
        Assert.Throws<ArgumentNullException>("vector", () => ((Vector<double>)null!).Reorder(ordering));
        Assert.Throws<ArgumentNullException>("ordering", () => vector.Reorder(null!));
        Assert.Throws<ArgumentNullException>("vector", () => ((Vector<double>)null!).RestoreOrder(ordering));
        Assert.Throws<ArgumentNullException>("ordering", () => vector.RestoreOrder(null!));
    }

    /// <summary>A matrix with the same nonzeros, but a different value in each and no symmetry.</summary>
    private static Matrix<double> Numbered(Matrix<double> matrix) =>
        matrix.MapIndexed((i, j, value) => value == 0 ? 0 : 100.0 * i + j + 1);
}
