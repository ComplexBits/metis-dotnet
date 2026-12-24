using System;

namespace Metis;

/// <summary>Values for <see cref="MetisOption.PType"/> (<c>mptype_et</c>).</summary>
public enum MetisPartitionType
{
    /// <summary>Multilevel recursive bisection (<c>METIS_PTYPE_RB</c>).</summary>
    Rb = 0,

    /// <summary>Multilevel k-way partitioning (<c>METIS_PTYPE_KWAY</c>).</summary>
    Kway = 1,
}

/// <summary>Values for <see cref="MetisOption.ObjType"/> (<c>mobjtype_et</c>).</summary>
public enum MetisObjective
{
    /// <summary>Minimize the edge cut (<c>METIS_OBJTYPE_CUT</c>).</summary>
    Cut = 0,

    /// <summary>Minimize the total communication volume (<c>METIS_OBJTYPE_VOL</c>).</summary>
    Vol = 1,

    /// <summary>Node-based objective, used for ordering (<c>METIS_OBJTYPE_NODE</c>).</summary>
    Node = 2,
}

/// <summary>Values for <see cref="MetisOption.CType"/> (<c>mctype_et</c>).</summary>
public enum MetisCoarsening
{
    /// <summary>Random matching (<c>METIS_CTYPE_RM</c>).</summary>
    Rm = 0,

    /// <summary>Sorted heavy-edge matching (<c>METIS_CTYPE_SHEM</c>).</summary>
    Shem = 1,
}

/// <summary>Values for <see cref="MetisOption.IPType"/> (<c>miptype_et</c>).</summary>
public enum MetisInitialPartitioning
{
    /// <summary>Greedy region growing (<c>METIS_IPTYPE_GROW</c>).</summary>
    Grow = 0,

    /// <summary>Random bisection followed by refinement (<c>METIS_IPTYPE_RANDOM</c>).</summary>
    Random = 1,

    /// <summary>Separator derived from an edge cut (<c>METIS_IPTYPE_EDGE</c>).</summary>
    Edge = 2,

    /// <summary>Greedy node-based separator growing (<c>METIS_IPTYPE_NODE</c>).</summary>
    Node = 3,

    /// <summary>Recursive bisection with METIS itself (<c>METIS_IPTYPE_METISRB</c>).</summary>
    MetisRb = 4,
}

/// <summary>Values for <see cref="MetisOption.RType"/> (<c>mrtype_et</c>).</summary>
public enum MetisRefinement
{
    /// <summary>FM-based cut refinement (<c>METIS_RTYPE_FM</c>).</summary>
    Fm = 0,

    /// <summary>Greedy cut and volume refinement (<c>METIS_RTYPE_GREEDY</c>).</summary>
    Greedy = 1,

    /// <summary>Two-sided node FM refinement (<c>METIS_RTYPE_SEP2SIDED</c>).</summary>
    Sep2Sided = 2,

    /// <summary>One-sided node FM refinement (<c>METIS_RTYPE_SEP1SIDED</c>).</summary>
    Sep1Sided = 3,
}

/// <summary>Values for <see cref="MetisOption.RandomGenerator"/>.</summary>
/// <remarks>
/// <para>
/// METIS normally uses the random numbers of the C library it was built with, so its results differ between
/// platforms. This package has its own generator instead. The other values give the random numbers of other
/// METIS builds, on every platform, to reproduce the results of those builds.
/// </para>
/// <para>
/// The results are the same as those of METIS 5.2.1 and of later development versions with a 32-bit
/// <c>idx_t</c>, for the same graph, with the neighbours in the same order, and the same options. They are not
/// always the same when the other build uses fused multiply-add instructions, which arm64 builds and builds
/// with <c>-march=native</c> normally do. METIS 5.1.0 uses other algorithms, so its results are different.
/// </para>
/// </remarks>
public enum MetisRandomGenerator
{
    /// <summary>The default of this package.</summary>
    SplitMix64 = 0,

    /// <summary>The C library of most Linux distributions, for METIS built on Linux.</summary>
    Glibc = 1,

    /// <summary>
    /// The C library of Windows, for METIS built on Windows. It has only 32768 different numbers, so METIS
    /// makes poor random choices in graphs with more vertices than that.
    /// </summary>
    WindowsCrt = 2,

    /// <summary>
    /// The generator in GKlib, the Karypis Lab's helper library, for METIS built with a GKlib that has the
    /// build option <c>GKRAND</c>.
    /// </summary>
    GKlib = 3,
}

/// <summary>Flags for <see cref="MetisOption.DbgLvl"/> (<c>mdbglvl_et</c>).</summary>
[Flags]
public enum MetisDebugLevel
{
    /// <summary>No diagnostic output.</summary>
    None = 0,

    /// <summary>Various diagnostic messages (<c>METIS_DBG_INFO</c>).</summary>
    Info = 1,

    /// <summary>Timing analysis (<c>METIS_DBG_TIME</c>).</summary>
    Time = 2,

    /// <summary>Coarsening progress (<c>METIS_DBG_COARSEN</c>).</summary>
    Coarsen = 4,

    /// <summary>Refinement progress (<c>METIS_DBG_REFINE</c>).</summary>
    Refine = 8,

    /// <summary>Initial partitioning information (<c>METIS_DBG_IPART</c>).</summary>
    IPart = 16,

    /// <summary>Vertex moves during refinement (<c>METIS_DBG_MOVEINFO</c>).</summary>
    MoveInfo = 32,

    /// <summary>Vertex moves during separator refinement (<c>METIS_DBG_SEPINFO</c>).</summary>
    SepInfo = 64,

    /// <summary>Minimization of subdomain connectivity (<c>METIS_DBG_CONNINFO</c>).</summary>
    ConnInfo = 128,

    /// <summary>Elimination of connected components (<c>METIS_DBG_CONTIGINFO</c>).</summary>
    ContigInfo = 256,

    /// <summary>Workspace allocation (<c>METIS_DBG_MEMORY</c>).</summary>
    Memory = 2048,
}
