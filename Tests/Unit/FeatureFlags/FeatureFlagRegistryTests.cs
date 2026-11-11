using SailNexus.Constants;
using Xunit;

namespace SailNexus.Tests.Unit.FeatureFlags;

public class FeatureFlagRegistryTests
{
    [Fact]
    public void All_HasOneDefinitionPerEnumValue()
    {
        var enumValues = Enum.GetValues<FeatureFlagKey>().ToHashSet();
        var registered = FeatureFlagRegistry.All.Select(d => d.Key).ToHashSet();

        Assert.Equal(enumValues.Count, registered.Count);
        Assert.True(enumValues.SetEquals(registered),
            "Every FeatureFlagKey must have exactly one FeatureFlagDefinition.");
    }

    [Fact]
    public void TryGet_UnknownName_ReturnsFalse()
    {
        var found = FeatureFlagRegistry.TryGet("NotAFlag", out _);
        Assert.False(found);
    }
}
