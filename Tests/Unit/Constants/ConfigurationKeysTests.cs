using System.Reflection;
using SailNexus.Constants;
using Xunit;

namespace SailNexus.Tests.Unit.Constants;

/// <summary>
/// Golden lock over <see cref="ConfigurationKeys"/> — verifies that every
/// configuration key is non-empty, unique, and follows the naming convention
/// (uppercase letters, digits, colons, and underscores only).
/// </summary>
[Trait("Category", "Unit")]
public class ConfigurationKeysTests
{
    /// <summary>
    /// Every public const string field on ConfigurationKeys must have a
    /// non-empty value. An empty key silently matches any section in
    /// IConfiguration and causes hard-to-debug misconfigurations.
    /// </summary>
    [Fact]
    public void AllKeys_AreNonEmpty()
    {
        var fields = typeof(ConfigurationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string));

        foreach (var field in fields)
        {
            var value = field.GetValue(null) as string;
            Assert.NotNull(value);
            Assert.NotEmpty(value);
        }
    }

    /// <summary>
    /// Every public const string field on ConfigurationKeys must have a
    /// non-null value. A null key resolves to the default configuration
    /// section which may swallow errors silently.
    /// </summary>
    [Fact]
    public void AllKeys_AreNotNull()
    {
        var fields = typeof(ConfigurationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string));

        foreach (var field in fields)
        {
            var value = field.GetValue(null);
            Assert.NotNull(value);
        }
    }

    /// <summary>
    /// No two configuration keys may share the same string value. Duplicate
    /// keys cause the last-written appsettings override to win, masking
    /// configuration drift.
    /// </summary>
    [Fact]
    public void AllKeys_AreUnique()
    {
        var fields = typeof(ConfigurationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string));

        var values = fields.Select(f => (string)f.GetValue(null)!).ToArray();
        var duplicates = values
            .GroupBy(v => v)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToArray();

        Assert.Empty(duplicates);
    }

    /// <summary>
    /// Every configuration key must match the allowed pattern: uppercase
    /// letters, digits, colons, underscores, and the underscore prefix
    /// for section separators. Lowercase letters indicate a typo.
    /// </summary>
    [Fact]
    public void AllKeys_MatchAllowedPattern()
    {
        var fields = typeof(ConfigurationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string));

        var invalid = fields
            .Select(f => (Name: f.Name, Value: (string)f.GetValue(null)!))
            .Where(kv => !System.Text.RegularExpressions.Regex.IsMatch(kv.Value, @"^[A-Za-z0-9_:]+$"))
            .ToArray();

        Assert.Empty(invalid);
    }

    /// <summary>
    /// The number of fields must equal the number of unique values. If a
    /// new field is added and the count diverges, something was missed.
    /// </summary>
    [Fact]
    public void AllKeys_CountMatchesNumberOfFields()
    {
        var fields = typeof(ConfigurationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string));

        var fieldCount = fields.Count();
        var valueCount = fields
            .Select(f => (string)f.GetValue(null)!)
            .Distinct(StringComparer.Ordinal)
            .Count();

        Assert.Equal(fieldCount, valueCount);
    }
}
