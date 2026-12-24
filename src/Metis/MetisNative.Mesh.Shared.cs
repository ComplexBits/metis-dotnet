using System;
using System.Numerics;

namespace Metis;

// What the span overloads of the mesh functions do, for both integer widths. MetisMesh sets meshIsValid,
// because its arrays were checked when it was created, and checks the size of the graph itself.
public static unsafe partial class MetisNative
{
    /// <summary>
    /// What METIS gives instead of a part to a node that no element has, and to an element without nodes, with
    /// 0-based numbering.
    /// </summary>
    internal const int Unassigned = -2;

    /// <summary>
    /// Checks the arguments and partitions a mesh through its dual or its nodal graph.
    /// <paramref name="meshIsValid"/> skips the checks that read the mesh and the weights, for a caller that
    /// has made them.
    /// </summary>
    internal static MetisStatus PartMesh<T>(
        bool dual, int nn, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int ncommon, int nparts,
        Span<T> epart, Span<T> npart, out T objval, ReadOnlySpan<T> vwgt, ReadOnlySpan<T> vsize,
        ReadOnlySpan<float> tpwgts, ReadOnlySpan<T> options, bool meshIsValid)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        RequireOptionalLength(options, NOptions, nameof(options));
        T requested = options.IsEmpty ? T.Zero : options[(int)MetisOption.Numbering];
        if (requested < -T.One || requested > T.One)
        {
            // The mesh functions take every other value for 1, unlike the graph functions, which refuse it.
            throw new ArgumentException($"The Numbering option must be 0 or 1, but is {requested}.", nameof(options));
        }

        int numbering = NumberingBase(options);
        int ne = meshIsValid ? eptr.Length - 1 : ValidateMesh(dual, nn, eptr, eind, ncommon, numbering);
        int nvtxs = dual ? ne : nn;
        ArgumentOutOfRangeException.ThrowIfLessThan(nparts, 1);
        RequireLength<T>(epart, ne, nameof(epart));
        RequireLength<T>(npart, nn, nameof(npart));
        RequireOptionalLength(vwgt, nvtxs, nameof(vwgt));
        RequireOptionalLength(vsize, nvtxs, nameof(vsize));
        RequireOptionalLength(tpwgts, nparts, nameof(tpwgts));
        if (!meshIsValid)
        {
            ValidateWeights(vwgt, nvtxs, 1, minimum: 0, nameof(vwgt));
            ValidateWeights(vsize, nvtxs, 1, minimum: 0, nameof(vsize));
        }

        objval = T.Zero;
        epart = epart[..ne];
        npart = npart[..nn];
        if (nvtxs == 0)
        {
            // METIS divides by zero without elements, which kills the process. No element has a node here.
            epart.Fill(T.CreateChecked(Unassigned + numbering));
            npart.Fill(T.CreateChecked(Unassigned + numbering));
            return MetisStatus.Ok;
        }

        // METIS would renumber a 1-based mesh in place, change the options for that, and leave both changed
        // when it fails. So it always gets a 0-based mesh, and its own copy of the options.
        ToZeroBased(ref eptr, ref eind, ne, numbering);
        Span<T> zeroBasedOptions = stackalloc T[NOptions];
        zeroBasedOptions.Fill(-T.One);
        if (!options.IsEmpty)
        {
            options[..NOptions].CopyTo(zeroBasedOptions);
        }

        zeroBasedOptions[(int)MetisOption.Numbering] = T.Zero;
        if (!meshIsValid)
        {
            bool volume = zeroBasedOptions[(int)MetisOption.ObjType] == T.CreateTruncating((int)MetisObjective.Vol);
            RequireMeshGraphFits(dual, nn, eptr, eind, ncommon, vsize, volume);
        }

        MetisStatus status = CallPartMesh(dual, ne, nn, eptr, eind, ncommon, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, zeroBasedOptions);
        if (status == MetisStatus.Ok && numbering != 0)
        {
            AddOne(epart);
            AddOne(npart);
        }

