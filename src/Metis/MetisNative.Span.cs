using System;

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
    /// <param name="adjwgt">Edge weights, <c>xadj[nvtxs]</c> elements, or empty for unit weights.</param>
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
    /// <exception cref="ArgumentException">A buffer is too short or the CSR structure is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nparts"/> or <paramref name="ncon"/> is less than 1.</exception>
    public static MetisStatus PartGraphKway(
        Span<int> xadj, Span<int> adjncy, int nparts, Span<int> part, out int objval,
        int ncon = 1, ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> vsize = default,
        ReadOnlySpan<int> adjwgt = default, ReadOnlySpan<float> tpwgts = default,
        ReadOnlySpan<float> ubvec = default, ReadOnlySpan<int> options = default)
        => PartGraph(kway: true, xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options);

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
    /// <param name="adjwgt">Edge weights, <c>xadj[nvtxs]</c> elements, or empty for unit weights.</param>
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
    /// <exception cref="ArgumentException">A buffer is too short or the CSR structure is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nparts"/> or <paramref name="ncon"/> is less than 1.</exception>
    public static MetisStatus PartGraphRecursive(
        Span<int> xadj, Span<int> adjncy, int nparts, Span<int> part, out int objval,
        int ncon = 1, ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> vsize = default,
        ReadOnlySpan<int> adjwgt = default, ReadOnlySpan<float> tpwgts = default,
        ReadOnlySpan<float> ubvec = default, ReadOnlySpan<int> options = default)
        => PartGraph(kway: false, xadj, adjncy, nparts, part, out objval, ncon, vwgt, vsize, adjwgt, tpwgts, ubvec, options);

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
    /// <exception cref="ArgumentException">A buffer is too short or the CSR structure is invalid.</exception>
    public static MetisStatus NodeND(
        Span<int> xadj, Span<int> adjncy, Span<int> perm, Span<int> iperm,
        ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> options = default)
    {
        int nvtxs = ValidateGraph(xadj, adjncy, options);
        RequireLength<int>(perm, nvtxs, nameof(perm));
        RequireLength<int>(iperm, nvtxs, nameof(iperm));
        RequireOptionalLength(vwgt, nvtxs, nameof(vwgt));

        if (nvtxs == 0)
        {
            // METIS divides by zero on an empty graph, which kills the process; there is nothing to order.
            return MetisStatus.Ok;
        }

        fixed (int* pXadj = xadj, pAdjncy = adjncy, pVwgt = vwgt, pOptions = options, pPerm = perm, pIperm = iperm)
        {
            return NodeND(&nvtxs, pXadj, pAdjncy, pVwgt, pOptions, pPerm, pIperm);
        }
    }

    /// <summary>
    /// Fills an options array with the METIS defaults, which are all -1 (<c>METIS_SetDefaultOptions</c>).
    /// </summary>
    /// <param name="options">Options array to fill, at least <see cref="NOptions"/> elements.</param>
    /// <returns>The METIS status code.</returns>
    /// <exception cref="ArgumentException"><paramref name="options"/> is shorter than <see cref="NOptions"/>.</exception>
    public static MetisStatus SetDefaultOptions(Span<int> options)
    {
        RequireLength<int>(options, NOptions, nameof(options));

        fixed (int* pOptions = options)
        {
            return SetDefaultOptions(pOptions);
        }
    }

    private static MetisStatus PartGraph(
        bool kway, Span<int> xadj, Span<int> adjncy, int nparts, Span<int> part, out int objval,
        int ncon, ReadOnlySpan<int> vwgt, ReadOnlySpan<int> vsize, ReadOnlySpan<int> adjwgt,
        ReadOnlySpan<float> tpwgts, ReadOnlySpan<float> ubvec, ReadOnlySpan<int> options)
    {
        int nvtxs = ValidateGraph(xadj, adjncy, options);
        int nedges = xadj[nvtxs] - xadj[0];
        ArgumentOutOfRangeException.ThrowIfLessThan(nparts, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(ncon, 1);
        RequireLength<int>(part, nvtxs, nameof(part));
        RequireOptionalLength(vwgt, (long)nvtxs * ncon, nameof(vwgt));
        RequireOptionalLength(vsize, nvtxs, nameof(vsize));
        RequireOptionalLength(adjwgt, nedges, nameof(adjwgt));
        RequireOptionalLength(tpwgts, (long)nparts * ncon, nameof(tpwgts));
        RequireOptionalLength(ubvec, ncon, nameof(ubvec));

        if (nvtxs == 0)
        {
            // Nothing to partition; METIS would print warnings or fail on an empty graph.
            objval = 0;
            return MetisStatus.Ok;
        }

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
    /// Checks the options length and the CSR structure so that METIS stays inside the buffers,
    /// using the numbering base that the options select. Returns the number of vertices.
    /// </summary>
    private static int ValidateGraph(ReadOnlySpan<int> xadj, ReadOnlySpan<int> adjncy, ReadOnlySpan<int> options)
    {
        if (xadj.IsEmpty)
        {
            throw new ArgumentException("xadj must have nvtxs + 1 elements, so at least one.", nameof(xadj));
        }

        RequireOptionalLength(options, NOptions, nameof(options));
        int numbering = !options.IsEmpty && options[(int)MetisOption.Numbering] == 1 ? 1 : 0;

        int nvtxs = xadj.Length - 1;
        if (xadj[0] != numbering)
        {
            throw new ArgumentException($"xadj[0] must be {numbering} for {numbering}-based numbering, but is {xadj[0]}.", nameof(xadj));
        }

        for (int i = 0; i < nvtxs; i++)
        {
            if (xadj[i + 1] < xadj[i])
            {
                throw new ArgumentException($"xadj must be non-decreasing, but xadj[{i + 1}] = {xadj[i + 1]} is less than xadj[{i}] = {xadj[i]}.", nameof(xadj));
            }
        }

        int nedges = xadj[nvtxs] - numbering;
        if (adjncy.Length < nedges)
        {
            throw new ArgumentException($"adjncy must have at least xadj[nvtxs] = {nedges} elements, but has {adjncy.Length}.", nameof(adjncy));
        }

        for (int j = 0; j < nedges; j++)
        {
            if ((uint)(adjncy[j] - numbering) >= (uint)nvtxs)
            {
                throw new ArgumentException($"adjncy[{j}] = {adjncy[j]} is not a vertex in [{numbering}, {nvtxs - 1 + numbering}].", nameof(adjncy));
            }
        }

        return nvtxs;
    }

    private static void RequireLength<T>(ReadOnlySpan<T> span, long length, string paramName)
    {
        if (span.Length < length)
        {
            throw new ArgumentException($"{paramName} must have at least {length} elements, but has {span.Length}.", paramName);
        }
    }

    private static void RequireOptionalLength<T>(ReadOnlySpan<T> span, long length, string paramName)
    {
        if (!span.IsEmpty)
        {
            RequireLength(span, length, paramName);
        }
    }
}
