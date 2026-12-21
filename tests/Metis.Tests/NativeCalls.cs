using System.Numerics;

namespace Metis.Tests;

/// <summary>Which of the two native libraries a test runs against.</summary>
public enum IndexWidth
{
    /// <summary><c>metis</c>, through the <see cref="int"/> overloads.</summary>
    Int32,

    /// <summary><c>metis64</c>, through the <see cref="long"/> overloads.</summary>
    Int64,
}

/// <summary>
/// The span overloads of <see cref="MetisNative"/> for one integer type, so that the same test can
/// run against both native libraries.
/// </summary>
internal abstract class NativeCalls<T>
    where T : unmanaged, IBinaryInteger<T>
{
    public abstract MetisStatus PartGraph(
        bool kway, T[] xadj, T[] adjncy, int nparts, T[] part, out T objval, int ncon = 1, T[]? vwgt = null,
        T[]? vsize = null, T[]? adjwgt = null, float[]? tpwgts = null, float[]? ubvec = null, T[]? options = null);

    public abstract MetisStatus NodeND(T[] xadj, T[] adjncy, T[] perm, T[] iperm, T[]? vwgt = null, T[]? options = null);

    public abstract MetisStatus SetDefaultOptions(T[] options);

    public T[] DefaultOptions()
    {
        var options = new T[MetisNative.NOptions];
        Assert.Equal(MetisStatus.Ok, SetDefaultOptions(options));
        return options;
    }

    public static T[] Convert<TValue>(ReadOnlySpan<TValue> values)
        where TValue : unmanaged, IBinaryInteger<TValue>
    {
        var result = new T[values.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = T.CreateChecked(values[i]);
        }

        return result;
    }
}

internal sealed class Int32Calls : NativeCalls<int>
{
    public static readonly NativeCalls<int> Instance = new Int32Calls();

    public override MetisStatus PartGraph(
        bool kway, int[] xadj, int[] adjncy, int nparts, int[] part, out int objval, int ncon, int[]? vwgt,
        int[]? vsize, int[]? adjwgt, float[]? tpwgts, float[]? ubvec, int[]? options) => kway
        ? MetisNative.PartGraphKway(xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options)
        : MetisNative.PartGraphRecursive(xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options);

    public override MetisStatus NodeND(int[] xadj, int[] adjncy, int[] perm, int[] iperm, int[]? vwgt, int[]? options)
        => MetisNative.NodeND(xadj, adjncy, perm, iperm, vwgt, options);

    public override MetisStatus SetDefaultOptions(int[] options) => MetisNative.SetDefaultOptions(options);
}

internal sealed class Int64Calls : NativeCalls<long>
{
    public static readonly NativeCalls<long> Instance = new Int64Calls();

    public override MetisStatus PartGraph(
        bool kway, long[] xadj, long[] adjncy, int nparts, long[] part, out long objval, int ncon, long[]? vwgt,
        long[]? vsize, long[]? adjwgt, float[]? tpwgts, float[]? ubvec, long[]? options) => kway
        ? MetisNative.PartGraphKway(xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options)
        : MetisNative.PartGraphRecursive(xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options);

    public override MetisStatus NodeND(long[] xadj, long[] adjncy, long[] perm, long[] iperm, long[]? vwgt, long[]? options)
        => MetisNative.NodeND(xadj, adjncy, perm, iperm, vwgt, options);

    public override MetisStatus SetDefaultOptions(long[] options) => MetisNative.SetDefaultOptions(options);
}
