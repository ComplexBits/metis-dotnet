namespace Metis.Tests;

public enum MetisFunction
{
    Kway,
    Recursive,
    NodeND,
}

/// <summary>
/// Sets one METIS option at a time through the span overloads of <see cref="MetisNative"/>: values
/// METIS supports must give a correct result, and values it rejects must give
/// <see cref="MetisStatus.ErrorInput"/>. <see cref="OptionCombinationTests"/> combines them.
/// </summary>
public class OptionTests
{
    // METIS only dissects graphs of more than 120 vertices, so use a larger one.
    private static readonly MetisGraph s_graph = TestGraphs.Grid(14, 14);

    /// <summary>Options that every function reads, or that every function ignores.</summary>
    private static readonly (MetisOption Option, int Value)[] s_common =
    [
        (MetisOption.CType, (int)MetisCoarsening.Rm),
        (MetisOption.CType, (int)MetisCoarsening.Shem),
        (MetisOption.NIter, 1),
        (MetisOption.NIter, 100),
        (MetisOption.Seed, 0),
        (MetisOption.Seed, int.MaxValue),
        (MetisOption.UFactor, 1),
        (MetisOption.UFactor, 900),
        (MetisOption.No2Hop, 0),
        (MetisOption.No2Hop, 1),
        (MetisOption.DropEdges, 0),
        (MetisOption.DropEdges, 1),
        (MetisOption.OnDisk, 0),
        (MetisOption.OnDisk, 1),
        (MetisOption.DbgLvl, (int)MetisDebugLevel.None),
        (MetisOption.RandomGenerator, (int)MetisRandomGenerator.SplitMix64),
        (MetisOption.RandomGenerator, (int)MetisRandomGenerator.Glibc),
        (MetisOption.RandomGenerator, (int)MetisRandomGenerator.WindowsCrt),
        (MetisOption.RandomGenerator, (int)MetisRandomGenerator.GKlib),

        // METIS has these slots, but its graph functions never read them.
        (MetisOption.PType, (int)MetisPartitionType.Rb),
        (MetisOption.PType, (int)MetisPartitionType.Kway),
        (MetisOption.TwoHop, 0),
        (MetisOption.TwoHop, 1),
        (MetisOption.Fast, 0),
        (MetisOption.Fast, 1),
    ];

    private static readonly (MetisOption Option, int Value)[] s_partitioning =
    [
        (MetisOption.ObjType, (int)MetisObjective.Cut),
        (MetisOption.IPType, (int)MetisInitialPartitioning.Grow),
        (MetisOption.NCuts, 1),
        (MetisOption.NCuts, 10),

        // METIS always refines partitions its own way and does not look at RType.
        (MetisOption.RType, (int)MetisRefinement.Fm),
        (MetisOption.RType, (int)MetisRefinement.Greedy),
    ];

    private static readonly (MetisOption Option, int Value)[] s_kway =
    [
        (MetisOption.ObjType, (int)MetisObjective.Vol),
        (MetisOption.IPType, (int)MetisInitialPartitioning.MetisRb),
        (MetisOption.NIParts, 1),
        (MetisOption.NIParts, 20),
        (MetisOption.MinConn, 0),
        (MetisOption.MinConn, 1),
        (MetisOption.Contig, 0),
        (MetisOption.Contig, 1),
    ];

    private static readonly (MetisOption Option, int Value)[] s_recursive =
    [
        (MetisOption.IPType, (int)MetisInitialPartitioning.Random),
    ];

    private static readonly (MetisOption Option, int Value)[] s_ordering =
    [
        (MetisOption.UFactor, 1000),
        (MetisOption.UFactor, 100_000),
        (MetisOption.ObjType, (int)MetisObjective.Node),
        (MetisOption.IPType, (int)MetisInitialPartitioning.Edge),
        (MetisOption.IPType, (int)MetisInitialPartitioning.Node),
        (MetisOption.RType, (int)MetisRefinement.Sep1Sided),
        (MetisOption.RType, (int)MetisRefinement.Sep2Sided),
        (MetisOption.NSeps, 1),
        (MetisOption.NSeps, 10),
        (MetisOption.Compress, 0),
        (MetisOption.Compress, 1),
        (MetisOption.CCOrder, 0),
        (MetisOption.CCOrder, 1),
        (MetisOption.PFactor, 0),
        (MetisOption.PFactor, 1),
        (MetisOption.PFactor, 200),
    ];

    private static readonly (MetisOption Option, int Value)[] s_commonInvalid =
    [
        (MetisOption.CType, 2),
        (MetisOption.NIter, 0),
        (MetisOption.UFactor, 0),
        (MetisOption.Numbering, 2),
        (MetisOption.RandomGenerator, 4),
    ];

    public static TheoryData<IndexWidth, MetisFunction, MetisOption, int> Supported => Cases(new()
    {
        [MetisFunction.Kway] = [.. s_common, .. s_partitioning, .. s_kway],
        [MetisFunction.Recursive] = [.. s_common, .. s_partitioning, .. s_recursive],
        [MetisFunction.NodeND] = [.. s_common, .. s_ordering],
    });

