using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Metis;

/// <summary>
/// Low-level bindings to the METIS graph partitioning library.
/// </summary>
/// <remarks>
/// <para>
/// Every function has overloads for <see cref="int"/> and <see cref="long"/>. They call two builds of
/// METIS: <c>metis</c> with a 32-bit <c>idx_t</c> and <c>metis64</c> with a 64-bit <c>idx_t</c>. Both
/// use a 32-bit <c>real_t</c> (<see cref="float"/>). Choose <see cref="long"/> when the graph has more
/// than <see cref="int.MaxValue"/> adjacency entries or its weights add up to more than that; otherwise
/// <see cref="int"/> needs less memory.
/// </para>
/// <para>
/// The pointer overloads match the C prototypes in <c>metis.h</c> exactly and do no checking.
/// </para>
/// <para>
/// The span overloads first check everything METIS itself does not, and that would otherwise make it
/// read or write outside the buffers or never return: buffer sizes, the CSR structure (neighbours in
/// range, no self-loops, every edge stored in both directions), vertex weights of at least 0 and edge
/// weights of at least 1 whose totals fit in <c>idx_t</c>, and, once per process, that the loaded
/// library is the METIS version in this package with the right <c>idx_t</c>. They then pin the spans and
/// call the pointer overloads. An empty optional span is passed to METIS as <c>NULL</c>, which selects the
/// METIS default for that input. METIS still checks the option values and reports problems through
/// <see cref="MetisStatus"/>.
/// </para>
/// </remarks>
public static unsafe partial class MetisNative
{
    /// <summary>
    /// The name the 32-bit native library is loaded by: <c>metis.dll</c> on Windows,
    /// <c>libmetis.so</c> on Linux and <c>libmetis.dylib</c> on macOS.
    /// </summary>
    public const string LibraryName = "metis";

    /// <summary>The number of elements in a METIS options array (<c>METIS_NOPTIONS</c>).</summary>
    public const int NOptions = 40;

    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel k-way partitioning
    /// (<c>METIS_PartGraphKway</c>).
    /// </summary>
    /// <param name="nvtxs">Number of vertices.</param>
    /// <param name="ncon">Number of balancing constraints, at least 1.</param>
    /// <param name="xadj">CSR row offsets, <c>nvtxs + 1</c> elements.</param>
    /// <param name="adjncy">CSR adjacency lists, <c>xadj[nvtxs]</c> elements.</param>
    /// <param name="vwgt">Vertex weights, <c>nvtxs * ncon</c> elements, or <c>NULL</c> for unit weights.</param>
    /// <param name="vsize">Vertex sizes for communication volume, <c>nvtxs</c> elements, or <c>NULL</c>.</param>
    /// <param name="adjwgt">Edge weights of at least 1, <c>xadj[nvtxs]</c> elements, or <c>NULL</c> for unit weights.</param>
    /// <param name="nparts">Number of parts.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts * ncon</c> elements, or <c>NULL</c> for equal parts.</param>
    /// <param name="ubvec">Allowed load imbalance per constraint, <c>ncon</c> elements, or <c>NULL</c>.</param>
    /// <param name="options">Options array of <see cref="NOptions"/> elements, or <c>NULL</c> for defaults.</param>
    /// <param name="objval">Receives the edge cut or the communication volume.</param>
    /// <param name="part">Receives the part of each vertex, <c>nvtxs</c> elements.</param>
    /// <returns>The METIS status code.</returns>
    [LibraryImport(LibraryName, EntryPoint = "METIS_PartGraphKway")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartGraphKway(
        int* nvtxs, int* ncon, int* xadj, int* adjncy, int* vwgt, int* vsize, int* adjwgt,
        int* nparts, float* tpwgts, float* ubvec, int* options, int* objval, int* part);

    /// <summary>
    /// Partitions a graph into <paramref name="nparts"/> parts with multilevel recursive bisection
    /// (<c>METIS_PartGraphRecursive</c>).
    /// </summary>
    /// <param name="nvtxs">Number of vertices.</param>
    /// <param name="ncon">Number of balancing constraints, at least 1.</param>
    /// <param name="xadj">CSR row offsets, <c>nvtxs + 1</c> elements.</param>
    /// <param name="adjncy">CSR adjacency lists, <c>xadj[nvtxs]</c> elements.</param>
    /// <param name="vwgt">Vertex weights, <c>nvtxs * ncon</c> elements, or <c>NULL</c> for unit weights.</param>
    /// <param name="vsize">Vertex sizes for communication volume, <c>nvtxs</c> elements, or <c>NULL</c>.</param>
    /// <param name="adjwgt">Edge weights of at least 1, <c>xadj[nvtxs]</c> elements, or <c>NULL</c> for unit weights.</param>
    /// <param name="nparts">Number of parts.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts * ncon</c> elements, or <c>NULL</c> for equal parts.</param>
    /// <param name="ubvec">Allowed load imbalance per constraint, <c>ncon</c> elements, or <c>NULL</c>.</param>
    /// <param name="options">Options array of <see cref="NOptions"/> elements, or <c>NULL</c> for defaults.</param>
    /// <param name="objval">Receives the edge cut.</param>
    /// <param name="part">Receives the part of each vertex, <c>nvtxs</c> elements.</param>
    /// <returns>The METIS status code.</returns>
    [LibraryImport(LibraryName, EntryPoint = "METIS_PartGraphRecursive")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartGraphRecursive(
        int* nvtxs, int* ncon, int* xadj, int* adjncy, int* vwgt, int* vsize, int* adjwgt,
        int* nparts, float* tpwgts, float* ubvec, int* options, int* objval, int* part);

    /// <summary>
    /// Computes a fill-reducing ordering of a sparse matrix's graph with multilevel nested dissection
    /// (<c>METIS_NodeND</c>).
    /// </summary>
    /// <param name="nvtxs">Number of vertices.</param>
    /// <param name="xadj">CSR row offsets, <c>nvtxs + 1</c> elements.</param>
    /// <param name="adjncy">CSR adjacency lists, <c>xadj[nvtxs]</c> elements.</param>
    /// <param name="vwgt">Vertex weights, <c>nvtxs</c> elements, or <c>NULL</c> for unit weights.</param>
    /// <param name="options">Options array of <see cref="NOptions"/> elements, or <c>NULL</c> for defaults.</param>
    /// <param name="perm">Receives the permutation, <c>nvtxs</c> elements.</param>
    /// <param name="iperm">Receives the inverse permutation, <c>nvtxs</c> elements.</param>
    /// <returns>The METIS status code.</returns>
    [LibraryImport(LibraryName, EntryPoint = "METIS_NodeND")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus NodeND(
        int* nvtxs, int* xadj, int* adjncy, int* vwgt, int* options, int* perm, int* iperm);

    /// <summary>
    /// Fills an options array with the METIS defaults, which are all -1 (<c>METIS_SetDefaultOptions</c>).
    /// </summary>
    /// <param name="options">Options array of <see cref="NOptions"/> elements to fill.</param>
    /// <returns>The METIS status code.</returns>
    [LibraryImport(LibraryName, EntryPoint = "METIS_SetDefaultOptions")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus SetDefaultOptions(int* options);
}
