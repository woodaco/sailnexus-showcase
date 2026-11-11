namespace SailNexus.Models.Configuration;

public class SecurityHeadersConfiguration
{
    public bool EnableStrictTransportSecurity { get; set; } = true;
    public bool EnableContentSecurityPolicy { get; set; } = true;
    public bool EnableReferrerPolicy { get; set; } = true;
    public string ContentSecurityPolicy { get; set; } = "default-src 'self'";
    public int StrictTransportSecurityMaxAge { get; set; } = 31536000; // 1 year
}

public class InputValidationConfiguration
{
    public int MaxRequestSize { get; set; } = 104857600; // 100 MB
    public int MaxStringLength { get; set; } = 8192;
    public bool EnableSqlInjectionDetection { get; set; } = true;
    public bool EnableXssDetection { get; set; } = true;
}

// ApiSecurityConfiguration is defined in Infrastructure/ApiSecurityMiddleware.cs
