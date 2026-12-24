namespace Metis;

/// <summary>What METIS minimizes when it partitions a graph.</summary>
public enum PartitionObjective
{
    /// <summary>The total weight of the edges between parts (the default).</summary>
    EdgeCut,

    /// <summary>The total communication volume. Supported by k-way partitioning only.</summary>
    CommunicationVolume,
}

/// <summary>
/// Settings for <see cref="MetisGraph.PartitionKway"/> and <see cref="MetisGraph.PartitionRecursive"/>, and for
/// <see cref="MetisMesh.PartitionDual"/> and <see cref="MetisMesh.PartitionNodal"/>, which use k-way partitioning.
/// Every property left <see langword="null"/> keeps the METIS default.
/// </summary>
public sealed record PartitionOptions
{
    /// <summary>What to minimize. K-way partitioning only.</summary>
    public PartitionObjective? Objective { get; init; }

    /// <summary>
    /// Maximum allowed load imbalance in thousandths (METIS <c>ufactor</c>): 30 lets the heaviest
    /// part weigh up to 1.030 times the average. METIS defaults to 1 for recursive bisection and 30
    /// for k-way partitioning.
    /// </summary>
    public int? UFactor { get; init; }

    /// <summary>Seed for the random number generator, for reproducible results.</summary>
    /// <remarks>
    /// METIS seeds every call, with a fixed default when no seed is given. The native library in this
    /// package keeps its random number state per thread, so results are reproducible even while other
    /// METIS calls run concurrently. The same seed also gives the same result on every platform, except
    /// in rare cases when parts may weigh more than twice their target. Results can change with a new
    /// version of this package. They differ from those of other METIS builds, unless
    /// <see cref="RandomGenerator"/> is set to the generator of that build.
    /// </remarks>
    public int? Seed { get; init; }

    /// <summary>
    /// Random number generator (default <see cref="MetisRandomGenerator.SplitMix64"/>). Set it to reproduce the
    /// results of another METIS build. <see cref="MetisRandomGenerator"/> says when they are the same.
    /// </summary>
    /// <remarks>
    /// The order of the neighbours counts too. <c>MetisGraph.FromCsr</c> keeps it, and the other ways to
    /// create a graph sort the neighbours.
    /// </remarks>
    public MetisRandomGenerator? RandomGenerator { get; init; }

    /// <summary>Number of refinement iterations at each level (METIS <c>niter</c>, default 10).</summary>
    public int? Iterations { get; init; }

    /// <summary>
    /// Number of partitionings to compute; the best one is returned (METIS <c>ncuts</c>, default 1).
    /// </summary>
    /// <remarks>
    /// METIS computes them one after another. <see cref="MetisGraph.PartitionKwayBestOf"/> and
    /// <see cref="MetisGraph.PartitionRecursiveBestOf"/> use several threads.
    /// </remarks>
    public int? Attempts { get; init; }

    /// <summary>Whether each part must be contiguous (METIS <c>contig</c>). K-way partitioning only.</summary>
    public bool? Contiguous { get; init; }

    /// <summary>
    /// Whether to also minimize the maximum number of neighbouring parts (METIS <c>minconn</c>).
    /// K-way partitioning only.
    /// </summary>
    public bool? MinimizeConnectivity { get; init; }

    /// <summary>Coarsening scheme (METIS <c>ctype</c>).</summary>
    public MetisCoarsening? Coarsening { get; init; }

    /// <summary>
    /// Initial partitioning algorithm (METIS <c>iptype</c>): <see cref="MetisInitialPartitioning.Grow"/> or
    /// <see cref="MetisInitialPartitioning.Random"/>. Recursive bisection only, because k-way partitioning
    /// always uses its own algorithm.
    /// </summary>
    public MetisInitialPartitioning? InitialPartitioning { get; init; }

    /// <summary>
    /// Target weight fraction of each part for each constraint (METIS <c>tpwgts</c>), laid out as
    /// <c>part * ConstraintCount + constraint</c>. The fractions for each constraint must add up to 1.
    /// <see langword="null"/> means equal parts.
    /// </summary>
    public IReadOnlyList<float>? TargetPartWeights { get; init; }

    /// <summary>
    /// Allowed load imbalance for each constraint, as a ratio greater than 1 such as 1.05 (METIS
    /// <c>ubvec</c>). One entry per constraint. Takes precedence over <see cref="UFactor"/>. Not supported for
    /// meshes.
    /// </summary>
    public IReadOnlyList<float>? ImbalanceTolerances { get; init; }
}

/// <summary>
/// Settings for <see cref="MetisGraph.ComputeOrdering"/>. Every property left <see langword="null"/>
/// keeps the METIS default.
/// </summary>
public sealed record OrderingOptions
{
    /// <summary>Seed for the random number generator, for reproducible results.</summary>
    /// <remarks>See <see cref="PartitionOptions.Seed"/>.</remarks>
    public int? Seed { get; init; }

    /// <summary>
    /// Random number generator (default <see cref="MetisRandomGenerator.SplitMix64"/>). Set it to reproduce the
    /// results of another METIS build.
    /// </summary>
    /// <remarks>See <see cref="PartitionOptions.RandomGenerator"/>.</remarks>
    public MetisRandomGenerator? RandomGenerator { get; init; }

    /// <summary>Number of refinement iterations at each level (METIS <c>niter</c>, default 10).</summary>
    public int? Iterations { get; init; }

    /// <summary>
    /// Number of separators computed at each level; the best one is used (METIS <c>nseps</c>, default 1).
    /// </summary>
    public int? SeparatorAttempts { get; init; }

    /// <summary>Whether to merge vertices with identical adjacency lists first (METIS <c>compress</c>, default on).</summary>
    public bool? Compress { get; init; }

    /// <summary>Whether to order each connected component separately (METIS <c>ccorder</c>, default off).</summary>
    public bool? OrderComponentsSeparately { get; init; }

    /// <summary>
    /// Removes vertices whose degree exceeds 0.1 × this value × the average degree, and orders them
    /// last (METIS <c>pfactor</c>, default 0, which removes nothing).
    /// </summary>
    public int? PruningFactor { get; init; }

    /// <summary>
    /// Maximum allowed imbalance of the separator sides in thousandths (METIS <c>ufactor</c>, default 200).
    /// </summary>
    public int? UFactor { get; init; }

    /// <summary>Coarsening scheme (METIS <c>ctype</c>).</summary>
    public MetisCoarsening? Coarsening { get; init; }

    /// <summary>Refinement algorithm (METIS <c>rtype</c>): <see cref="MetisRefinement.Sep2Sided"/> or <see cref="MetisRefinement.Sep1Sided"/>.</summary>
    public MetisRefinement? Refinement { get; init; }
}
