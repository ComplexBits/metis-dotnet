namespace Metis;

/// <summary>Calls the METIS bindings for <see cref="MetisGraph"/> and <see cref="MetisMesh"/>.</summary>
internal static class MetisCalls
{
    /// <summary>The seed METIS uses when none is given (<c>InitRandom</c> in its <c>util.c</c>).</summary>
    internal const int DefaultSeed = 4321;

    public static GraphPartition Partition(MetisGraph graph, int partCount, PartitionOptions? options, bool kway)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(partCount, 1);
        int n = graph.VertexCount;
        int ncon = graph.ConstraintCount;
        ValidatePartitionOptions(options, partCount, ncon, kway);
        int seed = options?.Seed ?? DefaultSeed;
        var part = new int[n];

        // METIS has nothing to do here, and some versions mishandle these cases.
        if (n == 0 || partCount == 1)
        {
            return new GraphPartition(partCount, 0, 0, seed, part);
        }

        Span<int> opts = stackalloc int[MetisNative.NOptions];
        SetDefaultOptions(opts);
        SetPartitionOptions(opts, options);
        float[]? tpwgts = ToArray(options?.TargetPartWeights), ubvec = ToArray(options?.ImbalanceTolerances);

        // METIS only reads the graph arrays when numbering is 0-based, so it can be handed the graph's own
        // arrays. They are valid from the moment the graph is created, so they are not checked here.
        // An edgeless graph gets a one-element adjacency array, so METIS receives a valid pointer.
        int[] adjncy = graph.EdgeCount == 0 ? new int[1] : graph.RawAdjacency;
        long objval;
        MetisStatus status;
        if (graph.Needs64Bit)
        {
            long[] xadj64 = Widen(graph.RawXadj), adjncy64 = Widen(adjncy), opts64 = Widen(opts), part64 = new long[n];
            status = MetisNative.PartGraph(kway, xadj64, adjncy64, partCount, part64, out objval, ncon, graph.RawVertexWeights, default, graph.RawEdgeWeights, tpwgts, ubvec, opts64, graphIsValid: true);
            part = Narrow(part64);
        }
        else
        {
            int[] vwgt = Narrow(graph.RawVertexWeights), adjwgt = Narrow(graph.RawEdgeWeights);
            status = MetisNative.PartGraph(kway, graph.RawXadj, adjncy, partCount, part, out int objval32, ncon, vwgt, default, adjwgt, tpwgts, ubvec, opts, graphIsValid: true);
            objval = objval32;
        }

