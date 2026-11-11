namespace SailNexus.DTOs.Common;

/// <summary>
/// Standardized API response wrapper for consistent response format
/// </summary>
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public T? Data { get; set; }
    public ApiError? Error { get; set; }
    public ApiMetadata? Metadata { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Create a successful response
    /// </summary>
    public static ApiResponse<T> Ok(T data, string message = "Success")
    {
        return new ApiResponse<T>
        {
            Success = true,
            Message = message,
            Data = data
        };
    }

    /// <summary>
    /// Create a successful response with metadata
    /// </summary>
    public static ApiResponse<T> Ok(T data, ApiMetadata metadata, string message = "Success")
    {
        return new ApiResponse<T>
        {
            Success = true,
            Message = message,
            Data = data,
            Metadata = metadata
        };
    }

    /// <summary>
    /// Create an error response
    /// </summary>
    public static ApiResponse<T> Fail(string message, string? errorCode = null, object? details = null)
    {
        return new ApiResponse<T>
        {
            Success = false,
            Message = message,
            Error = new ApiError
            {
                Code = errorCode ?? "UNKNOWN_ERROR",
                Message = message,
                Details = details
            }
        };
    }

    /// <summary>
    /// Create an error response with exception details
    /// </summary>
    public static ApiResponse<T> Fail(Exception exception, string? customMessage = null)
    {
        return new ApiResponse<T>
        {
            Success = false,
            Message = customMessage ?? exception.Message,
            Error = new ApiError
            {
                Code = exception.GetType().Name,
                Message = exception.Message,
                Details = exception.StackTrace
            }
        };
    }

    /// <summary>
    /// Create a not found error response
    /// </summary>
    public static ApiResponse<T> NotFound(string message = "Resource not found")
    {
        return Fail(message, "NOT_FOUND");
    }

    /// <summary>
    /// Create a bad request error response
    /// </summary>
    public static ApiResponse<T> BadRequest(string message, object? details = null)
    {
        return Fail(message, "BAD_REQUEST", details);
    }

    /// <summary>
    /// Create a validation error response
    /// </summary>
    public static ApiResponse<T> ValidationError(string message, object? validationErrors = null)
    {
        return Fail(message, "VALIDATION_ERROR", validationErrors);
    }

    /// <summary>
    /// Create an unauthorized error response
    /// </summary>
    public static ApiResponse<T> Unauthorized(string message = "Unauthorized")
    {
        return Fail(message, "UNAUTHORIZED");
    }

    /// <summary>
    /// Create a forbidden error response
    /// </summary>
    public static ApiResponse<T> Forbidden(string message = "Forbidden")
    {
        return Fail(message, "FORBIDDEN");
    }

    /// <summary>
    /// Create an internal server error response
    /// </summary>
    public static ApiResponse<T> InternalError(string message = "An internal error occurred", object? details = null)
    {
        return Fail(message, "INTERNAL_ERROR", details);
    }

    /// <summary>
    /// Create a conflict error response
    /// </summary>
    public static ApiResponse<T> Conflict(string message, object? details = null)
    {
        return Fail(message, "CONFLICT", details);
    }

    /// <summary>
    /// Create a service unavailable error response
    /// </summary>
    public static ApiResponse<T> ServiceUnavailable(string message = "Service temporarily unavailable")
    {
        return Fail(message, "SERVICE_UNAVAILABLE");
    }
}

/// <summary>
/// Non-generic version for responses without data
/// </summary>
public class ApiResponse : ApiResponse<object>
{
    /// <summary>
    /// Create a successful response without data
    /// </summary>
    public static ApiResponse Ok(string message = "Success")
    {
        return new ApiResponse
        {
            Success = true,
            Message = message
        };
    }

    /// <summary>
    /// Create a new fail response (hides generic version)
    /// </summary>
    public static new ApiResponse Fail(string message, string? errorCode = null, object? details = null)
    {
        return new ApiResponse
        {
            Success = false,
            Message = message,
            Error = new ApiError
            {
                Code = errorCode ?? "UNKNOWN_ERROR",
                Message = message,
                Details = details
            }
        };
    }

    /// <summary>
    /// Create a not found error response
    /// </summary>
    public static new ApiResponse NotFound(string message = "Resource not found")
    {
        return Fail(message, "NOT_FOUND");
    }

    /// <summary>
    /// Create a bad request error response
    /// </summary>
    public static new ApiResponse BadRequest(string message, object? details = null)
    {
        return Fail(message, "BAD_REQUEST", details);
    }

    /// <summary>
    /// Create an internal server error response
    /// </summary>
    public static new ApiResponse InternalError(string message = "An internal error occurred", object? details = null)
    {
        return Fail(message, "INTERNAL_ERROR", details);
    }
}

/// <summary>
/// Error details for API responses
/// </summary>
public class ApiError
{
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public object? Details { get; set; }
    public string? TraceId { get; set; }
}

/// <summary>
/// Metadata for API responses (pagination, timing, etc.)
/// </summary>
public class ApiMetadata
{
    public PaginationMetadata? Pagination { get; set; }
    public TimingMetadata? Timing { get; set; }
    public Dictionary<string, object>? Additional { get; set; }
}

public class PaginationMetadata
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public int TotalCount { get; set; }
    public bool HasNext { get; set; }
    public bool HasPrevious { get; set; }
}

/// <summary>
/// Timing metadata for performance monitoring
/// </summary>
public class TimingMetadata
{
    public double ProcessingTimeMs { get; set; }
    public DateTime RequestStartTime { get; set; }
    public DateTime RequestEndTime { get; set; }
}