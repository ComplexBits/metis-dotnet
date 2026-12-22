namespace Metis;

/// <summary>Calls the METIS bindings for <see cref="MetisGraph"/>.</summary>
internal static class MetisCalls
{
    public static GraphPartition Partition(MetisGraph graph, int partCount, PartitionOptions? options, bool kway)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(partCount, 1);
        int n = graph.VertexCount;
        int ncon = graph.ConstraintCount;
        ValidatePartitionOptions(options, partCount, ncon, kway);
        var part = new int[n];

        // METIS has nothing to do here, and some versions mishandle these cases.
        if (n == 0 || partCount == 1)
        {
            return new GraphPartition(partCount, 0, 0, part);
        }

        Span<int> opts = stackalloc int[MetisNative.NOptions];
        SetDefaultOptions(opts);
        float[]? tpwgts = null;
        float[]? ubvec = null;
        if (options is not null)
        {
            if (options.Objective is { } objective)
            {
                opts[(int)MetisOption.ObjType] = (int)(objective == PartitionObjective.CommunicationVolume ? MetisObjective.Vol : MetisObjective.Cut);
            }

            Set(opts, MetisOption.UFactor, options.UFactor);
            Set(opts, MetisOption.Seed, options.Seed);
            Set(opts, MetisOption.NIter, options.Iterations);
            Set(opts, MetisOption.NCuts, options.Attempts);
            Set(opts, MetisOption.Contig, options.Contiguous);
            Set(opts, MetisOption.MinConn, options.MinimizeConnectivity);
            Set(opts, MetisOption.CType, (int?)options.Coarsening);
            Set(opts, MetisOption.IPType, (int?)options.InitialPartitioning);
            tpwgts = options.TargetPartWeights is { } targets ? [.. targets] : null;
            ubvec = options.ImbalanceTolerances is { } tolerances ? [.. tolerances] : null;
        }

        // METIS only reads the graph arrays when numbering is 0-based, so the span overloads can be
        // handed the graph's own arrays. They re-check the graph, which MetisGraph has already
        // validated, and check that the loaded library is the METIS build the bindings expect.
        // An edgeless graph gets a one-element adjacency array, so METIS receives a valid pointer.
        int[] adjncy = graph.EdgeCount == 0 ? new int[1] : graph.RawAdjacency;
        long objval;
        MetisStatus status;
        if (graph.Needs64Bit)
        {
            long[] xadj64 = Widen(graph.RawXadj), adjncy64 = Widen(adjncy), opts64 = Widen(opts), part64 = new long[n];
            status = kway
                ? MetisNative.PartGraphKway(xadj64, adjncy64, partCount, part64, out objval, ncon, graph.RawVertexWeights, default, graph.RawEdgeWeights, tpwgts, ubvec, opts64)
                : MetisNative.PartGraphRecursive(xadj64, adjncy64, partCount, part64, out objval, ncon, graph.RawVertexWeights, default, graph.RawEdgeWeights, tpwgts, ubvec, opts64);
            part = Narrow(part64);
        }
        else
        {
            int[] vwgt = Narrow(graph.RawVertexWeights), adjwgt = Narrow(graph.RawEdgeWeights);
            status = kway
                ? MetisNative.PartGraphKway(graph.RawXadj, adjncy, partCount, part, out int objval32, ncon, vwgt, default, adjwgt, tpwgts, ubvec, opts)
                : MetisNative.PartGraphRecursive(graph.RawXadj, adjncy, partCount, part, out objval32, ncon, vwgt, default, adjwgt, tpwgts, ubvec, opts);
            objval = objval32;
        }

        MetisException.ThrowIfFailed(status, kway ? "METIS_PartGraphKway" : "METIS_PartGraphRecursive");
        return new GraphPartition(partCount, objval, graph.ComputeEdgeCut(part), part);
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
            status = MetisNative.NodeND(Widen(graph.RawXadj), Widen(graph.RawAdjacency), perm64, iperm64, graph.RawVertexWeights, Widen(opts));
            perm = Narrow(perm64);
            iperm = Narrow(iperm64);
        }
        else
        {
            status = MetisNative.NodeND(graph.RawXadj, graph.RawAdjacency, perm, iperm, Narrow(graph.RawVertexWeights), opts);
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
