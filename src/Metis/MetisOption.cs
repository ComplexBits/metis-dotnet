namespace Metis;

/// <summary>
/// Slots of the METIS options array (<c>moptions_et</c> in <c>metis.h</c>, METIS 5.2.1).
/// Use a value as an index into an options array of <see cref="MetisNative.NOptions"/> elements
/// that was filled by <see cref="MetisNative.SetDefaultOptions(System.Span{int})"/>.
/// </summary>
/// <remarks>
/// The slot numbers match METIS 5.2.1 and differ from METIS 5.1.0, which has no
/// <see cref="NIParts"/>, <see cref="OnDisk"/>, <see cref="DropEdges"/>, <see cref="TwoHop"/>
/// or <see cref="Fast"/> slots.
/// </remarks>
public enum MetisOption
{
    /// <summary>Partitioning method, a <see cref="MetisPartitionType"/> (<c>METIS_OPTION_PTYPE</c>).</summary>
    PType = 0,

    /// <summary>Objective to minimize, a <see cref="MetisObjective"/> (<c>METIS_OPTION_OBJTYPE</c>).</summary>
    ObjType = 1,

    /// <summary>Coarsening scheme, a <see cref="MetisCoarsening"/> (<c>METIS_OPTION_CTYPE</c>).</summary>
    CType = 2,

    /// <summary>Initial partitioning algorithm, a <see cref="MetisInitialPartitioning"/> (<c>METIS_OPTION_IPTYPE</c>).</summary>
    IPType = 3,

    /// <summary>Refinement algorithm, a <see cref="MetisRefinement"/> (<c>METIS_OPTION_RTYPE</c>).</summary>
    RType = 4,

    /// <summary>Diagnostic output, a combination of <see cref="MetisDebugLevel"/> flags (<c>METIS_OPTION_DBGLVL</c>).</summary>
    DbgLvl = 5,

    /// <summary>Number of initial partitions to compute (<c>METIS_OPTION_NIPARTS</c>).</summary>
    NIParts = 6,

    /// <summary>Number of refinement iterations per uncoarsening step (<c>METIS_OPTION_NITER</c>).</summary>
    NIter = 7,

    /// <summary>Number of different partitionings to compute; the best one is returned (<c>METIS_OPTION_NCUTS</c>).</summary>
    NCuts = 8,

    /// <summary>Seed for the random number generator (<c>METIS_OPTION_SEED</c>).</summary>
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

    /// <summary>Prune vertices whose degree exceeds this factor times the average degree when ordering (<c>METIS_OPTION_PFACTOR</c>).</summary>
    PFactor = 15,

    /// <summary>Number of separators computed at each level of nested dissection (<c>METIS_OPTION_NSEPS</c>).</summary>
    NSeps = 16,

    /// <summary>Allowed load imbalance, as x in (1 + x) / 1000 (<c>METIS_OPTION_UFACTOR</c>).</summary>
    UFactor = 17,

    /// <summary>0 for C-style (0-based) or 1 for Fortran-style (1-based) arrays (<c>METIS_OPTION_NUMBERING</c>).</summary>
    Numbering = 18,

    /// <summary>1 to drop light edges while coarsening (<c>METIS_OPTION_DROPEDGES</c>). Partitioning only; ordering ignores it.</summary>
    DropEdges = 19,

    /// <summary>1 to disable two-hop matching while coarsening (<c>METIS_OPTION_NO2HOP</c>).</summary>
    No2Hop = 20,

    /// <summary>Two-hop matching control (<c>METIS_OPTION_TWOHOP</c>).</summary>
    TwoHop = 21,

    /// <summary>Faster, lower-quality partitioning (<c>METIS_OPTION_FAST</c>).</summary>
    Fast = 22,
}
