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

    public abstract MetisStatus PartMesh(
        bool dual, int nn, T[] eptr, T[] eind, int ncommon, int nparts, T[] epart, T[] npart, out T objval,
        T[]? vwgt = null, T[]? vsize = null, float[]? tpwgts = null, T[]? options = null);

    public abstract MetisStatus MeshToGraph(bool dual, int nn, T[] eptr, T[] eind, int ncommon, out T[] xadj, out T[] adjncy, int numflag = 0);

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

    public override MetisStatus PartMesh(
        bool dual, int nn, int[] eptr, int[] eind, int ncommon, int nparts, int[] epart, int[] npart, out int objval,
        int[]? vwgt, int[]? vsize, float[]? tpwgts, int[]? options) => dual
        ? MetisNative.PartMeshDual(nn, eptr, eind, ncommon, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options)
        : MetisNative.PartMeshNodal(nn, eptr, eind, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options);

    public override MetisStatus MeshToGraph(bool dual, int nn, int[] eptr, int[] eind, int ncommon, out int[] xadj, out int[] adjncy, int numflag) => dual
        ? MetisNative.MeshToDual(nn, eptr, eind, ncommon, out xadj, out adjncy, numflag)
        : MetisNative.MeshToNodal(nn, eptr, eind, out xadj, out adjncy, numflag);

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

    public override MetisStatus PartMesh(
        bool dual, int nn, long[] eptr, long[] eind, int ncommon, int nparts, long[] epart, long[] npart, out long objval,
        long[]? vwgt, long[]? vsize, float[]? tpwgts, long[]? options) => dual
        ? MetisNative.PartMeshDual(nn, eptr, eind, ncommon, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options)
        : MetisNative.PartMeshNodal(nn, eptr, eind, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options);

    public override MetisStatus MeshToGraph(bool dual, int nn, long[] eptr, long[] eind, int ncommon, out long[] xadj, out long[] adjncy, int numflag) => dual
        ? MetisNative.MeshToDual(nn, eptr, eind, ncommon, out xadj, out adjncy, numflag)
        : MetisNative.MeshToNodal(nn, eptr, eind, out xadj, out adjncy, numflag);

    public override MetisStatus SetDefaultOptions(long[] options) => MetisNative.SetDefaultOptions(options);
}
