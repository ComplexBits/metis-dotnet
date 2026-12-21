namespace Metis.Tests;

/// <summary>Calls the span overloads of <see cref="MetisNative"/> and checks the results by rule.</summary>
internal static class MetisRunner
{
    public static int[] DefaultOptions()
    {
        var options = new int[MetisNative.NOptions];
        Assert.Equal(MetisStatus.Ok, MetisNative.SetDefaultOptions(options));
        return options;
    }

    /// <summary>
    /// Runs a METIS function and, if it succeeds, checks the result: a partition must have parts in
    /// range, the reported cut or volume must match a recount, and parts must be connected with
    /// <see cref="MetisOption.Contig"/>; an ordering must be a permutation and its inverse.
    /// </summary>
    public static MetisStatus RunAndCheck(MetisFunction function, MetisGraph graph, int nparts, int[] options, int[]? vsize = null)
    {
        int n = graph.VertexCount;
        int[] xadj = graph.Xadj.ToArray();
        int[] adjncy = graph.Adjacency.ToArray();
        if (function == MetisFunction.NodeND)
        {
            var perm = new int[n];
            var iperm = new int[n];
            var ordered = MetisNative.NodeND(xadj, adjncy, perm, iperm, graph.VertexWeights, options);
            if (ordered == MetisStatus.Ok)
            {
                CheckOrdering(perm, iperm);
            }

            return ordered;
        }

        var part = new int[n];
        var status = function == MetisFunction.Kway
            ? MetisNative.PartGraphKway(xadj, adjncy, nparts, part, out int objval, graph.ConstraintCount, graph.VertexWeights, vsize, graph.EdgeWeights, options: options)
            : MetisNative.PartGraphRecursive(xadj, adjncy, nparts, part, out objval, graph.ConstraintCount, graph.VertexWeights, vsize, graph.EdgeWeights, options: options);
        if (status != MetisStatus.Ok)
        {
            return status;
        }

        Assert.All(part, p => Assert.InRange(p, 0, nparts - 1));
        long expected = options[(int)MetisOption.ObjType] == (int)MetisObjective.Vol
            ? TestGraphs.CommunicationVolume(graph, part, vsize)
            : graph.ComputeEdgeCut(part);
        Assert.Equal(expected, objval);
        if (options[(int)MetisOption.Contig] == 1)
        {
            for (int p = 0; p < nparts; p++)
            {
                Assert.True(TestGraphs.IsConnected(graph, [.. Enumerable.Range(0, n).Where(v => part[v] == p)]), $"Part {p} is not contiguous.");
            }
        }

        return status;
    }

    private static void CheckOrdering(int[] perm, int[] iperm)
    {
        Assert.Equal(TestGraphs.Identity(perm.Length), perm.Order());
        for (int i = 0; i < perm.Length; i++)
        {
            Assert.Equal(i, iperm[perm[i]]);
        }
    }
}
