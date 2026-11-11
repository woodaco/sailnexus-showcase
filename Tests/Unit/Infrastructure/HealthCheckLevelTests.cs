using Microsoft.Extensions.Hosting;
using Moq;
using SailNexus.Controllers.Health;
using SailNexus.Monitoring;
using Xunit;
using MonitoringHealthCheckService = SailNexus.Monitoring.HealthCheckService;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// Host-scoped checks (disk-space, network) measure the machine the process
/// runs on. They gate readiness only where that machine is the deployment's
/// own: an E2E container's root overlay reports the CI runner's docker volume,
/// and that crossing 90% used to turn /api/health/ready into a 503.
/// </summary>
public class HealthCheckLevelTests
{
    private static IHostEnvironment Env(string name)
    {
        var env = new Mock<IHostEnvironment>();
        env.SetupGet(e => e.EnvironmentName).Returns(name);
        return env.Object;
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("E2E")]
    public void HostScopedCheckLevel_OnSharedHosts_IsNotReadinessBlocking(string environment)
    {
        var level = MonitoringHealthCheckService.HostScopedCheckLevel(Env(environment));

        Assert.Equal(ServiceHealthLevel.Important, level);
        Assert.False(HealthController.IsReadinessBlocking(level));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void HostScopedCheckLevel_OnDeployedHosts_BlocksReadiness(string environment)
    {
        var level = MonitoringHealthCheckService.HostScopedCheckLevel(Env(environment));

        Assert.Equal(ServiceHealthLevel.Critical, level);
        Assert.True(HealthController.IsReadinessBlocking(level));
    }
}
