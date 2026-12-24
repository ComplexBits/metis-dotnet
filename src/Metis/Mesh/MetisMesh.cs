namespace Metis;

/// <summary>
/// A finite element mesh, with methods that partition it and turn it into a graph. An element is a list of
/// nodes, such as the three corners of a triangle or the eight corners of a hexahedron.
/// </summary>
/// <remarks>
/// <para>
/// Element <c>i</c>'s nodes are <c>ElementNodes[ElementOffsets[i] .. ElementOffsets[i + 1]]</c>. Elements may
/// have different numbers of nodes. Create a mesh from a list of elements with <see cref="FromElements"/>, or
/// from existing arrays with <see cref="FromCsr"/>.
/// </para>
/// <para>
/// Elements and nodes can have weights. When these or the graph of the mesh are too large for the 32-bit METIS
/// library, partitioning uses the 64-bit library that is also in the package.
/// </para>
/// <para>Instances are immutable and safe to share between threads.</para>
/// </remarks>
public sealed class MetisMesh
{
    private readonly int[] _eptr;
    private readonly int[] _eind;
    private readonly long[]? _elementWeights;
    private readonly long[]? _nodeWeights;
    private readonly bool _elementWeightsNeed64Bit;
    private readonly bool _nodeWeightsNeed64Bit;

    private MetisMesh(int nodeCount, int[] eptr, int[] eind, long[]? elementWeights, long[]? nodeWeights)
    {
        NodeCount = nodeCount;
        _eptr = eptr;
        _eind = eind;
        _elementWeights = elementWeights;
        _nodeWeights = nodeWeights;
        _elementWeightsNeed64Bit = CheckWeights(elementWeights, ElementCount, nameof(elementWeights));
        _nodeWeightsNeed64Bit = CheckWeights(nodeWeights, nodeCount, nameof(nodeWeights));
    }

    /// <summary>Number of nodes.</summary>
    public int NodeCount { get; }

    /// <summary>Number of elements.</summary>
    public int ElementCount => _eptr.Length - 1;

    /// <summary>
    /// Where the nodes of each element start in <see cref="ElementNodes"/> (<c>eptr</c>), with
    /// <see cref="ElementCount"/> + 1 entries.
    /// </summary>
    public ReadOnlySpan<int> ElementOffsets => _eptr;

    /// <summary>The nodes of all elements, one element after the other (<c>eind</c>).</summary>
    public ReadOnlySpan<int> ElementNodes => _eind;

    /// <summary>The weight of each element, or empty when every element weighs 1.</summary>
    public ReadOnlySpan<long> ElementWeights => _elementWeights;

    /// <summary>The weight of each node, or empty when every node weighs 1.</summary>
    public ReadOnlySpan<long> NodeWeights => _nodeWeights;

    /// <summary>The nodes of an element.</summary>
    public ReadOnlySpan<int> GetElementNodes(int element)
    {
        if ((uint)element >= (uint)ElementCount)
        {
            throw new ArgumentOutOfRangeException(nameof(element), element, $"Element {element} is outside 0..{ElementCount - 1}.");
        }

        return _eind.AsSpan(_eptr[element].._eptr[element + 1]);
    }

    /// <summary>Creates a mesh from a list of elements: <c>elements[i]</c> lists the nodes of element <c>i</c>.</summary>
    /// <remarks>A node that an element lists more than once, as in a hexahedron squeezed into a wedge, counts once.</remarks>
    /// <param name="nodeCount">Number of nodes, numbered 0 to <paramref name="nodeCount"/> - 1. Not every node has to be in an element.</param>
    /// <param name="elements">The nodes of each element, at least two, for example as an <c>int[][]</c> or <c>List&lt;int[]&gt;</c>.</param>
    /// <param name="elementWeights">Optional weight per element, which <see cref="PartitionDual"/> balances.</param>
    /// <param name="nodeWeights">Optional weight per node, which <see cref="PartitionNodal"/> balances.</param>
    /// <exception cref="ArgumentException">An element has a node that does not exist or fewer than two nodes, or the weights are invalid.</exception>
    /// <example>
    /// <code>
    /// // Two triangles that share the side 1-2
    /// var mesh = MetisMesh.FromElements(4, [[0, 1, 2], [2, 1, 3]]);
    /// </code>
    /// </example>
    public static MetisMesh FromElements(
        int nodeCount, IReadOnlyList<IEnumerable<int>> elements,
        IReadOnlyList<long>? elementWeights = null, IReadOnlyList<long>? nodeWeights = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeCount);
        ArgumentNullException.ThrowIfNull(elements);
        var builder = new ElementBuilder(nodeCount, elements.Count, nameof(elements));
        for (int i = 0; i < elements.Count; i++)
        {
            foreach (int node in elements[i] ?? throw new ArgumentException($"The node list of element {i} is null.", nameof(elements)))
            {
                builder.AddNode(node);
            }

            builder.EndElement();
        }

