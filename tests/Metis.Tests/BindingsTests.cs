namespace Metis.Tests;

/// <summary>
/// Tests for the span overloads of <see cref="MetisNative"/>: they must reject inputs that crash or
/// hang METIS before calling it, and pass valid inputs through unchanged.
/// </summary>
public class BindingsTests
{
    private static int[] ManualXadj() => (int[])TestGraphs.ManualXadj.Clone();

    private static int[] ManualAdjncy() => (int[])TestGraphs.ManualAdjncy.Clone();

    private static int[] DefaultOptions()
    {
        var options = new int[MetisNative.NOptions];
        Assert.Equal(MetisStatus.Ok, MetisNative.SetDefaultOptions(options));
        return options;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SpanPartitionOfManualExampleMatchesItsEdgeCut(bool kway)
    {
        var part = new int[15];

        var status = kway
            ? MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out int objval)
            : MetisNative.PartGraphRecursive(ManualXadj(), ManualAdjncy(), 2, part, out objval);

        Assert.Equal(MetisStatus.Ok, status);
        Assert.All(part, p => Assert.InRange(p, 0, 1));
        Assert.Equal(MetisGraph.FromCsr(TestGraphs.ManualXadj, TestGraphs.ManualAdjncy).ComputeEdgeCut(part), objval);
    }

    [Fact]
    public void SpanNodeNDReturnsInversePermutations()
    {
        var perm = new int[15];
        var iperm = new int[15];

        Assert.Equal(MetisStatus.Ok, MetisNative.NodeND(ManualXadj(), ManualAdjncy(), perm, iperm));

        Assert.Equal(TestGraphs.Identity(15), perm.Order().ToArray());
        for (int i = 0; i < 15; i++)
        {
            Assert.Equal(i, iperm[perm[i]]);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneBasedNumberingWorksEndToEnd(bool kway)
    {
        int[] xadj = [.. TestGraphs.ManualXadj.Select(x => x + 1)];
        int[] adjncy = [.. TestGraphs.ManualAdjncy.Select(v => v + 1)];
        var options = DefaultOptions();
        options[(int)MetisOption.Numbering] = 1;
        var part = new int[15];

        var status = kway
            ? MetisNative.PartGraphKway(xadj, adjncy, 2, part, out int objval, options: options)
            : MetisNative.PartGraphRecursive(xadj, adjncy, 2, part, out objval, options: options);

        Assert.Equal(MetisStatus.Ok, status);

        // METIS converts the arrays to 0-based internally and must restore them, and reports 1-based parts.
        Assert.Equal(TestGraphs.ManualXadj.Select(x => x + 1), xadj);
        Assert.Equal(TestGraphs.ManualAdjncy.Select(v => v + 1), adjncy);
        Assert.All(part, p => Assert.InRange(p, 1, 2));
        var zeroBased = part.Select(p => p - 1).ToArray();
        Assert.Equal(MetisGraph.FromCsr(TestGraphs.ManualXadj, TestGraphs.ManualAdjncy).ComputeEdgeCut(zeroBased), objval);

        var perm = new int[15];
        var iperm = new int[15];
        Assert.Equal(MetisStatus.Ok, MetisNative.NodeND(xadj, adjncy, perm, iperm, options: options));
        Assert.Equal(Enumerable.Range(1, 15), perm.Order());
        for (int i = 0; i < 15; i++)
        {
            Assert.Equal(i + 1, iperm[perm[i] - 1]);
        }
    }

    public static TheoryData<int[], int[]> CrashingGraphs => new()
    {
        // Vertex 0 lists itself.
        { new[] { 0, 2, 3 }, new[] { 0, 1, 0 } },
        // The edge 0-1 is stored from vertex 0 only, like one triangle of a matrix pattern.
        { new[] { 0, 1, 1 }, new[] { 1 } },
        // A full symmetric pattern with its diagonal.
        { new[] { 0, 2, 4 }, new[] { 0, 1, 0, 1 } },
    };

    [Theory]
    [MemberData(nameof(CrashingGraphs))]
    public void GraphsThatCrashMetisAreRejectedForPartitioning(int[] xadj, int[] adjncy)
    {
        var part = new int[xadj.Length - 1];

        var kway = Assert.Throws<ArgumentException>(() => MetisNative.PartGraphKway(xadj, adjncy, 2, part, out _));
        var recursive = Assert.Throws<ArgumentException>(() => MetisNative.PartGraphRecursive(xadj, adjncy, 2, part, out _));

        Assert.Equal("adjncy", kway.ParamName);
        Assert.Equal("adjncy", recursive.ParamName);
    }

    [Theory]
    [MemberData(nameof(CrashingGraphs))]
    public void GraphsThatCrashMetisAreRejectedForOrdering(int[] xadj, int[] adjncy)
    {
        int n = xadj.Length - 1;

        var error = Assert.Throws<ArgumentException>(() => MetisNative.NodeND(xadj, adjncy, new int[n], new int[n]));

        Assert.Equal("adjncy", error.ParamName);
    }

    [Fact]
    public void NegativeWeightsAreRejected()
    {
        var part = new int[15];

        var vwgt = Assert.Throws<ArgumentException>(() =>
            MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out _, vwgt: [-1, .. Enumerable.Repeat(1, 14)]));
        var adjwgt = Assert.Throws<ArgumentException>(() =>
            MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out _, adjwgt: [.. Enumerable.Repeat(-1, 44)]));
        var vsize = Assert.Throws<ArgumentException>(() =>
            MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out _, vsize: [-1, .. Enumerable.Repeat(1, 14)]));

