namespace SailNexus.Infrastructure;

/// <summary>
/// Canonical conventions for SailNexus environment-name checks. The app
/// recognises two test environments and one production environment:
///
/// <list type="bullet">
/// <item>
///   <c>Testing</c> — in-process xUnit integration test bootstrap
///   (TestWebApplicationFactory). Externals are mocked, Redis is not
///   registered, SignalR Redis backplane is skipped, hosted services are
///   skipped, real auth handlers are replaced by TestAuthHandler. Many
///   <c>!IsEnvironment("Testing")</c> gates in Program.cs and elsewhere
///   short-circuit production wiring under this env.
/// </item>
/// <item>
///   <c>E2E</c> — docker-compose-based e2e stack (sailnexus-e2e). The
///   real backend runs against real Redis / SQL / Qdrant / FlareSolverr
///   / managed-LLM. Production wiring is active end-to-end. Only
///   explicitly-disabled-for-tests subsystems (rate limiters, certain
///   security gates) are turned off via this env name.
/// </item>
/// <item>
///   <c>Production</c> + <c>Development</c> — exactly what the .NET
///   defaults imply. No SailNexus-specific overrides.
/// </item>
/// </list>
///
/// The two test envs intentionally differ: collapsing them into one would
/// either fire production wiring inside in-process tests (no real Redis
/// reachable) or skip production wiring inside the e2e stack (real
/// backend can't reach Redis/SignalR). See docker-compose.e2e.yml:162-169
/// for the design rationale.
///
/// Use <see cref="IsAnyTestEnvironment"/> wherever a gate should disable
/// for BOTH test envs uniformly — typical cases: rate limiters, lockout
/// counters, captcha challenges, audit-log throttles. Anything that you
/// would want OFF in either test env should call this helper instead of
/// hardcoding string comparisons. New code that adds a Testing-only
/// gate without considering E2E is the historical source of subtle
/// drift bugs (e.g. login rate-limiter blocking the e2e suite while
/// integration tests passed).
///
/// Use <see cref="IHostEnvironment.IsEnvironment"/> directly when only
/// one of the two test envs should match — typical cases: in-process
/// service mocks (only Testing), real-LLM-required scenarios (only E2E).
/// </summary>
public static class HostEnvironmentExtensions
{
    /// <summary>
    /// Returns <c>true</c> when the host environment is either of the
    /// two test environments (<c>Testing</c> or <c>E2E</c>). Use this
    /// for gates that should disable a feature uniformly across both
    /// test envs while leaving production / development unchanged.
    /// </summary>
    public static bool IsAnyTestEnvironment(this IHostEnvironment environment)
    {
        if (environment is null) return false;
        return environment.IsEnvironment("Testing")
            || environment.IsEnvironment("E2E");
    }
}
