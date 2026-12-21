using System.Numerics;

namespace Metis.Tests;

/// <summary>
/// Tests for the span overloads of <see cref="MetisNative"/>: they must reject inputs that crash or
/// hang METIS before calling it, and pass valid inputs through unchanged. They run for both integer
/// types, so against both native libraries.
/// </summary>
public abstract class BindingsTests<T>
    where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
{
    private readonly NativeCalls<T> _calls;

    private protected BindingsTests(NativeCalls<T> calls) => _calls = calls;

    private protected static T[] ManualXadj() => Values(TestGraphs.ManualXadj);

    private protected static T[] ManualAdjncy() => Values(TestGraphs.ManualAdjncy);

    private protected static T[] Values(params int[] values) => NativeCalls<T>.Convert<int>(values);

    private static int[] ToInt32(T[] values) => [.. values.Select(int.CreateChecked)];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PartitionOfManualExampleMatchesItsEdgeCut(bool kway)
    {
        var part = new T[15];

        var status = _calls.PartGraph(kway, ManualXadj(), ManualAdjncy(), 2, part, out T objval);

        Assert.Equal(MetisStatus.Ok, status);
        Assert.All(ToInt32(part), p => Assert.InRange(p, 0, 1));
        Assert.Equal(TestGraphs.Manual.ComputeEdgeCut(ToInt32(part)), long.CreateChecked(objval));
    }

    [Fact]
    public void NodeNDReturnsInversePermutations()
    {
        var perm = new T[15];
        var iperm = new T[15];

        Assert.Equal(MetisStatus.Ok, _calls.NodeND(ManualXadj(), ManualAdjncy(), perm, iperm));

        Assert.Equal(TestGraphs.Identity(15), ToInt32(perm).Order().ToArray());
        Assert.All(Enumerable.Range(0, 15), i => Assert.Equal(i, ToInt32(iperm)[ToInt32(perm)[i]]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TargetPartWeightsReachMetis(bool kway)
    {
        // The 32-vertex path splits into 8 and 24 vertices only if METIS reads the floats as floats.
        var path = MetisGraph.FromEdges(32, Enumerable.Range(0, 31).Select(i => (i, i + 1)));
        var part = new T[32];

        var status = _calls.PartGraph(kway, Values(path.Xadj.ToArray()), Values(path.Adjacency.ToArray()), 2, part, out _, tpwgts: [0.25f, 0.75f], ubvec: [1.01f]);

        Assert.Equal(MetisStatus.Ok, status);
        Assert.Equal(8, part.Count(p => p == T.Zero));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneBasedNumberingWorksEndToEnd(bool kway)
    {
        T[] xadj = Values([.. TestGraphs.ManualXadj.Select(x => x + 1)]);
        T[] adjncy = Values([.. TestGraphs.ManualAdjncy.Select(v => v + 1)]);
        var options = _calls.DefaultOptions();
        options[(int)MetisOption.Numbering] = T.One;
        var part = new T[15];

        var status = _calls.PartGraph(kway, xadj, adjncy, 2, part, out T objval, options: options);

        Assert.Equal(MetisStatus.Ok, status);

        // METIS converts the arrays to 0-based internally and must restore them, and reports 1-based parts.
        Assert.Equal(TestGraphs.ManualXadj.Select(x => x + 1), ToInt32(xadj));
        Assert.Equal(TestGraphs.ManualAdjncy.Select(v => v + 1), ToInt32(adjncy));
        Assert.All(ToInt32(part), p => Assert.InRange(p, 1, 2));
        var zeroBased = ToInt32(part).Select(p => p - 1).ToArray();
        Assert.Equal(TestGraphs.Manual.ComputeEdgeCut(zeroBased), long.CreateChecked(objval));

        var perm = new T[15];
        var iperm = new T[15];
        Assert.Equal(MetisStatus.Ok, _calls.NodeND(xadj, adjncy, perm, iperm, options: options));
        Assert.Equal(Enumerable.Range(1, 15), ToInt32(perm).Order());
        Assert.All(Enumerable.Range(0, 15), i => Assert.Equal(i + 1, ToInt32(iperm)[ToInt32(perm)[i] - 1]));
    }

    public static TheoryData<int[], int[]> CrashingGraphs => new()
    {
        // Vertex 0 lists itself.
        { new[] { 0, 2, 3 }, new[] { 0, 1, 0 } },
        // The edge 0-1 is stored from vertex 0 only, like one triangle of a matrix pattern.
        { new[] { 0, 1, 1 }, new[] { 1 } },
        // A full symmetric pattern with its diagonal.
        { new[] { 0, 2, 4 }, new[] { 0, 1, 0, 1 } },
        // Vertex 0 lists a vertex that does not exist.
        { new[] { 0, 1, 2 }, new[] { 2, 0 } },
        { new[] { 0, 1, 2 }, new[] { -1, 0 } },
    };

    [Theory]
    [MemberData(nameof(CrashingGraphs))]
    public void GraphsThatCrashMetisAreRejected(int[] xadj, int[] adjncy)
    {
        int n = xadj.Length - 1;

        var kway = Assert.Throws<ArgumentException>(() => _calls.PartGraph(true, Values(xadj), Values(adjncy), 2, new T[n], out _));
        var recursive = Assert.Throws<ArgumentException>(() => _calls.PartGraph(false, Values(xadj), Values(adjncy), 2, new T[n], out _));
        var ordering = Assert.Throws<ArgumentException>(() => _calls.NodeND(Values(xadj), Values(adjncy), new T[n], new T[n]));

        Assert.Equal("adjncy", kway.ParamName);
        Assert.Equal("adjncy", recursive.ParamName);
        Assert.Equal("adjncy", ordering.ParamName);
    }

    [Fact]
    public void InvalidRowOffsetsAreRejected()
    {
        foreach (var xadj in new[] { Values(), Values(1, 1, 2), Values(0, 2, 1) })
        {
            var error = Assert.Throws<ArgumentException>(() => _calls.PartGraph(true, xadj, Values(1, 0), 2, new T[2], out _));
            Assert.Equal("xadj", error.ParamName);
        }

        var tooMany = Assert.Throws<ArgumentException>(() => _calls.PartGraph(true, Values(0, 1, 3), Values(1, 0), 2, new T[2], out _));
        Assert.Equal("adjncy", tooMany.ParamName);
    }

    [Fact]
    public void NegativeWeightsAreRejected()
    {
        var part = new T[15];
        T[] weights = Values([-1, .. Enumerable.Repeat(1, 14)]);

        var vwgt = Assert.Throws<ArgumentException>(() => _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, part, out _, vwgt: weights));
        var adjwgt = Assert.Throws<ArgumentException>(() =>
            _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, part, out _, adjwgt: Values([.. Enumerable.Repeat(-1, 44)])));
        var vsize = Assert.Throws<ArgumentException>(() => _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, part, out _, vsize: weights));
        var ordering = Assert.Throws<ArgumentException>(() => _calls.NodeND(ManualXadj(), ManualAdjncy(), new T[15], new T[15], vwgt: weights));

        Assert.Equal("vwgt", vwgt.ParamName);
        Assert.Equal("adjwgt", adjwgt.ParamName);
        Assert.Equal("vsize", vsize.ParamName);
        Assert.Equal("vwgt", ordering.ParamName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ZeroEdgeWeightsAreRejected(bool kway)
    {
        // METIS needs edge weights above 0 and reads out of bounds without them.
        T[] weights = Values([.. Enumerable.Repeat(1, 43), 0]);

        var error = Assert.Throws<ArgumentException>(() => _calls.PartGraph(kway, ManualXadj(), ManualAdjncy(), 2, new T[15], out _, adjwgt: weights));

        Assert.Equal("adjwgt", error.ParamName);
        Assert.Contains("adjwgt[43] = 0", error.Message);
    }

    [Fact]
    public void ZeroVertexWeightsAndSizesAreAccepted()
    {
        T[] zeroFirst = Values([0, .. Enumerable.Repeat(1, 14)]);

        var status = _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, new T[15], out _, vwgt: zeroFirst, vsize: zeroFirst);

        Assert.Equal(MetisStatus.Ok, status);
    }

    [Fact]
    public void WeightTotalsThatOverflowIdxAreRejected()
    {
        var part = new T[15];
        T[] vertexWeights = [T.MaxValue, .. Values([.. Enumerable.Repeat(1, 14)])];

        var vwgt = Assert.Throws<ArgumentException>(() => _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, part, out _, vwgt: vertexWeights));
        var adjwgt = Assert.Throws<ArgumentException>(() =>
            _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, part, out _, adjwgt: [.. Enumerable.Repeat(T.MaxValue / T.CreateChecked(2), 44)]));

        // The sum also overflows a 64-bit integer more than once.
        var constraint = Assert.Throws<ArgumentException>(() =>
            _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, part, out _, ncon: 2, vwgt: [.. Enumerable.Range(0, 30).Select(i => i % 2 == 0 ? T.One : T.MaxValue)]));

        Assert.Equal("vwgt", vwgt.ParamName);
        Assert.Contains($"{8 * System.Runtime.CompilerServices.Unsafe.SizeOf<T>()}-bit", vwgt.Message);
        Assert.Equal("adjwgt", adjwgt.ParamName);
        Assert.Contains("constraint 1", constraint.Message);
    }

    [Fact]
    public void LargestWeightTotalIsAccepted()
    {
        T[] weights = Values([.. Enumerable.Repeat(0, 14), 0]);
        weights[7] = T.MaxValue;

        Assert.Equal(MetisStatus.Ok, _calls.NodeND(ManualXadj(), ManualAdjncy(), new T[15], new T[15], vwgt: weights));
    }

    [Fact]
    public void VolumeObjectiveWeightOverflowIsRejected()
    {
        var options = _calls.DefaultOptions();
        options[(int)MetisOption.ObjType] = T.CreateChecked((int)MetisObjective.Vol);

        var error = Assert.Throws<ArgumentException>(() =>
            _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, new T[15], out _, vsize: [.. Enumerable.Repeat(T.MaxValue / T.CreateChecked(15), 15)], options: options));

        Assert.Equal("vsize", error.ParamName);
    }

    [Fact]
    public void SizesThatOverflowAreRejected()
    {
        var parts = Assert.Throws<ArgumentOutOfRangeException>(() => _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), int.MaxValue, new T[15], out _, ncon: 2));
        var constraints = Assert.Throws<ArgumentOutOfRangeException>(() => _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 1, new T[15], out _, ncon: int.MaxValue));

        Assert.Equal("nparts", parts.ParamName);
        Assert.Equal("ncon", constraints.ParamName);
    }

    [Fact]
    public void GraphWithoutVerticesReturnsOkWithoutCallingMetis()
    {
        Assert.Equal(MetisStatus.Ok, _calls.PartGraph(true, Values(0), [], 2, [], out T kwayCut));
        Assert.Equal(MetisStatus.Ok, _calls.PartGraph(false, Values(0), [], 2, [], out T recursiveCut));
        Assert.Equal(MetisStatus.Ok, _calls.NodeND(Values(0), [], [], []));
        Assert.Equal(T.Zero, kwayCut);
        Assert.Equal(T.Zero, recursiveCut);
    }

    [Fact]
    public void ShortBuffersAreRejected()
    {
        Assert.Throws<ArgumentException>(() => _calls.PartGraph(true, ManualXadj(), ManualAdjncy(), 2, new T[14], out _));
        Assert.Throws<ArgumentException>(() => _calls.NodeND(ManualXadj(), ManualAdjncy(), new T[15], new T[14]));
        Assert.Throws<ArgumentException>(() => _calls.SetDefaultOptions(new T[MetisNative.NOptions - 1]));
    }

    [Fact]
    public void DefaultOptionsAreAllMinusOne()
    {
        var options = new T[MetisNative.NOptions + 1];

        Assert.Equal(MetisStatus.Ok, _calls.SetDefaultOptions(options));

        Assert.All(options[..^1], value => Assert.Equal(-T.One, value));
        Assert.Equal(T.Zero, options[^1]);
    }
}

