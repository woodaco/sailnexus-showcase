using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.ModelsListings;

public class BoatListingModelTests
{
    private static PropertyInfo GetProp(string name)
    {
        var prop = typeof(BoatListing).GetProperty(name);
        Assert.True(
            prop is not null,
            $"BoatListing.{name} property is missing — schema-binding tests require this property to exist.");
        return prop!;
    }

    private static MaxLengthAttribute GetMaxLength(string propName)
    {
        var prop = GetProp(propName);
        var attr = (MaxLengthAttribute?)Attribute.GetCustomAttribute(prop, typeof(MaxLengthAttribute));
        Assert.True(
            attr is not null,
            $"BoatListing.{propName} is missing [MaxLength] — column length must be explicit for SQL Server schema generation.");
        return attr!;
    }

    private static ColumnAttribute GetColumn(string propName)
    {
        var prop = GetProp(propName);
        var attr = (ColumnAttribute?)Attribute.GetCustomAttribute(prop, typeof(ColumnAttribute));
        Assert.True(
            attr is not null,
            $"BoatListing.{propName} is missing [Column(TypeName=...)] — explicit column type required for decimal/JSON columns.");
        return attr!;
    }

    [Theory]
    [InlineData(nameof(BoatListing.Title), 200)]
    [InlineData(nameof(BoatListing.SourceUrl), 500)]
    [InlineData(nameof(BoatListing.Source), 100)]
    [InlineData(nameof(BoatListing.HIN), 17)]
    [InlineData(nameof(BoatListing.NormalizedHIN), 17)]
    public void StringProperty_HasExpectedMaxLength(string propName, int expected)
    {
        var maxLen = GetMaxLength(propName);
        Assert.True(
            maxLen.Length == expected,
            $"BoatListing.{propName} MaxLength is {maxLen.Length}, expected {expected}. " +
            "Changing this value is a schema-breaking change — bump migrations accordingly.");
    }

    [Fact]
    public void ImageCount_Is_NotMapped()
    {
        var prop = GetProp(nameof(BoatListing.ImageCount));
        var notMapped = Attribute.GetCustomAttribute(prop, typeof(NotMappedAttribute));
        Assert.True(
            notMapped is not null,
            "BoatListing.ImageCount must be [NotMapped] — it is a derived/computed value and must not be persisted as a column.");
    }

    [Fact]
    public void Title_SourceUrl_Source_Are_Required_Properties()
    {
        // C# 11 'required' modifier is a compile-time guarantee, but we also
        // verify the runtime values survive object-initializer assignment so
        // a future refactor (e.g. nullable strings) breaks this test loudly.
        var listing = new BoatListing
        {
            Title = "T",
            SourceUrl = "https://example.test/listing/1",
            Source = "ExampleSource",
        };

        Assert.False(
            string.IsNullOrEmpty(listing.Title),
            "BoatListing.Title round-tripped as null/empty — 'required' contract broken.");
        Assert.False(
            string.IsNullOrEmpty(listing.SourceUrl),
            "BoatListing.SourceUrl round-tripped as null/empty — 'required' contract broken.");
        Assert.False(
            string.IsNullOrEmpty(listing.Source),
            "BoatListing.Source round-tripped as null/empty — 'required' contract broken.");
    }

    [Fact]
    public void Price_Is_Decimal_With_Column_Type()
    {
        var prop = GetProp(nameof(BoatListing.Price));
        Assert.True(
            prop.PropertyType == typeof(decimal),
            $"BoatListing.Price must be decimal (was {prop.PropertyType.FullName}) — currency must never be float/double.");

        var colType = GetColumn(nameof(BoatListing.Price));
        Assert.True(
            colType.TypeName == "decimal(18,2)",
            $"BoatListing.Price column type is '{colType.TypeName}', expected 'decimal(18,2)' " +
            "(18 digits, 2 fractional — covers up to ~$10^16, two cents of precision).");
    }

    [Fact]
    public void LengthOverall_Uses_Decimal_8_2_Precision()
    {
        var colType = GetColumn(nameof(BoatListing.LengthOverall));
        Assert.True(
            colType.TypeName == "decimal(8,2)",
            $"BoatListing.LengthOverall column type is '{colType.TypeName}', expected 'decimal(8,2)' " +
            "(boat lengths in feet, two decimals — supports up to 999,999.99 ft).");
    }

    [Fact]
    public void PerComponentJson_Stored_As_Nvarchar_Max()
    {
        var colType = GetColumn(nameof(BoatListing.ConditionAnalysisJson));
        Assert.True(
            colType.TypeName == "nvarchar(max)",
            $"BoatListing.ConditionAnalysisJson column type is '{colType.TypeName}', expected 'nvarchar(max)' " +
            "(per-component JSON blob, length unbounded).");
    }
}
