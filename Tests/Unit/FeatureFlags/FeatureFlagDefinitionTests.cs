using SailNexus.Constants;
using Xunit;

namespace SailNexus.Tests.Unit.FeatureFlags;

public class FeatureFlagDefinitionTests
{
    [Fact]
    public void All_KeysAreUnique()
    {
        var keys = FeatureFlagRegistry.All.Select(d => d.Key).ToList();
        var duplicates = keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(duplicates);
    }

    [Fact]
    public void All_NamesAreUnique()
    {
        var names = FeatureFlagRegistry.All.Select(d => d.Name).ToList();
        var duplicates = names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(duplicates);
    }

    [Fact]
    public void All_CategoriesAreNonEmpty()
    {
        foreach (var def in FeatureFlagRegistry.All)
        {
            Assert.NotEmpty(def.Category);
        }
    }

    [Fact]
    public void All_DescriptionsAreNonEmpty()
    {
        foreach (var def in FeatureFlagRegistry.All)
        {
            Assert.NotEmpty(def.Description);
        }
    }

    [Fact]
    public void All_DefaultMatchesKind()
    {
        foreach (var def in FeatureFlagRegistry.All)
        {
            switch (def.Kind)
            {
                case FeatureFlagValueKind.Bool:
                    Assert.IsType<bool>(def.Default);
                    break;
                case FeatureFlagValueKind.String:
                    Assert.IsType<string>(def.Default);
                    break;
            }
        }
    }

    [Fact]
    public void All_RequiresFlagExistsInRegistry()
    {
        var registeredKeys = FeatureFlagRegistry.All.Select(d => d.Key).ToHashSet();
        foreach (var def in FeatureFlagRegistry.All)
        {
            if (def.RequiresFlag is not null)
            {
                Assert.True(registeredKeys.Contains(def.RequiresFlag.Value),
                    $"Flag '{def.Name}' RequiresFlag '{def.RequiresFlag}' not found in registry.");
            }
        }
    }

    [Fact]
    public void ValidateAndNormalize_Bool_RejectsNonBool()
    {
        var boolFlag = FeatureFlagRegistry.All.FirstOrDefault(d => d.Kind == FeatureFlagValueKind.Bool);
        if (boolFlag is null) return;

        Assert.Throws<ArgumentException>(() => FeatureFlagRegistry.ValidateAndNormalize(boolFlag, "notaboolean"));
        Assert.Throws<ArgumentException>(() => FeatureFlagRegistry.ValidateAndNormalize(boolFlag, 42));
    }

    [Fact]
    public void ValidateAndNormalize_String_AcceptsNull()
    {
        var stringFlag = FeatureFlagRegistry.All.FirstOrDefault(d => d.Kind == FeatureFlagValueKind.String);
        if (stringFlag is null) return;

        var result = FeatureFlagRegistry.ValidateAndNormalize(stringFlag, null);
        Assert.Equal(string.Empty, result);
    }
}