        return status;
    }

    /// <summary>
    /// Checks the arguments and builds the dual or the nodal graph of a mesh. <paramref name="meshIsValid"/>
    /// skips the checks that read the mesh, for a caller that has made them.
    /// </summary>
    internal static MetisStatus MeshToGraph<T>(
        bool dual, int nn, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int ncommon,
        out T[] xadj, out T[] adjncy, int numflag, bool meshIsValid)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        if (numflag is not (0 or 1))
        {
            throw new ArgumentOutOfRangeException(nameof(numflag), numflag, "numflag must be 0 or 1.");
        }

        int ne = meshIsValid ? eptr.Length - 1 : ValidateMesh(dual, nn, eptr, eind, ncommon, numflag);
        ToZeroBased(ref eptr, ref eind, ne, numflag);
        if (!meshIsValid)
        {
            RequireMeshGraphFits<T>(dual, nn, eptr, eind, ncommon, vsize: default, volume: false);
        }

        T* nativeXadj = null, nativeAdjncy = null;
        try
        {
            MetisStatus status = CallMeshToGraph(dual, ne, nn, eptr, eind, ncommon, &nativeXadj, &nativeAdjncy);
            if (status != MetisStatus.Ok)
            {
                xadj = adjncy = [];
                return status;
            }

            int nvtxs = dual ? ne : nn;
            long nedges = long.CreateTruncating(nativeXadj[nvtxs]);
            if (nedges > Array.MaxLength)
            {
                throw new ArgumentException($"The graph of this mesh has {nedges} adjacency entries, more than a .NET array can hold. The pointer overloads for long can build it.", nameof(eind));
            }

            xadj = new ReadOnlySpan<T>(nativeXadj, nvtxs + 1).ToArray();
            adjncy = new ReadOnlySpan<T>(nativeAdjncy, (int)nedges).ToArray();
            if (numflag != 0)
            {
                AddOne<T>(xadj);
                AddOne<T>(adjncy);
            }

            return MetisStatus.Ok;
        }
        finally
        {
            if (sizeof(T) == sizeof(int))
            {
                Free((int*)nativeXadj);
                Free((int*)nativeAdjncy);
            }
            else
            {
                Free((long*)nativeXadj);
                Free((long*)nativeAdjncy);
            }
        }
    }

    private static MetisStatus CallPartMesh<T>(
        bool dual, int elementCount, int nodeCount, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int commonNodes, int partCount,
        Span<T> epart, Span<T> npart, out T objval, ReadOnlySpan<T> vwgt, ReadOnlySpan<T> vsize,
        ReadOnlySpan<float> tpwgts, ReadOnlySpan<T> options)
        where T : unmanaged, IBinaryInteger<T>
    {
        T ne = T.CreateChecked(elementCount), nn = T.CreateChecked(nodeCount);
        T ncommon = T.CreateChecked(commonNodes), nparts = T.CreateChecked(partCount), result = T.Zero;
        MetisStatus status;
        fixed (T* pEptr = eptr, pEind = eind, pVwgt = vwgt, pVsize = vsize, pOptions = options, pEpart = epart, pNpart = npart)
        fixed (float* pTpwgts = tpwgts)
        {
            if (sizeof(T) == sizeof(int))
            {
                EnsureCompatibleLibrary();
                status = dual
                    ? PartMeshDual((int*)&ne, (int*)&nn, (int*)pEptr, (int*)pEind, (int*)pVwgt, (int*)pVsize, (int*)&ncommon, (int*)&nparts, pTpwgts, (int*)pOptions, (int*)&result, (int*)pEpart, (int*)pNpart)
                    : PartMeshNodal((int*)&ne, (int*)&nn, (int*)pEptr, (int*)pEind, (int*)pVwgt, (int*)pVsize, (int*)&nparts, pTpwgts, (int*)pOptions, (int*)&result, (int*)pEpart, (int*)pNpart);
            }
            else
            {
                EnsureCompatibleLibrary64();
                status = dual
                    ? PartMeshDual((long*)&ne, (long*)&nn, (long*)pEptr, (long*)pEind, (long*)pVwgt, (long*)pVsize, (long*)&ncommon, (long*)&nparts, pTpwgts, (long*)pOptions, (long*)&result, (long*)pEpart, (long*)pNpart)
                    : PartMeshNodal((long*)&ne, (long*)&nn, (long*)pEptr, (long*)pEind, (long*)pVwgt, (long*)pVsize, (long*)&nparts, pTpwgts, (long*)pOptions, (long*)&result, (long*)pEpart, (long*)pNpart);
            }
        }

        objval = result;
        return status;
    }

    private static MetisStatus CallMeshToGraph<T>(
        bool dual, int elementCount, int nodeCount, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int commonNodes, T** xadj, T** adjncy)
        where T : unmanaged, IBinaryInteger<T>
    {
        T ne = T.CreateChecked(elementCount), nn = T.CreateChecked(nodeCount);
        T ncommon = T.CreateChecked(commonNodes), numflag = T.Zero;
        fixed (T* pEptr = eptr, pEind = eind)
        {
            if (sizeof(T) == sizeof(int))
            {
                EnsureCompatibleLibrary();
                return dual
                    ? MeshToDual((int*)&ne, (int*)&nn, (int*)pEptr, (int*)pEind, (int*)&ncommon, (int*)&numflag, (int**)xadj, (int**)adjncy)
                    : MeshToNodal((int*)&ne, (int*)&nn, (int*)pEptr, (int*)pEind, (int*)&numflag, (int**)xadj, (int**)adjncy);
            }

            EnsureCompatibleLibrary64();
            return dual
                ? MeshToDual((long*)&ne, (long*)&nn, (long*)pEptr, (long*)pEind, (long*)&ncommon, (long*)&numflag, (long**)xadj, (long**)adjncy)
                : MeshToNodal((long*)&ne, (long*)&nn, (long*)pEptr, (long*)pEind, (long*)&numflag, (long**)xadj, (long**)adjncy);
        }
    }

    /// <summary>
    /// Checks the arrays that describe a mesh. METIS checks none of this: a node that does not exist makes it
    /// write outside its buffers, and in the dual graph it joins an element with fewer than two nodes to
    /// itself, which partitioning cannot handle. Returns the number of elements.
    /// </summary>
    private static int ValidateMesh<T>(bool dual, int nn, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int ncommon, int numbering)
        where T : unmanaged, IBinaryInteger<T>
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nn);
        ArgumentOutOfRangeException.ThrowIfLessThan(ncommon, 1);
        int nodes = ValidateOffsets(eptr, eind, numbering, "ne", nameof(eptr), nameof(eind));
        int ne = eptr.Length - 1;
        if (dual)
        {
            for (int i = 0; i < ne; i++)
            {
                int count = Position(eptr[i + 1], numbering) - Position(eptr[i], numbering);
                if (count < 2)
                {
                    throw new ArgumentException($"Element {i + numbering} has {count} nodes, but METIS needs at least 2 per element for the dual graph.", nameof(eptr));
                }
            }
        }

        T firstNode = T.CreateTruncating(numbering);
        T lastNode = T.CreateTruncating(nn - 1 + numbering);
        for (int j = 0; j < nodes; j++)
        {
            if (eind[j] < firstNode || eind[j] > lastNode)
            {
                throw new ArgumentException($"eind[{j}] = {eind[j]} is not a node in [{firstNode}, {lastNode}].", nameof(eind));
            }
        }

        return ne;
    }

    /// <summary>
    /// METIS counts the entries of the graph in <c>idx_t</c> and writes outside its buffers when they do not
    /// fit. With the Vol objective it also adds up the edge weights that it makes from <c>vsize</c>.
    /// </summary>
    private static void RequireMeshGraphFits<T>(
        bool dual, int nn, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int ncommon, ReadOnlySpan<T> vsize, bool volume)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        if (MeshGraphFits(dual, nn, eptr, eind, ncommon, vsize, volume, long.CreateTruncating(T.MaxValue)))
        {
            return;
        }

        string graph = dual ? "dual" : "nodal";
        throw volume
            ? new ArgumentException($"With the Vol objective METIS weighs each edge of the {graph} graph as 1 + vsize[u] + vsize[v], and the total of those weights does not fit in a {8 * sizeof(T)}-bit idx_t.", nameof(vsize))
            : new ArgumentException($"The {graph} graph of this mesh has more than {T.MaxValue} adjacency entries, which does not fit in a {8 * sizeof(T)}-bit idx_t.", nameof(eind));
    }

    /// <summary>
    /// Whether the dual or nodal graph of a 0-based mesh has at most <paramref name="limit"/> adjacency entries
    /// or, with <paramref name="volume"/>, whether the edge weights that METIS makes from
    /// <paramref name="vsize"/> add up to at most that.
    /// </summary>
    internal static bool MeshGraphFits<T>(
        bool dual, int nn, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int ncommon, ReadOnlySpan<T> vsize, bool volume, long limit)
        where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        // A node in k elements joins at most k * k pairs of elements, and an element with k nodes at most
        // k * k pairs of nodes. For most meshes that limit is low enough, and needs no search for edges.
        Int128 entries = 0;
        if (dual)
        {
            var elementsOf = new int[nn];
            foreach (T node in eind[..Position(eptr[^1], 0)])
            {
                elementsOf[Position(node, 0)]++;
            }

            foreach (int k in elementsOf)
            {
                entries += (long)k * k;
            }
        }
        else
        {
            for (int i = 1; i < eptr.Length; i++)
            {
                long k = Position(eptr[i], 0) - Position(eptr[i - 1], 0);
                entries += k * k;
            }
        }

        if (volume)
        {
            Int128 largestSize = vsize.IsEmpty ? 1 : 0;
            foreach (T size in vsize)
            {
                largestSize = Int128.Max(largestSize, Int128.CreateTruncating(size));
            }

            entries *= 1 + 2 * largestSize;
        }

        return entries <= limit
            || CountedMeshGraphFits(dual, nn, eptr, eind, ncommon, vsize, volume, limit);
    }

    /// <summary>
    /// The exact answer of <see cref="MeshGraphFits"/>. It finds every edge, which takes about half as long as
    /// building the graph.
    /// </summary>
    private static bool CountedMeshGraphFits<T>(
        bool dual, int nn, ReadOnlySpan<T> eptr, ReadOnlySpan<T> eind, int ncommon, ReadOnlySpan<T> vsize, bool volume, long limit)
        where T : unmanaged, IBinaryInteger<T>
    {
        int ne = eptr.Length - 1;
        var elementStart = new int[ne + 1];
        for (int i = 0; i <= ne; i++)
        {
            elementStart[i] = Position(eptr[i], 0);
        }

        // The elements of node n are elements[nodeStart[n] .. nodeStart[n + 1]].
        var nodes = new int[elementStart[ne]];
        var nodeStart = new int[nn + 1];
        for (int j = 0; j < nodes.Length; j++)
        {
            nodes[j] = Position(eind[j], 0);
            nodeStart[nodes[j] + 1]++;
        }

        for (int n = 0; n < nn; n++)
        {
            nodeStart[n + 1] += nodeStart[n];
        }

        var elements = new int[nodes.Length];
        int[] next = nodeStart[..nn];
        for (int i = 0; i < ne; i++)
        {
            for (int j = elementStart[i]; j < elementStart[i + 1]; j++)
            {
                elements[next[nodes[j]]++] = i;
            }
        }

        // Row u of the graph has the vertices that share a link with u: a node in the dual graph, and an
        // element in the nodal one.
        var (rowStart, rows, linkStart, linked) = dual
            ? (elementStart, nodes, nodeStart, elements)
            : (nodeStart, elements, elementStart, nodes);
        int nvtxs = rowStart.Length - 1;
        int[] shared = new int[nvtxs], found = new int[nvtxs];
        Int128 total = 0;
        for (int u = 0; u < nvtxs; u++)
        {
            int count = 0;
            for (int j = rowStart[u]; j < rowStart[u + 1]; j++)
            {
                for (int k = linkStart[rows[j]]; k < linkStart[rows[j] + 1]; k++)
                {
                    if (shared[linked[k]]++ == 0)
                    {
                        found[count++] = linked[k];
                    }
                }
            }

            // The same rule as in FindCommonElements in METIS. In the nodal graph ncommon is 1, so every vertex
            // that was found is a neighbour.
            int enough = Math.Min(ncommon, rowStart[u + 1] - rowStart[u] - 1);
            long neighbours = 0;
            foreach (int v in found.AsSpan(0, count))
            {
                int links = shared[v];
                shared[v] = 0;
                if (v != u && (links >= enough || links >= rowStart[v + 1] - rowStart[v] - 1))
                {
                    neighbours++;
                }
            }

            // Every size counts for the edge there and for the edge back.
            Int128 size = vsize.IsEmpty ? 1 : Int128.CreateTruncating(vsize[u]);
            total += neighbours * (volume ? 1 + 2 * size : 1);
            if (total > limit)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Replaces the arrays of a 1-based mesh with 0-based copies.</summary>
    private static void ToZeroBased<T>(ref ReadOnlySpan<T> eptr, ref ReadOnlySpan<T> eind, int ne, int numbering)
        where T : unmanaged, IBinaryInteger<T>
    {
        if (numbering == 0)
        {
            return;
        }

        var offsets = new T[ne + 1];
        for (int i = 0; i <= ne; i++)
        {
            offsets[i] = eptr[i] - T.One;
        }

        var nodes = new T[Position(offsets[ne], 0)];
        for (int j = 0; j < nodes.Length; j++)
        {
            nodes[j] = eind[j] - T.One;
        }

        eptr = offsets;
        eind = nodes;
    }

    private static void AddOne<T>(Span<T> values)
        where T : unmanaged, IBinaryInteger<T>
    {
        foreach (ref T value in values)
        {
            value++;
        }
    }
}
