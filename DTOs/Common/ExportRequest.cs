using SailNexus.DTOs.Boats;
using SailNexus.Models.Enums;

namespace SailNexus.DTOs.Common;

public class ExportRequest
{
    public BoatListingSearchRequest SearchRequest { get; set; } = new();
    public ExportFormat Format { get; set; } = ExportFormat.Csv;
}