namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// SSL Certificate information when fetch_ssl_certificate=True
/// </summary>
public class SslCertificateDto
{
    public string? Issuer { get; set; }
    public string? Subject { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidUntil { get; set; }
    public string? SerialNumber { get; set; }
    public string? Version { get; set; }
    public List<string>? SubjectAltNames { get; set; }
    public string? Fingerprint { get; set; }
    public string? SignatureAlgorithm { get; set; }
    public string? PublicKeyAlgorithm { get; set; }
    public int? KeySize { get; set; }
    public bool IsValid { get; set; }
    public bool IsSelfSigned { get; set; }
}