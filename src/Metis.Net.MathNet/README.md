# Metis.Net.MathNet

Partitions and reorders [Math.NET Numerics](https://numerics.mathdotnet.com/) matrices with
[METIS](https://github.com/KarypisLab/METIS): splits the rows of a sparse matrix into parts of about the same
size with few nonzeros between them, and finds orders of its rows and columns that keep its Cholesky factor
sparse. It connects Math.NET Numerics to [Metis.Net](https://www.nuget.org/packages/Metis.Net), which has the
METIS builds for Windows, Linux and macOS.

This is an unofficial project. It is not affiliated with Math.NET or with the Karypis Lab, which makes METIS.

## Install

```shell
dotnet add package Metis.Net.MathNet
```

## Split the rows of a matrix

Call `ToMetisGraph` on a square matrix, and then `PartitionKway` or `PartitionRecursive`. Every row is a vertex
of the graph, and every nonzero outside the diagonal is an edge between its row and its column:

```csharp
using MathNet.Numerics.LinearAlgebra;
using Metis;

// Two groups of rows, 0-2 and 3-5, that only the nonzeros at (2, 3) and (3, 2) connect.
Matrix<double> matrix = Matrix<double>.Build.SparseOfArray(new double[,]
{
    {  4, -1, -1,  0,  0,  0 },
    { -1,  4, -1,  0,  0,  0 },
    { -1, -1,  4, -1,  0,  0 },
    {  0,  0, -1,  4, -1, -1 },
    {  0,  0,  0, -1,  4, -1 },
    {  0,  0,  0, -1, -1,  4 },
});

GraphPartition partition = matrix.ToMetisGraph().PartitionKway(2);

Console.WriteLine($"Row 0 is in part {partition[0]}");
Console.WriteLine($"Edges between the parts: {partition.EdgeCut}"); // 1

foreach (int[] rows in partition.GetVerticesByPart())
{
    Console.WriteLine(string.Join(", ", rows));
}
```

When each part goes to another thread or machine, the edges between parts are the values that these have to
exchange to multiply the matrix with a vector.

## Weights

- `vertexWeight` returns the weight of a row, 0 or more, from its number. Every part gets about the same total.
- `edgeWeight` returns the weight of an edge, 1 or more, from the value of its nonzero. METIS avoids cutting
  heavy edges.

Without these functions, every row and every edge weighs 1. To balance the work of a multiplication, weigh each
row by its number of nonzeros:

```csharp
int[] nonzeros = matrix.FoldByRow((count, _) => count + 1, 0);
MetisGraph graph = matrix.ToMetisGraph(vertexWeight: row => nonzeros[row]);
```

METIS works with whole numbers, so scale and round the values of the matrix. Here a value of 0.25 weighs 251:

```csharp
MetisGraph graph = matrix.ToMetisGraph(edgeWeight: value => 1 + (long)Math.Round(1000 * Math.Abs(value)));
```

## Reorder a system of equations

The Cholesky factor of a sparse matrix has more nonzeros than the matrix, and how many more depends on the order
of the rows. `ComputeOrdering` finds a good order. `Reorder` applies it to a matrix or a vector, and
`RestoreOrder` puts the solution back in the original order.

Math.NET Numerics has no Cholesky factorization for sparse matrices: its own goes through all entries, also the
zeros, so the order makes no difference there. This example uses
[CSparse.NET](https://github.com/wo80/CSparse.NET) to solve `matrix * x = rightSide` for a symmetric positive
definite matrix:

```csharp
using CSparse.Double.Factorization;
using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Storage;
using Metis;

GraphOrdering ordering = matrix.ToMetisGraph().ComputeOrdering();

// The matrix is symmetric, so its rows are also the columns that CSparse.NET expects.
var storage = (SparseCompressedRowMatrixStorage<double>)matrix.Reorder(ordering).Storage;
var reordered = new CSparse.Double.SparseMatrix(
    storage.RowCount, storage.ColumnCount, storage.Values, storage.ColumnIndices, storage.RowPointers);

// Natural keeps the order from METIS, where CSparse.NET would otherwise choose its own.
SparseCholesky cholesky = SparseCholesky.Create(reordered, CSparse.ColumnOrdering.Natural);

var solution = new double[matrix.RowCount];
cholesky.Solve(rightSide.Reorder(ordering).ToArray(), solution);
Vector<double> x = Vector<double>.Build.Dense(solution).RestoreOrder(ordering);
```

For the 5-point Laplacian of a 300 x 300 grid, which has 90,000 rows, the factor has 2.4 million nonzeros in
this order and 27 million without it.

## Which entries become edges

- A nonzero at `(i, j)`, at `(j, i)` or at both gives one edge between `i` and `j`, so the matrix does not have
  to be symmetric. With `edgeWeight`, two nonzeros of the same edge must get the same weight, or `ToMetisGraph`
  throws. If your matrix has other values on each side of the diagonal, convert
  `matrix.PointwiseAbs() + matrix.Transpose().PointwiseAbs()` instead.
- The diagonal is left out, because METIS graphs have no self-loops.
- Zeros that a sparse matrix stores are not edges.

All element types and storages of Math.NET Numerics work, but the graph of a dense matrix joins nearly all pairs
of rows, and there is nothing to gain from splitting it.

## Options and other METIS functions

`ToMetisGraph` returns the `MetisGraph` of Metis.Net, so all its options and methods are available. See the
[Metis.Net README](https://github.com/ComplexBits/metis-dotnet#readme).

## License

[Apache-2.0](https://github.com/ComplexBits/metis-dotnet/blob/main/LICENSE). Math.NET Numerics has its own
license, MIT.
