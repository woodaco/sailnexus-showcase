namespace SailNexus.Models.ModelLab;

/// <summary>
/// Lifecycle status of a <see cref="ModelComparisonRun"/>.
///
/// Persisted as an <c>int</c> column for compact storage and index-
/// friendly filtering. Values are stable across releases — do not
/// renumber without a migration that rewrites the column.
/// </summary>
public enum ModelComparisonRunStatus
{
    /// <summary>Run was created and the Python subprocess is executing it.</summary>
    Running = 0,

    /// <summary>All model extractions finished successfully and results were persisted.</summary>
    Complete = 1,

    /// <summary>Run terminated with an error (Python subprocess failed, callback never arrived, etc.).</summary>
    Failed = 2,

    /// <summary>Run was explicitly cancelled by the operator via the cancel endpoint.</summary>
    Cancelled = 3,
}
