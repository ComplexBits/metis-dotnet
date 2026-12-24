# Design decisions

Why the library is built the way it is. The [README](../README.md) explains how to use it, and
[native/README.md](../native/README.md) covers the native build.

## Managed library

- **Two layers.** `MetisNative` binds the C API, and `MetisGraph` and `MetisMesh` build on it for everyday
  use. The low level stays public for code that already has METIS arrays.
- **Pointer and span overloads.** The pointer overloads of `MetisNative` match `metis.h` exactly and
  check nothing. The span overloads need no unsafe code, and an empty span means `NULL`, which is how
  METIS marks an optional array.
- **Invalid input is rejected before METIS runs.** METIS checks graphs only in debug builds. Bad input
  makes it corrupt memory or never return, which takes the whole process down. The span overloads
  therefore check sizes, the CSR structure and the weights, and throw. METIS checks the option values
  itself and reports problems through `MetisStatus`.
- **`MetisGraph` is checked once, when it is created.** `FromCsr` checks its copies of the arrays, and the
  builder only produces valid ones. A `MetisGraph` cannot change after that, so partitioning and ordering
  check only sizes. On graphs with a million vertices, checking everything on every call took 10% to 25%
  of the time.
- **The native library is checked once per process.** Other METIS versions number their options
  differently: 5.1.0, which Ubuntu ships, and also the 5.2.1 release, although the development version
  in the package still calls itself 5.2.1. If such a copy is found first, the span overloads throw instead
  of running with the wrong options. The check orders a tiny graph with 1-based numbering, which works
  only when that option is in the expected slot.
- **`LibraryImport`, not `DllImport`.** The marshalling code is generated at compile time, which works
  with trimming and native AOT. Calls are marked `cdecl`, because 32-bit Windows defaults to `stdcall`.
- **The array type picks the integer width.** `int` overloads call the library with a 32-bit `idx_t`, and
  `long` overloads call the one with a 64-bit `idx_t`. Both widths share one generic implementation of the
  input checks.
- **`MetisGraph` has `long` weights and `int` indices, and picks the library itself.** A .NET array holds
  fewer than 2^31 elements, so only weight totals need 64 bits. It switches to `metis64` when a total is
  over a third of `int.MaxValue`, because METIS multiplies totals by up to 3. Other graphs use the 32-bit
  library, which needs less memory.
- **The builder has only `long` weight parameters.** With `int` overloads beside them, calls such as
  `AddVertex([1, 2])` would not compile in C# 12, the default for .NET 8 projects.
- **The best of many seeds is chosen by the rule METIS uses for its own attempts.** `PartitionKwayBestOf` and
  `PartitionRecursiveBestOf` put partitions within the imbalance tolerance first, then compare the cut or
  volume. The lowest cut alone would favour unbalanced partitions, which recursive bisection often returns for
  small graphs with vertex weights. Ties go to the earlier seed, so the result is the same with any number of
  threads. By default there is one call per processor, because more would only need more memory.
- **Assembly name `Metis.Net`, namespace `Metis`.** An assembly called `Metis.dll` would collide with
  the native `metis.dll`, because Windows file names ignore case.
- **Meshes with elements of fewer than two nodes are rejected.** In the dual graph, METIS joins such an element
  to itself, and it cannot partition a graph with self-loops. The nodal functions of `MetisNative` still take
  them, because they are harmless there.
- **The graph of a mesh is counted when it could be too large.** METIS counts its edges in `idx_t`, and writes
  outside its buffers when they do not fit. For most meshes, an upper bound that is quick to compute is low
  enough. For the others, the edges are counted before the call. If there are too many for 32 bits, the span
  overloads throw, and `MetisMesh` switches to `metis64`.
- **METIS never sees a 1-based mesh from the span overloads.** It would renumber the arrays in place, and leave
  them and the options changed when it fails. So they pass 0-based copies.

## Integration packages

- **One package for each library.** `Metis.Net` depends on nothing, and nobody has to download a library
  they don't use. All packages have the same version and are released together, so an integration package
  always has a `Metis.Net` that it was tested with.
- **They use only the public API of `Metis.Net`.** NuGet can combine an integration package with a newer
  `Metis.Net`, where internal code may have changed.
- **Their types are in the namespace `Metis`.** One `using` is enough. A namespace such as
  `Metis.QuikGraph` would also hide QuikGraph's own namespace from all code in a `Metis` namespace.
- **QuikGraph: weights of parallel edges are added up.** QuikGraph allows several edges between two vertices,
  and edges in both directions, but METIS allows one. With the sum, the edge cut is the total weight of the
  QuikGraph edges between parts. `MetisGraphBuilder` instead treats a repeated edge as the same edge.
- **QuikGraph: self-loops are left out, not rejected.** QuikGraph allows them and no partition can cut them.
- **Math.NET: the graph has an edge where the matrix or its transpose has a nonzero.** METIS needs a symmetric
  graph, and this is the usual one for a matrix that is not symmetric. Two nonzeros of the same edge with
  different weights are an error rather than a sum, which would double all weights of a symmetric matrix.
- **Math.NET: `Reorder` builds a new matrix.** Math.NET's `PermuteRows` and `PermuteColumns` go through every
  entry, also the zeros. For a sparse matrix with 3600 rows they took a second, and `Reorder` less than a
  millisecond.

## Native library

- **One package with every platform and both integer widths.** Each platform gets two files, `metis` and
  `metis64`, that each contain METIS and GKlib, so users install nothing else. METIS fixes the width when
  it is compiled, so 64-bit integers need a second library. It adds about 0.2 MB per platform before
  compression.
- **`real_t` is 32-bit in both libraries.** METIS uses it for part weights, tolerances and balance
  heuristics. With the same `real_t`, `metis` and `metis64` gave the same partition on every graph we
  compared, which the tests check on a few of them, and the `float` parameters are the same in both sets
  of overloads. With a 64-bit `real_t`, 29 of 480 test partitions differed from the 32-bit library's. With
  weights around 2^45, where `float` rounds, the average edge cut was less than 0.1% better.
- **METIS and GKlib are pinned git submodules, and stay unmodified.** Bug fixes are patches that the
  build applies to copies.
- **METIS may not touch process-wide state.** GKlib replaces signal handlers and shares `rand()`
  between threads, which breaks .NET's own handlers and makes seeded results depend on other threads.
  The build redirects both to thread-local versions.
- **The same seed gives the same result on every platform.** The build uses its own random number
  generator and turns off fused multiply-add, which only arm64 builds would use. The native tests compare
  their results with recorded fingerprints on every platform. [native/README.md](../native/README.md)
  lists the rare exceptions.
- **The random numbers of other METIS builds are an option, not the default.** Some people need the results of
  another build. `MetisRandomGenerator` names that build's generator instead of calling the C library's `rand()`,
  which all threads share and which is different on every platform. So these results are the same everywhere
  too, and other calls do not affect them.