        MetisException.ThrowIfFailed(status, kway ? "METIS_PartGraphKway" : "METIS_PartGraphRecursive");
        return new GraphPartition(partCount, objval, graph.ComputeEdgeCut(part), seed, part);
    }

    public static MeshPartition PartitionMesh(MetisMesh mesh, bool dual, int partCount, int commonNodes, PartitionOptions? options)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(partCount, 1);
        ValidatePartitionOptions(options, partCount, ncon: 1, kway: true);
        if (options?.ImbalanceTolerances is not null)
        {
            throw new ArgumentException("METIS does not support ImbalanceTolerances for meshes. Use UFactor.", nameof(options));
        }

        Span<int> opts = stackalloc int[MetisNative.NOptions];
        SetDefaultOptions(opts);
        SetPartitionOptions(opts, options);
        float[]? tpwgts = ToArray(options?.TargetPartWeights);

        // The arrays of a mesh are valid from the moment it is created, so only the size of the graph that
        // METIS makes from them is checked here.
        int nn = mesh.NodeCount;
        int[] eptr = mesh.RawElementOffsets, eind = mesh.RawElementNodes;
        long[]? weights = mesh.VertexWeights(dual);
        int[] epart = new int[mesh.ElementCount], npart = new int[nn];
        long objval;
        MetisStatus status;
        bool volume = options?.Objective is PartitionObjective.CommunicationVolume;
        if (mesh.WeightsNeed64Bit(dual) || !MetisNative.MeshGraphFits<int>(dual, nn, eptr, eind, commonNodes, default, volume, int.MaxValue))
        {
            long[] epart64 = new long[epart.Length], npart64 = new long[nn];
            status = MetisNative.PartMesh<long>(dual, nn, Widen(eptr), Widen(eind), commonNodes, partCount, epart64, npart64, out objval, weights, default, tpwgts, Widen(opts), meshIsValid: true);
            epart = Narrow(epart64);
            npart = Narrow(npart64);
        }
        else
        {
            status = MetisNative.PartMesh<int>(dual, nn, eptr, eind, commonNodes, partCount, epart, npart, out int objval32, Narrow(weights), default, tpwgts, opts, meshIsValid: true);
            objval = objval32;
        }

        MetisException.ThrowIfFailed(status, dual ? "METIS_PartMeshDual" : "METIS_PartMeshNodal");
        npart.AsSpan().Replace(MetisNative.Unassigned, -1);
        return new MeshPartition(partCount, objval, epart, npart);
    }

    public static MetisGraph MeshToGraph(MetisMesh mesh, bool dual, int commonNodes)
    {
        int[] eptr = mesh.RawElementOffsets, eind = mesh.RawElementNodes;
        if (!MetisNative.MeshGraphFits<int>(dual, mesh.NodeCount, eptr, eind, commonNodes, default, volume: false, Array.MaxLength))
        {
            throw new InvalidOperationException($"The {(dual ? "dual" : "nodal")} graph of this mesh has more than {Array.MaxLength} adjacency entries, which do not fit in a .NET array.");
        }

        MetisStatus status = MetisNative.MeshToGraph<int>(dual, mesh.NodeCount, eptr, eind, commonNodes, out int[] xadj, out int[] adjncy, numflag: 0, meshIsValid: true);
        MetisException.ThrowIfFailed(status, dual ? "METIS_MeshToDual" : "METIS_MeshToNodal");

        // METIS makes a valid graph: every edge in both directions, once, and no self-loops.
        return new MetisGraph(xadj.Length - 1, constraintCount: 1, xadj, adjncy, mesh.VertexWeights(dual), edgeWeights: null, mesh.WeightsNeed64Bit(dual));
    }

    public static GraphOrdering NodeND(MetisGraph graph, OrderingOptions? options)
    {
        if (graph.ConstraintCount != 1 && graph.HasVertexWeights)
        {
            throw new InvalidOperationException("Nested dissection ordering supports one weight per vertex, but the graph has several constraints.");
        }

        int n = graph.VertexCount;
        var perm = new int[n];
        var iperm = new int[n];

        // Without edges every order is fill-free, and METIS is not needed.
        if (graph.EdgeCount == 0)
        {
            for (int i = 0; i < n; i++)
            {
                perm[i] = i;
                iperm[i] = i;
            }

            return new GraphOrdering(perm, iperm);
        }

        Span<int> opts = stackalloc int[MetisNative.NOptions];
        SetDefaultOptions(opts);
        if (options is not null)
        {
            Set(opts, MetisOption.Seed, options.Seed);
            Set(opts, MetisOption.RandomGenerator, (int?)options.RandomGenerator);
            Set(opts, MetisOption.NIter, options.Iterations);
            Set(opts, MetisOption.NSeps, options.SeparatorAttempts);
            Set(opts, MetisOption.Compress, options.Compress);
            Set(opts, MetisOption.CCOrder, options.OrderComponentsSeparately);
            Set(opts, MetisOption.PFactor, options.PruningFactor);
            Set(opts, MetisOption.UFactor, options.UFactor);
            Set(opts, MetisOption.CType, (int?)options.Coarsening);
            Set(opts, MetisOption.RType, (int?)options.Refinement);
        }

        MetisStatus status;
        if (graph.Needs64Bit)
        {
            long[] perm64 = new long[n], iperm64 = new long[n];
            status = MetisNative.NodeND(Widen(graph.RawXadj), Widen(graph.RawAdjacency), perm64, iperm64, graph.RawVertexWeights, Widen(opts), graphIsValid: true);
            perm = Narrow(perm64);
            iperm = Narrow(iperm64);
        }
        else
        {
            status = MetisNative.NodeND(graph.RawXadj, graph.RawAdjacency, perm, iperm, Narrow(graph.RawVertexWeights), opts, graphIsValid: true);
        }

        MetisException.ThrowIfFailed(status, "METIS_NodeND");
        return new GraphOrdering(perm, iperm);
    }

    internal static long[] Widen(ReadOnlySpan<int> values)
    {
        var result = new long[values.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = values[i];
        }

        return result;
    }

    /// <summary>Copies values that are known to fit in 32 bits.</summary>
    private static int[] Narrow(ReadOnlySpan<long> values)
    {
        var result = new int[values.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = (int)values[i];
        }

        return result;
    }

    private static void ValidatePartitionOptions(PartitionOptions? options, int partCount, int ncon, bool kway)
    {
        if (options is null)
        {
            return;
        }

        if (kway)
        {
            if (options.InitialPartitioning is not null)
            {
                throw new ArgumentException("InitialPartitioning is supported by PartitionRecursive only.", nameof(options));
            }
        }
        else
        {
            if (options.Objective is PartitionObjective.CommunicationVolume)
            {
                throw new ArgumentException("Recursive bisection can only minimize the edge cut. Use PartitionKway to minimize communication volume.", nameof(options));
            }

            if (options.Contiguous is true || options.MinimizeConnectivity is true)
            {
                throw new ArgumentException("Contiguous and MinimizeConnectivity are supported by PartitionKway only.", nameof(options));
            }
        }

        if (options.TargetPartWeights is { } targets && targets.Count != (long)partCount * ncon)
        {
            throw new ArgumentException($"TargetPartWeights needs {(long)partCount * ncon} entries (parts × constraints) but has {targets.Count}.", nameof(options));
        }

        if (options.ImbalanceTolerances is { } tolerances && tolerances.Count != ncon)
        {
            throw new ArgumentException($"ImbalanceTolerances needs {ncon} entries (one per constraint) but has {tolerances.Count}.", nameof(options));
        }

        // METIS accepts NaN and then puts every vertex in one part.
        RequireFinite(options.TargetPartWeights, nameof(options.TargetPartWeights));
        RequireFinite(options.ImbalanceTolerances, nameof(options.ImbalanceTolerances));

        static void RequireFinite(IReadOnlyList<float>? values, string property)
        {
            for (int i = 0; i < (values?.Count ?? 0); i++)
            {
                if (!float.IsFinite(values![i]))
                {
                    throw new ArgumentException($"{property} must be finite numbers, but entry {i} is {values[i]}.", nameof(options));
                }
            }
        }
    }

    private static void SetDefaultOptions(Span<int> options)
    {
        MetisException.ThrowIfFailed(MetisNative.SetDefaultOptions(options), "METIS_SetDefaultOptions");

        // The graph arrays are always 0-based.
        options[(int)MetisOption.Numbering] = 0;
    }

    private static void SetPartitionOptions(Span<int> opts, PartitionOptions? options)
    {
        if (options is null)
        {
            return;
        }

        if (options.Objective is { } objective)
        {
            opts[(int)MetisOption.ObjType] = (int)(objective == PartitionObjective.CommunicationVolume ? MetisObjective.Vol : MetisObjective.Cut);
        }

        Set(opts, MetisOption.UFactor, options.UFactor);
        Set(opts, MetisOption.Seed, options.Seed);
        Set(opts, MetisOption.RandomGenerator, (int?)options.RandomGenerator);
        Set(opts, MetisOption.NIter, options.Iterations);
        Set(opts, MetisOption.NCuts, options.Attempts);
        Set(opts, MetisOption.Contig, options.Contiguous);
        Set(opts, MetisOption.MinConn, options.MinimizeConnectivity);
        Set(opts, MetisOption.CType, (int?)options.Coarsening);
        Set(opts, MetisOption.IPType, (int?)options.InitialPartitioning);
    }

    private static float[]? ToArray(IReadOnlyList<float>? values) => values is null ? null : [.. values];

    private static void Set(Span<int> options, MetisOption option, int? value)
    {
        if (value is { } v)
        {
            options[(int)option] = v;
        }
    }

    private static void Set(Span<int> options, MetisOption option, bool? value)
    {
        if (value is { } v)
        {
            options[(int)option] = v ? 1 : 0;
        }
    }
}