        return builder.Build(elementWeights is null ? null : [.. elementWeights], nodeWeights is null ? null : [.. nodeWeights]);
    }

    /// <summary>Creates a mesh from arrays in METIS format, after checking them. The arrays are copied.</summary>
    /// <remarks>A node that an element lists more than once, as in a hexahedron squeezed into a wedge, counts once.</remarks>
    /// <param name="nodeCount">Number of nodes, numbered 0 to <paramref name="nodeCount"/> - 1. Not every node has to be in an element.</param>
    /// <param name="elementOffsets">
    /// Where the nodes of each element start in <paramref name="elementNodes"/> (<c>eptr</c>), with one more entry
    /// than there are elements, starting at 0.
    /// </param>
    /// <param name="elementNodes">The nodes of all elements, one element after the other (<c>eind</c>), at least two per element.</param>
    /// <param name="elementWeights">Optional weight per element, which <see cref="PartitionDual"/> balances. Empty for none.</param>
    /// <param name="nodeWeights">Optional weight per node, which <see cref="PartitionNodal"/> balances. Empty for none.</param>
    /// <exception cref="ArgumentException">
    /// The arrays are inconsistent, an element has a node that does not exist or fewer than two nodes, or the
    /// weights are invalid.
    /// </exception>
    public static MetisMesh FromCsr(
        int nodeCount, ReadOnlySpan<int> elementOffsets, ReadOnlySpan<int> elementNodes,
        ReadOnlySpan<long> elementWeights = default, ReadOnlySpan<long> nodeWeights = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeCount);

        // Another thread could change the caller's arrays, so check the offsets in a copy. The nodes are read once.
        int[] offsets = elementOffsets.ToArray();
        if (offsets.Length == 0 || offsets[0] != 0)
        {
            throw new ArgumentException("elementOffsets needs one more entry than there are elements, starting with 0.", nameof(elementOffsets));
        }

        if (offsets[^1] != elementNodes.Length)
        {
            throw new ArgumentException($"The last offset is {offsets[^1]}, but must equal the length of elementNodes, {elementNodes.Length}.", nameof(elementOffsets));
        }

        var builder = new ElementBuilder(nodeCount, offsets.Length - 1, nameof(elementNodes));
        for (int i = 0; i + 1 < offsets.Length; i++)
        {
            if (offsets[i + 1] < offsets[i] || offsets[i + 1] > elementNodes.Length)
            {
                throw new ArgumentException($"elementOffsets must not decrease, but entry {i + 1} is {offsets[i + 1]}, after {offsets[i]}.", nameof(elementOffsets));
            }

            foreach (int node in elementNodes[offsets[i]..offsets[i + 1]])
            {
                builder.AddNode(node);
            }

            builder.EndElement();
        }

        return builder.Build(elementWeights.IsEmpty ? null : elementWeights.ToArray(), nodeWeights.IsEmpty ? null : nodeWeights.ToArray());
    }

    /// <summary>
    /// Splits the elements into <paramref name="partCount"/> parts, and then gives each node to a part that has
    /// one of its elements (<c>METIS_PartMeshDual</c>). Use this when the work is in the elements.
    /// </summary>
    /// <remarks>
    /// This is k-way partitioning of the graph that <see cref="ToDualGraph"/> returns, so the options and the
    /// objective are about that graph. The elements are balanced by weight. The nodes are only kept roughly even.
    /// </remarks>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="commonNodes">
    /// Number of nodes that two elements must share to be neighbours. See <see cref="ToDualGraph"/>.
    /// </param>
    /// <param name="options">
    /// Optional settings. <see langword="null"/> uses the METIS defaults. Meshes do not support
    /// <see cref="PartitionOptions.InitialPartitioning"/> or <see cref="PartitionOptions.ImbalanceTolerances"/>;
    /// use <see cref="PartitionOptions.UFactor"/> instead of the latter.
    /// </param>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public MeshPartition PartitionDual(int partCount, int commonNodes, PartitionOptions? options = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(commonNodes, 1);
        return MetisCalls.PartitionMesh(this, dual: true, partCount, commonNodes, options);
    }

    /// <summary>
    /// Splits the nodes into <paramref name="partCount"/> parts, and then gives each element to a part that has
    /// one of its nodes (<c>METIS_PartMeshNodal</c>). Use this when the work is in the nodes.
    /// </summary>
    /// <remarks>
    /// This is k-way partitioning of the graph that <see cref="ToNodalGraph"/> returns, so the options and the
    /// objective are about that graph. The nodes are balanced by weight. The elements are only kept roughly even.
    /// </remarks>
    /// <param name="partCount">Number of parts. Must be at least 1.</param>
    /// <param name="options">
    /// Optional settings. <see langword="null"/> uses the METIS defaults. Meshes do not support
    /// <see cref="PartitionOptions.InitialPartitioning"/> or <see cref="PartitionOptions.ImbalanceTolerances"/>;
    /// use <see cref="PartitionOptions.UFactor"/> instead of the latter.
    /// </param>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public MeshPartition PartitionNodal(int partCount, PartitionOptions? options = null) =>
        MetisCalls.PartitionMesh(this, dual: false, partCount, commonNodes: 1, options);

    /// <summary>
    /// Builds the dual graph (<c>METIS_MeshToDual</c>). Every element is a vertex, and two elements are
    /// neighbours when they share at least <paramref name="commonNodes"/> nodes.
    /// </summary>
    /// <remarks>The vertices have the weights of the elements. Neighbours are in the order that METIS finds them.</remarks>
    /// <param name="commonNodes">
    /// Number of nodes that two elements must share to be neighbours. To join elements that have a whole side in
    /// common, use 2 for triangles and quadrilaterals, 3 for tetrahedra and 4 for hexahedra. Use 1 to also join
    /// elements that touch in one corner. METIS always joins two elements when one of them shares all its nodes
    /// but one, which matters when a mesh mixes large and small elements.
    /// </param>
    /// <exception cref="InvalidOperationException">The graph has more entries than a .NET array can hold.</exception>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public MetisGraph ToDualGraph(int commonNodes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(commonNodes, 1);
        return MetisCalls.MeshToGraph(this, dual: true, commonNodes);
    }

    /// <summary>
    /// Builds the nodal graph (<c>METIS_MeshToNodal</c>). Every node is a vertex, and two nodes are neighbours
    /// when an element has both.
    /// </summary>
    /// <remarks>The vertices have the weights of the nodes. Neighbours are in the order that METIS finds them.</remarks>
    /// <exception cref="InvalidOperationException">The graph has more entries than a .NET array can hold.</exception>
    /// <exception cref="MetisException">METIS reported an error.</exception>
    public MetisGraph ToNodalGraph() => MetisCalls.MeshToGraph(this, dual: false, commonNodes: 1);

    internal int[] RawElementOffsets => _eptr;

    internal int[] RawElementNodes => _eind;

    /// <summary>The weights of the vertices of the dual or the nodal graph.</summary>
    internal long[]? VertexWeights(bool dual) => dual ? _elementWeights : _nodeWeights;

    /// <summary>Whether <see cref="VertexWeights"/> add up to more than the 32-bit library can handle.</summary>
    internal bool WeightsNeed64Bit(bool dual) => dual ? _elementWeightsNeed64Bit : _nodeWeightsNeed64Bit;

    /// <summary>Checks one weight per element or node. Returns whether they need the 64-bit library.</summary>
    private static bool CheckWeights(long[]? weights, int count, string paramName)
    {
        if (weights is null)
        {
            return false;
        }

        if (weights.Length != count)
        {
            throw new ArgumentException($"Expected {count} weights but got {weights.Length}.", paramName);
        }

        for (int i = 0; i < weights.Length; i++)
        {
            if (weights[i] < 0)
            {
                throw new ArgumentException($"Weights must not be negative, but entry {i} is {weights[i]}.", paramName);
            }
        }

        if (CsrValidation.FindWeightOverflow(weights, 1, default, out bool needs64Bit) is { } overflow)
        {
            throw new ArgumentException(overflow.Message, paramName);
        }

        return needs64Bit;
    }

    /// <summary>Collects the elements, so that the arrays of a mesh are always valid.</summary>
    private sealed class ElementBuilder
    {
        private readonly int _nodeCount;
        private readonly string _paramName;
        private readonly List<int> _offsets;
        private readonly List<int> _nodes = [];

        // The last element that had each node, plus 1.
        private readonly int[] _lastElement;

        public ElementBuilder(int nodeCount, int elementCount, string paramName)
        {
            _nodeCount = nodeCount;
            _paramName = paramName;
            _lastElement = new int[nodeCount];
            _offsets = new List<int>(elementCount + 1) { 0 };
        }

        public void AddNode(int node)
        {
            if ((uint)node >= (uint)_nodeCount)
            {
                throw new ArgumentException($"Element {_offsets.Count - 1} has node {node}, which is outside 0..{_nodeCount - 1}.", _paramName);
            }

            if (_lastElement[node] != _offsets.Count)
            {
                _lastElement[node] = _offsets.Count;
                _nodes.Add(node);
            }
        }

        public void EndElement()
        {
            // METIS joins an element with one node to itself in the dual graph, and cannot partition that.
            if (_nodes.Count - _offsets[^1] < 2)
            {
                throw new ArgumentException($"Element {_offsets.Count - 1} has {_nodes.Count - _offsets[^1]} different nodes, but needs at least 2.", _paramName);
            }

            _offsets.Add(_nodes.Count);
        }

        public MetisMesh Build(long[]? elementWeights, long[]? nodeWeights) =>
            new(_nodeCount, [.. _offsets], [.. _nodes], elementWeights, nodeWeights);
    }
}
