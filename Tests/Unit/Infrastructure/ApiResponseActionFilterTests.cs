using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// Contract tests for <see cref="ApiResponseActionFilter"/>, the filter that defines the
/// JSON envelope the SPA's BaseApiService.extractResponseData unwraps. The frontend half of
/// that contract is covered by frontend/src/lib/services/__tests__/baseApiService.test.ts;
/// this locks the backend half.
/// </summary>
public class ApiResponseActionFilterTests
{
    public class Dto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    private static ActionExecutedContext CreateContext(
        IActionResult? result,
        string path = "/api/listings",
        Exception? exception = null,
        DateTime? requestStartTime = null)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;
        if (requestStartTime.HasValue)
        {
            httpContext.Items["RequestStartTime"] = requestStartTime.Value;
        }

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), controller: null!)
        {
            Result = result!
        };

        if (exception != null)
        {
            context.Exception = exception;
        }

        return context;
    }

    private static ActionExecutedContext Execute(
        IActionResult? result,
        string path = "/api/listings",
        Exception? exception = null,
        DateTime? requestStartTime = null)
    {
        var context = CreateContext(result, path, exception, requestStartTime);
        new ApiResponseActionFilter().OnActionExecuted(context);
        return context;
    }

    private static ObjectResult Wrapped(ActionExecutedContext context)
        => Assert.IsAssignableFrom<ObjectResult>(context.Result);

    // ---------------------------------------------------------------
    // Success branch
    // ---------------------------------------------------------------

    [Fact]
    public void SuccessBranch_WrapsValueInStronglyTypedApiResponse()
    {
        var context = Execute(new OkObjectResult(new Dto { Id = 7, Name = "Beneteau" }));

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(200, objectResult.StatusCode);

        // The generic argument must be the concrete DTO, not object — the SPA relies on
        // the payload shape, and ApiResponse<object> would serialise identically today but
        // is a different contract.
        var response = Assert.IsType<ApiResponse<Dto>>(objectResult.Value);
        Assert.True(response.Success);
        Assert.Equal("Success", response.Message);
        Assert.Null(response.Error);
        Assert.NotNull(response.Data);
        Assert.Equal(7, response.Data!.Id);
        Assert.Equal("Beneteau", response.Data.Name);
    }

    [Fact]
    public void SuccessBranch_NullValue_UsesNonGenericApiResponseOk()
    {
        var context = Execute(new ObjectResult(null) { StatusCode = 200 });

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(200, objectResult.StatusCode);

        var response = Assert.IsType<ApiResponse>(objectResult.Value);
        Assert.True(response.Success);
        Assert.Equal("Success", response.Message);
        Assert.Null(response.Data);
        Assert.Null(response.Metadata);
    }

    [Fact]
    public void SuccessBranch_NullStatusCode_MaterialisesAs200()
    {
        var context = Execute(new ObjectResult(new Dto { Id = 1 }));

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(200, objectResult.StatusCode);
        Assert.IsType<ApiResponse<Dto>>(objectResult.Value);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    [InlineData(202)]
    [InlineData(299)]
    public void SuccessBranch_AppliesAcrossThe2xxRange(int statusCode)
    {
        var context = Execute(new ObjectResult(new Dto { Id = 3 }) { StatusCode = statusCode });

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(statusCode, objectResult.StatusCode);
        var response = Assert.IsType<ApiResponse<Dto>>(objectResult.Value);
        Assert.True(response.Success);
        Assert.Equal(3, response.Data!.Id);
    }

    [Fact]
    public void SuccessBranch_PreservesContentTypesAndDeclaredType()
    {
        var original = new ObjectResult(new Dto { Id = 1 })
        {
            StatusCode = 200,
            DeclaredType = typeof(Dto)
        };
        original.ContentTypes.Add("application/json");

        var context = Execute(original);

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(typeof(Dto), objectResult.DeclaredType);
        Assert.Contains("application/json", objectResult.ContentTypes);
    }

    [Fact]
    public void SuccessBranch_StringValue_IsWrappedAsApiResponseOfString()
    {
        var context = Execute(new OkObjectResult("pong"));

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        var response = Assert.IsType<ApiResponse<string>>(objectResult.Value);
        Assert.Equal("pong", response.Data);
    }

    // ---------------------------------------------------------------
    // Idempotency / double-wrap guard
    // ---------------------------------------------------------------

    [Fact]
    public void AlreadyWrappedGeneric_PassesThroughByReference()
    {
        var payload = ApiResponse<Dto>.Ok(new Dto { Id = 42 });
        var original = new OkObjectResult(payload);

        var context = Execute(original);

        Assert.Same(original, context.Result);
        Assert.Same(payload, Wrapped(context).Value);
    }

    [Fact]
    public void AlreadyWrappedNonGeneric_PassesThroughByReference()
    {
        var payload = ApiResponse.Ok("done");
        var original = new OkObjectResult(payload);

        var context = Execute(original);

        Assert.Same(original, context.Result);
        Assert.Same(payload, Wrapped(context).Value);
    }

    [Fact]
    public void AlreadyWrappedFailure_PassesThroughUntouchedEvenOnErrorStatus()
    {
        var payload = ApiResponse<Dto>.Fail("Email already taken", "EMAIL_TAKEN");
        var original = new ObjectResult(payload) { StatusCode = 409 };

        var context = Execute(original);

        Assert.Same(original, context.Result);
        var response = Assert.IsType<ApiResponse<Dto>>(Wrapped(context).Value);
        Assert.Equal("Email already taken", response.Message);
        Assert.Equal("EMAIL_TAKEN", response.Error!.Code);
    }

    [Fact]
    public void RunningTheFilterTwice_IsIdempotent()
    {
        var context = CreateContext(new OkObjectResult(new Dto { Id = 9 }));
        var filter = new ApiResponseActionFilter();

        filter.OnActionExecuted(context);
        var afterFirst = context.Result;
        var valueAfterFirst = ((ObjectResult)afterFirst).Value;

        filter.OnActionExecuted(context);

        Assert.Same(afterFirst, context.Result);
        Assert.Same(valueAfterFirst, Wrapped(context).Value);
        Assert.Equal(9, Assert.IsType<ApiResponse<Dto>>(valueAfterFirst).Data!.Id);
    }

    // ---------------------------------------------------------------
    // Error branch
    // ---------------------------------------------------------------

    [Theory]
    [InlineData(400, "Bad Request", "BAD_REQUEST")]
    [InlineData(401, "Unauthorized", "UNAUTHORIZED")]
    [InlineData(403, "Forbidden", "FORBIDDEN")]
    [InlineData(404, "Not Found", "NOT_FOUND")]
    [InlineData(409, "Conflict", "CONFLICT")]
    [InlineData(422, "Validation Failed", "VALIDATION_ERROR")]
    [InlineData(500, "Internal Server Error", "INTERNAL_ERROR")]
    [InlineData(502, "Bad Gateway", "BAD_GATEWAY")]
    [InlineData(503, "Service Unavailable", "SERVICE_UNAVAILABLE")]
    [InlineData(418, "An error occurred", "UNKNOWN_ERROR")]
    [InlineData(429, "An error occurred", "UNKNOWN_ERROR")]
    [InlineData(199, "An error occurred", "UNKNOWN_ERROR")]
    [InlineData(300, "An error occurred", "UNKNOWN_ERROR")]
    public void ErrorBranch_MapsStatusCodeToExactMessageAndCode(
        int statusCode, string expectedMessage, string expectedCode)
    {
        var context = Execute(new ObjectResult(new Dto { Id = 1 }) { StatusCode = statusCode });

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(statusCode, objectResult.StatusCode);

        var response = Assert.IsType<ApiResponse<object>>(objectResult.Value);
        Assert.False(response.Success);
        Assert.Equal(expectedMessage, response.Message);
        Assert.NotNull(response.Error);
        Assert.Equal(expectedCode, response.Error!.Code);
        Assert.Equal(expectedMessage, response.Error.Message);
        Assert.Null(response.Data);
        Assert.Null(response.Metadata);
    }

    /// <summary>
    /// LOCK, not an endorsement: the error branch throws away whatever the controller put in
    /// the body. A controller returning BadRequest(new { field, reason }) reaches the client
    /// as a bare {"error":"Bad Request","code":"BAD_REQUEST"}. If this test starts failing
    /// because the detail survives, that is an intentional contract change — update the SPA.
    /// </summary>
    [Fact]
    public void ErrorBranch_DiscardsControllerErrorBody()
    {
        var context = Execute(new BadRequestObjectResult(new { field = "email", reason = "taken" }));

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(400, objectResult.StatusCode);

        var response = Assert.IsType<ApiResponse<object>>(objectResult.Value);
        Assert.Equal("Bad Request", response.Message);
        Assert.Null(response.Data);
        Assert.Null(response.Error!.Details);

        // The original anonymous object is not reachable anywhere on the envelope.
        Assert.DoesNotContain("email", System.Text.Json.JsonSerializer.Serialize(response));
    }

    [Fact]
    public void ErrorBranch_DiscardsProblemDetailsToo()
    {
        var problem = new ValidationProblemDetails { Title = "One or more validation errors" };
        problem.Errors.Add("Email", new[] { "Required" });

        var context = Execute(new ObjectResult(problem) { StatusCode = 422 });

        var response = Assert.IsType<ApiResponse<object>>(Wrapped(context).Value);
        Assert.Equal("Validation Failed", response.Message);
        Assert.Null(response.Data);
    }

    [Fact]
    public void ErrorBranch_NullValue_StillProducesFailEnvelope()
    {
        var context = Execute(new ObjectResult(null) { StatusCode = 500 });

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(500, objectResult.StatusCode);
        var response = Assert.IsType<ApiResponse<object>>(objectResult.Value);
        Assert.False(response.Success);
        Assert.Equal("Internal Server Error", response.Message);
        Assert.Equal("INTERNAL_ERROR", response.Error!.Code);
    }

    // ---------------------------------------------------------------
    // Exception short-circuit
    // ---------------------------------------------------------------

    [Fact]
    public void ExceptionPresent_LeavesResultUntouched()
    {
        var original = new OkObjectResult(new Dto { Id = 5 });

        var context = Execute(original, exception: new InvalidOperationException("boom"));

        Assert.Same(original, context.Result);
        var dto = Assert.IsType<Dto>(Wrapped(context).Value);
        Assert.Equal(5, dto.Id);
    }

    [Fact]
    public void ExceptionPresent_DoesNotWrapErrorStatusEither()
    {
        var original = new ObjectResult(new Dto { Id = 5 }) { StatusCode = 500 };

        var context = Execute(original, exception: new InvalidOperationException("boom"));

        Assert.Same(original, context.Result);
    }

    // ---------------------------------------------------------------
    // Path skip list (case-SENSITIVE StartsWith — unlike the rest of the codebase)
    // ---------------------------------------------------------------

    [Theory]
    [InlineData("/api/python-scraper")]
    [InlineData("/api/python-scraper/callback")]
    [InlineData("/api/python-scrapers-other")]
    public void PythonScraperPaths_AreSkipped(string path)
    {
        var original = new OkObjectResult(new Dto { Id = 1 });

        var context = Execute(original, path: path);

        Assert.Same(original, context.Result);
    }

    /// <summary>
    /// LOCK of a known inconsistency: the skip uses a case-SENSITIVE StartsWith while every
    /// other skip-list in the codebase uses OrdinalIgnoreCase, so an uppercased route escapes
    /// the skip and gets wrapped.
    /// </summary>
    [Theory]
    [InlineData("/API/Python-Scraper/callback")]
    [InlineData("/Api/python-scraper/callback")]
    public void PythonScraperPaths_SkipIsCaseSensitive_SoUppercasedPathIsStillWrapped(string path)
    {
        var context = Execute(new OkObjectResult(new Dto { Id = 1 }), path: path);

        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.IsType<ApiResponse<Dto>>(objectResult.Value);
    }

    [Theory]
    [InlineData("/api/listings")]
    [InlineData("/x/api/python-scraper")]
    [InlineData("/")]
    public void NonSkippedPaths_AreWrapped(string path)
    {
        var context = Execute(new OkObjectResult(new Dto { Id = 1 }), path: path);

        Assert.IsType<ApiResponse<Dto>>(Wrapped(context).Value);
    }

    // ---------------------------------------------------------------
    // Non-ObjectResult passthrough — the documented envelope asymmetry
    // ---------------------------------------------------------------

    public static TheoryData<IActionResult> NonObjectResults() => new()
    {
        new NoContentResult(),
        new NotFoundResult(),
        new EmptyResult(),
        new UnauthorizedResult(),
        new StatusCodeResult(500),
        new ContentResult { Content = "hi" },
    };

    [Theory]
    [MemberData(nameof(NonObjectResults))]
    public void NonObjectResults_AreLeftUnwrapped(IActionResult result)
    {
        var context = Execute(result);

        Assert.Same(result, context.Result);
    }

    [Fact]
    public void NotFoundObjectResult_IsWrapped_WhileNotFoundResultIsNot()
    {
        var bare = new NotFoundResult();
        var bareContext = Execute(bare);
        Assert.Same(bare, bareContext.Result);

        var withBody = new NotFoundObjectResult(new { id = 1 });
        var bodyContext = Execute(withBody);
        var objectResult = Assert.IsType<ObjectResult>(bodyContext.Result);
        Assert.NotSame(withBody, objectResult);
        var response = Assert.IsType<ApiResponse<object>>(objectResult.Value);
        Assert.Equal("Not Found", response.Message);
        Assert.Equal("NOT_FOUND", response.Error!.Code);
    }

    [Fact]
    public void NullResult_IsLeftAlone()
    {
        var context = Execute(result: null);

        Assert.Null(context.Result);
    }

    // ---------------------------------------------------------------
    // Pagination metadata
    // ---------------------------------------------------------------

    [Fact]
    public void Pagination_IsProjectedFromPagedResult()
    {
        var paged = new PagedResult<Dto>
        {
            Items = new List<Dto> { new() { Id = 1 } },
            TotalCount = 45,
            Page = 2,
            PageSize = 20,
            TotalPages = 3
        };

        var context = Execute(new OkObjectResult(paged));

        var response = Assert.IsType<ApiResponse<PagedResult<Dto>>>(Wrapped(context).Value);
        var pagination = response.Metadata!.Pagination;
        Assert.NotNull(pagination);
        Assert.Equal(2, pagination!.Page);
        Assert.Equal(20, pagination.PageSize);
        Assert.Equal(3, pagination.TotalPages);
        Assert.Equal(45, pagination.TotalCount);
        Assert.True(pagination.HasNext);
        Assert.True(pagination.HasPrevious);
    }

    [Theory]
    [InlineData(1, 3, true, false)]
    [InlineData(2, 3, true, true)]
    [InlineData(3, 3, false, true)]
    [InlineData(1, 1, false, false)]
    [InlineData(1, 0, false, false)]
    [InlineData(4, 3, false, true)]
    public void Pagination_HasNextAndHasPreviousBoundaries(
        int page, int totalPages, bool expectedHasNext, bool expectedHasPrevious)
    {
        var paged = new PagedResult<Dto>
        {
            TotalCount = totalPages * 20,
            Page = page,
            PageSize = 20,
            TotalPages = totalPages
        };

        var context = Execute(new OkObjectResult(paged));

        var response = Assert.IsType<ApiResponse<PagedResult<Dto>>>(Wrapped(context).Value);
        var pagination = response.Metadata!.Pagination!;
        Assert.Equal(expectedHasNext, pagination.HasNext);
        Assert.Equal(expectedHasPrevious, pagination.HasPrevious);
    }

    [Fact]
    public void Pagination_EmptyResultSet()
    {
        var paged = PagedResult<Dto>.Create(new List<Dto>(), totalCount: 0, page: 1, pageSize: 20);
        Assert.Equal(0, paged.TotalPages);

        var context = Execute(new OkObjectResult(paged));

        var response = Assert.IsType<ApiResponse<PagedResult<Dto>>>(Wrapped(context).Value);
        var pagination = response.Metadata!.Pagination!;
        Assert.Equal(0, pagination.TotalCount);
        Assert.Equal(0, pagination.TotalPages);
        Assert.Equal(1, pagination.Page);
        Assert.False(pagination.HasNext);
        Assert.False(pagination.HasPrevious);
    }

    [Fact]
    public void Pagination_IsNullForNonPagedValues()
    {
        var context = Execute(new OkObjectResult(new Dto { Id = 1 }));

        var response = Assert.IsType<ApiResponse<Dto>>(Wrapped(context).Value);
        Assert.NotNull(response.Metadata);
        Assert.Null(response.Metadata!.Pagination);
    }

    [Fact]
    public void Pagination_IsNullForAPlainListValue()
    {
        var context = Execute(new OkObjectResult(new List<Dto> { new() { Id = 1 } }));

        var response = Assert.IsType<ApiResponse<List<Dto>>>(Wrapped(context).Value);
        Assert.Null(response.Metadata!.Pagination);
    }

    [Fact]
    public void Pagination_IsNotProducedOnTheErrorBranch()
    {
        var paged = new PagedResult<Dto> { TotalCount = 45, Page = 2, PageSize = 20, TotalPages = 3 };

        var context = Execute(new ObjectResult(paged) { StatusCode = 500 });

        var response = Assert.IsType<ApiResponse<object>>(Wrapped(context).Value);
        Assert.Null(response.Metadata);
    }

    // ---------------------------------------------------------------
    // Timing metadata
    // ---------------------------------------------------------------

    [Fact]
    public void Timing_IsPopulatedFromRequestStartTimeItem()
    {
        var start = DateTime.UtcNow.AddMilliseconds(-500);

        var context = Execute(new OkObjectResult(new Dto { Id = 1 }), requestStartTime: start);

        var response = Assert.IsType<ApiResponse<Dto>>(Wrapped(context).Value);
        var timing = response.Metadata!.Timing;
        Assert.NotNull(timing);
        Assert.Equal(start, timing!.RequestStartTime);
        Assert.True(timing.ProcessingTimeMs >= 500, $"ProcessingTimeMs was {timing.ProcessingTimeMs}");
        Assert.True(timing.RequestEndTime >= start);
        Assert.Equal(
            (timing.RequestEndTime - timing.RequestStartTime).TotalMilliseconds,
            timing.ProcessingTimeMs);
    }

    [Fact]
    public void Timing_IsNullWhenRequestStartTimeIsAbsent()
    {
        var context = Execute(new OkObjectResult(new Dto { Id = 1 }));

        var response = Assert.IsType<ApiResponse<Dto>>(Wrapped(context).Value);
        Assert.NotNull(response.Metadata);
        Assert.Null(response.Metadata!.Timing);
    }

    [Fact]
    public void Timing_IsNullWhenRequestStartTimeIsNotADateTime()
    {
        var context = CreateContext(new OkObjectResult(new Dto { Id = 1 }));
        context.HttpContext.Items["RequestStartTime"] = "not-a-datetime";

        new ApiResponseActionFilter().OnActionExecuted(context);

        var response = Assert.IsType<ApiResponse<Dto>>(Wrapped(context).Value);
        Assert.Null(response.Metadata!.Timing);
    }

    [Fact]
    public void Timing_IsNotProducedOnTheErrorBranch()
    {
        var start = DateTime.UtcNow.AddMilliseconds(-500);

        var context = Execute(new ObjectResult(new Dto()) { StatusCode = 403 }, requestStartTime: start);

        var response = Assert.IsType<ApiResponse<object>>(Wrapped(context).Value);
        Assert.Null(response.Metadata);
    }

    // ---------------------------------------------------------------
    // Golden: the serialised envelope shape the SPA parses
    // ---------------------------------------------------------------

    [Fact]
    public void Golden_SuccessEnvelopeSerialisesWithTheExpectedKeys()
    {
        var context = Execute(new OkObjectResult(new Dto { Id = 7, Name = "Beneteau" }));

        var json = System.Text.Json.JsonSerializer.Serialize(
            Wrapped(context).Value,
            new System.Text.Json.JsonSerializerOptions());

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("Success").GetBoolean());
        Assert.Equal("Success", root.GetProperty("Message").GetString());
        Assert.Equal(7, root.GetProperty("Data").GetProperty("Id").GetInt32());
        Assert.Equal("Beneteau", root.GetProperty("Data").GetProperty("Name").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, root.GetProperty("Error").ValueKind);
        Assert.True(root.TryGetProperty("Timestamp", out _));
    }

    [Fact]
    public void Golden_ErrorEnvelopeSerialisesWithTheExpectedKeys()
    {
        var context = Execute(new ObjectResult(new Dto()) { StatusCode = 409 });

        var json = System.Text.Json.JsonSerializer.Serialize(Wrapped(context).Value);

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.False(root.GetProperty("Success").GetBoolean());
        Assert.Equal("Conflict", root.GetProperty("Message").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, root.GetProperty("Data").ValueKind);
        var error = root.GetProperty("Error");
        Assert.Equal("CONFLICT", error.GetProperty("Code").GetString());
        Assert.Equal("Conflict", error.GetProperty("Message").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, error.GetProperty("Details").ValueKind);
    }

    // ---------------------------------------------------------------
    // Determinism over a seeded corpus of status codes
    // ---------------------------------------------------------------

    [Fact]
    public void Determinism_SameInputProducesTheSameEnvelopeAcrossStatusCodes()
    {
        var random = new Random(20260822);
        var filter = new ApiResponseActionFilter();

        for (var i = 0; i < 200; i++)
        {
            var statusCode = random.Next(100, 600);

            string Run()
            {
                var context = CreateContext(new ObjectResult(new Dto { Id = 1, Name = "x" }) { StatusCode = statusCode });
                filter.OnActionExecuted(context);
                var objectResult = (ObjectResult)context.Result;
                var value = objectResult.Value!;
                var isSuccess = statusCode >= 200 && statusCode < 300;

                Assert.Equal(statusCode, objectResult.StatusCode);
                Assert.Equal(isSuccess ? typeof(ApiResponse<Dto>) : typeof(ApiResponse<object>), value.GetType());

                var success = (bool)value.GetType().GetProperty("Success")!.GetValue(value)!;
                var message = (string)value.GetType().GetProperty("Message")!.GetValue(value)!;
                Assert.Equal(isSuccess, success);
                return $"{statusCode}|{success}|{message}";
            }

            Assert.Equal(Run(), Run());
        }
    }
}
