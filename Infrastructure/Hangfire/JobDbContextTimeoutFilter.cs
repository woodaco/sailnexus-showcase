using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Infrastructure.Hangfire;

/// <summary>
/// Hangfire <see cref="IServerFilter"/> that raises the SQL command timeout on
/// the per-job <see cref="SailboatNexusContext"/> from the application-wide
/// default (30s, set on the pooled DbContext factory for HTTP request paths)
/// to a job-appropriate value (default 300s).
///
/// <para>
/// Root cause for T-0411: every Hangfire job inherited the 30s
/// <c>CommandTimeout</c> configured on the pooled <c>SailboatNexusContext</c>
/// factory in <c>Program.cs</c>. Several jobs (Atlas indexing, deal-quality
/// monitor, market-trend aggregation, demand snapshots) issue queries that
/// legitimately exceed 30s under load — when they do, the
/// <c>AutomaticRetryAttribute</c> retries twice more for a total of ~90s of
/// blocked SQL pressure per failure. Other jobs head-of-line-block behind the
/// retries.
/// </para>
///
/// <para>
/// Fix: bump the command timeout on the scoped DbContext for the duration of
/// the Hangfire job execution only. HTTP request paths keep the conservative
/// 30s default. The value comes from
/// <c>JobExecutionConfiguration.DatabaseCommandTimeoutSeconds</c> (DB-driven,
/// default 300s) so operators can tune it without a code change.
/// </para>
///
/// <para>
/// Scope: Hangfire's <c>AspNetCoreJobActivator</c> creates one
/// <see cref="IServiceScope"/> per job invocation. Because
/// <see cref="SailboatNexusContext"/> is registered Scoped, every consumer
/// inside the job (the job itself and any services it transitively resolves)
/// sees the same cached instance — setting the timeout once in
/// <see cref="OnPerforming"/> covers the entire job. The scope is disposed
/// when the job finishes, so the timeout setting does not leak to other
/// requests or jobs.
/// </para>
/// </summary>
public sealed class JobDbContextTimeoutFilter : JobFilterAttribute, IServerFilter
{
    /// <summary>
    /// Fallback command timeout used when the DI scope can't resolve the
    /// configured value (e.g. very early in app boot before
    /// <c>JobExecutionConfiguration</c> rows exist). 300s matches the seeded
    /// default in <c>ConfigurationSeeder.AdditionalConfig</c>.
    /// </summary>
    private const int FallbackTimeoutSeconds = 300;

    public void OnPerforming(PerformingContext filterContext)
    {
        try
        {
            var scope = JobActivatorScope.Current;
            if (scope is null) return;

            // Resolve the scoped DbContext for this job. AddScoped caches the
            // instance per scope, so setting the timeout here propagates to
            // every service downstream that constructor-injects the same type.
            var context = scope.Resolve(typeof(SailboatNexusContext)) as SailboatNexusContext;
            if (context is null) return;

            var timeoutSeconds = ResolveTimeoutSeconds(scope);
            context.Database.SetCommandTimeout(TimeSpan.FromSeconds(timeoutSeconds));
        }
        catch
        {
            // A failure here must never abort the job. We deliberately swallow
            // resolution errors — worst case the job runs with the default 30s
            // timeout, which is the pre-T-0411 behaviour.
        }
    }

    public void OnPerformed(PerformedContext filterContext)
    {
        // No-op: the DI scope (and therefore the DbContext) is disposed by
        // Hangfire when the job finishes, so there is no cleanup to do.
    }

    private static int ResolveTimeoutSeconds(JobActivatorScope scope)
    {
        try
        {
            var providerType = typeof(SailNexus.Services.Configuration.IDatabaseConfigurationProvider);
            if (scope.Resolve(providerType) is SailNexus.Services.Configuration.IDatabaseConfigurationProvider provider)
            {
                // GetJobExecutionConfigurationAsync is cached for 5 minutes
                // inside DatabaseConfigurationProvider, so this is effectively
                // a memory hit after the first job.
                var task = provider.GetJobExecutionConfigurationAsync();
                var config = task.GetAwaiter().GetResult();
                if (config is not null && config.DatabaseCommandTimeoutSeconds > 0)
                {
                    return config.DatabaseCommandTimeoutSeconds;
                }
            }
        }
        catch
        {
            // Fall through to default.
        }
        return FallbackTimeoutSeconds;
    }
}
