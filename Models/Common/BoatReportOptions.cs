namespace SailNexus.Models.Common;

public class BoatReportOptions
{
    public bool IncludeImages { get; set; } = true;
    public bool IncludeDocuments { get; set; } = true;
    public bool IncludeMaintenanceHistory { get; set; } = true;
    public bool IncludeSurveyReports { get; set; } = true;
    public bool IncludeInsuranceRecords { get; set; } = true;
    public bool IncludeRegistrationInfo { get; set; } = true;
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? CustomTemplate { get; set; }
}
