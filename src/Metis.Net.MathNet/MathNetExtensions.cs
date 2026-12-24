using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Storage;

namespace Metis;

/// <summary>
/// Turns Math.NET Numerics matrices into METIS graphs, and applies fill-reducing orderings to matrices and
/// vectors.
/// </summary>
/// <example>
/// <code>
/// // Split the rows of a sparse matrix into 8 parts with few nonzeros between them.
/// GraphPartition partition = matrix.ToMetisGraph().PartitionKway(8);
///
/// // Reorder a system of equations, solve it, and put the solution back in the original order.
/// GraphOrdering ordering = matrix.ToMetisGraph().ComputeOrdering();
/// Vector&lt;double&gt; y = Solve(matrix.Reorder(ordering), rightSide.Reorder(ordering));
/// Vector&lt;double&gt; x = y.RestoreOrder(ordering);
/// </code>
/// </example>
public static class MathNetExtensions
{
    /// <summary>
    /// Creates the graph of a square matrix: vertex <c>i</c> is row and column <c>i</c>, and an edge joins
    /// <c>i</c> and <c>j</c> when the matrix has a nonzero at <c>(i, j)</c>, at <c>(j, i)</c> or at both.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The diagonal is left out, because METIS graphs have no self-loops. Zeros that a sparse matrix stores
    /// are not edges. The matrix can have any storage, but the graph of a dense one has an edge between nearly
    /// all pairs of vertices.
    /// </para>
    /// <para>
    /// METIS weights are integers. Scale and round the values in <paramref name="edgeWeight"/>, for example
    /// with <c>value =&gt; 1 + (long)Math.Round(1000 * Math.Abs(value))</c>. The nonzeros at <c>(i, j)</c> and
    /// <c>(j, i)</c> are the same edge, so they must get the same weight.
    /// </para>
    /// </remarks>
    /// <param name="matrix">A square matrix. It does not have to be symmetric.</param>
    /// <param name="vertexWeight">
    /// Returns the weight of a vertex, at least 0, from its row number. <see langword="null"/> gives every
    /// vertex weight 1.
    /// </param>
    /// <param name="edgeWeight">
    /// Returns the weight of an edge, at least 1, from the value of its nonzero. <see langword="null"/> gives
    /// every edge weight 1.
    /// </param>
    /// <exception cref="ArgumentException">The matrix is not square, or a weight is too small.</exception>
    /// <exception cref="InvalidOperationException">
    /// The nonzeros at <c>(i, j)</c> and <c>(j, i)</c> have different weights, or the weights add up to more
    /// than METIS can handle.
    /// </exception>
    /// <example>
    /// <code>
    /// // Balance the nonzeros of the parts instead of their rows.
    /// int[] nonzeros = matrix.FoldByRow((count, _) =&gt; count + 1, 0);
    /// MetisGraph graph = matrix.ToMetisGraph(vertexWeight: row =&gt; nonzeros[row]);
    /// </code>
    /// </example>
    public static MetisGraph ToMetisGraph<T>(this Matrix<T> matrix, Func<int, long>? vertexWeight = null, Func<T, long>? edgeWeight = null)
        where T : struct, IEquatable<T>, IFormattable
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (matrix.RowCount != matrix.ColumnCount)
        {
            throw new ArgumentException($"Only a square matrix has a graph, but this one is {matrix.RowCount} x {matrix.ColumnCount}.", nameof(matrix));
        }

        var builder = new MetisGraphBuilder(matrix.RowCount);
        for (int row = 0; row < matrix.RowCount && vertexWeight is not null; row++)
        {
            long weight = vertexWeight(row);
            if (weight < 0)
            {
                throw new ArgumentException($"Vertex weights must not be negative, but row {row} has {weight}.", nameof(vertexWeight));
            }

            builder.SetVertexWeight(row, weight);
        }

        foreach (var (row, column, value) in matrix.Storage.EnumerateNonZeroIndexed())
        {
            if (row == column)
            {
                continue;
            }

            long weight = edgeWeight is null ? 1 : edgeWeight(value);
            if (weight < 1)
            {
                throw new ArgumentException($"Edge weights must be at least 1, but the value {value} at ({row}, {column}) has {weight}.", nameof(edgeWeight));
            }

            builder.AddEdge(row, column, weight);
        }

