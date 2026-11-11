#nullable enable
namespace SailNexus.DTOs.Enrichment;

public enum EnrichmentOutcome
{
    Success = 0,
    NoMatch = 1,
    Blocked = 2,
    Error = 3,
}
