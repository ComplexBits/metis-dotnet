using System.Runtime.InteropServices;
using QuikGraph;

namespace Metis;

/// <summary>Converts QuikGraph graphs to METIS graphs.</summary>
public static class QuikGraphExtensions
{
    /// <summary>
    /// Copies a QuikGraph graph into a graph that METIS can partition. It works with every graph type that
    /// can list its vertices and edges, such as <see cref="UndirectedGraph{TVertex, TEdge}"/>,
    /// <see cref="AdjacencyGraph{TVertex, TEdge}"/> and <see cref="BidirectionalGraph{TVertex, TEdge}"/>.
    /// </summary>
    /// <remarks>
    /// METIS graphs are undirected, and have at most one edge between two vertices. So the direction of an edge
    /// is ignored, and all edges between the same two vertices become one edge with the sum of their weights.
    /// Self-loops are left out. The edge cut of a partition is therefore the total weight of the QuikGraph edges
    /// whose ends are in different parts.
    /// </remarks>
    /// <param name="graph">The graph to copy. Later changes to it do not affect the copy.</param>
    /// <param name="vertexWeight">
    /// Returns the weight of a vertex, which must not be negative. METIS gives every part about the same total
    /// weight. <see langword="null"/> means 1 for every vertex.
    /// </param>
    /// <param name="edgeWeight">
    /// Returns the weight of an edge, which must be at least 1. METIS avoids cutting heavy edges, so this is how
    /// strongly an edge holds its ends together, not a length or a cost. It is not called for self-loops.
    /// <see langword="null"/> means 1 for every edge.
    /// </param>
    /// <exception cref="ArgumentException">
    /// A weight is too small, or the graph lists a vertex twice or an edge whose end is not one of its vertices.
    /// </exception>
    /// <exception cref="InvalidOperationException">The weights add up to more than a <see cref="long"/> can hold.</exception>
    /// <example>
    /// <code>
    /// var graph = new UndirectedGraph&lt;string, TaggedEdge&lt;string, int&gt;&gt;();
    /// graph.AddVerticesAndEdge(new("web", "cart", 100));
    /// graph.AddVerticesAndEdge(new("cart", "orders", 5));
    /// graph.AddVerticesAndEdge(new("orders", "billing", 80));
    ///
    /// GraphPartition&lt;string&gt; halves = graph.ToMetisGraph(edgeWeight: e =&gt; e.Tag).PartitionKway(2);
    /// bool together = halves["web"] == halves["cart"]; // true
    /// </code>
    /// </example>
    public static MetisGraph<TVertex> ToMetisGraph<TVertex, TEdge>(
        this IEdgeListGraph<TVertex, TEdge> graph,
        Func<TVertex, long>? vertexWeight = null,
        Func<TEdge, long>? edgeWeight = null)
        where TVertex : notnull
        where TEdge : IEdge<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);

        TVertex[] vertices = [.. graph.Vertices];
        var indices = new Dictionary<TVertex, int>(vertices.Length);
        var builder = new MetisGraphBuilder(vertices.Length);
        for (int i = 0; i < vertices.Length; i++)
        {
            if (!indices.TryAdd(vertices[i], i))
            {
                throw new ArgumentException($"The graph lists vertex {vertices[i]} more than once.", nameof(graph));
            }

            if (vertexWeight is not null)
            {
                long weight = vertexWeight(vertices[i]);
                if (weight < 0)
                {
                    throw new ArgumentException($"Vertex weights must not be negative, but vertex {vertices[i]} has weight {weight}.", nameof(vertexWeight));
                }

                builder.SetVertexWeight(i, weight);
            }
        }

        // The builder rejects an edge that is added again with another weight, so add up the weights of all
        // edges between the same two vertices first. The key has the smaller index in its upper half, and
        // sorting by it puts those edges next to each other.
        var keys = new List<long>();
        var weights = new List<long>();
        foreach (TEdge edge in graph.Edges)
        {
            if (!indices.TryGetValue(edge.Source, out int u) || !indices.TryGetValue(edge.Target, out int v))
            {
                throw new ArgumentException($"An end of edge {edge} is not a vertex of the graph.", nameof(graph));
            }

            if (u == v)
            {
                continue;
            }

            long weight = edgeWeight is null ? 1 : edgeWeight(edge);
            if (weight < 1)
            {
                throw new ArgumentException($"Edge weights must be at least 1, but edge {edge} has weight {weight}.", nameof(edgeWeight));
            }

            keys.Add(((long)Math.Min(u, v) << 32) | (long)Math.Max(u, v));
            weights.Add(weight);
        }

        CollectionsMarshal.AsSpan(keys).Sort(CollectionsMarshal.AsSpan(weights));
        for (int e = 0; e < keys.Count;)
        {
            long key = keys[e];
            long total = weights[e];
            int u = (int)(key >> 32), v = (int)(key & int.MaxValue);
            for (e++; e < keys.Count && keys[e] == key; e++)
            {
                if (weights[e] > long.MaxValue - total)
                {
                    throw new InvalidOperationException($"The weights of the edges between {vertices[u]} and {vertices[v]} add up to more than {long.MaxValue}.");
                }

                total += weights[e];
            }

            builder.AddEdge(u, v, total);
        }

        return new MetisGraph<TVertex>(builder.Build(), vertices, indices);
    }
}
