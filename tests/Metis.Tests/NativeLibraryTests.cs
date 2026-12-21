using System.Runtime.InteropServices;

namespace Metis.Tests;

public class NativeLibraryTests(ITestOutputHelper output)
{
    [Fact]
    public void NativeLibraryLoadsOnThisPlatform()
    {
        output.WriteLine($"OS: {RuntimeInformation.OSDescription}, process: {RuntimeInformation.ProcessArchitecture}, RID: {RuntimeInformation.RuntimeIdentifier}, .NET {Environment.Version}");

        bool loaded = NativeLibrary.TryLoad("metis", typeof(MetisNative).Assembly, null, out IntPtr handle);

        Assert.True(loaded, "The native METIS library should be found next to the app or in the package's runtimes folder.");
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
    public void ManagedAssemblyNameDoesNotCollideWithNativeLibrary()
    {
        // Windows file names ignore case, and RID-specific publishes put both files in one folder.
        string managed = Path.GetFileName(typeof(MetisGraph).Assembly.Location);
        string[] native = ["metis.dll", "libmetis.so", "libmetis.dylib"];

        Assert.DoesNotContain(managed, native, StringComparer.OrdinalIgnoreCase);
    }

#if METIS_PACKAGE_TEST
    [Fact]
    public void PackageSuppliesNativeLibraryForThisRid()
    {
        // In package mode the native library must come from the package's runtimes/<rid>/native folder.
        string os = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
        string arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        string file = OperatingSystem.IsWindows() ? "metis.dll" : OperatingSystem.IsMacOS() ? "libmetis.dylib" : "libmetis.so";
        string expected = Path.Combine(AppContext.BaseDirectory, "runtimes", $"{os}-{arch}", "native", file);
        output.WriteLine($"Expecting {expected}");

        Assert.True(File.Exists(expected), $"{expected} should have been restored from the Metis package.");
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, file)), "A project-build copy of the native library should not be next to the tests.");
    }
#endif
}
