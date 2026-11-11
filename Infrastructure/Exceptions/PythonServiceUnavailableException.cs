namespace SailNexus.Infrastructure.Exceptions;

/// <summary>
/// Exception thrown when the Python scraper service is unreachable (connection refused, DNS failure, etc.)
/// </summary>
public class PythonServiceUnavailableException : ServiceUnavailableException
{
    public PythonServiceUnavailableException()
        : base("Python scraper service is unavailable")
    {
        ServiceName = "PythonScraperService";
    }

    public PythonServiceUnavailableException(string message)
        : base(message)
    {
        ServiceName = "PythonScraperService";
    }

    public PythonServiceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
        ServiceName = "PythonScraperService";
    }
}
