namespace SailNexus.Infrastructure.Exceptions;

/// <summary>
/// Exception thrown when the Python scraper service rejects authentication (401 Unauthorized)
/// </summary>
public class PythonServiceAuthenticationException : Exception
{
    public PythonServiceAuthenticationException()
        : base("Python scraper service authentication failed - API key may be missing or invalid")
    {
    }

    public PythonServiceAuthenticationException(string message)
        : base(message)
    {
    }

    public PythonServiceAuthenticationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
