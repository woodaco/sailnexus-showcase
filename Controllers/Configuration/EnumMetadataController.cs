using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Filters;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using SailNexus.Infrastructure;
using SailNexus.Constants;
namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class EnumMetadataController : ApiControllerBase
{
    private readonly ILogger<EnumMetadataController> _logger;
    private readonly ICacheService _cacheService;

    // Module-level ETag cache. Enum metadata is derived from compiled types,
    // so it is stable for the process lifetime. Computed lazily on first hit.
    private static string? _cachedETag;
    private static string? _cachedSerializedBody;
    private static readonly object _etagLock = new();

    public EnumMetadataController(
        ILogger<EnumMetadataController> logger,
        ICacheService cacheService)
    {
        _logger = logger;
        _cacheService = cacheService;
    }

    [HttpGet]
    // Pure read of compile-time enum reference data (names/values only — no
    // user, tenant, or business data; see BuildEnumMetadata). Guests need it
    // to render filter labels on the public /boat-listings page, so this GET
    // is explicitly anonymous (the class-level [Authorize] still secures any
    // future write actions). Fixes the 401 console error on public pages.
    [AllowAnonymous]
    // VaryByQueryKeys was removed: it requires UseResponseCaching() middleware,
    // which is not registered in this app's pipeline (the framework rejects
    // the request with HTTP 400 "'VaryByQueryKeys' requires the response cache
    // middleware" otherwise). The endpoint takes no query parameters anyway —
    // ETag-based caching below is the authoritative cache layer.
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> GetEnumMetadata(CancellationToken cancellationToken = default)
    {
        try
        {
            var metadata = await _cacheService.GetOrSetAsync(
                "enum:metadata",
                () => Task.FromResult(BuildEnumMetadata()),
                TimeSpan.FromHours(24),
                cancellationToken);

            var (etag, serialized) = GetOrComputeETag(metadata);

            // 304 short-circuit when client's If-None-Match matches.
            var ifNoneMatch = Request.Headers.IfNoneMatch.ToString();
            if (!string.IsNullOrEmpty(ifNoneMatch) && ifNoneMatch == etag)
            {
                Response.Headers.ETag = etag;
                return StatusCode(StatusCodes.Status304NotModified);
            }

            Response.Headers.ETag = etag;
            Response.ContentType = "application/json; charset=utf-8";
            return Content(serialized, "application/json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error building enum metadata");
            return StatusCode(500, new { error = "Failed to build enum metadata" });
        }
    }

    private static (string etag, string serialized) GetOrComputeETag(List<object> metadata)
    {
        if (_cachedETag is not null && _cachedSerializedBody is not null)
        {
            return (_cachedETag, _cachedSerializedBody);
        }

        lock (_etagLock)
        {
            if (_cachedETag is not null && _cachedSerializedBody is not null)
            {
                return (_cachedETag, _cachedSerializedBody);
            }

            var serialized = JsonSerializer.Serialize(metadata);
            var hashBytes = SHA1.HashData(Encoding.UTF8.GetBytes(serialized));
            var hex = Convert.ToHexString(hashBytes).ToLowerInvariant();
            // Strong ETag in quoted form per RFC 7232.
            _cachedETag = $"\"{hex}\"";
            _cachedSerializedBody = serialized;
            return (_cachedETag, _cachedSerializedBody);
        }
    }

    private static List<object> BuildEnumMetadata()
    {
        var jsonOptions = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() }
        };

        var enumTypes = Assembly.GetAssembly(typeof(SailNexus.Models.Enums.CreditTier))!
            .GetTypes()
            .Where(t => t.IsEnum && t.Namespace == "SailNexus.Models.Enums")
            .OrderBy(t => t.Name)
            .ToList();

        var result = new List<object>();

        foreach (var enumType in enumTypes)
        {
            var values = Enum.GetValues(enumType)
                .Cast<object>()
                .Select(value => new
                {
                    name = Enum.GetName(enumType, value)!,
                    intValue = Convert.ToInt32(value),
                    serializedName = JsonSerializer.Serialize(value, enumType, jsonOptions).Trim('"')
                })
                .ToList();

            result.Add(new
            {
                name = enumType.Name,
                values
            });
        }

        return result;
    }
}
