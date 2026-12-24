using System.Runtime.ExceptionServices;

namespace Metis;

/// <summary>Partitions a <see cref="MetisGraph"/> with many seeds in parallel and keeps the best result.</summary>
internal static class SeedSearch
{
    /// <summary>
    /// METIS counts a partition as balanced when no part is over its tolerance by more than this
    /// (0.0000499 in <c>SetupCtrl</c> and 0.0005 where it compares its own attempts).
    /// </summary>
    private const double BalanceSlack = 0.0005499;

    public static GraphPartition PartitionBestOf(
        MetisGraph graph, int partCount, int seedCount, PartitionOptions? options, ParallelOptions? parallelOptions, bool kway)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(partCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(seedCount, 1);
        options ??= new PartitionOptions();
        int firstSeed = options.Seed ?? MetisCalls.DefaultSeed;

        // Every seed gives the same result.
        if (graph.VertexCount == 0 || partCount == 1)
        {
            return MetisCalls.Partition(graph, partCount, options, kway);
        }

        // Without a limit, Parallel.For can run more calls than there are processors. That is no faster, and
        // every call needs its own memory.
        parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = parallelOptions is { MaxDegreeOfParallelism: > 0 and int limit } ? limit : Environment.ProcessorCount,
            CancellationToken = parallelOptions?.CancellationToken ?? default,
            TaskScheduler = parallelOptions?.TaskScheduler,
        };

        double[] tolerances = GetTolerances(options, graph.ConstraintCount, kway);
        var gate = new object();
        GraphPartition? best = null;
        (double Excess, long Objective, int Index) bestRank = default;
        try
        {
            Parallel.For(0, seedCount, parallelOptions, i =>
            {
                var partition = MetisCalls.Partition(graph, partCount, options with { Seed = unchecked(firstSeed + i) }, kway);

                // The index makes the result independent of which call finishes first.
                var rank = (GetExcess(graph, partition, options.TargetPartWeights, tolerances), partition.ObjectiveValue, i);
                lock (gate)
                {
                    if (best is null || rank.CompareTo(bestRank) < 0)
                    {
                        (best, bestRank) = (partition, rank);
                    }
                }
            });
        }
        catch (AggregateException e)
        {
            // Fail like a single call does.
            ExceptionDispatchInfo.Throw(e.InnerExceptions[0]);
        }

        return best!;
    }

    /// <summary>The largest allowed ratio of a part's weight to its target, for each constraint.</summary>
    private static double[] GetTolerances(PartitionOptions options, int constraintCount, bool kway)
    {
        if (options.ImbalanceTolerances is { } tolerances)
        {
            return [.. tolerances.Select(tolerance => (double)tolerance)];
        }

        int metisDefault = kway ? 30 : constraintCount == 1 ? 1 : 10;
        var result = new double[constraintCount];
        Array.Fill(result, 1 + (options.UFactor ?? metisDefault) / 1000.0);
        return result;
    }

    /// <summary>How far the parts are over the tolerance, as METIS measures it, or 0 when METIS counts them as balanced.</summary>
    private static double GetExcess(MetisGraph graph, GraphPartition partition, IReadOnlyList<float>? targets, double[] tolerances)
    {
        int constraintCount = graph.ConstraintCount;
        var weights = new long[partition.PartCount * constraintCount];
        var totals = new long[constraintCount];
        var parts = partition.Parts;
        for (int v = 0; v < parts.Length; v++)
        {
            for (int c = 0; c < constraintCount; c++)
            {
                long weight = graph.HasVertexWeights ? graph.VertexWeights[v * constraintCount + c] : 1;
                weights[parts[v] * constraintCount + c] += weight;
                totals[c] += weight;
            }
        }

        double excess = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            int c = i % constraintCount;
            double target = (targets?[i] ?? 1.0 / partition.PartCount) * Math.Max(totals[c], 1);
            excess = Math.Max(excess, weights[i] / target - tolerances[c]);
        }

        return excess <= BalanceSlack ? 0 : excess;
    }
}
