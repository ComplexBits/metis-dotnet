using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Metis;

// The functions that take a finite element mesh. MetisNative.Mesh.Int64.cs has the same ones for the 64-bit
// library, and MetisNative.Mesh.Shared.cs what the span overloads of both have in common.
public static unsafe partial class MetisNative
{
    /// <summary>
    /// Partitions the elements of a mesh by partitioning its dual graph, in which two elements are neighbours
    /// when they share enough nodes, and then assigns the nodes to the same parts (<c>METIS_PartMeshDual</c>).
    /// </summary>
    /// <param name="ne">Number of elements.</param>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">Where the nodes of each element start in <paramref name="eind"/>, <c>ne + 1</c> elements.</param>
    /// <param name="eind">The nodes of all elements, <c>eptr[ne]</c> elements.</param>
    /// <param name="vwgt">Element weights, <c>ne</c> elements, or <c>NULL</c> for unit weights.</param>
    /// <param name="vsize">Element sizes for communication volume, <c>ne</c> elements, or <c>NULL</c>.</param>
    /// <param name="ncommon">
    /// Number of nodes that two elements must share to be neighbours, for example 2 for triangles, 3 for
    /// tetrahedra and 4 for hexahedra. Elements that share all nodes but one of either of them are always neighbours.
    /// </param>
    /// <param name="nparts">Number of parts.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts</c> elements, or <c>NULL</c> for equal parts.</param>
    /// <param name="options">
    /// Options array of <see cref="NOptions"/> elements, or <c>NULL</c> for defaults.
    /// <see cref="MetisOption.PType"/> chooses between k-way partitioning (the default) and recursive bisection.
    /// </param>
    /// <param name="objval">Receives the edge cut or the communication volume of the dual graph.</param>
    /// <param name="epart">Receives the part of each element, <c>ne</c> elements.</param>
    /// <param name="npart">Receives the part of each node, <c>nn</c> elements, or -2 for a node that no element has.</param>
    /// <returns>The METIS status code. Invalid options give <see cref="MetisStatus.Error"/>.</returns>
    /// <remarks>
    /// With 1-based numbering, METIS changes <paramref name="eptr"/>, <paramref name="eind"/> and
    /// <paramref name="options"/> during the call, and may not change them back when it fails.
    /// </remarks>
    [LibraryImport(LibraryName, EntryPoint = "METIS_PartMeshDual")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartMeshDual(
        int* ne, int* nn, int* eptr, int* eind, int* vwgt, int* vsize, int* ncommon,
        int* nparts, float* tpwgts, int* options, int* objval, int* epart, int* npart);

    /// <summary>
    /// Partitions the nodes of a mesh by partitioning its nodal graph, in which two nodes are neighbours when an
    /// element has both, and then assigns the elements to the same parts (<c>METIS_PartMeshNodal</c>).
    /// </summary>
    /// <param name="ne">Number of elements.</param>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">Where the nodes of each element start in <paramref name="eind"/>, <c>ne + 1</c> elements.</param>
    /// <param name="eind">The nodes of all elements, <c>eptr[ne]</c> elements.</param>
    /// <param name="vwgt">Node weights, <c>nn</c> elements, or <c>NULL</c> for unit weights.</param>
    /// <param name="vsize">Node sizes for communication volume, <c>nn</c> elements, or <c>NULL</c>.</param>
    /// <param name="nparts">Number of parts.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts</c> elements, or <c>NULL</c> for equal parts.</param>
    /// <param name="options">
    /// Options array of <see cref="NOptions"/> elements, or <c>NULL</c> for defaults.
    /// <see cref="MetisOption.PType"/> chooses between k-way partitioning (the default) and recursive bisection.
    /// </param>
    /// <param name="objval">Receives the edge cut or the communication volume of the nodal graph.</param>
    /// <param name="epart">Receives the part of each element, <c>ne</c> elements, or -2 for an element without nodes.</param>
    /// <param name="npart">Receives the part of each node, <c>nn</c> elements.</param>
    /// <returns>The METIS status code. Invalid options give <see cref="MetisStatus.Error"/>.</returns>
    /// <remarks>
    /// With 1-based numbering, METIS changes <paramref name="eptr"/>, <paramref name="eind"/> and
    /// <paramref name="options"/> during the call, and may not change them back when it fails.
    /// </remarks>
    [LibraryImport(LibraryName, EntryPoint = "METIS_PartMeshNodal")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartMeshNodal(
        int* ne, int* nn, int* eptr, int* eind, int* vwgt, int* vsize,
        int* nparts, float* tpwgts, int* options, int* objval, int* epart, int* npart);

    /// <summary>
    /// Builds the dual graph of a mesh, in which two elements are neighbours when they share enough nodes
    /// (<c>METIS_MeshToDual</c>).
    /// </summary>
    /// <param name="ne">Number of elements.</param>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">Where the nodes of each element start in <paramref name="eind"/>, <c>ne + 1</c> elements.</param>
    /// <param name="eind">The nodes of all elements, <c>eptr[ne]</c> elements.</param>
    /// <param name="ncommon">
    /// Number of nodes that two elements must share to be neighbours, for example 2 for triangles, 3 for
    /// tetrahedra and 4 for hexahedra. Elements that share all nodes but one of either of them are always neighbours.
    /// </param>
    /// <param name="numflag">0 for C-style (0-based) or 1 for Fortran-style (1-based) arrays.</param>
    /// <param name="xadj">Receives the CSR row offsets, <c>ne + 1</c> elements. Release them with <c>Free</c>.</param>
    /// <param name="adjncy">Receives the CSR adjacency lists. Release them with <c>Free</c>.</param>
    /// <returns>The METIS status code.</returns>
    [LibraryImport(LibraryName, EntryPoint = "METIS_MeshToDual")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus MeshToDual(
        int* ne, int* nn, int* eptr, int* eind, int* ncommon, int* numflag, int** xadj, int** adjncy);

    /// <summary>
    /// Builds the nodal graph of a mesh, in which two nodes are neighbours when an element has both
    /// (<c>METIS_MeshToNodal</c>).
    /// </summary>
    /// <param name="ne">Number of elements.</param>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">Where the nodes of each element start in <paramref name="eind"/>, <c>ne + 1</c> elements.</param>
    /// <param name="eind">The nodes of all elements, <c>eptr[ne]</c> elements.</param>
    /// <param name="numflag">0 for C-style (0-based) or 1 for Fortran-style (1-based) arrays.</param>
    /// <param name="xadj">Receives the CSR row offsets, <c>nn + 1</c> elements. Release them with <c>Free</c>.</param>
    /// <param name="adjncy">Receives the CSR adjacency lists. Release them with <c>Free</c>.</param>
    /// <returns>The METIS status code.</returns>
    [LibraryImport(LibraryName, EntryPoint = "METIS_MeshToNodal")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus MeshToNodal(
        int* ne, int* nn, int* eptr, int* eind, int* numflag, int** xadj, int** adjncy);

    /// <summary>
    /// Releases an array that <see cref="MeshToDual(int*, int*, int*, int*, int*, int*, int**, int**)"/> or
    /// <see cref="MeshToNodal(int*, int*, int*, int*, int*, int**, int**)"/> allocated (<c>METIS_Free</c>).
    /// </summary>
    /// <param name="ptr">The array, or <c>NULL</c>.</param>
    /// <returns>The METIS status code, always <see cref="MetisStatus.Ok"/>.</returns>
    /// <remarks>
    /// An array has to go back to the library that allocated it, so <see cref="int"/> arrays go to
    /// <c>metis</c> and <see cref="long"/> arrays to <c>metis64</c>.
    /// </remarks>
    [LibraryImport(LibraryName, EntryPoint = "METIS_Free")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus Free(int* ptr);

    /// <summary>
    /// Partitions the elements of a mesh by partitioning its dual graph, in which two elements are neighbours
    /// when they share enough nodes, and then assigns the nodes to the same parts
    /// (<c>METIS_PartMeshDual</c>), after checking every buffer.
    /// </summary>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">
    /// Where the nodes of each element start in <paramref name="eind"/>; the number of elements <c>ne</c> is
    /// <c>eptr.Length - 1</c>.
    /// </param>
    /// <param name="eind">The nodes of all elements, at least <c>eptr[ne]</c> elements.</param>
    /// <param name="ncommon">
    /// Number of nodes that two elements must share to be neighbours, at least 1: for example 2 for triangles,
    /// 3 for tetrahedra and 4 for hexahedra. Elements that share all nodes but one of either of them are always neighbours.
    /// </param>
    /// <param name="nparts">Number of parts, at least 1.</param>
    /// <param name="epart">Receives the part of each element, at least <c>ne</c> elements.</param>
    /// <param name="npart">
    /// Receives the part of each node, at least <paramref name="nn"/> elements. A node that no element has gets
    /// -2, or -1 with 1-based numbering.
    /// </param>
    /// <param name="objval">Receives the edge cut or the communication volume of the dual graph.</param>
    /// <param name="vwgt">Element weights, <c>ne</c> elements, or empty for unit weights.</param>
    /// <param name="vsize">Element sizes for communication volume, <c>ne</c> elements, or empty.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts</c> elements, or empty for equal parts.</param>
    /// <param name="options">
    /// Options array of <see cref="NOptions"/> elements, or empty for defaults. <see cref="MetisOption.PType"/>
    /// chooses between k-way partitioning (the default) and recursive bisection.
    /// </param>
    /// <returns>The METIS status code. Invalid options give <see cref="MetisStatus.Error"/>.</returns>
    /// <remarks>
    /// With 1-based numbering, this works on a 0-based copy of the mesh. A mesh without elements returns
    /// <see cref="MetisStatus.Ok"/> without calling METIS, because METIS cannot handle one.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, <paramref name="eptr"/> is invalid, an element has a node that does not exist or
    /// fewer than two nodes, a weight or size is negative, <see cref="MetisOption.Numbering"/> is not 0 or 1, or
    /// the weights or the edges of the dual graph do not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nn"/> is negative, or <paramref name="ncommon"/> or <paramref name="nparts"/> is less than 1.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus PartMeshDual(
        int nn, ReadOnlySpan<int> eptr, ReadOnlySpan<int> eind, int ncommon, int nparts,
        Span<int> epart, Span<int> npart, out int objval,
        ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> vsize = default,
        ReadOnlySpan<float> tpwgts = default, ReadOnlySpan<int> options = default)
        => PartMesh(dual: true, nn, eptr, eind, ncommon, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options, meshIsValid: false);

    /// <summary>
    /// Partitions the nodes of a mesh by partitioning its nodal graph, in which two nodes are neighbours when an
    /// element has both, and then assigns the elements to the same parts (<c>METIS_PartMeshNodal</c>), after
    /// checking every buffer.
    /// </summary>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">
    /// Where the nodes of each element start in <paramref name="eind"/>; the number of elements <c>ne</c> is
    /// <c>eptr.Length - 1</c>.
    /// </param>
    /// <param name="eind">The nodes of all elements, at least <c>eptr[ne]</c> elements.</param>
    /// <param name="nparts">Number of parts, at least 1.</param>
    /// <param name="epart">
    /// Receives the part of each element, at least <c>ne</c> elements. An element without nodes gets -2, or -1
    /// with 1-based numbering.
    /// </param>
    /// <param name="npart">Receives the part of each node, at least <paramref name="nn"/> elements.</param>
    /// <param name="objval">Receives the edge cut or the communication volume of the nodal graph.</param>
    /// <param name="vwgt">Node weights, <paramref name="nn"/> elements, or empty for unit weights.</param>
    /// <param name="vsize">Node sizes for communication volume, <paramref name="nn"/> elements, or empty.</param>
    /// <param name="tpwgts">Target part weights, <c>nparts</c> elements, or empty for equal parts.</param>
    /// <param name="options">
    /// Options array of <see cref="NOptions"/> elements, or empty for defaults. <see cref="MetisOption.PType"/>
    /// chooses between k-way partitioning (the default) and recursive bisection.
    /// </param>
    /// <returns>The METIS status code. Invalid options give <see cref="MetisStatus.Error"/>.</returns>
    /// <remarks>
    /// With 1-based numbering, this works on a 0-based copy of the mesh. A mesh without nodes returns
    /// <see cref="MetisStatus.Ok"/> without calling METIS, because METIS cannot handle one.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, <paramref name="eptr"/> is invalid, an element has a node that does not exist, a
    /// weight or size is negative, <see cref="MetisOption.Numbering"/> is not 0 or 1, or the weights or the
    /// edges of the nodal graph do not fit in a 32-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nn"/> is negative, or <paramref name="nparts"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus PartMeshNodal(
        int nn, ReadOnlySpan<int> eptr, ReadOnlySpan<int> eind, int nparts,
        Span<int> epart, Span<int> npart, out int objval,
        ReadOnlySpan<int> vwgt = default, ReadOnlySpan<int> vsize = default,
        ReadOnlySpan<float> tpwgts = default, ReadOnlySpan<int> options = default)
        => PartMesh(dual: false, nn, eptr, eind, ncommon: 1, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options, meshIsValid: false);

    /// <summary>
    /// Builds the dual graph of a mesh, in which two elements are neighbours when they share enough nodes
    /// (<c>METIS_MeshToDual</c>), after checking every buffer.
    /// </summary>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">
    /// Where the nodes of each element start in <paramref name="eind"/>; the number of elements <c>ne</c> is
    /// <c>eptr.Length - 1</c>.
    /// </param>
    /// <param name="eind">The nodes of all elements, at least <c>eptr[ne]</c> elements.</param>
    /// <param name="ncommon">
    /// Number of nodes that two elements must share to be neighbours, at least 1: for example 2 for triangles,
    /// 3 for tetrahedra and 4 for hexahedra. Elements that share all nodes but one of either of them are always neighbours.
    /// </param>
    /// <param name="xadj">Receives the CSR row offsets, <c>ne + 1</c> elements, or none if METIS fails.</param>
    /// <param name="adjncy">Receives the CSR adjacency lists, or no elements if METIS fails.</param>
    /// <param name="numflag">0 for C-style (0-based) or 1 for Fortran-style (1-based) arrays.</param>
    /// <returns>The METIS status code.</returns>
    /// <remarks>The arrays that METIS allocates are copied and released.</remarks>
    /// <exception cref="ArgumentException">
    /// <paramref name="eind"/> is too short, <paramref name="eptr"/> is invalid, an element has a node that does
    /// not exist or fewer than two nodes, or the graph is too large for a 32-bit <c>idx_t</c> or a .NET array.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nn"/> is negative, <paramref name="ncommon"/> is less than 1, or
    /// <paramref name="numflag"/> is not 0 or 1.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus MeshToDual(
        int nn, ReadOnlySpan<int> eptr, ReadOnlySpan<int> eind, int ncommon,
        out int[] xadj, out int[] adjncy, int numflag = 0)
        => MeshToGraph(dual: true, nn, eptr, eind, ncommon, out xadj, out adjncy, numflag, meshIsValid: false);

    /// <summary>
    /// Builds the nodal graph of a mesh, in which two nodes are neighbours when an element has both
    /// (<c>METIS_MeshToNodal</c>), after checking every buffer.
    /// </summary>
    /// <param name="nn">Number of nodes.</param>
    /// <param name="eptr">
    /// Where the nodes of each element start in <paramref name="eind"/>; the number of elements <c>ne</c> is
    /// <c>eptr.Length - 1</c>.
    /// </param>
    /// <param name="eind">The nodes of all elements, at least <c>eptr[ne]</c> elements.</param>
    /// <param name="xadj">Receives the CSR row offsets, <c>nn + 1</c> elements, or none if METIS fails.</param>
    /// <param name="adjncy">Receives the CSR adjacency lists, or no elements if METIS fails.</param>
    /// <param name="numflag">0 for C-style (0-based) or 1 for Fortran-style (1-based) arrays.</param>
    /// <returns>The METIS status code.</returns>
    /// <remarks>The arrays that METIS allocates are copied and released.</remarks>
    /// <exception cref="ArgumentException">
    /// <paramref name="eind"/> is too short, <paramref name="eptr"/> is invalid, an element has a node that does
    /// not exist, or the graph is too large for a 32-bit <c>idx_t</c> or a .NET array.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nn"/> is negative, or <paramref name="numflag"/> is not 0 or 1.</exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 32-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus MeshToNodal(
        int nn, ReadOnlySpan<int> eptr, ReadOnlySpan<int> eind,
        out int[] xadj, out int[] adjncy, int numflag = 0)
        => MeshToGraph(dual: false, nn, eptr, eind, ncommon: 1, out xadj, out adjncy, numflag, meshIsValid: false);
}
