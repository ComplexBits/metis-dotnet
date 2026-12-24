using System;
using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Metis;

// The checks that the span overloads make before they call METIS, for both integer widths. MetisGraph sets
// graphIsValid, because its arrays were checked or built correctly when it was created. That skips the
// checks that read whole arrays, which are slow on large graphs, and keeps the ones on sizes.
public static unsafe partial class MetisNative
{
    /// <summary>Checks everything that is passed to a partitioning function. Returns the number of vertices.</summary>
    private static int ValidatePartitioning<T>(
        ReadOnlySpan<T> xadj, ReadOnlySpan<T> adjncy, int nparts, ReadOnlySpan<T> part, int ncon,
        ReadOnlySpan<T> vwgt, ReadOnlySpan<T> vsize, ReadOnlySpan<T> adjwgt,
        ReadOnlySpan<float> tpwgts, ReadOnlySpan<float> ubvec, ReadOnlySpan<T> options, bool graphIsValid)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        int nvtxs = graphIsValid ? xadj.Length - 1 : ValidateGraph(xadj, adjncy, options);
        int nedges = Position(xadj[nvtxs], NumberingBase(options));
        ArgumentOutOfRangeException.ThrowIfLessThan(nparts, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(ncon, 1);
        if ((long)nvtxs * ncon > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(ncon), ncon, $"nvtxs * ncon must be at most {int.MaxValue}.");
        }

