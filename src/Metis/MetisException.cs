namespace Metis;

/// <summary>
/// Thrown when a METIS routine called through the high-level API returns an error status.
/// </summary>
public sealed class MetisException : Exception
{
    /// <summary>Creates an exception for a METIS error status.</summary>
    /// <param name="status">The status code METIS returned.</param>
    /// <param name="function">The METIS function that failed, for example <c>METIS_PartGraphKway</c>.</param>
    public MetisException(MetisStatus status, string function)
        : base(CreateMessage(status, function))
    {
        Status = status;
        Function = function;
    }

    /// <summary>The status code METIS returned.</summary>
    public MetisStatus Status { get; }

    /// <summary>The METIS function that failed.</summary>
    public string Function { get; }

    internal static void ThrowIfFailed(MetisStatus status, string function)
    {
        if (status != MetisStatus.Ok)
        {
            throw new MetisException(status, function);
        }
    }

    private static string CreateMessage(MetisStatus status, string function) => status switch
    {
        MetisStatus.ErrorInput => $"{function} rejected its input or options (METIS_ERROR_INPUT).",
        MetisStatus.ErrorMemory => $"{function} ran out of memory (METIS_ERROR_MEMORY).",
        MetisStatus.Error => $"{function} failed (METIS_ERROR).",
        _ => $"{function} returned unexpected status {(int)status}.",
    };
}
