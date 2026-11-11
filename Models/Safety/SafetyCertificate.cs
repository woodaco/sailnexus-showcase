using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Safety;

public class SafetyCertificate
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string CertificateType { get; set; } = "";

    [MaxLength(100)]
    public string CertificateNumber { get; set; } = "";

    public DateTime IssueDate { get; set; }

    public DateTime ExpirationDate { get; set; }

    [MaxLength(200)]
    public string IssuingAuthority { get; set; } = "";

    public bool IsValid { get; set; } = true;

    public string? DocumentPath { get; set; }
}
