using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SailNexus.DTOs.Common;

namespace SailNexus.Infrastructure;

/// <summary>
/// Action filter to automatically wrap API responses in standard format
/// </summary>
public class ApiResponseActionFilter : ActionFilterAttribute
{
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        // Skip if there's an exception - let error handling middleware deal with it
        if (context.Exception != null)
        {
            base.OnActionExecuted(context);
            return;
        }

        // Skip python-scraper callback endpoints to avoid wrapping responses
        var path = context.HttpContext.Request.Path.Value;
        if (path != null && path.StartsWith("/api/python-scraper"))
        {
            base.OnActionExecuted(context);
            return;
        }

        // Skip if already wrapped in ApiResponse
        if (context.Result is ObjectResult objectResult)
        {
            var resultType = objectResult.Value?.GetType();
            if (resultType != null && IsApiResponseType(resultType))
            {
                base.OnActionExecuted(context);
                return;
            }

            // Wrap the response
            var wrappedResponse = WrapResponse(objectResult, context);
            context.Result = wrappedResponse;
        }

        base.OnActionExecuted(context);
    }

    private static bool IsApiResponseType(Type type)
    {
        if (type.IsGenericType)
        {
            var genericType = type.GetGenericTypeDefinition();
            return genericType == typeof(ApiResponse<>);
        }

        return type == typeof(ApiResponse);
    }

    private static ObjectResult WrapResponse(ObjectResult originalResult, ActionExecutedContext context)
    {
        var statusCode = originalResult.StatusCode ?? 200;
        var value = originalResult.Value;

        // Create wrapped response based on status code
        object wrappedResponse;

        if (statusCode >= 200 && statusCode < 300)
        {
            // Success response
            var metadata = CreateMetadata(context);

            if (value != null)
            {
                var responseType = typeof(ApiResponse<>).MakeGenericType(value.GetType());
                var okMethod = responseType.GetMethod("Ok", new[] { value.GetType(), typeof(ApiMetadata), typeof(string) });
                wrappedResponse = okMethod?.Invoke(null, new object[] { value, metadata, "Success" })
                                  ?? ApiResponse<object>.Ok(value, metadata);
            }
            else
            {
                wrappedResponse = ApiResponse.Ok();
            }
        }
        else
        {
            // Error response
            var errorMessage = GetErrorMessage(statusCode);
            wrappedResponse = ApiResponse<object>.Fail(errorMessage, GetErrorCode(statusCode));
        }

        return new ObjectResult(wrappedResponse)
        {
            StatusCode = statusCode,
            ContentTypes = originalResult.ContentTypes,
            DeclaredType = originalResult.DeclaredType
        };
    }

    private static ApiMetadata CreateMetadata(ActionExecutedContext context)
    {
        var metadata = new ApiMetadata();

        // Add timing information if available
        var startTime = context.HttpContext.Items["RequestStartTime"] as DateTime?;
        if (startTime.HasValue)
        {
            var endTime = DateTime.UtcNow;
            metadata.Timing = new TimingMetadata
            {
                RequestStartTime = startTime.Value,
                RequestEndTime = endTime,
                ProcessingTimeMs = (endTime - startTime.Value).TotalMilliseconds
            };
        }

        // Add pagination metadata if this is a paginated response
        var paginationInfo = ExtractPaginationInfo(context);
        if (paginationInfo != null)
        {
            metadata.Pagination = paginationInfo;
        }

        return metadata;
    }

    private static PaginationMetadata? ExtractPaginationInfo(ActionExecutedContext context)
    {
        if (context.Result is ObjectResult objectResult && objectResult.Value != null)
        {
            var value = objectResult.Value;
            var valueType = value.GetType();

            // Check if it's a PagedResult
            if (valueType.IsGenericType && valueType.Name.StartsWith("PagedResult"))
            {
                var totalCountProp = valueType.GetProperty("TotalCount");
                var pageProp = valueType.GetProperty("Page");
                var pageSizeProp = valueType.GetProperty("PageSize");
                var totalPagesProp = valueType.GetProperty("TotalPages");

                if (totalCountProp != null && pageProp != null && pageSizeProp != null && totalPagesProp != null)
                {
                    var totalCount = (int)(totalCountProp.GetValue(value) ?? 0);
                    var page = (int)(pageProp.GetValue(value) ?? 1);
                    var pageSize = (int)(pageSizeProp.GetValue(value) ?? 20);
                    var totalPages = (int)(totalPagesProp.GetValue(value) ?? 1);

                    return new PaginationMetadata
                    {
                        Page = page,
                        PageSize = pageSize,
                        TotalPages = totalPages,
                        TotalCount = totalCount,
                        HasNext = page < totalPages,
                        HasPrevious = page > 1
                    };
                }
            }
        }

        return null;
    }

    private static string GetErrorMessage(int statusCode)
    {
        return statusCode switch
        {
            400 => "Bad Request",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            409 => "Conflict",
            422 => "Validation Failed",
            500 => "Internal Server Error",
            502 => "Bad Gateway",
            503 => "Service Unavailable",
            _ => "An error occurred"
        };
    }

    private static string GetErrorCode(int statusCode)
    {
        return statusCode switch
        {
            400 => "BAD_REQUEST",
            401 => "UNAUTHORIZED",
            403 => "FORBIDDEN",
            404 => "NOT_FOUND",
            409 => "CONFLICT",
            422 => "VALIDATION_ERROR",
            500 => "INTERNAL_ERROR",
            502 => "BAD_GATEWAY",
            503 => "SERVICE_UNAVAILABLE",
            _ => "UNKNOWN_ERROR"
        };
    }
}
