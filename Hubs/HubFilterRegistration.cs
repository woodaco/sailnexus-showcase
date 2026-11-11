using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
namespace SailNexus.Hubs;

/// <summary>
/// T-0294 — Wires the SignalR backpressure subsystem into DI.
///
/// Registers:
///   * <see cref="BackpressureRegistry"/> — singleton process-wide map
///     of per-connection backpressure state.
///   * <see cref="BackpressureHubFilter"/> — global <see cref="IHubFilter"/>
///     applied to every hub via <see cref="HubOptions.AddFilter{T}"/>
///     (manages connection lifecycle + defensive inbound rate limiting).
///   * <see cref="BackpressureHubLifetimeManager{THub}"/> — open-generic
///     decorator over the default in-memory hub lifetime manager.
///     Intercepts every server→client SendAsync and applies the 100/s
///     token bucket + 50-slot per-method LATEST-wins ring buffer.
///
/// Idempotent — safe to call more than once.
///
/// Order note: <c>AddSignalR</c> registers the default open-generic
/// <see cref="HubLifetimeManager{THub}"/> with <c>TryAdd*</c>, so for
/// our decorator to win, this method must be called BEFORE
/// <c>AddSignalR(...)</c> in the host wire-up. The hub-filter side and
/// the singleton registry are unaffected by ordering.
/// </summary>
public static class HubFilterRegistration
{
    public static IServiceCollection AddSignalRBackpressure(this IServiceCollection services)
    {
        services.TryAddSingleton<BackpressureRegistry>();
        services.TryAddSingleton<BackpressureHubFilter>();

        // Register filter globally for every hub via HubOptions.
        services.Configure<HubOptions>(options =>
        {
            options.AddFilter<BackpressureHubFilter>();
        });

        // Decorate the open-generic hub lifetime manager. AddSignalR
        // uses TryAddSingleton(typeof(HubLifetimeManager<>),
        // typeof(DefaultHubLifetimeManager<>)) — so we register our
        // decorator FIRST and the default is still injectable as a
        // concrete type for the decorator to wrap.
        services.TryAddSingleton(typeof(DefaultHubLifetimeManager<>));
        services.TryAddSingleton(
            typeof(HubLifetimeManager<>),
            typeof(BackpressureHubLifetimeManagerFactory<>));

        return services;
    }

    /// <summary>
    /// Glue subclass that hard-codes the inner manager type to
    /// <see cref="DefaultHubLifetimeManager{THub}"/>. This breaks the
    /// open-generic DI cycle: requesting <see cref="HubLifetimeManager{THub}"/>
    /// would otherwise recurse into our own decorator.
    /// </summary>
    private sealed class BackpressureHubLifetimeManagerFactory<THub>
        : BackpressureHubLifetimeManager<THub>
        where THub : Hub
    {
        public BackpressureHubLifetimeManagerFactory(
            DefaultHubLifetimeManager<THub> inner,
            BackpressureRegistry registry,
            ILogger<BackpressureHubLifetimeManager<THub>> logger)
            : base(inner, registry, logger)
        {
        }
    }
}
