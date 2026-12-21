namespace Metis.Tests;

/// <summary>
/// Runs METIS with every combination of the on/off and enum options that a function reads, on graphs
/// of different shapes, with and without weights. The numeric options vary along with them.
/// native/test/options.c does the same with random graphs, also under AddressSanitizer.
/// </summary>
public class OptionCombinationTests
{
    private const int GraphKinds = 3;

    [Theory]
    [InlineData(IndexWidth.Int32, 1, false)]
    [InlineData(IndexWidth.Int32, 1, true)]
    [InlineData(IndexWidth.Int32, 2, true)]
    [InlineData(IndexWidth.Int64, 1, false)]
    [InlineData(IndexWidth.Int64, 1, true)]
    [InlineData(IndexWidth.Int64, 2, true)]
    public void KwayHandlesEveryCombination(IndexWidth width, int constraints, bool weighted)
    {
        RunAll(width, MetisFunction.Kway, constraints, weighted,
            (MetisOption.ObjType, [(int)MetisObjective.Cut, (int)MetisObjective.Vol]),
            (MetisOption.CType, [(int)MetisCoarsening.Rm, (int)MetisCoarsening.Shem]),
            (MetisOption.IPType, [(int)MetisInitialPartitioning.Grow, (int)MetisInitialPartitioning.MetisRb]),
            (MetisOption.Contig, [0, 1]),
            (MetisOption.MinConn, [0, 1]),
            (MetisOption.No2Hop, [0, 1]),
            (MetisOption.DropEdges, [0, 1]));
    }

    [Theory]
    [InlineData(IndexWidth.Int32, 1, false)]
    [InlineData(IndexWidth.Int32, 1, true)]
    [InlineData(IndexWidth.Int32, 2, true)]
    [InlineData(IndexWidth.Int64, 1, false)]
    [InlineData(IndexWidth.Int64, 1, true)]
    [InlineData(IndexWidth.Int64, 2, true)]
    public void RecursiveHandlesEveryCombination(IndexWidth width, int constraints, bool weighted)
    {
        RunAll(width, MetisFunction.Recursive, constraints, weighted,
            (MetisOption.CType, [(int)MetisCoarsening.Rm, (int)MetisCoarsening.Shem]),
            (MetisOption.IPType, [(int)MetisInitialPartitioning.Grow, (int)MetisInitialPartitioning.Random]),
            (MetisOption.No2Hop, [0, 1]),
            (MetisOption.DropEdges, [0, 1]));
    }

    [Theory]
    [InlineData(IndexWidth.Int32, false)]
    [InlineData(IndexWidth.Int32, true)]
    [InlineData(IndexWidth.Int64, false)]
    [InlineData(IndexWidth.Int64, true)]
    public void NodeNDHandlesEveryCombination(IndexWidth width, bool weighted)
    {
        RunAll(width, MetisFunction.NodeND, 1, weighted,
            (MetisOption.CType, [(int)MetisCoarsening.Rm, (int)MetisCoarsening.Shem]),
            (MetisOption.IPType, [(int)MetisInitialPartitioning.Edge, (int)MetisInitialPartitioning.Node]),
            (MetisOption.RType, [(int)MetisRefinement.Sep2Sided, (int)MetisRefinement.Sep1Sided]),
            (MetisOption.Compress, [0, 1]),
            (MetisOption.CCOrder, [0, 1]),
            (MetisOption.PFactor, [0, 15]),
            (MetisOption.No2Hop, [0, 1]),
            (MetisOption.DropEdges, [0, 1]));
    }

    private static void RunAll(IndexWidth width, MetisFunction function, int constraints, bool weighted, params (MetisOption Option, int[] Values)[] choices)
    {
        var graphs = Enumerable.Range(0, GraphKinds).Select(kind => Graph(kind, constraints, weighted)).ToArray();
        int combinations = choices.Aggregate(1, (count, choice) => count * choice.Values.Length);

        // METIS splits 3 parts as 2 + 1. From an imbalance of 500 on, the side of 2 may take every vertex,
        // and METIS then reports an error because it cannot split the empty side. Ordering has no such limit.
        int maxUFactor = function == MetisFunction.NodeND ? 3000 : 500;
        for (int number = 0; number < combinations * GraphKinds; number++)
        {
            var options = Int32Calls.Instance.DefaultOptions();
            int rest = number / GraphKinds;
            foreach (var (option, values) in choices)
            {
                options[(int)option] = values[rest % values.Length];
                rest /= values.Length;
            }

            var random = new Random(number);
            options[(int)MetisOption.Seed] = random.Next(1000);
            options[(int)MetisOption.NIter] = random.Next(1, 15);
            options[(int)MetisOption.NCuts] = random.Next(1, 4);
            options[(int)MetisOption.NSeps] = random.Next(1, 4);
            options[(int)MetisOption.UFactor] = random.Next(3) switch { 0 => -1, 1 => random.Next(1, 100), _ => random.Next(100, maxUFactor) };
            int nparts = random.Next(2, 9);

            var graph = graphs[number % GraphKinds];
            int[]? vsize = weighted ? [.. Enumerable.Range(0, graph.VertexCount).Select(v => v % 4)] : null;
            string description = $"{width} {function}, graph {number % GraphKinds}, {nparts} parts, "
                + string.Join(", ", Enum.GetValues<MetisOption>().Where(o => options[(int)o] != -1).Select(o => $"{o}={options[(int)o]}"));
            try
            {
                Assert.Equal(MetisStatus.Ok, MetisRunner.RunAndCheck(width, function, graph, nparts, options, vsize));
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"Failed with {description}", e);
            }
        }
    }

    /// <summary>Connected graphs, because METIS refuses contiguous parts of a disconnected one.</summary>
    private static MetisGraph Graph(int kind, int constraints, bool weighted)
    {
        var shape = kind switch
        {
            0 => TestGraphs.Grid(13, 13),
            1 => TestGraphs.Irregular(150, 250, seed: 1),
            _ => TestGraphs.Star(130),
        };
        if (!weighted)
        {
            return shape;
        }

        var random = new Random(kind);
        var builder = new MetisGraphBuilder(shape.VertexCount, constraints);
        for (int u = 0; u < shape.VertexCount; u++)
        {
            builder.SetVertexWeights(u, [.. Enumerable.Range(0, constraints).Select(_ => random.Next(0, 10))]);
            foreach (int v in shape.GetNeighbors(u))
            {
                if (v > u)
                {
                    builder.AddEdge(u, v, random.Next(1, 20));
                }
            }
        }

        return builder.Build();
    }
}
