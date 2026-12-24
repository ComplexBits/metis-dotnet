namespace Metis;

/// <summary>
/// Slots of the METIS options array (<c>moptions_et</c> in <c>metis.h</c>).
/// Use a value as an index into an options array of <see cref="MetisNative.NOptions"/> elements
/// that was filled by <see cref="MetisNative.SetDefaultOptions(System.Span{int})"/>.
/// </summary>
/// <remarks>
/// The slot numbers match the METIS in this package, a development version that came after the 5.2.1
/// release. The 5.2.1 release numbers the slots from 10 on differently, and METIS 5.1.0 those from 6 on.
/// </remarks>
public enum MetisOption
{
    /// <summary>
    /// Partitioning method, a <see cref="MetisPartitionType"/> (<c>METIS_OPTION_PTYPE</c>). Only
    /// <c>PartMeshDual</c> and <c>PartMeshNodal</c> in <see cref="MetisNative"/> use it, and default to
    /// <c>Kway</c>. The other functions have one method each.
    /// </summary>
    PType = 0,

    /// <summary>Objective to minimize, a <see cref="MetisObjective"/> (<c>METIS_OPTION_OBJTYPE</c>).</summary>
    ObjType = 1,

    /// <summary>Coarsening scheme, a <see cref="MetisCoarsening"/> (<c>METIS_OPTION_CTYPE</c>).</summary>
    CType = 2,

    /// <summary>
    /// Initial partitioning algorithm, a <see cref="MetisInitialPartitioning"/> (<c>METIS_OPTION_IPTYPE</c>).
    /// Recursive bisection takes <c>Grow</c> or <c>Random</c>, and ordering takes <c>Edge</c> or <c>Node</c>.
    /// K-way partitioning takes <c>Grow</c> or <c>MetisRb</c>, but gives the same result with both.
    /// </summary>
    IPType = 3,

    /// <summary>
    /// Refinement algorithm, a <see cref="MetisRefinement"/> (<c>METIS_OPTION_RTYPE</c>). Ordering takes
    /// <c>Sep2Sided</c> or <c>Sep1Sided</c>. Partitioning ignores it.
    /// </summary>
    RType = 4,

    /// <summary>Diagnostic output, a combination of <see cref="MetisDebugLevel"/> flags (<c>METIS_OPTION_DBGLVL</c>).</summary>
    DbgLvl = 5,

    /// <summary>Number of initial partitions to compute (<c>METIS_OPTION_NIPARTS</c>).</summary>
    NIParts = 6,

    /// <summary>Number of refinement iterations per uncoarsening step (<c>METIS_OPTION_NITER</c>).</summary>
    NIter = 7,

    /// <summary>Number of different partitionings to compute; the best one is returned (<c>METIS_OPTION_NCUTS</c>).</summary>
    NCuts = 8,

    /// <summary>Seed for the <see cref="RandomGenerator"/> (<c>METIS_OPTION_SEED</c>).</summary>
    Seed = 9,

    /// <summary>Use on-disk storage for coarser graphs (<c>METIS_OPTION_ONDISK</c>).</summary>
    OnDisk = 10,

    /// <summary>1 to also minimize the maximum connectivity of subdomains (<c>METIS_OPTION_MINCONN</c>).</summary>
    MinConn = 11,

    /// <summary>1 to force contiguous partitions (<c>METIS_OPTION_CONTIG</c>).</summary>
    Contig = 12,

    /// <summary>1 to compress vertices with identical adjacency lists when ordering (<c>METIS_OPTION_COMPRESS</c>).</summary>
    Compress = 13,

    /// <summary>1 to order connected components separately (<c>METIS_OPTION_CCORDER</c>).</summary>
    CCOrder = 14,

    /// <summary>
    /// When ordering, prune vertices whose degree exceeds 0.1 × this value × the average degree
    /// (<c>METIS_OPTION_PFACTOR</c>).
    /// </summary>
    PFactor = 15,

    /// <summary>Number of separators computed at each level of nested dissection (<c>METIS_OPTION_NSEPS</c>).</summary>
    NSeps = 16,

    /// <summary>
    /// Allowed load imbalance in thousandths: x lets the heaviest part weigh up to 1 + x / 1000 times the
    /// average (<c>METIS_OPTION_UFACTOR</c>).
    /// </summary>
    UFactor = 17,

    /// <summary>0 for C-style (0-based) or 1 for Fortran-style (1-based) arrays (<c>METIS_OPTION_NUMBERING</c>).</summary>
    Numbering = 18,

    /// <summary>1 to drop light edges while coarsening (<c>METIS_OPTION_DROPEDGES</c>). Partitioning only; ordering ignores it.</summary>
    DropEdges = 19,

    /// <summary>1 to disable two-hop matching while coarsening (<c>METIS_OPTION_NO2HOP</c>).</summary>
    No2Hop = 20,

    /// <summary>Has no effect: METIS defines this slot but never reads it (<c>METIS_OPTION_TWOHOP</c>). Use <see cref="No2Hop"/>.</summary>
    TwoHop = 21,

    /// <summary>Has no effect: METIS defines this slot but never reads it (<c>METIS_OPTION_FAST</c>).</summary>
    Fast = 22,

    /// <summary>
    /// Random number generator, a <see cref="MetisRandomGenerator"/>. METIS itself has no such option. This
    /// package adds it in the last slot, which other builds of METIS ignore.
    /// </summary>
    RandomGenerator = 39,
}
