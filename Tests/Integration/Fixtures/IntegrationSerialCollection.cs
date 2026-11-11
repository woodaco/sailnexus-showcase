using Xunit;

namespace SailNexus.Tests.Integration.Fixtures;

/// <summary>
/// Disables xUnit's default per-class parallel execution for every test
/// class tagged <c>[Collection("IntegrationSerial")]</c>.
///
/// Why: each integration test class instantiates its own
/// <see cref="TestWebApplicationFactory"/> subclass. The .NET host's
/// <c>ConfigurationManager.ReloadSources</c> reference-counts its
/// providers, and racing factory builds in different threads dispose
/// each other's providers mid-build — surface symptom is the
/// <see cref="System.ObjectDisposedException"/>: "Cannot access a
/// disposed object. Object name: 'ConfigurationManager'." failure that
/// previously knocked out ~half the integration suite when the suite
/// ran in CI.
///
/// Serial execution costs ~10-15s of wall-clock vs parallel for the
/// current 83 tests, which is well below the noise floor of the
/// integration job's compose-up time. If parallel becomes desirable
/// later, the right fix is a per-factory mutex around
/// <c>HostApplicationBuilder.Build</c> calls, not removing this
/// attribute.
/// </summary>
[CollectionDefinition("IntegrationSerial", DisableParallelization = true)]
public class IntegrationSerialCollection
{
    // Marker class — xUnit only reads the attribute.
}
