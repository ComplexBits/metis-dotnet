# Metis for .NET

.NET bindings for [METIS](https://github.com/KarypisLab/METIS), the serial graph partitioning and
fill-reducing matrix ordering library from the Karypis Lab. One NuGet package carries the managed
assembly and native METIS builds for every supported platform, so there is nothing else to install.

This is an unofficial project. It is not affiliated with or endorsed by the Karypis Lab or the University
of Minnesota.

The native builds use a development version of METIS that is newer than the 5.2.1 release (commit
[f86e4e1](https://github.com/KarypisLab/METIS/commit/f86e4e1cd6f891a22676845f6f38a278b028919c), which still
calls itself 5.2.1). They include
[fixes](https://github.com/ComplexBits/metis-dotnet/tree/main/native#fixes-to-metis) for inputs that crash
or hang METIS.

| Platform | RIDs |
| --- | --- |
| Windows | `win-x64`, `win-arm64` |
| Linux (glibc 2.28 or later) | `linux-x64`, `linux-arm64` |
| Alpine Linux (3.13 or later) and others with musl | `linux-musl-x64`, `linux-musl-arm64` |
| macOS | `osx-x64`, `osx-arm64` |

Targets .NET 8 and .NET 10. The package has two builds of METIS, with 32-bit and with 64-bit integers
(`idx_t`). See [64-bit integers](#64-bit-integers). Both use 32-bit floats (`real_t`).

## Install

```shell
dotnet add package Metis.Net
```

## Partition a graph

Describe the graph as an adjacency list, where entry `i` lists the neighbours of vertex `i`.
Each edge can be listed from one end or both; the CSR arrays METIS needs are built for you.

```csharp
using Metis;

// A 2 x 3 grid:  0 - 1 - 2
//                |   |   |
//                3 - 4 - 5
var graph = MetisGraph.FromAdjacencyList(
[
    [1, 3],
    [0, 2, 4],
    [1, 5],
    [0, 4],
    [1, 3, 5],
    [2, 4],
]);

GraphPartition partition = graph.PartitionKway(2);

Console.WriteLine($"Edge cut: {partition.EdgeCut}");
for (int v = 0; v < graph.VertexCount; v++)
{
    Console.WriteLine($"vertex {v} -> part {partition[v]}");
}
```

Other ways to build a graph:

```csharp
// From an edge list, with optional weights.
var ring = MetisGraph.FromEdges(4, [(0, 1), (1, 2), (2, 3), (3, 0)]);
var weighted = MetisGraph.FromEdges(3, [(0, 1, 5), (1, 2, 1)], vertexWeights: [2, 1, 1]);

// Incrementally.
var builder = new MetisGraphBuilder();
int a = builder.AddVertex(weight: 3);
int b = builder.AddVertex();
builder.AddEdge(a, b, weight: 10);
MetisGraph built = builder.Build();

// From CSR arrays you already have (they are validated and copied).
var csr = MetisGraph.FromCsr(xadj, adjncy);
```

`PartitionKway` uses multilevel k-way partitioning and `PartitionRecursive` uses multilevel
recursive bisection. K-way partitioning can also minimize communication volume and keep parts contiguous.
By default it aims for parts within 3% of the average weight, and recursive bisection within 0.1%.
`PartitionOptions` sets the objective, imbalance tolerance (`UFactor`), seed, target part weights,
contiguity and the other METIS options; anything left unset keeps the METIS default. The same seed
gives the same result on every platform.

```csharp
var partition = graph.PartitionKway(8, new PartitionOptions
{
    Objective = PartitionObjective.CommunicationVolume,
    UFactor = 50,          // allow 5% imbalance
    Seed = 42,
    Contiguous = true,
});
```

### Try many seeds

The result of METIS depends on the seed, and one seed can cut noticeably fewer edges than another.
`PartitionKwayBestOf` and `PartitionRecursiveBestOf` try many seeds, use all processors, and return the best
partition:

```csharp
GraphPartition best = graph.PartitionKwayBestOf(partCount: 8, seedCount: 100);

// The seed that won gives the same partition again, without the search.
GraphPartition again = graph.PartitionKway(8, new PartitionOptions { Seed = best.Seed });
```

The best partition is the one with the lowest cut (or communication volume) among those within the imbalance
tolerance. The result does not depend on the number of processors. Pass `PartitionOptions` to set other
options, and `ParallelOptions` to use fewer threads or to cancel.

`PartitionOptions.Attempts` also makes METIS try several times, but on one thread. For recursive bisection it
repeats every bisection instead of the whole partitioning, which often helps more for the same work, so
combine the two: `graph.PartitionRecursiveBestOf(8, seedCount: 20, new PartitionOptions { Attempts = 5 })`.

### Get the results of another METIS build

METIS normally uses the random numbers of the C library, so its results differ between platforms. This package
has its own generator, so its results also differ from those of `gpmetis` or of a C program that uses METIS.
To get the same results, pick the generator of the other build. This works on every platform:

```csharp
// The same parts as "gpmetis -seed=42 my.graph 8" on Linux.
var graph = MetisGraph.FromCsr(xadj, adjncy);
var partition = graph.PartitionKway(8, new PartitionOptions
{
    Seed = 42,
    RandomGenerator = MetisRandomGenerator.Glibc,
});
```

| `RandomGenerator` | The other METIS build |
| --- | --- |
| `SplitMix64` | None, this is the default of this package |
| `Glibc` | Built on Linux, except on Alpine |
| `WindowsCrt` | Built on Windows |
| `GKlib` | Built with GKlib's own generator (`GKRAND`), on any platform |

- The other build has to be METIS 5.2.1 or later. METIS 5.1.0, which Ubuntu, Homebrew and PyMetis still have,
  uses other algorithms, so no generator gives its results.
- Use `FromCsr`, because the order of the neighbours counts. The other methods sort them.
- `PartitionDual` and `PartitionNodal` take the option too, and give the same parts as `mpmetis`.
- If the other build uses fused multiply-add instructions, some results still differ. Builds for arm64 normally
  do, and so do builds with `-march=native`, the default when you compile METIS yourself with GCC.

[native/README.md](https://github.com/ComplexBits/metis-dotnet/tree/main/native#results-of-other-metis-builds)
has the details.

## Partition a mesh

METIS can also split a finite element mesh. Describe it as a list of elements, where entry `i` lists the nodes
of element `i`. Elements may have different numbers of nodes:

```csharp
// Four triangles:  0 - 1 - 2
//                  | / | / |
//                  3 - 4 - 5
var mesh = MetisMesh.FromElements(nodeCount: 6, [[0, 1, 3], [1, 4, 3], [1, 2, 4], [2, 5, 4]]);

// Triangles are neighbours when they share a side, which has two nodes.
MeshPartition parts = mesh.PartitionDual(2, commonNodes: 2);

ReadOnlySpan<int> elementParts = parts.ElementParts;
ReadOnlySpan<int> nodeParts = parts.NodeParts;
```

`PartitionDual` balances the elements, and then puts each node in a part that has one of its elements.
`commonNodes` says how many nodes two elements must share to be neighbours: 2 for triangles and
quadrilaterals, 3 for tetrahedra and 4 for hexahedra. `PartitionNodal` balances the nodes, and then puts each
element in a part that has one of its nodes. Both take `PartitionOptions`, and the mesh can have weights.

`ToDualGraph` and `ToNodalGraph` return the graph as a `MetisGraph`, for example to use `PartitionRecursive` or
`ComputeOrdering` on it.

## Fill-reducing ordering

`ComputeOrdering` runs METIS nested dissection on the graph of a sparse symmetric matrix:

```csharp
GraphOrdering ordering = graph.ComputeOrdering();
// Row/column i of the reordered matrix is row/column ordering.Permutation[i] of the original.
ReadOnlySpan<int> perm = ordering.Permutation;
ReadOnlySpan<int> iperm = ordering.InversePermutation;
```

## Packages for other libraries

These packages convert the types of another library, so you don't have to number the vertices and build the
arrays yourself. Each one also installs `Metis.Net`.

| Package | What it does |
| --- | --- |
| [Metis.Net.QuikGraph](https://github.com/ComplexBits/metis-dotnet/tree/main/src/Metis.Net.QuikGraph) | Partitions [QuikGraph](https://github.com/KeRNeLith/QuikGraph) graphs, and gives the part of each of your own vertices. |
| [Metis.Net.MathNet](https://github.com/ComplexBits/metis-dotnet/tree/main/src/Metis.Net.MathNet) | Partitions the rows of [Math.NET Numerics](https://numerics.mathdotnet.com/) matrices, and applies fill-reducing orderings to matrices and vectors. |

## Samples

[samples/](https://github.com/ComplexBits/metis-dotnet/tree/main/samples) has small console apps:
partitioning a grid, balancing services across servers, splitting a triangle mesh and a 3D mesh of
tetrahedra, building Nanite-style detail levels for a mesh, reordering a sparse matrix, splitting the roads
of a city, and dividing 8 billion people into regions, which takes 64-bit weights.

## Low-level bindings

`MetisNative` exposes `METIS_PartGraphKway`, `METIS_PartGraphRecursive`, `METIS_NodeND`,
`METIS_PartMeshDual`, `METIS_PartMeshNodal`, `METIS_MeshToDual`, `METIS_MeshToNodal`, `METIS_Free` and
`METIS_SetDefaultOptions` for code that already works with METIS arrays, in two forms. The pointer
overloads match `metis.h` and check nothing. The span overloads first check buffer sizes, the
CSR structure (no self-loops, every edge stored in both directions), meshes, the weights, and that the loaded
native library is the METIS version this package ships, with the right `idx_t`, because METIS itself would
corrupt memory or hang on such input. The 5.2.1 release does not work, because it numbers the options
differently. Both return a `MetisStatus`; the high-level API
above turns errors into `MetisException`.

### 64-bit integers

`MetisGraph` takes `long` weights and picks the library itself: it uses the 64-bit one when a weight total
is over 715,827,882, a third of the 32-bit maximum. Pass `long` weights through `MetisGraphBuilder` or
`FromCsr`. `FromEdges` and `FromAdjacencyList` take `int` weights. `MetisMesh` works in the same way, and
always takes `long` weights.

Every `MetisNative` function takes either `int` or `long` arrays. `int` calls the 32-bit library `metis`,
and `long` calls the 64-bit library `metis64`:

```csharp
long[] xadj = [0, 2, 4, 6, 8];
long[] adjncy = [1, 3, 0, 2, 1, 3, 0, 2];
long[] edgeWeights = [.. Enumerable.Repeat(5_000_000_000, 8)];
var part = new long[4];

MetisStatus status = MetisNative.PartGraphKway(xadj, adjncy, 2, part, out long edgeCut, adjwgt: edgeWeights);
```

Use `long` when the vertex weights or the edge weights (counted in both directions) add up to more than
2,147,483,647, or when your data is `long` already. Otherwise use `int`, which needs less memory.
METIS also multiplies vertex weight totals internally: in our test, recursive bisection cut about 10% more
edges when an `int` total was close to that limit.

The span overloads take at most 2,147,483,591 adjacency entries, because a .NET array cannot hold more.
For a larger graph, put the data in native memory and call the `long*` overloads, which check nothing.

## Licenses

The managed code in this repository is licensed under the Apache License, Version 2.0 (see
[LICENSE](https://github.com/ComplexBits/metis-dotnet/blob/main/LICENSE)), like METIS and GKlib, from which the package's native libraries are built, so the
package license is `Apache-2.0`. GKlib's sort header `gk_mksort.h` is derived from the GNU C Library's
qsort, and upstream GKlib marks it LGPL-2.1-or-later. [THIRD-PARTY-NOTICES.txt](https://github.com/ComplexBits/metis-dotnet/blob/main/THIRD-PARTY-NOTICES.txt),
which is also included in the package, has the upstream notices and license texts.

## Building and testing

Requires the .NET 10 SDK (and the .NET 8 runtime to run the `net8.0` tests).

```shell
# Put the native METIS builds for your machine in runtimes/<rid>/native/ (see native/), then:
dotnet test --project tests/Metis.Tests
```

CI builds the native libraries, packs `Metis.Net` with all of them and the other packages in `src/`, and
runs the tests and the samples with those packages on every supported platform. To test the main package
locally, with the native libraries of your machine only:

```shell
dotnet pack src/Metis -c Release -o artifacts/packages -p:Version=0.1.0-local.1 -p:AllowMissingNativeRuntimes=true
dotnet test --project tests/Metis.Tests -c Release -p:MetisPackageVersion=0.1.0-local.1
```

CI also compares the public API of each package with its last release on nuget.org, and fails when a change
would break existing code. If the change is on purpose, allow it with the command below, and commit the
`CompatibilitySuppressions.xml` that it writes next to the project. Delete the file after the next release,
when CI calls it unnecessary.

```shell
# X.Y.Z is the last release.
dotnet pack src/Metis -c Release -o artifacts/packages -p:AllowMissingNativeRuntimes=true \
  -p:PackageValidationBaselineVersion=X.Y.Z -p:ApiCompatGenerateSuppressionFile=true
```

Pushing a tag such as `v1.2.3` runs the same build and tests and publishes version 1.2.3 of all packages to
nuget.org (see [.github/workflows/publish.yml](https://github.com/ComplexBits/metis-dotnet/blob/main/.github/workflows/publish.yml)).
