// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the cross-section configuration import/export pipeline used by the
// admin Settings → Import/Export drawer. Pulls each section through its
// own narrow manager rather than re-implementing the read/write, so the
// import path goes through the same validation and PythonConfigReload
// fan-out as a one-section admin edit.

using SailNexus.DTOs.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IConfigurationImportExportManager
{
    /// <summary>Exports configuration sections to a portable format. Sensitive data (API keys, connection strings) is excluded.</summary>
    Task<ConfigurationExportDto> ExportConfigurationAsync(List<string>? sectionsToExport = null, bool includeMetadata = true, CancellationToken cancellationToken = default);

    /// <summary>When validateOnly is true, no changes are applied and only validation results are returned.</summary>
    Task<ConfigurationImportResult> ImportConfigurationAsync(ConfigurationExportDto import, bool validateOnly = false, List<string>? sectionsToImport = null, CancellationToken cancellationToken = default);

    Task<ConfigurationImportResult> ValidateConfigurationImportAsync(ConfigurationExportDto import, CancellationToken cancellationToken = default);
}