        return builder.Build();
    }

    /// <summary>
    /// Returns a copy of a square matrix with its rows and columns in a new order: entry <c>(i, j)</c> of the
    /// result is entry <c>(ordering.Permutation[i], ordering.Permutation[j])</c> of the matrix.
    /// </summary>
    /// <remarks>
    /// A symmetric matrix stays symmetric. On a sparse matrix this is much faster than <c>PermuteRows</c> and
    /// <c>PermuteColumns</c>, which go through every entry, also the zeros.
    /// </remarks>
    /// <param name="matrix">A square matrix. The result has the same kind of storage.</param>
    /// <param name="ordering">An ordering of a graph with one vertex per row.</param>
    /// <exception cref="ArgumentException">The matrix is not square, or its size is not that of the ordering.</exception>
    public static Matrix<T> Reorder<T>(this Matrix<T> matrix, GraphOrdering ordering)
        where T : struct, IEquatable<T>, IFormattable
    {
        ArgumentNullException.ThrowIfNull(matrix);
        ArgumentNullException.ThrowIfNull(ordering);
        ReadOnlySpan<int> permutation = ordering.Permutation, inverse = ordering.InversePermutation;
        int n = permutation.Length;
        if (matrix.RowCount != n || matrix.ColumnCount != n)
        {
            throw new ArgumentException($"The ordering is for a {n} x {n} matrix, but this one is {matrix.RowCount} x {matrix.ColumnCount}.", nameof(matrix));
        }

        if (matrix.Storage is SparseCompressedRowMatrixStorage<T> sparse)
        {
            // Copy whole rows, and let Math.NET sort the columns in each. Setting one entry at a time would
            // move all entries after it every time.
            var rowPointers = new int[n + 1];
            var columnIndices = new int[sparse.ValueCount];
            var values = new T[sparse.ValueCount];
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                for (int p = sparse.RowPointers[permutation[i]]; p < sparse.RowPointers[permutation[i] + 1]; p++)
                {
                    columnIndices[count] = inverse[sparse.ColumnIndices[p]];
                    values[count++] = sparse.Values[p];
                }

                rowPointers[i + 1] = count;
            }

            return Matrix<T>.Build.SparseFromCompressedSparseRowFormat(n, n, count, rowPointers, columnIndices, values);
        }

        Matrix<T> result = Matrix<T>.Build.SameAs(matrix);
        foreach (var (row, column, value) in matrix.Storage.EnumerateNonZeroIndexed())
        {
            result.At(ordering.InversePermutation[row], ordering.InversePermutation[column], value);
        }

        return result;
    }

    /// <summary>
    /// Returns a copy of a vector in a new order: entry <c>i</c> of the result is entry
    /// <c>ordering.Permutation[i]</c> of the vector.
    /// </summary>
    /// <remarks>Use it for the right side of a system of equations whose matrix is reordered.</remarks>
    /// <param name="vector">A vector. The result has the same kind of storage.</param>
    /// <param name="ordering">An ordering of a graph with one vertex per entry.</param>
    /// <exception cref="ArgumentException">The size of the vector is not that of the ordering.</exception>
    public static Vector<T> Reorder<T>(this Vector<T> vector, GraphOrdering ordering)
        where T : struct, IEquatable<T>, IFormattable
    {
        ArgumentNullException.ThrowIfNull(ordering);
        return Move(vector, ordering.InversePermutation);
    }

    /// <summary>
    /// Undoes <see cref="Reorder{T}(Vector{T}, GraphOrdering)"/>: entry <c>ordering.Permutation[i]</c> of the
    /// result is entry <c>i</c> of the vector.
    /// </summary>
    /// <remarks>Use it for the solution of a system of equations that was reordered.</remarks>
    /// <param name="vector">A vector. The result has the same kind of storage.</param>
    /// <param name="ordering">The ordering that was given to <c>Reorder</c>.</param>
    /// <exception cref="ArgumentException">The size of the vector is not that of the ordering.</exception>
    public static Vector<T> RestoreOrder<T>(this Vector<T> vector, GraphOrdering ordering)
        where T : struct, IEquatable<T>, IFormattable
    {
        ArgumentNullException.ThrowIfNull(ordering);
        return Move(vector, ordering.Permutation);
    }

    /// <summary>Returns a copy of a vector with entry <c>i</c> moved to <c>target[i]</c>.</summary>
    private static Vector<T> Move<T>(Vector<T> vector, ReadOnlySpan<int> target)
        where T : struct, IEquatable<T>, IFormattable
    {
        ArgumentNullException.ThrowIfNull(vector);
        if (vector.Count != target.Length)
        {
            throw new ArgumentException($"The ordering is for {target.Length} entries, but the vector has {vector.Count}.", nameof(vector));
        }

        if (vector.Storage is SparseVectorStorage<T> sparse)
        {
            var entries = new (int, T)[sparse.ValueCount];
            for (int p = 0; p < entries.Length; p++)
            {
                entries[p] = (target[sparse.Indices[p]], sparse.Values[p]);
            }

            return Vector<T>.Build.SparseOfIndexed(vector.Count, entries);
        }

        Vector<T> result = Vector<T>.Build.SameAs(vector);
        for (int i = 0; i < target.Length; i++)
        {
            result.At(target[i], vector.At(i));
        }

        return result;
    }
}
