# Metis.Net.QuikGraph

Partitions [QuikGraph](https://github.com/KeRNeLith/QuikGraph) graphs with
[METIS](https://github.com/KarypisLab/METIS): splits the vertices of a graph into parts of about the same
weight, and keeps the number, or the weight, of the edges between the parts small. It connects QuikGraph to
[Metis.Net](https://www.nuget.org/packages/Metis.Net), which has the METIS builds for Windows, Linux and macOS.

This is an unofficial project. It is not affiliated with QuikGraph or with the Karypis Lab, which makes METIS.

## Install

```shell
dotnet add package Metis.Net.QuikGraph
```

## Partition a graph

Call `ToMetisGraph` on the graph, and then `PartitionKway` or `PartitionRecursive`. This example puts six
services on two servers, so that services that call each other a lot are on the same one:

```csharp
using Metis;
using QuikGraph;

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

Console.WriteLine($"web is on server {servers["web"]}");
Console.WriteLine($"Calls between servers: {servers.EdgeCut}"); // 50, from cart to orders

foreach (string[] services in servers.GetVerticesByPart())
{
    Console.WriteLine(string.Join(", ", services));
}

// The edges between parts.
var between = calls.Edges.Where(call => servers[call.Source] != servers[call.Target]);
```

It works with every QuikGraph type that can list its vertices and edges (`IEdgeListGraph`), so also with
`AdjacencyGraph`, `BidirectionalGraph` and `CompressedSparseRowGraph`.

## Weights

- `vertexWeight` returns the weight of a vertex, 0 or more. Every part gets about the same total.
- `edgeWeight` returns the weight of an edge, 1 or more. METIS avoids cutting heavy edges, so a high weight
  means that the two ends belong together. If your edges have lengths or costs, turn them around first.

Without these functions, every vertex and every edge weighs 1. METIS works with whole numbers, so scale and
round weights that are fractions.

## What happens to the edges

METIS graphs are undirected and have at most one edge between two vertices:

- The direction of an edge is ignored.
- All edges between the same two vertices, in both directions, become one edge with the sum of their weights.
- Self-loops are left out, because no partition can cut them.

So `EdgeCut` is always the total weight of the QuikGraph edges whose ends are in different parts.

## Options and other METIS functions

`PartitionKway` and `PartitionRecursive` take the same `PartitionOptions` as in Metis.Net, for example to set
the size of each part, a seed, or how much the parts may differ. See the
[Metis.Net README](https://github.com/ComplexBits/metis-dotnet#readme).

For everything else, the `Graph` property has the `MetisGraph` with numbered vertices, and `Vertices` tells
which vertex each number stands for:

```csharp
MetisGraph<string> converted = calls.ToMetisGraph();
GraphOrdering ordering = converted.Graph.ComputeOrdering();
string first = converted.Vertices[ordering.Permutation[0]];
```

`MapPartition` turns a `GraphPartition` of the numbered graph into a `GraphPartition<TVertex>`.

## License

[Apache-2.0](https://github.com/ComplexBits/metis-dotnet/blob/main/LICENSE). QuikGraph has its own license,
MS-PL.
