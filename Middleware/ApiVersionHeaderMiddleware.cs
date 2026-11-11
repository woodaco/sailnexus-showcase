using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace SailNexus.Middleware
{
    /// <summary>
    /// Appends X-API-Version to every response. Version is sourced from
    /// configuration ("Api:Version") if set, otherwise from the entry
    /// assembly's <see cref="AssemblyInformationalVersionAttribute"/>,
    /// falling back to the assembly version. Resolved once at startup.
    /// </summary>
    public sealed class ApiVersionHeaderMiddleware
    {
        private const string HeaderName = "X-API-Version";

        private readonly RequestDelegate _next;
        private readonly StringValues _version;

        public ApiVersionHeaderMiddleware(RequestDelegate next, IConfiguration configuration)
        {
            _next = next;
            _version = new StringValues(ResolveVersion(configuration));
        }

        public Task InvokeAsync(HttpContext context)
        {
            // Header must be written before the response starts. Response
            // bodies can begin streaming at any point inside _next, so we
            // register an OnStarting callback to set the header just in
            // time and only if no downstream component has already set it.
            context.Response.OnStarting(static state =>
            {
                var (response, headerName, value) = ((HttpResponse, string, StringValues))state;
                if (!response.Headers.ContainsKey(headerName))
                {
                    response.Headers[headerName] = value;
                }
                return Task.CompletedTask;
            }, (context.Response, HeaderName, _version));

            return _next(context);
        }

        private static string ResolveVersion(IConfiguration configuration)
        {
            var configured = configuration["Api:Version"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return configured;
            }

            var assembly = Assembly.GetEntryAssembly() ?? typeof(ApiVersionHeaderMiddleware).Assembly;
            var informational = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;

            if (!string.IsNullOrWhiteSpace(informational))
            {
                // Strip SourceLink build metadata suffix (e.g. "+abc123") so
                // the header carries a clean semver-ish value.
                var plus = informational.IndexOf('+');
                return plus >= 0 ? informational[..plus] : informational;
            }

            return assembly.GetName().Version?.ToString() ?? "unknown";
        }
    }
}
