using System.Numerics;

namespace Metis.Tests;

/// <summary>
/// Tests for the span overloads of the mesh functions in <see cref="MetisNative"/>, for both integer types
/// and so against both native libraries.
/// </summary>
public abstract class MeshBindingsTests<T>
    where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
{
    private const int MixedNodes = 60;

    private readonly NativeCalls<T> _calls;

    private protected MeshBindingsTests(NativeCalls<T> calls) => _calls = calls;

    private protected static T[] Values(params int[] values) => NativeCalls<T>.Convert<int>(values);

    private protected static int[] ToInt32(T[] values) => [.. values.Select(int.CreateChecked)];

    private static int[] AddOne(int[] values) => [.. values.Select(value => value + 1)];

    private T[] Options(params (MetisOption Option, int Value)[] settings)
    {
        var options = _calls.DefaultOptions();
        foreach (var (option, value) in settings)
        {
            options[(int)option] = T.CreateChecked(value);
        }

        return options;
    }

    /// <summary>Sorted neighbour lists, because METIS does not sort them.</summary>
    private static int[][] SortedRows(int[] xadj, int[] adjncy) =>
        [.. Enumerable.Range(0, xadj.Length - 1).Select(v => adjncy[xadj[v]..xadj[v + 1]].Order().ToArray())];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void GraphsMatchTheirDefinition(int ncommon)
    {
        int[][] elements = TestMeshes.Mixed(MixedNodes, 80, seed: ncommon);
        int[] eptr = TestMeshes.Offsets(elements), eind = TestMeshes.Nodes(elements);

        foreach (bool dual in new[] { true, false })
        {
            var expected = dual ? TestMeshes.DualGraph(elements, ncommon) : TestMeshes.NodalGraph(MixedNodes, elements);
            Assert.Equal(MetisStatus.Ok, _calls.MeshToGraph(dual, MixedNodes, Values(eptr), Values(eind), ncommon, out var xadj, out var adjncy));
            Assert.Equal(expected.Xadj.ToArray(), ToInt32(xadj));
            Assert.Equal(SortedRows(expected.Xadj.ToArray(), expected.Adjacency.ToArray()), SortedRows(ToInt32(xadj), ToInt32(adjncy)));

            T[] eptr1 = Values(AddOne(eptr)), eind1 = Values(AddOne(eind));
            Assert.Equal(MetisStatus.Ok, _calls.MeshToGraph(dual, MixedNodes, eptr1, eind1, ncommon, out var xadj1, out var adjncy1, numflag: 1));
            Assert.Equal(AddOne(ToInt32(xadj)), ToInt32(xadj1));
            Assert.Equal(AddOne(ToInt32(adjncy)), ToInt32(adjncy1));
            Assert.Equal(AddOne(eptr), ToInt32(eptr1));
            Assert.Equal(AddOne(eind), ToInt32(eind1));
        }
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void PartitionFollowsItsRules(bool dual, bool kway, bool volume)
    {
        int[][] elements = TestMeshes.Mixed(MixedNodes, 80, seed: 9);
        int[] eptr = TestMeshes.Offsets(elements), eind = TestMeshes.Nodes(elements);
        var graph = dual ? TestMeshes.DualGraph(elements, 2) : TestMeshes.NodalGraph(MixedNodes, elements);
        int[] sizes = [.. Enumerable.Range(0, graph.VertexCount).Select(v => v % 4)];
        var options = Options(
            (MetisOption.PType, (int)(kway ? MetisPartitionType.Kway : MetisPartitionType.Rb)),
            (MetisOption.ObjType, (int)(volume ? MetisObjective.Vol : MetisObjective.Cut)),
            (MetisOption.UFactor, 100));
        T[] epart = new T[80], npart = new T[MixedNodes];

        var status = _calls.PartMesh(dual, MixedNodes, Values(eptr), Values(eind), 2, 4, epart, npart, out T objval, vsize: Values(sizes), options: options);

        Assert.Equal(MetisStatus.Ok, status);
        int[] elementParts = ToInt32(epart), nodeParts = ToInt32(npart);
        int[] parts = dual ? elementParts : nodeParts;
        Assert.All(parts, p => Assert.InRange(p, 0, 3));
        long expected = volume ? TestGraphs.CommunicationVolume(graph, parts, sizes) : graph.ComputeEdgeCut(parts);
        Assert.Equal(expected, long.CreateChecked(objval));
        for (int e = 0; e < elements.Length && !dual; e++)
        {
            Assert.Contains(elementParts[e], elements[e].Select(node => nodeParts[node]));
        }

        for (int node = 0; node < MixedNodes && dual; node++)
        {
            int[] around = [.. Enumerable.Range(0, elements.Length).Where(e => elements[e].Contains(node)).Select(e => elementParts[e])];
            Assert.Contains(nodeParts[node], around.Length == 0 ? [-2] : around);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneBasedNumberingGivesTheSamePartition(bool dual)
    {
        // The last node is in no element.
        int[][] elements = TestMeshes.Triangles(8, 8);
        int[] eptr = TestMeshes.Offsets(elements), eind = TestMeshes.Nodes(elements);
        T[] epart = new T[128], npart = new T[82], epart1 = new T[128], npart1 = new T[82];
        T[] eptr1 = Values(AddOne(eptr)), eind1 = Values(AddOne(eind)), options = Options((MetisOption.Numbering, 1));

        Assert.Equal(MetisStatus.Ok, _calls.PartMesh(dual, 82, Values(eptr), Values(eind), 2, 5, epart, npart, out T objval));
        Assert.Equal(MetisStatus.Ok, _calls.PartMesh(dual, 82, eptr1, eind1, 2, 5, epart1, npart1, out T objval1, options: options));

        Assert.Equal(AddOne(ToInt32(epart)), ToInt32(epart1));
        Assert.Equal(AddOne(ToInt32(npart)), ToInt32(npart1));
        Assert.Equal(objval, objval1);

        // METIS itself would leave the arrays and the options 0-based after an error.
        options[(int)MetisOption.NIter] = T.Zero;
        Assert.Equal(MetisStatus.Error, _calls.PartMesh(dual, 82, eptr1, eind1, 2, 5, epart1, npart1, out _, options: options));
        Assert.Equal(AddOne(eptr), ToInt32(eptr1));
        Assert.Equal(AddOne(eind), ToInt32(eind1));
        Assert.Equal(T.One, options[(int)MetisOption.Numbering]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResultEqualsPartitioningTheGraph(bool dual)
    {
        int[][] elements = TestMeshes.Triangles(12, 12);
        T[] eptr = Values(TestMeshes.Offsets(elements)), eind = Values(TestMeshes.Nodes(elements));
        T[] epart = new T[288], npart = new T[169], part = new T[dual ? 288 : 169];

        Assert.Equal(MetisStatus.Ok, _calls.PartMesh(dual, 169, eptr, eind, 2, 6, epart, npart, out T objval));
        Assert.Equal(MetisStatus.Ok, _calls.MeshToGraph(dual, 169, eptr, eind, 2, out var xadj, out var adjncy));
        Assert.Equal(MetisStatus.Ok, _calls.PartGraph(true, xadj, adjncy, 6, part, out T cut));

        Assert.Equal(part, dual ? epart : npart);
        Assert.Equal(cut, objval);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WeightsAndTargetsReachMetis(bool dual)
    {
        // Only four elements or nodes weigh anything, so a quarter of the weight is one of them.
        int[][] elements = TestMeshes.Squares(6, 6);
        T[] eptr = Values(TestMeshes.Offsets(elements)), eind = Values(TestMeshes.Nodes(elements));
        T[] epart = new T[36], npart = new T[49];
        var weights = new T[dual ? 36 : 49];
        foreach (int heavy in new[] { 0, 5, 30, 35 })
        {
            weights[heavy] = T.CreateChecked(100);
        }

        var status = _calls.PartMesh(dual, 49, eptr, eind, 2, 2, epart, npart, out _, vwgt: weights, tpwgts: [0.25f, 0.75f]);

        Assert.Equal(MetisStatus.Ok, status);
        T[] parts = dual ? epart : npart;
        Assert.Single(new[] { 0, 5, 30, 35 }, heavy => parts[heavy] == T.Zero);
    }

    [Fact]
    public void ElementsThatAreJoinedToThemselvesAreRejected()
    {
        // METIS makes a self-loop for an element with fewer than two nodes, and cannot partition that.
        foreach (int[] eptr in new int[][] { [0, 3, 4, 6], [0, 3, 3, 6] })
        {
            T[] eind = Values(0, 1, 2, 2, 3, 4), epart = new T[3], npart = new T[5];
            var partition = Assert.Throws<ArgumentException>(() => _calls.PartMesh(true, 5, Values(eptr), eind, 1, 2, epart, npart, out _));
            var graph = Assert.Throws<ArgumentException>(() => _calls.MeshToGraph(true, 5, Values(eptr), eind, 1, out _, out _));

            Assert.Equal("eptr", partition.ParamName);
            Assert.Contains("Element 1", graph.Message);

            // They are harmless in the nodal graph. An element without nodes gets no part.
            Assert.Equal(MetisStatus.Ok, _calls.PartMesh(false, 5, Values(eptr), eind, 1, 2, epart, npart, out _));
            Assert.Equal(eptr[1] == eptr[2], epart[1] == T.CreateChecked(-2));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvalidMeshesAreRejected(bool dual)
    {
        ArgumentException Reject(int[] eptr, int[] eind, int nn = 4)
        {
            var graph = Assert.Throws<ArgumentException>(() => _calls.MeshToGraph(dual, nn, Values(eptr), Values(eind), 1, out _, out _));
            var partition = Assert.Throws<ArgumentException>(() => _calls.PartMesh(dual, nn, Values(eptr), Values(eind), 1, 2, new T[8], new T[8], out _));
            Assert.Equal(graph.Message, partition.Message);
            return partition;
        }

        Assert.Equal("eptr", Reject([], []).ParamName);
        Assert.Equal("eptr", Reject([1, 3], [0, 1, 2]).ParamName);
        Assert.Equal("eptr", Reject([0, 3, 2], [0, 1, 2]).ParamName);
        Assert.Equal("eind", Reject([0, 3, 6], [0, 1, 2, 3]).ParamName);
        Assert.Contains("eind[2] = 4", Reject([0, 3], [0, 1, 4]).Message);
        Assert.Contains("eind[0] = -1", Reject([0, 3], [-1, 1, 2]).Message);
        Assert.Equal("eind", Reject([0, 2], [0, 1], nn: 0).ParamName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvalidArgumentsAreRejected(bool dual)
    {
        T[] eptr = Values(0, 3, 6), eind = Values(0, 1, 2, 2, 1, 3);
        int vertices = dual ? 2 : 4;
        MetisStatus Partition(
            int nn = 4, int nparts = 2, int elements = 2, int nodes = 4, T[]? vwgt = null, T[]? vsize = null, float[]? tpwgts = null, T[]? options = null)
            => _calls.PartMesh(dual, nn, eptr, eind, 1, nparts, new T[elements], new T[nodes], out _, vwgt, vsize, tpwgts, options);

        Assert.Equal(MetisStatus.Ok, Partition());
        Assert.Equal("nn", Assert.Throws<ArgumentOutOfRangeException>(() => Partition(nn: -1)).ParamName);
        Assert.Equal("nparts", Assert.Throws<ArgumentOutOfRangeException>(() => Partition(nparts: 0)).ParamName);
        Assert.Equal("epart", Assert.Throws<ArgumentException>(() => Partition(elements: 1)).ParamName);
        Assert.Equal("npart", Assert.Throws<ArgumentException>(() => Partition(nodes: 3)).ParamName);
        Assert.Equal("vwgt", Assert.Throws<ArgumentException>(() => Partition(vwgt: new T[vertices - 1])).ParamName);
        Assert.Equal("vwgt", Assert.Throws<ArgumentException>(() => Partition(vwgt: [-T.One, .. new T[3]])).ParamName);
        Assert.Equal("vwgt", Assert.Throws<ArgumentException>(() => Partition(vwgt: [T.MaxValue, T.One, .. new T[2]])).ParamName);
        Assert.Equal("vsize", Assert.Throws<ArgumentException>(() => Partition(vsize: new T[vertices - 1])).ParamName);
        Assert.Equal("vsize", Assert.Throws<ArgumentException>(() => Partition(vsize: [-T.One, .. new T[3]])).ParamName);
        Assert.Equal("tpwgts", Assert.Throws<ArgumentException>(() => Partition(tpwgts: [1])).ParamName);
        Assert.Equal("options", Assert.Throws<ArgumentException>(() => Partition(options: new T[MetisNative.NOptions - 1])).ParamName);

        // METIS takes 2 for 1-based numbering here, and would write in front of its buffers.
        Assert.Equal("options", Assert.Throws<ArgumentException>(() => Partition(options: Options((MetisOption.Numbering, 2)))).ParamName);
        Assert.Equal("numflag", Assert.Throws<ArgumentOutOfRangeException>(() => _calls.MeshToGraph(dual, 4, eptr, eind, 1, out _, out _, numflag: 2)).ParamName);
        if (dual)
        {
            Assert.Equal("ncommon", Assert.Throws<ArgumentOutOfRangeException>(() => _calls.MeshToGraph(true, 4, eptr, eind, 0, out _, out _)).ParamName);
            Assert.Equal("ncommon", Assert.Throws<ArgumentOutOfRangeException>(() => _calls.PartMesh(true, 4, eptr, eind, 0, 2, new T[2], new T[4], out _)).ParamName);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MeshesWithoutElementsWork(bool dual)
    {
        // METIS divides by zero in the dual graph of such a mesh.
        T[] npart = new T[3], npart1 = new T[3];

        Assert.Equal(MetisStatus.Ok, _calls.PartMesh(dual, 3, Values(0), [], 1, 2, [], npart, out T objval));
        Assert.Equal(MetisStatus.Ok, _calls.PartMesh(dual, 3, Values(1), [], 1, 2, [], npart1, out _, options: Options((MetisOption.Numbering, 1))));
        Assert.Equal(MetisStatus.Ok, _calls.PartMesh(dual, 0, Values(0), [], 1, 2, [], [], out _));
        Assert.Equal(MetisStatus.Ok, _calls.MeshToGraph(dual, 3, Values(0), [], 1, out var xadj, out var adjncy));

        Assert.Equal(T.Zero, objval);
        Assert.All(ToInt32(npart), p => Assert.InRange(p, dual ? -2 : 0, dual ? -2 : 1));
        Assert.Equal(AddOne(ToInt32(npart)), ToInt32(npart1));
        Assert.Equal(new T[dual ? 1 : 4], xadj);
        Assert.Empty(adjncy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VolumeWeightsAreCountedExactly(bool dual)
    {
        // Two pairs of triangles that share a side, and a separate triangle: elements 0-1, 2-3 and 4. The
        // nodes of the separate triangle are 8, 9 and 10, and node 11 is in no element.
        int[][] elements = [[0, 1, 2], [2, 1, 3], [4, 5, 6], [6, 5, 7], [8, 9, 10]];
        T[] eptr = Values(TestMeshes.Offsets(elements)), eind = Values(TestMeshes.Nodes(elements));
        var options = Options((MetisOption.ObjType, (int)MetisObjective.Vol));
        MetisStatus Partition(int heavy, T size)
        {
            var vsize = new T[dual ? 5 : 12];
            vsize[heavy] = size;
            return _calls.PartMesh(dual, 12, eptr, eind, 1, 2, new T[5], new T[12], out _, vsize: vsize, options: options);
        }

        // METIS adds 1 + vsize[u] + vsize[v] for each of the two directions of an edge.
        int withoutEdges = dual ? 4 : 11, withEdges = 0;
        int edges = dual ? 4 : 26, edgesOfHeavy = dual ? 1 : 2;
        T largest = (T.MaxValue - T.CreateChecked(edges)) / T.CreateChecked(2 * edgesOfHeavy);

        Assert.Equal(MetisStatus.Ok, Partition(withoutEdges, T.MaxValue));
        Assert.Equal(MetisStatus.Ok, Partition(withEdges, largest));
        Assert.Equal("vsize", Assert.Throws<ArgumentException>(() => Partition(withEdges, largest + T.One)).ParamName);
        Assert.Equal("vsize", Assert.Throws<ArgumentException>(() => Partition(withEdges, T.MaxValue)).ParamName);
    }
}

/// <summary>The <see cref="int"/> overloads, which use the 32-bit library.</summary>
public class Int32MeshBindingsTests() : MeshBindingsTests<int>(Int32Calls.Instance)
{
    [Fact]
    public void GraphsTooLargeFor32BitsAreRejected()
    {
        // All nodes of an element are neighbours of each other, and 46342 x 46341 is just over 2^31. METIS
        // counts these in 32 bits and then writes outside its buffers.
        const int Nodes = 46342;
        int[] eptr = [0, Nodes], eind = TestGraphs.Identity(Nodes);

        var error = Assert.Throws<ArgumentException>(() => MetisNative.PartMeshNodal(Nodes, eptr, eind, 2, new int[1], new int[Nodes], out _));

        Assert.Equal("eind", error.ParamName);
        Assert.Contains("32-bit", error.Message);
    }
}

/// <summary>The <see cref="long"/> overloads, which use the 64-bit library.</summary>
public class Int64MeshBindingsTests() : MeshBindingsTests<long>(Int64Calls.Instance)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothWidthsGiveTheSameResult(bool dual)
    {
        int[][] elements = TestMeshes.Triangles(30, 30);
        int[] eptr = TestMeshes.Offsets(elements), eind = TestMeshes.Nodes(elements), epart = new int[1800], npart = new int[961];
        long[] epart64 = new long[1800], npart64 = new long[961];

        Assert.Equal(MetisStatus.Ok, Int32Calls.Instance.PartMesh(dual, 961, eptr, eind, 2, 7, epart, npart, out int cut));
        Assert.Equal(MetisStatus.Ok, Int64Calls.Instance.PartMesh(dual, 961, Values(eptr), Values(eind), 2, 7, epart64, npart64, out long cut64));

        Assert.Equal(cut, cut64);
        Assert.Equal(epart, ToInt32(epart64));
        Assert.Equal(npart, ToInt32(npart64));
    }

    [Fact]
    public void NodesThatFitOnlyAfterTruncationAreRejected()
    {
        const long Wrap = 1L << 32;

        var error = Assert.Throws<ArgumentException>(() => MetisNative.MeshToNodal(3, [0, 3], [0, 1, Wrap + 2], out _, out _));

        Assert.Contains($"eind[2] = {Wrap + 2}", error.Message);
    }
}
