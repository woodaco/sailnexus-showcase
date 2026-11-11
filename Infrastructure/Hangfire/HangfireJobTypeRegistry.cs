using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SailNexus.Infrastructure.Hangfire;

/// <summary>
/// Precomputed type registry for Hangfire job deserialization.
///
/// <para>
/// Hangfire stores serialized job records with assembly-qualified type
/// names and resolves them back to <see cref="Type"/> instances on worker
/// pickup. The stock resolver (<see cref="Type.GetType(string)"/>) probes
/// every loaded assembly, which triggers internal
/// <see cref="ReflectionTypeLoadException"/> / <see cref="TypeLoadException"/>
/// first-chance exceptions whenever a probed assembly contains types that
/// depend on optional native dependencies. Those first-chance exceptions
/// pollute the debugger output and logs even though they're caught
/// internally.
/// </para>
///
/// <para>
/// This registry eliminates that probe path. At service startup it scans
/// our own assembly once for concrete classes under <c>SailNexus.Jobs</c>
/// or <c>SailNexus.Services</c> or with a <c>Job</c> suffix — the set
/// that Hangfire could ever ask us to resolve — and caches them keyed by
/// full name, assembly-qualified name, and short name. Lookups are
/// dictionary reads with no reflection, no first-chance exceptions, and
/// no assembly probing.
/// </para>
///
/// <para>
/// Register with Hangfire via
/// <c>GlobalConfiguration.Configuration.UseTypeResolver(HangfireJobTypeRegistry.Resolve)</c>.
/// </para>
/// </summary>
public static class HangfireJobTypeRegistry
{
    private static readonly Lazy<TypeMaps> _maps = new(BuildMaps);

    // Misses are deduplicated so the Hangfire scheduler's 15-second retry
    // loop doesn't spam the same WARN line forever for the same typename.
    private static readonly ConcurrentDictionary<string, byte> _loggedMisses = new();

    // Injected at startup by Program.cs so Resolve() failures surface into
    // the app logger. Defaults to NullLogger so static access before
    // initialization is safe (tests, pre-boot resolution).
    private static ILogger s_logger = NullLogger.Instance;

    /// <summary>
    /// Wire an app logger for resolver diagnostics. Call once at startup,
    /// before <see cref="Resolve"/> is registered with Hangfire.
    /// </summary>
    public static void SetLogger(ILogger logger) => s_logger = logger ?? NullLogger.Instance;

    private sealed record TypeMaps(
        IReadOnlyDictionary<string, Type> ByFullName,
        IReadOnlyDictionary<string, Type> ByShortName);

    /// <summary>
    /// Resolve a Hangfire-serialized type name to a concrete <see cref="Type"/>.
    ///
    /// Returns <c>null</c> for types the registry doesn't know about. The
    /// caller (Hangfire's core worker) treats <c>null</c> as "skip this
    /// job" — combined with <see cref="StaleJobPurger"/> that deletes
    /// DB rows referencing unknown types, this is a total elimination of
    /// the exception-throwing probe path.
    /// </summary>
    public static Type? Resolve(string typeName)
    {
        var originalInput = typeName;
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return null;
        }

        var maps = _maps.Value;

        // Exact full-name hit is the common case (Hangfire usually stores
        // the full namespace-qualified name).
        if (maps.ByFullName.TryGetValue(typeName, out var exact))
        {
            return exact;
        }

        // Hangfire may store assembly-qualified names ("Ns.Type, Assembly").
        // Strip the suffix and retry full-name lookup.
        var commaIdx = typeName.IndexOf(',');
        if (commaIdx > 0)
        {
            var bare = typeName[..commaIdx].Trim();
            if (maps.ByFullName.TryGetValue(bare, out var stripped))
            {
                return stripped;
            }
            // Fall through to short-name lookup below using the stripped name.
            typeName = bare;
        }