        if ((long)nparts * ncon > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(nparts), nparts, $"nparts * ncon must be at most {int.MaxValue}.");
        }

        RequireLength(part, nvtxs, nameof(part));
        RequireOptionalLength(vwgt, (long)nvtxs * ncon, nameof(vwgt));
        RequireOptionalLength(vsize, nvtxs, nameof(vsize));
        RequireOptionalLength(adjwgt, nedges, nameof(adjwgt));
        RequireOptionalLength(tpwgts, (long)nparts * ncon, nameof(tpwgts));
        RequireOptionalLength(ubvec, ncon, nameof(ubvec));
        if (!graphIsValid)
        {
            ValidateWeights(vwgt, nvtxs, ncon, minimum: 0, nameof(vwgt));
            ValidateWeights(vsize, nvtxs, 1, minimum: 0, nameof(vsize));
            ValidateWeights(adjwgt, nedges, 1, minimum: 1, nameof(adjwgt));
        }

        if (!options.IsEmpty && options[(int)MetisOption.ObjType] == T.CreateTruncating((int)MetisObjective.Vol))
        {
            ValidateVolumeWeights(xadj, adjncy, vsize, nvtxs, NumberingBase(options));
        }

        return nvtxs;
    }

    /// <summary>Checks everything that is passed to an ordering function. Returns the number of vertices.</summary>
    private static int ValidateOrdering<T>(
        ReadOnlySpan<T> xadj, ReadOnlySpan<T> adjncy, ReadOnlySpan<T> perm, ReadOnlySpan<T> iperm,
        ReadOnlySpan<T> vwgt, ReadOnlySpan<T> options, bool graphIsValid)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        int nvtxs = graphIsValid ? xadj.Length - 1 : ValidateGraph(xadj, adjncy, options);
        RequireLength(perm, nvtxs, nameof(perm));
        RequireLength(iperm, nvtxs, nameof(iperm));
        RequireOptionalLength(vwgt, nvtxs, nameof(vwgt));
        if (!graphIsValid)
        {
            ValidateWeights(vwgt, nvtxs, 1, minimum: 0, nameof(vwgt));
        }

        return nvtxs;
    }

    private static int NumberingBase<T>(ReadOnlySpan<T> options)
        where T : unmanaged, IBinaryInteger<T>
        => !options.IsEmpty && options[(int)MetisOption.Numbering] == T.One ? 1 : 0;

    /// <summary>The array index for an offset or a vertex number that is known to be in range.</summary>
    private static int Position<T>(T value, int numbering)
        where T : unmanaged, IBinaryInteger<T>
        => int.CreateTruncating(value) - numbering;

    /// <summary>
    /// Checks the options length and the CSR structure, using the numbering base that the options
    /// select. METIS checks none of this itself: an out-of-range neighbour makes it read outside the
    /// buffers, and a self-loop or an edge stored in one direction only can make it corrupt memory or
    /// never return. Returns the number of vertices.
    /// </summary>
    private static int ValidateGraph<T>(ReadOnlySpan<T> xadj, ReadOnlySpan<T> adjncy, ReadOnlySpan<T> options)
        where T : unmanaged, IBinaryInteger<T>
    {
        RequireOptionalLength(options, NOptions, nameof(options));
        int numbering = NumberingBase(options);
        int nedges = ValidateOffsets(xadj, adjncy, numbering, "nvtxs", nameof(xadj), nameof(adjncy));
        int nvtxs = xadj.Length - 1;
        T firstVertex = T.CreateTruncating(numbering);
        T lastVertex = T.CreateTruncating(nvtxs - 1 + numbering);
        for (int u = 0; u < nvtxs; u++)
        {
            for (int j = Position(xadj[u], numbering); j < Position(xadj[u + 1], numbering); j++)
            {
                T v = adjncy[j];
                if (v < firstVertex || v > lastVertex)
                {
                    throw new ArgumentException($"adjncy[{j}] = {v} is not a vertex in [{firstVertex}, {lastVertex}].", nameof(adjncy));
                }

                if (Position(v, numbering) == u)
                {
                    throw new ArgumentException($"adjncy[{j}] = {v} is a self-loop on vertex {v}. METIS needs a graph without self-loops, so leave the diagonal out of a matrix pattern.", nameof(adjncy));
                }
            }
        }

        RequireUndirected(xadj, adjncy, nvtxs, nedges, numbering);
        return nvtxs;
    }

    /// <summary>
    /// Checks the offsets that say where each list starts in <paramref name="values"/>: a graph's
    /// <c>xadj</c> or a mesh's <c>eptr</c>. Returns the total length of the lists.
    /// </summary>
    private static int ValidateOffsets<T>(
        ReadOnlySpan<T> offsets, ReadOnlySpan<T> values, int numbering, string countName, string offsetsName, string valuesName)
        where T : unmanaged, IBinaryInteger<T>
    {
        if (offsets.IsEmpty)
        {
            throw new ArgumentException($"{offsetsName} must have {countName} + 1 elements, so at least one.", offsetsName);
        }

        if (offsets[0] != T.CreateTruncating(numbering))
        {
            throw new ArgumentException($"{offsetsName}[0] must be {numbering} for {numbering}-based numbering, but is {offsets[0]}.", offsetsName);
        }

        int count = offsets.Length - 1;
        for (int i = 0; i < count; i++)
        {
            if (offsets[i + 1] < offsets[i])
            {
                throw new ArgumentException($"{offsetsName} must be non-decreasing, but {offsetsName}[{i + 1}] = {offsets[i + 1]} is less than {offsetsName}[{i}] = {offsets[i]}.", offsetsName);
            }
        }

        // The offsets start at 0 or 1 and do not decrease, so the last one is the largest.
        long length = long.CreateTruncating(offsets[count]) - numbering;
        if (values.Length < length)
        {
            throw new ArgumentException($"{valuesName} must have at least {offsetsName}[{countName}] - {offsetsName}[0] = {length} elements, but has {values.Length}.", valuesName);
        }

        return (int)length;
    }

    /// <summary>
    /// Checks that every vertex lists each neighbour exactly as often as that neighbour lists it,
    /// in O(nvtxs + nedges) time with pooled buffers.
    /// </summary>
    private static void RequireUndirected<T>(ReadOnlySpan<T> xadj, ReadOnlySpan<T> adjncy, int nvtxs, int nedges, int numbering)
        where T : unmanaged, IBinaryInteger<T>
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
                start[Position(adjncy[j], numbering) + 1]++;
            }

            for (int v = 0; v < nvtxs; v++)
            {
                start[v + 1] += start[v];
            }

            Array.Copy(start, work, nvtxs);
            for (int u = 0; u < nvtxs; u++)
            {
                for (int j = Position(xadj[u], numbering); j < Position(xadj[u + 1], numbering); j++)
                {
                    reverse[work[Position(adjncy[j], numbering)]++] = u;
                }
            }

            // Count v's neighbours up, then the vertices that list v down; every count must end at 0,
            // which also leaves work all zero for the next vertex.
            Array.Clear(work, 0, nvtxs);
            for (int v = 0; v < nvtxs; v++)
            {
                int first = Position(xadj[v], numbering);
                int last = Position(xadj[v + 1], numbering);
                for (int j = first; j < last; j++)
                {
                    work[Position(adjncy[j], numbering)]++;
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
                    int w = Position(adjncy[j], numbering);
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
    /// Checks that weights are not below the minimum and that each constraint's total fits in
    /// <c>idx_t</c>; METIS sums them in <c>idx_t</c> and overflows its own buffers otherwise. Edge
    /// weights must be at least 1: with a weight of 0, METIS reads out of bounds while coarsening.
    /// </summary>
    private static void ValidateWeights<T>(ReadOnlySpan<T> weights, int rows, int ncon, int minimum, string paramName)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        if (weights.IsEmpty || rows == 0)
        {
            return;
        }

        Span<Int128> totals = ncon <= 16 ? stackalloc Int128[ncon] : new Int128[ncon];
        totals.Clear();
        T lowest = T.CreateTruncating(minimum);
        int k = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int c = 0; c < ncon; c++, k++)
            {
                T w = weights[k];
                if (w < lowest)
                {
                    throw new ArgumentException($"{paramName}[{k}] = {w} is too small. METIS needs {paramName} values of {minimum} or more.", paramName);
                }

                totals[c] += Int128.CreateTruncating(w);
            }
        }

        for (int c = 0; c < ncon; c++)
        {
            if (totals[c] > Int128.CreateTruncating(T.MaxValue))
            {
                string which = ncon > 1 ? $" for constraint {c}" : string.Empty;
                throw new ArgumentException($"The {paramName} total{which} is {totals[c]}, which does not fit in a {8 * sizeof(T)}-bit idx_t.", paramName);
            }
        }
    }

    /// <summary>
    /// With the Vol objective METIS replaces the edge weights by <c>1 + vsize[u] + vsize[v]</c>
    /// and sums them in <c>idx_t</c>, so that total has to fit too.
    /// </summary>
    private static void ValidateVolumeWeights<T>(ReadOnlySpan<T> xadj, ReadOnlySpan<T> adjncy, ReadOnlySpan<T> vsize, int nvtxs, int numbering)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        Int128 total = 0;
        if (vsize.IsEmpty)
        {
            // Every vertex has size 1, so every edge weighs 3.
            total = 3 * (Int128)Position(xadj[nvtxs], numbering);
        }
        else
        {
            for (int u = 0; u < nvtxs; u++)
            {
                Int128 sizeU = Int128.CreateTruncating(vsize[u]);
                for (int j = Position(xadj[u], numbering); j < Position(xadj[u + 1], numbering); j++)
                {
                    total += 1 + sizeU + Int128.CreateTruncating(vsize[Position(adjncy[j], numbering)]);
                }
            }
        }

        if (total > Int128.CreateTruncating(T.MaxValue))
        {
            throw new ArgumentException($"With the Vol objective METIS weighs each edge as 1 + vsize[u] + vsize[v], and the total of those weights does not fit in a {8 * sizeof(T)}-bit idx_t.", "vsize");
        }
    }

    /// <summary>
    /// Makes sure that the library a name resolves to has the option slots of the METIS in this package and
    /// the expected <c>idx_t</c>. Another METIS on the search path, such as a distribution's 5.1.0 or the 5.2.1
    /// release, uses different option slots or array widths, so options would land in the wrong slots or
    /// METIS would corrupt memory.
    /// </summary>
    private static void CheckLibrary(string name, int idxBits)
    {
        IntPtr handle = NativeLibrary.Load(name, typeof(MetisNative).Assembly, null);

        // METIS_CacheFriendlyReordering first appeared in METIS 5.2.
        if (!NativeLibrary.TryGetExport(handle, "METIS_CacheFriendlyReordering", out _))
        {
            throw new InvalidOperationException(
                $"The native library \"{name}\" that was loaded is older than METIS 5.2. {Requirement(idxBits)}");
        }

        // SetDefaultOptions sets NOptions idx_t values to -1, which only a 64-bit idx_t makes fill the whole probe.
        long* probe = stackalloc long[NOptions];
        new Span<long>(probe, NOptions).Clear();
        if (idxBits == 64)
        {
            SetDefaultOptions(probe);
        }
        else
        {
            SetDefaultOptions((int*)probe);
        }

        int loadedBits = probe[NOptions - 1] == 0 ? 32 : 64;
        if (loadedBits != idxBits)
        {
            throw new InvalidOperationException(
                $"The native library \"{name}\" that was loaded uses a {loadedBits}-bit idx_t. {Requirement(idxBits)}");
        }

        if (!HasExpectedOptionSlots(idxBits))
        {
            throw new InvalidOperationException(
                $"The native library \"{name}\" that was loaded is a METIS version with other option numbers, such as the 5.2.1 release. {Requirement(idxBits)}");
        }

        static string Requirement(int idxBits) =>
            $"These bindings need the METIS version that this package ships, built with {idxBits}-bit idx_t and 32-bit real_t. " +
            "Another METIS on the library search path was probably found first.";
    }

    /// <summary>
    /// Whether the loaded library reads <see cref="MetisOption.Numbering"/> from the slot these bindings
    /// use. The version number does not tell: the 5.2.1 release and the later development version in this
    /// package both say 5.2.1, but number the slots from 10 on differently.
    /// </summary>
    private static bool HasExpectedOptionSlots(int idxBits)
    {
        // Two vertices joined by an edge, in arrays that are valid with 1-based and with 0-based numbering:
        // the neighbour lists are the first two elements of adjncy or the last two. Asking for 1-based
        // numbering gives a 1-based ordering only if the option is in the right slot. In the 5.2.1 release
        // that slot is UFactor, where 1 is valid too.
        if (idxBits == 64)
        {
            long nvtxs = 2;
            long* xadj = stackalloc long[] { 1, 2, 3 }, adjncy = stackalloc long[] { 2, 1, 0 };
            long* perm = stackalloc long[2], iperm = stackalloc long[2], options = stackalloc long[NOptions];
            SetDefaultOptions(options);
            options[(int)MetisOption.Numbering] = 1;
            return NodeND(&nvtxs, xadj, adjncy, null, options, perm, iperm) == MetisStatus.Ok && perm[0] + perm[1] == 3;
        }
        else
        {
            int nvtxs = 2;
            int* xadj = stackalloc int[] { 1, 2, 3 }, adjncy = stackalloc int[] { 2, 1, 0 };
            int* perm = stackalloc int[2], iperm = stackalloc int[2], options = stackalloc int[NOptions];
            SetDefaultOptions(options);
            options[(int)MetisOption.Numbering] = 1;
            return NodeND(&nvtxs, xadj, adjncy, null, options, perm, iperm) == MetisStatus.Ok && perm[0] + perm[1] == 3;
        }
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
