using SailNexus.Models.Enums;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Export;

public interface IExportService
{
    Task<byte[]> ExportBoatsAsync(List<BoatListing> boats, ExportFormat format);
    Task<byte[]> GenerateExcelExportAsync(List<BoatListing> boats);
    Task<byte[]> GenerateCsvExportAsync(List<BoatListing> boats);
    Task<byte[]> GeneratePdfExportAsync(List<BoatListing> boats);
    Task<byte[]> GenerateAuditCsvExportAsync(List<Models.Analytics.AdminAudit> auditLogs);
}
