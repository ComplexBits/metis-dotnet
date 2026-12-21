using System.Numerics;

namespace Metis.Tests;

/// <summary>Calls the span overloads of <see cref="MetisNative"/> and checks the results by rule.</summary>
internal static class MetisRunner
{
    /// <summary>
    /// Runs a METIS function in the native library for <paramref name="width"/> and, if it succeeds,
    /// checks the result: a partition must have parts in range, the reported cut or volume must match a
    /// recount, and parts must be connected with <see cref="MetisOption.Contig"/>; an ordering must be a
    /// permutation and its inverse.
    /// </summary>
    public static MetisStatus RunAndCheck(IndexWidth width, MetisFunction function, MetisGraph graph, int nparts, int[] options, int[]? vsize = null)
        => width == IndexWidth.Int32
            ? RunAndCheck(Int32Calls.Instance, function, graph, nparts, options, vsize)
            : RunAndCheck(Int64Calls.Instance, function, graph, nparts, options, vsize);

    private static MetisStatus RunAndCheck<T>(NativeCalls<T> calls, MetisFunction function, MetisGraph graph, int nparts, int[] options, int[]? vsize)
        where T : unmanaged, IBinaryInteger<T>
    {
        int n = graph.VertexCount;
        T[] xadj = NativeCalls<T>.Convert(graph.Xadj);
        T[] adjncy = NativeCalls<T>.Convert(graph.Adjacency);
        T[] vwgt = NativeCalls<T>.Convert(graph.VertexWeights);
        T[] nativeOptions = NativeCalls<T>.Convert<int>(options);
        if (function == MetisFunction.NodeND)
        {
            var perm = new T[n];
            var iperm = new T[n];
            var ordered = calls.NodeND(xadj, adjncy, perm, iperm, vwgt, nativeOptions);
            if (ordered == MetisStatus.Ok)
            {
                CheckOrdering([.. perm.Select(int.CreateChecked)], [.. iperm.Select(int.CreateChecked)]);
            }

            return ordered;
        }

        var nativePart = new T[n];
        var status = calls.PartGraph(
            function == MetisFunction.Kway, xadj, adjncy, nparts, nativePart, out T objval, graph.ConstraintCount, vwgt,
            NativeCalls<T>.Convert<int>(vsize), NativeCalls<T>.Convert(graph.EdgeWeights), options: nativeOptions);
        if (status != MetisStatus.Ok)
        {
            return status;
        }

        int[] part = [.. nativePart.Select(int.CreateChecked)];
        Assert.All(part, p => Assert.InRange(p, 0, nparts - 1));
        long expected = options[(int)MetisOption.ObjType] == (int)MetisObjective.Vol
            ? TestGraphs.CommunicationVolume(graph, part, vsize)
            : graph.ComputeEdgeCut(part);
        Assert.Equal(expected, long.CreateChecked(objval));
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
