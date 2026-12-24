namespace Metis;

/// <summary>The result of partitioning a <see cref="MetisMesh"/>.</summary>
public sealed class MeshPartition
{
    private readonly int[] _elementParts;
    private readonly int[] _nodeParts;

    internal MeshPartition(int partCount, long objectiveValue, int[] elementParts, int[] nodeParts)
    {
        PartCount = partCount;
        ObjectiveValue = objectiveValue;
        _elementParts = elementParts;
        _nodeParts = nodeParts;
    }

    /// <summary>Number of parts that were requested. Some may be empty on very small meshes.</summary>
    public int PartCount { get; }

    /// <summary>
    /// The value METIS minimized: the number of edges between parts in the dual or the nodal graph, or the total
    /// communication volume when <see cref="PartitionOptions.Objective"/> is
    /// <see cref="PartitionObjective.CommunicationVolume"/>.
    /// </summary>
    public long ObjectiveValue { get; }

    /// <summary>The part of each element, a number from 0 to <see cref="PartCount"/> - 1.</summary>
    public ReadOnlySpan<int> ElementParts => _elementParts;

    /// <summary>
    /// The part of each node, a number from 0 to <see cref="PartCount"/> - 1. After
    /// <see cref="MetisMesh.PartitionDual"/>, it is -1 for a node that no element has.
    /// </summary>
    public ReadOnlySpan<int> NodeParts => _nodeParts;

    /// <summary>Returns the elements of each part, in ascending order.</summary>
    public int[][] GetElementsByPart() => GraphPartition.GroupByPart(_elementParts, PartCount);

    /// <summary>Returns the nodes of each part, in ascending order, without those that have none.</summary>
    public int[][] GetNodesByPart() => GraphPartition.GroupByPart(_nodeParts, PartCount);
}