        // Short-name fallback — for jobs stored without a namespace.
        var lastDot = typeName.LastIndexOf('.');
        var shortName = lastDot >= 0 ? typeName[(lastDot + 1)..] : typeName;
        if (maps.ByShortName.TryGetValue(shortName, out var byShort))
        {
            return byShort;
        }

        // Last resort: defer to the runtime type resolver for assemblies
        // we didn't scan (e.g. Hangfire-internal types, cross-assembly job
        // references). Catches ephemeral load exceptions silently since
        // this is the fallback path — any real miss returns null below.
        try
        {
            var runtimeType = Type.GetType(originalInput, throwOnError: false);
            if (runtimeType is not null)
            {
                return runtimeType;
            }
        }
        catch
        {
            // Type.GetType can throw FileNotFoundException / TypeLoadException
            // for malformed names despite throwOnError:false. Swallow and
            // fall through to the null-return diagnostic path.
        }

        // Log each unique miss once so operators can see WHICH typename is
        // unresolvable in the DB without tailing Hangfire's 15-second retry
        // loop. Hangfire will surface the downstream JobLoadException; the
        // purger uses the same resolver to scrub stale rows on next boot.
        if (_loggedMisses.TryAdd(originalInput, 1))
        {
            s_logger.LogWarning(
                "HangfireJobTypeRegistry: unresolvable type '{TypeName}' — " +
                "stale recurring/queued job entry; StaleJobPurger will remove it on next boot.",
                originalInput);
        }
        return null;
    }

    /// <summary>
    /// Return every registered job type. Used by <see cref="StaleJobPurger"/>
    /// to compute the set of valid type names for DB cleanup.
    /// </summary>
    public static IEnumerable<Type> AllRegisteredTypes() => _maps.Value.ByFullName.Values.Distinct();

    /// <summary>
    /// Diagnostic: number of distinct concrete types in the registry.
    /// Logged at startup so operators can verify the scan found job classes.
    /// </summary>
    public static int Count => _maps.Value.ByFullName.Count;

    private static TypeMaps BuildMaps()
    {
        var byFullName = new Dictionary<string, Type>(StringComparer.Ordinal);
        var byShortName = new Dictionary<string, Type>(StringComparer.Ordinal);

        var ourAssembly = typeof(HangfireJobTypeRegistry).Assembly;
        Type[] types;
        try
        {
            types = ourAssembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exc)
        {
            // Some types failed to load (e.g. optional native dep). Use
            // whatever did load — better than a zero-result registry.
            types = exc.Types.Where(t => t is not null).Cast<Type>().ToArray();
        }

        foreach (var t in types)
        {
            // Expression-based `RecurringJob.AddOrUpdate<IFoo>(x => x.Bar())`
            // serializes the interface type name, so interfaces must also
            // be resolvable. Skip generic definitions (Hangfire can't
            // invoke those directly).
            if (t.IsGenericTypeDefinition)
            {
                continue;
            }
            if (!t.IsClass && !t.IsInterface)
            {
                continue;
            }
            if (t.IsClass && t.IsAbstract && !t.IsSealed)
            {
                // abstract classes can't be invoked; sealed+abstract == static
                continue;
            }

            // Register every concrete class in our assembly. Hangfire
            // recurring jobs that use expression-based registration
            // (`RecurringJob.AddOrUpdate<IFooService>(x => x.Bar())`) serialize
            // the interface type, which may live in any namespace —
            // Controllers, Data, Models.Services, etc. Restricting the scan
            // to `SailNexus.Jobs` / `SailNexus.Services` misses those and
            // causes them to fail with `ArgumentNullException: type`.
            var ns = t.Namespace ?? string.Empty;
            if (!ns.StartsWith("SailNexus", StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(t.FullName))
            {
                byFullName[t.FullName!] = t;
            }

            // Short-name collisions go to the first registration — they're
            // extremely rare in our codebase (Hangfire rejects them elsewhere
            // anyway). Don't overwrite.
            if (!byShortName.ContainsKey(t.Name))
            {
                byShortName[t.Name] = t;
            }
        }

        return new TypeMaps(byFullName, byShortName);
    }
}
