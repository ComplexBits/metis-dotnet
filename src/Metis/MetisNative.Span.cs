using System;
using System.Buffers;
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
    /// <exception cref="InvalidOperationException">The loaded native library is not METIS 5.2 with a 32-bit <c>idx_t</c>.</exception>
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
    /// <exception cref="InvalidOperationException">The loaded native library is not METIS 5.2 with a 32-bit <c>idx_t</c>.</exception>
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
    /// <exception cref="ArgumentException">
    /// A buffer is too short, the CSR structure is invalid, the graph has a self-loop or an edge stored in
    /// one direction only, or a weight is negative or the weights do not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is not METIS 5.2 with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus NodeND(
        Span<int> xadj, Span<int> adjncy, Span<int> perm, Span<int> iperm,
        ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> options = default)
    {
        int nvtxs = ValidateGraph(xadj, adjncy, options);
        RequireLength<int>(perm, nvtxs, nameof(perm));
        RequireLength<int>(iperm, nvtxs, nameof(iperm));
        RequireOptionalLength(vwgt, nvtxs, nameof(vwgt));
        ValidateWeights(vwgt, nvtxs, 1, minimum: 0, nameof(vwgt));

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

    /// <summary>
    /// Fills an options array with the METIS defaults, which are all -1 (<c>METIS_SetDefaultOptions</c>).
    /// </summary>
    /// <param name="options">Options array to fill, at least <see cref="NOptions"/> elements.</param>
    /// <returns>The METIS status code.</returns>
    /// <exception cref="ArgumentException"><paramref name="options"/> is shorter than <see cref="NOptions"/>.</exception>
    /// <exception cref="InvalidOperationException">The loaded native library is not METIS 5.2 with a 32-bit <c>idx_t</c>.</exception>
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

    private static MetisStatus PartGraph(
        bool kway, Span<int> xadj, Span<int> adjncy, int nparts, Span<int> part, out int objval,
        int ncon, ReadOnlySpan<int> vwgt, ReadOnlySpan<int> vsize, ReadOnlySpan<int> adjwgt,
        ReadOnlySpan<float> tpwgts, ReadOnlySpan<float> ubvec, ReadOnlySpan<int> options)
    {
        int nvtxs = ValidateGraph(xadj, adjncy, options);
        int nedges = xadj[nvtxs] - xadj[0];
        ArgumentOutOfRangeException.ThrowIfLessThan(nparts, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(ncon, 1);
        if ((long)nvtxs * ncon > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(ncon), ncon, "nvtxs * ncon must fit in a 32-bit idx_t.");
        }

        if ((long)nparts * ncon > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(nparts), nparts, "nparts * ncon must fit in a 32-bit idx_t.");
        }

        RequireLength<int>(part, nvtxs, nameof(part));
        RequireOptionalLength(vwgt, (long)nvtxs * ncon, nameof(vwgt));
        RequireOptionalLength(vsize, nvtxs, nameof(vsize));
        RequireOptionalLength(adjwgt, nedges, nameof(adjwgt));
        RequireOptionalLength(tpwgts, (long)nparts * ncon, nameof(tpwgts));
        RequireOptionalLength(ubvec, ncon, nameof(ubvec));
        ValidateWeights(vwgt, nvtxs, ncon, minimum: 0, nameof(vwgt));
        ValidateWeights(vsize, nvtxs, 1, minimum: 0, nameof(vsize));
        ValidateWeights(adjwgt, nedges, 1, minimum: 1, nameof(adjwgt));
        if (!options.IsEmpty && options[(int)MetisOption.ObjType] == (int)MetisObjective.Vol)
        {
            ValidateVolumeWeights(xadj, adjncy, vsize, nvtxs, NumberingBase(options));
        }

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

    private static int NumberingBase(ReadOnlySpan<int> options)
        => !options.IsEmpty && options[(int)MetisOption.Numbering] == 1 ? 1 : 0;

    /// <summary>
    /// Checks the options length and the CSR structure, using the numbering base that the options
    /// select. METIS checks none of this itself: an out-of-range neighbour makes it read outside the
    /// buffers, and a self-loop or an edge stored in one direction only can make it corrupt memory or
    /// never return. Returns the number of vertices.
    /// </summary>
    private static int ValidateGraph(ReadOnlySpan<int> xadj, ReadOnlySpan<int> adjncy, ReadOnlySpan<int> options)
    {
        if (xadj.IsEmpty)
        {
            throw new ArgumentException("xadj must have nvtxs + 1 elements, so at least one.", nameof(xadj));
        }

        RequireOptionalLength(options, NOptions, nameof(options));
        int numbering = NumberingBase(options);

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
            throw new ArgumentException($"adjncy must have at least xadj[nvtxs] - xadj[0] = {nedges} elements, but has {adjncy.Length}.", nameof(adjncy));
        }

        int lastVertex = nvtxs - 1 + numbering;
        for (int u = 0; u < nvtxs; u++)
        {
            for (int j = xadj[u] - numbering; j < xadj[u + 1] - numbering; j++)
            {
                int v = adjncy[j];
                if (v < numbering || v > lastVertex)
                {
                    throw new ArgumentException($"adjncy[{j}] = {v} is not a vertex in [{numbering}, {lastVertex}].", nameof(adjncy));
                }

                if (v - numbering == u)
                {
                    throw new ArgumentException($"adjncy[{j}] = {v} is a self-loop on vertex {v}. METIS needs a graph without self-loops, so leave the diagonal out of a matrix pattern.", nameof(adjncy));
                }
            }
        }

        RequireUndirected(xadj, adjncy, nvtxs, nedges, numbering);
        return nvtxs;
    }

    /// <summary>
    /// Checks that every vertex lists each neighbour exactly as often as that neighbour lists it,
    /// in O(nvtxs + nedges) time with pooled buffers.
    /// </summary>
    private static void RequireUndirected(ReadOnlySpan<int> xadj, ReadOnlySpan<int> adjncy, int nvtxs, int nedges, int numbering)
    {
        int[] start = ArrayPool<int>.Shared.Rent(nvtxs + 1);
        int[] work = ArrayPool<int>.Shared.Rent(nvtxs);
        int[] reverse = ArrayPool<int>.Shared.Rent(nedges);
        try
        {
            // Counting sort by target: reverse[start[v]..start[v + 1]) holds every u that lists v.
            Array.Clear(start, 0, nvtxs + 1);
            for (int j = 0; j < nedges; j++)
            {
                start[adjncy[j] - numbering + 1]++;
            }

            for (int v = 0; v < nvtxs; v++)
            {
                start[v + 1] += start[v];
            }

            Array.Copy(start, work, nvtxs);
            for (int u = 0; u < nvtxs; u++)
            {
                for (int j = xadj[u] - numbering; j < xadj[u + 1] - numbering; j++)
                {
                    reverse[work[adjncy[j] - numbering]++] = u;
                }
            }

            // Count v's neighbours up, then the vertices that list v down; every count must end at 0,
            // which also leaves work all zero for the next vertex.
            Array.Clear(work, 0, nvtxs);
            for (int v = 0; v < nvtxs; v++)
            {
                int first = xadj[v] - numbering;
                int last = xadj[v + 1] - numbering;
                for (int j = first; j < last; j++)
                {
                    work[adjncy[j] - numbering]++;
                }

                for (int k = start[v]; k < start[v + 1]; k++)
                {
                    int u = reverse[k];
                    if (--work[u] < 0)
                    {
                        throw OneWayEdge(u, v, numbering);
                    }
                }

                for (int j = first; j < last; j++)
                {
                    int w = adjncy[j] - numbering;
                    if (work[w] != 0)
                    {
                        throw OneWayEdge(v, w, numbering);
                    }
                }
            }
        }
        finally
        {
            ArrayPool<int>.Shared.Return(reverse);
            ArrayPool<int>.Shared.Return(work);
            ArrayPool<int>.Shared.Return(start);
        }
    }

    private static ArgumentException OneWayEdge(int from, int to, int numbering)
        => new($"The graph must be undirected, but vertex {from + numbering} lists {to + numbering} as a neighbour more often than {to + numbering} lists {from + numbering}. Store both directions of every edge, not one triangle of a matrix pattern.", "adjncy");

    /// <summary>
    /// Checks that weights are not below the minimum and that each constraint's total fits in a 32-bit
    /// <c>idx_t</c>; METIS sums them in <c>idx_t</c> and overflows its own buffers otherwise. Edge
    /// weights must be at least 1: with a weight of 0, METIS reads out of bounds while coarsening.
    /// </summary>
    private static void ValidateWeights(ReadOnlySpan<int> weights, int rows, int ncon, int minimum, string paramName)
    {
        if (weights.IsEmpty || rows == 0)
        {
            return;
        }

        Span<long> totals = ncon <= 16 ? stackalloc long[ncon] : new long[ncon];
        totals.Clear();
        int k = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int c = 0; c < ncon; c++, k++)
            {
                int w = weights[k];
                if (w < minimum)
                {
                    throw new ArgumentException($"{paramName}[{k}] = {w} is too small. METIS needs {paramName} values of {minimum} or more.", paramName);
                }

                totals[c] += w;
            }
        }

        for (int c = 0; c < ncon; c++)
        {
            if (totals[c] > int.MaxValue)
            {
                string which = ncon > 1 ? $" for constraint {c}" : string.Empty;
                throw new ArgumentException($"The {paramName} total{which} is {totals[c]}, which does not fit in a 32-bit idx_t.", paramName);
            }
        }
    }

    /// <summary>
    /// With the Vol objective METIS replaces the edge weights by <c>1 + vsize[u] + vsize[v]</c>
    /// and sums them in <c>idx_t</c>, so that total has to fit too.
    /// </summary>
    private static void ValidateVolumeWeights(ReadOnlySpan<int> xadj, ReadOnlySpan<int> adjncy, ReadOnlySpan<int> vsize, int nvtxs, int numbering)
    {
        long total = 0;
        for (int u = 0; u < nvtxs; u++)
        {
            long sizeU = vsize.IsEmpty ? 1 : vsize[u];
            for (int j = xadj[u] - numbering; j < xadj[u + 1] - numbering; j++)
            {
                total += 1 + sizeU + (vsize.IsEmpty ? 1 : vsize[adjncy[j] - numbering]);
                if (total > int.MaxValue)
                {
                    throw new ArgumentException("With the Vol objective METIS weighs each edge as 1 + vsize[u] + vsize[v], and the total of those weights does not fit in a 32-bit idx_t.", "vsize");
                }
            }
        }
    }

    private static volatile bool s_libraryChecked;

    /// <summary>
    /// Makes sure, once per process, that the library "metis" resolves to is METIS 5.2 built with a
    /// 32-bit <c>idx_t</c>. Another METIS on the search path, such as a distribution's 5.1.0, uses
    /// different option slots or array widths and would corrupt memory.
    /// </summary>
    private static void EnsureCompatibleLibrary()
    {
        if (s_libraryChecked)
        {
            return;
        }

        IntPtr handle = NativeLibrary.Load(LibraryName, typeof(MetisNative).Assembly, null);

        // METIS_CacheFriendlyReordering first appeared in METIS 5.2.
        if (!NativeLibrary.TryGetExport(handle, "METIS_CacheFriendlyReordering", out _))
        {
            throw new InvalidOperationException(
                "The native METIS library that was loaded is older than METIS 5.2. These bindings need METIS 5.2.1 built with " +
                "32-bit idx_t and real_t, like the one this package ships; another METIS on the library search path was probably found first.");
        }

        // SetDefaultOptions writes NOptions idx_t values. With a 64-bit idx_t they cover twice as many ints.
        int* probe = stackalloc int[2 * NOptions];
        new Span<int>(probe, 2 * NOptions).Clear();
        SetDefaultOptions(probe);
        for (int i = NOptions; i < 2 * NOptions; i++)
        {
            if (probe[i] != 0)
            {
                throw new InvalidOperationException(
                    "The native METIS library that was loaded uses a 64-bit idx_t. These bindings need METIS 5.2.1 built with " +
                    "32-bit idx_t and real_t, like the one this package ships.");
            }
        }

        s_libraryChecked = true;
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