    public static TheoryData<IndexWidth, MetisFunction, MetisOption, int> Unsupported => Cases(new()
    {
        [MetisFunction.Kway] =
        [
            .. s_commonInvalid,
            (MetisOption.ObjType, (int)MetisObjective.Node),
            (MetisOption.IPType, (int)MetisInitialPartitioning.Random),
            (MetisOption.NCuts, 0),
            (MetisOption.MinConn, 2),
            (MetisOption.Contig, 2),
        ],
        [MetisFunction.Recursive] =
        [
            .. s_commonInvalid,
            (MetisOption.ObjType, (int)MetisObjective.Vol),
            (MetisOption.IPType, (int)MetisInitialPartitioning.MetisRb),
            (MetisOption.NCuts, 0),
        ],
        [MetisFunction.NodeND] =
        [
            .. s_commonInvalid,
            (MetisOption.ObjType, (int)MetisObjective.Cut),
            (MetisOption.IPType, (int)MetisInitialPartitioning.Grow),
            (MetisOption.RType, (int)MetisRefinement.Fm),
            (MetisOption.NSeps, 0),
        ],
    });

    private static TheoryData<IndexWidth, MetisFunction, MetisOption, int> Cases(Dictionary<MetisFunction, (MetisOption, int)[]> byFunction)
    {
        var data = new TheoryData<IndexWidth, MetisFunction, MetisOption, int>();
        foreach (var (function, cases) in byFunction)
        {
            foreach (var (option, value) in cases)
            {
                data.Add(IndexWidth.Int32, function, option, value);
                data.Add(IndexWidth.Int64, function, option, value);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Supported))]
    public void SupportedValueGivesACorrectResult(IndexWidth width, MetisFunction function, MetisOption option, int value)
    {
        var options = Int32Calls.Instance.DefaultOptions();
        options[(int)option] = value;

        Assert.Equal(MetisStatus.Ok, MetisRunner.RunAndCheck(width, function, s_graph, 5, options));
    }

    [Theory]
    [MemberData(nameof(Unsupported))]
    public void UnsupportedValueIsAnInputError(IndexWidth width, MetisFunction function, MetisOption option, int value)
    {
        var options = Int32Calls.Instance.DefaultOptions();
        options[(int)option] = value;

        Assert.Equal(MetisStatus.ErrorInput, MetisRunner.RunAndCheck(width, function, s_graph, 5, options));
    }

    [Fact]
    public void EveryOptionIsTestedForEveryFunctionThatReadsIt()
    {
        // Numbering changes the arrays too, so BindingsTests covers it.
        var tested = Supported.Select(row => row.Data.Item3).Append(MetisOption.Numbering).Distinct();

        Assert.Equal(Enum.GetValues<MetisOption>().Order(), tested.Order());
    }

    /// <summary>
    /// Each property gets a value that METIS rejects, which shows that the property reaches METIS.
    /// </summary>
    [Fact]
    public void EveryCheckedPartitionPropertyReachesMetis()
    {
        PartitionOptions[] rejectedByBoth =
        [
            new() { UFactor = 0 },
            new() { Iterations = 0 },
            new() { Attempts = 0 },
            new() { RandomGenerator = (MetisRandomGenerator)4 },
            new() { Coarsening = (MetisCoarsening)2 },
            new() { TargetPartWeights = [0.5f, 0.4f] },
            new() { TargetPartWeights = [1f, 0f] },
            new() { ImbalanceTolerances = [0.9f] },
        ];

        foreach (var options in rejectedByBoth)
        {
            Assert.Equal(MetisStatus.ErrorInput, Assert.Throws<MetisException>(() => s_graph.PartitionKway(2, options)).Status);
            Assert.Equal(MetisStatus.ErrorInput, Assert.Throws<MetisException>(() => s_graph.PartitionRecursive(2, options)).Status);
        }

        var recursiveOnly = new PartitionOptions { InitialPartitioning = MetisInitialPartitioning.Edge };
        Assert.Equal(MetisStatus.ErrorInput, Assert.Throws<MetisException>(() => s_graph.PartitionRecursive(2, recursiveOnly)).Status);
    }

    [Fact]
    public void EveryCheckedOrderingPropertyReachesMetis()
    {
        OrderingOptions[] rejected =
        [
            new() { UFactor = 0 },
            new() { Iterations = 0 },
            new() { SeparatorAttempts = 0 },
            new() { RandomGenerator = (MetisRandomGenerator)4 },
            new() { Coarsening = (MetisCoarsening)2 },
            new() { Refinement = MetisRefinement.Fm },
        ];

        foreach (var options in rejected)
        {
            Assert.Equal(MetisStatus.ErrorInput, Assert.Throws<MetisException>(() => s_graph.ComputeOrdering(options)).Status);
        }
    }
}
