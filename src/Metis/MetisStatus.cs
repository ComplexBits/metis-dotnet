namespace Metis;

/// <summary>
/// Return codes of the METIS API functions (<c>rstatus_et</c> in <c>metis.h</c>).
/// </summary>
public enum MetisStatus
{
    /// <summary>The call completed normally (<c>METIS_OK</c>).</summary>
    Ok = 1,

    /// <summary>The inputs or options were invalid (<c>METIS_ERROR_INPUT</c>).</summary>
    ErrorInput = -2,

    /// <summary>METIS could not allocate the memory it needed (<c>METIS_ERROR_MEMORY</c>).</summary>
    ErrorMemory = -3,

    /// <summary>Some other error occurred (<c>METIS_ERROR</c>).</summary>
    Error = -4,
}
