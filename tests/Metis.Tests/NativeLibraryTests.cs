using System.Runtime.InteropServices;

namespace Metis.Tests;

public class NativeLibraryTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(MetisNative.LibraryName)]
    [InlineData(MetisNative.LibraryName64)]
    public void NativeLibraryLoadsOnThisPlatform(string library)
    {
        output.WriteLine($"OS: {RuntimeInformation.OSDescription}, process: {RuntimeInformation.ProcessArchitecture}, RID: {RuntimeInformation.RuntimeIdentifier}, .NET {Environment.Version}");

        bool loaded = NativeLibrary.TryLoad(library, typeof(MetisNative).Assembly, null, out IntPtr handle);

        Assert.True(loaded, $"The native library {library} should be found next to the app or in the package's runtimes folder.");
        Assert.True(NativeLibrary.TryGetExport(handle, "METIS_PartGraphKway", out _));
        Assert.True(NativeLibrary.TryGetExport(handle, "METIS_PartGraphRecursive", out _));
        Assert.True(NativeLibrary.TryGetExport(handle, "METIS_NodeND", out _));
        Assert.True(NativeLibrary.TryGetExport(handle, "METIS_SetDefaultOptions", out _));
    }

    [Fact]
    public unsafe void RawBindingsPartitionManualExample()
    {
        // The example from the METIS manual, called through the low-level bindings exactly as from C.
        int[] xadj = TestGraphs.ManualXadj;
        int[] adjncy = TestGraphs.ManualAdjncy;
        int nvtxs = 15, ncon = 1, nparts = 2, edgecut = 0;
        var part = new int[nvtxs];
        var options = new int[MetisNative.NOptions];

        MetisStatus status;
        fixed (int* o = options)
        {
            Assert.Equal(MetisStatus.Ok, MetisNative.SetDefaultOptions(o));
        }

        options[(int)MetisOption.Numbering] = 0;
        fixed (int* x = xadj)
        fixed (int* a = adjncy)
        fixed (int* o = options)
        fixed (int* p = part)
        {
            status = MetisNative.PartGraphKway(&nvtxs, &ncon, x, a, null, null, null, &nparts, null, null, o, &edgecut, p);
        }

        Assert.Equal(MetisStatus.Ok, status);
        Assert.All(part, p => Assert.InRange(p, 0, 1));
        Assert.Equal(MetisGraph.FromCsr(xadj, adjncy).ComputeEdgeCut(part), edgecut);
    }

    [Fact]
    public unsafe void RawBindingsPartitionManualExampleWith64BitIntegers()
    {
        long[] xadj = [.. TestGraphs.ManualXadj];
        long[] adjncy = [.. TestGraphs.ManualAdjncy];
        long nvtxs = 15, ncon = 1, nparts = 2, edgecut = 0;
        long[] part = new long[nvtxs], perm = new long[nvtxs], iperm = new long[nvtxs];
        long* options = stackalloc long[MetisNative.NOptions];

        Assert.Equal(MetisStatus.Ok, MetisNative.SetDefaultOptions(options));
        fixed (long* x = xadj, a = adjncy, p = part, order = perm, inverse = iperm)
        {
            Assert.Equal(MetisStatus.Ok, MetisNative.PartGraphKway(&nvtxs, &ncon, x, a, null, null, null, &nparts, null, null, options, &edgecut, p));
            Assert.Equal(TestGraphs.Manual.ComputeEdgeCut([.. part.Select(v => (int)v)]), edgecut);

            Assert.Equal(MetisStatus.Ok, MetisNative.PartGraphRecursive(&nvtxs, &ncon, x, a, null, null, null, &nparts, null, null, options, &edgecut, p));
            Assert.Equal(TestGraphs.Manual.ComputeEdgeCut([.. part.Select(v => (int)v)]), edgecut);

            Assert.Equal(MetisStatus.Ok, MetisNative.NodeND(&nvtxs, x, a, null, options, order, inverse));
            Assert.Equal(Enumerable.Range(0, 15).Select(v => (long)v), perm.Order());
        }
    }

    [Fact]
    public unsafe void RawBindingsHandleMeshes()
    {
        // Two triangles that share the side 1-2.
        int[] eptr = [0, 3, 6], eind = [0, 1, 2, 2, 1, 3], epart = new int[2], npart = new int[4];
        int ne = 2, nn = 4, ncommon = 2, numflag = 0, nparts = 2, objval = 0;
        int* xadj, adjncy;
        fixed (int* pEptr = eptr, pEind = eind, pEpart = epart, pNpart = npart)
        {
            Assert.Equal(MetisStatus.Ok, MetisNative.MeshToDual(&ne, &nn, pEptr, pEind, &ncommon, &numflag, &xadj, &adjncy));
            Assert.Equal([0, 1, 2], new ReadOnlySpan<int>(xadj, 3).ToArray());
            Assert.Equal([1, 0], new ReadOnlySpan<int>(adjncy, 2).ToArray());
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(xadj));
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(adjncy));

            Assert.Equal(MetisStatus.Ok, MetisNative.MeshToNodal(&ne, &nn, pEptr, pEind, &numflag, &xadj, &adjncy));
            Assert.Equal([0, 2, 5, 8, 10], new ReadOnlySpan<int>(xadj, 5).ToArray());
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(xadj));
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(adjncy));

            Assert.Equal(MetisStatus.Ok, MetisNative.PartMeshDual(&ne, &nn, pEptr, pEind, null, null, &ncommon, &nparts, null, null, &objval, pEpart, pNpart));
            Assert.Equal([0, 1], epart.Order());
            Assert.Equal(1, objval);

            Assert.Equal(MetisStatus.Ok, MetisNative.PartMeshNodal(&ne, &nn, pEptr, pEind, null, null, &nparts, null, null, &objval, pEpart, pNpart));
            Assert.Equal([0, 1], npart.Distinct().Order());
        }
    }

    [Fact]
    public unsafe void RawBindingsHandleMeshesWith64BitIntegers()
    {
        long[] eptr = [0, 3, 6], eind = [0, 1, 2, 2, 1, 3], epart = new long[2], npart = new long[4];
        long ne = 2, nn = 4, ncommon = 2, numflag = 0, nparts = 2, objval = 0;
        long* xadj, adjncy;
        fixed (long* pEptr = eptr, pEind = eind, pEpart = epart, pNpart = npart)
        {
            Assert.Equal(MetisStatus.Ok, MetisNative.MeshToDual(&ne, &nn, pEptr, pEind, &ncommon, &numflag, &xadj, &adjncy));
            Assert.Equal([0, 1, 2], new ReadOnlySpan<long>(xadj, 3).ToArray());
            Assert.Equal([1, 0], new ReadOnlySpan<long>(adjncy, 2).ToArray());
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(xadj));
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(adjncy));

            Assert.Equal(MetisStatus.Ok, MetisNative.MeshToNodal(&ne, &nn, pEptr, pEind, &numflag, &xadj, &adjncy));
            Assert.Equal([0, 2, 5, 8, 10], new ReadOnlySpan<long>(xadj, 5).ToArray());
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(xadj));
            Assert.Equal(MetisStatus.Ok, MetisNative.Free(adjncy));

            Assert.Equal(MetisStatus.Ok, MetisNative.PartMeshDual(&ne, &nn, pEptr, pEind, null, null, &ncommon, &nparts, null, null, &objval, pEpart, pNpart));
            Assert.Equal([0, 1], epart.Order());
            Assert.Equal(1, objval);

            Assert.Equal(MetisStatus.Ok, MetisNative.PartMeshNodal(&ne, &nn, pEptr, pEind, null, null, &nparts, null, null, &objval, pEpart, pNpart));
            Assert.Equal([0, 1], npart.Distinct().Order());
        }
    }

    [Fact]
    public void ManagedAssemblyNameDoesNotCollideWithNativeLibrary()
    {
        // Windows file names ignore case, and RID-specific publishes put both files in one folder.
        string managed = Path.GetFileName(typeof(MetisGraph).Assembly.Location);
        string[] native = ["metis.dll", "metis64.dll", "libmetis.so", "libmetis64.so", "libmetis.dylib", "libmetis64.dylib"];

        Assert.DoesNotContain(managed, native, StringComparer.OrdinalIgnoreCase);
    }

#if METIS_PACKAGE_TEST
    [Theory]
    [InlineData(MetisNative.LibraryName)]
    [InlineData(MetisNative.LibraryName64)]
    public void PackageSuppliesNativeLibraryForThisRid(string library)
    {
        // In package mode the native library must come from the package's runtimes/<rid>/native folder.
        string os = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
        string arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        string file = OperatingSystem.IsWindows() ? $"{library}.dll" : OperatingSystem.IsMacOS() ? $"lib{library}.dylib" : $"lib{library}.so";
        string expected = Path.Combine(AppContext.BaseDirectory, "runtimes", $"{os}-{arch}", "native", file);
        output.WriteLine($"Expecting {expected}");

        Assert.True(File.Exists(expected), $"{expected} should have been restored from the Metis package.");
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, file)), "A project-build copy of the native library should not be next to the tests.");
    }
#endif
}
