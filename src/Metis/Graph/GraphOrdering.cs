namespace Metis;

/// <summary>
/// A fill-reducing ordering computed by <see cref="MetisGraph.ComputeOrdering"/>.
/// </summary>
/// <remarks>
/// For a symmetric matrix <c>A</c> whose sparsity pattern is the graph, the reordered matrix is
/// <c>A'[i, j] = A[Permutation[i], Permutation[j]]</c>.
/// </remarks>
public sealed class GraphOrdering
{
    private readonly int[] _perm;
    private readonly int[] _iperm;

    internal GraphOrdering(int[] permutation, int[] inversePermutation)
    {
        _perm = permutation;
        _iperm = inversePermutation;
    }

    /// <summary>
    /// <c>Permutation[i]</c> is the original vertex placed at position <c>i</c> of the new order
    /// (METIS <c>perm</c>).
    /// </summary>
    public ReadOnlySpan<int> Permutation => _perm;

    /// <summary>
    /// <c>InversePermutation[v]</c> is the position of original vertex <c>v</c> in the new order
    /// (METIS <c>iperm</c>).
    /// </summary>
    public ReadOnlySpan<int> InversePermutation => _iperm;
}
