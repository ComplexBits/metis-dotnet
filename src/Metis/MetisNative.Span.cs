using System;
using System.Runtime.InteropServices;

namespace Metis;

public static unsafe partial class MetisNative
{
    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel k-way partitioning
    /// (<c>METIS_PartGraphKway</c>), after checking every buffer.
    /// </summary>
    /// <param name="xadj">CSR row offsets; the number of vertices is <c>xadj.Length - 1</c>.</param>
    /// <param name="adjncy">CSR adjacency lists, at least <c>xadj[nvtxs]</c> elements.</param>
    /// <param name="nparts">Number of parts, at least 1.</param>
    /// <param name="part">Receives the part of each vertex, at least <c>nvtxs</c> elements.</param>
    /// <param name="objval">Receives the edge cut or the communication volume.</param>
    /// <param name="ncon">Number of balancing constraints, at least 1.</param>
    /// <param name="vwgt">Vertex weights, <c>nvtxs * ncon</c> elements, or empty for unit weights.</param>
    /// <param name="vsize">Vertex sizes for communication volume, <c>nvtxs</c> elements, or empty.</param>
    /// <param name="adjwgt">Edge weights of at least 1, <c>xadj[nvtxs]</c> elements, or empty for unit weights.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts * ncon</c> elements, or empty for equal parts.</param>
    /// <param name="ubvec">Allowed load imbalance per constraint, <c>ncon</c> elements, or empty.</param>
    /// <param name="options">Options array of <see cref="NOptions"/> elements, or empty for defaults.</param>
    /// <returns>The METIS status code.</returns>
    /// <remarks>
    /// <paramref name="xadj"/> and <paramref name="adjncy"/> are writable spans because, when
    /// <see cref="MetisOption.Numbering"/> is 1, METIS converts them to 0-based numbering in place
    /// and converts them back before it returns. A graph with no vertices returns
    /// <see cref="MetisStatus.Ok"/> without calling METIS, because METIS cannot handle one.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, the CSR structure is invalid, the graph has a self-loop or an edge stored in
    /// one direction only, a vertex weight or size is negative, an edge weight is less than 1, or the
    /// weights do not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nparts"/> or <paramref name="ncon"/> is less than 1, or <c>nparts * ncon</c> or
    /// <c>nvtxs * ncon</c> does not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    public static MetisStatus PartGraphKway(
        Span<int> xadj, Span<int> adjncy, int nparts, Span<int> part, out int objval,
        int ncon = 1, ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> vsize = default,
        ReadOnlySpan<int> adjwgt = default, ReadOnlySpan<float> tpwgts = default,
        ReadOnlySpan<float> ubvec = default, ReadOnlySpan<int> options = default)
        => PartGraph(kway: true, xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options, graphIsValid: false);

    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel recursive bisection
    /// (<c>METIS_PartGraphRecursive</c>), after checking every buffer.
    /// </summary>
    /// <param name="xadj">CSR row offsets; the number of vertices is <c>xadj.Length - 1</c>.</param>
    /// <param name="adjncy">CSR adjacency lists, at least <c>xadj[nvtxs]</c> elements.</param>
    /// <param name="nparts">Number of parts, at least 1.</param>
    /// <param name="part">Receives the part of each vertex, at least <c>nvtxs</c> elements.</param>
    /// <param name="objval">Receives the edge cut.</param>
    /// <param name="ncon">Number of balancing constraints, at least 1.</param>
    /// <param name="vwgt">Vertex weights, <c>nvtxs * ncon</c> elements, or empty for unit weights.</param>
    /// <param name="vsize">Vertex sizes for communication volume, <c>nvtxs</c> elements, or empty.</param>
    /// <param name="adjwgt">Edge weights of at least 1, <c>xadj[nvtxs]</c> elements, or empty for unit weights.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts * ncon</c> elements, or empty for equal parts.</param>
    /// <param name="ubvec">Allowed load imbalance per constraint, <c>ncon</c> elements, or empty.</param>
    /// <param name="options">Options array of <see cref="NOptions"/> elements, or empty for defaults.</param>
    /// <returns>The METIS status code.</returns>
    /// <remarks>
    /// <paramref name="xadj"/> and <paramref name="adjncy"/> are writable spans because, when
    /// <see cref="MetisOption.Numbering"/> is 1, METIS converts them to 0-based numbering in place
    /// and converts them back before it returns. A graph with no vertices returns
    /// <see cref="MetisStatus.Ok"/> without calling METIS, because METIS cannot handle one.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, the CSR structure is invalid, the graph has a self-loop or an edge stored in
    /// one direction only, a vertex weight or size is negative, an edge weight is less than 1, or the
    /// weights do not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nparts"/> or <paramref name="ncon"/> is less than 1, or <c>nparts * ncon</c> or
    /// <c>nvtxs * ncon</c> does not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    public static MetisStatus PartGraphRecursive(
        Span<int> xadj, Span<int> adjncy, int nparts, Span<int> part, out int objval,
        int ncon = 1, ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> vsize = default,
        ReadOnlySpan<int> adjwgt = default, ReadOnlySpan<float> tpwgts = default,
        ReadOnlySpan<float> ubvec = default, ReadOnlySpan<int> options = default)
        => PartGraph(kway: false, xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options, graphIsValid: false);

    /// <summary>
    /// Computes a fill-reducing ordering with multilevel nested dissection (<c>METIS_NodeND</c>),
    /// after checking every buffer.
    /// </summary>
    /// <param name="xadj">CSR row offsets; the number of vertices is <c>xadj.Length - 1</c>.</param>
    /// <param name="adjncy">CSR adjacency lists, at least <c>xadj[nvtxs]</c> elements.</param>
    /// <param name="perm">Receives the permutation, at least <c>nvtxs</c> elements.</param>
    /// <param name="iperm">Receives the inverse permutation, at least <c>nvtxs</c> elements.</param>
    /// <param name="vwgt">Vertex weights, <c>nvtxs</c> elements, or empty for unit weights.</param>
    /// <param name="options">Options array of <see cref="NOptions"/> elements, or empty for defaults.</param>
    /// <returns>The METIS status code.</returns>
    /// <remarks>
    /// <paramref name="xadj"/> and <paramref name="adjncy"/> are writable spans because, when
    /// <see cref="MetisOption.Numbering"/> is 1, METIS converts them to 0-based numbering in place
    /// and converts them back before it returns. A graph with no vertices returns
    /// <see cref="MetisStatus.Ok"/> without calling METIS, because METIS cannot handle one.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, the CSR structure is invalid, the graph has a self-loop or an edge stored in
    /// one direction only, or a weight is negative or the weights do not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus NodeND(
        Span<int> xadj, Span<int> adjncy, Span<int> perm, Span<int> iperm,
        ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> options = default)
        => NodeND(xadj, adjncy, perm, iperm, vwgt, options, graphIsValid: false);

    /// <summary>
    /// Fills an options array with the METIS defaults, which are all -1 (<c>METIS_SetDefaultOptions</c>).
    /// </summary>
    /// <param name="options">Options array to fill, at least <see cref="NOptions"/> elements.</param>
    /// <returns>The METIS status code.</returns>
    /// <exception cref="ArgumentException"><paramref name="options"/> is shorter than <see cref="NOptions"/>.</exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus SetDefaultOptions(Span<int> options)
    {
        RequireLength<int>(options, NOptions, nameof(options));
        EnsureCompatibleLibrary();

        fixed (int* pOptions = options)
        {
            return SetDefaultOptions(pOptions);
        }
    }

    /// <summary>
    /// Checks the arguments and partitions a graph. <paramref name="graphIsValid"/> skips the checks that
    /// read <paramref name="xadj"/>, <paramref name="adjncy"/> and the weights, for a caller that has made them.
    /// </summary>
    internal static MetisStatus PartGraph(
        bool kway, Span<int> xadj, Span<int> adjncy, int nparts, Span<int> part, out int objval,
        int ncon, ReadOnlySpan<int> vwgt, ReadOnlySpan<int> vsize, ReadOnlySpan<int> adjwgt,
        ReadOnlySpan<float> tpwgts, ReadOnlySpan<float> ubvec, ReadOnlySpan<int> options, bool graphIsValid)
    {
        int nvtxs = ValidatePartitioning<int>(xadj, adjncy, nparts, part, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options, graphIsValid);
        if (nvtxs == 0)
        {
            // Nothing to partition; METIS would print warnings or fail on an empty graph.
            objval = 0;
            return MetisStatus.Ok;
        }

        EnsureCompatibleLibrary();
        int result = 0;
        fixed (int* pXadj = xadj, pAdjncy = adjncy, pVwgt = vwgt, pVsize = vsize, pAdjwgt = adjwgt, pOptions = options, pPart = part)
        fixed (float* pTpwgts = tpwgts, pUbvec = ubvec)
        {
            MetisStatus status = kway
                ? PartGraphKway(&nvtxs, &ncon, pXadj, pAdjncy, pVwgt, pVsize, pAdjwgt, &nparts, pTpwgts, pUbvec, pOptions, &result, pPart)
                : PartGraphRecursive(&nvtxs, &ncon, pXadj, pAdjncy, pVwgt, pVsize, pAdjwgt, &nparts, pTpwgts, pUbvec, pOptions, &result, pPart);
            objval = result;
            return status;
        }
    }

    /// <summary>
    /// Checks the arguments and orders a graph. <paramref name="graphIsValid"/> skips the checks that read
    /// <paramref name="xadj"/>, <paramref name="adjncy"/> and the weights, for a caller that has made them.
    /// </summary>
    internal static MetisStatus NodeND(
        Span<int> xadj, Span<int> adjncy, Span<int> perm, Span<int> iperm,
        ReadOnlySpan<int> vwgt, ReadOnlySpan<int> options, bool graphIsValid)
    {
        int nvtxs = ValidateOrdering<int>(xadj, adjncy, perm, iperm, vwgt, options, graphIsValid);
        if (nvtxs == 0)
        {
            // METIS divides by zero on an empty graph, which kills the process; there is nothing to order.
            return MetisStatus.Ok;
        }

        EnsureCompatibleLibrary();
        fixed (int* pXadj = xadj, pAdjncy = adjncy, pVwgt = vwgt, pOptions = options, pPerm = perm, pIperm = iperm)
        {
            return NodeND(&nvtxs, pXadj, pAdjncy, pVwgt, pOptions, pPerm, pIperm);
        }
    }

    private static volatile bool s_libraryChecked;

    /// <summary>
    /// Makes sure, once per process, that the library "metis" resolves to is the METIS version these
    /// bindings are for, built with a 32-bit <c>idx_t</c>.
    /// </summary>
    private static void EnsureCompatibleLibrary()
    {
        if (!s_libraryChecked)
        {
            CheckLibrary(LibraryName, idxBits: 32);
            s_libraryChecked = true;
        }
    }
}
