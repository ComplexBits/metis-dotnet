using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Metis;

// The same functions as in MetisNative.Mesh.cs, for the 64-bit library.
public static unsafe partial class MetisNative
{
    /// <summary>
    /// Partitions the elements of a mesh by partitioning its dual graph, in which two elements are neighbours
    /// when they share enough nodes, and then assigns the nodes to the same parts (<c>METIS_PartMeshDual</c>),
    /// with 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="PartMeshDual(int*, int*, int*, int*, int*, int*, int*, int*, float*, int*, int*, int*, int*)" path="/param|/returns|/remarks"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_PartMeshDual")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartMeshDual(
        long* ne, long* nn, long* eptr, long* eind, long* vwgt, long* vsize, long* ncommon,
        long* nparts, float* tpwgts, long* options, long* objval, long* epart, long* npart);

    /// <summary>
    /// Partitions the nodes of a mesh by partitioning its nodal graph, in which two nodes are neighbours when an
    /// element has both, and then assigns the elements to the same parts (<c>METIS_PartMeshNodal</c>), with
    /// 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="PartMeshNodal(int*, int*, int*, int*, int*, int*, int*, float*, int*, int*, int*, int*)" path="/param|/returns|/remarks"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_PartMeshNodal")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus PartMeshNodal(
        long* ne, long* nn, long* eptr, long* eind, long* vwgt, long* vsize,
        long* nparts, float* tpwgts, long* options, long* objval, long* epart, long* npart);

    /// <summary>
    /// Builds the dual graph of a mesh, in which two elements are neighbours when they share enough nodes
    /// (<c>METIS_MeshToDual</c>), with 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="MeshToDual(int*, int*, int*, int*, int*, int*, int**, int**)" path="/param|/returns"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_MeshToDual")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus MeshToDual(
        long* ne, long* nn, long* eptr, long* eind, long* ncommon, long* numflag, long** xadj, long** adjncy);

    /// <summary>
    /// Builds the nodal graph of a mesh, in which two nodes are neighbours when an element has both
    /// (<c>METIS_MeshToNodal</c>), with 64-bit integers.
    /// </summary>
    /// <inheritdoc cref="MeshToNodal(int*, int*, int*, int*, int*, int**, int**)" path="/param|/returns"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_MeshToNodal")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus MeshToNodal(
        long* ne, long* nn, long* eptr, long* eind, long* numflag, long** xadj, long** adjncy);

    /// <summary>
    /// Releases an array that <see cref="MeshToDual(long*, long*, long*, long*, long*, long*, long**, long**)"/> or
    /// <see cref="MeshToNodal(long*, long*, long*, long*, long*, long**, long**)"/> allocated (<c>METIS_Free</c>).
    /// </summary>
    /// <inheritdoc cref="Free(int*)" path="/param|/returns|/remarks"/>
    [LibraryImport(LibraryName64, EntryPoint = "METIS_Free")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial MetisStatus Free(long* ptr);

    /// <summary>
    /// Partitions the elements of a mesh by partitioning its dual graph, in which two elements are neighbours
    /// when they share enough nodes, and then assigns the nodes to the same parts
    /// (<c>METIS_PartMeshDual</c>), with 64-bit integers, after checking every buffer.
    /// </summary>
    /// <inheritdoc cref="PartMeshDual(int, ReadOnlySpan{int}, ReadOnlySpan{int}, int, int, Span{int}, Span{int}, out int, ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{float}, ReadOnlySpan{int})" path="/param|/returns|/remarks"/>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, <paramref name="eptr"/> is invalid, an element has a node that does not exist or
    /// fewer than two nodes, a weight or size is negative, <see cref="MetisOption.Numbering"/> is not 0 or 1, or
    /// the weights do not fit in a 64-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nn"/> is negative, or <paramref name="ncommon"/> or <paramref name="nparts"/> is less than 1.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus PartMeshDual(
        int nn, ReadOnlySpan<long> eptr, ReadOnlySpan<long> eind, int ncommon, int nparts,
        Span<long> epart, Span<long> npart, out long objval,
        ReadOnlySpan<long> vwgt = default, ReadOnlySpan<long> vsize = default,
        ReadOnlySpan<float> tpwgts = default, ReadOnlySpan<long> options = default)
        => PartMesh(dual: true, nn, eptr, eind, ncommon, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options, meshIsValid: false);

    /// <summary>
    /// Partitions the nodes of a mesh by partitioning its nodal graph, in which two nodes are neighbours when an
    /// element has both, and then assigns the elements to the same parts (<c>METIS_PartMeshNodal</c>), with
    /// 64-bit integers, after checking every buffer.
    /// </summary>
    /// <inheritdoc cref="PartMeshNodal(int, ReadOnlySpan{int}, ReadOnlySpan{int}, int, Span{int}, Span{int}, out int, ReadOnlySpan{int}, ReadOnlySpan{int}, ReadOnlySpan{float}, ReadOnlySpan{int})" path="/param|/returns|/remarks"/>
    /// <exception cref="ArgumentException">
    /// A buffer is too short, <paramref name="eptr"/> is invalid, an element has a node that does not exist, a
    /// weight or size is negative, <see cref="MetisOption.Numbering"/> is not 0 or 1, or the weights do not fit in
    /// a 64-bit <c>idx_t</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nn"/> is negative, or <paramref name="nparts"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus PartMeshNodal(
        int nn, ReadOnlySpan<long> eptr, ReadOnlySpan<long> eind, int nparts,
        Span<long> epart, Span<long> npart, out long objval,
        ReadOnlySpan<long> vwgt = default, ReadOnlySpan<long> vsize = default,
        ReadOnlySpan<float> tpwgts = default, ReadOnlySpan<long> options = default)
        => PartMesh(dual: false, nn, eptr, eind, ncommon: 1, nparts, epart, npart, out objval, vwgt, vsize, tpwgts, options, meshIsValid: false);

    /// <summary>
    /// Builds the dual graph of a mesh, in which two elements are neighbours when they share enough nodes
    /// (<c>METIS_MeshToDual</c>), with 64-bit integers, after checking every buffer.
    /// </summary>
    /// <inheritdoc cref="MeshToDual(int, ReadOnlySpan{int}, ReadOnlySpan{int}, int, out int[], out int[], int)" path="/param|/returns|/remarks"/>
    /// <exception cref="ArgumentException">
    /// <paramref name="eind"/> is too short, <paramref name="eptr"/> is invalid, an element has a node that does
    /// not exist or fewer than two nodes, or the graph is too large for a .NET array.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="nn"/> is negative, <paramref name="ncommon"/> is less than 1, or
    /// <paramref name="numflag"/> is not 0 or 1.
    /// </exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus MeshToDual(
        int nn, ReadOnlySpan<long> eptr, ReadOnlySpan<long> eind, int ncommon,
        out long[] xadj, out long[] adjncy, int numflag = 0)
        => MeshToGraph(dual: true, nn, eptr, eind, ncommon, out xadj, out adjncy, numflag, meshIsValid: false);

    /// <summary>
    /// Builds the nodal graph of a mesh, in which two nodes are neighbours when an element has both
    /// (<c>METIS_MeshToNodal</c>), with 64-bit integers, after checking every buffer.
    /// </summary>
    /// <inheritdoc cref="MeshToNodal(int, ReadOnlySpan{int}, ReadOnlySpan{int}, out int[], out int[], int)" path="/param|/returns|/remarks"/>
    /// <exception cref="ArgumentException">
    /// <paramref name="eind"/> is too short, <paramref name="eptr"/> is invalid, an element has a node that does
    /// not exist, or the graph is too large for a .NET array.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nn"/> is negative, or <paramref name="numflag"/> is not 0 or 1.</exception>
    /// <exception cref="InvalidOperationException">The loaded native library is another METIS version, or not built with a 64-bit <c>idx_t</c>.</exception>
    /// <exception cref="DllNotFoundException">The native METIS library could not be loaded.</exception>
    public static MetisStatus MeshToNodal(
        int nn, ReadOnlySpan<long> eptr, ReadOnlySpan<long> eind,
        out long[] xadj, out long[] adjncy, int numflag = 0)
        => MeshToGraph(dual: false, nn, eptr, eind, ncommon: 1, out xadj, out adjncy, numflag, meshIsValid: false);
}