        Assert.Equal("vwgt", vwgt.ParamName);
        Assert.Equal("adjwgt", adjwgt.ParamName);
        Assert.Equal("vsize", vsize.ParamName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ZeroEdgeWeightsAreRejected(bool kway)
    {
        // METIS needs edge weights above 0 and reads out of bounds without them.
        int[] weights = [.. Enumerable.Repeat(1, 43), 0];

        var error = Assert.Throws<ArgumentException>(() => kway
            ? MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, new int[15], out _, adjwgt: weights)
            : MetisNative.PartGraphRecursive(ManualXadj(), ManualAdjncy(), 2, new int[15], out _, adjwgt: weights));

        Assert.Equal("adjwgt", error.ParamName);
        Assert.Contains("adjwgt[43] = 0", error.Message);
    }

    [Fact]
    public void ZeroVertexWeightsAndSizesAreAccepted()
    {
        int[] zeroFirst = [0, .. Enumerable.Repeat(1, 14)];

        var status = MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, new int[15], out _, vwgt: zeroFirst, vsize: zeroFirst);

        Assert.Equal(MetisStatus.Ok, status);
    }

    [Fact]
    public void WeightTotalsThatOverflowIdxAreRejected()
    {
        var part = new int[15];

        var vwgt = Assert.Throws<ArgumentException>(() =>
            MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out _, vwgt: [int.MaxValue, .. Enumerable.Repeat(1, 14)]));
        var adjwgt = Assert.Throws<ArgumentException>(() =>
            MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out _, adjwgt: [.. Enumerable.Repeat(int.MaxValue / 2, 44)]));

        Assert.Equal("vwgt", vwgt.ParamName);
        Assert.Equal("adjwgt", adjwgt.ParamName);
    }

    [Fact]
    public void VolumeObjectiveWeightOverflowIsRejected()
    {
        var options = DefaultOptions();
        options[(int)MetisOption.ObjType] = (int)MetisObjective.Vol;
        var part = new int[15];

        var error = Assert.Throws<ArgumentException>(() =>
            MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out _, vsize: [.. Enumerable.Repeat(int.MaxValue / 15, 15)], options: options));

        Assert.Equal("vsize", error.ParamName);
    }

    [Fact]
    public void SizesThatOverflowIdxAreRejected()
    {
        var part = new int[15];

        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), int.MaxValue, part, out _, ncon: 2));

        Assert.Equal("nparts", error.ParamName);
    }

    [Fact]
    public void GraphWithoutVerticesReturnsOkWithoutCallingMetis()
    {
        Assert.Equal(MetisStatus.Ok, MetisNative.PartGraphKway(new int[] { 0 }, Array.Empty<int>(), 2, Array.Empty<int>(), out int kwayCut));
        Assert.Equal(MetisStatus.Ok, MetisNative.PartGraphRecursive(new int[] { 0 }, Array.Empty<int>(), 2, Array.Empty<int>(), out int recursiveCut));
        Assert.Equal(MetisStatus.Ok, MetisNative.NodeND(new int[] { 0 }, Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>()));
        Assert.Equal(0, kwayCut);
        Assert.Equal(0, recursiveCut);
    }

    [Fact]
    public void ShortBuffersAreRejected()
    {
        Assert.Throws<ArgumentException>(() => MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, new int[14], out _));
        Assert.Throws<ArgumentException>(() => MetisNative.NodeND(ManualXadj(), ManualAdjncy(), new int[15], new int[14]));
        Assert.Throws<ArgumentException>(() => MetisNative.SetDefaultOptions(new int[MetisNative.NOptions - 1]));
    }
}
