using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Metis;

// The same functions as in MetisNative.cs and MetisNative.Span.cs, for the 64-bit library.
public static unsafe partial class MetisNative
{
    /// <summary>
    /// The name the 64-bit native library is loaded by: <c>metis64.dll</c> on Windows,
    /// <c>libmetis64.so</c> on Linux and <c>libmetis64.dylib</c> on macOS.
    /// </summary>
    public const string LibraryName64 = "metis64";

    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel k-way partitioning
    /// (<c>METIS_PartGraphKway</c>), with 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="PartGraphKway(int*, int*, int*, int*, int*, int*, int*, int*, float*, float*, int*, int*, int*)" path="/param|/returns"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_PartGraphKway")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartGraphKway(
        long* nvtxs, long* ncon, long* xadj, long* adjncy, long* vwgt, long* vsize, long* adjwgt,
        long* nparts, float* tpwgts, float* ubvec, long* options, long* objval, long* part);

    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel recursive bisection
    /// (<c>METIS_PartGraphRecursive</c>), with 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="PartGraphRecursive(int*, int*, int*, int*, int*, int*, int*, int*, float*, float*, int*, int*, int*)" path="/param|/returns"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_PartGraphRecursive")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartGraphRecursive(
        long* nvtxs, long* ncon, long* xadj, long* adjncy, long* vwgt, long* vsize, long* adjwgt,
        long* nparts, float* tpwgts, float* ubvec, long* options, long* objval, long* part);

    /// <summary>
    /// Computes a fill-reducing ordering of a sparse matrix's graph with multilevel nested dissection
    /// (<c>METIS_NodeND</c>), with 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="NodeND(int*, int*, int*, int*, int*, int*, int*)" path="/param|/returns"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_NodeND")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus NodeND(
        long* nvtxs, long* xadj, long* adjncy, long* vwgt, long* options, long* perm, long* iperm);

    /// <summary>
    /// Fills an options array with the METIS defaults, which are all -1 (<c>METIS_SetDefaultOptions</c>),
    /// for the functions that take 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="SetDefaultOptions(int*)" path="/param|/returns"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_SetDefaultOptions")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus SetDefaultOptions(long* options);

    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel k-way partitioning
    /// (<c>METIS_PartGraphKway</c>), with 64-bit integers, after checking every buffer.
    /// </summary>
    /// <inheritdoc cref="PartGraphKway(Span{int}, Span{int}, int, Span{int}, out int, int, ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{float}, ReadOnlySpan{float}, ReadOnlySpan{int})" path="/param|/returns"/>
    /// <remarks>
    /// This works like the <see cref="int"/> overload, but the weights may add up to <see cref="long.MaxValue"/>.
    /// A span holds at most <see cref="int.MaxValue"/> elements, so graphs with more adjacency entries
    /// need the pointer overload.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, the CSR structure is invalid, the graph has a self-loop or an edge stored in
    /// one direction only, a vertex weight or size is negative, an edge weight is less than 1, or the
    /// weights do not fit in a 64-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nparts"/> or <paramref name="ncon"/> is less than 1, or <c>nparts * ncon</c> or
    /// <c>nvtxs * ncon</c> is over <see cref="int.MaxValue"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus PartGraphKway(
        Span<long> xadj, Span<long> adjncy, int nparts, Span<long> part, out long objval,
        int ncon = 1, ReadOnlySpan<long> vwgt = default, ReadOnlySpan<long> vsize = default,
        ReadOnlySpan<long> adjwgt = default, ReadOnlySpan<float> tpwgts = default,
        ReadOnlySpan<float> ubvec = default, ReadOnlySpan<long> options = default)
        => PartGraph(kway: true, xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options, graphIsValid: false);

    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel recursive bisection
    /// (<c>METIS_PartGraphRecursive</c>), with 64-bit integers, after checking every buffer.
    /// </summary>
    /// <inheritdoc cref="PartGraphRecursive(Span{int}, Span{int}, int, Span{int}, out int, int, ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{float}, ReadOnlySpan{float}, ReadOnlySpan{int})" path="/param|/returns"/>
    /// <remarks>
    /// This works like the <see cref="int"/> overload, but the weights may add up to <see cref="long.MaxValue"/>.
    /// A span holds at most <see cref="int.MaxValue"/> elements, so graphs with more adjacency entries
    /// need the pointer overload.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, the CSR structure is invalid, the graph has a self-loop or an edge stored in
    /// one direction only, a vertex weight or size is negative, an edge weight is less than 1, or the
    /// weights do not fit in a 64-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nparts"/> or <paramref name="ncon"/> is less than 1, or <c>nparts * ncon</c> or
    /// <c>nvtxs * ncon</c> is over <see cref="int.MaxValue"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus PartGraphRecursive(
        Span<long> xadj, Span<long> adjncy, int nparts, Span<long> part, out long objval,
        int ncon = 1, ReadOnlySpan<long> vwgt = default, ReadOnlySpan<long> vsize = default,
        ReadOnlySpan<long> adjwgt = default, ReadOnlySpan<float> tpwgts = default,
        ReadOnlySpan<float> ubvec = default, ReadOnlySpan<long> options = default)
        => PartGraph(kway: false, xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options, graphIsValid: false);

    /// <summary>
    /// Computes a fill-reducing ordering with multilevel nested dissection (<c>METIS_NodeND</c>), with
    /// 64-bit integers, after checking every buffer.
    /// </summary>
    /// <inheritdoc cref="NodeND(Span{int}, Span{int}, Span{int}, Span{int}, ReadOnlySpan{int}, ReadOnlySpan{int})" path="/param|/returns"/>
    /// <remarks>
    /// This works like the <see cref="int"/> overload, but the weights may add up to <see cref="long.MaxValue"/>.
    /// A span holds at most <see cref="int.MaxValue"/> elements, so graphs with more adjacency entries
    /// need the pointer overload.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, the CSR structure is invalid, the graph has a self-loop or an edge stored in
    /// one direction only, or a weight is negative or the weights do not fit in a 64-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus NodeND(
        Span<long> xadj, Span<long> adjncy, Span<long> perm, Span<long> iperm,
        ReadOnlySpan<long> vwgt = default, ReadOnlySpan<long> options = default)
        => NodeND(xadj, adjncy, perm, iperm, vwgt, options, graphIsValid: false);

    /// <summary>
    /// Fills an options array with the METIS defaults, which are all -1 (<c>METIS_SetDefaultOptions</c>),
    /// for the functions that take 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="SetDefaultOptions(Span{int})" path="/param|/returns"/>
    /// <exception cref="ArgumentException"><paramref name="options"/> is shorter than <see cref="NOptions"/>.</exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus SetDefaultOptions(Span<long> options)
    {
        RequireLength<long>(options, NOptions, nameof(options));
        EnsureCompatibleLibrary64();

        fixed (long* pOptions = options)
        {
            return SetDefaultOptions(pOptions);
        }
    }

    /// <summary>
    /// Checks the arguments and partitions a graph. <paramref name="graphIsValid"/> skips the checks that
    /// read <paramref name="xadj"/>, <paramref name="adjncy"/> and the weights, for a caller that has made them.
    /// </summary>
    internal static MetisStatus PartGraph(
        bool kway, Span<long> xadj, Span<long> adjncy, int nparts, Span<long> part, out long objval,
        int ncon, ReadOnlySpan<long> vwgt, ReadOnlySpan<long> vsize, ReadOnlySpan<long> adjwgt,
        ReadOnlySpan<float> tpwgts, ReadOnlySpan<float> ubvec, ReadOnlySpan<long> options, bool graphIsValid)
    {
        long nvtxs = ValidatePartitioning<long>(xadj, adjncy, nparts, part, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options, graphIsValid);
        if (nvtxs == 0)
        {
            // Nothing to partition; METIS would print warnings or fail on an empty graph.
            objval = 0;
            return MetisStatus.Ok;
        }

        EnsureCompatibleLibrary64();
        long constraints = ncon, parts = nparts, result = 0;
        fixed (long* pXadj = xadj, pAdjncy = adjncy, pVwgt = vwgt, pVsize = vsize, pAdjwgt = adjwgt, pOptions = options, pPart = part)
        fixed (float* pTpwgts = tpwgts, pUbvec = ubvec)
        {
            MetisStatus status = kway
                ? PartGraphKway(&nvtxs, &constraints, pXadj, pAdjncy, pVwgt, pVsize, pAdjwgt, &parts, pTpwgts, pUbvec, pOptions, &result, pPart)
                : PartGraphRecursive(&nvtxs, &constraints, pXadj, pAdjncy, pVwgt, pVsize, pAdjwgt, &parts, pTpwgts, pUbvec, pOptions, &result, pPart);
            objval = result;
            return status;
        }
    }

    /// <summary>
    /// Checks the arguments and orders a graph. <paramref name="graphIsValid"/> skips the checks that read
    /// <paramref name="xadj"/>, <paramref name="adjncy"/> and the weights, for a caller that has made them.
    /// </summary>
    internal static MetisStatus NodeND(
        Span<long> xadj, Span<long> adjncy, Span<long> perm, Span<long> iperm,
        ReadOnlySpan<long> vwgt, ReadOnlySpan<long> options, bool graphIsValid)
    {
        long nvtxs = ValidateOrdering<long>(xadj, adjncy, perm, iperm, vwgt, options, graphIsValid);
        if (nvtxs == 0)
        {
            // METIS divides by zero on an empty graph, which kills the process; there is nothing to order.
            return MetisStatus.Ok;
        }

        EnsureCompatibleLibrary64();
        fixed (long* pXadj = xadj, pAdjncy = adjncy, pVwgt = vwgt, pOptions = options, pPerm = perm, pIperm = iperm)
        {
            return NodeND(&nvtxs, pXadj, pAdjncy, pVwgt, pOptions, pPerm, pIperm);
        }
    }

    private static volatile bool s_library64Checked;

    /// <summary>
    /// Makes sure, once per process, that the library "metis64" resolves to is the METIS version these
    /// bindings are for, built with a 64-bit <c>idx_t</c>.
    /// </summary>
    private static void EnsureCompatibleLibrary64()
    {
        if (!s_library64Checked)
        {
            CheckLibrary(LibraryName64, idxBits: 64);
            s_library64Checked = true;
        }
    }
}
