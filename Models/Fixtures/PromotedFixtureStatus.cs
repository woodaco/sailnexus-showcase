namespace SailNexus.Models.Fixtures;

/// <summary>
/// Lifecycle status for a fixture promoted from a moderator-approved scrape.
/// </summary>
public enum PromotedFixtureStatus
{
    /// <summary>
    /// Row inserted, Python service has not yet written the fixture files to disk.
    /// </summary>
    Pending = 0,

    /// <summary>
    /// Python service has written page.html, metadata.json, and resources.json
    /// into <c>tests/integration/fixtures/{site}/{name}/</c>.
    /// </summary>
    Captured = 1,

    /// <summary>
    /// Python service reported an error while writing the fixture files.
    /// <see cref="PromotedFixture.LastCaptureError"/> has details.
    /// </summary>
    Failed = 2,

    /// <summary>
    /// The source listing disappeared (or was soft-deleted) and the fixture
    /// directory has been moved under <c>fixtures/archived/</c>.
    /// </summary>
    Invalidated = 3
}
