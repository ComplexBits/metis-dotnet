# Metis for .NET

.NET bindings for [METIS](https://github.com/KarypisLab/METIS), the serial graph partitioning and
fill-reducing matrix ordering library from the Karypis Lab. One NuGet package carries the managed
assembly and native METIS 5.2.1 builds for every supported platform, so there is nothing else to install.
The builds include [fixes](https://github.com/knizkar/metis-dotnet/tree/main/native#fixes-to-metis) for
inputs that crash or hang METIS 5.2.1.

| Platform | RIDs |
| --- | --- |
| Windows | `win-x64` |
| Linux (glibc 2.28 or later) | `linux-x64`, `linux-arm64` |
| macOS | `osx-x64`, `osx-arm64` |

Targets .NET 8 and .NET 10. METIS is built with 32-bit integers (`idx_t`) and 32-bit floats (`real_t`).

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
recursive bisection. METIS recommends recursive bisection for small part counts (8 or fewer).
`PartitionOptions` sets the objective, imbalance tolerance (`UFactor`), seed, target part weights,
contiguity and the other METIS options; anything left unset keeps the METIS default.

```csharp
var partition = graph.PartitionKway(8, new PartitionOptions
{
    Objective = PartitionObjective.CommunicationVolume,
    UFactor = 50,          // allow 5% imbalance
    Seed = 42,
    Contiguous = true,
});
```

## Fill-reducing ordering

`ComputeOrdering` runs METIS nested dissection on the graph of a sparse symmetric matrix:

```csharp
GraphOrdering ordering = graph.ComputeOrdering();
// Row/column i of the reordered matrix is row/column ordering.Permutation[i] of the original.
ReadOnlySpan<int> perm = ordering.Permutation;
ReadOnlySpan<int> iperm = ordering.InversePermutation;
```

## Samples

[samples/](https://github.com/knizkar/metis-dotnet/tree/main/samples) has four small console apps:
partitioning a grid, balancing services across servers, splitting a triangle mesh, and reordering a
sparse matrix.

## Low-level bindings

`MetisNative` exposes `METIS_PartGraphKway`, `METIS_PartGraphRecursive`, `METIS_NodeND` and
`METIS_SetDefaultOptions` for code that already works with METIS arrays, in two forms. The pointer
overloads match `metis.h` exactly and check nothing. The span overloads first check buffer sizes, the
CSR structure (no self-loops, every edge stored in both directions), the weights, and that the loaded
native library is the METIS 5.2 build with 32-bit `idx_t` that this package ships, because METIS
itself would corrupt memory or hang on such input. Both return a `MetisStatus`; the high-level API
above turns errors into `MetisException`.

## Licenses

The managed code in this repository is licensed under the Apache License, Version 2.0 (see
[LICENSE](LICENSE)), like METIS and GKlib, from which the package's native library is built, so the
package license is `Apache-2.0`. GKlib's sort header `gk_mksort.h` is derived from the GNU C Library's
qsort, and upstream GKlib marks it LGPL-2.1-or-later. [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt),
which is also included in the package, has the upstream notices and license texts.

## Building and testing

Requires the .NET 10 SDK (and the .NET 8 runtime to run the `net8.0` tests).

```shell
# Put a native METIS build for your machine in runtimes/<rid>/native/ (see native/), then:
dotnet test --project tests/Metis.Tests
```

CI builds the native libraries, packs one package with all of them, and runs the tests against that
package on every supported platform. To test a package locally:

```shell
dotnet pack src/Metis -c Release -o artifacts/packages -p:Version=0.1.0-local.1
dotnet test --project tests/Metis.Tests -c Release -p:MetisPackageVersion=0.1.0-local.1
```

Pushing a tag such as `v1.2.3` runs the same build and tests and publishes `Metis.Net` 1.2.3 to
nuget.org (see [.github/workflows/publish.yml](.github/workflows/publish.yml)).