/// <summary>The <see cref="int"/> overloads, which use the 32-bit library.</summary>
public class Int32BindingsTests() : BindingsTests<int>(Int32Calls.Instance);

/// <summary>The <see cref="long"/> overloads, which use the 64-bit library.</summary>
public class Int64BindingsTests() : BindingsTests<long>(Int64Calls.Instance)
{
    private const long Billion = 1_000_000_000;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WeightsMayAddUpToMoreThan32Bits(bool kway)
    {
        var part = new long[15];

        var status = MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out long objval,
            vwgt: Enumerable.Repeat(4 * Billion, 15).ToArray(), adjwgt: Enumerable.Repeat(4 * Billion, 44).ToArray());
        if (!kway)
        {
            status = MetisNative.PartGraphRecursive(ManualXadj(), ManualAdjncy(), 2, part, out objval,
                vwgt: Enumerable.Repeat(4 * Billion, 15).ToArray(), adjwgt: Enumerable.Repeat(4 * Billion, 44).ToArray());
        }

        Assert.Equal(MetisStatus.Ok, status);
        int[] parts = [.. part.Select(p => (int)p)];
        Assert.InRange(parts.Count(p => p == 0), 7, 8);
        Assert.Equal(TestGraphs.Manual.ComputeEdgeCut(parts) * 4 * Billion, objval);
    }

    [Fact]
    public void CommunicationVolumeMayExceed32Bits()
    {
        var options = Int64Calls.Instance.DefaultOptions();
        options[(int)MetisOption.ObjType] = (long)MetisObjective.Vol;
        var part = new long[15];

        var status = MetisNative.PartGraphKway(ManualXadj(), ManualAdjncy(), 2, part, out long objval,
            vsize: Enumerable.Repeat(4 * Billion, 15).ToArray(), options: options);

        Assert.Equal(MetisStatus.Ok, status);
        Assert.Equal(TestGraphs.CommunicationVolume(TestGraphs.Manual, [.. part.Select(p => (int)p)]) * 4 * Billion, objval);
    }

    [Fact]
    public void NumbersThatFitOnlyAfterTruncationAreRejected()
    {
        // The lower 32 bits of these offsets and neighbours form a valid graph.
        const long Wrap = 1L << 32;

        var offsets = Assert.Throws<ArgumentException>(() => MetisNative.PartGraphKway([0, 1, Wrap + 2], [1, 0], 2, new long[2], out _));
        var neighbours = Assert.Throws<ArgumentException>(() => MetisNative.PartGraphKway([0, 1, 2], [Wrap + 1, 0], 2, new long[2], out _));

        Assert.Equal("adjncy", offsets.ParamName);
        Assert.Contains($"{Wrap + 2}", offsets.Message);
        Assert.Contains($"adjncy[0] = {Wrap + 1}", neighbours.Message);
    }

    /// <summary>
    /// GKlib draws the same random numbers for both integer widths, and both libraries use
    /// <see cref="float"/>, so graphs that fit in 32 bits give the same result with either.
    /// </summary>
    [Theory]
    [InlineData(MetisFunction.Kway)]
    [InlineData(MetisFunction.Recursive)]
    [InlineData(MetisFunction.NodeND)]
    public void BothWidthsGiveTheSameResult(MetisFunction function)
    {
        foreach (var graph in new[] { TestGraphs.Grid(40, 40), TestGraphs.Irregular(2000, 4000, seed: 3), TestGraphs.Star(500) })
        {
            int n = graph.VertexCount;
            int[] narrow = new int[n], narrowInverse = new int[n];
            long[] wide = new long[n], wideInverse = new long[n];
            long[] xadj = Values(graph.Xadj.ToArray()), adjncy = Values(graph.Adjacency.ToArray());
            if (function == MetisFunction.NodeND)
            {
                Assert.Equal(MetisStatus.Ok, MetisNative.NodeND(graph.Xadj.ToArray(), graph.Adjacency.ToArray(), narrow, narrowInverse));
                Assert.Equal(MetisStatus.Ok, MetisNative.NodeND(xadj, adjncy, wide, wideInverse));
            }
            else
            {
                bool kway = function == MetisFunction.Kway;
                Assert.Equal(MetisStatus.Ok, Int32Calls.Instance.PartGraph(kway, graph.Xadj.ToArray(), graph.Adjacency.ToArray(), 7, narrow, out int narrowCut));
                Assert.Equal(MetisStatus.Ok, Int64Calls.Instance.PartGraph(kway, xadj, adjncy, 7, wide, out long wideCut));
                Assert.Equal(narrowCut, wideCut);
            }

            Assert.Equal(narrow.Select(v => (long)v), wide);
        }
    }
}
