namespace SailNexus.Infrastructure.Exceptions;

public class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException() : base("Service is temporarily unavailable")
    {
    }

    public ServiceUnavailableException(string message) : base(message)
    {
    }

    public ServiceUnavailableException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public string ServiceName { get; set; } = "";
    public TimeSpan? RetryAfter { get; set; }
}
